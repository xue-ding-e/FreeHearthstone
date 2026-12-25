using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static partial class MonsterHuntHeroesProof
{
    [GroupProof("wild-hand")]
    internal static void VerifyWildHand()
    {
        var g=HeroFight("HERO_03",wildPool:true);
        var p=g.Player1;
        var m=PutOnBoard(p,"CS2_200");
        m.Damage=2;
        int atk=m.AttackDamage, hp=m.Health;
        PlayCard(g,p,PlayToHand(p,"ETC_076"),m);
        var dancer=p.BoardZone.Single();
        Check(m.Zone==p.HandZone && dancer.Card.Id=="ETC_076t" && dancer.AttackDamage==atk &&
            dancer.Health==hp && dancer.Card.Rush,$"return stats n={dancer.Card.Id} hand={m.Zone==p.HandZone} printed={dancer.AttackDamage}/{dancer.Health} expected={atk}/{hp} rush={dancer.Card.Rush}");
        g=HeroFight("HERO_03",wildPool:true);
        p=g.Player1;
        m=PutOnBoard(p,"CS2_120");
        PlayCard(g,p,PlayToHand(p,"CS2_092"),m);
        atk=m.AttackDamage; hp=m.Health;
        PlayCard(g,p,PlayToHand(p,"ETC_076"),m);
        dancer=p.BoardZone.Single();
        Check(dancer.AttackDamage==atk && dancer.Health==hp && atk>m.Card.ATK, "retain stat buffs, not the original card");
        var door=PlayToHand(p,"REV_938");
        var enemy=PutOnBoard(p.Opponent,"CS2_120");
        enemy.ToBeDestroyed=true;
        g.DeathProcessingAndAuraUpdate();
        Check(door[GameTag.TAG_SCRIPT_DATA_NUM_1]==2,"opponent deaths ignored");
        dancer.ToBeDestroyed=true;
        g.DeathProcessingAndAuraUpdate();
        Check(door[GameTag.TAG_SCRIPT_DATA_NUM_1]==1,"first friendly death");
        PutOnBoard(p,"CS2_231").ToBeDestroyed=true;
        g.DeathProcessingAndAuraUpdate();
        Check(door.Card.Id=="REV_938t","second death transforms in hand");
        var spell=Entity.FromCard(p,Cards.FromId("RLK_573"));
        p.DeckZone.Add(spell,0);
        PlayCard(g,p,door);
        var pair=p.HandZone.Where(e=>e.Card.Id=="RLK_573").ToArray();
        Check(pair.Length==2 && !TemporaryRules.IsTemporary(spell) && pair.Count(TemporaryRules.IsTemporary)==1,
            "infused copy and original have independent lifetimes");
        Check(g.Process(EndTurnTask.Any(p)) && spell.Zone==p.HandZone && p.HandZone.Count(e=>e.Card.Id=="RLK_573")==1,
            "only temporary copy expires");
        Console.WriteLine("PASS ETC_076 and REV_938 with damage, infusion and temporary copy");
        g=HeroFight("HERO_03",wildPool:true);
        p=g.Player1;
        var summon=PlayToHand(p,"TOY_519");
        g.DeathProcessingAndAuraUpdate();
        int previous=summon.Cost;
        Generic.Draw(p);
        g.DeathProcessingAndAuraUpdate();
        Check(summon.Cost==previous-1,$"draw discount {previous} to {summon.Cost}, drawn={p.NumCardsDrawnThisTurn}");
        PlayCard(g,p,summon);
        Check(p.BoardZone.CountInteractable()==2 && p.BoardZone.Interactable.All(v=>v.Card.Cost==4),
            "two random four-cost bodies");
        var left=p.HandZone.Select(v=>v.Id).ToArray();
        var right=p.Opponent.HandZone.Select(v=>v.Id).ToArray();
        PlayCard(g,p,PlayToHand(p,"WC_017"));
        foreach(var side in new[]{p,p.Opponent})
            Check(side.HandZone.Count(v=>v.Card.Stealth||v.Card.IsRace(Race.PIRATE))==1 &&
                side.HandZone.Select(e=>e.Id).SequenceEqual(side==p?left:right),"transform one minion per player, keep the other hand slots");
        Console.WriteLine("PASS TOY_519 and WC_017");
        foreach(var id in new[]{"TSC_909","TSC_915"})
        {
            g=HeroFight("HERO_03",wildPool:true);
            p=g.Player1;
            var bottom=p.DeckZone[0];
            PlayCard(g,p,PlayToHand(p,id));
            var choice=g.GetPendingDecisions().Single();
            Check(p.Choice?.Choices.Count==3 && g.TryAnswer(new DecisionAnswer(choice.Id,choice.ControllerId,
                new[]{choice.Options[0].OptionId}),out _) && p.DeckZone.Last()==bottom, "dredge body "+id);
        }
        Console.WriteLine("PASS TSC_909 and TSC_915");
    }
}
