using SabberStoneCore.Model;
using SabberStoneCore.Loader;
using SabberStoneCore.Enums;
using SabberStoneCore.Tasks.PlayerTasks;

internal static partial class MonsterHuntHeroesProof
{
    [GroupProof("constructed-repeat")]
    internal static void VerifyConstructedRepeat()
    {
        Check(Cards.FromId("DMF_058").AssetId==61450 && Cards.FromId("DMF_058").Implemented &&
            WildCatalog.IsConstructed("DMF_058") && !WildCatalog.IsAdmitted("DMF_058"),
            "DMF_058 must enter constructed, not historical booster pools");
        Check(ConstructedIds.DeckCard(102185)?.AssetId == 61450 &&
            Cards.FromId("DMF_058e") is { Implemented: true, AssetId: 61458 },
            "Solar Eclipse requires the same repeat actor for the historical printing");
        foreach (bool wait in new[]{false,true})
        {
            var g=HeroFight("HERO_06",wildPool:true);
            var c=g.Player1;
            PlayCard(g,c,PlayToHand(c,"DMF_058"));
            Check(c.AppliedEnchantments?.Count(e=>e.Card.Id=="DMF_058e")==1,"one next-spell charge");
            if(wait)
            {
                Check(g.Process(EndTurnTask.Any(c)) && g.Process(EndTurnTask.Any(c.Opponent)), "advance two turns");
            }
            else PlayCard(g,c,PlayToHand(c,"CS2_182"));
            int before=c.Opponent.Hero.Health;
            PlayCard(g,c,PlayToHand(c,"CS2_008"),c.Opponent.Hero);
            int after=c.Opponent.Hero.Health;
            Check(before-after==(wait?1:2),"repeat expires at end of turn and ignores minions");
            Check(c.AppliedEnchantments?.Any(e=>e.Card.Id=="DMF_058e")!=true,"charge consumed");
            PlayCard(g,c,PlayToHand(c,"CS2_008"),c.Opponent.Hero);
            Check(after-c.Opponent.Hero.Health==1,"second spell has no repeat");
            Console.WriteLine($"PASS DMF_058 expired={wait} delta={before-after} followUp=1");
        }
    }
}
