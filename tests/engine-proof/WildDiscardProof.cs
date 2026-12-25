using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static partial class MonsterHuntHeroesProof
{
    [GroupProof("wild-discard")]
    internal static void VerifyWildDiscard()
    {
        var g=HeroFight("HERO_07",wildPool:true);
        var p=g.Player1;
        for(int i=1;i<=10;i++)
        {
            var boar=PutOnBoard(p,"SW_075");
            boar.ToBeDestroyed=true;
            g.DeathProcessingAndAuraUpdate();
            Check(i<10 ? p.Hero.Weapon==null : p.Hero.Weapon?.Card.Id=="SW_075t","exact boar threshold "+i);
        }
        p.Opponent.BaseMana=8;
        p.Opponent.UsedMana=3;
        Check(g.Process(HeroAttackTask.Any(p,p.Opponent.Hero)) && p.Opponent.BaseMana==0 && p.Opponent.UsedMana==0 &&
            p.Opponent.Hero.Damage==15 && p.Hero.Weapon.Durability==2,"weapon hit destroys crystals only after attack");
        Console.WriteLine("PASS SW_075 and SW_075t threshold, damage, crystals");
        foreach(int count in new[]{4,5,7})
        {
            g=HeroFight("HERO_07",wildPool:true);
            p=g.Player1;
            for(int i=0;i<count;i++) PutOnBoard(p,"CS2_231");
            PlayCard(g,p,PlayToHand(p,"CS3_002"),p.BoardZone.FirstInteractable);
            Check(p.BoardZone.CountInteractable(m=>m.Card.Id=="CS3_002t")== (count>=5?1:0),
                "ritual uses count before sacrifice even on a full board "+count);
        }
        g=HeroFight("HERO_07",wildPool:true);
        p=g.Player1;
        var targets=Enumerable.Range(0,4).Select(_=>PutOnBoard(p.Opponent,"CS2_200")).ToArray();
        PlayCard(g,p,PlayToHand(p,"MIS_027"),targets[0]);
        Check(targets.Select(v=>v.Damage).SequenceEqual(new[]{2,3,4,5}),"one direction with fixed physical adjacency");
        Console.WriteLine("PASS CS3_002 and MIS_027");
        g=HeroFight("HERO_07",p1Deck:Enumerable.Repeat("CS2_231",12).ToArray(),wildPool:true);
        p=g.Player1;
        var fuel=PlayToHand(p,"WW_441");
        var victim=PutOnBoard(p.Opponent,"CS2_200");
        int before=p.DeckZone.Count;
        PlayCard(g,p,PlayToHand(p,"TTN_463"));
        Check(p.DiscardedEntities.Contains(fuel.Id) && victim.Damage==3 && p.DeckZone.Count==before-2,
            $"highest-cost discard/trigger before area hit, {victim.Damage} damage, {before-p.DeckZone.Count} draws");
        before=p.DeckZone.Count;
        PlayCard(g,p,PlayToHand(p,"WW_441"));
        Check(p.DeckZone.Count==before-2,"ordinary cast draws exactly two");
        Console.WriteLine("PASS TTN_463 and WW_441 cast and discard");
        {
            g=HeroFight("HERO_07",wildPool:true); p=g.Player1;
            var bottom=Entity.FromCard(p,Cards.FromId("WW_441"));
            p.DeckZone.Add(bottom,0);
            var selected=p.DeckZone[1];
            var third=p.DeckZone[2];
            int start=p.DeckZone.Count;
            PlayCard(g,p,PlayToHand(p,"WW_092"));
            var d=g.GetPendingDecisions().Single();
            Check(d.Options.Count==3 && g.TryAnswer(new DecisionAnswer(d.Id,d.ControllerId,new[]{d.Options[1].OptionId}),out _),
                "choose from bottom, including multiple copies");
            Check(selected.Zone==p.HandZone && bottom.Zone==p.GraveyardZone && third.Zone==p.GraveyardZone &&
                start-p.DeckZone.Count==5,"bottom draw, two destroyed cards, two additional draws");
        }
        foreach(int count in new[]{0,1,4})
        {
            g=HeroFight("HERO_07",wildPool:true); p=g.Player1;
            PlayCard(g,p,PlayToHand(p,"WON_103"));
            foreach(var card in p.HandZone.ToArray())p.GraveyardZone.Add(p.HandZone.Remove(card));
            for(int i=0;i<count;i++)PlayToHand(p,"CS2_231");
            var task=p.Options().OfType<ActivateLocationTask>().Single();
            Check(g.Process(task),"location activation when hand count="+count);
            if(p.Choice!=null)
            {
                var d=g.GetPendingDecisions().Single();
                Check(d.Options.Count==Math.Min(count,3) && g.TryAnswer(new DecisionAnswer(d.Id,d.ControllerId,new[]{d.Options[0].OptionId}),out _),
                    "choose at most three real hand entities");
            }
            Check(p.HandZone.Count==Math.Max(0,count-1)+2 &&
                p.DiscardedEntities.Count()==Math.Min(1,count),"discard then draw, including empty hand "+count);
        }
        Console.WriteLine("PASS WW_092, WW_441 destroy and WON_103 physical selection, empty hand");
    }
}
