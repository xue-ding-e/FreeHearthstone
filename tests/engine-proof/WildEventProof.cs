using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;

internal static partial class MonsterHuntHeroesProof
{
    [GroupProof("wild-event")]
    internal static void VerifyWildEvent()
    {
        foreach(int n in Enumerable.Range(103,6))
        {
            string id="BE_EVENT_"+n;
            // BE_EVENT_104/105 are admitted by the special-tail batch (holding watcher + complete corrupted pool;
            // played-an-Old-God condition + Yogg-Saron's Wheel of Fate with DMF_004 and DMF_004t1..t6).
            Check(WildCatalog.IsPrinting(Cards.FromId(id)) && WildCatalog.IsConstructed(id),
                "event printing and admission "+id);
        }
        foreach(int choice in new[]{0,1})
        {
            var g=HeroFight("HERO_07",wildPool:true);
            var c=g.Player1;
            var initial=c.HandZone.ToArray();
            PlayCard(g,c,PlayToHand(c,"BE_EVENT_103"));
            var pair=c.HandZone.Except(initial).ToArray();
            Check(pair.Length==2,"pair draw");
            PlayCard(g,c,pair[choice]);
            Check(c.DiscardedEntities.Contains(pair[1-choice].Id) && c.HandZone.SequenceEqual(initial),
                "only other physical draw discarded "+choice);
        }
        foreach (bool warrior in new[] { false, true })
        foreach (bool paid in new[] { false, true })
        {
            var deck=Enumerable.Repeat("CS2_182",12).ToArray();
            if (paid && !warrior) deck[0]="BE_013";
            var g=HeroFight(warrior?"HERO_01":"HERO_06",p1Deck:deck,wildPool:true);
            var c=g.Player1;
            c.Hero.Armor=paid?4:2;
            var play=PlayToHand(c,warrior?"BE_EVENT_107":"BE_EVENT_106");
            c.BaseMana=6;
            c.UsedMana=0;
            Check(g.Process(c.Options().First(t=>t.Source?.Id==play.Id)),"event crystal/armor cast");
            Check(warrior ? c.Hero.Armor==(paid?1:2) : c.BaseMana==7 && c.RemainingMana==2, "armor and empty mana");
            Check((c.Choice!=null)==paid,"conditional external ability "+play.Card.Id);
            if(!paid)continue;
            var pending=g.GetPendingDecisions().Single();
            Check(pending.Options.Count==4 && g.TryAnswer(new DecisionAnswer(pending.Id,pending.ControllerId,
                new[]{pending.Options.First().OptionId}),out _),"activated ability");
            Check(CthunRules.Progress(c)==1 && c.Opponent.Hero.Damage==7, "ability ledger and damage");
        }
        {
            var g=HeroFight("HERO_03",wildPool:true);
            var p=g.Player1;
            var old=PlayToHand(p,"BE_013");
            var other=PlayToHand(p.Opponent,"BE_013");
            int n=p.DeckZone.Count;
            PlayCard(g,p,PlayToHand(p,"BE_EVENT_108"));
            Check(old.Cost==old.Card.Cost-2 && p.DeckZone.Count==n-2 && other.Cost==other.Card.Cost,"held old gods only");
            var newGod=PlayToHand(p,"BE_784");
            PlayCard(g,p,PlayToHand(p,"BE_EVENT_108"));
            Check(newGod.Cost==newGod.Card.Cost-4 && old.Cost==old.Card.Cost-4,"per-game stacking and future cards");
            Check(p.HandZone.Where(v=>v.Card.Id=="CS2_182").All(v=>v.Cost==v.Card.Cost),"ordinary cards unaffected");
        }
        Console.WriteLine("PASS 37.2 events, 6 collection, 6 effects (BE_EVENT_104/105 covered by special-tail)");
    }
}
