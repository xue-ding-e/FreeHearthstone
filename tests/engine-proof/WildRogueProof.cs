using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Tasks.PlayerTasks;

internal static partial class MonsterHuntHeroesProof
{
    [GroupProof("wild-rogue")]
    internal static void VerifyWildRogue()
    {
        foreach (var id in new[] { "BAR_318", "BAR_321", "WORK_005", "TSC_916", "JAM_022",
            "ETC_418", "ETC_075", "ETC_717", "TTN_922", "SCH_305", "SCH_623" })
            Check(WildCatalog.IsConstructed(id) && CardClassRules.IsAllowedInDeck(Cards.FromId(id),CardClass.ROGUE),
                "missing playable rogue printing " + id);

        foreach (bool combo in new[] { false, true })
        {
            var game = HeroFight("HERO_03", wildPool:true);
            var p = game.Player1;
            if (combo) PlayCard(game,p,PlayToHand(p,"CS2_182"));
            var victim = PutOnBoard(p.Opponent,"CS2_179");
            PlayCard(game,p,PlayToHand(p,"JAM_022"),victim);
            Check(victim.IsSilenced && victim.Damage == (combo ? 2 : 0), "silence before combo damage");
        }
        Console.WriteLine("PASS JAM_022 with and without combo");
        foreach (bool combo in new[] { false, true })
        {
            var game = HeroFight("HERO_03", wildPool:true);
            var p = game.Player1;
            if (combo) PlayCard(game,p,PlayToHand(p,"CS2_182"));
            var pick = p.DeckZone[1];
            int n = p.DeckZone.Count;
            PlayCard(game,p,PlayToHand(p,"TSC_916"));
            Check(p.Choice?.Choices.Count == 3 && p.DeckZone.Count == n, "dredge pauses before drawing");
            var d=game.GetPendingDecisions().Single();
            Check(game.TryAnswer(new DecisionAnswer(d.Id,d.ControllerId,new[]{d.Options[1].OptionId}),out var why),
                "choose physical copy " + why);
            Check(p.Choice == null && p.DeckZone.Count == n - (combo ? 1 : 0) &&
                (combo ? pick.Zone == p.HandZone : pick == p.DeckZone.Last()), "dredge order and conditional draw");
        }
        {
            var game=HeroFight("HERO_03",wildPool:true);
            var p=game.Player1;
            PlayCard(game,p,PlayToHand(p,"CS2_182"));
            foreach(var physical in p.DeckZone.ToArray())p.GraveyardZone.Add(p.DeckZone.Remove(physical));
            int hp=p.Hero.Health;
            PlayCard(game,p,PlayToHand(p,"TSC_916"));
            Check(p.Choice==null && !game.Resolution.HasSuspendedEffect && p.Hero.Health==hp-1,
                "empty dredge followed by one fatigue draw");
        }
        Console.WriteLine("PASS TSC_916 physical choice with and without combo, empty deck");
        {
            var game = HeroFight("HERO_03",p1Hand:new[]{"CS2_120","CS2_179","CS2_200"},wildPool:true);
            var p = game.Player1;
            var left = p.HandZone.Take(2).ToArray();
            var right = p.HandZone.Skip(2).ToArray();
            int n = p.DeckZone.Count;
            PlayCard(game,p,PlayToHand(p,"TTN_922"));
            Check(right.SequenceEqual(p.HandZone.Take(right.Length)) && p.HandZone.Count == right.Length + 3 &&
                p.DeckZone.Count == n - 1 && left.All(e=>e.Zone==p.HandZone || e.Zone==p.DeckZone),
                "shuffle only two leftmost and draw exactly three");
            var tool = Entity.FromCard(p,Cards.FromId("LOOT_542"));
            p.DeckZone.Add(tool,0);
            PlayCard(game,p,PlayToHand(p,"ETC_418"));
            Check(tool.Zone == p.HandZone, "tutor weapon from below other cards");
        }
        Console.WriteLine("PASS TTN_922 hand order, ETC_418 weapon draw");
        foreach (bool finale in new[] { false, true })
        {
            var game = HeroFight("HERO_03",wildPool:true);
            var p = game.Player1;
            PlayCard(game,p,PlayToHand(p,"LOOT_542"));
            var spell = PlayToHand(p,"ETC_075");
            p.UsedMana = p.BaseMana - spell.Cost - (finale ? 0 : 1);
            int n = p.DeckZone.Count;
            var task = p.Options().First(t=>t.Source?.Id==spell.Id);
            Check(game.Process(task) && p.DeckZone.Count==n-2 && p.Hero.Weapon.AttackDamage==(finale ? 3 : 1),
                "draw two then finale only after spending the last mana");
        }
        Console.WriteLine("PASS ETC_075 remaining mana");
        for (int turns = 0; turns <= 2; ++turns)
        {
            var game = HeroFight("HERO_03",wildPool:true);
            var p = game.Player1;
            PlayCard(game,p,PlayToHand(p,"LOOT_542"));
            var song = PlayToHand(p,"ETC_717");
            for (int turn=0;turn<turns;turn++)
                Check(game.Process(EndTurnTask.Any(p)) && game.Process(EndTurnTask.Any(p.Opponent)), "cycle hand");
            var current=p.HandZone.Single(c=>c.Card.Id=="ETC_717"||c.Card.Id=="ETC_717t");
            bool alt=turns==1;
            Check(current.Card.Id==(alt?"ETC_717t":"ETC_717"),"one form change per owner turn");
            var target=PutOnBoard(p.Opponent,"CS2_200");
            PlayCard(game,p,current,target);
            Check(target.Damage==(alt?3:1) && p.Hero.Weapon.AttackDamage==(alt?2:4),"damage and weapon bonus");
        }
        Console.WriteLine("PASS ETC_717 hand forms and weapon bonuses");
        {
            var game = HeroFight("HERO_03",wildPool:true);
            var p = game.Player1;
            var buff=PlayToHand(p,"BAR_321");
            GiveMana(p);
            Check(p.Options().All(o=>o.Source?.Id!=buff.Id),"no weapon, no poison");
            PlayCard(game,p,PlayToHand(p,"LOOT_542"));
            PlayCard(game,p,buff);
            PlayCard(game,p,PlayToHand(p,"BAR_318"));
            PlayCard(game,p,PlayToHand(p,"BAR_318"));
            PlayCard(game,p,PlayToHand(p,"WORK_005"));
            var weapon=p.Hero.Weapon;
            Check(weapon.AttackDamage==4 && weapon.Durability==5,"attack and durability attachments");
            int hp=p.Hero.Health, n=p.DeckZone.Count;
            var victim=PutOnBoard(p.Opponent,"CS2_200");
            Check(game.Process(HeroAttackTask.Any(p,victim)) && victim.Damage==4 && p.Hero.Health==hp && !p.Hero.IsImmune,
                "protection only while attacking");
            Check(p.DeckZone.Count==n-2 && weapon.Durability==4,"two draw attachments exactly once per attack");
            PlayCard(game,p,PlayToHand(p,"CS2_106"));
            var shuffled=(Weapon)p.DeckZone.Single(e=>e.Card.Id=="LOOT_542");
            Check(shuffled.Durability==5 && shuffled.AttackDamage==4 && WeaponAttachmentRules.Draws(shuffled)==2 &&
                WeaponAttachmentRules.Protected(shuffled),$"retained through deathrattle once, stats={shuffled.AttackDamage}/{shuffled.Durability}, effects={string.Join(",",shuffled.AppliedEnchantments?.Select(e=>e.Card.Id)??Array.Empty<string>())}, original={string.Join(",",weapon.AppliedEnchantments?.Select(e=>e.Card.Id)??Array.Empty<string>())}");
            Check(game.Process(EndTurnTask.Any(p)) && game.Process(EndTurnTask.Any(p.Opponent)), "return to owner");
            if (shuffled.Zone==p.DeckZone) Generic.Draw(p,shuffled);
            PlayCard(game,p,shuffled);
            int before=p.DeckZone.Count;
            Check(game.Process(HeroAttackTask.Any(p,p.Opponent.Hero)) && p.DeckZone.Count==before-2,"re-equipped attachments fire once");
        }
        Console.WriteLine("PASS BAR_318 BAR_321 WORK_005 LOOT_542 live, shuffled and re-equipped");
    }
}
