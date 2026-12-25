using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static partial class MonsterHuntHeroesProof
{
    [GroupProof("wild-shadow")]
    internal static void VerifyWildShadow()
    {
        Check(VerifiedReprints.Pairs.Count == 91 && VerifiedReprints.Pairs.All(row => {
            var card=Cards.FromId(row.Key);
            var source=Cards.FromId(row.Value);
            return card.Id!=source.Id && card.Identity==source.Identity && card.Power==source.Power &&
                WildCatalog.IsConstructed(card.Id) && card.PlayRequirements.OrderBy(p=>p.Key).SequenceEqual(source.PlayRequirements.OrderBy(p=>p.Key));
        }),"verified reprints retain their ids and inherit tested script and targeting");
        var g=HeroFight("HERO_09",wildPool:true);
        var p=g.Player1;
        var other=p.Opponent;
        PlayCard(g,p,PlayToHand(p,"SW_446"));
        var aura=p.BoardZone.Single();
        PlayCard(g,p,PlayToHand(p,"WON_062"));
        Check(p.Hero.Health==16 && other.Hero.Health==26,"reprinted battlecry and increased damage on both sides");
        aura.Silence();
        PlayCard(g,p,PlayToHand(p,"VAC_419"));
        Check(p.Hero.Health==12 && other.Hero.Health==22,"silence removes the aura");
        PlayCard(g,p,PlayToHand(p,"TOY_381"));
        Check(p.Hero.HeroPower.Cost==0 && other.Hero.HeroPower.Cost==2,"own power only");
        PlayCard(g,p,PlayToHand(p,"REV_290"));
        var location=p.BoardZone.GetLocations().Single();
        int n=p.DeckZone.Count;
        Check(g.Process(p.Options().OfType<ActivateLocationTask>().Single(t=>t.ActionTarget==aura))
            && aura.AttackDamage==3 && aura.Health==4 && p.DeckZone.Count==n-1 &&
            location.Durability==2 && !LocationRules.CanActivate(p,location,aura),"location buff, draw, charges, cooldown");
        Console.WriteLine("PASS SW_446, WON_062, TOY_381, REV_290 and 91 paired scripts");

        g=HeroFight("HERO_09",wildPool:true);
        p=g.Player1;
        other=p.Opponent;
        var shadow=Entity.FromCard(p,Cards.FromId("NX2_019"));
        p.DeckZone.Add(shadow,0);
        PlayCard(g,p,PlayToHand(p,"SW_444"));
        Check(shadow.Zone==p.DeckZone,"no prior damage");
        PlayCard(g,p,PlayToHand(p,"SW_012"));
        var victim=PutOnBoard(other,"CS2_200");
        PlayCard(g,p,PlayToHand(p,"VAC_419"));
        Check(victim.Damage==1 && p.Hero.Weapon.Durability==2 && other.Hero.Health==25,"shadow weapon ping");
        PlayCard(g,p,PlayToHand(p,"SW_444"));
        Check(shadow.Zone==p.HandZone,"shadow spell tutor after hero damage");
        var weak=PutOnBoard(other,"CS2_231");
        PlayCard(g,p,shadow,weak);
        Check(weak.Zone==other.GraveyardZone && other.Hero.Health==21 && p.Hero.Weapon.Durability==1,"lethal bonus and second ping");
        PlayCard(g,p,PlayToHand(p,"NX2_019"),victim);
        Check(other.Hero.Health==20 && p.Hero.Weapon==null,"non-lethal has no bonus and final charge consumed");
        Console.WriteLine("PASS SW_444, SW_012 and NX2_019");

        g=HeroFight("HERO_09",wildPool:true);
        p=g.Player1;
        for(int i=0;i<3;i++)p.DeckZone.Add(Entity.FromCard(p,Cards.FromId("VAC_419")),0);
        PlayCard(g,p,PlayToHand(p,"WW_331"));
        var seller=p.BoardZone.Single();
        PlayCard(g,p,PlayToHand(p,"GDB_310"));
        PlayCard(g,p,PlayToHand(p,"NX2_019"),seller);
        var oil=p.HandZone.Single(v=>v.Card.Id=="WW_331t");
        Check(TradeCardTask.IsValid(p,oil) && p.HandZone.Count(v=>v.Card.Id=="VAC_419")==2 &&
            p.Opponent.Hero.Damage==4,"tradeable token, spell power, spellburst");
        PlayCard(g,p,oil,p.Opponent.Hero);
        Check(p.Opponent.Hero.Damage==5 && p.HandZone.Count(v=>v.Card.Id=="VAC_419")==2,"zero base scales and spellburst spent");
        p.BoardZone.Single(m=>m.Card.Id=="GDB_310").Silence();
        g.DeathProcessingAndAuraUpdate();
        PlayCard(g,p,PlayToHand(p,"WW_331t"),p.Opponent.Hero);
        Check(p.Opponent.Hero.Damage==5,"zero base without spell power");
        Console.WriteLine("PASS WW_331, WW_331t and GDB_310");

        g=HeroFight("HERO_03",wildPool:true);
        p=g.Player1;
        var spell=PlayToHand(p,"VAC_460");
        var trade=PlayToHand(p,"DED_004");
        GiveMana(p);
        Check(g.Process(TradeCardTask.Any(p,trade)) && spell.Cost==1 && trade.Zone==p.DeckZone,"trade reduces held spell");
        PlayCard(g,p,PlayToHand(p,"RLK_573"),p.Opponent.Hero);
        PlayCard(g,p,spell,p.Opponent.Hero);
        Check(p.Opponent.Hero.Damage==3 && p.HandZone.Any(e=>e.Card.Id=="GAME_005"),"combo and coin");
        var big=PutOnBoard(p.Opponent,"CS2_200");
        PlayCard(g,p,PlayToHand(p,"DMF_519"),big);
        Check(big.Damage==2,"combo excludes itself and trade");
        g=HeroFight("HERO_03",p1Deck:Enumerable.Repeat("CS2_008",12).ToArray(),wildPool:true);
        p=g.Player1;
        var pirate=Entity.FromCard(p,Cards.FromId("NX2_050"));
        p.DeckZone.Add(pirate,0);
        PlayCard(g,p,PlayToHand(p,"TOY_510"));
        Check(pirate.Zone==p.HandZone && p.HandZone.Any(e=>e.Card.Id=="GAME_005"),"pirate conditional draw");
        p.DeckZone.Add(Entity.FromCard(p,Cards.FromId("CS2_231")),0);
        n=p.DeckZone.Count;
        PlayCard(g,p,PlayToHand(p,"DMF_515"));
        Check(p.DeckZone.Count==n-2 && p.HandZone.Any(e=>e.Card.Id=="CS2_231"),"combo tutors spell then minion");
        Console.WriteLine("PASS DED_004, RLK_573, VAC_460, DMF_519, TOY_510 and DMF_515");
    }
}
