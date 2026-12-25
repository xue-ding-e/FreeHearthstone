using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static partial class MonsterHuntHeroesProof
{
    [GroupProof("wild-constructed")]
    internal static void VerifyWildConstructed()
    {
        {
            var g = HeroFight("HERO_01",wildPool:true);
            var c=g.Player1;
            PlayCard(g,c,PlayToHand(c,"TOY_518"));
            var trader=c.BoardZone.Single();
            Check(trader.AttackDamage==1,"no self-buff");
            PlayCard(g,c,PlayToHand(c,"VAC_938"));
            PlayCard(g,c,PlayToHand(c,"NX2_050"));
            var monkey=c.BoardZone.Single(m=>m.Card.Id=="VAC_938");
            var all=c.BoardZone.Single(m=>m.Card.Id=="NX2_050");
            Check(monkey.AttackDamage==3 && all.AttackDamage==2 && all.IsRace(Race.PIRATE) && all.IsRace(Race.DRAGON),
                $"summoned pirate and all-types both buffed: {monkey.AttackDamage}, {all.AttackDamage}, {all.IsRace(Race.PIRATE)}");
            int n=c.DeckZone.Count;
            PlayCard(g,c,PlayToHand(c,"ETC_372"));
            Check(c.DeckZone.Count==n-3,"two pirates plus all types count as two distinct minions");
            Check(g.Process(EndTurnTask.Any(c)) && g.Process(EndTurnTask.Any(c.Opponent)),"attack turn");
            int health=c.Opponent.Hero.Health;
            Check(g.Process(MinionAttackTask.Any(c,trader,c.Opponent.Hero)) && trader.AttackDamage==2 &&
                trader.Health==3 && c.Opponent.Hero.Health==health-2,"other pirate attack buff before damage");
            Check(g.Process(MinionAttackTask.Any(c,monkey,c.Opponent.Hero)) && monkey.AttackDamage==3,
                "attack bonus never applies to its source");
            Console.WriteLine("PASS NX2_050 TOY_518 VAC_938 ETC_372, type assignment and trigger order");
        }
        {
            var g=HeroFight("HERO_01",wildPool:true);
            var c=g.Player1;
            int n=c.DeckZone.Count;
            PlayCard(g,c,PlayToHand(c,"ETC_372"));
            Check(c.DeckZone.Count==n-1,"empty board still draws one");
            PlayCard(g,c,PlayToHand(c,"TTN_710"));
            PlayCard(g,c,PlayToHand(c,"WON_366"));
            PlayCard(g,c,PlayToHand(c,"CORE_CS2_231"));
            Check(c.BoardZone.AnyInteractable(m=>m.IsRace(Race.TOTEM)) && c.BoardZone.AnyInteractable(m=>m.AttackDamage==6) &&
                c.BoardZone.AnyInteractable(m=>m.IsRace(Race.UNDEAD)) && MenagerieCount(c)==2, "printed minion types");
        }
        {
            var g=HeroFight("HERO_03",wildPool:true);
            var c=g.Player1;
            PlayCard(g,c,PlayToHand(c,"DEEP_014"));
            for(int attack=0;attack<2;attack++)
            {
                int n=c.DeckZone.Count;
                Check(g.Process(HeroAttackTask.Any(c,c.Opponent.Hero)) && c.DeckZone.Count==n-1,"weapon draw incl. last durability");
                if (attack==0) Check(g.Process(EndTurnTask.Any(c)) && g.Process(EndTurnTask.Any(c.Opponent)),"second turn");
            }
            Check(c.Hero.Weapon==null,"weapon depleted");
        }
        {
            var g=HeroFight("HERO_01",wildPool:true);
            var c=g.Player1;
            for(int i=0;i<2;i++) c.DeckZone.Add(Entity.FromCard(c,Cards.FromId("CS2_179")),0);
            PlayCard(g,c,PlayToHand(c,"TOY_605"));
            Check(c.HandZone.Count(e=>e.Card.Id=="CS2_179")==2,"taunt-only draw");
            var last=c.DeckZone.Take(5).ToArray();
            var rest=c.DeckZone.Skip(5).ToArray();
            PlayCard(g,c,PlayToHand(c,"TSC_940"));
            var d=g.GetPendingDecisions().Single();
            Check(g.TryAnswer(new DecisionAnswer(d.Id,d.ControllerId,new[]{d.Options.First().OptionId}),out var why),
                "choose after discount "+why);
            Check(c.DeckZone.Last()==last[0] && last.All(e=>e.Cost==Math.Max(0,e.Card.Cost-3)) &&
                rest.All(e=>e.Cost==e.Card.Cost),"only bottom five discounted before dredging");
        }
        {
            var g=HeroFight("HERO_09",wildPool:true);
            var c=g.Player1;
            int own=c.Hero.Health,other=c.Opponent.Hero.Health;
            PlayCard(g,c,PlayToHand(c,"VAC_419"));
            Check(c.Hero.Health==own-4 && c.Opponent.Hero.Health==other-4,"damage both heroes");
            var victim=PutOnBoard(c,"CS2_120");
            var target=PutOnBoard(c.Opponent,"CS2_200");
            PlayCard(g,c,PlayToHand(c,"BAR_910"),victim);
            Check(victim.Zone==c.GraveyardZone && target.Damage==2,"friendly sacrifice and opposing board damage");
        }
        Console.WriteLine("PASS DEEP_014 TOY_605 VAC_419 TSC_940 BAR_910 TTN_710 WON_366 CORE_CS2_231");
        static int MenagerieCount(Controller c)=>SabberStoneCore.CardSets.Client.Sets.MenagerieMug.DifferentTypes(c);
    }
}
