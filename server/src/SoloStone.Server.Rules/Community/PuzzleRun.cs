using System.Security.Cryptography;
using SoloStone.Server.Core;
using SoloStone.Server.Protocol;
using SoloStone.Server.Rules;
using SoloStone.Practice;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using System.Text.Json;

namespace FreeHearthstone.Community;

public sealed record PuzzleView(string Id,string Title,string Engine,string Status,string Reason,int Steps,
    int Limit,int Turn,int Seat,PuzzleGoal Goal,int RollsUsed,PlayerViewDto Player,LegalActionDto[] Options,
    PuzzleQuest? OwnQuest,PuzzleQuest? OpposingQuest,int[] Path);

// All frontends submit an ordered prefix of indices into the same rules engine. Rebuild the
// position, verify the engine+definition ID, and re-evaluate every option. No snapshots, arbitrary
// entity writes or raw commands ever cross the community boundary.
public sealed class PuzzleRun
{
    private readonly PuzzleSpec spec;
    private SabberStoneRuleEngine engine;
    private readonly List<int> path=[];
    private readonly string version;
    private int automatic;
    public string Id { get; }
    public string Status { get; private set; }="playing";
    public string Reason { get; private set; }="";
    public static string Build => new RulesetCatalog().Identity(MatchMode.WildRanked).EngineBuild;
    private static void Require(bool ok,string problem)
    {
        if(!ok) throw new MatchException(problem);
    }
    private static Card Definition(string id,CardType? type=null)
    {
        if(id is not {Length:>0 and <=64} || !Cards.TryFromId(id,out var card) || !card.Implemented ||
            !card.Collectible || type!=null && card.Type!=type || !WildAllowed(card))
            throw new MatchException("unsupported_card:"+(id is {Length:>0 and <=64} && id.All(c=>char.IsAsciiLetterOrDigit(c)||c=='_')?id:"unknown"));
        return card;
    }
    private static readonly Lazy<HashSet<string>> Admitted=new(()=>RulesetCatalog.Heroes(MatchMode.WildRanked)
        .SelectMany(h=>RulesetCatalog.CardPool(MatchMode.WildRanked,h,new())).Select(c=>c.Id).ToHashSet(StringComparer.Ordinal));
    private static bool WildAllowed(Card c)=>Admitted.Value.Contains(c.Id);
    private static void ValidateSide(PuzzleSide s)
    {
        Require(s.Health>0 && s.Health<=s.MaxHealth && s.MaxHealth is >=1 and <=1000 && s.Armor is >=0 and <=1000 &&
            s.Mana is >=0 and <=10 && (s.MaxMana??s.Mana) is >=0 and <=10 && (s.MaxMana??s.Mana)>=s.Mana,
            "invalid_resources");
        Require(s.Board is {Length:<=7} && s.Board.All(x=>x!=null && x.Damage is >=0 and <=1000) &&
            s.Hand is {Length:<=10} && s.Deck is {Length:<=60} && s.Secrets is {Length:<=5} &&
            s.Secrets.Distinct().Count()==s.Secrets.Length && s.Secrets.Length+(s.Quest==null?0:1)<=5,"invalid_zones");
        _=RulesetCatalog.Hero(MatchMode.WildRanked,s.Hero);
        foreach(var id in s.Hand.Concat(s.Deck)) _=Definition(id);
        foreach(var unit in s.Board) _=Definition(unit.Card,CardType.MINION);
        foreach(var id in s.Secrets)Require(Definition(id,CardType.SPELL).IsSecret,"not_secret");
        if(s.Quest!=null) Require(Definition(s.Quest.Card,CardType.SPELL).IsQuest && s.Quest.Progress is >=0 and <=999,"not_quest");
        if(s.Weapon!=null)_=Definition(s.Weapon,CardType.WEAPON);
    }
    private static void SetupSide(Controller player,PuzzleSide s)
    {
        player.Hero.BaseHealth=s.MaxHealth;
        player.Hero.Damage=s.MaxHealth-s.Health;
        player.Hero.Armor=s.Armor;
        player.Hero.IsFrozen=s.Frozen;
        player.BaseMana=s.MaxMana??s.Mana;
        player.UsedMana=player.BaseMana-s.Mana;
        player.TemporaryMana=0;
        Require(player.RemainingMana==s.Mana && player.Hero.Health==s.Health &&
            player.HandZone.Select(p=>p.Card.Id).SequenceEqual(s.Hand) &&
            player.DeckZone.Reverse().Select(p=>p.Card.Id).SequenceEqual(s.Deck) &&
            player.BoardZone.Select(p=>p.Card.Id).SequenceEqual(s.Board.Select(b=>b.Card)) &&
            player.Hero.Weapon?.Card.Id==s.Weapon,"opening_changed_by_card");
        for(int i=0;i<s.Board.Length;i++)
        {
            var state=s.Board[i];
            var m=player.BoardZone.ElementAt(i);
            Require(state.Damage<m.Health,"invalid_unit_health");
            m.Damage=state.Damage;
            m.IsExhausted=!state.Ready;
            m.IsFrozen=state.Frozen;
            if(state.Taunt.HasValue)m.HasTaunt=state.Taunt.Value;
            if(state.Shield.HasValue)m.HasDivineShield=state.Shield.Value;
        }
        foreach(var id in s.Secrets)
        {
            var secret=(Spell)Entity.FromCard(player,Cards.FromId(id));
            Require(secret.Power?.Trigger!=null,"unsupported_secret");
            player.SecretZone.Add(secret);
            secret.Power!.Trigger!.Activate(secret);
        }
        if(s.Quest is {} q)
        {
            var quest=(Spell)Entity.FromCard(player,Cards.FromId(q.Card));
            player.SecretZone.Add(quest);
            Require(quest.QuestTotalProgress>q.Progress,"invalid_quest_progress");
            quest.QuestProgress=q.Progress;
            if(quest.Power?.Trigger!=null)quest.Power.Trigger.Activate(quest);
            else Require(player.SecretZone.ModernQuests.Contains(quest),"unsupported_quest");
        }
    }
    private PuzzleRun(PuzzleSpec definition)
    {
        spec=definition;
        version=Build;
        Require(spec.Engine==null || spec.Engine==version,"engine_mismatch");
        Require(spec.First is 1 or 2 && spec.Solver is 1 or 2 && spec.Limit is >=1 and <=96,"invalid_turn");
        Require(spec.Effects is {Length:<=1} && spec.Effects.All(x=>x=="lasting-poison"),"unsupported_effect");
        Require(spec.Rolls is {Length:<=256} && spec.Rolls.All(x=>x!=null && x.Bound is >=2 and <=65536 &&
            x.Index>=0 && x.Index<x.Bound),"invalid_roll");
        var goal=spec.Goal;
        Require(goal.Type is "lethal" or "clear" or "mirror" or "survive" or "position","unsupported_goal");
        Require(goal.Turns is >=1 and <=16 && goal.MinHealth is >=1 and <=1000 &&
            goal.FriendlyMinions is null or >=0 and <=7 && goal.EnemyMinions is null or >=0 and <=7 &&
            goal.HandCount is null or >=0 and <=10 && goal.EnemyHealthAtMost is null or >=0 and <=2000,"invalid_goal");
        Require(goal.Type=="position" || goal.FriendlyMinions==null && goal.EnemyMinions==null &&
            goal.HandCount==null && goal.EnemyHealthAtMost==null,"incompatible_goal_fields");
        Require(goal.Type=="position" || goal.Type=="survive" || (!goal.IncludeArmor && goal.MinHealth==1),"incompatible_goal_fields");
        Require(goal.Type!="position" || goal.FriendlyMinions!=null || goal.EnemyMinions!=null ||
            goal.HandCount!=null || goal.EnemyHealthAtMost!=null || goal.MinHealth>1,"empty_goal");
        ValidateSide(spec.One);
        ValidateSide(spec.Two);
        var a=spec.One;var b=spec.Two;
        var first=Cards.FromId(a.Hero);var second=Cards.FromId(b.Hero);
        Id=Convert.ToHexStringLower(SHA256.HashData(PuzzleDocument.Bytes(spec with{Engine=version})));
        var game=new Game(new GameConfig {
            ConstructedBuild=SabberStoneCore.CardSets.Client.ConstructedPrintings.Build,
            Player1Name="A",Player2Name="B",Player1HeroClass=first.Class,Player2HeroClass=second.Class,
            Player1HeroCard=first,Player2HeroCard=second,
            Player1Deck=a.Deck.Select(Cards.FromId).ToList(), Player2Deck=b.Deck.Select(Cards.FromId).ToList(),
            Player1StartingBoard=a.Board.Select(x=>x.Card).ToArray(),Player2StartingBoard=b.Board.Select(x=>x.Card).ToArray(),
            Player1StartingHand=a.Hand,Player2StartingHand=b.Hand,Player1StartingWeapon=a.Weapon,Player2StartingWeapon=b.Weapon,
            Player1StartingHealth=a.MaxHealth,Player2StartingHealth=b.MaxHealth,
            Player1SkipOpeningDraws=true,Player2SkipOpeningDraws=true,SkipCoin=true,StartAtDecision=true,
            SkipMulligan=true,Shuffle=false,ForceFirstPlayer=true,StartPlayer=spec.First,RandomSeed=spec.Seed,
            // The legacy "lasting-poison" declaration remains valid. The empty list now
            // inherits the engine's weapon-bound default instead of disabling it.
            PoolFormat=GenerationFormat.Wild,FormatType=FormatType.FT_WILD,History=true,EnableCorpses=true
        });
        game.StartGame();
        Require(game.State!=State.COMPLETE && game.Turn==1,"unsupported_opening");
        SetupSide(game.Player1,a);
        SetupSide(game.Player2,b);
        game.SetPuzzleRolls(spec.Rolls.Select(x=>x.Bound).ToArray(),spec.Rolls.Select(x=>x.Index).ToArray());
        engine=new SabberStoneRuleEngine(game,[new("one","A",a.Hero,a.Deck),new("two","B",b.Hero,b.Deck)]);
    }
    public static PuzzleRun Create(PuzzleSpec definition)
    {
        try
        {
            var copy=PuzzleDocument.Read(System.Text.Encoding.UTF8.GetString(PuzzleDocument.Bytes(definition)));
            var run=new PuzzleRun(copy);
            run.Settle();
            return run;
        }
        catch(MatchException){throw;}
        catch(Exception e) when(e is not OutOfMemoryException){throw new MatchException("unsupported_opening");}
    }
    public string Share()=>PuzzleDocument.Export(spec with {Engine=version});
    public PuzzleSpec DefinitionForExport()=>PuzzleDocument.Read(System.Text.Encoding.UTF8.GetString(PuzzleDocument.Bytes(spec with {Engine=version})));
    private static PuzzleQuest? Quest(Controller player)
    {
        var quest=player.SecretZone.Quest??player.SecretZone.ModernQuests.FirstOrDefault();
        return quest==null ? null:new PuzzleQuest{Card=quest.Card.Id,Progress=quest.QuestProgress};
    }
    private static bool Mirror(Controller a,Controller b)
    {
        var left=a.BoardZone.ToArray();var right=b.BoardZone.ToArray();
        return left.Length!=0 && left.Length==right.Length && left.Zip(right).All(pair=>
            pair.First.Card.Id==pair.Second.Card.Id && pair.First.Health==pair.Second.Health &&
            pair.First.AttackDamage==pair.Second.AttackDamage && pair.First.HasDivineShield==pair.Second.HasDivineShield &&
            pair.First.HasTaunt==pair.Second.HasTaunt && pair.First.IsFrozen==pair.Second.IsFrozen);
    }
    private void Settle()
    {
        while(true)
        {
            var g=engine.PuzzleState;
            var me=spec.Solver==1?g.Player1:g.Player2;
            var other=me.Opponent;
            var goal=spec.Goal;
            int Hp(Controller c)=>c.Hero.Health+(goal.IncludeArmor?c.Hero.Armor:0);
            bool finished=engine.Phase==MatchPhase.Finished;
            bool expired=engine.Turn>goal.Turns;
            bool alive=me.Hero.Health>0 && (!finished || engine.WinnerSeat==spec.Solver);
            bool solved=alive && goal.Type switch {
                "lethal"=>finished && engine.WinnerSeat==spec.Solver,
                "clear"=>me.BoardZone.Slots.Count()==0 && other.BoardZone.Slots.Count()==0,
                "mirror"=>Mirror(me,other),
                "survive"=>(expired || finished) && Hp(me)>=goal.MinHealth,
                "position"=>Hp(me)>=goal.MinHealth && (goal.EnemyHealthAtMost==null || Hp(other)<=goal.EnemyHealthAtMost)
                    && (goal.FriendlyMinions==null || me.BoardZone.Count==goal.FriendlyMinions)
                    && (goal.EnemyMinions==null || other.BoardZone.Count==goal.EnemyMinions)
                    && (goal.HandCount==null || me.HandZone.Count==goal.HandCount),
                _=>false
            };
            if(solved){Status="solved";Reason=goal.Type;return;}
            if(finished || expired || path.Count>=spec.Limit)
            { Status="failed"; Reason=finished?"game_over":expired?"turn_limit":"step_limit";return; }
            if(engine.ActiveSeat==spec.Solver)return;
            Require(++automatic<=192 && engine.ActiveSeat is 1 or 2,"opponent_limit");
            var view=engine.View(engine.ActiveSeat);
            var move=PracticePilot.Choose(new StateSnapshotDto(Id,automatic,"playing",engine.ActiveSeat,engine.Turn,
                view.Player,view.Actions,"",null,0)) ?? throw new MatchException("no_opponent_move");
            engine=(SabberStoneRuleEngine)engine.Advance(engine.ActiveSeat,move.Intent()).Next;
        }
    }
    public PuzzleView View()
    {
        var who=spec.Solver;
        var state=engine.View(who);
        var g=engine.PuzzleState;
        var me=who==1?g.Player1:g.Player2;
        var options=Status=="playing"?state.Actions.Where(m=>m.Kind!=ClientActionKind.Concede).ToArray():[];
        return new(Id,spec.Title,version,Status,Reason,path.Count,spec.Limit,engine.Turn,who,spec.Goal,
            g.PuzzleRollsUsed,OfficialCatalog.Localize(state.Player,g.LastingLeechingPoison),options,Quest(me),Quest(me.Opponent),path.ToArray());
    }
    public void Play(int index)
    {
        var view=View();
        Require(Status=="playing" && index>=0 && index<view.Options.Length,"illegal_option");
        var old=engine;int count=automatic;
        engine=(SabberStoneRuleEngine)engine.Advance(spec.Solver,view.Options[index].Intent()).Next;
        path.Add(index);
        try{Settle();}
        catch{engine=old;automatic=count;path.RemoveAt(path.Count-1);throw;}
    }
    public static PuzzleRun Replay(PuzzleSpec definition,string? id,int[]? path)
    {
        var run=Create(definition);
        if(id!=null || path is {Length:>0})Require(run.Id==id,"stale_puzzle");
        if(path!=null)
        {
            Require(path.Length<=96,"step_limit");
            foreach(int step in path)run.Play(step);
        }
        return run;
    }
}
