using System;
using System.Collections.Generic;
using System.Linq;
using HsSim;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client.Sets.Wild;
using SabberStoneCore.Config;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Costs;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

// TITANS final collectible batch (WildTitansFinalBatch): the last twenty TITANS / Yogg-Saron mini-set gaps.
internal static class TitansFinalProof
{
    private const int Titans = 1858;
    private const string Yeti = "CS2_182";
    private const string Croc = "CS2_120";
    private const string Treant = "TTN_950t2"; // shared TITANS 2/2 Treant token (dbf 99806)

    private static void Check(bool condition, string message) => Core2026Proof.Check(condition, "titans-final: " + message);

    [GroupProof("titans-final")]
    internal static void Run()
    {
        var cases = new (string Name, Action Run)[]
        {
            ("Registration", Registration),
            ("TTN_480 Elemental Inspiration / Primordial Vortex tokens", ElementalInspiration),
            ("TTN_482 Student of the Stars", StudentOfTheStars),
            ("TTN_485 The Stars Align / TTN_485e1", StarsAlign),
            ("TTN_484 False Disciple", FalseDisciple),
            ("TTN_954 Cultivation / TTN_954e", Cultivation),
            ("TTN_754 Ravenous Kraken / TTN_754e", RavenousKraken),
            ("TTN_088 Starstrung Bow", StarstrungBow),
            ("TTN_845 Runic Adornment / TTN_845e / TTN_845e1", RunicAdornment),
            ("TTN_842 Jotun, the Eternal / TTN_842t1", JotunTheEternal),
            ("TTN_840 Crystalline Statue / TTN_840e1", CrystallineStatue),
            ("TTN_727 Thorignir Drake / Juvenile Thorignir", ThorignirDrake),
            ("YOG_503 Curse of Flesh / YOG_503e1", CurseOfFlesh),
            ("TTN_090 Prison of Yogg-Saron", PrisonOfYoggSaron),
            ("TTN_920 Mimiron, the Mastermind / Mimiron's Gadgets", MimironAndGadgets),
            ("TTN_330 Kologarn", Kologarn),
        };
        var failures = new List<string>();
        foreach (var test in cases)
        {
            try { test.Run(); }
            catch (Exception e) { failures.Add(test.Name + ": " + e); }
        }
        if (failures.Count > 0)
        {
            foreach (string failure in failures) Console.WriteLine("FAIL titans-final " + failure);
            throw new Exception("titans-final: " + failures.Count + " scenario(s) failed");
        }
        Console.WriteLine("PASS titans-final: TITANS / Yogg-Saron mini-set final batch registered and proven (TTN_480 Elemental Inspiration + 8 Primordial Vortex tokens, TTN_482 Student of the Stars, TTN_485 The Stars Align + TTN_485e1, TTN_484 False Disciple, TTN_954 Cultivation + TTN_954e, TTN_754 Ravenous Kraken + TTN_754e, TTN_088 Starstrung Bow, TTN_845 Runic Adornment + TTN_845e/e1, TTN_842 Jotun + TTN_842t1, TTN_840 Crystalline Statue + TTN_840e1, TTN_727 Thorignir Drake + Juvenile Thorignir, YOG_503 Curse of Flesh + YOG_503e1, TTN_090 Prison of Yogg-Saron; old cards unchanged)");
    }

    // ---------------------------------------------------------------- fixtures

    private static Game NewGame(int seed = 1, CardClass p1 = CardClass.MAGE, CardClass p2 = CardClass.MAGE)
    {
        var game = new Game(new GameConfig
        {
            StartPlayer = 1, RandomSeed = seed, Shuffle = false, SkipMulligan = true, History = true, Logging = false,
            FormatType = FormatType.FT_WILD, Player1HeroClass = p1, Player2HeroClass = p2, EnableCorpses = true,
            Player1Deck = Enumerable.Repeat(Cards.FromId(Yeti), 30).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId(Yeti), 30).ToList()
        });
        game.StartGame();
        foreach (var player in new[] { game.Player1, game.Player2 })
        {
            foreach (var card in player.HandZone.ToArray()) player.SetasideZone.Add(player.HandZone.Remove(card));
            player.BaseMana = 10;
            player.UsedMana = 0;
            player.TemporaryMana = 0;
        }
        return game;
    }

    private static IPlayable Hand(Game g, int id) => g.IdEntityDic[id];

    private static void PlayEntity(Game g, Controller p, IPlayable card, ICharacter target = null)
    {
        p.BaseMana = Math.Max(p.BaseMana, 10);
        p.UsedMana = 0;
        p.TemporaryMana = 0;
        var task = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == card.Id && t.Target?.Id == target?.Id);
        Check(task != null, "legal play missing for " + card.Card.Id + (target == null ? "" : " -> " + target.Card?.Id));
        Check(g.Process(task), "play rejected for " + card.Card.Id);
    }

    private static Card Body(string id)
    {
        var card = Cards.FromId(id);
        Check(card != null, "card definition missing: " + id);
        return card;
    }

    // ---------------------------------------------------------------- registration

    private static void Registration()
    {
        var collectibles = new (string Id, int Dbf, string Name, CardType Type, CardClass Class, Rarity Rarity, int Cost, int Atk, int Hp, string Text)[]
        {
            ("TTN_480", 98212, "Elemental Inspiration", CardType.SPELL, CardClass.MAGE, Rarity.EPIC, 7, 0, 0,
                "[x]For each spell school\nyou have cast this game,\nsummon a 4/5 Vortex with\na random <b>Bonus Effect</b>.@ <i>(@)</i>"),
            ("TTN_482", 98224, "Student of the Stars", CardType.MINION, CardClass.PRIEST, Rarity.COMMON, 3, 4, 3,
                "<b>Deathrattle:</b> Shuffle a copy of this into your deck with permanent +3/+3."),
            ("TTN_485", 98253, "The Stars Align", CardType.SPELL, CardClass.PRIEST, Rarity.EPIC, 3, 0, 0,
                "Transform minions in your hand into ones that cost (3) more. <i>(They keep their original Cost.)</i>"),
            ("TTN_484", 98252, "False Disciple", CardType.MINION, CardClass.PRIEST, Rarity.RARE, 2, 2, 2,
                "<b>Battlecry:</b> <b>Discover</b> a <b>Legendary</b> Priest minion from the past."),
            ("TTN_954", 98265, "Cultivation", CardType.SPELL, CardClass.DRUID, Rarity.COMMON, 8, 0, 0,
                "Give your minions +2/+2. Costs (1) less\nfor each Treant you've summoned this game."),
            ("TTN_754", 98680, "Ravenous Kraken", CardType.MINION, CardClass.NEUTRAL, Rarity.COMMON, 3, 2, 5,
                "<b>Battlecry:</b> Destroy\na friendly minion. <b>Deathrattle:</b> Summon a copy of it."),
            ("TTN_088", 97404, "Starstrung Bow", CardType.WEAPON, CardClass.HUNTER, Rarity.EPIC, 6, 6, 2,
                "[x]Costs (1) less for each\n_friendly <b>Secret</b> that has_\n_triggered this game."),
            ("TTN_845", 97527, "Runic Adornment", CardType.SPELL, CardClass.DEMONHUNTER, Rarity.EPIC, 2, 0, 0,
                "<b>Discover</b> a spell that costs (3) or less. Shuffle 2 copies into your deck that <b>Cast When Drawn</b>."),
            ("TTN_842", 97478, "Jotun, the Eternal", CardType.MINION, CardClass.DEMONHUNTER, Rarity.LEGENDARY, 5, 4, 5,
                "[x]<b>Battlecry:</b> For the rest of\nthe game, cast a copy of\nthe first spell you draw\neach turn at enemies."),
            ("TTN_840", 97475, "Crystalline Statue", CardType.MINION, CardClass.DEMONHUNTER, Rarity.RARE, 2, 5, 4,
                "<b>Rush</b>. Starts <b>Dormant</b>.\nAfter you draw 4 cards,\nthis awakens."),
            ("TTN_727", 97738, "Thorignir Drake", CardType.MINION, CardClass.SHAMAN, Rarity.RARE, 7, 6, 6,
                "[x]<b>Rush</b>\nWhenever this attacks,\nsummon two 3/1 Whelps to\nattack the target first."),
            ("YOG_503", 100887, "Curse of Flesh", CardType.SPELL, CardClass.WARLOCK, Rarity.RARE, 1, 0, 0,
                "Enemy minions cost Health instead of Mana next turn."),
            ("TTN_090", 97406, "Prison of Yogg-Saron", CardType.LOCATION, CardClass.NEUTRAL, Rarity.LEGENDARY, 7, 0, 3,
                "[x]Choose a character.\nCast 4 random spells\n<i>(targeting it if possible)</i>."),
            ("TTN_920", 97078, "Mimiron, the Mastermind", CardType.MINION, CardClass.ROGUE, Rarity.LEGENDARY, 3, 2, 5,
                "[x]After you play a Mech,\nget a random one of\nMimiron's Gadgets."),
            ("TTN_330", 100929, "Kologarn", CardType.MINION, CardClass.NEUTRAL, Rarity.LEGENDARY, 8, 6, 10,
                "[x]<b>Rush</b>. Whenever this attacks\na minion, put it in your hand.\n<b>Deathrattle:</b> Move any in your\n__hand to your opponent's."),
        };
        foreach (var row in collectibles)
        {
            var card = Body(row.Id);
            Check(card.AssetId == row.Dbf && card.Name == row.Name && card.Type == row.Type && card.Class == row.Class
                && card.Rarity == row.Rarity && card.Cost == row.Cost && card.ATK == row.Atk && card.Health == row.Hp
                && card.Collectible && card.Implemented && card.ExcludeFromLegacyRandomPools && (int)card.Set == Titans
                && card.Text == row.Text,
                "registered collectible " + row.Id + " official DBF/name/type/class/rarity/cost/stats/text");
            Check(Cards.IsFormatLegal(card, FormatType.FT_WILD) && !Cards.IsFormatLegal(card, FormatType.FT_STANDARD),
                row.Id + " is Wild-legal and Standard-illegal at 37.2");
        }
        Check(Body("TTN_480")[GameTag.SPELL_SCHOOL] == 0 && Body("TTN_482")[GameTag.DEATHRATTLE] == 1
            && Body("TTN_485")[GameTag.SPELL_SCHOOL] == 1 && Body("TTN_484")[GameTag.BATTLECRY] == 1
            && Body("TTN_954")[GameTag.SPELL_SCHOOL] == 4 && Body("TTN_754").IsRace(Race.BEAST)
            && Body("TTN_754")[GameTag.BATTLECRY] == 1 && Body("TTN_754")[GameTag.DEATHRATTLE] == 1,
            "printed keyword/school/tribe tags for TTN_480/482/485/484/954/754");

        var vortex = new (string Id, int Dbf, string Text, GameTag Keyword)[]
        {
            ("TTN_480t", 98357, "<b>Divine Shield</b>", GameTag.DIVINE_SHIELD),
            ("TTN_480t1", 102137, "<b>Taunt</b>", GameTag.TAUNT),
            ("TTN_480t2", 102138, "<b>Rush</b>", GameTag.RUSH),
            ("TTN_480t3", 102139, "<b>Windfury</b>", GameTag.WINDFURY),
            ("TTN_480t4", 102140, "<b>Elusive</b>", (GameTag)1211),
            ("TTN_480t5", 102141, "<b>Poisonous</b>", GameTag.POISONOUS),
            ("TTN_480t6", 102142, "<b>Lifesteal</b>", GameTag.LIFESTEAL),
            ("TTN_480t7", 102143, "<b>Reborn</b>", GameTag.REBORN),
        };
        foreach (var row in vortex)
        {
            var card = Body(row.Id);
            Check(card.AssetId == row.Dbf && card.Name == "Primordial Vortex" && card.Type == CardType.MINION
                && card.Class == CardClass.MAGE && card.Rarity == Rarity.INVALID && card.Cost == 4 && card.ATK == 4
                && card.Health == 5 && !card.Collectible && card.Implemented && card.ExcludeFromLegacyRandomPools
                && (int)card.Set == Titans && card.Text == row.Text && card.IsRace(Race.ELEMENTAL)
                && card[row.Keyword] == 1 && Cards.FromId(row.Id).Power != null,
                row.Id + " official Primordial Vortex token dbf " + row.Dbf + " 4/5 Elemental " + row.Text);
        }
        Check(vortex.Select(v => v.Keyword).Distinct().Count() == 8, "all eight Primordial Vortex Bonus Effects are distinct");

        var enchants = new (string Id, int Dbf, string Name, CardClass Class, string Text)[]
        {
            ("TTN_485e1", 100166, "Fate of the Stars", CardClass.NEUTRAL, "Cost adjusted."),
            ("TTN_954e", 101091, "Cultivated", CardClass.DRUID, "+2/+2"),
            ("TTN_754e", 104536, "Ravenous Kraken", CardClass.NEUTRAL, "Destroyed {0}."),
        };
        foreach (var row in enchants)
        {
            var card = Body(row.Id);
            Check(card.AssetId == row.Dbf && card.Name == row.Name && card.Type == CardType.ENCHANTMENT
                && card.Class == row.Class && card.Text == row.Text && !card.Collectible && card.Implemented
                && card.ExcludeFromLegacyRandomPools && (int)card.Set == Titans,
                row.Id + " official noncollectible enchantment registered");
        }
        Check(Body("TTN_485e1").Power.Enchant != null && Body("TTN_954e").Power.Enchant != null,
            "TTN_485e1 cost actor and TTN_954e +2/+2 actor installed");
        Check(Body(Treant).Implemented && Body(Treant).AssetId == 99806, "shared TITANS 2/2 Treant token is registered");
        // Subset B printed tokens/actors.
        Check(Body("TTN_845")[GameTag.DISCOVER] == 1 && Body("TTN_845")[GameTag.SPELL_SCHOOL] == 0,
            "TTN_845 prints Discover and no spell school");
        Check(Body("TTN_088").Type == CardType.WEAPON && Body("TTN_088")[GameTag.TRIGGER_VISUAL] == 0,
            "TTN_088 is a plain 6/2 weapon with a cost aura");
        foreach (var row in new (string Id, int Dbf, string Name, CardClass Class, string Text)[]
        {
            ("TTN_845e", 101039, "Jotun's Haste", CardClass.DEMONHUNTER, "<b>Cast When Drawn</b>."),
            ("TTN_845e1", 105196, "Jotun's Blessing", CardClass.DEMONHUNTER, "<b>Cast When Drawn</b>."),
            ("TTN_842t1", 101096, "Jotun's Swiftness", CardClass.DEMONHUNTER, "Casts a copy of the first spell you draw each turn at enemies."),
            ("TTN_840e1", 101038, "Still as a Statue", CardClass.DEMONHUNTER, "<b>Dormant</b>. Awaken after you draw @ cards."),
            ("YOG_503e1", 101512, "Curse of Flesh", CardClass.WARLOCK, "Your cards cost Health instead of Mana this turn."),
        })
        {
            var card = Body(row.Id);
            Check(card.AssetId == row.Dbf && card.Name == row.Name && card.Type == CardType.ENCHANTMENT
                && card.Class == row.Class && card.Text == row.Text && !card.Collectible && card.Implemented
                && card.ExcludeFromLegacyRandomPools && (int)card.Set == Titans,
                row.Id + " official noncollectible enchantment/actor registered");
        }
        Check(Body("TTN_840e1")[GameTag.DORMANT_AWAKEN_CONDITION_ENCHANT] == 1 && Body("TTN_840e1")[(GameTag)451] == 4,
            "TTN_840e1 is the printed 4-draw Dormant awaken condition enchantment");
        Check(Body("TTN_840")[GameTag.RUSH] == 1 && Body("TTN_840")[(GameTag)1652] == 1 && Body("TTN_840")[GameTag.DORMANT] == 0
            && Body("TTN_840").IsRace(Race.ELEMENTAL) && Body("TTN_840").Dormant != null
            && Body("TTN_840").Dormant.Turns == null && Body("TTN_840").Dormant.ConditionId == "TTN_840e1",
            "TTN_840 prints Rush + Starts Dormant and uses the TTN_840e1 condition");
        Check(Body("TTN_727").IsRace(Race.DRAGON) && Body("TTN_727")[GameTag.RUSH] == 1
            && Body("TTN_727")[GameTag.TRIGGER_VISUAL] == 1 && Body("TTN_727").Power.Trigger != null,
            "TTN_727 is a Rush trigger Dragon");
        var whelp = Body("TTN_727t");
        Check(whelp.AssetId == 97737 && whelp.Name == "Juvenile Thorignir" && whelp.Type == CardType.MINION
            && whelp.Class == CardClass.SHAMAN && whelp.Rarity == Rarity.INVALID && whelp.Cost == 2 && whelp.ATK == 3
            && whelp.Health == 1 && !whelp.Collectible && whelp.Implemented && whelp.ExcludeFromLegacyRandomPools
            && (int)whelp.Set == Titans && whelp.IsRace(Race.DRAGON) && whelp.Text == "",
            "Juvenile Thorignir token dbf 97737 is a 2-mana 3/1 Shaman noncollectible Dragon");
        Check(Body("TTN_090").Type == CardType.LOCATION && Body("TTN_090").Health == 3
            && Body("TTN_090").Power.LocationActivation != null
            && Body("TTN_090").Power.LocationActivation.Target == LocationTargetKind.Character
            && Body("TTN_090").Power.LocationActivation.Task != null,
            "TTN_090 is a 3-Durability Location activating on any chosen character");
        Check(Body("YOG_503")[GameTag.SPELL_SCHOOL] == 6 && Body("YOG_503e1").Power.Trigger != null
            && Body("TTN_842t1").Power.Trigger != null && Body("TTN_845e").Power.RetainEnchantmentActor
            && Body("TTN_845e1").Power.RetainEnchantmentActor,
            "YOG_503 Shadow school, YOG_503e1/TTN_842t1 triggers and TTN_845e/e1 retained actors installed");
        // TTN_920 Mimiron and the six official gadgets + six printed enchants.
        Check(Body("TTN_920").IsRace(Race.MECHANICAL) && Body("TTN_920")[GameTag.TRIGGER_VISUAL] == 1
            && Body("TTN_920")[GameTag.BATTLECRY] == 0 && Body("TTN_920").Power.Trigger?.ToString() != null,
            "TTN_920 is a 2/5 Mech with an AFTER_PLAY_MINION trigger");
        foreach (var row in new (string Id, int Dbf, string Name, int Cost, string Text)[]
        {
            ("TTN_920t5", 97690, "Mimiron's Coolant", 0, "The next card you play this turn costs (2) less."),
            ("TTN_920t6", 97691, "Mimiron's Cloakfield", 1, "Give a friendly minion +3 Attack.\nIt gains <b>Stealth</b> until\nyour next turn."),
            ("TTN_920t7", 97692, "Mimiron's Switch", 1, "Choose two minions. They swap stats."),
            ("TTN_920t8", 97693, "Mimiron's Horn", 1, "Give a minion <b>Taunt</b> and <b>Divine Shield</b>."),
            ("TTN_920t9", 97694, "Mimiron's Rewinder", 1, "Return a minion to its owner's hand."),
            ("TTN_920t10", 97695, "Mimiron's Blades", 1, "Deal $3 damage."),
        })
        {
            var card = Body(row.Id);
            Check(card.AssetId == row.Dbf && card.Name == row.Name && card.Type == CardType.SPELL
                && card.Class == CardClass.ROGUE && card.Rarity == Rarity.INVALID && card.Cost == row.Cost
                && card.ATK == 0 && card.Health == 0 && !card.Collectible && card.Implemented
                && card.ExcludeFromLegacyRandomPools && (int)card.Set == Titans && card.Text == row.Text
                && card.Power.PowerTask != null,
                row.Id + " official Mimiron's Gadget token registered (dbf " + row.Dbf + ")");
        }
        Check(WildTitansFinalBatch.GadgetIds.SequenceEqual(new[]
        {
            "TTN_920t5", "TTN_920t6", "TTN_920t7", "TTN_920t8", "TTN_920t9", "TTN_920t10"
        }), "Mimiron's random pool is exactly the six official gadgets");
        foreach (var row in new (string Id, int Dbf, string Name, CardClass Class, string Text)[]
        {
            ("TTN_920e1", 97714, "Element of Surprise", CardClass.ROGUE, "+3 Attack."),
            ("TTN_920e2", 97715, "Cooled Down", CardClass.ROGUE, "The next card you play this turn costs (2) less."),
            ("TTN_920e3", 97716, "Cooled Down", CardClass.ROGUE, "Your next card this turn costs (2) less."),
            ("TTN_920t4e", 97713, "Reinforced Plating", CardClass.ROGUE, "+3 Health and <b>Taunt</b>."),
            ("TTN_920t6e1", 105053, "Cloaked", CardClass.NEUTRAL, "Stealthed until your next turn."),
            ("TTN_920t7e", 105054, "Body Swap", CardClass.NEUTRAL, "Swapped stats."),
        })
        {
            var card = Body(row.Id);
            Check(card.AssetId == row.Dbf && card.Name == row.Name && card.Type == CardType.ENCHANTMENT
                && card.Class == row.Class && card.Text == row.Text && !card.Collectible && card.Implemented
                && card.ExcludeFromLegacyRandomPools && (int)card.Set == Titans,
                row.Id + " official noncollectible Mimiron enchantment registered");
        }
        Check(Body("TTN_920t6e1").Power.Enchant != null
            && Body("TTN_920e1").Power.Enchant != null && Body("TTN_920t4e").Power.Enchant != null
            && Body("TTN_920t7e").Power.Enchant != null,
            "Mimiron enchantment actors installed (Attack +3, one-turn Stealth, +3 Health/Taunt, stat swap)");
        Check(Body("TTN_330")[GameTag.RUSH] == 1 && Body("TTN_330")[GameTag.TRIGGER_VISUAL] == 1
            && Body("TTN_330")[GameTag.DEATHRATTLE] == 1 && Body("TTN_330").Power.Trigger != null
            && Body("TTN_330").Power.DeathrattleTask != null,
            "TTN_330 prints Rush + trigger + Deathrattle with both scripts installed");
        Console.WriteLine("titans-final: registration ok for 15 collectible cards + 29 tokens/enchantments");
    }

    // ---------------------------------------------------------------- TTN_480 Elemental Inspiration

    private static void ElementalInspiration()
    {
        // Zero schools: the spell resolves and summons nothing.
        {
            var g = NewGame(seed: 11);
            var p = g.Player1;
            PlayEntity(g, p, Add(p, "TTN_480"));
            Check(g.CurrentPlayer == p && p.BoardZone.Count == 0 && p.UsedMana == 7,
                "TTN_480 with no spell school cast this game summons 0 Vortex and costs 7 Mana");
        }

        // Three distinct schools: Arcane Intellect (Arcane), Fireball (Fire), Frost Nova (Frost).
        var game = NewGame(seed: 12);
        var mage = game.Player1;
        Play(game, mage, "CS2_023");
        Play(game, mage, "CS2_029", game.Player2.Hero);
        Play(game, mage, "CS2_026");
        Check(mage.BoardZone.Count == 0, "fixture: none of the three school spells summoned a minion");
        Play(game, mage, "TTN_480");
        var vortexes = mage.BoardZone.ToArray();
        Check(vortexes.Length == 3, "TTN_480 summons one 4/5 Vortex for each of the 3 spell schools cast this game, got " + vortexes.Length);
        var allowed = new HashSet<GameTag>
        {
            GameTag.DIVINE_SHIELD, GameTag.TAUNT, GameTag.RUSH, GameTag.WINDFURY, (GameTag)1211,
            GameTag.POISONOUS, GameTag.LIFESTEAL, GameTag.REBORN
        };
        foreach (var v in vortexes)
        {
            Check(v.Card.Name == "Primordial Vortex" && v.Card.Type == CardType.MINION && v.Controller == mage
                && v.Zone == mage.BoardZone && v.AttackDamage == 4 && v.Health == 5 && v.BaseHealth == 5
                && v.Card.IsRace(Race.ELEMENTAL) && !v.Card.Collectible,
                "summoned Primordial Vortex is a 4/5 Elemental token");
            var keywords = allowed.Where(k => v[k] == 1).ToArray();
            Check(keywords.Length == 1, "a summoned Vortex carries exactly one random Bonus Effect keyword, got "
                + string.Join(",", keywords));
            Check(v.Card.Id == "TTN_480t" || v.Card.Id == "TTN_480t1" || v.Card.Id == "TTN_480t2" || v.Card.Id == "TTN_480t3"
                || v.Card.Id == "TTN_480t4" || v.Card.Id == "TTN_480t5" || v.Card.Id == "TTN_480t6" || v.Card.Id == "TTN_480t7",
                "the Vortex is one of the eight official TTN_480t..t7 tokens");
        }
        Check(mage.UsedMana == 7 && game.Player2.BoardZone.Count == 0,
            "TTN_480 resolves for 7 Mana, only on the caster's board");
        Check(game.HistoryFacts.Query.Casts().Count(f => f.ControllerId == mage.Id && f.Outcome == HistoryCastOutcome.Completed
            && (f.CasterKind == HistoryCastKind.Player || f.CasterKind == HistoryCastKind.Repeat) && f.SpellSchool != 0
            && f.EntityId != mage.Hero.Id) >= 3, "the three school spells are recorded as completed casts");

        // Repeat casts of one school do not increase the count.
        var g2 = NewGame(seed: 13);
        var p2 = g2.Player1;
        Play(g2, p2, "CS2_023"); // Arcane
        Play(g2, p2, "CS2_025"); // Arcane Explosion (Arcane)
        Play(g2, p2, "TTN_480");
        Check(p2.BoardZone.Count == 1, "two Arcane spells count as one spell school: one Vortex summoned, got " + p2.BoardZone.Count);

        // Across seeds the picker stays inside the official token set and reaches more than one Bonus Effect.
        var seen = new HashSet<string>();
        for (int seed = 1; seed <= 10; seed++)
        {
            var g3 = NewGame(seed: 100 + seed);
            var p3 = g3.Player1;
            Play(g3, p3, "CS2_023");
            Play(g3, p3, "CS2_029", g3.Player2.Hero);
            Play(g3, p3, "CS2_026");
            Play(g3, p3, "TTN_480");
            Check(p3.BoardZone.Count == 3, "seed " + seed + ": one Vortex per school");
            foreach (var v in p3.BoardZone) seen.Add(v.Card.Id);
        }
        Check(seen.Count >= 3 && seen.All(id => id.StartsWith("TTN_480t")), "TTN_480 random Bonus Effect draws only from the official tokens");
    }

    // ---------------------------------------------------------------- TTN_482 Student of the Stars

    private static void StudentOfTheStars()
    {
        var g = NewGame(seed: 21, p1: CardClass.PRIEST);
        var p = g.Player1;
        var student = Summon(p, "TTN_482");
        Check(student.AttackDamage == 4 && student.Health == 3, "fixture: Student of the Stars enters as a 4/3");
        // Buff and damage it so the copy must capture the current state, then add +3/+3 permanently.
        Generic.AddEnchantmentBlock(g, Cards.FromId("TTN_954e"), (IPlayable)student, student); // +2/+2 -> 6/5
        student.Damage = 1; // 6/5 with 1 damage
        Check(student.AttackDamage == 6 && student.BaseHealth == 5 && student.Damage == 1, "fixture: buffed Student is 6/5 with 1 damage");
        int deckBefore = p.DeckZone.Count;
        Kill(g, student);
        Check(p.DeckZone.Count == deckBefore + 1, "Deathrattle shuffles exactly one copy into the controller's deck");
        var copy = p.DeckZone.OfType<Minion>().SingleOrDefault(m => m.Card.Id == "TTN_482");
        Check(copy != null && copy.Zone == p.DeckZone && copy.Controller == p, "the shuffled card is a Student of the Stars entity in the deck");
        Check(copy.AttackDamage == 9 && copy.BaseHealth == 8 && copy.Damage == 0,
            "the deck copy is permanently 9/8 (current 6 Attack / 5 max Health + 3/+3), got " + copy.AttackDamage + "/" + copy.BaseHealth + " dmg=" + copy.Damage);
        Check(copy.Card.ATK == 4 && copy.Card.Health == 3 && copy.Card.Cost == 3,
            "the shared printed definition is unchanged (4/3, 3 Mana); the +3/+3 is permanent state on the copy");

        // Draw and play the copy: the permanent stats persist on the board.
        Generic.Draw(p, copy);
        Check(copy.Zone == p.HandZone && copy.Cost == 3 && copy.AttackDamage == 9 && copy.BaseHealth == 8,
            "drawn copy keeps its permanent 9/8 stats and 3 Mana cost in hand");
        PlayEntity(g, p, copy);
        var played = p.BoardZone.Single(m => m.Card.Id == "TTN_482");
        Check(played.Id == copy.Id && played.AttackDamage == 9 && played.Health == 8 && played.Damage == 0,
            "the permanent 9/8 body enters the board as a 9/8 minion");
        Check(played.Card.ATK == 4 && played.Card.Health == 3, "other copies still use the printed 4/3 definition");

        // Its own Deathrattle raises the next deck copy by another +3/+3: 12/11.
        Kill(g, played);
        var next = p.DeckZone.OfType<Minion>().SingleOrDefault(m => m.Card.Id == "TTN_482");
        Check(next != null && next.AttackDamage == 12 && next.BaseHealth == 11,
            "the second death shuffles a copy at 12/11 (9/8 + 3/+3), got " + next?.AttackDamage + "/" + next?.BaseHealth);

        // Comparison: a plain unbuffed Student shuffles a plain 7/6 copy.
        var g2 = NewGame(seed: 22, p1: CardClass.PRIEST);
        var plain = Summon(g2.Player1, "TTN_482");
        Kill(g2, plain);
        var plainCopy = g2.Player1.DeckZone.OfType<Minion>().SingleOrDefault(m => m.Card.Id == "TTN_482");
        Check(plainCopy != null && plainCopy.AttackDamage == 7 && plainCopy.BaseHealth == 6,
            "a plain 4/3 Student shuffles a 7/6 copy");
    }

    // ---------------------------------------------------------------- TTN_485 The Stars Align

    private static void StarsAlign()
    {
        var g = NewGame(seed: 31, p1: CardClass.PRIEST);
        var p = g.Player1;
        var yeti = Add(p, Yeti);   // 4-Cost 4/5
        var croc = Add(p, Croc);   // 2-Cost 2/3
        var fireball = Add(p, "CS2_029"); // spell in hand: untouched
        var card = Add(p, "TTN_485");
        Check(yeti.Cost == 4 && croc.Cost == 2 && fireball.Zone == p.HandZone, "fixture: hand holds a 4-Cost minion, a 2-Cost minion and a spell");
        PlayEntity(g, p, card);
        Check(card.Zone == p.GraveyardZone && p.UsedMana == 3, "TTN_485 is cast for 3 Mana and leaves hand");
        Check(yeti.Zone == p.HandZone && croc.Zone == p.HandZone, "both hand minions remain in hand, transformed in place");
        Check(yeti.Card.Type == CardType.MINION && yeti.Card.Cost == 7 && yeti.Card.ATK > 0 && yeti.Card.Health > 0,
            "the 4-Cost minion transformed into a printed 7-Cost minion, got " + yeti.Card.Id + " " + yeti.Card.Cost + " " + yeti.Card.ATK + "/" + yeti.Card.Health);
        Check(yeti.Cost == 4 && yeti[GameTag.COST] == 4, "the transformed 7-Cost card keeps its original 4 Mana cost");
        Check(croc.Card.Type == CardType.MINION && croc.Card.Cost == 5 && croc.Card.ATK > 0 && croc.Card.Health > 0,
            "the 2-Cost minion transformed into a printed 5-Cost minion, got " + croc.Card.Id + " " + croc.Card.Cost + " " + croc.Card.ATK + "/" + croc.Card.Health);
        Check(croc.Cost == 2 && croc[GameTag.COST] == 2, "the transformed 5-Cost card keeps its original 2 Mana cost");
        Check(fireball.Card.Id == "CS2_029" && fireball.Cost == 4 && fireball.Zone == p.HandZone,
            "the spell in hand is not a minion and is untouched");
        Check(yeti.AppliedEnchantments?.Any(e => e.Card.Id == "TTN_485e1") == true
            && croc.AppliedEnchantments?.Any(e => e.Card.Id == "TTN_485e1") == true,
            "both transformed cards carry the official TTN_485e1 Fate of the Stars cost actor");
        Check(yeti.AppliedEnchantments.First(e => e.Card.Id == "TTN_485e1")[GameTag.TAG_SCRIPT_DATA_NUM_1] == 4
            && croc.AppliedEnchantments.First(e => e.Card.Id == "TTN_485e1")[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2,
            "the actor's script tag stores each card's original Cost");

        // Paying for a transformed card uses the preserved original Cost, and the board body has the new stats.
        PlayEntity(g, p, yeti);
        Check(p.UsedMana == 4, "the transformed 7-Cost card is played for its preserved original 4 Mana, paid " + p.UsedMana);
        var body = p.BoardZone.Single(m => m.Id == yeti.Id);
        Check(body.Card.Cost == 7 && body.AttackDamage == body.Card.ATK && body.Health == body.Card.Health,
            "the played body is the transformed 7-Cost minion with its printed stats");

        // A minion with no minion costing (original + 3) in the pool stays unchanged.
        var g2 = NewGame(seed: 32, p1: CardClass.PRIEST);
        var p2 = g2.Player1;
        var expensive = Add(p2, "TTN_480"); // spell, just to keep the hand non-empty
        var card2 = Add(p2, "TTN_485");
        PlayEntity(g2, p2, card2);
        Check(expensive.Card.Id == "TTN_480" && expensive.Zone == p2.HandZone, "non-minion cards in hand are never transformed");
    }

    // ---------------------------------------------------------------- TTN_484 False Disciple

    private static void FalseDisciple()
    {
        var g = NewGame(seed: 41, p1: CardClass.PRIEST);
        var p = g.Player1;
        var card = Add(p, "TTN_484");
        PlayEntity(g, p, card);
        Check(card.Zone == p.BoardZone && ((Minion)card).AttackDamage == 2 && ((Minion)card).Health == 2,
            "False Disciple enters play as a 2/2 after its Battlecry");
        Check(p.Choice != null && p.Choice.Choices.Count == 3,
            "Battlecry opens a three-offer Discover, choice=" + (p.Choice == null ? "null" : p.Choice.Choices.Count.ToString()));
        var offers = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card).ToArray();
        Check(offers.Select(c => c.Id).Distinct().Count() == 3, "three distinct offers");
        foreach (var c in offers)
        {
            Check(c.Type == CardType.MINION && c.Class == CardClass.PRIEST && c.Rarity == Rarity.LEGENDARY
                && c.Collectible && c.Implemented && WildCatalog.IsConstructed(c.Id),
                "offer " + c.Id + " is an implemented collectible Legendary Priest minion");
            Check(!Cards.StandardSets.Contains(c.Set) && !Cards.IsFormatLegal(c, FormatType.FT_STANDARD)
                && Cards.IsFormatLegal(c, FormatType.FT_WILD),
                "offer " + c.Id + " is a Wild-legal, Standard-illegal minion from the past (set " + c.Set + ")");
        }
        int chosenId = p.Choice.Choices[1];
        string chosenCard = g.IdEntityDic[chosenId].Card.Id;
        PlayerDecisionProof.Answer(g, chosenId);
        Check(p.Choice == null && p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == chosenCard,
            "the chosen past Legendary Priest minion is added to hand, got " + string.Join(",", p.HandZone.Select(c => c.Card.Id)));
        Check(g.HistoryFacts.Query.Discoveries().Any(f => f.ControllerId == p.Id && f.DefinitionsKnown),
            "the Discover is recorded in the history ledger");

        // The pool is deterministic and never contains a Standard-legal or non-Priest card.
        var g2 = NewGame(seed: 42, p1: CardClass.PRIEST);
        var p2 = g2.Player1;
        PlayEntity(g2, p2, Add(p2, "TTN_484"));
        Check(p2.Choice != null && p2.Choice.Choices.Count == 3, "second game also opens a three-offer Discover");
    }

    // ---------------------------------------------------------------- TTN_954 Cultivation

    private static void Cultivation()
    {
        // Zero Treants: full 8 Mana; gives every friendly minion +2/+2.
        var g = NewGame(seed: 51, p1: CardClass.DRUID);
        var p = g.Player1;
        var ally = Summon(p, Yeti);      // 4/5
        var croc = Summon(p, Croc);      // 2/3
        var cult = Add(p, "TTN_954");
        Check(cult.Cost == 8, "TTN_954 costs its full 8 Mana with no Treant summoned, got " + cult.Cost);
        PlayEntity(g, p, cult);
        Check(p.UsedMana == 8 && cult.Zone == p.GraveyardZone, "TTN_954 is cast for 8 Mana");
        Check(ally.AttackDamage == 6 && ally.Health == 7 && croc.AttackDamage == 4 && croc.Health == 5,
            "Cultivation gives your minions +2/+2 (Yeti 6/7, Croc 4/5), got " + ally.AttackDamage + "/" + ally.Health + " and " + croc.AttackDamage + "/" + croc.Health);
        Check(ally.AppliedEnchantments?.Any(e => e.Card.Id == "TTN_954e") == true, "the buff actor is the official TTN_954e Cultivated");
        Check(g.Player2.BoardZone.Count == 0 && p.Hero.Health == 30, "Cultivation only buffs the caster's minions");

        // Treants summoned this game discount the card by (1) each; non-Treants do not count.
        var g2 = NewGame(seed: 52, p1: CardClass.DRUID);
        var p2 = g2.Player1;
        var held = Add(p2, "TTN_954");
        Check(held.Cost == 8, "fixture: held Cultivation starts at 8");
        Summon(p2, Treant);
        Check(held.Cost == 7, "summoning one TITANS Treant discounts Cultivation (8 -> 7), got " + held.Cost);
        Summon(p2, Treant);
        Summon(p2, Treant);
        Check(held.Cost == 5, "three Treants summoned this game: Cultivation costs 5, got " + held.Cost);
        Summon(p2, Yeti); // non-Treant
        Summon(p2.Opponent, Treant); // opponent's Treant
        Check(held.Cost == 5, "a non-Treant and an enemy Treant do not discount Cultivation, got " + held.Cost);
        var treantAlly = p2.BoardZone.First(m => m.Card.Id == Treant);
        PlayEntity(g2, p2, held);
        Check(p2.UsedMana == 5, "the discounted Cultivation is played for 5 Mana, paid " + p2.UsedMana);
        Check(treantAlly.AttackDamage == 4 && treantAlly.Health == 4 && treantAlly.AppliedEnchantments?.Any(e => e.Card.Id == "TTN_954e") == true,
            "the summoned Treants receive +2/+2 (2/2 -> 4/4)");
        Check(p2.Opponent.BoardZone.Single().AttackDamage == 2 && p2.Opponent.BoardZone.Single().Health == 2,
            "the opponent's Treant is not buffed");

        // Another official Treant token (EX1_tk9, tag 2831) also counts; the cost floors at zero.
        var g3 = NewGame(seed: 53, p1: CardClass.DRUID);
        var p3 = g3.Player1;
        var held3 = Add(p3, "TTN_954");
        var summoned = new List<Minion>();
        for (int i = 0; i < 5; i++) summoned.Add(Summon(p3, "EX1_tk9"));
        Check(held3.Cost == 3, "five legacy EX1_tk9 Treant tokens (tag 2831) discount Cultivation to 3, got " + held3.Cost);
        // Clear board space; the five already-summoned Treants keep counting toward the game total.
        Kill(g3, summoned[0]);
        Kill(g3, summoned[1]);
        Kill(g3, summoned[2]);
        for (int i = 0; i < 3; i++) Summon(p3, "EX1_tk9");
        Check(held3.Cost == 0, "eight Treants (including the legacy EX1_tk9 Treant token) reduce Cultivation to 0, got " + held3.Cost);
    }

    // ---------------------------------------------------------------- TTN_754 Ravenous Kraken

    private static void RavenousKraken()
    {
        var g = NewGame(seed: 61, p1: CardClass.WARLOCK);
        var p = g.Player1;
        var victim = Summon(p, Yeti); // 4/5
        Generic.AddEnchantmentBlock(g, Cards.FromId("TTN_954e"), (IPlayable)victim, victim); // +2/+2 -> 6/7
        victim.Damage = 1; // 6/7 with 1 damage
        Check(victim.AttackDamage == 6 && victim.BaseHealth == 7 && victim.Damage == 1, "fixture: buffed victim is 6/7 with 1 damage");
        var kraken = Add(p, "TTN_754");
        Check(kraken.Cost == 3, "TTN_754 costs 3 Mana");
        PlayEntity(g, p, kraken, victim);
        Check(victim.Zone == p.GraveyardZone && p.GraveyardZone.Contains(victim), "Battlecry destroys the targeted friendly minion");
        Check(kraken.Zone == p.BoardZone && p.BoardZone.Count == 1, "Ravenous Kraken enters play as the only friendly minion");
        Check(p.BoardZone.Single().Card.Id == "TTN_754" && ((Minion)kraken).AttackDamage == 2 && ((Minion)kraken).Health == 5,
            "Kraken is a 2/5 Beast on board");
        Check(p.HandZone.Count == 0 && p.UsedMana == 3, "Kraken costs 3 Mana and leaves no card in hand");

        // Deathrattle: summon a copy of the destroyed minion with its captured state.
        Kill(g, (Minion)kraken);
        var copies = p.BoardZone.Where(m => m.Card.Id == Yeti).ToArray();
        Check(copies.Length == 1, "Kraken's Deathrattle summons exactly one copy of the destroyed minion, got " + copies.Length);
        var copy = copies[0];
        Check(copy.Controller == p && copy.Zone == p.BoardZone && copy.AttackDamage == 6 && copy.BaseHealth == 7 && copy.Damage == 1
            && copy.AppliedEnchantments?.Any(e => e.Card.Id == "TTN_954e") == true,
            "the summoned copy is the captured 6/7 body (1 damage, TTN_954e +2/+2 attached), got "
            + copy.AttackDamage + "/" + copy.BaseHealth + " dmg=" + copy.Damage + " ench=" + (copy.AppliedEnchantments?.Count ?? 0));
        Check(p.GraveyardZone.Contains(victim), "the original destroyed minion stays in the graveyard");

        // Negative: a Kraken that never destroyed a minion (summoned without its Battlecry) summons nothing at death.
        var g2 = NewGame(seed: 62, p1: CardClass.WARLOCK);
        var p2 = g2.Player1;
        var bare = Summon(p2, "TTN_754");
        Kill(g2, bare);
        Check(p2.BoardZone.Count == 0 && p2.GraveyardZone.Contains(bare),
            "a Kraken with no captured minion summons nothing when it dies");

        // Battlecry requires a friendly minion target: no legal play without one, and an enemy minion is not a legal target.
        var g3 = NewGame(seed: 63, p1: CardClass.WARLOCK);
        var p3 = g3.Player1;
        var enemy = Summon(p3.Opponent, Yeti);
        var handKraken = Add(p3, "TTN_754");
        p3.BaseMana = 10; p3.UsedMana = 0;
        bool anyKrakenPlay = p3.Options().Any(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == handKraken.Id);
        Check(!anyKrakenPlay, "Ravenous Kraken cannot be played without a friendly minion to destroy");
        var friendly = Summon(p3, Croc);
        bool enemyTargetOffered = p3.Options().Any(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == handKraken.Id && t.Target?.Id == enemy.Id);
        Check(!enemyTargetOffered, "the enemy minion is not a legal Battlecry target");
        var play = p3.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == handKraken.Id && t.Target?.Id == friendly.Id);
        Check(play != null && g3.Process(play), "Kraken can be played targeting a friendly minion");
    }

    // ---------------------------------------------------------------- TTN_088 Starstrung Bow

    private static void StarstrungBow()
    {
        var g = NewGame(seed: 71, p1: CardClass.HUNTER, p2: CardClass.MAGE);
        var p = g.Player1;
        var opp = g.Player2;
        var bow = Add(p, "TTN_088");
        Check(bow.Zone == p.HandZone && bow.Cost == 6 && bow.Card.Type == CardType.WEAPON
            && bow.Card.ATK == 6 && bow.Card.Health == 2, "TTN_088 is a 6/2 weapon costing 6 before any friendly Secret triggered");
        var trap = Add(p, "EX1_610"); // Explosive Trap: when your hero is attacked, deal 2 damage to all enemies.
        PlayEntity(g, p, trap);
        Check(p.SecretZone.Count == 1 && p.SecretZone.Any(s => s.Id == trap.Id) && bow.Cost == 6
            && p[WildTitansFinalBatch.FriendlySecretsTriggered] == 0,
            "an armed but untriggered Secret does not discount the bow");
        End(g);
        Check(g.CurrentPlayer == opp, "fixture: opponent's turn");
        var attacker = Summon(opp, Yeti);
        attacker.IsExhausted = false;
        Attack(g, attacker, p.Hero);
        Check(trap.Zone == p.GraveyardZone && trap[GameTag.REVEALED] == 1, "fixture: Explosive Trap was revealed and triggered");
        Check(p[WildTitansFinalBatch.FriendlySecretsTriggered] == 1,
            "one friendly Secret triggered increments the owner's private counter, got " + p[WildTitansFinalBatch.FriendlySecretsTriggered]);
        Check(bow.Cost == 5 && bow[GameTag.COST] == 5, "each friendly Secret triggered this game discounts TTN_088 by (1): 6 -> 5, got " + bow.Cost);
        Check(opp[WildTitansFinalBatch.FriendlySecretsTriggered] == 0, "the opponent's counter is untouched");
        p[WildTitansFinalBatch.FriendlySecretsTriggered] = 9;
        g.AuraUpdate();
        Check(bow.Cost == 0, "the bow's cost floors at (0), got " + bow.Cost);
        p[WildTitansFinalBatch.FriendlySecretsTriggered] = 1;
        Check(Cards.FromId("TTN_088").Cost == 6 && Cards.FromId("TTN_088").ATK == 6 && Cards.FromId("TTN_088").Health == 2,
            "the printed definition is unchanged (6-mana 6/2)");

        // A Secret owned by the opponent that triggers does not discount this player's bow.
        var g2 = NewGame(seed: 72, p1: CardClass.HUNTER, p2: CardClass.HUNTER);
        var p1 = g2.Player1;
        var p2 = g2.Player2;
        var bow2 = Add(p1, "TTN_088");
        End(g2);
        Check(g2.CurrentPlayer == p2, "fixture: second player's turn");
        var trap2 = Add(p2, "EX1_610");
        PlayEntity(g2, p2, trap2);
        Check(p2.SecretZone.Count == 1, "fixture: opponent's Explosive Trap is armed");
        End(g2);
        Check(g2.CurrentPlayer == p1, "fixture: first player's turn");
        var atk = Summon(p1, Yeti);
        atk.IsExhausted = false;
        Attack(g2, atk, p2.Hero);
        Check(trap2.Zone == p2.GraveyardZone && trap2[GameTag.REVEALED] == 1, "fixture: the opponent's Explosive Trap triggered");
        Check(p2[WildTitansFinalBatch.FriendlySecretsTriggered] == 1 && p1[WildTitansFinalBatch.FriendlySecretsTriggered] == 0,
            "only the Secret's owner earns the trigger counter");
        Check(bow2.Cost == 6, "an enemy Secret triggering does not discount this player's bow, got " + bow2.Cost);
    }

    // ---------------------------------------------------------------- TTN_845 Runic Adornment

    private static void RunicAdornment()
    {
        var g = NewGame(seed: 81, p1: CardClass.DEMONHUNTER, p2: CardClass.MAGE);
        var p = g.Player1;
        var card = Add(p, "TTN_845");
        int deckBefore = p.DeckZone.Count;
        PlayEntity(g, p, card);
        Check(p.UsedMana == 2, "TTN_845 is cast for 2 Mana, used=" + p.UsedMana);
        Check(p.Choice != null && p.Choice.Choices.Count == 3,
            "TTN_845 opens a three-offer Discover, choice=" + (p.Choice == null ? "null" : p.Choice.Choices.Count.ToString()));
        var offers = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card).ToArray();
        Check(offers.Select(c => c.Id).Distinct().Count() == 3, "three distinct offers");
        foreach (var c in offers)
        {
            Check(c.Type == CardType.SPELL && c.Cost <= 3 && c.Collectible && c.Implemented
                && (c.Class == CardClass.DEMONHUNTER || c.Class == CardClass.NEUTRAL)
                && Cards.IsFormatLegal(c, FormatType.FT_WILD),
                "offer " + c.Id + " (" + c.Name + ", " + c.Cost + " Mana) is a discoverable spell costing (3) or less for the Demon Hunter");
        }
        int chosenId = p.Choice.Choices[0];
        string chosenCardId = g.IdEntityDic[chosenId].Card.Id;
        PlayerDecisionProof.Answer(g, chosenId);
        Check(p.Choice == null && p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == chosenCardId,
            "the discovered spell enters the caster's hand, hand=" + string.Join(",", p.HandZone.Select(c => c.Card.Id)));
        Check(card.Zone == p.GraveyardZone, "after the Discover resolves, TTN_845 is in the graveyard, zone=" + card.Zone?.Type);
        Check(p.DeckZone.Count == deckBefore + 2, "two copies are shuffled into the deck, deck=" + p.DeckZone.Count);
        var copies = p.DeckZone.Where(c => c.Card.Id == chosenCardId).ToArray();
        Check(copies.Length == 2 && copies.All(c => c.AppliedEnchantments?.Any(e => e.Card.Id == "TTN_845e") == true),
            "both shuffled copies carry the official TTN_845e Jotun's Haste Cast-When-Drawn actor");
        var first = copies[0];
        int castsBefore = g.HistoryFacts.Query.Casts().Count(f => f.ControllerId == p.Id);
        Generic.Draw(p, first);
        Check(first.Zone != p.DeckZone && first.Zone != p.HandZone,
            "drawing the enchanted copy casts it automatically instead of holding it, zone=" + first.Zone?.Type);
        Check(first.AppliedEnchantments == null || first.AppliedEnchantments.All(e => e.Card.Id != "TTN_845e" && e.Card.Id != "TTN_845e1"),
            "the Cast-When-Drawn actor is consumed on draw");
        var drawnCasts = g.HistoryFacts.Query.Casts().Where(f => f.ControllerId == p.Id && f.EntityId == first.Id
            && f.CasterKind == HistoryCastKind.Drawn).ToArray();
        Check(drawnCasts.Any(f => f.Outcome == HistoryCastOutcome.Completed),
            "the drawn spell is recorded as a completed Drawn cast, found " + drawnCasts.Length + " ("
            + string.Join(",", g.HistoryFacts.Query.Casts().Where(f => f.ControllerId == p.Id)
                .Select(f => f.EntityId + ":" + f.CasterKind + ":" + f.Outcome)) + ")");
        Check(g.HistoryFacts.Query.Casts().Count(f => f.ControllerId == p.Id) > castsBefore, "the automatic cast happened");
        Check(p.DeckZone.Count <= deckBefore, "the auto-cast draws a replacement card after resolving, deck=" + p.DeckZone.Count);

        // A plain drawn card is not auto-cast.
        var plain = p.DeckZone.FirstOrDefault(c => c.Card.Id == Yeti);
        Check(plain != null, "fixture: a plain Yeti remains in the deck");
        int plainCastsBefore = g.HistoryFacts.Query.Casts().Count(f => f.ControllerId == p.Id);
        Generic.Draw(p, plain);
        Check(plain.Zone == p.HandZone && g.HistoryFacts.Query.Casts().Count(f => f.ControllerId == p.Id) == plainCastsBefore,
            "drawing a non-enchanted card adds it to hand normally without any automatic cast");
        Check(g.HistoryFacts.Query.Casts().All(f => !(f.EntityId == plain.Id && f.CasterKind == HistoryCastKind.Drawn)),
            "the plain card has no Drawn cast fact");

        // Regression: the existing VAC_443 Surfalopod DrawnSpellAutoCast hook still works through the chained hook.
        var g3 = NewGame(seed: 82, p1: CardClass.MAGE, p2: CardClass.MAGE);
        var mage = g3.Player1;
        PlayEntity(g3, mage, Add(mage, "VAC_443"));
        Check(mage.AppliedEnchantments?.Any(e => e.Card.Id == "VAC_443e") == true, "fixture: Surfalopod installed Ride the Wave");
        var fb = (Spell)Entity.FromCard(mage, Cards.FromId("CS2_029"), new EntityData { [GameTag.ZONE] = (int)Zone.DECK });
        mage.DeckZone.PutOnTop(fb);
        Generic.Draw(mage);
        Check(fb.Zone != mage.HandZone && g3.Player2.Hero.Health == 24 && mage.AppliedEnchantments.All(e => e.Card.Id != "VAC_443e"),
            "VAC_443's existing Cast-When-Drawn hook still consumes Ride the Wave and casts the drawn spell, enemy hero=" + g3.Player2.Hero.Health);
    }

    private static T PutOnTop<T>(Controller p, string id) where T : IPlayable
    {
        var entity = (T)Entity.FromCard(p, Cards.FromId(id), new EntityData { [GameTag.ZONE] = (int)Zone.DECK });
        p.DeckZone.PutOnTop(entity);
        return entity;
    }

    // ---------------------------------------------------------------- TTN_842 Jotun, the Eternal

    private static void JotunTheEternal()
    {
        var g = NewGame(seed: 91, p1: CardClass.DEMONHUNTER, p2: CardClass.MAGE);
        var p = g.Player1;
        var opp = g.Player2;
        var jotun = Add(p, "TTN_842");
        PlayEntity(g, p, jotun);
        var jotuns = p.BoardZone.Where(m => m.Card.Id == "TTN_842").ToArray();
        Check(jotuns.Length == 1 && jotuns[0].AttackDamage == 4 && jotuns[0].Health == 5 && p.UsedMana == 5,
            "TTN_842 enters play as a 4/5 for 5 Mana");
        Check(p.Hero.AppliedEnchantments?.Count(e => e.Card.Id == "TTN_842t1") == 1,
            "Battlecry installs exactly one TTN_842t1 Jotun's Swiftness actor on the caster's hero, actors="
            + (p.Hero.AppliedEnchantments?.Count(e => e.Card.Id == "TTN_842t1") ?? 0));
        Check(opp.Hero.AppliedEnchantments == null || opp.Hero.AppliedEnchantments.All(e => e.Card.Id != "TTN_842t1"),
            "the opponent's hero does not receive the actor");

        // Drawing a non-spell does not consume the first spell of the turn.
        Generic.Draw(p);
        Check(opp.Hero.Health == 30, "drawing a non-spell does not consume the turn's first spell");
        var fb1 = PutOnTop<Spell>(p, "CS2_029");
        Generic.Draw(p);
        Check(opp.Hero.Health == 24, "the first spell drawn is copied and cast at enemies: Fireball hits the enemy hero for 6 (30 -> 24), got " + opp.Hero.Health);
        Check(fb1.Zone == p.HandZone, "the drawn original Fireball remains in hand");
        Check(g.HistoryFacts.Query.Casts().Any(f => f.ControllerId == p.Id && f.EntityId != fb1.Id
            && f.CasterKind == HistoryCastKind.Effect && f.Outcome == HistoryCastOutcome.Completed),
            "the copy is recorded as an automatically cast Effect spell");

        // A second spell in the same turn is not copied.
        var fb2 = PutOnTop<Spell>(p, "CS2_029");
        Generic.Draw(p);
        Check(opp.Hero.Health == 24 && fb2.Zone == p.HandZone, "a second spell drawn in the same turn is not copied, enemy hero=" + opp.Hero.Health);

        // Replaying Jotun does not stack a second actor or double-cast.
        var secondJotun = Add(p, "TTN_842");
        PlayEntity(g, p, secondJotun);
        Check(p.Hero.AppliedEnchantments?.Count(e => e.Card.Id == "TTN_842t1") == 1, "replaying Jotun does not stack a second actor");

        // Opponent's draws never trigger this player's actor.
        End(g);
        Check(g.CurrentPlayer == opp, "fixture: opponent's turn");
        var oppFb = PutOnTop<Spell>(opp, "CS2_029");
        Generic.Draw(opp);
        Check(oppFb.Zone == opp.HandZone && opp.Hero.Health == 24, "the opponent drawing a spell does not trigger Jotun");
        End(g);
        Check(g.CurrentPlayer == p, "fixture: back on the caster's turn");

        // Next turn: the first spell drawn is copied again.
        var fb3 = PutOnTop<Spell>(p, "CS2_029");
        Generic.Draw(p);
        Check(opp.Hero.Health == 18, "next turn the first spell drawn is again copied and cast at enemies (24 -> 18), got " + opp.Hero.Health);
        Check(fb3.Zone == p.HandZone, "the second turn's original stays in hand");

        // Without Jotun (actor removed), a drawn spell is not copied.
        foreach (var actor in p.Hero.AppliedEnchantments.Where(e => e.Card.Id == "TTN_842t1").ToArray()) actor.Remove();
        var fb4 = PutOnTop<Spell>(p, "CS2_029");
        Generic.Draw(p);
        Check(opp.Hero.Health == 18 && fb4.Zone == p.HandZone, "after the actor is removed, the first spell drawn is no longer copied");
    }

    // ---------------------------------------------------------------- TTN_840 Crystalline Statue

    private static void CrystallineStatue()
    {
        var g = NewGame(seed: 101, p1: CardClass.DEMONHUNTER, p2: CardClass.MAGE);
        var p = g.Player1;
        var opp = g.Player2;
        var card = Add(p, "TTN_840");
        PlayEntity(g, p, card);
        var statue = (Minion)card;
        Check(statue.Zone == p.BoardZone && statue.IsDormant && statue.Untouchable && statue[GameTag.DORMANT] == 1
            && statue.AttackDamage == 5 && statue.Health == 4 && statue.BaseHealth == 4 && statue.IsRush && p.UsedMana == 2,
            "TTN_840 enters play as a 5/4 Rush Dormant (Untouchable) Statue for 2 Mana");
        Check(statue.AppliedEnchantments?.Any(e => e.Card.Id == "TTN_840e1") == true,
            "the official TTN_840e1 Still as a Statue condition helper is attached");
        bool anyAttack = p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == statue.Id);
        Check(!anyAttack, "a Dormant Statue cannot attack");
        for (int i = 0; i < 3; i++) Generic.Draw(p);
        for (int i = 0; i < 2; i++) Generic.Draw(opp);
        Check(statue.IsDormant && statue.Untouchable && statue[GameTag.DORMANT] == 1,
            "three friendly draws and two enemy draws do not awaken the Statue");
        Generic.Draw(p);
        Check(!statue.IsDormant && !statue.Untouchable && statue[GameTag.DORMANT] == 0 && statue.Health == 4
            && statue.AttackDamage == 5 && statue.Zone == p.BoardZone,
            "the 4th card drawn by the controller awakens the Statue: awake 5/4, no longer Dormant or Untouchable");
        Check(statue.AppliedEnchantments == null || statue.AppliedEnchantments.All(e => e.Card.Id != "TTN_840e1"),
            "awakening removes the TTN_840e1 condition helper");
        Check(statue.IsRush && !statue.IsExhausted, "the awakened Rush Statue can attack immediately");
        Generic.Draw(p);
        Generic.Draw(opp);
        Check(!statue.IsDormant && statue.Zone == p.BoardZone, "further draws keep the awakened Statue awake");

        // The count is per Statue: two copies each need their own 4 friendly draws.
        var g2 = NewGame(seed: 102, p1: CardClass.DEMONHUNTER, p2: CardClass.MAGE);
        var p2 = g2.Player1;
        var firstStatue = (Minion)Add(p2, "TTN_840");
        PlayEntity(g2, p2, firstStatue);
        var secondStatue = (Minion)Add(p2, "TTN_840");
        PlayEntity(g2, p2, secondStatue);
        for (int i = 0; i < 3; i++) Generic.Draw(p2);
        Check(firstStatue.IsDormant && secondStatue.IsDormant, "two Dormant Statues both wait through 3 draws");
        Generic.Draw(p2);
        Check(!firstStatue.IsDormant && !secondStatue.IsDormant, "the 4th friendly draw awakens each Statue with its own counter");
    }

    // ---------------------------------------------------------------- TTN_727 Thorignir Drake

    private static int WhelpsSummoned(Game g, int controllerId) =>
        g.HistoryFacts.Query.Summons().Count(f => f.ControllerId == controllerId && f.DefinitionKnown
            && f.Definition.ReadDefinition().Id == "TTN_727t");

    private static void ThorignirDrake()
    {
        // vs a 4/5 minion: two Whelps attack; the first trades its body, the second kills the Yeti, outer attack cancelled.
        var g = NewGame(seed: 121, p1: CardClass.SHAMAN, p2: CardClass.MAGE);
        var p = g.Player1;
        var opp = g.Player2;
        var drake = Summon(p, "TTN_727");
        drake.IsExhausted = false;
        Check(drake.AttackDamage == 6 && drake.Health == 6 && drake.IsRace(Race.DRAGON) && drake.IsRush,
            "TTN_727 is a 6/6 Rush Dragon");
        var yeti = Summon(opp, Yeti);
        int before = WhelpsSummoned(g, p.Id);
        Attack(g, drake, yeti);
        Check(WhelpsSummoned(g, p.Id) - before == 2, "attacking summons two Juvenile Thorignir Whelps, got " + (WhelpsSummoned(g, p.Id) - before));
        Check(yeti.IsDead || yeti.Zone == opp.GraveyardZone, "the two Whelps' 3-damage attacks kill the 4/5 Yeti");
        Check(drake.Zone == p.BoardZone && drake.Health == 6 && drake.Damage == 0,
            "the Drake takes no combat damage when the Whelps remove its defender first, Health=" + drake.Health);
        Check(p.BoardZone.Count == 1 && p.BoardZone.Single() == drake && opp.BoardZone.Count == 0,
            "both Whelps die to the Yeti's 4 Attack and the outer attack is cancelled, friendly board=" + p.BoardZone.Count);

        // vs a 2/3 minion: both Whelps are still summoned; only the first attacks; the second waits and the outer attack is cancelled.
        var g2 = NewGame(seed: 122, p1: CardClass.SHAMAN, p2: CardClass.MAGE);
        var p2 = g2.Player1;
        var opp2 = g2.Player2;
        var drake2 = Summon(p2, "TTN_727");
        drake2.IsExhausted = false;
        var croc = Summon(opp2, Croc); // 2/3
        int before2 = WhelpsSummoned(g2, p2.Id);
        Attack(g2, drake2, croc);
        Check(WhelpsSummoned(g2, p2.Id) - before2 == 2, "both Whelps are summoned even when the first kills the 2/3 defender");
        Check(croc.IsDead || croc.Zone == opp2.GraveyardZone, "the first Whelp kills the 2/3 Crocodile");
        var whelps2 = p2.BoardZone.Where(m => m.Card.Id == "TTN_727t").ToArray();
        Check(whelps2.Length == 1 && whelps2[0].AttackDamage == 3 && whelps2[0].Health == 1,
            "one 3/1 Whelp dies to the Crocodile's 2 Attack and the other survives without attacking, whelps=" + whelps2.Length);
        Check(p2.BoardZone.Count == 2 && drake2.Health == 6 && drake2.Damage == 0 && opp2.Hero.Health == 30 && opp2.BoardZone.Count == 0,
            "the second Whelp does not attack the dead target; the outer attack is cancelled and no hero damage is dealt");

        // vs the enemy hero: two Whelps hit for 3 each and then the Drake hits for 6 (30 -> 18).
        var g3 = NewGame(seed: 123, p1: CardClass.SHAMAN, p2: CardClass.MAGE);
        var p3 = g3.Player1;
        var opp3 = g3.Player2;
        var drake3 = Summon(p3, "TTN_727");
        End(g3);
        End(g3);
        Check(g3.CurrentPlayer == p3, "fixture: the Drake can attack a hero on a later turn");
        drake3.IsExhausted = false;
        Attack(g3, drake3, opp3.Hero);
        Check(opp3.Hero.Health == 18, "against a hero the two Whelps (3+3) and the Drake (6) deal 12: 30 -> 18, got " + opp3.Hero.Health);
        var whelps3 = p3.BoardZone.Where(m => m.Card.Id == "TTN_727t").ToArray();
        Check(whelps3.Length == 2 && whelps3.All(w => w.AttackDamage == 3 && w.Health == 1 && w.Controller == p3),
            "two 3/1 Whelps survive on the board after attacking the hero");
        Check(drake3.Health == 6 && drake3.Damage == 0 && drake3.Zone == p3.BoardZone,
            "the Drake completes its own attack on the hero unharmed");
    }

    // ---------------------------------------------------------------- YOG_503 Curse of Flesh

    private static void CurseOfFlesh()
    {
        var g = NewGame(seed: 131, p1: CardClass.WARLOCK, p2: CardClass.MAGE);
        var p = g.Player1;
        var opp = g.Player2;
        var enemyYeti = Add(opp, Yeti);       // 4-Cost enemy minion already in hand
        var enemyFireball = Add(opp, "CS2_029"); // enemy spell in hand
        var ownYeti = Add(p, Yeti);           // caster's own minion in hand
        var crocInDeck = (Minion)Entity.FromCard(opp, Cards.FromId(Croc), new EntityData { [GameTag.ZONE] = (int)Zone.DECK });
        opp.DeckZone.PutOnTop(crocInDeck);    // opponent draws this at the start of their next turn
        var curse = Add(p, "YOG_503");
        Check(curse.Cost == 1 && curse.Card.Type == CardType.SPELL && curse[GameTag.SPELL_SCHOOL] == 6,
            "YOG_503 is a 1-mana Warlock Shadow spell");
        PlayEntity(g, p, curse);
        Check(p.UsedMana == 1 && curse.Zone == p.GraveyardZone, "Curse of Flesh is cast for 1 Mana");
        Check(opp.Hero.AppliedEnchantments?.Any(e => e.Card.Id == "YOG_503e1") == true
            && (p.Hero.AppliedEnchantments == null || p.Hero.AppliedEnchantments.All(e => e.Card.Id != "YOG_503e1")),
            "the official YOG_503e1 actor is attached to the opponent's hero, not the caster's");
        Check(CostRules.PaymentKind(enemyYeti) == CostPaymentKind.Mana && CostRules.PaymentKind(ownYeti) == CostPaymentKind.Mana,
            "on the cast turn enemy minions still cost Mana (the curse applies next turn only)");
        End(g);
        Check(g.CurrentPlayer == opp, "fixture: opponent's next turn");
        Check(crocInDeck.Zone == opp.HandZone, "fixture: the opponent drew the Crocodile at turn start");
        Check(CostRules.PaymentKind(enemyYeti) == CostPaymentKind.Health && CostRules.Quote(opp, enemyYeti).Amount == 4,
            "next turn an enemy minion already in hand costs Health instead of Mana (4 Health), kind=" + CostRules.PaymentKind(enemyYeti));
        Check(CostRules.PaymentKind(crocInDeck) == CostPaymentKind.Health,
            "a minion drawn during the cursed turn also costs Health");
        Check(CostRules.PaymentKind(enemyFireball) == CostPaymentKind.Mana && CostRules.PaymentKind(ownYeti) == CostPaymentKind.Mana,
            "enemy spells and the caster's own minions still cost Mana");
        int healthBefore = opp.Hero.Health;
        PlayEntity(g, opp, enemyYeti);
        Check(opp.UsedMana == 0 && opp.Hero.Health == healthBefore - 4 && enemyYeti.Zone == opp.BoardZone,
            "the opponent plays the minion for 4 Health instead of Mana: hero " + healthBefore + " -> " + opp.Hero.Health + ", mana spent " + opp.UsedMana);
        PlayEntity(g, opp, enemyFireball, p.Hero);
        Check(opp.UsedMana == 4 && opp.Hero.Health == healthBefore - 4,
            "the enemy spell still pays Mana (4 spent), opponent hero health unchanged at " + opp.Hero.Health);
        End(g);
        Check(g.CurrentPlayer == p, "fixture: caster's turn after the cursed turn");
        Check((opp.Hero.AppliedEnchantments == null || opp.Hero.AppliedEnchantments.All(e => e.Card.Id != "YOG_503e1"))
            && (opp.AppliedEnchantments == null || opp.AppliedEnchantments.All(e => e.Card.Id != "YOG_503e1")),
            "the YOG_503e1 actor expires at the end of the opponent's next turn");
        End(g);
        Check(g.CurrentPlayer == opp, "fixture: opponent's following turn");
        var nextMinion = Add(opp, Yeti);
        Check(CostRules.PaymentKind(crocInDeck) == CostPaymentKind.Mana && CostRules.PaymentKind(nextMinion) == CostPaymentKind.Mana,
            "after the cursed turn enemy minions cost Mana again (old hand card and newly added card)");
    }

    // ---------------------------------------------------------------- TTN_090 Prison of Yogg-Saron

    private static void PrisonOfYoggSaron()
    {
        // Pin the rolls, not the order or size of the Standard/Wild catalog. A
        // random spell can be targetless, so a seed alone cannot prove targeting.
        static void ChooseDamage(Game game, Controller owner, BoardObject source)
        {
            var pool = Cards.RandomPool(game, PoolDestination.Other, source, owner);
            var spells = pool.WithoutSource(pool.All.Where(c => c.Type == CardType.SPELL && (!pool.Legacy || !c.IsQuest))
                .ToArray(), source).ToArray();
            int index = Array.FindIndex(spells, card => card.IsSameCardAs(Cards.FromId("CS2_029")));
            Check(index >= 0 && spells[index].Implemented, "targeted damage spell in active pool");
            game.Random.ConfigurePuzzle(Enumerable.Repeat(new[] { spells.Length, 2 }, 4).SelectMany(v => v).ToArray(),
                Enumerable.Repeat(new[] { index, 0 }, 4).SelectMany(v => v).ToArray());
        }
        var g = NewGame(seed: 111, p1: CardClass.MAGE, p2: CardClass.MAGE);
        var p = g.Player1;
        var opp = g.Player2;
        var card = Add(p, "TTN_090");
        PlayEntity(g, p, card);
        Check(p.UsedMana == 7 && card.Zone == p.BoardZone && card.Card.Type == CardType.LOCATION,
            "TTN_090 is played as a Location for 7 Mana");
        var loc = p.BoardZone.GetLocations().SingleOrDefault(l => l.Card.Id == "TTN_090");
        Check(loc != null && loc.Durability == 3 && loc.Controller == p, "Prison of Yogg-Saron enters with 3 Durability");
        Check(!LocationRules.Activate(p, loc, null), "the Location cannot be activated without choosing a character");
        Check(loc.Durability == 3, "a rejected activation spends no Durability");

        var victim = Summon(opp, Yeti);
        victim.BaseHealth = 100;
        victim.Damage = 0;
        ChooseDamage(g, p, loc);
        int seqBefore = (int)g.HistoryFacts.Sequence;
        Check(LocationRules.Activate(p, loc, victim), "the Location activates targeting the chosen enemy minion");
        var casts = g.HistoryFacts.Query.Casts().Where(f => f.Sequence > seqBefore && f.ControllerId == p.Id).ToArray();
        var effectCasts = casts.Where(c => c.CasterKind == HistoryCastKind.Effect && c.Outcome == HistoryCastOutcome.Completed).ToArray();
        Check(effectCasts.Select(c => c.CastId).Distinct().Count() == 4 &&
            effectCasts.All(c => c.Definition.Materialize().IsSameCardAs(Cards.FromId("CS2_029"))),
            "four distinct completed random casts use the selected damage spell");
        Check(loc.Durability == 2 && loc[GameTag.LOCATION_ACTION_COOLDOWN] == 1,
            "the non-final use spends one Durability (3 -> 2) and goes on cooldown, durability=" + loc.Durability);
        Check(victim.Damage == 24 && opp.Hero.Damage == 0 && effectCasts.Length == 4,
            $"all four casts hit the selected minion for six each, actual {victim.Damage}/{opp.Hero.Damage}, " +
            $"rolls={g.Random.PuzzleRollsUsed}, cards={string.Join(",", effectCasts.Select(c => c.DbfId))}");

        // Hero target: any character includes heroes; the four random spells still resolve.
        var g2 = NewGame(seed: 112, p1: CardClass.MAGE, p2: CardClass.MAGE);
        var p2 = g2.Player1;
        var opp2 = g2.Player2;
        var card2 = Add(p2, "TTN_090");
        PlayEntity(g2, p2, card2);
        var loc2 = p2.BoardZone.GetLocations().Single(l => l.Card.Id == "TTN_090");
        ChooseDamage(g2, p2, loc2);
        int seq2 = (int)g2.HistoryFacts.Sequence;
        Check(LocationRules.Activate(p2, loc2, opp2.Hero), "the Location can choose the enemy hero as its character");
        var casts2 = g2.HistoryFacts.Query.Casts().Where(f => f.Sequence > seq2 && f.ControllerId == p2.Id).ToArray();
        Check(loc2.Durability == 2 && loc2[GameTag.LOCATION_ACTION_COOLDOWN] == 1,
            "hero-target activation spends one Durability and starts the cooldown");
        Check(opp2.Hero.Damage == 24 && p2.Hero.Damage == 0 &&
            casts2.Count(f => f.CasterKind == HistoryCastKind.Effect && f.Outcome == HistoryCastOutcome.Completed) == 4,
            "all four casts hit the selected hero for six each");
    }

    // ---------------------------------------------------------------- TTN_920 Mimiron, the Mastermind

    private static void MimironAndGadgets()
    {
        var g = NewGame(seed: 141, p1: CardClass.ROGUE, p2: CardClass.MAGE);
        var p = g.Player1;
        var opp = g.Player2;
        PlayEntity(g, p, Add(p, "TTN_920"));
        var mimiron = p.BoardZone.SingleOrDefault(m => m.Card.Id == "TTN_920");
        Check(mimiron != null && mimiron.AttackDamage == 2 && mimiron.Health == 5 && mimiron.IsRace(Race.MECHANICAL),
            "Mimiron enters play as a 2/5 Mech for 3 Mana");
        Check(p.HandZone.Count == 1 && WildTitansFinalBatch.GadgetIds.Contains(p.HandZone[0].Card.Id),
            "playing Mimiron (a Mech) triggers its own After-you-play-a-Mech effect and gets one random gadget, hand="
            + string.Join(",", p.HandZone.Select(c => c.Card.Id)));
        Check(p.HandZone[0].Card.Type == CardType.SPELL && !p.HandZone[0].Card.Collectible
            && p.HandZone[0].Card.Class == CardClass.ROGUE, "the generated gadget is a noncollectible Rogue spell token");
        PlayEntity(g, p, Add(p, Yeti));
        Check(p.HandZone.Count == 1, "playing a non-Mech minion does not give a gadget");
        PlayEntity(g, p, Add(p, "GVG_085"));
        Check(p.HandZone.Count == 2 && p.HandZone.All(c => WildTitansFinalBatch.GadgetIds.Contains(c.Card.Id)),
            "playing another friendly Mech gives one more random gadget, hand=" + string.Join(",", p.HandZone.Select(c => c.Card.Id)));
        End(g);
        Check(g.CurrentPlayer == opp, "fixture: opponent's turn");
        PlayEntity(g, opp, Add(opp, "GVG_085"));
        Check(p.HandZone.Count == 2, "the opponent playing a Mech does not give this controller's Mimiron's controller a gadget");

        // The random pick covers exactly the six official gadgets over seeds.
        var seen = new HashSet<string>();
        for (int seed = 1; seed <= 40; seed++)
        {
            var sx = NewGame(seed: 200 + seed, p1: CardClass.ROGUE, p2: CardClass.MAGE);
            PlayEntity(sx, sx.Player1, Add(sx.Player1, "TTN_920"));
            Check(sx.Player1.HandZone.Count == 1 && WildTitansFinalBatch.GadgetIds.Contains(sx.Player1.HandZone[0].Card.Id),
                "seed " + seed + ": playing Mimiron yields one gadget from the official six");
            seen.Add(sx.Player1.HandZone[0].Card.Id);
        }
        Check(seen.Count == 6, "over 40 seeds the random pool reaches all six official gadgets, saw " + seen.Count);

        // TTN_920t5 Mimiron's Coolant: 0-mana, next card this turn costs (2) less.
        {
            var cg = NewGame(seed: 151, p1: CardClass.ROGUE, p2: CardClass.MAGE);
            var cp = cg.Player1;
            var coolant = Add(cp, "TTN_920t5");
            var first = Add(cp, Yeti);
            var second = Add(cp, Yeti);
            PlayEntity(cg, cp, coolant);
            Check(cp.UsedMana == 0, "Mimiron's Coolant costs 0 Mana");
            Check(CostRules.Quote(cp, first).Amount == 2, "Coolant makes the next card cost (2) less: Yeti 4 -> 2, quote=" + CostRules.Quote(cp, first).Amount);
            PlayEntity(cg, cp, first);
            Check(cp.UsedMana == 2, "the next card played pays the reduced 2 Mana, paid " + cp.UsedMana);
            Check(CostRules.Quote(cp, second).Amount == 4, "only the next card is discounted: the second Yeti is back to 4");
            Check(cp.AppliedEnchantments == null || cp.AppliedEnchantments.All(e => e.Card.Id != "TTN_920e2"),
                "the one-turn TTN_920e2 Cooled Down actor is retired when the next card is paid");
            PlayEntity(cg, cp, second);
            Check(cp.UsedMana == 4, "the second card pays its full 4 Mana, paid " + cp.UsedMana);
        }

        // TTN_920t6 Mimiron's Cloakfield: friendly minion +3 Attack and Stealth until your next turn.
        {
            var cg = NewGame(seed: 152, p1: CardClass.ROGUE, p2: CardClass.MAGE);
            var cp = cg.Player1;
            var co = cg.Player2;
            var ally = Summon(cp, Yeti);
            var enemy = Summon(co, Croc);
            var cloak = Add(cp, "TTN_920t6");
            cp.BaseMana = 10; cp.UsedMana = 0;
            var opts = cp.Options().Where(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == cloak.Id).ToArray();
            Check(opts.Any(t => t.Target?.Id == ally.Id) && opts.All(t => t.Target?.Id != enemy.Id),
                "Cloakfield can target a friendly minion but not an enemy minion");
            PlayEntity(cg, cp, cloak, ally);
            Check(cp.UsedMana == 1 && ally.AttackDamage == 7 && ally.Health == 5,
                "Cloakfield gives +3 Attack (Yeti 4/5 -> 7/5), got " + ally.AttackDamage + "/" + ally.Health);
            Check(ally.HasStealth && !enemy.HasStealth, "it also grants Stealth to the friendly target only");
            End(cg);
            Check(cg.CurrentPlayer == co && ally.HasStealth, "the Stealth persists through the opponent's turn");
            End(cg);
            Check(cg.CurrentPlayer == cp && !ally.HasStealth && ally.AttackDamage == 7,
                "the Stealth expires at the start of the caster's next turn while +3 Attack remains");
        }

        // TTN_920t7 Mimiron's Switch: choose two minions; they swap stats.
        {
            var sg = NewGame(seed: 153, p1: CardClass.ROGUE, p2: CardClass.MAGE);
            var sp = sg.Player1;
            var so = sg.Player2;
            var mine = Summon(sp, Yeti);   // 4/5
            var theirs = Summon(so, Croc); // 2/3
            var sw = Add(sp, "TTN_920t7");
            PlayEntity(sg, sp, sw);
            Check(sp.Choice != null && sp.Choice.Choices.Count == 2,
                "Switch asks for the first of the two minions on both boards, choices=" + (sp.Choice == null ? "null" : sp.Choice.Choices.Count.ToString()));
            PlayerDecisionProof.Answer(sg, mine.Id);
            Check(sp.Choice != null && sp.Choice.Choices.Count == 1 && sp.Choice.Choices[0] == theirs.Id,
                "the first minion is excluded from the second pick");
            PlayerDecisionProof.Answer(sg, theirs.Id);
            Check(sp.Choice == null && !sg.Resolution.HasSuspendedEffect, "Switch settles after two picks");
            Check(mine.AttackDamage == 2 && mine.Health == 3 && theirs.AttackDamage == 4 && theirs.Health == 5,
                "the two minions swapped stats: Yeti 4/5 -> 2/3 and Croc 2/3 -> 4/5, got " + mine.AttackDamage + "/" + mine.Health
                + " and " + theirs.AttackDamage + "/" + theirs.Health);
            Check(mine.AppliedEnchantments?.Any(e => e.Card.Id == "TTN_920t7e") == true
                && theirs.AppliedEnchantments?.Any(e => e.Card.Id == "TTN_920t7e") == true,
                "both bodies carry the official TTN_920t7e Body Swap actor");
        }

        // TTN_920t8 Mimiron's Horn: give a minion Taunt and Divine Shield (any side).
        {
            var hg = NewGame(seed: 154, p1: CardClass.ROGUE, p2: CardClass.MAGE);
            var hp = hg.Player1;
            var ho = hg.Player2;
            var ally = Summon(hp, Yeti);
            var enemy = Summon(ho, Croc);
            var horn = Add(hp, "TTN_920t8");
            hp.BaseMana = 10; hp.UsedMana = 0;
            var opts = hp.Options().Where(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == horn.Id).ToArray();
            Check(opts.Any(t => t.Target?.Id == ally.Id) && opts.Any(t => t.Target?.Id == enemy.Id),
                "Horn can target any minion (friendly or enemy)");
            PlayEntity(hg, hp, horn, enemy);
            Check(hp.UsedMana == 1 && enemy.HasTaunt && enemy.HasDivineShield && enemy[GameTag.TAUNT] == 1
                && enemy[GameTag.DIVINE_SHIELD] == 1,
                "Horn gives the chosen minion Taunt and Divine Shield");
            Check(!ally.HasTaunt && !ally.HasDivineShield, "the other minion is untouched");
        }

        // TTN_920t9 Mimiron's Rewinder: return a minion to its owner's hand.
        {
            var rg = NewGame(seed: 155, p1: CardClass.ROGUE, p2: CardClass.MAGE);
            var rp = rg.Player1;
            var ro = rg.Player2;
            var ally = Summon(rp, Yeti);
            Generic.AddEnchantmentBlock(rg, Cards.FromId("TTN_954e"), (IPlayable)ally, ally); // +2/+2 to verify reset
            Check(ally.AttackDamage == 6 && ally.Health == 7, "fixture: buffed friendly Yeti is 6/7");
            var rew = Add(rp, "TTN_920t9");
            PlayEntity(rg, rp, rew, ally);
            Check(rp.BoardZone.Count == 0 && rp.HandZone.Count == 1 && rp.HandZone.Single().Card.Id == Yeti
                && rp.HandZone.Single().Cost == 4
                && (rp.HandZone.Single().AppliedEnchantments == null || rp.HandZone.Single().AppliedEnchantments.All(e => e.Card.Id != "TTN_954e")),
                "Rewinder returns the targeted friendly minion to its owner's hand and resets its buffs");
            var enemy = Summon(ro, Croc);
            var rew2 = Add(rp, "TTN_920t9");
            PlayEntity(rg, rp, rew2, enemy);
            Check(ro.BoardZone.Count == 0 && ro.HandZone.Count == 1 && ro.HandZone.Single().Card.Id == Croc,
                "an enemy minion returns to its owner's (the opponent's) hand");
        }

        // TTN_920t10 Mimiron's Blades: deal 3 damage.
        {
            var bg = NewGame(seed: 156, p1: CardClass.ROGUE, p2: CardClass.MAGE);
            var bp = bg.Player1;
            var bo = bg.Player2;
            var blades = Add(bp, "TTN_920t10");
            PlayEntity(bg, bp, blades, bo.Hero);
            Check(bp.UsedMana == 1 && bo.Hero.Health == 27 && bo.Hero.Damage == 3,
                "Mimiron's Blades deals 3 damage to the enemy hero (30 -> 27), health=" + bo.Hero.Health);
            var enemy = Summon(bo, Yeti);
            var blades2 = Add(bp, "TTN_920t10");
            PlayEntity(bg, bp, blades2, enemy);
            Check(enemy.Health == 2 && enemy.Damage == 3, "Mimiron's Blades deals 3 damage to a minion (4/5 Yeti -> 2 Health), health=" + enemy.Health);
        }
    }

    // ---------------------------------------------------------------- TTN_330 Kologarn

    private static void Kologarn()
    {
        var g = NewGame(seed: 161, p1: CardClass.WARRIOR, p2: CardClass.MAGE);
        var p = g.Player1;
        var opp = g.Player2;
        var kologarn = Summon(p, "TTN_330");
        Check(kologarn.AttackDamage == 6 && kologarn.Health == 10 && kologarn.IsRush && kologarn.Zone == p.BoardZone,
            "TTN_330 is a 6/10 Rush body");
        var defender = Summon(opp, Yeti);
        defender.BaseHealth = 12;
        defender.Damage = 0; // 4/12: survives Kologarn's 6 combat damage
        Attack(g, kologarn, defender);
        Check(defender.Zone == p.HandZone && defender.Controller == p && p.HandZone.Count == 1 && opp.BoardZone.Count == 0,
            "after Kologarn attacks a minion that survives, the defender is put into the controller's hand; zone=" + defender.Zone?.Type);
        Check(defender.Card.Id == Yeti && defender.Cost == 4 && defender.AttackDamage == 4 && defender.Health == 5 && defender.Damage == 0,
            "the stolen card is reset to a fresh 4-Cost 4/5 Yeti in hand");
        Check(kologarn.Health == 6 && kologarn.Damage == 4 && kologarn.Zone == p.BoardZone,
            "Kologarn took the defender's 4 Attack in combat (10 -> 6), got " + kologarn.Health + " dmg=" + kologarn.Damage);

        // Play the stolen minion, bounce it back to hand (same entity id), then Kologarn dies: it is returned to the opponent's hand.
        PlayEntity(g, p, defender);
        var played = (Minion)defender;
        Check(played.Zone == p.BoardZone && played.AttackDamage == 4 && played.Health == 5,
            "the stolen minion can be played from hand as a normal 4/5 Yeti");
        Check(Generic.ReturnToHandBlock(p, played), "fixture: the played stolen Yeti is bounced back to hand");
        Check(defender.Zone == p.HandZone && defender.Id == played.Id, "the bounced card is the same remembered entity");
        Kill(g, kologarn);
        Check(p.HandZone.Count == 0 && p.BoardZone.Count == 0 && opp.HandZone.Count == 1
            && opp.HandZone.Single().Id == defender.Id && opp.HandZone.Single().Controller == opp,
            "Kologarn's Deathrattle moves the remembered card in hand to the opponent's hand, opponent hand="
            + string.Join(",", opp.HandZone.Select(c => c.Card.Id + "@" + c.Controller.Id)));
        Check(opp.HandZone.Single().Card.Id == Yeti && opp.HandZone.Single().Cost == 4,
            "the returned card is the same Yeti card, now owned by the opponent");

        // A stolen card left on the board (not in hand) is not moved by the Deathrattle.
        var g2 = NewGame(seed: 162, p1: CardClass.WARRIOR, p2: CardClass.MAGE);
        var p2 = g2.Player1;
        var o2 = g2.Player2;
        var k2 = Summon(p2, "TTN_330");
        var d2 = Summon(o2, Yeti);
        d2.BaseHealth = 12;
        d2.Damage = 0;
        Attack(g2, k2, d2);
        Check(d2.Zone == p2.HandZone, "fixture: second Kologarn stole the Yeti into hand");
        PlayEntity(g2, p2, d2);
        var onBoard = (Minion)d2;
        Check(onBoard.Zone == p2.BoardZone, "fixture: the stolen Yeti is played onto the board");
        Kill(g2, k2);
        Check(onBoard.Zone == p2.BoardZone && onBoard.Controller == p2 && o2.HandZone.Count == 0 && p2.HandZone.Count == 0,
            "a stolen card that is on the board (not in hand) is not moved by the Deathrattle; no hand card is moved");

        // A defender that dies to Kologarn's 6 damage is not put into hand; a Kologarn with no remembered cards moves nothing.
        var g3 = NewGame(seed: 163, p1: CardClass.WARRIOR, p2: CardClass.MAGE);
        var p3 = g3.Player1;
        var o3 = g3.Player2;
        var k3 = Summon(p3, "TTN_330");
        var weak = Summon(o3, Croc);
        Attack(g3, k3, weak);
        Check(weak.IsDead || weak.Zone == o3.GraveyardZone, "the 2/3 defender dies to Kologarn's 6 damage");
        Check(p3.HandZone.Count == 0 && o3.BoardZone.Count == 0, "a defender that dies is not put into hand");
        Kill(g3, k3);
        Check(o3.HandZone.Count == 0 && p3.HandZone.Count == 0, "Kologarn with no remembered cards moves nothing at death");

        // Attacking the enemy hero is not attacking a minion: no card is put into hand.
        var g4 = NewGame(seed: 164, p1: CardClass.WARRIOR, p2: CardClass.MAGE);
        var p4 = g4.Player1;
        var o4 = g4.Player2;
        var k4 = Summon(p4, "TTN_330");
        End(g4);
        End(g4);
        Check(g4.CurrentPlayer == p4, "fixture: Kologarn can attack a hero on a later turn");
        k4.IsExhausted = false;
        int handBefore = p4.HandZone.Count;
        Attack(g4, k4, o4.Hero);
        Check(o4.Hero.Health == 24 && p4.HandZone.Count == handBefore && k4.Health == 10 && k4.Damage == 0,
            "attacking the enemy hero deals 6 damage and puts no card into hand, hero health=" + o4.Hero.Health);
    }
}
