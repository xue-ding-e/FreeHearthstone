using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;

/// <summary>
/// Runtime proofs for WildAlteracBatch2 (second slice of AV/ONY cards). Runs as part of --alterac-batch-only.
/// </summary>
internal static partial class AlteracBatchProof
{
    private static readonly (string Id, int Dbf, CardType Type, CardClass Class, int Cost, int Atk, int Health)[] Batch2Cards =
    {
        ("AV_114", 67871, CardType.MINION, CardClass.MAGE, 1, 2, 2),
        ("AV_116", 67874, CardType.SPELL, CardClass.MAGE, 4, 0, 0),
        ("AV_121", 70219, CardType.MINION, CardClass.NEUTRAL, 1, 1, 3),
        ("AV_122", 70220, CardType.MINION, CardClass.NEUTRAL, 2, 2, 3),
        ("AV_123", 70221, CardType.MINION, CardClass.NEUTRAL, 2, 3, 2),
        ("AV_124", 70223, CardType.MINION, CardClass.NEUTRAL, 3, 2, 5),
        ("AV_131", 70234, CardType.MINION, CardClass.NEUTRAL, 5, 3, 3),
        ("AV_132", 70235, CardType.MINION, CardClass.NEUTRAL, 8, 8, 8),
        ("AV_138", 70243, CardType.MINION, CardClass.NEUTRAL, 3, 4, 2),
        ("AV_139", 70244, CardType.MINION, CardClass.NEUTRAL, 8, 3, 5),
        ("AV_141t", 70255, CardType.MINION, CardClass.NEUTRAL, 10, 8, 8),
        ("AV_142t", 70257, CardType.MINION, CardClass.NEUTRAL, 1, 1, 1),
        ("AV_209", 67204, CardType.WEAPON, CardClass.DEMONHUNTER, 1, 1, 3),
        ("AV_212", 67210, CardType.SPELL, CardClass.MAGE, 2, 0, 0),
        ("AV_215", 67217, CardType.MINION, CardClass.NEUTRAL, 5, 3, 7),
        ("AV_222", 67237, CardType.MINION, CardClass.NEUTRAL, 5, 3, 4),
        ("AV_223", 67239, CardType.MINION, CardClass.NEUTRAL, 4, 4, 4),
        ("AV_238", 67375, CardType.MINION, CardClass.NEUTRAL, 2, 4, 2),
        ("AV_244", 67574, CardType.WEAPON, CardClass.HUNTER, 2, 2, 2),
        ("AV_264", 67892, CardType.SPELL, CardClass.DEMONHUNTER, 5, 0, 0),
        ("AV_285", 70107, CardType.SPELL, CardClass.WARLOCK, 3, 0, 0),
        ("AV_286", 70118, CardType.MINION, CardClass.WARLOCK, 6, 3, 7),
        ("AV_315", 67759, CardType.SPELL, CardClass.PRIEST, 3, 0, 0),
        ("AV_329", 70025, CardType.SPELL, CardClass.PRIEST, 2, 0, 0),
        ("AV_338", 70260, CardType.SPELL, CardClass.PALADIN, 3, 0, 0),
        ("AV_340", 70261, CardType.MINION, CardClass.PALADIN, 8, 9, 7),
        ("AV_344", 72807, CardType.SPELL, CardClass.PALADIN, 4, 0, 0),
        ("AV_401", 70400, CardType.MINION, CardClass.NEUTRAL, 2, 2, 2),
        ("AV_402", 70488, CardType.WEAPON, CardClass.ROGUE, 2, 2, 2),
        ("AV_565", 73459, CardType.MINION, CardClass.WARRIOR, 4, 3, 5),
        ("AV_711", 70203, CardType.MINION, CardClass.ROGUE, 3, 3, 3),
        ("ONY_001", 71226, CardType.MINION, CardClass.NEUTRAL, 5, 3, 6),
        ("ONY_002", 71227, CardType.MINION, CardClass.NEUTRAL, 4, 4, 5),
        ("ONY_009", 71232, CardType.MINION, CardClass.HUNTER, 5, 4, 4),
        ("ONY_010", 71233, CardType.SPELL, CardClass.HUNTER, 2, 0, 0),
        ("ONY_014", 71237, CardType.SPELL, CardClass.DEMONHUNTER, 2, 0, 0),
        ("ONY_017", 71240, CardType.SPELL, CardClass.PRIEST, 3, 0, 0),
        ("ONY_020", 71244, CardType.MINION, CardClass.PALADIN, 3, 1, 5),
        ("ONY_026", 71252, CardType.MINION, CardClass.PRIEST, 4, 4, 4),
        ("ONY_027", 71253, CardType.SPELL, CardClass.PALADIN, 2, 0, 0),
        ("ONY_035", 71295, CardType.MINION, CardClass.WARLOCK, 5, 6, 6),
    };

    private static readonly (string Id, int Dbf)[] Batch2Tokens =
    {
        ("AV_114e", 67872), ("AV_121e", 71423), ("AV_131e", 74919), ("AV_139e", 70251), ("AV_142e", 71427),
        ("AV_142e2", 71428), ("AV_142e3", 71429), ("AV_142e4", 71430), ("AV_212e", 67285), ("AV_244e", 67814),
        ("AV_315e2", 67869), ("AV_329e", 70029), ("AV_329e2", 79572), ("AV_338e", 74887), ("AV_338e2", 74888),
        ("AV_344e", 72819), ("AV_401e", 70403), ("ONY_002e", 74940), ("ONY_014e", 71260),
        ("ONY_020e", 71256), ("ONY_027e", 71663),
    };

    private static void HeroAttack(Game game, Hero hero, ICharacter target)
    {
        hero.IsExhausted = false;
        Check(hero.AttackDamage > 0 && !hero.IsFrozen, "fixture: hero can attack");
        Check(game.Process(HeroAttackTask.Any(hero.Controller, target)), "hero attack accepted -> " + target.Card.Id);
    }

    private static void RunMore()
    {
        RunCase(Registration2, "registration (second slice)");
        RunCase(ShiveringSorceress, "AV_114 Shivering Sorceress");
        RunCase(ArcaneBrilliance, "AV_116 Arcane Brilliance");
        RunCase(Lokholar, "AV_141t Lokholar the Ice Lord");
        RunCase(Ivus, "AV_142t Ivus, the Forest Lord");
        RunCase(Vanndar, "AV_223 Vanndar Stormpike");
        RunCase(GearGrubber, "ONY_002 Gear Grubber");
        RunCase(FullBlownEvil, "AV_285 Full-Blown Evil");
        RunCase(Felwalker, "AV_286 Felwalker");
        RunCase(Bless, "AV_329 Bless");
        RunCase(HoldTheBridge, "AV_338 Hold the Bridge");
        RunCase(KeenReflex, "ONY_014 Keen Reflex");
        RunCase(RingOfCourage, "ONY_027 Ring of Courage");
        RunCase(AbominableLieutenant, "AV_139 Abominable Lieutenant");
        RunCase(SpammyArcanist, "AV_222 Spammy Arcanist");
        RunCase(Gankster, "AV_238 Gankster");
        RunCase(SigilOfReckoning, "AV_264 Sigil of Reckoning");
        RunCase(StormpikeQuartermaster, "AV_401 Stormpike Quartermaster");
        RunCase(DoubleAgent, "AV_711 Double Agent");
        RunCase(GrimtotemBountyHunter, "AV_138 Grimtotem Bounty Hunter");
        RunCase(DunBaldarBridge, "AV_344 Dun Baldar Bridge");
        RunCase(OnyxianWarder, "ONY_001 Onyxian Warder");
        RunCase(PetCollector, "ONY_009 Pet Collector");
        RunCase(HornOfWrathion, "ONY_017 Horn of Wrathion");
        RunCase(StormwindAvenger, "ONY_020 Stormwind Avenger");
        RunCase(LightmawNetherdrake, "ONY_026 Lightmaw Netherdrake");
        RunCase(SpawnOfDeathwing, "ONY_035 Spawn of Deathwing");
        RunCase(GnomePrivate, "AV_121 Gnome Private");
        RunCase(Corporal, "AV_122 Corporal");
        RunCase(SneakyScout, "AV_123 Sneaky Scout");
        RunCase(DirewolfCommander, "AV_124 Direwolf Commander");
        RunCase(KnightCaptain, "AV_131 Knight-Captain");
        RunCase(TrollCenturion, "AV_132 Troll Centurion");
        RunCase(FranticHippogryph, "AV_215 Frantic Hippogryph");
        RunCase(AxeBerserker, "AV_565 Axe Berserker");
        RunCase(Brasswing, "AV_340 Brasswing");
        RunCase(DreadprisonGlaive, "AV_209 Dreadprison Glaive");
        RunCase(Bloodseeker, "AV_244 Bloodseeker");
        RunCase(TheLobotomizer, "AV_402 The Lobotomizer");
        RunCase(SiphonMana, "AV_212 Siphon Mana");
        RunCase(Deliverance, "AV_315 Deliverance");
        RunCase(DragonbaneShot, "ONY_010 Dragonbane Shot");
    }

    private static void Registration2()
    {
        Check(Batch2Cards.Length == 41, "41 collectible cards in the second slice");
        foreach (var row in Batch2Cards)
        {
            var card = Cards.FromId(row.Id);
            Check(card != null && card.Implemented, row.Id + " is implemented");
            Check(card.AssetId == row.Dbf, row.Id + " DBF matches " + row.Dbf);
            Check(card.Type == row.Type && card.Class == row.Class && card.Cost == row.Cost,
                row.Id + " printed type/class/cost");
            if (row.Type == CardType.MINION || row.Type == CardType.WEAPON)
                Check(card.ATK == row.Atk && card.Health == row.Health, row.Id + " printed stats");
            Check((int)card.Set == Alterac, row.Id + " belongs to Alterac Valley set 1626");
            Check(card.ExcludeFromLegacyRandomPools, row.Id + " excluded from legacy random pools");
            Check(WildCatalog.IsConstructed(row.Id), row.Id + " is Wild deck legal");
        }
        foreach (var row in Batch2Tokens)
        {
            var card = Cards.FromId(row.Id);
            Check(card != null && card.Implemented && card.AssetId == row.Dbf, row.Id + "/" + row.Dbf + " token registered");
            Check(!card.Collectible, row.Id + " is a non-collectible token/enchantment");
        }
        Check(Cards.FromId("AV_264")[SabberStoneCore.Actions.SigilRules.Sigil] == 1, "AV_264 carries printed Sigil tag");
        Check(Cards.FromId("AV_285")[GameTag.NON_KEYWORD_ECHO] == 1, "AV_285 carries printed Repeatable-this-turn tag");
    }

    // ------------------------------------------------------------------ cost / deck / hand

    private static void ShiveringSorceress()
    {
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        ClearHand(p);
        var fireball = ToHand(p, "CS2_029"); // 4
        var frostbolt = ToHand(p, "CS2_024"); // 2
        var arcane = ToHand(p, "CS2_023"); // 3
        var yeti = ToHand(p, "CS2_182");
        Play(g, p, "AV_114");
        Check(fireball.Cost == 3, "highest-Cost spell (Fireball 4) costs (1) less");
        Check(frostbolt.Cost == 2 && arcane.Cost == 3 && yeti.Cost == 4, "other spells and minion are unchanged");

        var g2 = NewGame(CardClass.MAGE);
        var p2 = g2.Player1;
        ClearHand(p2);
        var fireA = ToHand(p2, "CS2_029");
        var fireB = ToHand(p2, "CS2_029");
        var frost = ToHand(p2, "CS2_024");
        Play(g2, p2, "AV_114");
        Check(fireA.Cost + fireB.Cost == 7 && Math.Max(fireA.Cost, fireB.Cost) == 4 && Math.Min(fireA.Cost, fireB.Cost) == 3
            && frost.Cost == 2, "tied highest-Cost spells: exactly one gets the discount");

        var g3 = NewGame(CardClass.MAGE);
        var p3 = g3.Player1;
        ClearHand(p3);
        ToHand(p3, "CS2_182");
        Play(g3, p3, "AV_114");
        Check(p3.HandZone.Single().Cost == 4, "no spell in hand: nothing happens");
    }

    private static void ArcaneBrilliance()
    {
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        ClearHand(p);
        SetDeck(p, "CS2_032", "EX1_354", "GVG_033", "EX1_279", "CS2_029", "CS2_182"); // 7,8,9,10,4, minion
        Play(g, p, "AV_116");
        var hand = p.HandZone.Select(h => h.Card.Id).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        Check(hand.SequenceEqual(new[] { "CS2_032", "EX1_279", "EX1_354", "GVG_033" }),
            "adds a copy of the 7, 8, 9 and 10-Cost spells in deck to hand");
        Check(p.DeckZone.Count == 6, "originals stay in the deck");

        var g2 = NewGame(CardClass.MAGE);
        var p2 = g2.Player1;
        ClearHand(p2);
        SetDeck(p2, "CS2_032", "CS2_029"); // only a 7-Cost spell and a 4-Cost spell
        Play(g2, p2, "AV_116");
        Check(p2.HandZone.Count == 1 && p2.HandZone.Single().Card.Id == "CS2_032" && p2.DeckZone.Count == 2,
            "missing Costs contribute no copy; only the 7-Cost spell is copied");
    }

    private static void Lokholar()
    {
        var g = NewGame();
        var p = g.Player1;
        ClearHand(p);
        var lokholar = ToHand(p, "AV_141t");
        Check(lokholar.Cost == 10, "at 30 Health Lokholar costs (10)");
        p.Hero.Damage = 15; // Health 15
        g.AuraUpdate();
        Check(p.Hero.Health == 15 && lokholar.Cost == 5, "at 15 Health it costs (5) less ((5))");
        p.Hero.Damage = 16; // Health 14
        g.AuraUpdate();
        Check(p.Hero.Health == 14 && lokholar.Cost == 5, "at 14 Health it still costs (5)");
        p.Hero.Damage = 14; // Health 16
        g.AuraUpdate();
        Check(p.Hero.Health == 16 && lokholar.Cost == 10, "at 16 Health it costs (10) again");
        Check(lokholar.Card[GameTag.RUSH] == 1 && lokholar.Card[GameTag.WINDFURY] == 1, "printed Rush and Windfury");
    }

    private static void Ivus()
    {
        bool sawCrystal = false, sawRush = false, sawShield = false, sawTaunt = false;
        for (int seed = 1; seed <= 16; seed++)
        {
            var g = NewGame(seed: seed);
            var p = g.Player1;
            ClearHand(p);
            var ivus = ToHand(p, "AV_142t");
            p.BaseMana = 3; p.UsedMana = 0; p.TemporaryMana = 0;
            var option = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == ivus.Id);
            Check(option != null && g.Process(option), "seed " + seed + ": Ivus is playable for (1) mana");
            var body = p.BoardZone.Single(m => m.Card.Id == "AV_142t");
            Check(p.RemainingMana == 0, "seed " + seed + ": the rest of the Mana (2) is spent");
            int crystals = (body.AttackDamage - 1) / 2;
            Check((body.AttackDamage - 1) % 2 == 0 && body.Health == body.AttackDamage && body.Health == 1 + 2 * crystals,
                "seed " + seed + ": stats only grow by +2/+2 per Crystalskin pick (" + body.AttackDamage + "/" + body.Health + ")");
            Check(crystals <= 2, "seed " + seed + ": at most one +2/+2 per spent Mana");
            Check(crystals > 0 || body.IsRush || body.HasDivineShield || body.HasTaunt,
                "seed " + seed + ": each spent Mana grants a random gift");
            if (crystals > 0) sawCrystal = true;
            if (body.IsRush) sawRush = true;
            if (body.HasDivineShield) sawShield = true;
            if (body.HasTaunt) sawTaunt = true;
        }
        Check(sawCrystal && sawRush && sawShield && sawTaunt,
            "across seeds the random gifts include +2/+2, Rush, Divine Shield and Taunt");
    }

    private static void Vanndar()
    {
        var g = NewGame();
        var p = g.Player1;
        ClearHand(p);
        SetDeck(p, "CS2_200", "CS2_186", "CS2_029"); // Ogre 6, War Golem 7, Fireball 4
        var ogre = p.DeckZone.GetAll().First(c => c.Card.Id == "CS2_200");
        var golem = p.DeckZone.GetAll().First(c => c.Card.Id == "CS2_186");
        var fireball = p.DeckZone.GetAll().First(c => c.Card.Id == "CS2_029");
        Play(g, p, "AV_223");
        Check(ogre.Cost == 3 && golem.Cost == 4, "all deck minions cost (3) less (6 -> 3, 7 -> 4)");
        Check(fireball.Cost == 4, "a spell in deck is unaffected");

        var g2 = NewGame();
        var p2 = g2.Player1;
        ClearHand(p2);
        SetDeck(p2, "CS2_200", "CS2_182"); // 6-Cost and 4-Cost minions; Vanndar costs 4
        var ogre2 = p2.DeckZone.GetAll().First(c => c.Card.Id == "CS2_200");
        var yeti2 = p2.DeckZone.GetAll().First(c => c.Card.Id == "CS2_182");
        Play(g2, p2, "AV_223");
        Check(ogre2.Cost == 6 && yeti2.Cost == 4, "a minion costing no more than Vanndar disables the Battlecry");

        var g3 = NewGame();
        var p3 = g3.Player1;
        ClearHand(p3);
        SetDeck(p3);
        Play(g3, p3, "AV_223");
        Check(p3.BoardZone.Any(m => m.Card.Id == "AV_223"), "empty deck: Battlecry resolves without effect");
    }

    private static void GearGrubber()
    {
        var g = NewGame();
        var p = g.Player1;
        ClearHand(p);
        var grubber = Core2026Proof.Add(p, "ONY_002");
        Check(grubber.Cost == 4, "Gear Grubber starts at 4 Cost in hand");
        Core2026Proof.End(g); // own turn 1 end with 10 unspent Mana
        Check(grubber.Cost == 3, "ending your turn with unspent Mana reduces its Cost by (1)");
        Core2026Proof.End(g); // opponent turn end -> own turn 2
        Check(grubber.Cost == 3, "the opponent's turn end does not reduce it again");
        p.BaseMana = 10; p.UsedMana = 10; p.TemporaryMana = 0;
        Core2026Proof.End(g); // own turn 2 end with no unspent Mana
        Check(grubber.Cost == 3, "ending with no unspent Mana leaves the Cost unchanged");
        Core2026Proof.End(g); // opponent turn end -> own turn 3
        p.BaseMana = 10; p.UsedMana = 0; p.TemporaryMana = 0;
        Core2026Proof.End(g); // own turn 3 end with unspent Mana
        Check(grubber.Cost == 2, "a second unspent-Mana turn reduces it again (3 -> 2)");
    }

    // ------------------------------------------------------------------ spells

    private static void FullBlownEvil()
    {
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        var op = p.Opponent;
        ClearHand(p);
        var yeti = Core2026Proof.Summon(op, "CS2_182"); // 4/5
        Play(g, p, "AV_285");
        Check(yeti.Zone == op.GraveyardZone, "5 damage to the only enemy minion kills the 4/5 Yeti");
        Check(op.Hero.Damage == 0 && p.Hero.Damage == 0, "heroes are not hit");
        var echo = p.HandZone.SingleOrDefault(h => h.Card.Id == "AV_285");
        Check(echo != null && echo[GameTag.GHOSTLY] == 1, "Repeatable this turn adds a temporary copy to hand");
        var yeti2 = Core2026Proof.Summon(op, "CS2_182");
        Core2026Proof.PlayEntity(g, p, echo);
        Check(yeti2.Zone == op.GraveyardZone, "the repeat copy casts again: 5 damage kills another 4/5 Yeti");
        Core2026Proof.End(g);
        Check(!p.HandZone.Any(h => h.Card.Id == "AV_285"), "temporary repeat copies disappear at end of turn");
    }

    private static void Felwalker()
    {
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        var op = p.Opponent;
        ClearHand(p);
        SetDeck(p);
        var fel5 = ToHand(p, "AV_281");   // Felfire in the Hole!, 5-Cost Fel
        var fel3 = ToHand(p, "AV_285");   // Full-Blown Evil, 3-Cost Fel
        var fire = ToHand(p, "CS2_029");  // non-Fel
        Play(g, p, "AV_286");
        Check(op.Hero.Damage == 2, "casts the highest-Cost Fel spell (AV_281): 2 damage to all enemies with no spell drawn");
        Check(fel5.Zone == p.GraveyardZone && !p.HandZone.Any(h => h.Id == fel5.Id), "AV_281 was cast and left the hand");
        Check(p.HandZone.Any(h => h.Id == fel3.Id) && p.HandZone.Any(h => h.Id == fire.Id),
            "the lower-Cost Fel spell and the non-Fel spell stay in hand");

        var g2 = NewGame(CardClass.WARLOCK);
        var p2 = g2.Player1;
        ClearHand(p2);
        var onlyFire = ToHand(p2, "CS2_029");
        Play(g2, p2, "AV_286");
        Check(p2.Opponent.Hero.Damage == 0 && p2.HandZone.Any(h => h.Id == onlyFire.Id),
            "no Fel spell in hand: nothing is cast");

        var g3 = NewGame(CardClass.WARLOCK);
        var p3 = g3.Player1;
        ClearHand(p3);
        var onlyFel = ToHand(p3, "AV_285");
        var enemy = Core2026Proof.Summon(p3.Opponent, "CS2_182");
        Play(g3, p3, "AV_286");
        Check(enemy.Zone == p3.Opponent.GraveyardZone && onlyFel.Zone == p3.GraveyardZone,
            "only a Fel spell in hand: casts it (AV_285 deals 5 to the only enemy minion)");
    }

    private static void Bless()
    {
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        ClearHand(p);
        var yeti = Core2026Proof.Summon(p, "CS2_182"); // 4/5
        Play(g, p, "AV_329", yeti);
        Check(yeti.AttackDamage == 7 && yeti.Health == 7, "4/5 gets +2 Health (4/7), then Attack is set equal to Health (7/7)");

        var g2 = NewGame(CardClass.PRIEST);
        var p2 = g2.Player1;
        ClearHand(p2);
        var hurt = Core2026Proof.Summon(p2, "CS2_182");
        Ping(g2, p2.Hero, hurt, 2); // 4/5 with 2 damage => Health 3
        Play(g2, p2, "AV_329", hurt);
        Check(hurt.BaseHealth == 7 && hurt.Health == 5 && hurt.AttackDamage == 5,
            "damaged 4/5: +2 Health gives current Health 5, Attack is set to that Health (5/5)");
    }

    private static void HoldTheBridge()
    {
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        ClearHand(p);
        var ally = Core2026Proof.Summon(p, "CS2_182"); // 4/5
        Play(g, p, "AV_338", ally);
        Check(ally.AttackDamage == 6 && ally.Health == 6, "4/5 gets +2/+1 (6/6)");
        Check(ally.HasDivineShield, "target gains Divine Shield");
        Check(ally.HasLifeSteal, "target gains Lifesteal until end of turn");
        Core2026Proof.End(g);
        Check(ally.AttackDamage == 6 && ally.Health == 6 && ally.HasDivineShield, "stats and Divine Shield persist");
        Check(!ally.HasLifeSteal, "Lifesteal expires at end of turn");
    }

    private static void KeenReflex()
    {
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        var op = p.Opponent;
        ClearHand(p);
        var ally = Core2026Proof.Summon(p, "CS2_182");
        var small = Core2026Proof.Summon(op, "CS2_231"); // 1/1
        var big = Core2026Proof.Summon(op, "CS2_125");   // 3/3
        Play(g, p, "ONY_014");
        Check(small.Zone == op.GraveyardZone, "1/1 enemy minion dies to exactly 1 damage");
        Check(ally.Damage == 1 && big.Damage == 1 && big.Zone == op.BoardZone, "all other minions take 1 damage but survive");
        Check(p.Hero.AttackDamage == 1, "Honorable Kill grants +1 Attack this turn");
        Check(op.Hero.Damage == 0, "enemy hero is not damaged");
        Core2026Proof.End(g);
        Check(p.Hero.AttackDamage == 0, "the +1 Attack expires at end of turn");

        var g2 = NewGame(CardClass.DEMONHUNTER);
        var p2 = g2.Player1;
        ClearHand(p2);
        var big2 = Core2026Proof.Summon(p2.Opponent, "CS2_125");
        Play(g2, p2, "ONY_014");
        Check(big2.Damage == 1 && big2.Zone == p2.Opponent.BoardZone && p2.Hero.AttackDamage == 0,
            "no minion dies: no Honorable Kill, no Attack buff");

        var g3 = NewGame(CardClass.DEMONHUNTER);
        var p3 = g3.Player1;
        ClearHand(p3);
        var ownSmall = Core2026Proof.Summon(p3, "CS2_231"); // friendly 1/1 dies
        var enemyBig = Core2026Proof.Summon(p3.Opponent, "CS2_125");
        Play(g3, p3, "ONY_014");
        Check(ownSmall.Zone == p3.GraveyardZone && enemyBig.Damage == 1 && p3.Hero.AttackDamage == 0,
            "killing only a friendly minion is not an Honorable Kill");
    }

    private static void RingOfCourage()
    {
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        ClearHand(p);
        var ally = Core2026Proof.Summon(p, "CS2_182"); // 4/5
        Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.Summon(p.Opponent, "CS2_125");
        Play(g, p, "ONY_027", ally);
        Check(ally.AttackDamage == 7 && ally.Health == 8, "one base + two enemy minions => +3/+3 (4/5 -> 7/8)");

        var g2 = NewGame(CardClass.PALADIN);
        var p2 = g2.Player1;
        ClearHand(p2);
        var ally2 = Core2026Proof.Summon(p2, "CS2_182");
        Play(g2, p2, "ONY_027", ally2);
        Check(ally2.AttackDamage == 5 && ally2.Health == 6, "no enemy minions: only the base +1/+1 (5/6)");
    }

    // ------------------------------------------------------------------ minions / battlecries

    private static void AbominableLieutenant()
    {
        var g = NewGame();
        var p = g.Player1;
        ClearHand(p);
        var lieutenant = (Minion)Play(g, p, "AV_139"); // 3/5
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182"); // 4/5
        Core2026Proof.End(g); // end of own turn
        Check(enemy.Zone == p.Opponent.GraveyardZone, "eats the only enemy minion at end of turn");
        Check(lieutenant.AttackDamage == 7 && lieutenant.Health == 10 && lieutenant.BaseHealth == 10,
            "gains the victim's 4/5 stats (3/5 -> 7/10)");

        var g2 = NewGame();
        var p2 = g2.Player1;
        ClearHand(p2);
        var lieutenant2 = (Minion)Play(g2, p2, "AV_139");
        Core2026Proof.End(g2);
        Check(lieutenant2.AttackDamage == 3 && lieutenant2.Health == 5 && lieutenant2.Zone == p2.BoardZone,
            "no enemy minion: gains nothing");
    }

    private static void SpammyArcanist()
    {
        var g = NewGame();
        var p = g.Player1;
        var op = p.Opponent;
        ClearHand(p);
        var ally = Core2026Proof.Summon(p, "CS2_125"); // 3/3
        var wisp = Core2026Proof.Summon(op, "CS2_231"); // 1/1
        var yeti = Core2026Proof.Summon(op, "CS2_182"); // 4/5
        var grizzly = Core2026Proof.Summon(op, "CS2_125"); // 3/3
        var arcanist = (Minion)Play(g, p, "AV_222"); // 3/4
        Check(wisp.Zone == op.GraveyardZone, "1/1 dies in the first 1-damage wave");
        Check(ally.Damage == 2 && ally.Health == 1, "friendly 3/3 takes 2 waves (3 -> 1)");
        Check(yeti.Damage == 2 && yeti.Zone == op.BoardZone, "4/5 takes 2 waves (5 -> 3)");
        Check(grizzly.Damage == 2 && grizzly.Health == 1, "3/3 takes 2 waves (3 -> 1)");
        Check(arcanist.Damage == 0, "Spammy Arcanist itself is not damaged");

        var g2 = NewGame();
        var p2 = g2.Player1;
        ClearHand(p2);
        var sturdy = Core2026Proof.Summon(p2.Opponent, "CS2_182");
        var arcanist2 = (Minion)Play(g2, p2, "AV_222");
        Check(sturdy.Damage == 1 && arcanist2.Damage == 0 && sturdy.Zone == p2.Opponent.BoardZone,
            "when no minion dies, the Battlecry does not repeat");
    }

    private static void Gankster()
    {
        var g = NewGame();
        var p = g.Player1;
        var op = p.Opponent;
        ClearHand(p); ClearHand(op);
        var gank = (Minion)Play(g, p, "AV_238"); // 4/2 Stealth
        Check(gank.HasStealth, "Gankster enters with Stealth");
        Core2026Proof.End(g); // opponent's turn
        var shieldA = ToHand(op, "EX1_405"); // 0/4 Taunt, no attack
        Core2026Proof.PlayEntity(g, op, shieldA);
        Check(shieldA.Zone == op.GraveyardZone, "after the opponent plays a minion, Gankster attacks and kills the 0/4");
        Check(gank.Damage == 0 && !gank.HasStealth && gank.Zone == p.BoardZone,
            "the 0-Attack minion deals no retaliation and the attack breaks Stealth");
        var shieldB = ToHand(op, "EX1_405");
        Core2026Proof.PlayEntity(g, op, shieldB);
        Check(shieldB.Zone == op.GraveyardZone && gank.Damage == 0, "a second minion played by the opponent is attacked as well");
        Check(p.Hero.Damage == 0 && op.Hero.Damage == 0, "heroes are not involved");
        // Own minion play does not trigger it.
        var g2 = NewGame();
        var p2 = g2.Player1;
        ClearHand(p2);
        var gank2 = (Minion)Play(g2, p2, "AV_238");
        Play(g2, p2, "EX1_405");
        Check(gank2.HasStealth && gank2.Damage == 0 && gank2.Zone == p2.BoardZone,
            "a minion played by Gankster's own controller does not trigger it");
    }

    private static void SigilOfReckoning()
    {
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        ClearHand(p);
        var sigil = Play(g, p, "AV_264");
        Check(sigil.Zone == p.SecretZone && SabberStoneCore.Actions.SigilRules.IsActive(sigil), "Sigil waits in the Secret zone");
        Core2026Proof.End(g); // opponent's turn: no fire
        Check(p.BoardZone.Count == 0 && sigil.Zone == p.SecretZone, "does not fire at the start of the opponent's turn");
        ToHand(p, "EX1_310"); // Doomguard, Demon
        ToHand(p, "CS2_065"); // Voidwalker, Demon
        var handBefore = p.HandZone.Select(h => h.Card.Id).ToArray();
        Core2026Proof.End(g); // opponent ends -> start of own next turn
        Check(p.BoardZone.Count == 1, "at the start of your next turn, one Demon is summoned");
        var summoned = p.BoardZone.Single();
        Check(summoned.Card.Id == "EX1_310" || summoned.Card.Id == "CS2_065", "the summoned minion is a random Demon from hand");
        Check(!p.HandZone.Any(h => h.Id == summoned.Id), "the summoned Demon left the hand");
        Check(sigil.Zone == p.GraveyardZone, "the Sigil retires to the graveyard after firing");
        // No Demon in hand: still fires and retires without summoning.
        var g2 = NewGame(CardClass.DEMONHUNTER);
        var p2 = g2.Player1;
        ClearHand(p2);
        var sigil2 = Play(g2, p2, "AV_264");
        ToHand(p2, "CS2_182");
        Core2026Proof.End(g2);
        Core2026Proof.End(g2);
        Check(p2.BoardZone.Count == 0 && sigil2.Zone == p2.GraveyardZone, "no Demon in hand: no summon, Sigil still retires");
    }

    private static void StormpikeQuartermaster()
    {
        var g = NewGame();
        var p = g.Player1;
        ClearHand(p);
        Play(g, p, "AV_401");
        var yeti = (Minion)ToHand(p, "CS2_182"); // 4/5
        var grizzly = (Minion)ToHand(p, "CS2_125"); // 3/3
        ToHand(p, "CS2_029"); // non-minion
        var fireball = ToHand(p, "CS2_024");
        Core2026Proof.PlayEntity(g, p, p.HandZone.First(h => h.Card.Id == "CS2_024"), p.Opponent.Hero); // Frostbolt
        int attackGain = (yeti.AttackDamage - 4) + (grizzly.AttackDamage - 3);
        int healthGain = (yeti.Health - 5) + (grizzly.Health - 3);
        Check(attackGain == 1 && healthGain == 1, "after a spell, exactly one random minion in hand gets +1/+1");
        // Second spell: another random hand minion gets +1/+1.
        Core2026Proof.PlayEntity(g, p, p.HandZone.First(h => h.Card.Id == "CS2_029"), p.Opponent.Hero); // Fireball
        attackGain = (yeti.AttackDamage - 4) + (grizzly.AttackDamage - 3);
        healthGain = (yeti.Health - 5) + (grizzly.Health - 3);
        Check(attackGain == 2 && healthGain == 2, "a second spell gives another random minion in hand +1/+1");
        Check(yeti.AttackDamage - 4 >= 0 && yeti.AttackDamage - 4 <= 2 && grizzly.AttackDamage - 3 >= 0 && grizzly.AttackDamage - 3 <= 2,
            "buffs land on the two minions in hand");

        var g2 = NewGame();
        var p2 = g2.Player1;
        ClearHand(p2);
        Play(g2, p2, "AV_401");
        Play(g2, p2, "CS2_029", p2.Opponent.Hero);
        Check(p2.HandZone.Count == 0 && p2.BoardZone.Count == 1, "no minion in hand: the trigger is a harmless no-op");
    }

    private static void DoubleAgent()
    {
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        ClearHand(p);
        ToHand(p, "CS2_029"); // Mage card: another class
        Play(g, p, "AV_711");
        Check(p.BoardZone.Count(m => m.Card.Id == "AV_711") == 2, "holding another class card summons a copy of this");
        Check(p.BoardZone.All(m => m.AttackDamage == 3 && m.Health == 3), "both bodies are 3/3");

        var g2 = NewGame(CardClass.ROGUE);
        var p2 = g2.Player1;
        ClearHand(p2);
        ToHand(p2, "CS2_182"); // Neutral
        Play(g2, p2, "AV_711");
        Check(p2.BoardZone.Count(m => m.Card.Id == "AV_711") == 1, "a Neutral card is not a card from another class");

        var g3 = NewGame(CardClass.ROGUE);
        var p3 = g3.Player1;
        ClearHand(p3);
        ToHand(p3, "EX1_124"); // Eviscerate, Rogue
        Play(g3, p3, "AV_711");
        Check(p3.BoardZone.Count(m => m.Card.Id == "AV_711") == 1, "a Rogue card is not from another class");
    }

    private static void GrimtotemBountyHunter()
    {
        var g = NewGame();
        var p = g.Player1;
        ClearHand(p);
        var legendary = Core2026Proof.Summon(p.Opponent, "EX1_383"); // Tirion Fordring, Legendary
        var normal = Core2026Proof.Summon(p.Opponent, "CS2_182");
        var card = ToHand(p, "AV_138");
        var options = p.Options().Where(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == card.Id).ToArray();
        Check(options.Any(t => t.Target?.Id == legendary.Id), "enemy Legendary minion is a legal target");
        Check(!options.Any(t => t.Target?.Id == normal.Id), "non-Legendary minion is not a legal target");
        Check(!options.Any(t => t.Target == null), "a target is mandatory");
        Core2026Proof.PlayEntity(g, p, card, legendary);
        Check(legendary.Zone == p.Opponent.GraveyardZone, "destroys the enemy Legendary minion");
        Check(normal.Zone == p.Opponent.BoardZone && p.BoardZone.Any(m => m.Card.Id == "AV_138"), "other minions and the Bounty Hunter are unharmed");
    }

    private static void DunBaldarBridge()
    {
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        ClearHand(p);
        var bridge = Play(g, p, "AV_344");
        Check(bridge.Zone == p.SecretZone && ObjectiveRules.IsActive(bridge), "objective is installed and active in Secret");
        var ally = Core2026Proof.Summon(p, "CS2_182");
        Check(ally.AttackDamage == 6 && ally.Health == 7, "after you summon a minion, it gets +2/+2 (4/5 -> 6/7)");
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Check(enemy.AttackDamage == 4 && enemy.Health == 5, "an enemy minion is not buffed");
        Core2026Proof.End(g); // own end 1
        Core2026Proof.End(g); // opponent end -> own turn 2
        var ally2 = Core2026Proof.Summon(p, "CS2_182");
        Check(ally2.AttackDamage == 6 && ally2.Health == 7, "second turn: another friendly minion gets +2/+2");
        Core2026Proof.End(g); // own end 2
        Core2026Proof.End(g); // opponent end -> own turn 3
        Core2026Proof.End(g); // own end 3 -> expires
        Check(bridge.Zone == p.GraveyardZone, "the objective expires after its third own turn end");
        Core2026Proof.End(g); // opponent end -> own turn 4
        var ally3 = Core2026Proof.Summon(p, "CS2_182");
        Check(ally3.AttackDamage == 4 && ally3.Health == 5, "after expiry, summoned minions are not buffed");
        Check(ally.AttackDamage == 6 && ally.Health == 7, "existing buffs from before expiry remain");
    }

    // ------------------------------------------------------------------ Onyxia's Lair

    private static void OnyxianWarder()
    {
        var g = NewGame();
        var p = g.Player1;
        ClearHand(p);
        ToHand(p, "EX1_561"); // Alexstrasza, Dragon
        Play(g, p, "ONY_001");
        var whelps = p.BoardZone.Where(m => m.Card.Id == "ONY_001t").ToArray();
        Check(whelps.Length == 2 && whelps.All(w => w.AttackDamage == 2 && w.Health == 1 && w.IsRush),
            "holding a Dragon summons two 2/1 Onyxian Whelps with Rush");
        Check(p.BoardZone.Any(m => m.Card.Id == "ONY_001" && m.AttackDamage == 3 && m.Health == 6), "Onyxian Warder is a 3/6");

        var g2 = NewGame();
        var p2 = g2.Player1;
        ClearHand(p2);
        Play(g2, p2, "ONY_001");
        Check(!p2.BoardZone.Any(m => m.Card.Id == "ONY_001t"), "no Dragon in hand: no Whelps");
    }

    private static void PetCollector()
    {
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        ClearHand(p);
        SetDeck(p, "CS2_125", "EX1_534", "CS2_182"); // Grizzly (3 Beast), Savannah Highmane (6 Beast), Yeti
        Play(g, p, "ONY_009");
        Check(p.BoardZone.Any(m => m.Card.Id == "CS2_125" && m.AttackDamage == 3 && m.Health == 3),
            "summons the Beast costing (5) or less (Grizzly) from the deck");
        Check(p.DeckZone.Count == 2 && p.DeckZone.GetAll().Any(c => c.Card.Id == "EX1_534")
            && p.DeckZone.GetAll().Any(c => c.Card.Id == "CS2_182"), "the 6-Cost Beast and the non-Beast stay in the deck");
        Check(p.BoardZone.Any(m => m.Card.Id == "ONY_009"), "Pet Collector is on the board");

        var g2 = NewGame(CardClass.HUNTER);
        var p2 = g2.Player1;
        ClearHand(p2);
        SetDeck(p2, "EX1_534", "CS2_182");
        Play(g2, p2, "ONY_009");
        Check(p2.BoardZone.Count == 1 && p2.BoardZone.Single().Card.Id == "ONY_009",
            "no Beast costing (5) or less in deck: nothing is summoned");
    }

    private static void HornOfWrathion()
    {
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        ClearHand(p);
        SetDeck(p, "EX1_561", "CS2_029"); // Dragon + spell
        Play(g, p, "ONY_017");
        Check(p.HandZone.Any(h => h.Card.Id == "EX1_561"), "draws the Dragon minion");
        var whelps = p.BoardZone.Where(m => m.Card.Id == "ONY_001t").ToArray();
        Check(whelps.Length == 2 && whelps.All(w => w.AttackDamage == 2 && w.Health == 1 && w.IsRush),
            "drawing a Dragon summons two 2/1 Rush Whelps");

        var g2 = NewGame(CardClass.PRIEST);
        var p2 = g2.Player1;
        ClearHand(p2);
        SetDeck(p2, "CS2_125", "CS2_029");
        Play(g2, p2, "ONY_017");
        Check(p2.HandZone.Any(h => h.Card.Id == "CS2_125") && !p2.BoardZone.Any(m => m.Card.Id == "ONY_001t"),
            "drawing a non-Dragon minion summons nothing");
    }

    private static void StormwindAvenger()
    {
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        ClearHand(p);
        var avenger = (Minion)Play(g, p, "ONY_020"); // 1/5
        var ally = Core2026Proof.Summon(p, "CS2_182");
        Play(g, p, "AV_338", avenger); // +2/+1, DS, Lifesteal, and the Avenger trigger +2 Attack
        Check(avenger.AttackDamage == 5 && avenger.Health == 6, "a spell cast on Stormwind Avenger gives +2 Attack (1+2+2 / 5+1)");
        Play(g, p, "AV_338", ally);
        Check(avenger.AttackDamage == 5 && avenger.Health == 6, "a spell cast on another minion does not trigger it");
        Check(ally.AttackDamage == 6 && ally.Health == 6, "the other minion only gets the spell's own +2/+1");
        Play(g, p, "AV_342");
        Check(avenger.AttackDamage == 5 && avenger.Health == 6, "a spell with no target does not trigger it");
    }

    private static void LightmawNetherdrake()
    {
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        var op = p.Opponent;
        ClearHand(p);
        ToHand(p, "AV_330"); // Holy spell
        ToHand(p, "AV_324"); // Shadow spell
        ToHand(p, "CS2_182"); // minion
        var ally = Core2026Proof.Summon(p, "CS2_182"); // 4/5
        var enemy1 = Core2026Proof.Summon(op, "CS2_182"); // 4/5
        var enemy2 = Core2026Proof.Summon(op, "CS2_125"); // 3/3
        var drake = (Minion)Play(g, p, "ONY_026"); // 4/4
        Check(drake.Damage == 0 && drake.Health == 4, "Lightmaw Netherdrake itself is not damaged");
        Check(ally.Damage == 3 && ally.Health == 2 && enemy1.Damage == 3 && enemy1.Health == 2,
            "all other 4/5 minions take 3 damage");
        Check(enemy2.Zone == op.GraveyardZone, "the 3/3 enemy minion dies to 3 damage");
        Check(op.Hero.Damage == 0 && p.Hero.Damage == 0, "heroes are not damaged");

        var g2 = NewGame(CardClass.PRIEST);
        var p2 = g2.Player1;
        ClearHand(p2);
        ToHand(p2, "AV_330"); // only Holy
        var ally2 = Core2026Proof.Summon(p2, "CS2_182");
        var enemy = Core2026Proof.Summon(p2.Opponent, "CS2_182");
        Play(g2, p2, "ONY_026");
        Check(ally2.Damage == 0 && enemy.Damage == 0, "without both a Holy and a Shadow spell, no damage is dealt");
    }

    private static void SpawnOfDeathwing()
    {
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        ClearHand(p);
        var e1 = Core2026Proof.Summon(p.Opponent, "CS2_182");
        var e2 = Core2026Proof.Summon(p.Opponent, "CS2_125");
        ToHand(p, "CS2_029");
        ToHand(p, "CS2_024");
        var spawn = (Minion)Play(g, p, "ONY_035");
        Check(p.Opponent.BoardZone.Count == 1, "destroys exactly one random enemy minion");
        Check(e1.Zone == p.Opponent.GraveyardZone || e2.Zone == p.Opponent.GraveyardZone, "the destroyed minion is gone");
        Check(p.NumDiscardedThisGame == 1 && p.HandZone.Count == 1, "discards exactly one random card from hand");
        Check(spawn.AttackDamage == 6 && spawn.Health == 6, "Spawn of Deathwing is a 6/6");

        var g2 = NewGame(CardClass.WARLOCK);
        var p2 = g2.Player1;
        ClearHand(p2);
        Play(g2, p2, "ONY_035");
        Check(p2.NumDiscardedThisGame == 0 && p2.Opponent.BoardZone.Count == 0 && p2.BoardZone.Any(m => m.Card.Id == "ONY_035"),
            "no enemy minion and no hand cards: both halves are skipped");
    }

    // ------------------------------------------------------------------ Honorable Kill

    private static void GnomePrivate()
    {
        var g = NewGame();
        var p = g.Player1;
        ClearHand(p);
        var gnome = (Minion)Play(g, p, "AV_121"); // 1/3
        var wisp = Core2026Proof.Summon(p.Opponent, "CS2_231"); // 1/1
        Core2026Proof.Attack(g, gnome, wisp);
        Check(wisp.Zone == p.Opponent.GraveyardZone, "the 1/1 dies to exactly 1 damage");
        Check(gnome.AttackDamage == 3 && gnome.Zone == p.BoardZone, "Honorable Kill: gains +2 Attack (1 -> 3)");

        var g2 = NewGame();
        var p2 = g2.Player1;
        ClearHand(p2);
        var gnome2 = (Minion)Play(g2, p2, "AV_121");
        var sturdy = Core2026Proof.Summon(p2.Opponent, "CS2_127"); // 1/4 Silverback
        Core2026Proof.Attack(g2, gnome2, sturdy);
        Check(sturdy.Damage == 1 && sturdy.Zone == p2.Opponent.BoardZone, "fixture: 1/4 survives 1 damage");
        Check(gnome2.AttackDamage == 1, "not lethal: no +2 Attack");
    }

    private static void Corporal()
    {
        var g = NewGame();
        var p = g.Player1;
        ClearHand(p);
        var ally = Core2026Proof.Summon(p, "CS2_182");
        var corporal = (Minion)Play(g, p, "AV_122"); // 2/3
        var footman = Core2026Proof.Summon(p.Opponent, "CS1_042"); // 1/2
        Core2026Proof.Attack(g, corporal, footman);
        Check(footman.Zone == p.Opponent.GraveyardZone, "the 1/2 dies to exactly 2 damage");
        Check(ally.HasDivineShield, "Honorable Kill gives other friendly minions Divine Shield");
        Check(!corporal.HasDivineShield, "Corporal itself is excluded (other friendly minions)");
        Check(corporal.Health == 2 && corporal.Zone == p.BoardZone, "Corporal survives the 1 retaliation");

        var g2 = NewGame();
        var p2 = g2.Player1;
        ClearHand(p2);
        var ally2 = Core2026Proof.Summon(p2, "CS2_182");
        var corporal2 = (Minion)Play(g2, p2, "AV_122");
        var sturdy = Core2026Proof.Summon(p2.Opponent, "CS2_127"); // 1/4
        Core2026Proof.Attack(g2, corporal2, sturdy);
        Check(sturdy.Damage == 2 && sturdy.Zone == p2.Opponent.BoardZone, "fixture: 1/4 survives 2 damage");
        Check(!ally2.HasDivineShield, "not lethal: no Divine Shield");
    }

    private static void SneakyScout()
    {
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        ClearHand(p);
        var scout = (Minion)Play(g, p, "AV_123"); // 3/2 Stealth
        Check(scout.HasStealth, "Sneaky Scout enters with Stealth");
        var voidwalker = Core2026Proof.Summon(p.Opponent, "CS2_065"); // 1/3
        Core2026Proof.Attack(g, scout, voidwalker);
        Check(voidwalker.Zone == p.Opponent.GraveyardZone, "the 1/3 dies to exactly 3 damage");
        Check(scout.Zone == p.BoardZone && scout.Health == 1, "Scout survives the 1 retaliation with 1 Health");
        p.BaseMana = 0; p.UsedMana = 0; p.TemporaryMana = 0;
        var power = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER);
        Check(power != null && g.Process(power), "Honorable Kill: the next Hero Power costs (0) and can be used with 0 Mana");
        Check(p.Opponent.Hero.Damage == 2, "Steady Shot deals 2 damage to the enemy hero");

        var g2 = NewGame(CardClass.HUNTER);
        var p2 = g2.Player1;
        ClearHand(p2);
        var scout2 = (Minion)Play(g2, p2, "AV_123");
        var sturdy = Core2026Proof.Summon(p2.Opponent, "CS2_127"); // 1/4
        Core2026Proof.Attack(g2, scout2, sturdy);
        Check(sturdy.Damage == 3 && sturdy.Zone == p2.Opponent.BoardZone && scout2.Health == 1, "fixture: 1/4 survives 3 damage");
        p2.BaseMana = 0; p2.UsedMana = 0; p2.TemporaryMana = 0;
        var power2 = p2.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER);
        bool used = power2 != null && g2.Process(power2);
        Check(!used && p2.Opponent.Hero.Damage == 0, "not lethal: the Hero Power still costs (2) and cannot be used with 0 Mana");
    }

    private static void DirewolfCommander()
    {
        var g = NewGame();
        var p = g.Player1;
        ClearHand(p);
        var commander = (Minion)Play(g, p, "AV_124"); // 2/5
        var footman = Core2026Proof.Summon(p.Opponent, "CS1_042"); // 1/2
        Core2026Proof.Attack(g, commander, footman);
        Check(footman.Zone == p.Opponent.GraveyardZone && commander.Health == 4, "exact kill on the 1/2; Commander survives with 4 Health");
        var wolf = p.BoardZone.SingleOrDefault(m => m.Card.Id == "AV_211t");
        Check(wolf != null && wolf.AttackDamage == 2 && wolf.Health == 2 && wolf.HasStealth,
            "Honorable Kill summons a 2/2 Wolf with Stealth");

        var g2 = NewGame();
        var p2 = g2.Player1;
        ClearHand(p2);
        var commander2 = (Minion)Play(g2, p2, "AV_124");
        var sturdy = Core2026Proof.Summon(p2.Opponent, "CS2_127"); // 1/4
        Core2026Proof.Attack(g2, commander2, sturdy);
        Check(sturdy.Damage == 2 && sturdy.Zone == p2.Opponent.BoardZone, "fixture: 1/4 survives 2 damage");
        Check(!p2.BoardZone.Any(m => m.Card.Id == "AV_211t"), "not lethal: no Wolf is summoned");
    }

    private static void KnightCaptain()
    {
        var g = NewGame();
        var p = g.Player1;
        ClearHand(p);
        var grizzly = Core2026Proof.Summon(p.Opponent, "CS2_125"); // 3/3
        var captain = (Minion)Play(g, p, "AV_131", grizzly);
        Check(grizzly.Zone == p.Opponent.GraveyardZone, "Battlecry deals 3 damage to the 3/3 and kills it");
        Check(captain.AttackDamage == 6 && captain.Health == 6, "Honorable Kill: gains +3/+3 (3/3 -> 6/6)");

        var g2 = NewGame();
        var p2 = g2.Player1;
        ClearHand(p2);
        var yeti = Core2026Proof.Summon(p2.Opponent, "CS2_182"); // 4/5
        var captain2 = (Minion)Play(g2, p2, "AV_131", yeti);
        Check(yeti.Damage == 3 && yeti.Health == 2 && yeti.Zone == p2.Opponent.BoardZone, "fixture: 4/5 survives 3 damage");
        Check(captain2.AttackDamage == 3 && captain2.Health == 3, "not lethal: no +3/+3");

        var g3 = NewGame();
        var p3 = g3.Player1;
        ClearHand(p3);
        var wisp = Core2026Proof.Summon(p3.Opponent, "CS2_231"); // 1/1
        var captain3 = (Minion)Play(g3, p3, "AV_131", wisp);
        Check(wisp.Zone == p3.Opponent.GraveyardZone, "fixture: the 1/1 is destroyed by 3 damage");
        Check(captain3.AttackDamage == 3 && captain3.Health == 3, "overkill by 2 damage is not an Honorable Kill: no +3/+3");
    }

    private static void TrollCenturion()
    {
        var g = NewGame();
        var p = g.Player1;
        ClearHand(p);
        var centurion = (Minion)Play(g, p, "AV_132"); // 8/8 Rush
        var ysera = Core2026Proof.Summon(p.Opponent, "EX1_572"); // 4/12
        Ping(g, p.Hero, ysera, 4); // 4/8
        Check(ysera.Health == 8, "fixture: Ysera damaged to 8 Health");
        Core2026Proof.Attack(g, centurion, ysera);
        Check(ysera.Zone == p.Opponent.GraveyardZone, "the 8-Health Ysera dies to exactly 8 damage");
        Check(centurion.Zone == p.BoardZone && centurion.Health == 4, "Troll Centurion survives the 4 retaliation");
        Check(p.Opponent.Hero.Damage == 8, "Honorable Kill: deals 8 damage to the enemy hero");

        var g2 = NewGame();
        var p2 = g2.Player1;
        ClearHand(p2);
        var centurion2 = (Minion)Play(g2, p2, "AV_132");
        var yeti = Core2026Proof.Summon(p2.Opponent, "CS2_182"); // 4/5
        Core2026Proof.Attack(g2, centurion2, yeti);
        Check(yeti.Zone == p2.Opponent.GraveyardZone, "fixture: 4/5 is destroyed by 8 damage");
        Check(p2.Opponent.Hero.Damage == 0, "overkill by 3 damage is not an Honorable Kill: enemy hero is not damaged");
    }

    private static void FranticHippogryph()
    {
        var g = NewGame();
        var p = g.Player1;
        ClearHand(p);
        var hippo = (Minion)Play(g, p, "AV_215"); // 3/7 Rush
        var grizzly = Core2026Proof.Summon(p.Opponent, "CS2_125"); // 3/3
        Core2026Proof.Attack(g, hippo, grizzly);
        Check(grizzly.Zone == p.Opponent.GraveyardZone && hippo.Health == 4, "exact kill on the 3/3; Hippogryph survives with 4 Health");
        Check(hippo.HasWindfury, "Honorable Kill: gains Windfury");

        var g2 = NewGame();
        var p2 = g2.Player1;
        ClearHand(p2);
        var hippo2 = (Minion)Play(g2, p2, "AV_215");
        var yeti = Core2026Proof.Summon(p2.Opponent, "CS2_182"); // 4/5
        Core2026Proof.Attack(g2, hippo2, yeti);
        Check(yeti.Damage == 3 && hippo2.Health == 3 && !hippo2.HasWindfury, "not lethal: no Windfury");
    }

    private static void AxeBerserker()
    {
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        ClearHand(p);
        SetDeck(p, "CS2_182", "AV_341", "CS2_029"); // Yeti, weapon Cavalry Horn, Fireball
        var berserker = (Minion)Play(g, p, "AV_565"); // 3/5 Rush
        var grizzly = Core2026Proof.Summon(p.Opponent, "CS2_125"); // 3/3
        Core2026Proof.Attack(g, berserker, grizzly);
        Check(grizzly.Zone == p.Opponent.GraveyardZone && berserker.Health == 2, "exact kill on the 3/3; Berserker survives with 2 Health");
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "AV_341", "Honorable Kill: draws a weapon (Cavalry Horn) from the deck");
        Check(p.DeckZone.Count == 2, "the drawn weapon left the deck");

        var g2 = NewGame(CardClass.WARRIOR);
        var p2 = g2.Player1;
        ClearHand(p2);
        SetDeck(p2, "CS2_182", "AV_341", "CS2_029");
        var berserker2 = (Minion)Play(g2, p2, "AV_565");
        var yeti = Core2026Proof.Summon(p2.Opponent, "CS2_182"); // 4/5
        Core2026Proof.Attack(g2, berserker2, yeti);
        Check(yeti.Damage == 3 && berserker2.Health == 1 && p2.HandZone.Count == 0 && p2.DeckZone.Count == 3,
            "not lethal: no weapon is drawn");
    }

    private static void Brasswing()
    {
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        var op = p.Opponent;
        ClearHand(p);
        p.Hero.Damage = 5;
        Play(g, p, "AV_340");
        var footman = Core2026Proof.Summon(op, "CS1_042"); // 1/2
        var yeti = Core2026Proof.Summon(op, "CS2_182"); // 4/5
        Core2026Proof.End(g); // end of own turn
        Check(footman.Zone == op.GraveyardZone && yeti.Damage == 2 && yeti.Health == 3,
            "end of turn: 2 damage to all enemies; the 1/2 dies exactly, the 4/5 becomes 4/3");
        Check(op.Hero.Damage == 2, "enemy hero takes 2 damage");
        Check(p.Hero.Damage == 1, "Honorable Kill: restores 4 Health to your hero (5 -> 1)");

        var g2 = NewGame(CardClass.PALADIN);
        var p2 = g2.Player1;
        ClearHand(p2);
        p2.Hero.Damage = 5;
        Play(g2, p2, "AV_340");
        var sturdy = Core2026Proof.Summon(p2.Opponent, "CS2_125"); // 3/3
        Core2026Proof.End(g2);
        Check(sturdy.Damage == 2 && sturdy.Zone == p2.Opponent.BoardZone, "fixture: 3/3 survives 2 damage");
        Check(p2.Hero.Damage == 5, "no Honorable Kill: no healing");
        Check(p2.Opponent.Hero.Damage == 2, "enemy hero still takes 2 damage");
    }

    private static void DreadprisonGlaive()
    {
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        ClearHand(p);
        Play(g, p, "AV_209");
        var weapon = p.Hero.Weapon;
        Check(weapon != null && weapon.Card.Id == "AV_209" && weapon.AttackDamage == 1 && weapon.Durability == 3,
            "Dreadprison Glaive equips as a 1/3 weapon");
        var wisp = Core2026Proof.Summon(p.Opponent, "CS2_231"); // 1/1
        HeroAttack(g, p.Hero, wisp);
        Check(wisp.Zone == p.Opponent.GraveyardZone, "the 1/1 dies to exactly the hero's 1 Attack");
        Check(p.Opponent.Hero.Damage == 1, "Honorable Kill: deals damage equal to the hero's Attack (1) to the enemy hero");
        Check(p.Hero.Weapon != null && p.Hero.Weapon.Durability == 2, "weapon loses 1 Durability");
        Check(p.Hero.Damage == 1, "the 1/1 dealt its 1 retaliation damage to the hero");

        var g2 = NewGame(CardClass.DEMONHUNTER);
        var p2 = g2.Player1;
        ClearHand(p2);
        Play(g2, p2, "AV_209");
        var sturdy = Core2026Proof.Summon(p2.Opponent, "CS2_127"); // 1/4
        HeroAttack(g2, p2.Hero, sturdy);
        Check(sturdy.Damage == 1 && sturdy.Zone == p2.Opponent.BoardZone, "fixture: 1/4 survives 1 damage");
        Check(p2.Opponent.Hero.Damage == 0, "not lethal: enemy hero is not damaged");
    }

    private static void Bloodseeker()
    {
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        ClearHand(p);
        Play(g, p, "AV_244");
        var weapon = p.Hero.Weapon;
        Check(weapon != null && weapon.Card.Id == "AV_244" && weapon.AttackDamage == 2 && weapon.Durability == 2,
            "Bloodseeker equips as a 2/2 weapon");
        var footman = Core2026Proof.Summon(p.Opponent, "CS1_042"); // 1/2
        HeroAttack(g, p.Hero, footman);
        Check(footman.Zone == p.Opponent.GraveyardZone, "the 1/2 dies to exactly 2 damage");
        Check(p.Hero.Weapon != null && p.Hero.Weapon.AttackDamage == 3 && p.Hero.Weapon.Durability == 2,
            "Honorable Kill: weapon gains +1/+1 (2/2 -> 3/2 after its swing; attack="
            + (p.Hero.Weapon?.AttackDamage ?? -1) + " durability=" + (p.Hero.Weapon?.Durability ?? -1) + ")");
        Check(p.Hero.Damage == 1, "hero takes the 1 retaliation");

        var g2 = NewGame(CardClass.HUNTER);
        var p2 = g2.Player1;
        ClearHand(p2);
        Play(g2, p2, "AV_244");
        var yeti = Core2026Proof.Summon(p2.Opponent, "CS2_182"); // 4/5
        HeroAttack(g2, p2.Hero, yeti);
        Check(yeti.Damage == 2 && yeti.Zone == p2.Opponent.BoardZone, "fixture: 4/5 survives 2 damage");
        Check(p2.Hero.Weapon.AttackDamage == 2 && p2.Hero.Weapon.Durability == 1, "not lethal: weapon stays 2/1");
    }

    private static void TheLobotomizer()
    {
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        var op = p.Opponent;
        ClearHand(p); ClearHand(op);
        SetDeck(op, "CS2_029", "CS2_024");
        var topId = op.DeckZone.TopCard.Card.Id;
        int oppDeckBefore = op.DeckZone.Count;
        Play(g, p, "AV_402");
        var weapon = p.Hero.Weapon;
        Check(weapon != null && weapon.Card.Id == "AV_402" && weapon.AttackDamage == 2 && weapon.Durability == 2,
            "The Lobotomizer equips as a 2/2 weapon");
        var footman = Core2026Proof.Summon(op, "CS1_042"); // 1/2
        HeroAttack(g, p.Hero, footman);
        Check(footman.Zone == op.GraveyardZone, "the 1/2 dies to exactly 2 damage");
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == topId,
            "Honorable Kill: get a copy of the top card of the opponent's deck");
        Check(op.DeckZone.Count == oppDeckBefore && op.DeckZone.TopCard.Card.Id == topId,
            "the opponent keeps the original top card in their deck");

        var g2 = NewGame(CardClass.ROGUE);
        var p2 = g2.Player1;
        ClearHand(p2); ClearHand(p2.Opponent);
        Play(g2, p2, "AV_402");
        var yeti = Core2026Proof.Summon(p2.Opponent, "CS2_182"); // 4/5
        HeroAttack(g2, p2.Hero, yeti);
        Check(yeti.Damage == 2 && yeti.Zone == p2.Opponent.BoardZone, "fixture: 4/5 survives 2 damage");
        Check(p2.HandZone.Count == 0, "not lethal: no card is copied");
    }

    private static void SiphonMana()
    {
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        ClearHand(p);
        var footman = Core2026Proof.Summon(p.Opponent, "CS1_042"); // 1/2
        var fireball = ToHand(p, "CS2_029");
        var frostbolt = ToHand(p, "CS2_024");
        var yeti = ToHand(p, "CS2_182");
        Play(g, p, "AV_212", footman);
        Check(footman.Zone == p.Opponent.GraveyardZone, "2 damage kills the 1/2 exactly");
        Check(fireball.Cost == 3 && frostbolt.Cost == 1, "Honorable Kill: spells in hand cost (1) less (Fireball 4->3, Frostbolt 2->1)");
        Check(yeti.Cost == 4, "minion in hand is unaffected");

        var g2 = NewGame(CardClass.MAGE);
        var p2 = g2.Player1;
        ClearHand(p2);
        var yeti2 = Core2026Proof.Summon(p2.Opponent, "CS2_182"); // 4/5
        var fireball2 = ToHand(p2, "CS2_029");
        Play(g2, p2, "AV_212", yeti2);
        Check(yeti2.Damage == 2 && yeti2.Zone == p2.Opponent.BoardZone && fireball2.Cost == 4,
            "not lethal: no cost reduction");

        var g3 = NewGame(CardClass.MAGE);
        var p3 = g3.Player1;
        ClearHand(p3);
        var wisp = Core2026Proof.Summon(p3.Opponent, "CS2_231"); // 1/1
        var fireball3 = ToHand(p3, "CS2_029");
        Play(g3, p3, "AV_212", wisp);
        Check(wisp.Zone == p3.Opponent.GraveyardZone && fireball3.Cost == 4,
            "overkill on a 1/1 is not an Honorable Kill: no cost reduction");
    }

    private static void Deliverance()
    {
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        ClearHand(p);
        var yeti = Core2026Proof.Summon(p.Opponent, "CS2_182"); // 4/5
        Ping(g, p.Hero, yeti, 2); // 4/3
        Play(g, p, "AV_315", yeti);
        Check(yeti.Zone == p.Opponent.GraveyardZone, "the 3-Health Yeti dies to exactly 3 damage");
        var copy = p.BoardZone.SingleOrDefault(m => m.Card.Id == "CS2_182");
        Check(copy != null && copy.AttackDamage == 3 && copy.Health == 3 && copy.BaseHealth == 3 && copy.Damage == 0,
            "Honorable Kill summons a new 3/3 copy of the minion on your board");

        var g2 = NewGame(CardClass.PRIEST);
        var p2 = g2.Player1;
        ClearHand(p2);
        var yeti2 = Core2026Proof.Summon(p2.Opponent, "CS2_182"); // 4/5
        Play(g2, p2, "AV_315", yeti2);
        Check(yeti2.Damage == 3 && yeti2.Zone == p2.Opponent.BoardZone, "fixture: 4/5 survives 3 damage");
        Check(!p2.BoardZone.Any(m => m.Card.Id == "CS2_182"), "not lethal: no copy is summoned");

        var g3 = NewGame(CardClass.PRIEST);
        var p3 = g3.Player1;
        ClearHand(p3);
        var wisp = Core2026Proof.Summon(p3.Opponent, "CS2_231"); // 1/1
        Play(g3, p3, "AV_315", wisp);
        Check(wisp.Zone == p3.Opponent.GraveyardZone, "fixture: the 1/1 is destroyed by 3 damage");
        Check(!p3.BoardZone.Any(m => m.Card.Id == "CS2_231"), "overkill is not an Honorable Kill: no copy is summoned");
    }

    private static void DragonbaneShot()
    {
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        ClearHand(p);
        var footman = Core2026Proof.Summon(p.Opponent, "CS1_042"); // 1/2
        Play(g, p, "ONY_010", footman);
        Check(footman.Zone == p.Opponent.GraveyardZone, "2 damage kills the 1/2 exactly");
        Check(p.HandZone.Count(h => h.Card.Id == "ONY_010") == 1, "Honorable Kill: adds a Dragonbane Shot to your hand");
        Check(p.HandZone.Single().Cost == 2, "the added Dragonbane Shot has its normal Cost");

        var g2 = NewGame(CardClass.HUNTER);
        var p2 = g2.Player1;
        ClearHand(p2);
        var yeti = Core2026Proof.Summon(p2.Opponent, "CS2_182"); // 4/5
        Play(g2, p2, "ONY_010", yeti);
        Check(yeti.Damage == 2 && yeti.Zone == p2.Opponent.BoardZone && p2.HandZone.Count == 0,
            "not lethal: no Dragonbane Shot is added");

        var g3 = NewGame(CardClass.HUNTER);
        var p3 = g3.Player1;
        ClearHand(p3);
        var wisp = Core2026Proof.Summon(p3.Opponent, "CS2_231"); // 1/1
        Play(g3, p3, "ONY_010", wisp);
        Check(wisp.Zone == p3.Opponent.GraveyardZone && p3.HandZone.Count == 0,
            "overkill on a 1/1 is not an Honorable Kill: no Dragonbane Shot is added");
    }
}
