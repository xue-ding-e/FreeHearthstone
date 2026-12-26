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
/// Runtime proofs for WildAlteracBatch3 (third slice of AV/ONY cards). Runs as part of --alterac-batch-only.
/// </summary>
internal static partial class AlteracBatchProof
{
    private static readonly (string Id, int Dbf, CardType Type, CardClass Class, int Cost, int Atk, int Health)[] Batch3Cards =
    {
        ("AV_100", 66875, CardType.MINION, CardClass.NEUTRAL, 4, 4, 4),
        ("AV_133", 70236, CardType.MINION, CardClass.NEUTRAL, 6, 2, 10),
        ("AV_145", 70282, CardType.MINION, CardClass.WARRIOR, 6, 6, 6),
        ("AV_257", 67778, CardType.MINION, CardClass.SHAMAN, 7, 6, 6),
        ("AV_267", 68061, CardType.MINION, CardClass.DEMONHUNTER, 6, 6, 6),
        ("AV_277", 69986, CardType.SPELL, CardClass.WARLOCK, 2, 0, 0),
        ("AV_291", 70247, CardType.MINION, CardClass.DRUID, 7, 4, 5),
        ("AV_293", 70292, CardType.MINION, CardClass.DRUID, 4, 2, 5),
        ("AV_312", 67756, CardType.MINION, CardClass.WARLOCK, 3, 3, 3),
        ("AV_313", 67757, CardType.MINION, CardClass.WARLOCK, 5, 2, 8),
        ("AV_400", 70396, CardType.SPELL, CardClass.ROGUE, 5, 0, 0),
        ("AV_661", 72549, CardType.SPELL, CardClass.DEMONHUNTER, 2, 0, 0),
        ("ONY_012", 71235, CardType.SPELL, CardClass.SHAMAN, 2, 0, 0),
        ("ONY_028", 71254, CardType.MINION, CardClass.PRIEST, 6, 4, 6),
        ("ONY_034", 71292, CardType.SPELL, CardClass.WARLOCK, 1, 0, 0),
    };

    private static readonly (string Id, int Dbf)[] Batch3Tokens =
    {
        ("AV_145e", 71041), ("AV_267e2", 71364), ("AV_293t", 71263), ("AV_313e", 73425),
        ("AV_400e", 70398), ("AV_661e2", 72551), ("ONY_012e", 71524), ("ONY_012t", 71525), ("ONY_028t", 71255),
    };

    private static void RunMore2()
    {
        RunCase(Registration3, "registration (third slice)");
        RunCase(DrekThar, "AV_100 Drek'Thar");
        RunCase(IcehoofProtector, "AV_133 Icehoof Protector");
        RunCase(CaptainGalvangar, "AV_145 Captain Galvangar");
        RunCase(BearonGlashear, "AV_257 Bearon Gla'shear");
        RunCase(CariaFelsoul, "AV_267 Caria Felsoul");
        RunCase(SeedsOfDestruction, "AV_277 Seeds of Destruction");
        RunCase(FrostsaberMatriarch, "AV_291 Frostsaber Matriarch");
        RunCase(WingCommander, "AV_293 Wing Commander");
        RunCase(SacrificialSummoner, "AV_312 Sacrificial Summoner");
        RunCase(HollowAbomination, "AV_313 Hollow Abomination");
        RunCase(SnowfallGraveyard, "AV_400 Snowfall Graveyard");
        RunCase(FieldOfStrife, "AV_661 Field of Strife");
        RunCase(SpiritMount, "ONY_012 Spirit Mount");
        RunCase(MidaPureLight, "ONY_028 Mi'da, Pure Light");
        RunCase(CurseOfAgony, "ONY_034 Curse of Agony");
    }

    private static void Registration3()
    {
        Check(Batch3Cards.Length == 15, "15 collectible cards in the third slice");
        foreach (var row in Batch3Cards)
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
        foreach (var row in Batch3Tokens)
        {
            var card = Cards.FromId(row.Id);
            Check(card != null && card.Implemented && card.AssetId == row.Dbf, row.Id + "/" + row.Dbf + " token registered");
            Check(!card.Collectible, row.Id + " is a non-collectible token/enchantment");
        }
        var agony = Cards.FromAssetId(71291);
        Check(agony != null && agony.Implemented && agony.AssetId == 71291 && !agony.Collectible
            && agony[GameTag.CASTSWHENDRAWN] == 1, "Agony (DBF 71291) is a registered Casts-When-Drawn token");
        Check(Cards.FromId("AV_133")[GameTag.FREEZE] == 1 && Cards.FromId("AV_133").Freeze,
            "AV_133 carries the printed Freeze-on-damage flag from its RefTag");
    }

    private static void DrekThar()
    {
        var g = NewGame();
        var p = g.Player1;
        ClearHand(p);
        SetDeck(p, "CS2_125", "CS2_231", "CS2_029"); // Grizzly (3), Wisp (0), Fireball spell (4)
        Play(g, p, "AV_100");
        var summoned = p.BoardZone.Where(m => m.Card.Id != "AV_100").ToArray();
        Check(summoned.Length == 1 && (summoned[0].Card.Id == "CS2_125" || summoned[0].Card.Id == "CS2_231"),
            "every deck minion costs less than Drek'Thar (4): summons one of them (" + (summoned.FirstOrDefault()?.Card.Id ?? "none") + ")");
        Check(p.DeckZone.Count == 2 && p.DeckZone.GetAll().Any(c => c.Card.Id == "CS2_029"),
            "the other minion and the spell stay in the deck; the 4-Cost spell does not disable the Battlecry");

        var g2 = NewGame();
        var p2 = g2.Player1;
        ClearHand(p2);
        SetDeck(p2, "CS2_125", "CS2_182", "CS2_029"); // Grizzly 3, Yeti 4 (= self Cost), Fireball
        Play(g2, p2, "AV_100");
        Check(p2.BoardZone.Count == 1 && p2.BoardZone.Single().Card.Id == "AV_100" && p2.DeckZone.Count == 3,
            "a minion costing the same as Drek'Thar disables the Battlecry");

        var g3 = NewGame();
        var p3 = g3.Player1;
        ClearHand(p3);
        SetDeck(p3);
        Play(g3, p3, "AV_100");
        Check(p3.BoardZone.Count == 1 && p3.BoardZone.Single().Card.Id == "AV_100", "empty deck: nothing is summoned");
    }

    private static void IcehoofProtector()
    {
        var g = NewGame();
        var p = g.Player1;
        ClearHand(p);
        var icehoof = (Minion)Play(g, p, "AV_133"); // 2/10 Taunt
        Check(icehoof.AttackDamage == 2 && icehoof.Health == 10 && icehoof.HasTaunt, "Icehoof Protector is a 2/10 with Taunt");
        var yeti = Core2026Proof.Summon(p.Opponent, "CS2_182"); // 4/5
        Core2026Proof.Attack(g, icehoof, yeti);
        Check(yeti.Damage == 2 && yeti.Health == 3 && yeti.IsFrozen, "a minion damaged by Icehoof Protector takes 2 and is Frozen");
        Check(icehoof.Damage == 4 && icehoof.Health == 6 && !icehoof.IsFrozen, "Icehoof Protector takes 4 and is not Frozen");

        var g2 = NewGame();
        var p2 = g2.Player1;
        ClearHand(p2);
        var icehoof2 = (Minion)Play(g2, p2, "AV_133");
        Core2026Proof.Attack(g2, icehoof2, p2.Opponent.Hero);
        Check(p2.Opponent.Hero.Damage == 2 && p2.Opponent.Hero.IsFrozen, "a hero damaged by Icehoof Protector takes 2 and is Frozen");
        Check(!p2.Hero.IsFrozen, "the controller's own hero is not Frozen");

        var g3 = NewGame();
        var p3 = g3.Player1;
        ClearHand(p3);
        var yeti3 = (Minion)Play(g3, p3, "CS2_182");
        var snapjaw = Core2026Proof.Summon(p3.Opponent, "CS2_119"); // 2/7
        Core2026Proof.Attack(g3, yeti3, snapjaw);
        Check(snapjaw.Damage == 4 && snapjaw.Zone == p3.Opponent.BoardZone && !snapjaw.IsFrozen,
            "a normal minion damaging a character does not Freeze it");
    }

    private static void CaptainGalvangar()
    {
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        ClearHand(p);
        var shieldA = ToHand(p, "SW_094"); // Heavy Plate: Gain 8 Armor (Short Tail batch)
        var shieldB = ToHand(p, "SW_094");
        Core2026Proof.PlayEntity(g, p, shieldA);
        Core2026Proof.PlayEntity(g, p, shieldB);
        Check(p.Hero.Armor == 16, "fixture: gained 16 Armor this game");
        var galvangar = (Minion)Play(g, p, "AV_145");
        Check(galvangar.AttackDamage == 9 && galvangar.Health == 9,
            "15+ Armor gained this game: gains +3/+3 (6/6 -> 9/9)");
        Check(galvangar[GameTag.CHARGE] == 1, "and gains Charge");
        Core2026Proof.Attack(g, galvangar, p.Opponent.Hero);
        Check(p.Opponent.Hero.Damage == 9, "Charge lets it attack the enemy hero immediately for 9");

        var g2 = NewGame(CardClass.WARRIOR);
        var p2 = g2.Player1;
        ClearHand(p2);
        Core2026Proof.PlayEntity(g2, p2, ToHand(p2, "SW_094")); // only 8 Armor
        var plain = (Minion)Play(g2, p2, "AV_145");
        Check(plain.AttackDamage == 6 && plain.Health == 6 && plain[GameTag.CHARGE] == 0,
            "only 8 Armor gained: no +3/+3 and no Charge");
    }

    private static void BearonGlashear()
    {
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        ClearHand(p);
        var frost1 = ToHand(p, "CS2_024");
        var frost2 = ToHand(p, "CS2_024");
        var bearon = ToHand(p, "AV_257");
        Core2026Proof.PlayEntity(g, p, frost1, p.Opponent.Hero);
        Core2026Proof.PlayEntity(g, p, frost2, p.Opponent.Hero);
        Check(p.Opponent.Hero.Damage == 6, "fixture: cast two Frostbolts (Frost spells) this game");
        Core2026Proof.PlayEntity(g, p, bearon);
        var tokens = p.BoardZone.Where(m => m.Card.Id == "AV_257t").ToArray();
        Check(tokens.Length == 2 && tokens.All(m => m.AttackDamage == 3 && m.Health == 4 && m.Freeze),
            "summons a 3/4 Frozen Stagguard for each Frost spell cast this game (2)");
        Check(p.BoardZone.Count == 3, "Bearon plus two Elementals are on the board");

        var g2 = NewGame(CardClass.SHAMAN);
        var p2 = g2.Player1;
        ClearHand(p2);
        Core2026Proof.PlayEntity(g2, p2, ToHand(p2, "CS2_029"), p2.Opponent.Hero); // Fireball, not Frost
        Play(g2, p2, "AV_257");
        Check(!p2.BoardZone.Any(m => m.Card.Id == "AV_257t"), "no Frost spells cast: summons nothing");
    }

    private static void CariaFelsoul()
    {
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        ClearHand(p);
        SetDeck(p, "EX1_310", "CS2_065", "CS2_182", "CS2_029"); // Doomguard (Demon), Voidwalker (Demon), Yeti, Fireball
        Play(g, p, "AV_267");
        var body = p.BoardZone.Single();
        Check(body.Card.Id == "EX1_310" || body.Card.Id == "CS2_065",
            "transforms into a copy of a Demon in the deck (" + body.Card.Id + ")");
        Check(body.AttackDamage == 6 && body.Health == 6 && body.BaseHealth == 6,
            "the transformed Demon is set to 6/6 by AV_267e2 Demonic");
        Check(p.DeckZone.Count == 4, "the Demon stays in the deck (a copy is used)");
        Check(!p.BoardZone.Any(m => m.Card.Id == "AV_267"), "Caria Felsoul no longer exists after the transformation");

        var g2 = NewGame(CardClass.DEMONHUNTER);
        var p2 = g2.Player1;
        ClearHand(p2);
        SetDeck(p2, "CS2_182", "CS2_029");
        Play(g2, p2, "AV_267");
        var plain = p2.BoardZone.Single();
        Check(plain.Card.Id == "AV_267" && plain.AttackDamage == 6 && plain.Health == 6,
            "no Demon in deck: stays Caria Felsoul 6/6");
    }

    private static void SeedsOfDestruction()
    {
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        ClearHand(p);
        SetDeck(p);
        Play(g, p, "AV_277");
        Check(p.DeckZone.Count == 4 && p.DeckZone.GetAll().All(c => c.Card.Id == "AV_316t4"),
            "shuffles four Fel Rifts into an empty deck");
        var drawn = Generic.Draw(p);
        var imps = p.BoardZone.Where(m => m.Card.Id == "AV_316t").ToArray();
        Check(imps.Length == 4 && imps.All(m => m.AttackDamage == 3 && m.Health == 3),
            "each Rift summons a 3/3 Dread Imp when drawn (4)");
        Check(p.DeckZone.Count == 0 && p.HandZone.Count == 0,
            "all four Rifts cast through and their replacement draws leave no card in hand or deck");
        Check(p.Hero.Damage == 1, "the final replacement draw from the empty deck is 1 Fatigue damage");
    }

    private static void FrostsaberMatriarch()
    {
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        ClearHand(p);
        ClearHand(p.Opponent);
        var matriarch = ToHand(p, "AV_291");
        Check(matriarch.Cost == 7 && matriarch.Card[GameTag.TAUNT] == 1 && matriarch.Card.IsRace(Race.BEAST),
            "Frostsaber Matriarch is a 7-Cost Taunt Beast");
        Core2026Proof.End(g); // opponent's turn
        Play(g, p.Opponent, "CS2_125"); // opponent summons a Beast
        g.AuraUpdate();
        Check(matriarch.Cost == 7, "an opponent's Beast does not reduce the Cost");
        Core2026Proof.End(g); // own turn 2
        Play(g, p, "CS2_125"); // Grizzly, own Beast #1
        g.AuraUpdate();
        Check(matriarch.Cost == 6, "one Beast you summoned this game: costs (1) less (7 -> 6)");
        Play(g, p, "CS2_125"); // own Beast #2
        g.AuraUpdate();
        Check(matriarch.Cost == 5, "two Beasts you summoned: costs (2) less (5)");
        Play(g, p, "CS2_182"); // non-Beast
        g.AuraUpdate();
        Check(matriarch.Cost == 5, "a non-Beast summon does not reduce the Cost");
        Core2026Proof.PlayEntity(g, p, matriarch);
        Check(matriarch.Zone == p.BoardZone && p.UsedMana == 5, "it is played for its reduced Cost (5)");
    }

    private static void WingCommander()
    {
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        ClearHand(p);
        var wing = (Minion)Play(g, p, "AV_293"); // 2/5 Rush
        Check(wing.IsRush && wing.AttackDamage == 2 && wing.Health == 5, "Wing Commander is a 2/5 with Rush");
        var gnome = Core2026Proof.Summon(p, "AV_121"); // 1/3
        var wisp = Core2026Proof.Summon(p.Opponent, "CS2_231"); // 1/1
        Core2026Proof.Attack(g, gnome, wisp);
        Check(wisp.Zone == p.Opponent.GraveyardZone, "fixture: the ally's 1 damage honorably kills the 1/1");
        var wyvern = p.BoardZone.SingleOrDefault(m => m.Card.Id == "AV_293t");
        Check(wyvern != null && wyvern.AttackDamage == 2 && wyvern.Health == 2 && wyvern.IsRush,
            "an ally's Honorable Kill summons a 2/2 Strike Wyvern with Rush");
        var footman = Core2026Proof.Summon(p.Opponent, "CS1_042"); // 1/2
        Core2026Proof.Attack(g, wing, footman);
        Check(footman.Zone == p.Opponent.GraveyardZone && wing.Health == 4, "Wing Commander itself honorably kills the 1/2");
        Check(p.BoardZone.Count(m => m.Card.Id == "AV_293t") == 2, "Wing Commander's own Honorable Kill also summons a Wyvern");

        var g2 = NewGame(CardClass.DRUID);
        var p2 = g2.Player1;
        ClearHand(p2);
        Play(g2, p2, "AV_293");
        var gnome2 = Core2026Proof.Summon(p2, "AV_121");
        var sturdy = Core2026Proof.Summon(p2.Opponent, "CS2_127"); // 1/4
        Core2026Proof.Attack(g2, gnome2, sturdy);
        Check(sturdy.Damage == 1 && sturdy.Zone == p2.Opponent.BoardZone, "fixture: 1/4 survives 1 damage");
        Check(!p2.BoardZone.Any(m => m.Card.Id == "AV_293t"), "not lethal: no Wyvern is summoned");
    }

    private static void SacrificialSummoner()
    {
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        ClearHand(p);
        SetDeck(p, "EX1_310", "CS2_125", "CS2_029"); // Doomguard (5), Grizzly (3), Fireball
        var ally = Core2026Proof.Summon(p, "CS2_182"); // 4-Cost Yeti
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182");
        var card = ToHand(p, "AV_312");
        var options = p.Options().Where(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == card.Id).ToArray();
        Check(options.Any(t => t.Target?.Id == ally.Id), "a friendly minion is a legal target");
        Check(!options.Any(t => t.Target?.Id == enemy.Id), "an enemy minion is not a legal target");
        Core2026Proof.PlayEntity(g, p, card, ally);
        Check(ally.Zone == p.GraveyardZone, "the targeted friendly minion (4-Cost Yeti) is destroyed");
        var doomed = p.BoardZone.SingleOrDefault(m => m.Card.Id == "EX1_310");
        Check(doomed != null && doomed.AttackDamage == 5 && doomed.Health == 7,
            "summons the 5-Cost minion from the deck (Doomguard: 4 + 1)");
        Check(p.DeckZone.Count == 2 && p.DeckZone.GetAll().Any(c => c.Card.Id == "CS2_125")
            && p.DeckZone.GetAll().Any(c => c.Card.Id == "CS2_029"), "Grizzly and Fireball stay in the deck");

        var g2 = NewGame(CardClass.WARLOCK);
        var p2 = g2.Player1;
        ClearHand(p2);
        SetDeck(p2, "CS2_125", "CS2_029"); // no 5-Cost minion
        var ally2 = Core2026Proof.Summon(p2, "CS2_182");
        Play(g2, p2, "AV_312", ally2);
        Check(ally2.Zone == p2.GraveyardZone, "fixture: the target is still destroyed");
        Check(p2.BoardZone.Count == 1 && p2.BoardZone.Single().Card.Id == "AV_312" && p2.DeckZone.Count == 2,
            "no minion costing (1) more in the deck: nothing is summoned");
    }

    private static void HollowAbomination()
    {
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        var op = p.Opponent;
        ClearHand(p);
        var wisp = Core2026Proof.Summon(op, "CS2_231"); // 1/1, Attack 1
        var yeti = Core2026Proof.Summon(op, "CS2_182"); // 4/5
        Ping(g, p.Hero, yeti, 4); // 4/1, Attack 4
        var abomination = (Minion)Play(g, p, "AV_313"); // 2/8
        Check(wisp.Zone == op.GraveyardZone && yeti.Zone == op.GraveyardZone,
            "1 damage to all enemy minions honorably kills both 1-Health minions");
        Check(abomination.AttackDamage == 7 && abomination.Health == 8,
            "Honorable Kill: gains the Attack of each honorably killed minion (1 + 4 = +5; 2/8 -> 7/8)");
        Check(p.Hero.Damage == 0 && op.Hero.Damage == 0, "heroes are not damaged");

        var g2 = NewGame(CardClass.WARLOCK);
        var p2 = g2.Player1;
        ClearHand(p2);
        var sturdy = Core2026Proof.Summon(p2.Opponent, "CS2_125"); // 3/3
        var abom2 = (Minion)Play(g2, p2, "AV_313");
        Check(sturdy.Damage == 1 && sturdy.Zone == p2.Opponent.BoardZone && abom2.AttackDamage == 2,
            "no enemy minion dies: no Attack is gained");
    }

    private static void SnowfallGraveyard()
    {
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        ClearHand(p);
        var graveyard = Play(g, p, "AV_400");
        Check(graveyard.Zone == p.SecretZone && ObjectiveRules.IsActive(graveyard), "installed objective");
        Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "AV_400e") == true,
            "controller receives the printed Bunkered Up double-Deathrattle enchantment");
        var imp = (Minion)Play(g, p, "AV_309"); // 4/1; Deathrattle: Summon a 4/1 Imp (AV_309t)
        Core2026Proof.Kill(g, imp);
        Check(p.BoardZone.Count(m => m.Card.Id == "AV_309t") == 2,
            "a friendly Deathrattle triggers twice: two 4/1 Imps are summoned");
        Core2026Proof.End(g); // own end 1
        Core2026Proof.End(g); // opponent end -> own turn 2
        Core2026Proof.End(g); // own end 2
        Core2026Proof.End(g); // opponent end -> own turn 3
        Core2026Proof.End(g); // own end 3 -> expires
        Check(graveyard.Zone == p.GraveyardZone, "the objective expires after three own turn ends");
        Check(!(p.AppliedEnchantments?.Any(e => e.Card.Id == "AV_400e") ?? false),
            "the double-Deathrattle enchantment is removed on expiry");
        Core2026Proof.End(g); // opponent end -> own turn 4
        var imp2 = (Minion)Play(g, p, "AV_309");
        Core2026Proof.Kill(g, imp2);
        Check(p.BoardZone.Count(m => m.Card.Id == "AV_309t") == 3,
            "after expiry a friendly Deathrattle triggers once more: one additional Imp (2 -> 3)");
    }

    private static void FieldOfStrife()
    {
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        var op = p.Opponent;
        ClearHand(p);
        var existing = Core2026Proof.Summon(p, "CS2_182"); // 4/5
        var enemy = Core2026Proof.Summon(op, "CS2_182"); // 4/5
        var field = Play(g, p, "AV_661");
        Check(field.Zone == p.SecretZone && ObjectiveRules.IsActive(field), "installed objective");
        Check(existing.AttackDamage == 5 && existing.Health == 5, "an existing friendly minion gets +1 Attack (4/5 -> 5/5)");
        Check(enemy.AttackDamage == 4, "an enemy minion is not buffed");
        var grizzly = Core2026Proof.Summon(p, "CS2_125"); // 3/3
        Check(grizzly.AttackDamage == 4 && grizzly.Health == 3, "a friendly minion summoned while active gets +1 Attack (3/3 -> 4/3)");
        Core2026Proof.End(g); // own end 1
        Core2026Proof.End(g); // opponent end -> own turn 2
        var second = Core2026Proof.Summon(p, "CS2_182");
        Check(second.AttackDamage == 5, "a turn-2 summon still gets +1 Attack");
        Core2026Proof.End(g); // own end 2
        Core2026Proof.End(g); // opponent end -> own turn 3
        Core2026Proof.End(g); // own end 3 -> expires
        Check(field.Zone == p.GraveyardZone, "the objective expires after three own turn ends");
        Check(existing.AttackDamage == 4 && grizzly.AttackDamage == 3 && second.AttackDamage == 4,
            "on expiry all printed AV_661e2 +1 Attack buffs are removed");
        Check(existing.Health == 5 && grizzly.Health == 3 && second.Health == 5 && enemy.AttackDamage == 4,
            "Health and enemy stats are unchanged");
        Core2026Proof.End(g); // opponent end -> own turn 4
        var after = Core2026Proof.Summon(p, "CS2_182");
        Check(after.AttackDamage == 4, "after expiry, newly summoned minions are not buffed");
    }

    private static void SpiritMount()
    {
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        ClearHand(p);
        var ally = Core2026Proof.Summon(p, "CS2_182"); // 4/5
        Play(g, p, "ONY_012", ally);
        Check(ally.AttackDamage == 5 && ally.Health == 7, "+1/+2 makes the 4/5 a 5/7");
        Check(ally[GameTag.SPELLPOWER] == 1, "target gains Spell Damage +1");
        var frostbolt = ToHand(p, "CS2_024");
        Core2026Proof.PlayEntity(g, p, frostbolt, p.Opponent.Hero);
        Check(p.Opponent.Hero.Damage == 4, "Frostbolt deals 3 + 1 Spell Damage = 4 to the enemy hero");
        Core2026Proof.Kill(g, ally);
        var raptor = p.BoardZone.SingleOrDefault(m => m.Card.Id == "ONY_012t");
        Check(raptor != null && raptor.AttackDamage == 1 && raptor.Health == 2 && raptor[GameTag.SPELLPOWER] == 1,
            "when the enchanted minion dies, summon a 1/2 Spirit Raptor with Spell Damage +1");

        // The granted effect only belongs to the enchanted minion.
        var g2 = NewGame(CardClass.SHAMAN);
        var p2 = g2.Player1;
        ClearHand(p2);
        var plain = Core2026Proof.Summon(p2, "CS2_182");
        Core2026Proof.Kill(g2, plain);
        Check(!p2.BoardZone.Any(m => m.Card.Id == "ONY_012t") && !p2.BoardZone.Any(m => m.Card.Id == "ONY_012"),
            "an unenchanted minion does not summon a Spirit Raptor");
    }

    private static void MidaPureLight()
    {
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        ClearHand(p);
        SetDeck(p);
        var mida = (Minion)Play(g, p, "ONY_028");
        Check(mida.AttackDamage == 4 && mida.Health == 6 && mida.HasDivineShield && mida.HasLifeSteal,
            "Mi'da, Pure Light is a 4/6 with Divine Shield and Lifesteal");
        Core2026Proof.Kill(g, mida);
        Check(mida.Zone == p.GraveyardZone && p.DeckZone.Count == 1
            && p.DeckZone.GetAll().Single().Card.Id == "ONY_028t",
            "Deathrattle shuffles a Fragment of Mi'da into the deck");
        var drawn = Generic.Draw(p);
        var returned = p.BoardZone.SingleOrDefault(m => m.Card.Id == "ONY_028");
        Check(returned != null && returned.AttackDamage == 4 && returned.Health == 6
            && returned.HasDivineShield && returned.HasLifeSteal,
            "drawing the Fragment resummons Mi'da, Pure Light as a fresh 4/6 with Divine Shield and Lifesteal");
        Check(p.DeckZone.Count == 0 && p.HandZone.Count == 0,
            "the Fragment casts when drawn and its replacement draw leaves no card in hand or deck");
        Check(p.Hero.Damage == 1, "the replacement draw from the empty deck deals 1 Fatigue damage");
    }

    private static void CurseOfAgony()
    {
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        var op = p.Opponent;
        ClearHand(p);
        ClearHand(op);
        SetDeck(op, "CS2_029", "CS2_024");
        Play(g, p, "ONY_034");
        Check(op.DeckZone.Count == 5, "shuffles three Agonies into the opponent's deck (2 -> 5)");
        var agonyCard = Cards.FromAssetId(71291);
        var agonies = op.DeckZone.GetAll().Where(c => c.Card.Id == agonyCard.Id).ToArray();
        Check(agonies.Length == 3, "three Agony tokens are shuffled into the opponent's deck");
        // Arrange a deterministic draw: one Agony on top, one normal card under it; park the rest.
        var agony = agonies[0];
        foreach (var c in op.DeckZone.GetAll().ToArray())
        {
            op.DeckZone.Remove(c);
            if (c.Id != agony.Id) op.SetasideZone.Add(c);
        }
        op.DeckZone.Add(agony, 0);
        op.DeckZone.Add(Entity.FromCard(op, Cards.FromId("CS2_182")), 1);
        Check(op.Hero.Fatigue == 0 && op.Hero.Damage == 0, "fixture: opponent has no Fatigue yet");
        var drawn = Generic.Draw(op, agony);
        Check(op.Hero.Fatigue == 1 && op.Hero.Damage == 1, "drawing an Agony deals Fatigue damage (first Fatigue hit = 1)");
        Check(op.HandZone.Count == 1 && op.HandZone.Single().Card.Id == "CS2_182",
            "Agony casts when drawn and draws the replacement card (Yeti)");
        Check(!op.HandZone.Any(h => h.Card.Id == agonyCard.Id), "the Agony does not stay in hand");
        Check(p.Hero.Damage == 0, "only the drawing opponent takes the Fatigue damage");
    }
}
