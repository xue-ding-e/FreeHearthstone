using SabberStoneCore.Actions;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SoloStone.Server.Core;
using SoloStone.Server.Protocol;
using SoloStone.Server.Rules;

internal static class PersonalRulesProof
{
    internal static void Run(RulesetCatalog catalog)
    {
        var mode=MatchMode.WildRanked;
        var d=catalog.Presets(mode).First();
        PlayerSeatSetup Player(string id)=>new(id,id,d.HeroId,d.Cards,d.Sideboards);
        var requested=new RoomRulesDto(Profile:"weapon",Tuning:new("weapon",1,"武器吸血",
            [new("ICC_221","lifesteal_duration","weapon")],new()));
        var normal=RulesetCatalog.Configured(mode,new());
        var optOut = new RoomRulesDto(Profile:"timed",Tuning:new("timed",1,"限本回合",
            [new("ICC_221","lifesteal_duration","turn")],new()));
        var timed=RulesetCatalog.Configured(mode,optOut);
        RoomInfoDto Info(string version,RoomRulesDto settings)=>new("m","wild_ranked","wild",settings,"engine",version);
        if (!normal.LastingPoison || timed.LastingPoison ||
            !RulesetCatalog.BoardUsesLastingPoison(Info(normal.DataVersion,new())) ||
            RulesetCatalog.BoardUsesLastingPoison(Info(normal.DataVersion,optOut)) ||
            RulesetCatalog.BoardUsesLastingPoison(Info("black-empire-37.2-wild-v3",new())) ||
            !RulesetCatalog.BoardUsesLastingPoison(Info("black-empire-37.2-wild-v3",requested)))
            throw new Exception("board text and selected duration must match the host");
        var variant=RulesetCatalog.Configured(mode,requested);
        Game GameWith(FormatConfig format)=>SabberStoneRuleEngine.Start(format,1079,Player("a"),Player("b")).Game;
        var a=GameWith(normal);
        var b=GameWith(variant);
        static Weapon Apply(Game game)
        {
            var who=game.Player1;
            var weapon=(Weapon)Entity.FromCard(who,Cards.FromId("CS2_106"));
            who.Hero.AddWeapon(weapon);
            var spell=(IPlayable)Entity.FromCard(who,Cards.FromId("ICC_221"));
            Generic.AddEnchantmentBlock(game,Cards.FromId("ICC_221e"),spell,weapon);
            if(!weapon.HasLifeSteal)throw new Exception("effect absent");
            return weapon;
        }
        var wa=Apply(a);var wb=Apply(b);
        var copy=b.Clone(resetRandomSeed:false,history:true);
        a.MainCleanUp();b.MainCleanUp();copy.MainCleanUp();
        if(!wa.HasLifeSteal||!wb.HasLifeSteal||!((Weapon)copy.IdEntityDic[wb.Id]).HasLifeSteal)
            throw new Exception("duration scoped to original weapon in normal, modified and cloned worlds");
        if(!Cards.FromId("ICC_221e").Power.Enchant.IsOneTurnEffect)throw new Exception("shared definition changed");
        var again=GameWith(normal);var wc=Apply(again);again.MainCleanUp();
        var separate=GameWith(timed);var oneTurn=Apply(separate);separate.MainCleanUp();
        if(!wc.HasLifeSteal || oneTurn.HasLifeSteal || !wa.HasLifeSteal)throw new Exception("cross-room mutation");
        bool refused=false;
        try {RulesetCatalog.Configured(MatchMode.StandardRanked,requested);}
        catch (MatchException ex) when(ex.Code=="unsupported_effect"){refused=true;}
        if(!refused)throw new Exception("wrong format accepted");
        Console.WriteLine("PASS ICC_221 weapon-only lifespan, default, copy, re-created default, blocked wrong format");
    }
}
