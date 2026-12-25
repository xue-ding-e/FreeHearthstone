using SabberStoneCore.Enums;
using SoloStone.Server.Core;
using SoloStone.Server.Protocol;
using SoloStone.Server.Rules;

// A real pair of validated Wild decks and only public legal actions. Nothing is
// inserted into the board, hand, reward track or a player's local collection.
internal static class WeaponMatchProof
{
    public static void Run(RulesetCatalog factory,string exportPath=null)
    {
        const MatchMode mode = MatchMode.WildRanked;
        var bodies = RulesetCatalog.CardPool(mode, "HERO_03", new())
            .Where(c => c.Class == CardClass.NEUTRAL && c.Type == CardType.MINION &&
                c.Id.StartsWith("CS2_",StringComparison.Ordinal) && c.MaxAllowedInDeck >= 2)
            .OrderBy(c=>c.Id,StringComparer.Ordinal).DistinctBy(c=>c.Identity).Take(15)
            .SelectMany(c=>new[]{c.Id,c.Id}).ToArray();
        if (bodies.Length != 30) throw new Exception("missing ordinary Wild neutral fixture");
        var rogue = new PlayerSeatSetup("rogue", "Rogue", "HERO_03", [..bodies.Take(28),"ICC_221","ICC_221"]);
        var mage = new PlayerSeatSetup("mage", "Mage", "HERO_08", bodies);
        factory.ValidateDeck(mode,rogue);
        factory.ValidateDeck(mode,mage);
        string Code(PlayerSeatSetup seat)
        {
            var raw=DeckCodes.Encode(mode,new("fixture","test",seat.HeroId,seat.DeckCardIds,seat.Sideboards));
            var parsed=DeckCodes.Decode(mode,raw);
            if (parsed.HeroId!=seat.HeroId || !parsed.Cards.Order(StringComparer.Ordinal)
                .SequenceEqual(seat.DeckCardIds.Order(StringComparer.Ordinal)))
                throw new Exception("wild fixture deckstring changed");
            return raw;
        }
        string firstCode=Code(rogue),secondCode=Code(mage);
        RoomRulesDto Policy(string duration) => duration=="default" ? new RoomRulesDto() : new(Profile:"duration",Tuning:new("duration",1,"Weapon lifetime",
            [new("ICC_221","lifesteal_duration",duration)],new(),FirstSeat:1));
        GameSession Open(long seed,string duration,IMatchLog log=null)
        {
            var session=new GameSession(Guid.NewGuid(),mode,RulesetIdentity.Wild,seed,rogue,factory,log,Policy(duration));
            session.Join(mage);
            return session;
        }
        const int seed = 2;
        var dir=Directory.CreateTempSubdirectory("arena-weapon-");
        try
        {
            var record = new MatchJournal(dir.FullName);
            foreach(var duration in new[]{"default","turn","weapon"})
            {
                var game=Open(seed,duration,record);
                StateSnapshotDto Read(int who)=>game.BuildSnapshot(who);
                int life()=>Read(1).PlayerView.Own.Hero.Health;
                int step=0;
                void Act(int who,ClientActionKind kind,int source=0,int target=0)
                {
                    var view=Read(who);
                    var allowed=view.LegalActions.FirstOrDefault(a=>a.Kind==kind &&
                        (source==0||a.SourceEntityId==source) && (target==0||a.TargetEntityId==target));
                    if(allowed==null)throw new Exception($"Missing {kind} for {who} at {step} {view.Phase}, turn {view.Turn}");
                    var reply=game.ApplyAction(who,"weapon-"+(++step),view.Version,allowed.Intent());
                    if(!reply.Accepted || reply.Duplicate)throw new Exception($"failed action {kind}: {reply.RejectionCode}");
                }
                void Pass(int seat)=>Act(seat,ClientActionKind.EndTurn);
                Act(1,ClientActionKind.Mulligan);
                Act(2,ClientActionKind.Mulligan);
                Pass(1);Pass(2);
                Act(1,ClientActionKind.HeroPower);
                int weapon=Read(1).PlayerView.Own.Weapon?.EntityId??throw new Exception("rogue did not equip dagger");
                Pass(1);
                Act(2,ClientActionKind.HeroPower,target:Read(2).PlayerView.Opponent.Hero.EntityId);
                Pass(2);
                if (life()!=29) throw new Exception("hero must have taken one point of damage");
                var spell=Read(1).PlayerView.Hand.First(c=>c.CardId=="ICC_221");
                if (spell.Cost!=1 || spell.Text!=(duration=="turn"?"在本回合中，你的武器获得吸血。":"使你的武器获得吸血。"))
                    throw new Exception("authority sent incorrect cost or text: "+spell.Text);
                int poison=spell.EntityId;
                Act(1,ClientActionKind.PlayCard,poison);
                Pass(1);
                Act(2,ClientActionKind.HeroPower,target:Read(2).PlayerView.Opponent.Hero.EntityId);
                Pass(2);
                if(life()!=28)throw new Exception("unexpected pre-attack health");
                Act(1,ClientActionKind.Attack,target:Read(1).PlayerView.Opponent.Hero.EntityId);
                int healed=life();
                if(healed!=(duration=="turn"?28:29))throw new Exception($"wrong cross-turn healing {duration} life {healed}");
                Act(1,ClientActionKind.HeroPower);
                if(Read(1).PlayerView.Own.Weapon is not { } replacement || replacement.EntityId==weapon)
                    throw new Exception("dagger was not replaced");
                Pass(1);Pass(2);
                Act(1,ClientActionKind.Attack,target:Read(1).PlayerView.Opponent.Hero.EntityId);
                if(life()!=healed)throw new Exception("lifesteal leaked onto replacement weapon");
                Act(1,ClientActionKind.Concede);
                var replay=MatchJournal.Verify(record.PathFor(game.MatchId),factory);
                if(replay.Version!=game.Version || replay.BuildSnapshot(1).PublicHash!=Read(1).PublicHash)
                    throw new Exception("weapon replay drift");
                Console.WriteLine($"PASS ICC_221 {duration}, seed={seed}, {step} legal actions, HP 28 -> {healed}, replacement unchanged, verified replay");
            }
            if (exportPath!=null)
            {
                // Test executable only. A regular check or launcher never creates a deck file.
                using var file=new FileStream(exportPath,FileMode.CreateNew,FileAccess.Write,FileShare.None);
                using var writer=new StreamWriter(file,new System.Text.UTF8Encoding(false)){NewLine="\n"};
                writer.WriteLine("# 自愿导入，狂野模式。只为验证武器吸血，不参与常规初始化。");
                writer.WriteLine("### 武器持续测试 · 潜行者");
                writer.WriteLine(firstCode);
                writer.WriteLine("### 英雄技能对照 · 法师");
                writer.WriteLine(secondCode);
            }
        }
        finally{dir.Delete(true);}
    }
}
