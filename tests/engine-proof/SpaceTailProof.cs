using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Config;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// SPACE tail (`--space-tail-only`): the remaining collectible GDB "The Great Dark Beyond" cards on top of the integrated
// WildSpaceBatch (111) + WildStarshipSpaces (18) + WildSpacePackage (18) baseline. Official data:
// facts/violet-hold-2026-09.json overlay + zhCN-258741.json.
//   GDB_343 Perplexing Anomaly   GDB_113 Airlock Breach (+ GDB_113t/113e)   GDB_144 Lumia (+ GDB_144e)
//   GDB_479 Nebula               GDB_857 Final Frontier                    GDB_851 Astral Phaser (+ 851a/851b/851e)
//   GDB_842 Gorm the Worldeater (+ GDB_842e2/842e3)                        GDB_448 Murmur (+ GDB_448e)
//   GDB_873 Lucky Comet (+ GDB_873e)                                       GDB_129 Doommaiden (+ GDB_129e)
//   GDB_143 Nexus-Prince Shaffar (+ GDB_143e)                              GDB_469 Auchenai Death-Speaker
//   GDB_116 Eldritch Being
internal static class SpaceTailProof
{
    private const string Yeti = "CS2_182";       // 4/5 vanilla
    private const string Croc = "CS2_120";       // 2/3 vanilla
    private const string Wisp = "CS2_231";       // 1/1
    private const string Fireball = "CS2_029";   // 4-mana Fire spell, 6 damage
    private const string FireElemental = "CS2_042"; // 6-mana 6/5 Battlecry: Deal 3 damage
    private const string DefiasRingleader = "EX1_131"; // 2-mana 2/2 Rogue Combo minion: Summon a 2/1
    private const string DefiasBandit = "EX1_131t";    // 2/1 token
    private const string Coin = "GAME_005";
    private const string UnfortunateSoul = "GDB_113t";

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception("space-tail: " + message);
    }

    internal static void Run()
    {
        Registration();
        PerplexingAnomaly();
        AirlockBreach();
        Lumia();
        Nebula();
        FinalFrontier();
        AstralPhaser();
        GormTheWorldeater();
        Murmur();
        LuckyComet();
        Doommaiden();
        Shaffar();
        AuchenaiDeathSpeaker();
        EldritchBeing();
        Console.WriteLine("PASS space-tail: GDB_343/113/144/479/857/851/842/448/873/129/143/469/116 with tokens/enchantments, "
            + "Corpses repeat, hero-damage Immunity, two-Discover summon/Taunt/Elusive, past-pool cost overlay, Choose One/Dormant, "
            + "timed Dormant acceleration, Battlecry cost aura + post-Battlecry death, double Combo, stolen-card hand return, "
            + "hand Spellburst chain, Reborn copy, Outcast/Spellburst hand shuffle, clone/snapshot/history/canonical state");
    }

    // ------------------------------------------------------------------ fixtures

    private static Game NewGame(CardClass p1 = CardClass.MAGE, CardClass p2 = CardClass.MAGE, int seed = 37,
        string[] p1Hand = null, string[] p2Hand = null, string[] p1Deck = null, string[] p2Deck = null)
    {
        bool corpses = p1 == CardClass.DEATHKNIGHT || p2 == CardClass.DEATHKNIGHT;
        var config = new GameConfig
        {
            StartPlayer = 1, Player1HeroClass = p1, Player2HeroClass = p2, EnableCorpses = corpses,
            Player1Deck = p1Deck == null ? Enumerable.Repeat(Cards.FromId(Yeti), 30).ToList() : p1Deck.Select(Cards.FromId).ToList(),
            Player2Deck = p2Deck == null ? Enumerable.Repeat(Cards.FromId(Croc), 30).ToList() : p2Deck.Select(Cards.FromId).ToList(),
            Shuffle = false, SkipMulligan = true, SkipCoin = true, History = true, Logging = false,
            FormatType = FormatType.FT_WILD, PoolFormat = GenerationFormat.Wild, RandomSeed = seed,
            Player1StartingHand = new[] { Yeti }, Player2StartingHand = new[] { Croc },
        };
        var game = new Game(config);
        game.StartGame();
        foreach (var player in new[] { game.Player1, game.Player2 })
        {
            foreach (var card in player.HandZone.ToArray()) player.SetasideZone.Add(player.HandZone.Remove(card));
            if (player == game.Player1 ? p1Deck == null : p2Deck == null)
                foreach (var card in player.DeckZone.ToArray()) player.DeckZone.Remove(card);
            player.BaseMana = 10;
            player.UsedMana = 0;
            player.TemporaryMana = 0;
        }
        if (p1Deck == null)
            foreach (string id in p1Hand ?? Array.Empty<string>()) AddHand(game.Player1, id);
        if (p2Deck == null)
            foreach (string id in p2Hand ?? Array.Empty<string>()) AddHand(game.Player2, id);
        return game;
    }

    private static IPlayable AddHand(Controller player, string id)
    {
        var entity = Entity.FromCard(player, Cards.FromId(id));
        player.HandZone.Add(entity);
        return entity;
    }

    private static IPlayable AddDeck(Controller player, string id)
    {
        var entity = Entity.FromCard(player, Cards.FromId(id));
        player.DeckZone.Add(entity);
        return entity;
    }

    private static Minion OnBoard(Controller player, string id) =>
        (Minion)Entity.FromCard(player, Cards.FromId(id), new EntityData { [GameTag.ZONE] = (int)Zone.PLAY });

    private static Minion Place(Controller player, string id, int position = -1)
    {
        var minion = OnBoard(player, id);
        player.BoardZone.Add(minion, position);
        player.Game.DeathProcessingAndAuraUpdate();
        return minion;
    }

    private static void SetMana(Controller player, int baseMana, int used = 0)
    {
        player.BaseMana = baseMana;
        player.UsedMana = used;
        player.TemporaryMana = 0;
    }

    private static void End(Game game) => Core2026Proof.End(game);

    private static void BackToP1(Game game)
    {
        Check(game.CurrentPlayer == game.Player1, "fixture expects Player1's turn");
        End(game);
        Check(game.CurrentPlayer == game.Player2, "fixture expects Player2's turn");
        End(game);
        Check(game.CurrentPlayer == game.Player1, "fixture expects Player1's turn again");
    }

    private static PlayCardTask FindPlay(Game game, Controller player, IPlayable card, ICharacter target = null, int chooseOne = 0)
    {
        // Ordinary Options carry ChooseOne = -1/0; Choose One branches are numbered 1..n.
        return player.Options().OfType<PlayCardTask>().FirstOrDefault(t =>
            ReferenceEquals(t.Source, card) && (chooseOne == 0 ? t.ChooseOne <= 0 : t.ChooseOne == chooseOne) &&
            (target == null ? t.ActionTarget == null : t.ActionTarget?.Id == target.Id));
    }

    // Play a hand card for its printed cost at the given mana (default 10); chooseOne selects a Choose One branch.
    private static IPlayable PlayAny(Game game, Controller player, string id, ICharacter target = null, int baseMana = 10,
        int used = 0, int chooseOne = 0)
    {
        var card = AddHand(player, id);
        SetMana(player, baseMana, used);
        var task = FindPlay(game, player, card, target, chooseOne);
        if (task == null && chooseOne != 0)
            task = new PlayCardTask(player, card, target, -1, chooseOne);
        Check(task != null, "legal play option for " + id + (chooseOne == 0 ? "" : " branch " + chooseOne)
            + " [turn=" + game.CurrentPlayer.Id + "/" + player.Id + " state=" + game.State + " mana=" + player.RemainingMana
            + " hand=" + player.HandZone.Count + " board=" + player.BoardZone.Count + " inHand=" + (card.Zone == player.HandZone)
            + " options=" + string.Join(" | ", player.Options().OfType<PlayCardTask>().Select(t => t.FullPrint())) + "]");
        Check(game.Process(task), "play accepted for " + id + (chooseOne == 0 ? "" : " branch " + chooseOne));
        return card;
    }

    private static Minion PlayMinion(Game game, Controller player, string id, int baseMana = 10, int used = 0)
    {
        var card = PlayAny(game, player, id, baseMana: baseMana, used: used);
        Check(card is Minion m && m.Zone == player.BoardZone, id + " entered the board");
        return (Minion)card;
    }

    private static void PlayHand(Game game, Controller player, IPlayable card, ICharacter target = null, int baseMana = 10)
    {
        SetMana(player, baseMana);
        var task = FindPlay(game, player, card, target);
        Check(task != null, "legal play option for " + card.Card.Id + (target == null ? "" : " targeting " + target.Id));
        Check(game.Process(task), "play accepted for " + card.Card.Id);
    }

    private static void Kill(Game game, Minion minion)
    {
        minion.Destroy();
        game.DeathProcessingAndAuraUpdate();
    }

    private static void Answer(Game g, int selectedEntityId)
    {
        var decision = g.GetPendingDecisions().Single(d => d.ControllerId == g.CurrentPlayer.Id);
        Check(g.TryAnswer(new DecisionAnswer(decision.Id, decision.ControllerId, new[] { selectedEntityId }), out var error),
            "choice answer accepted: " + error);
    }

    private static int OfferCount(Controller player) => player.Choice?.Choices.Count ?? 0;

    private static int[] OfferIds(Controller player) => player.Choice?.Choices.ToArray() ?? Array.Empty<int>();

    private static int HandCount(Controller player) => player.HandZone.Count;

    private static int EnchantCount(IPlayable entity, string cardId) =>
        entity.AppliedEnchantments?.Count(e => e.Card.Id == cardId) ?? 0;

    private static bool HasEnchant(IPlayable entity, string cardId) => EnchantCount(entity, cardId) > 0;

    private static bool HasControllerEnchant(Controller controller, string cardId) =>
        controller.AppliedEnchantments?.Any(e => e.Card.Id == cardId) == true;

    private static int ControllerEnchantCount(Controller controller, string cardId) =>
        controller.AppliedEnchantments?.Count(e => e.Card.Id == cardId) ?? 0;

    private static bool NotStandard(Card card) =>
        !StandardSets.CollectibleIds.Contains(card.Id) && !OfflinePoolPolicy.Load().IsStandard(card) &&
        !Cards.StandardSets.Contains(card.Set) && !Cards.IsFormatLegal(card, FormatType.FT_STANDARD);

    // ------------------------------------------------------------------ registration / admission (official data)

    private static void Registration()
    {
        var collectibles = new (string Id, int Dbf, CardType Type, int Cost, int Atk, int Health, CardClass Class, Rarity Rarity, string Name)[]
        {
            ("GDB_343", 112084, CardType.MINION, 3, 2, 5, CardClass.NEUTRAL, Rarity.RARE, "Perplexing Anomaly"),
            ("GDB_113", 110880, CardType.SPELL, 6, 0, 0, CardClass.DEATHKNIGHT, Rarity.RARE, "Airlock Breach"),
            ("GDB_144", 111918, CardType.MINION, 6, 9, 9, CardClass.PALADIN, Rarity.LEGENDARY, "Lumia"),
            ("GDB_479", 114348, CardType.SPELL, 9, 0, 0, CardClass.SHAMAN, Rarity.EPIC, "Nebula"),
            ("GDB_857", 111008, CardType.SPELL, 7, 0, 0, CardClass.DRUID, Rarity.EPIC, "Final Frontier"),
            ("GDB_851", 110891, CardType.SPELL, 2, 0, 0, CardClass.DRUID, Rarity.RARE, "Astral Phaser"),
            ("GDB_842", 110870, CardType.MINION, 3, 12, 12, CardClass.HUNTER, Rarity.LEGENDARY, "Gorm the Worldeater"),
            ("GDB_448", 110881, CardType.MINION, 9, 6, 6, CardClass.SHAMAN, Rarity.LEGENDARY, "Murmur"),
            ("GDB_873", 111292, CardType.SPELL, 2, 0, 0, CardClass.ROGUE, Rarity.EPIC, "Lucky Comet"),
            ("GDB_129", 111303, CardType.MINION, 4, 4, 4, CardClass.NEUTRAL, Rarity.EPIC, "Doommaiden"),
            ("GDB_143", 111915, CardType.MINION, 3, 3, 3, CardClass.NEUTRAL, Rarity.LEGENDARY, "Nexus-Prince Shaffar"),
            ("GDB_469", 111680, CardType.MINION, 1, 1, 3, CardClass.DEATHKNIGHT, Rarity.EPIC, "Auchenai Death-Speaker"),
            ("GDB_116", 110886, CardType.MINION, 1, 1, 3, CardClass.DEMONHUNTER, Rarity.EPIC, "Eldritch Being"),
        };
        foreach (var row in collectibles)
        {
            Card card = Cards.FromId(row.Id);
            Check(card != null && card.Implemented && EffectModules.ByDbfId.ContainsKey(row.Dbf), row.Id + " implemented and registered at dbf " + row.Dbf);
            Check(card.Name == row.Name, row.Id + " official English name " + row.Name + " (got " + card.Name + ")");
            Check(card.Type == row.Type && card.Cost == row.Cost && card.ATK == row.Atk && card.Health == row.Health &&
                card.Class == row.Class && card.Rarity == row.Rarity && card.Collectible && (int)card.Set == 1935, row.Id + " printed row");
            Check(WildCatalog.IsPrinting(card) && WildCatalog.IsConstructed(row.Id) && Cards.IsFormatLegal(card, FormatType.FT_WILD) &&
                NotStandard(card), row.Id + " is Wild constructed-legal, admitted and not Standard-legal");
            Check(card[GameTag.ELITE] == 0 || card.Rarity == Rarity.LEGENDARY, row.Id + " elite/legendary consistency");
        }

        // Non-collectible printed tokens and enchantments: registered and implemented, never deck-admitted.
        var tokens = new (string Id, int Dbf, CardType Type)[]
        {
            (UnfortunateSoul, 111679, CardType.MINION), ("GDB_113e", 114614, CardType.ENCHANTMENT),
            ("GDB_144e", 114644, CardType.ENCHANTMENT), ("GDB_851a", 113436, CardType.SPELL),
            ("GDB_851b", 114206, CardType.SPELL), ("GDB_851e", 113435, CardType.ENCHANTMENT),
            ("GDB_842e2", 114227, CardType.ENCHANTMENT), ("GDB_842e3", 114229, CardType.ENCHANTMENT),
            ("GDB_448e", 119091, CardType.ENCHANTMENT), ("GDB_873e", 111335, CardType.ENCHANTMENT),
            ("GDB_129e", 114405, CardType.ENCHANTMENT), ("GDB_143e", 111916, CardType.ENCHANTMENT),
        };
        foreach (var (id, dbf, type) in tokens)
        {
            Card token = Cards.FromId(id);
            Check(token != null && token.Implemented && EffectModules.ByDbfId.ContainsKey(dbf) && !token.Collectible &&
                token.Type == type && (int)token.Set == 1935 && NotStandard(token) && !WildCatalog.IsConstructed(id),
                id + " token/enchantment registration");
        }
        // Printed token stats/keywords/races and the official zhCN names recorded by the pinned catalog data.
        Card soul = Cards.FromId(UnfortunateSoul);
        Check(soul.Name == "Unfortunate Soul" && soul.Cost == 5 && soul.ATK == 5 && soul.Health == 5 &&
            soul.Class == CardClass.DEATHKNIGHT && soul.IsRace(Race.UNDEAD) && soul[GameTag.TAUNT] == 1, "GDB_113t 5/5 Taunt Undead token");
        Check(Cards.FromId("GDB_851a").Name == "Lethal Rays" && Cards.FromId("GDB_851b").Name == "Stunning Star" &&
            Cards.FromId("GDB_851e").Name == "Stunned" && Cards.FromId("GDB_851a").Cost == 2 && Cards.FromId("GDB_851b").Cost == 2,
            "GDB_851 Choose One option spells and Stunned enchantment rows");
        foreach (var (id, cls, name, text) in new[] {
            ("GDB_113e", CardClass.DEATHKNIGHT, "Breached Air", "+5 Health."),
            ("GDB_144e", CardClass.PALADIN, "Lumia's Protection", "<b>Immune</b>."),
            ("GDB_842e2", CardClass.HUNTER, "Planetary Feast", "<b>Dormant</b>. Awaken in @ |4(turn, turns)."),
            ("GDB_842e3", CardClass.HUNTER, "Gorm Eating Enchant", ""),
            ("GDB_448e", CardClass.NEUTRAL, "Murmuring", "Costs (1)."),
            ("GDB_873e", CardClass.ROGUE, "Combo Comet", "Your next Combo minion triggers its Combo twice."),
            ("GDB_129e", CardClass.NEUTRAL, "Doom Interrogation", "If not played this turn, return this to your opponent's deck."),
            ("GDB_143e", CardClass.NEUTRAL, "Shaffar's Beacon", "+3/+3 and <b>Spellburst</b>: Give a minion in your hand this enchantment."),
        })
        {
            Card e = Cards.FromId(id);
            Check(e.Name == name && e.Class == cls && e.Rarity == Rarity.INVALID && e.Type == CardType.ENCHANTMENT,
                id + " official enchantment row (" + name + ")");
            Check((e.Text ?? "").Replace("\r", "") == text.Replace("\r", ""), id + " official enchantment text (got '" + e.Text + "')");
        }
        Check(Cards.FromId("GDB_851e")[(GameTag)451] == 2 && Cards.FromId("GDB_842e2")[(GameTag)451] == 5, "Dormant timer tags");
        Check(Cards.FromId("GDB_343").IsRace(Race.ELEMENTAL) && Cards.FromId("GDB_343")[GameTag.RUSH] == 1 &&
            Cards.FromId("GDB_343")[GameTag.TAUNT] == 1 && Cards.FromId("GDB_343")[GameTag.STEALTH] == 1, "GDB_343 printed Rush/Taunt/Stealth");
        Check(Cards.FromId("GDB_144")[GameTag.LIFESTEAL] == 1 && Cards.FromId("GDB_144")[GameTag.TRIGGER_VISUAL] == 1, "GDB_144 Lifesteal trigger");
        Check(Cards.FromId("GDB_469").IsRace(Race.DRAENEI) && Cards.FromId("GDB_469")[GameTag.TRIGGER_VISUAL] == 1, "GDB_469 Draenei trigger");
        Check(Cards.FromId("GDB_129").IsRace(Race.DEMON) && Cards.FromId("GDB_129")[GameTag.BATTLECRY] == 1, "GDB_129 Demon Battlecry");
        Check(Cards.FromId("GDB_143")[GameTag.SPELLBURST] == 1 && Cards.FromId("GDB_116")[GameTag.SPELLBURST] == 1 &&
            Cards.FromId("GDB_116")[GameTag.OUTCAST] == 1, "GDB_143 Spellburst; GDB_116 Outcast+Spellburst");
        Check(Cards.FromId("GDB_851").ChooseOne && Cards.FromId("GDB_851")[GameTag.CHOOSE_ONE] == 1, "GDB_851 Choose One parent");
        Check(Cards.FromId("GDB_842").Dormant != null && Cards.FromId("GDB_842").Dormant.Turns == 5 &&
            Cards.FromId("GDB_842").Dormant.ConditionId == "GDB_842e2" && Cards.FromId("GDB_842").Dormant.WhileDormantId == "GDB_842e3",
            "GDB_842 five-turn Dormant definition with printed timer/listener");
    }

    // ------------------------------------------------------------------ GDB_343 Perplexing Anomaly

    private static void PerplexingAnomaly()
    {
        var g = NewGame(CardClass.MAGE, CardClass.MAGE, seed: 37);
        Controller p1 = g.Player1;
        Minion m = Place(p1, "GDB_343");
        Check(m.Card.Name == "Perplexing Anomaly" && m.Card.IsRace(Race.ELEMENTAL), "Perplexing Anomaly is an Elemental");
        Check(m.AttackDamage == 2 && m.Health == 5 && m.BaseHealth == 5, "Perplexing Anomaly is a 2/5 body");
        Check(m.HasTaunt && m.IsRush && m.HasStealth, "printed Taunt, Rush and Stealth are all active");
        Check(m.Card[GameTag.RUSH] == 1 && m.Card[GameTag.TAUNT] == 1 && m.Card[GameTag.STEALTH] == 1, "printed keyword tags");
        Check(m.Card.Power != null && m.Card.Power.PowerTask == null && m.Card.Power.Trigger == null &&
            m.Card.Power.Aura == null && m.Card.Power.ComboTask == null, "vanilla keyword body carries no scripted power");
        // CloneExact keeps the body and its keyword state.
        var clone = g.CloneExact();
        Minion cm = clone.Player1.BoardZone.Single();
        Check(cm.Card.Id == "GDB_343" && cm.HasTaunt && cm.IsRush && cm.HasStealth && cm.AttackDamage == 2 && cm.Health == 5,
            "CloneExact keeps the Perplexing Anomaly body and keywords");
    }

    // ------------------------------------------------------------------ GDB_113 Airlock Breach

    private static void AirlockBreach()
    {
        // (1) No Corpses: one iteration. Summon a 5/5 Taunt Undead and give the hero +5 Health.
        {
            var g = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1;
            Check(p1.Hero.Health == 30 && p1.Hero.BaseHealth == 30, "fixture: DK hero starts at 30 Health");
            Check(!p1.Game.EnableCorpses || CorpseRules.Available(p1) == 0, "fixture: no Corpses yet");
            PlayAny(g, p1, "GDB_113", baseMana: 10);
            Check(p1.UsedMana == 6, "Airlock Breach costs 6 mana");
            Check(p1.BoardZone.Count == 1, "one token summoned without Corpses");
            Minion token = p1.BoardZone[0];
            Check(token.Card.Id == UnfortunateSoul && token.Card.Name == "Unfortunate Soul" && token.AttackDamage == 5 &&
                token.Health == 5 && token.BaseHealth == 5 && token.HasTaunt && token.Card.IsRace(Race.UNDEAD),
                "GDB_113t is a 5/5 Taunt Undead");
            Check(p1.Hero.Health == 35 && p1.Hero.BaseHealth == 35, "hero gained +5 Health (30 -> " + p1.Hero.Health + ")");
            Check(HasEnchant(p1.Hero, "GDB_113e"), "hero carries the printed GDB_113e Breached Air attachment");
            Check(CorpseRules.Available(p1) == 0, "no Corpses were spent");
        }
        // (2) Exactly 5 Corpses: the iteration repeats once (two 5/5 Taunt tokens, +10 Health total, 5 Corpses spent).
        {
            var g = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1;
            CorpseRules.Gain(p1, 5);
            Check(CorpseRules.Available(p1) == 5, "fixture: five Corpses available");
            PlayAny(g, p1, "GDB_113", baseMana: 10);
            Check(p1.BoardZone.Count == 2 && p1.BoardZone.All(m => m.Card.Id == UnfortunateSoul && m.HasTaunt &&
                m.AttackDamage == 5 && m.Health == 5), "two 5/5 Taunt Undead tokens summoned");
            Check(p1.Hero.Health == 40 && p1.Hero.BaseHealth == 40 && EnchantCount(p1.Hero, "GDB_113e") == 2,
                "hero gained +5 Health twice (30 -> " + p1.Hero.Health + ")");
            Check(CorpseRules.Available(p1) == 0 && p1[GameTag.CORPSES_SPENT_THIS_GAME] == 5, "exactly 5 Corpses were spent");
            Check(g.HistoryFacts.Query.CorpsesSpent().Where(f => f.ControllerId == p1.Id).Sum(f => f.Amount) == 5, "Corpse spend is recorded in history facts");
        }
        // (3) Six Corpses: only one repeat (5 spent, 1 remains), never a third iteration.
        {
            var g = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1;
            CorpseRules.Gain(p1, 6);
            PlayAny(g, p1, "GDB_113", baseMana: 10);
            Check(p1.BoardZone.Count == 2 && p1.Hero.Health == 40, "only one repeat even with 6 Corpses");
            Check(CorpseRules.Available(p1) == 1, "5 of 6 Corpses spent, 1 left");
        }
        // (4) Four Corpses: cannot pay the repeat cost, so the single iteration resolves and no Corpses are spent.
        {
            var g = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1;
            CorpseRules.Gain(p1, 4);
            PlayAny(g, p1, "GDB_113", baseMana: 10);
            Check(p1.BoardZone.Count == 1 && p1.Hero.Health == 35, "single iteration with fewer than 5 Corpses");
            Check(CorpseRules.Available(p1) == 4 && p1[GameTag.CORPSES_SPENT_THIS_GAME] == 0, "no partial Corpse spend");
        }
        // (5) A damaged hero: +5 Health raises maximum Health by 5 without healing the existing damage.
        {
            var g = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1;
            p1.Hero.Damage = 10;
            Check(p1.Hero.Health == 20, "fixture: damaged hero at 20/30");
            CorpseRules.Gain(p1, 5);
            PlayAny(g, p1, "GDB_113", baseMana: 10);
            Check(p1.Hero.BaseHealth == 40 && p1.Hero.Health == 30 && p1.Hero.Damage == 10,
                "damaged hero keeps 10 damage and gains +10 maximum Health (got " + p1.Hero.Health + "/" + p1.Hero.BaseHealth + ")");
            Check(p1.BoardZone.Count == 2, "both iterations summoned a token");
        }
        // (6) CloneExact keeps hero Health, the GDB_113e attachments and both tokens; no extra iteration on the clone.
        {
            var g = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1;
            CorpseRules.Gain(p1, 5);
            PlayAny(g, p1, "GDB_113", baseMana: 10);
            var clone = g.CloneExact();
            Controller cp = clone.Player1;
            Check(cp.Hero.Health == 40 && cp.Hero.BaseHealth == 40 && EnchantCount(cp.Hero, "GDB_113e") == 2,
                "CloneExact keeps the +10 hero Health and both attachments");
            Check(cp.BoardZone.Count == 2 && cp.BoardZone.All(m => m.Card.Id == UnfortunateSoul && m.HasTaunt && m.Health == 5),
                "CloneExact keeps both 5/5 Taunt tokens");
            Check(CorpseRules.Available(cp) == 0 && p1.BoardZone.Count == 2, "the clone did not re-run the spell");
        }
    }

    // ------------------------------------------------------------------ GDB_144 Lumia

    private static void Lumia()
    {
        // (1) Enemy hero takes damage: becomes Immune for the rest of the turn; a second hit deals nothing.
        // Non-empty decks avoid fatigue damage at turn start, which would itself be hero damage and re-trigger Lumia.
        {
            var g = NewGame(CardClass.PALADIN, CardClass.MAGE, seed: 37,
                p1Deck: Enumerable.Repeat(Yeti, 20).ToArray(), p2Deck: Enumerable.Repeat(Croc, 20).ToArray());
            Controller p1 = g.Player1, p2 = g.Player2;
            Minion lumia = PlayMinion(g, p1, "GDB_144");
            Check(lumia.Card.Name == "Lumia" && lumia.AttackDamage == 9 && lumia.Health == 9 && lumia.HasLifeSteal,
                "Lumia is a 9/9 Lifesteal minion");
            Check(!p2.Hero.IsImmune && EnchantCount(p2.Hero, "GDB_144e") == 0, "fixture: enemy hero is not Immune yet");
            IPlayable first = PlayAny(g, p1, Fireball, p2.Hero, baseMana: 10);
            Check(p2.Hero.Health == 24, "first Fireball dealt 6 to the enemy hero (got " + p2.Hero.Health + ")");
            Check(p2.Hero.IsImmune && EnchantCount(p2.Hero, "GDB_144e") == 1,
                "after the enemy hero took damage Lumia made them Immune with GDB_144e");
            Check(!p1.Hero.IsImmune && EnchantCount(p1.Hero, "GDB_144e") == 0, "only the hero that took damage becomes Immune");
            // An Immune hero cannot be targeted by a new spell.
            IPlayable blocked = AddHand(p1, Fireball);
            SetMana(p1, 10);
            Check(FindPlay(g, p1, blocked, p2.Hero) == null, "an Immune hero cannot be targeted by spells");
            p1.HandZone.Remove(blocked);
            p1.SetasideZone.Add(blocked);
            // A non-targeted damage spell (Hellfire: 3 to ALL characters) still resolves but deals 0 to the Immune hero.
            IPlayable hellfire = PlayAny(g, p1, "CS2_062", baseMana: 10);
            Check(p2.Hero.Health == 24, "Hellfire dealt 0 to the Immune enemy hero (got " + p2.Hero.Health + ")");
            Check(p1.Hero.Health == 27 && p1.Hero.IsImmune && EnchantCount(p1.Hero, "GDB_144e") == 1,
                "the non-Immune friendly hero took 3 from Hellfire and was then made Immune by Lumia");
            // The Immunity is a one-turn effect: it ends with this turn.
            End(g);
            Check(!p2.Hero.IsImmune && EnchantCount(p2.Hero, "GDB_144e") == 0 && !p1.Hero.IsImmune &&
                EnchantCount(p1.Hero, "GDB_144e") == 0, "both one-turn Immunities expired at end of turn (p1=" + p1.Hero.IsImmune + "/" +
                EnchantCount(p1.Hero, "GDB_144e") + " p2=" + p2.Hero.IsImmune + "/" + EnchantCount(p2.Hero, "GDB_144e") + " current=" + g.CurrentPlayer.Id + ")");
            End(g);
            Check(g.CurrentPlayer == p1, "back to Player1's turn");
            IPlayable third = PlayAny(g, p1, Fireball, p2.Hero, baseMana: 10);
            Check(p2.Hero.Health == 18 && p2.Hero.IsImmune && EnchantCount(p2.Hero, "GDB_144e") == 1,
                "next turn damage applies again (24 -> " + p2.Hero.Health + ") and Lumia re-applies Immunity");
        }
        // (2) Friendly hero takes damage on the opponent's turn: Lumia (on the friendly board) protects them too.
        {
            var g = NewGame(CardClass.PALADIN, CardClass.MAGE, seed: 37, p2Hand: new[] { Fireball, Fireball });
            Controller p1 = g.Player1, p2 = g.Player2;
            for (int i = 0; i < 10; i++) { AddDeck(p1, Yeti); AddDeck(p2, Croc); }
            Place(p1, "GDB_144");
            End(g);
            Check(g.CurrentPlayer == p2, "fixture: opponent's turn");
            var f1 = p2.HandZone.First(c => c.Card.Id == Fireball);
            var f2 = p2.HandZone.Last(c => c.Card.Id == Fireball);
            PlayHand(g, p2, f1, p1.Hero, baseMana: 10);
            Check(p1.Hero.Health == 24, "enemy Fireball dealt 6 to the friendly hero (got " + p1.Hero.Health + ")");
            Check(p1.Hero.IsImmune && EnchantCount(p1.Hero, "GDB_144e") == 1, "friendly hero became Immune after taking damage");
            Check(!p2.Hero.IsImmune, "the enemy hero did not become Immune");
            Check(FindPlay(g, p2, f2, p1.Hero) == null, "the Immune friendly hero cannot be targeted by the second Fireball");
            // Non-targeted Hellfire from the opponent: 0 to the Immune friendly hero; the enemy hero takes 3 and is then
            // made Immune by the same Lumia.
            PlayAny(g, p2, "CS2_062", baseMana: 10);
            Check(p1.Hero.Health == 24, "Hellfire dealt 0 to the Immune friendly hero (got " + p1.Hero.Health + ")");
            Check(p2.Hero.Health == 27 && p2.Hero.IsImmune && EnchantCount(p2.Hero, "GDB_144e") == 1,
                "the enemy hero took 3 from Hellfire and became Immune");
            End(g);
            Check(g.CurrentPlayer == p1 && !p1.Hero.IsImmune && EnchantCount(p1.Hero, "GDB_144e") == 0 &&
                !p2.Hero.IsImmune && EnchantCount(p2.Hero, "GDB_144e") == 0,
                "both hero Immunities expired with the end of the turn");
        }
        // (3) Damage to a minion (or no hero damage) never triggers the Immunity.
        {
            var g = NewGame(CardClass.PALADIN, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            Place(p1, "GDB_144");
            Minion enemy = Place(p2, Yeti);
            PlayAny(g, p1, Fireball, enemy, baseMana: 10);
            Check(enemy.Zone == p2.GraveyardZone, "fixture: Fireball killed the enemy minion");
            Check(!p1.Hero.IsImmune && !p2.Hero.IsImmune && EnchantCount(p1.Hero, "GDB_144e") == 0 &&
                EnchantCount(p2.Hero, "GDB_144e") == 0, "minion-only damage gives no hero Immunity");
            // Lifesteal on Lumia's own attack heals her controller's hero but does not trigger the damage listener.
            p2.Hero.Health = 20;
            PlayAny(g, p1, Fireball, p2.Hero, baseMana: 10);
            Check(p2.Hero.Health == 14, "baseline hero damage still works");
            Check(p2.Hero.IsImmune, "a real hero damage event does trigger it");
        }
        // (4) CloneExact keeps the listener: the clone's Lumia protects its own hero after a damage event.
        {
            var g = NewGame(CardClass.PALADIN, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1;
            Place(p1, "GDB_144");
            var clone = g.CloneExact();
            Controller cp = clone.Player1;
            clone.CurrentPlayer.UsedMana = 0;
            var fireball = Entity.FromCard(cp, Cards.FromId(Fireball));
            cp.HandZone.Add(fireball);
            SetMana(cp, 10);
            Check(clone.Process(FindPlay(clone, cp, fireball, cp.Opponent.Hero)), "clone Fireball accepted");
            Check(cp.Opponent.Hero.Health == 24 && cp.Opponent.Hero.IsImmune && EnchantCount(cp.Opponent.Hero, "GDB_144e") == 1,
                "the clone's Lumia triggers on its own game");
            Check(p1.Opponent.Hero.Health == 30 && !p1.Opponent.Hero.IsImmune, "the original game is untouched by the clone");
        }
    }

    // ------------------------------------------------------------------ GDB_479 Nebula

    private static void Nebula()
    {
        // (1) Normal: two sequential three-offer Discovers over 8-Cost minions; each summoned pick gets Taunt + Elusive.
        {
            var g = NewGame(CardClass.SHAMAN, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1;
            PlayAny(g, p1, "GDB_479", baseMana: 10);
            Check(p1.UsedMana == 9, "Nebula costs 9 mana");
            Check(p1.Choice != null && OfferCount(p1) == 3, "Nebula opens a three-offer Discover");
            int[] firstOffers = OfferIds(p1);
            Check(firstOffers.Select(id => g.IdEntityDic[id].Card).All(c => c.Type == CardType.MINION && c.Cost == 8 &&
                c.Implemented && c.Collectible), "all first Discover offers are implemented 8-Cost minions");
            Card firstCard = g.IdEntityDic[firstOffers[1]].Card;
            Answer(g, firstOffers[1]);
            Check(p1.Choice != null && OfferCount(p1) == 3, "after the first answer the second Discover opens");
            Check(p1.BoardZone.Count == 1, "the first chosen 8-Cost minion was summoned");
            Minion first = p1.BoardZone[0];
            Check(first.Card.Id == firstCard.Id && first.Card.Cost == 8, "the first summoned minion is the first pick");
            Check(first.HasTaunt && first.CantBeTargetedBySpells && first.CantBeTargetedByHeroPowers,
                "the first summoned minion has Taunt and Elusive");
            int[] secondOffers = OfferIds(p1);
            Check(secondOffers.Select(id => g.IdEntityDic[id].Card).All(c => c.Type == CardType.MINION && c.Cost == 8 &&
                c.Implemented && c.Collectible), "all second Discover offers are implemented 8-Cost minions");
            Check(!secondOffers.Contains(firstOffers[0]) || secondOffers.Length == 3, "second Discover is an independent three-offer sample");
            Card secondCard = g.IdEntityDic[secondOffers[2]].Card;
            Answer(g, secondOffers[2]);
            Check(p1.Choice == null && !g.Resolution.HasSuspendedEffect && p1.BoardZone.Count == 2,
                "both Discovered minions are on the board and the spell resolved");
            Check(p1.BoardZone.Any(m => m.Card.Id == firstCard.Id) && p1.BoardZone.Any(m => m.Card.Id == secondCard.Id),
                "the board contains both chosen 8-Cost minions");
            Check(p1.BoardZone.All(m => m.HasTaunt && m.CantBeTargetedBySpells && m.CantBeTargetedByHeroPowers),
                "both summoned minions have Taunt and Elusive");
            Check(g.HistoryFacts.Query.Discoveries().Count(f => f.ControllerId == p1.Id) == 2, "both Discovers are recorded in history");
            // Elusive blocks enemy targeting: on the opponent's turn Fireball cannot target a summoned minion.
            End(g);
            Controller p2 = g.Player2;
            var fb = AddHand(p2, Fireball);
            SetMana(p2, 10);
            Check(FindPlay(g, p2, fb, first) == null, "an Elusive summoned minion cannot be targeted by enemy spells");
            Check(FindPlay(g, p2, fb, p2.Opponent.Hero) != null, "the enemy hero is still targetable");
        }
        // (2) Partial board: with six minions only one slot remains, so at most one summon happens; no crash or over-summon.
        {
            var g = NewGame(CardClass.SHAMAN, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1;
            for (int i = 0; i < 6; i++) Place(p1, Wisp);
            PlayAny(g, p1, "GDB_479", baseMana: 10);
            int guard = 0;
            while (p1.Choice != null && guard++ < 4)
            {
                int[] offers = OfferIds(p1);
                Check(offers.Length > 0, "a Discover prompt has offers");
                Answer(g, offers[0]);
            }
            Check(p1.BoardZone.Count == 7, "board space caps Nebula at seven minions (got " + p1.BoardZone.Count + ")");
            Check(p1.BoardZone.Count(m => m.Card.Id != Wisp) == 1, "only one 8-Cost minion could be summoned on the full board");
            Check(p1.BoardZone.Single(m => m.Card.Id != Wisp).HasTaunt &&
                p1.BoardZone.Single(m => m.Card.Id != Wisp).CantBeTargetedBySpells, "the single summoned minion still got Taunt and Elusive");
        }
        // (3) Deterministic seed: same seed yields the same Discover offers.
        {
            var g1 = NewGame(CardClass.SHAMAN, CardClass.MAGE, seed: 88);
            var g2 = NewGame(CardClass.SHAMAN, CardClass.MAGE, seed: 88);
            PlayAny(g1, g1.Player1, "GDB_479", baseMana: 10);
            PlayAny(g2, g2.Player1, "GDB_479", baseMana: 10);
            Check(OfferIds(g1.Player1).SequenceEqual(OfferIds(g2.Player1)), "same seed reproduces the same first Discover offers");
        }
    }

    // ------------------------------------------------------------------ GDB_857 Final Frontier

    private static void FinalFrontier()
    {
        // (1) Discover a 10-Cost minion from the past; the pick enters hand and has its Cost set to (1).
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1;
            int handBefore = HandCount(p1);
            PlayAny(g, p1, "GDB_857", baseMana: 10);
            Check(p1.UsedMana == 7, "Final Frontier costs 7 mana");
            Check(p1.Choice != null && OfferCount(p1) == 3, "Final Frontier opens a three-offer Discover [choice=" +
                (p1.Choice == null ? "null" : string.Join(",", OfferIds(p1))) + " hero=" + p1.HeroClass + "]");
            int[] offers = OfferIds(p1);
            foreach (int id in offers)
            {
                Card offer = g.IdEntityDic[id].Card;
                Check(offer.Type == CardType.MINION && offer.Cost == 10 && offer.Implemented && offer.Collectible,
                    "every offer is an implemented collectible 10-Cost minion (" + offer.Id + " " + offer.Cost + ")");
                Check(NotStandard(offer), "every offer comes from the past, not Standard (" + offer.Id + ")");
            }
            Check(offers.Select(id => g.IdEntityDic[id].Card.Id).Distinct().Count() == offers.Length, "offers are distinct card identities");
            Card pickedCard = g.IdEntityDic[offers[1]].Card;
            Answer(g, offers[1]);
            Check(p1.Choice == null && !g.Resolution.HasSuspendedEffect, "the Discover resolved");
            Check(HandCount(p1) == handBefore + 1, "the chosen card entered hand");
            IPlayable picked = p1.HandZone.Single(c => c.Card.Id == pickedCard.Id);
            Check(picked.Card.Cost == 10 && picked.Cost == 1, "the chosen 10-Cost minion now costs (1) (got " + picked.Cost + ")");
            Check(g.HistoryFacts.Query.Discoveries().Any(f => f.ControllerId == p1.Id), "the Discover is recorded in history");
            // Cost overlay persists across turns and makes the 10-Cost card playable with one mana.
            End(g);
            End(g);
            Check(g.CurrentPlayer == p1 && picked.Cost == 1, "the Cost (1) overlay persists across turns (got " + picked.Cost + ")");
            SetMana(p1, 1, 0);
            Check(FindPlay(g, p1, picked) != null, "the discounted 10-Cost minion is playable with 1 mana");
        }
        // (2) CloneExact keeps the chosen card and its Cost (1) overlay.
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1;
            PlayAny(g, p1, "GDB_857", baseMana: 10);
            int[] offers = OfferIds(p1);
            Card pickedCard = g.IdEntityDic[offers[0]].Card;
            Answer(g, offers[0]);
            IPlayable picked = p1.HandZone.Single(c => c.Card.Id == pickedCard.Id);
            Check(picked.Cost == 1, "fixture: picked card costs 1");
            var clone = g.CloneExact();
            IPlayable clonePicked = clone.Player1.HandZone.Single(c => c.Card.Id == pickedCard.Id);
            Check(clonePicked.Cost == 1 && clonePicked.Card.Cost == 10, "CloneExact keeps the Cost (1) overlay on the picked 10-Cost minion");
            Check(clone.Player1.Zone == null || clone.Player1.HandZone.Count == 1, "clone hand has only the picked card");
        }
        // (3) The pool is the past 10-Cost pool: it excludes Standard-legal cards and contains no spells/other costs.
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1;
            PlayAny(g, p1, "GDB_857", baseMana: 10);
            int[] offers = OfferIds(p1);
            Check(offers.Length == 3, "three offers from the past pool");
            // The full past 10-Cost minion pool (Druid + Neutral) is larger than the three offered cards and all of it
            // is non-Standard; Standard-legal 10-Cost minions and other classes' cards are outside the past pool.
            var pastPool = Cards.All.Where(c => c != null && c.Type == CardType.MINION && c.Cost == 10 && c.Collectible &&
                c.Implemented && WildCatalog.IsConstructed(c.Id) && NotStandard(c) &&
                (c.Class == p1.HeroClass || c.Class == CardClass.NEUTRAL)).ToArray();
            Check(pastPool.Length > 3, "the past 10-Cost minion pool has more than three cards (" + pastPool.Length + ")");
            Check(pastPool.Any(c => c.Class == CardClass.NEUTRAL) && pastPool.Any(c => c.Class == CardClass.DRUID),
                "the past pool contains Neutral and Druid 10-Cost minions");
            Check(!pastPool.Any(c => c.Class == CardClass.MAGE || c.Class == CardClass.WARRIOR), "other classes' 10-Cost minions are not in the Druid past pool");
            Check(offers.All(id => pastPool.Any(c => c.Id == g.IdEntityDic[id].Card.Id)), "offers are drawn from the past 10-Cost pool");
            Check(!offers.Any(id => g.IdEntityDic[id].Card.Cost != 10), "no off-cost card is ever offered");
        }
    }

    // ------------------------------------------------------------------ GDB_851 Astral Phaser (Choose One)

    private static void AstralPhaser()
    {
        // (1) Branch a: Deal $2 damage to two random enemy minions. With exactly two enemies both are hit once.
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            Minion a = Place(p2, Croc);
            Minion b = Place(p2, Yeti);
            PlayAny(g, p1, "GDB_851", baseMana: 2, chooseOne: 1);
            Check(p1.UsedMana == 2, "Astral Phaser costs 2 mana");
            Check(a.Damage == 2 && a.Health == 1 && b.Damage == 2 && b.Health == 3,
                "both enemy minions took 2 damage (Croc " + a.Damage + "/Yeti " + b.Damage + ")");
            Check(p2.Hero.Health == 30, "the enemy hero was not damaged");
            Check(p1.BoardZone.IsEmpty && p2.BoardZone.Count == 2, "only the two enemy minions were hit");
        }
        // (2) Branch a with a lone enemy minion: it is hit once (shared BT_740 two-distinct-targets recipe).
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            Minion a = Place(p2, Yeti);
            PlayAny(g, p1, "GDB_851", baseMana: 2, chooseOne: 1);
            Check(a.Damage == 2 && a.Health == 3, "a lone enemy minion is hit once for 2 (damage " + a.Damage + ")");
        }
        // (3) Branch a with three enemies: exactly two distinct random enemy minions take 2 damage each (total 4).
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            Minion a = Place(p2, Yeti);
            Minion b = Place(p2, "CS2_186"); // War Golem 7/7
            Minion c = Place(p2, "CS2_200"); // Boulderfist Ogre 6/7
            Check(p2.BoardZone.Count == 3 && a.Health == 5 && b.Health == 7 && c.Health == 7, "fixture: three enemy minions");
            PlayAny(g, p1, "GDB_851", baseMana: 2, chooseOne: 1);
            int total = 0, damaged = 0;
            foreach (var m in p2.BoardZone) { int lost = m.Card.Health - m.Health; total += lost; if (lost > 0) damaged++; }
            Check(total == 4 && damaged == 2, "three enemies: two distinct minions took 2 each (total=" + total + ", damaged=" + damaged + ")");
        }
        // (4) Branch b: target an enemy minion -> Dormant for 2 turns with the printed GDB_851e Stunned timer.
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            Minion enemy = Place(p2, Yeti);
            Minion friend = Place(p1, Croc);
            PlayAny(g, p1, "GDB_851", enemy, baseMana: 2, chooseOne: 2);
            Check(p1.UsedMana == 2, "Stunning Star costs 2 mana");
            Check(enemy.IsDormant && DormantRules.TurnsRemaining(enemy) == 2 && enemy.Untouchable,
                "the enemy minion is Dormant with 2 turns remaining");
            Check(HasEnchant(enemy, "GDB_851e"), "the printed GDB_851e Stunned condition enchantment is attached");
            Check(enemy.AttackDamage == 4 && enemy.Health == 5, "Dormant keeps the minion's stats");
            Check(!friend.IsDormant && friend.Untouchable == false, "the caster's own minion is untouched");
            // The Dormant target is Untouchable: it cannot be targeted by a follow-up spell this turn.
            var fb = AddHand(p1, Fireball);
            SetMana(p1, 10);
            Check(FindPlay(g, p1, fb, enemy) == null, "a Dormant enemy minion is Untouchable and cannot be targeted");
            // Two controller turns: the timer ticks at the start of the target's controller's turns.
            End(g);                         // end p1 -> p2 turn starts: tick 2 -> 1
            Check(g.CurrentPlayer == p2, "fixture: opponent's turn");
            Check(enemy.IsDormant && DormantRules.TurnsRemaining(enemy) == 1, "after the first controller turn start 1 turn remains (got " +
                DormantRules.TurnsRemaining(enemy) + ")");
            End(g);                         // end p2 -> p1
            End(g);                         // end p1 -> p2 turn starts: tick 1 -> 0, awakens
            Check(g.CurrentPlayer == p2 && !enemy.IsDormant && enemy.Untouchable == false &&
                !HasEnchant(enemy, "GDB_851e") && DormantRules.TurnsRemaining(enemy) == 0,
                "the minion awakens after 2 turns and loses Untouchable/GDB_851e");
            Check(enemy.Zone == p2.BoardZone && enemy.Health == 5, "the awakened minion is back on the board at full Health");
        }
        // (5) Targeting filter: branch b cannot target a friendly minion; with no enemy minions branch a still resolves.
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1;
            Minion friend = Place(p1, Croc);
            var card = AddHand(p1, "GDB_851");
            SetMana(p1, 2);
            Check(!g.Process(new PlayCardTask(p1, card, friend, -1, 2)), "Stunning Star rejects a friendly target");
            Check(card.Zone == p1.HandZone, "the rejected branch b play stayed in hand");
            Check(!g.Process(new PlayCardTask(p1, card, null, -1, 2)), "Stunning Star without a target is rejected");
            Check(g.Process(new PlayCardTask(p1, card, null, -1, 1)), "with no enemy minions Lethal Rays is still playable");
            Check(p1.UsedMana == 2 && card.Zone == p1.GraveyardZone, "branch a resolved with no enemy minions");
            Check(friend.Damage == 0 && !friend.IsDormant, "no enemy minion means no damage and no Dormant");
        }
        // (6) Spell Damage: the printed $2 scales through the shared spell-damage pipeline (a friendly Spell Damage +1
        // minion raises each hit to 3). Bloodmage Thalnos (EX1_012) is a 1/1 Spell Damage +1 minion.
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            Minion a = Place(p2, "CS2_186"); // War Golem 7/7
            Minion b = Place(p2, Yeti);
            Card thalnos = Cards.FromId("EX1_012");
            if (thalnos != null && thalnos.Implemented)
            {
                Minion boost = Place(p1, "EX1_012");
                Check(boost[GameTag.SPELLPOWER] == 1, "fixture: Bloodmage Thalnos has Spell Damage +1");
                PlayAny(g, p1, "GDB_851", baseMana: 2, chooseOne: 1);
                Check(a.Damage == 3 && b.Damage == 3,
                    "Spell Damage +1 raises Lethal Rays to 3 per target (got " + a.Damage + "/" + b.Damage + ")");
            }
            else
            {
                PlayAny(g, p1, "GDB_851", baseMana: 2, chooseOne: 1);
                Check(a.Damage == 2 && b.Damage == 2, "without a Spell Damage source each target takes exactly 2");
            }
        }
    }

    // ------------------------------------------------------------------ GDB_842 Gorm the Worldeater

    private static void GormTheWorldeater()
    {
        // (1) Enters Dormant for 5 turns (printed timer/listener); destroys the minion to its right at end of turn and
        // accelerates 2 turns; a minion to the left is never touched.
        {
            var g = NewGame(CardClass.HUNTER, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1;
            Minion gorm = PlayMinion(g, p1, "GDB_842");
            Check(gorm.Card.Name == "Gorm the Worldeater" && gorm.Card.IsRace(Race.BEAST) && gorm.AttackDamage == 12 &&
                gorm.Health == 12 && gorm.BaseHealth == 12, "Gorm is a 12/12 Beast");
            Check(p1.UsedMana == 3, "Gorm costs 3 mana");
            Check(gorm.IsDormant && gorm.Untouchable && DormantRules.TurnsRemaining(gorm) == 5,
                "Gorm enters Dormant with 5 turns remaining (got " + DormantRules.TurnsRemaining(gorm) + ")");
            Check(HasEnchant(gorm, "GDB_842e2") && HasEnchant(gorm, "GDB_842e3"),
                "Dormant attached the printed GDB_842e2 timer and GDB_842e3 while-dormant listener");
            Minion right = Place(p1, Croc);            // immediately to the right of Gorm
            Minion further = Place(p1, Wisp);          // two slots to the right
            Check(gorm.ZonePosition == 0 && right.ZonePosition == 1 && further.ZonePosition == 2, "fixture: Croc is directly right of Gorm");
            End(g);
            Check(right.Zone == p1.GraveyardZone, "the minion directly to the right was destroyed at end of turn");
            Check(further.Zone == p1.BoardZone && further.Health == 1, "the minion further right survived");
            Check(gorm.Zone == p1.BoardZone && gorm.IsDormant && DormantRules.TurnsRemaining(gorm) == 3,
                "Gorm accelerated 2 turns (5 -> " + DormantRules.TurnsRemaining(gorm) + ")");
            Check(p1.BoardZone.Count == 2 && gorm.ZonePosition == 0, "Gorm and the further-right minion remain");
        }
        // (2) A minion to the LEFT is not destroyed; with no right minion nothing is destroyed and the timer stays 5.
        {
            var g = NewGame(CardClass.HUNTER, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1;
            Minion gorm = PlayMinion(g, p1, "GDB_842");
            Minion left = Place(p1, Croc, 0); // insert at the left edge so Gorm shifts to slot 1
            Check(gorm.IsDormant && left.ZonePosition == 0 && gorm.ZonePosition == 1,
                "fixture: Croc is directly left of Gorm (left=" + left.ZonePosition + " gorm=" + gorm.ZonePosition + ")");
            End(g);
            Check(left.Zone == p1.BoardZone && left.Health == 3, "the minion to the left is never destroyed by Gorm");
            Check(gorm.IsDormant && DormantRules.TurnsRemaining(gorm) == 5, "no right minion means no acceleration (dormant=" +
                gorm.IsDormant + " remaining=" + DormantRules.TurnsRemaining(gorm) + " left=" + left.Zone + " gormPos=" + gorm.ZonePosition +
                " board=" + string.Join(",", p1.BoardZone.Select(m => m.Card.Id + "@" + m.ZonePosition)) + ")");
        }
        // (3) Repeated end-of-turn eating awakens Gorm early: 5 -> 3 -> (natural tick) -> ... reaching 0 awakens it.
        {
            var g = NewGame(CardClass.HUNTER, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1;
            Minion gorm = PlayMinion(g, p1, "GDB_842");
            Place(p1, Wisp); // first meal
            Place(p1, Wisp); // second meal
            Place(p1, Wisp); // third meal
            End(g);
            Check(gorm.IsDormant && DormantRules.TurnsRemaining(gorm) == 3, "after first meal 3 turns remain (got " + DormantRules.TurnsRemaining(gorm) + ")");
            End(g); // p2 -> p1 turn 2 starts: natural tick 3 -> 2
            Check(g.CurrentPlayer == p1, "fixture: back to Player1");
            Check(gorm.IsDormant && DormantRules.TurnsRemaining(gorm) == 2, "natural turn-start tick 3 -> 2 (got " + DormantRules.TurnsRemaining(gorm) + ")");
            End(g); // end of turn 2: destroys the next right Wisp, accelerates 2 -> 0 -> awakens immediately
            Check(!gorm.IsDormant && !gorm.Untouchable && gorm.Zone == p1.BoardZone && DormantRules.TurnsRemaining(gorm) == 0,
                "the second meal accelerated Gorm to 0 and awakened it immediately");
            Check(p1.BoardZone.Count(m => m.Card.Id == Wisp) == 1, "two Wisps were eaten, the third remains");
            Check(gorm.Health == 12 && gorm.AttackDamage == 12, "the awakened Gorm is a 12/12");
        }
        // (4) Natural 5-turn timer without any meal: awakens at the start of the controller's fifth turn after entry.
        {
            var g = NewGame(CardClass.HUNTER, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1;
            Minion gorm = PlayMinion(g, p1, "GDB_842");
            Check(DormantRules.TurnsRemaining(gorm) == 5, "fixture: 5 turns remain");
            for (int round = 1; round <= 4; round++)
            {
                End(g); // end p1's turn
                End(g); // p2's turn ends; p1's next turn starts and ticks
                Check(g.CurrentPlayer == p1, "fixture: Player1 turn " + (round + 1));
                Check(gorm.IsDormant && DormantRules.TurnsRemaining(gorm) == 5 - round,
                    "after natural turn " + round + " tick: " + (5 - round) + " remain (got " + DormantRules.TurnsRemaining(gorm) + ")");
            }
            End(g);
            End(g);
            Check(g.CurrentPlayer == p1 && !gorm.IsDormant && !gorm.Untouchable && gorm.Zone == p1.BoardZone,
                "Gorm awakens naturally on its controller's fifth turn");
        }
        // (5) CloneExact keeps Dormant state + timer + listener: the clone's Gorm eats its own right neighbour only.
        {
            var g = NewGame(CardClass.HUNTER, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1;
            Minion gorm = PlayMinion(g, p1, "GDB_842");
            Minion right = Place(p1, Croc);
            var clone = g.CloneExact();
            Controller cp = clone.Player1;
            Minion cloneGorm = cp.BoardZone.Single(m => m.Card.Id == "GDB_842");
            Minion cloneRight = cp.BoardZone.Single(m => m.Card.Id == Croc);
            Check(cloneGorm.IsDormant && cloneGorm.Untouchable && DormantRules.TurnsRemaining(cloneGorm) == 5 &&
                HasEnchant(cloneGorm, "GDB_842e3"), "CloneExact keeps Dormant state, timer and while-dormant listener");
            End(clone);
            Check(cloneRight.Zone == cp.GraveyardZone && DormantRules.TurnsRemaining(cloneGorm) == 3,
                "the clone's Gorm ate the clone's right neighbour and accelerated to 3");
            Check(right.Zone == p1.BoardZone && gorm.IsDormant && DormantRules.TurnsRemaining(gorm) == 5,
                "the original game is untouched by the clone's end-turn trigger");
        }
    }

    // ------------------------------------------------------------------ GDB_448 Murmur

    private static void Murmur()
    {
        // (1) Battlecry minions in hand cost (1); non-Battlecry minions and spells keep their costs.
        {
            var g = NewGame(CardClass.SHAMAN, CardClass.MAGE, seed: 37,
                p1Hand: new[] { "GDB_448", FireElemental, Yeti, Fireball });
            Controller p1 = g.Player1;
            IPlayable murmurCard = p1.HandZone.Single(c => c.Card.Id == "GDB_448");
            IPlayable fireElemental = p1.HandZone.Single(c => c.Card.Id == FireElemental);
            IPlayable yeti = p1.HandZone.Single(c => c.Card.Id == Yeti);
            IPlayable fireball = p1.HandZone.Single(c => c.Card.Id == Fireball);
            Check(fireElemental.Cost == 6 && yeti.Cost == 4 && fireball.Cost == 4, "fixture: printed costs before Murmur");
            PlayHand(g, p1, murmurCard);
            Check(p1.UsedMana == 9, "Murmur costs 9 mana");
            Minion murmur = p1.BoardZone.Single(m => m.Card.Id == "GDB_448");
            Check(murmur.Card.Name == "Murmur" && murmur.Card.IsRace(Race.ELEMENTAL) && murmur.AttackDamage == 6 && murmur.Health == 6,
                "Murmur is a 6/6 Elemental");
            Check(fireElemental.Cost == 1, "Battlecry minion in hand costs (1) while Murmur is in play (got " + fireElemental.Cost + ")");
            Check(yeti.Cost == 4, "non-Battlecry minion keeps its printed cost");
            Check(fireball.Cost == 4, "spell keeps its printed cost");
            // Playing the Battlecry minion: it pays 1, resolves its Battlecry, then dies immediately.
            SetMana(p1, 1);
            var task = FindPlay(g, p1, fireElemental, p2g(g).Hero);
            Check(task != null, "the discounted Battlecry minion is playable for 1 mana");
            Check(g.Process(task), "Battlecry minion play accepted");
            Check(p1.UsedMana == 1, "the Battlecry minion was paid at (1), not 6");
            Check(g.Player2.Hero.Health == 27, "its Battlecry resolved (Fire Elemental dealt 3 to the enemy hero: " + g.Player2.Hero.Health + ")");
            Check(fireElemental.Zone == p1.GraveyardZone, "the Battlecry minion died immediately after being played");
            Check(p1.BoardZone.Count == 1 && ReferenceEquals(p1.BoardZone[0], murmur), "only Murmur remains on the board");
            // Non-Battlecry minion survives at its printed cost.
            SetMana(p1, 4);
            var yetiTask = FindPlay(g, p1, yeti);
            Check(yetiTask != null && g.Process(yetiTask), "the vanilla minion is playable at printed cost");
            Check(yeti.Zone == p1.BoardZone && p1.UsedMana == 4 && p1.BoardZone.Count == 2, "the non-Battlecry minion survived and paid 4");
            // A spell is unaffected and does not die.
            SetMana(p1, 4);
            var fbTask = FindPlay(g, p1, fireball, g.Player2.Hero);
            Check(fbTask != null && g.Process(fbTask), "the spell is playable at printed cost");
            Check(g.Player2.Hero.Health == 21 && fireball.Zone == p1.GraveyardZone, "the spell resolved normally at 4 mana");
            // Another Battlecry minion dies too; Murmur itself stays.
            var second = AddHand(p1, FireElemental);
            g.AuraUpdate();
            Check(second.Cost == 1, "a newly added Battlecry minion also costs (1)");
            SetMana(p1, 1);
            var secondTask = FindPlay(g, p1, second, g.Player2.Hero);
            Check(secondTask != null && g.Process(secondTask), "second Battlecry minion accepted");
            Check(second.Zone == p1.GraveyardZone && g.Player2.Hero.Health == 18 && p1.BoardZone.Count == 2,
                "the second Battlecry minion also died right after its Battlecry");
            Check(murmur.Zone == p1.BoardZone, "Murmur itself does not die");
        }
        // (2) Without Murmur nothing dies and costs are normal; after Murmur leaves play the aura ends and the next
        // Battlecry minion survives.
        {
            var g = NewGame(CardClass.SHAMAN, CardClass.MAGE, seed: 37, p1Hand: new[] { Yeti, FireElemental });
            Controller p1 = g.Player1;
            var elemental = p1.HandZone.Single(c => c.Card.Id == FireElemental);
            Check(elemental.Cost == 6, "no Murmur: Battlecry minion costs 6");
            SetMana(p1, 6);
            var task = FindPlay(g, p1, elemental, g.Player2.Hero);
            Check(task != null && g.Process(task), "Battlecry minion played without Murmur");
            Check(elemental.Zone == p1.BoardZone && g.Player2.Hero.Health == 27, "without Murmur the Battlecry minion survives");
            Minion murmur = PlayMinion(g, p1, "GDB_448");
            var second = AddHand(p1, FireElemental);
            g.AuraUpdate();
            Check(second.Cost == 1, "Murmur's aura applies once it is in play");
            Kill(g, murmur);
            Check(second.Cost == 6, "after Murmur dies the Battlecry minion returns to its printed cost (got " + second.Cost + ")");
            SetMana(p1, 6);
            var task2 = FindPlay(g, p1, second, g.Player2.Hero);
            Check(task2 != null && g.Process(task2), "Battlecry minion played after Murmur died");
            Check(second.Zone == p1.BoardZone && g.Player2.Hero.Health == 24, "after Murmur is gone the Battlecry minion survives");
        }
        // (3) CloneExact keeps Murmur's aura and death rule: the clone's Battlecry minion costs 1 and dies; the
        // original hand card and game are unaffected.
        {
            var g = NewGame(CardClass.SHAMAN, CardClass.MAGE, seed: 37, p1Hand: new[] { "GDB_448", FireElemental });
            Controller p1 = g.Player1;
            Minion murmur = PlayMinion(g, p1, "GDB_448");
            var clone = g.CloneExact();
            Controller cp = clone.Player1;
            IPlayable cloneElemental = cp.HandZone.Single(c => c.Card.Id == FireElemental);
            Check(cloneElemental.Cost == 1 && cp.BoardZone.Single().Card.Id == "GDB_448", "clone keeps Murmur and the (1) Battlecry cost");
            SetMana(cp, 1);
            var task = FindPlay(clone, cp, cloneElemental, cp.Opponent.Hero);
            Check(task != null && clone.Process(task), "clone Battlecry minion accepted");
            Check(cloneElemental.Zone == cp.GraveyardZone && cp.Opponent.Hero.Health == 27 && cp.BoardZone.Count == 1,
                "the clone's Battlecry minion also died after its Battlecry");
            Check(p1.HandZone.Single(c => c.Card.Id == FireElemental).Cost == 1 && murmur.Zone == p1.BoardZone &&
                p1.BoardZone.Count == 1, "the original game is untouched by the clone");
        }
    }

    private static Controller p2g(Game g) => g.Player2;

    // ------------------------------------------------------------------ GDB_873 Lucky Comet

    private static void LuckyComet()
    {
        // (1) Discover a Combo minion; GDB_873e attaches to the controller. A Combo minion played while Combo is
        // active triggers its Combo twice; the actor is consumed; later Combo minions are normal again.
        {
            var g = NewGame(CardClass.ROGUE, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1;
            PlayAny(g, p1, "GDB_873", baseMana: 10);
            Check(p1.UsedMana == 2, "Lucky Comet costs 2 mana");
            Check(p1.Choice != null && OfferCount(p1) == 3, "Lucky Comet opens a three-offer Discover");
            int[] offers = OfferIds(p1);
            foreach (int id in offers)
            {
                Card offer = g.IdEntityDic[id].Card;
                Check(offer.Type == CardType.MINION && offer[GameTag.COMBO] == 1 && offer.Implemented && offer.Collectible &&
                    (offer.Class == CardClass.ROGUE || offer.Class == CardClass.NEUTRAL),
                    "every offer is an implemented collectible Rogue/Neutral Combo minion (" + offer.Id + "/" + offer.Class + ")");
            }
            Card pickedCard = g.IdEntityDic[offers[1]].Card;
            Answer(g, offers[1]);
            Check(p1.Choice == null && !g.Resolution.HasSuspendedEffect, "the Discover resolved");
            Check(p1.HandZone.Any(c => c.Card.Id == pickedCard.Id), "the chosen Combo minion entered hand");
            Check(ControllerEnchantCount(p1, "GDB_873e") == 1, "GDB_873e Combo Comet attached to the controller");
            Check(g.HistoryFacts.Query.Discoveries().Any(f => f.ControllerId == p1.Id), "the Discover is recorded in history");
            Check(p1.IsComboActive, "Combo is active after playing Lucky Comet");
            // A non-Combo minion does not consume the actor.
            IPlayable yeti = AddHand(p1, Yeti);
            PlayHand(g, p1, yeti, baseMana: 10);
            Check(ControllerEnchantCount(p1, "GDB_873e") == 1 && p1.IsComboActive, "a non-Combo minion leaves the Combo actor pending");
            // Defias Ringleader: Combo normally summons one 2/1; with GDB_873e its Combo triggers twice -> two 2/1s.
            IPlayable ringleader = AddHand(p1, DefiasRingleader);
            Check(ringleader.Card[GameTag.COMBO] == 1 && ringleader.Card.Power?.ComboTask != null, "fixture: Defias Ringleader has a Combo task");
            PlayHand(g, p1, ringleader, baseMana: 2);
            Check(ringleader.Zone == p1.BoardZone, "Defias Ringleader entered the board");
            Check(p1.BoardZone.Count(m => m.Card.Id == DefiasBandit) == 2,
                "the next Combo minion's Combo triggered twice (two 2/1 Defias Bandits, got " +
                p1.BoardZone.Count(m => m.Card.Id == DefiasBandit) + ")");
            Check(p1.BoardZone.Count(m => m.Card.Id == DefiasBandit && m.AttackDamage == 2 && m.Health == 1) == 2, "both tokens are 2/1");
            Check(ControllerEnchantCount(p1, "GDB_873e") == 0, "GDB_873e was consumed by the doubled Combo");
            // The next Combo minion gets a normal single Combo.
            IPlayable second = AddHand(p1, DefiasRingleader);
            PlayHand(g, p1, second, baseMana: 2);
            Check(p1.BoardZone.Count(m => m.Card.Id == DefiasBandit) == 3, "the following Combo minion triggers its Combo only once (3 tokens total)");
        }
        // (2) Baseline without Lucky Comet: Defias Ringleader with Combo active summons exactly one 2/1.
        {
            var g = NewGame(CardClass.ROGUE, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1;
            PlayAny(g, p1, Coin, baseMana: 10);
            Check(p1.IsComboActive, "fixture: playing Coin activated Combo");
            IPlayable ringleader = AddHand(p1, DefiasRingleader);
            PlayHand(g, p1, ringleader, baseMana: 2);
            Check(p1.BoardZone.Count(m => m.Card.Id == DefiasBandit) == 1, "without GDB_873e Combo triggers once (one Defias Bandit)");
        }
        // (3) The actor waits for a Combo minion played with Combo active: a Combo minion played without Combo active
        // does not consume it, and it survives to the next turn; CloneExact keeps the controller actor.
        {
            var g = NewGame(CardClass.ROGUE, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1;
            PlayAny(g, p1, "GDB_873", baseMana: 10);
            int[] offers = OfferIds(p1);
            Answer(g, offers[0]);
            Check(ControllerEnchantCount(p1, "GDB_873e") == 1, "fixture: GDB_873e pending");
            var clone = g.CloneExact();
            Controller cp = clone.Player1;
            Check(ControllerEnchantCount(cp, "GDB_873e") == 1, "CloneExact keeps the GDB_873e controller actor");
            BackToP1(g);
            Check(g.CurrentPlayer == p1 && !p1.IsComboActive && ControllerEnchantCount(p1, "GDB_873e") == 1,
                "new turn: Combo inactive, GDB_873e still pending");
            IPlayable noCombo = AddHand(p1, DefiasRingleader);
            PlayHand(g, p1, noCombo, baseMana: 2);
            Check(p1.BoardZone.Count(m => m.Card.Id == DefiasBandit) == 0, "without Combo active the Combo task does not run");
            Check(ControllerEnchantCount(p1, "GDB_873e") == 1, "the pending actor is not consumed when Combo does not trigger");
            PlayAny(g, p1, Coin, baseMana: 10);
            IPlayable withCombo = AddHand(p1, DefiasRingleader);
            PlayHand(g, p1, withCombo, baseMana: 2);
            Check(p1.BoardZone.Count(m => m.Card.Id == DefiasBandit) == 2, "the next Combo-active minion still triggers its Combo twice");
            Check(ControllerEnchantCount(p1, "GDB_873e") == 0, "GDB_873e consumed on the doubled Combo");
        }
    }

    // ------------------------------------------------------------------ GDB_129 Doommaiden

    private static void Doommaiden()
    {
        // (1) Steal one random card from the opponent's deck; unplayed at end of turn it is shuffled back.
        {
            var g = NewGame(CardClass.MAGE, CardClass.MAGE, seed: 37, p2Deck: Enumerable.Repeat(Croc, 30).ToArray());
            Controller p1 = g.Player1, p2 = g.Player2;
            int p2DeckBefore = p2.DeckZone.Count;
            int p2HandBefore = p2.HandZone.Count;
            Check(p2DeckBefore > 0, "fixture: opponent deck has cards");
            Minion maiden = PlayMinion(g, p1, "GDB_129");
            Check(maiden.Card.Name == "Doommaiden" && maiden.Card.IsRace(Race.DEMON) && maiden.AttackDamage == 4 && maiden.Health == 4,
                "Doommaiden is a 4/4 Demon");
            Check(p1.UsedMana == 4, "Doommaiden costs 4 mana");
            Check(p2.DeckZone.Count == p2DeckBefore - 1, "one card was drawn from the opponent's deck");
            Check(p2.HandZone.Count == p2HandBefore, "the card did not enter the opponent's hand");
            IPlayable stolen = p1.HandZone.Single(c => c.Card.Id == Croc);
            Check(stolen.Controller == p1 && stolen.Zone == p1.HandZone, "the stolen card is in the caster's hand under their control");
            Check(HasEnchant(stolen, "GDB_129e"), "the stolen card carries the printed GDB_129e Doom Interrogation actor");
            Check(!p2.DeckZone.Any(c => ReferenceEquals(c, stolen)), "the stolen physical card left the opponent's deck");
            // End of turn: the unplayed card goes back to the opponent's deck (shuffled), actor removed.
            End(g);
            Check(p1.HandZone.Count == 0, "the unplayed stolen card left the caster's hand at end of turn");
            // The card went back into the opponent's deck (+1), then the opponent drew their normal turn-start card (-1).
            Check(p2.DeckZone.Count == p2DeckBefore - 1, "the stolen card was put back into the opponent's deck; opponent then drew 1 (got " +
                p2.DeckZone.Count + ", fixture " + p2DeckBefore + ")");
            Check(p2.DeckZone.Any(c => c.Id == stolen.Id) && stolen.Controller == p2 && stolen.Zone == p2.DeckZone,
                "the same physical card is back in the opponent's deck under their control");
            Check(p2.HandZone.Count == p2HandBefore + 1, "the opponent's only new hand card is their normal turn-start draw");
            Check(EnchantCount(stolen, "GDB_129e") == 0, "GDB_129e expired when the card left hand");
            Check(maiden.Zone == p1.BoardZone, "Doommaiden remains on the board");
        }
        // (2) Played this turn: the stolen card stays with the caster and is not returned at end of turn.
        {
            var g = NewGame(CardClass.MAGE, CardClass.MAGE, seed: 37, p2Deck: Enumerable.Repeat(Croc, 30).ToArray());
            Controller p1 = g.Player1, p2 = g.Player2;
            int p2DeckBefore = p2.DeckZone.Count;
            PlayMinion(g, p1, "GDB_129");
            IPlayable stolen = p1.HandZone.Single(c => c.Card.Id == Croc);
            Check(stolen.Cost == 2, "the stolen Croc keeps its printed cost");
            PlayHand(g, p1, stolen, baseMana: 2);
            Check(stolen.Zone == p1.BoardZone && stolen.Controller == p1, "the stolen card was played onto the caster's board");
            Check(EnchantCount(stolen, "GDB_129e") == 0, "playing the card expired GDB_129e");
            End(g);
            Check(stolen.Zone == p1.BoardZone && stolen.Controller == p1, "a played stolen card is not returned at end of turn");
            // One card was stolen and kept; the opponent's turn-start draw is the only other deck change (30 -> 28).
            Check(p2.DeckZone.Count == p2DeckBefore - 2 && p1.HandZone.Count == 0,
                "the played stolen card stays with the caster (opponent deck " + p2DeckBefore + " -> " + p2.DeckZone.Count + ")");
        }
        // (3) Empty opponent deck: nothing is stolen or added; the Battlecry body still resolves.
        {
            var g = NewGame(CardClass.MAGE, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            foreach (var c in p2.DeckZone.ToArray()) p2.DeckZone.Remove(c);
            int p1HandBefore = HandCount(p1);
            PlayMinion(g, p1, "GDB_129");
            Check(HandCount(p1) == p1HandBefore && p2.DeckZone.Count == 0, "an empty opponent deck yields no stolen card");
            End(g);
            Check(p2.DeckZone.Count == 0 && p1.HandZone.Count == 0, "nothing is returned to an empty deck");
        }
        // (4) CloneExact keeps the stolen card's actor in the caster's hand; ending the clone turn returns it in the
        // clone only, leaving the original game's stolen card in hand.
        {
            var g = NewGame(CardClass.MAGE, CardClass.MAGE, seed: 37, p2Deck: Enumerable.Repeat(Croc, 30).ToArray());
            Controller p1 = g.Player1, p2 = g.Player2;
            int p2DeckBefore = p2.DeckZone.Count;
            PlayMinion(g, p1, "GDB_129");
            IPlayable stolen = p1.HandZone.Single(c => c.Card.Id == Croc);
            var clone = g.CloneExact();
            Controller cp = clone.Player1, co = clone.Player2;
            IPlayable cloneStolen = cp.HandZone.Single(c => c.Card.Id == Croc);
            Check(HasEnchant(cloneStolen, "GDB_129e") && co.DeckZone.Count == p2DeckBefore - 1,
                "CloneExact keeps the stolen card and its GDB_129e hand actor");
            End(clone);
            // Returned to the clone's opponent deck (+1), then the opponent drew their turn-start card (-1).
            Check(co.DeckZone.Count == p2DeckBefore - 1 && cp.HandZone.Count == 0 && cloneStolen.Zone == co.DeckZone &&
                co.DeckZone.Any(c => c.Id == cloneStolen.Id) && cloneStolen.Controller == co,
                "the clone's end of turn returns its stolen card to the clone's opponent deck (deck " + p2DeckBefore + " -> " + co.DeckZone.Count + ")");
            Check(stolen.Zone == p1.HandZone && p2.DeckZone.Count == p2DeckBefore - 1,
                "the original game still holds its stolen card until its own end of turn");
        }
    }

    // ------------------------------------------------------------------ GDB_143 Nexus-Prince Shaffar

    private static void Shaffar()
    {
        // (1) Shaffar's Spellburst gives a hand minion +3/+3 and this Spellburst. The buffed minion, once played,
        // gains Spellburst: after the next spell it gives another hand minion the same +3/+3 + Spellburst.
        {
            var g = NewGame(CardClass.MAGE, CardClass.MAGE, seed: 37,
                p1Hand: new[] { "GDB_143", Croc, Yeti, Wisp, Fireball, Fireball });
            Controller p1 = g.Player1;
            IPlayable shaffarCard = p1.HandZone.Single(c => c.Card.Id == "GDB_143");
            Minion croc = (Minion)p1.HandZone.Single(c => c.Card.Id == Croc);
            Minion yeti = (Minion)p1.HandZone.Single(c => c.Card.Id == Yeti);
            Minion wisp = (Minion)p1.HandZone.Single(c => c.Card.Id == Wisp);
            PlayHand(g, p1, shaffarCard);
            Minion shaffar = p1.BoardZone.Single(m => m.Card.Id == "GDB_143");
            Check(shaffar.Card.Name == "Nexus-Prince Shaffar" && shaffar.AttackDamage == 3 && shaffar.Health == 3 &&
                shaffar[GameTag.SPELLBURST] == 1, "Shaffar is a 3/3 with Spellburst");
            Check(EnchantCount(croc, "GDB_143e") + EnchantCount(yeti, "GDB_143e") + EnchantCount(wisp, "GDB_143e") == 0,
                "no hand minion is buffed before a spell is cast");
            // Cast the first Fireball at the enemy hero: Shaffar's Spellburst fires and buffs exactly one hand minion.
            IPlayable fb1 = p1.HandZone.First(c => c.Card.Id == Fireball);
            PlayHand(g, p1, fb1, g.Player2.Hero, baseMana: 10);
            Check(g.Player2.Hero.Health == 24, "the first Fireball dealt 6");
            Check(shaffar[GameTag.SPELLBURST] == 0, "Shaffar's Spellburst keyword was spent");
            Minion[] minions = { croc, yeti, wisp };
            var buffed = minions.Where(m => HasEnchant(m, "GDB_143e")).ToArray();
            Check(buffed.Length == 1, "exactly one hand minion received Shaffar's Beacon (got " + buffed.Length + ")");
            Minion carriered = buffed[0];
            Check(EnchantCount(carriered, "GDB_143e") == 1, "the carrier holds one GDB_143e attachment");
            Check(carriered.AttackDamage == carriered.Card.ATK + 3 && carriered.Health == carriered.Card.Health + 3,
                "the carrier gained +3/+3 in hand (" + carriered.Card.ATK + "/" + carriered.Card.Health + " -> " + carriered.AttackDamage + "/" + carriered.Health + ")");
            Check(minions.Where(m => !HasEnchant(m, "GDB_143e")).All(m => m.AttackDamage == m.Card.ATK && m.Health == m.Card.Health),
                "the other hand minions are unchanged");
            // Second spell: Shaffar's Spellburst is spent, so nothing new is buffed.
            IPlayable fb2 = p1.HandZone.Last(c => c.Card.Id == Fireball);
            PlayHand(g, p1, fb2, g.Player2.Hero, baseMana: 10);
            Check(g.Player2.Hero.Health == 18 && minions.Count(m => HasEnchant(m, "GDB_143e")) == 1,
                "a second spell does not repeat the spent Spellburst");
            // Play the carrier: it arrives with +3/+3 and gains the granted Spellburst.
            PlayHand(g, p1, carriered, baseMana: 10);
            Minion carrier = (Minion)carriered;
            Check(carrier.Zone == p1.BoardZone && carrier.AttackDamage == carrier.Card.ATK + 3 && carrier.Health == carrier.Card.Health + 3,
                "the carrier enters play with +3/+3 (" + carrier.AttackDamage + "/" + carrier.Health + ")");
            Check(carrier[GameTag.SPELLBURST] == 1, "the carrier gained the Spellburst keyword on entering play");
            Minion[] others = minions.Where(m => !ReferenceEquals(m, carriered)).ToArray();
            // Cast a fresh spell: the carrier's granted Spellburst fires and buffs another hand minion.
            IPlayable fb3 = AddHand(p1, Fireball);
            PlayHand(g, p1, fb3, g.Player2.Hero, baseMana: 10);
            Check(g.Player2.Hero.Health == 12, "the third Fireball dealt 6");
            Check(carrier[GameTag.SPELLBURST] == 0, "the carrier's granted Spellburst was spent");
            var newlyBuffed = others.Where(m => HasEnchant(m, "GDB_143e") && m.Zone == p1.HandZone).ToArray();
            Check(newlyBuffed.Length == 1 && EnchantCount(newlyBuffed[0], "GDB_143e") == 1,
                "the carrier's Spellburst gave Shaffar's Beacon to another hand minion");
            Check(newlyBuffed[0].AttackDamage == newlyBuffed[0].Card.ATK + 3 && newlyBuffed[0].Health == newlyBuffed[0].Card.Health + 3,
                "the second carrier also has +3/+3 in hand (got " + newlyBuffed[0].AttackDamage + "/" + newlyBuffed[0].Health + ")");
            // A later spell does not fire again (one-shot); the carrier is still on the board.
            IPlayable fb4 = AddHand(p1, Fireball);
            PlayHand(g, p1, fb4, g.Player2.Hero, baseMana: 10);
            Check(g.Player2.Hero.Health == 6 && others.Count(m => HasEnchant(m, "GDB_143e")) == 1,
                "after the granted Spellburst fired, later spells add no further Beacon");
        }
        // (2) "unless it already has these effects": every hand minion already carrying GDB_143e means no new target.
        {
            var g = NewGame(CardClass.MAGE, CardClass.MAGE, seed: 37, p1Hand: new[] { "GDB_143", Yeti, Fireball });
            Controller p1 = g.Player1;
            IPlayable shaffarCard = p1.HandZone.Single(c => c.Card.Id == "GDB_143");
            Minion yeti = (Minion)p1.HandZone.Single(c => c.Card.Id == Yeti);
            PlayHand(g, p1, shaffarCard);
            PlayHand(g, p1, p1.HandZone.Single(c => c.Card.Id == Fireball), g.Player2.Hero, baseMana: 10);
            Check(EnchantCount(yeti, "GDB_143e") == 1 && yeti.AttackDamage == yeti.Card.ATK + 3, "the only hand minion received the Beacon");
            int atk = yeti.AttackDamage, health = yeti.Health;
            // Play Shaffar #2 with a spell: the only minion in hand already has the effect, so it is not stacked.
            PlayMinion(g, p1, "GDB_143", baseMana: 10);
            IPlayable fb2 = AddHand(p1, Fireball);
            PlayHand(g, p1, fb2, g.Player2.Hero, baseMana: 10);
            Check(EnchantCount(yeti, "GDB_143e") == 1 && yeti.AttackDamage == atk && yeti.Health == health,
                "a minion that already has these effects is not chosen again (+3/+3 not stacked)");
            Check(g.Player2.Hero.Health == 18, "the second Shaffar's Spellburst still spent its keyword");
        }
        // (3) No minion in hand: the Spellburst still resolves (spending the keyword) without effect; a single-minion
        // hand gets exactly +3/+3 (no randomness). CloneExact keeps the GDB_143e hand attachment and its stats.
        {
            var g = NewGame(CardClass.MAGE, CardClass.MAGE, seed: 37, p1Hand: new[] { "GDB_143", Fireball });
            Controller p1 = g.Player1;
            PlayHand(g, p1, p1.HandZone.Single(c => c.Card.Id == "GDB_143"));
            PlayHand(g, p1, p1.HandZone.Single(c => c.Card.Id == Fireball), g.Player2.Hero, baseMana: 10);
            Check(g.Player2.Hero.Health == 24 && p1.BoardZone.Single()[GameTag.SPELLBURST] == 0,
                "with no minion in hand the Spellburst still resolves");
            g = NewGame(CardClass.MAGE, CardClass.MAGE, seed: 37, p1Hand: new[] { "GDB_143", Croc, Fireball });
            p1 = g.Player1;
            Minion croc = (Minion)p1.HandZone.Single(c => c.Card.Id == Croc);
            PlayHand(g, p1, p1.HandZone.Single(c => c.Card.Id == "GDB_143"));
            var clone = g.CloneExact();
            Minion cloneCrocBefore = (Minion)clone.Player1.HandZone.Single(c => c.Card.Id == Croc);
            Check(cloneCrocBefore.AttackDamage == 2 && cloneCrocBefore.Health == 3 && EnchantCount(cloneCrocBefore, "GDB_143e") == 0,
                "clone before the spell has an unbuffed 2/3 Croc (got " + cloneCrocBefore.AttackDamage + "/" + cloneCrocBefore.Health +
                " ench=" + EnchantCount(cloneCrocBefore, "GDB_143e") + ")");
            PlayHand(g, p1, p1.HandZone.Single(c => c.Card.Id == Fireball), g.Player2.Hero, baseMana: 10);
            Check(EnchantCount(croc, "GDB_143e") == 1 && croc.AttackDamage == 5 && croc.Health == 6,
                "Croc is 5/6 with the Beacon (+3/+3) in hand (got " + croc.AttackDamage + "/" + croc.Health + ")");
            var cloneAfter = g.CloneExact();
            Minion cloneCroc = (Minion)cloneAfter.Player1.HandZone.Single(c => c.Card.Id == Croc);
            Check(EnchantCount(cloneCroc, "GDB_143e") == 1 && cloneCroc.AttackDamage == 5 && cloneCroc.Health == 6,
                "CloneExact keeps the Beacon attachment and +3/+3 stats on the hand minion (got " + cloneCroc.AttackDamage + "/" + cloneCroc.Health + ")");
            PlayHand(cloneAfter, cloneAfter.Player1, cloneCroc, baseMana: 10);
            Check(cloneCroc[GameTag.SPELLBURST] == 1, "the clone's carrier gains Spellburst when played");
        }
    }

    // ------------------------------------------------------------------ GDB_469 Auchenai Death-Speaker

    private static void AuchenaiDeathSpeaker()
    {
        // (1) After another friendly minion is Reborn, summon a copy of it. The Reborn minion itself is 1-Health; the
        // copy is a fresh full copy of the Reborn minion (same card + current state) summoned by the Death-Speaker.
        {
            var g = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1;
            PlayMinion(g, p1, "GDB_469", baseMana: 10);
            Minion speaker = p1.BoardZone.Single(m => m.Card.Id == "GDB_469");
            Check(speaker.Card.Name == "Auchenai Death-Speaker" && speaker.Card.IsRace(Race.DRAENEI) &&
                speaker.AttackDamage == 1 && speaker.Health == 3, "Auchenai Death-Speaker is a 1/3 Draenei");
            Minion volunteer = Place(p1, "CS2_186"); // War Golem 7/7, give it Reborn through the basic keyword tag
            volunteer[GameTag.REBORN] = 1;
            volunteer[GameTag.HAS_BEEN_REBORN] = 0;
            Check(volunteer.Card.ATK == 7 && volunteer.Card.Health == 7, "fixture: War Golem 7/7 has Reborn");
            // Kill it: it dies, its Reborn summon returns as a 1-Health copy, then the Death-Speaker summons a copy.
            Kill(g, volunteer);
            var golems = p1.BoardZone.Where(m => m.Card.Id == "CS2_186").ToArray();
            Check(golems.Length == 2, "Reborn returned one War Golem and the Death-Speaker summoned a copy (got " + golems.Length + ")");
            Check(golems.All(m => m.Controller == p1 && m.Zone == p1.BoardZone), "both War Golems are friendly and on the board");
            Check(golems.Any(m => m.Health == 1),
                "the Reborn War Golem has 1 Health (golems: " + string.Join(",", golems.Select(m => m.Health + "/" + m.BaseHealth)) + ")");
            Check(speaker.Zone == p1.BoardZone && p1.BoardZone.Count == 3, "the Death-Speaker stays on the board");
            // The copy was summoned by the listener, not Reborn again: no infinite chain, total board 2 golems + speaker.
            Check(g.HistoryFacts.Query.Reborns().Count(f => f.ControllerId == p1.Id) == 1, "exactly one Reborn event was recorded");
        }
        // (2) Without the Death-Speaker only the single Reborn summon happens; an unrelated friendly Reborn minion
        // triggers every living Death-Speaker; a friendly Death-Speaker that is itself Reborn is not "another minion".
        {
            var g = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1;
            Minion volunteer = Place(p1, "CS2_186");
            volunteer[GameTag.REBORN] = 1;
            volunteer[GameTag.HAS_BEEN_REBORN] = 0;
            Kill(g, volunteer);
            Check(p1.BoardZone.Count(m => m.Card.Id == "CS2_186") == 1, "without a Death-Speaker Reborn summons only one War Golem");
            // Two Death-Speakers: each one triggers on the other friendly Reborn minion.
            g = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE, seed: 37);
            p1 = g.Player1;
            PlayMinion(g, p1, "GDB_469", baseMana: 10);
            PlayMinion(g, p1, "GDB_469", baseMana: 10);
            Minion volunteer2 = Place(p1, "CS2_186");
            volunteer2[GameTag.REBORN] = 1;
            volunteer2[GameTag.HAS_BEEN_REBORN] = 0;
            Kill(g, volunteer2);
            Check(p1.BoardZone.Count(m => m.Card.Id == "CS2_186") == 3,
                "two Death-Speakers each summon a copy of the Reborn minion (3 War Golems total, got " +
                p1.BoardZone.Count(m => m.Card.Id == "CS2_186") + ")");
            // A speaker itself has no printed Reborn; when made to Reborn it does not trigger itself.
            g = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE, seed: 37);
            p1 = g.Player1;
            Minion solo = PlayMinion(g, p1, "GDB_469", baseMana: 10);
            solo[GameTag.REBORN] = 1;
            solo[GameTag.HAS_BEEN_REBORN] = 0;
            Kill(g, solo);
            Check(p1.BoardZone.Count(m => m.Card.Id == "GDB_469") == 1,
                "a Reborn Death-Speaker does not trigger itself ('another' friendly minion); only its own Reborn returns");
            // Non-Reborn death never triggers the listener.
            g = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE, seed: 37);
            p1 = g.Player1;
            PlayMinion(g, p1, "GDB_469", baseMana: 10);
            Minion plain = Place(p1, "CS2_186");
            Kill(g, plain);
            Check(p1.BoardZone.Count == 1 && p1.BoardZone[0].Card.Id == "GDB_469", "a death without Reborn does not summon a copy");
        }
        // (3) Reborn of an enemy minion does not trigger the friendly Death-Speaker; CloneExact keeps the listener.
        {
            var g = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            Place(p1, "GDB_469");
            Minion enemy = Place(p2, "CS2_186");
            enemy[GameTag.REBORN] = 1;
            enemy[GameTag.HAS_BEEN_REBORN] = 0;
            Kill(g, enemy);
            Check(p2.BoardZone.Count(m => m.Card.Id == "CS2_186") == 1 && p1.BoardZone.Count == 1,
                "an enemy Reborn triggers no friendly Death-Speaker copy");
            var clone = g.CloneExact();
            Controller cp = clone.Player1;
            Minion cloneSpeaker = cp.BoardZone.Single(m => m.Card.Id == "GDB_469");
            Check(cloneSpeaker.Card.Id == "GDB_469", "CloneExact keeps the Death-Speaker");
            Minion friendly = Place(cp, "CS2_186");
            friendly[GameTag.REBORN] = 1;
            friendly[GameTag.HAS_BEEN_REBORN] = 0;
            Kill(clone, friendly);
            Check(cp.BoardZone.Count(m => m.Card.Id == "CS2_186") == 2,
                "the clone's Death-Speaker also summons a copy of the clone's Reborn minion");
            Check(p1.BoardZone.Count == 1, "the original game is untouched by the clone");
        }
    }

    // ------------------------------------------------------------------ GDB_116 Eldritch Being

    private static void EldritchBeing()
    {
        // (1) Outcast: played from the left edge, shuffle the rest of the hand into the deck (no cards drawn).
        {
            var g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE, seed: 37,
                p1Hand: new[] { "GDB_116", Yeti, Croc, Fireball });
            Controller p1 = g.Player1;
            IPlayable being = p1.HandZone[0];
            Check(being.Card.Id == "GDB_116" && p1.HandZone.Count == 4, "fixture: Eldritch Being is at the left Outcast edge");
            int deckBefore = p1.DeckZone.Count;
            int gyBefore = p1.GraveyardZone.Count;
            PlayHand(g, p1, being);
            Minion body = p1.BoardZone.Single(m => m.Card.Id == "GDB_116");
            Check(body.Card.Name == "Eldritch Being" && body.AttackDamage == 1 && body.Health == 3,
                "Eldritch Being is a 1/3 minion");
            Check(p1.HandZone.Count == 0, "Outcast shuffled the whole rest of the hand into the deck");
            Check(p1.DeckZone.Count == deckBefore + 3, "three hand cards were shuffled into the deck (deck " + deckBefore + " -> " + p1.DeckZone.Count + ")");
            Check(p1.DeckZone.Select(c => c.Card.Id).OrderBy(x => x, StringComparer.Ordinal)
                .SequenceEqual(new[] { Croc, Fireball, Yeti }.OrderBy(x => x, StringComparer.Ordinal)),
                "the shuffled cards are exactly the other hand cards");
            Check(p1.GraveyardZone.Count == gyBefore, "no card was drawn or discarded by the shuffle");
            Check(body.Zone == p1.BoardZone, "the Eldritch Being itself stays in play");
        }
        // (2) Not at an Outcast edge (middle of hand): the primary effect does not shuffle; the Spellburst still works.
        {
            var g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE, seed: 37,
                p1Hand: new[] { Yeti, "GDB_116", Fireball });
            Controller p1 = g.Player1;
            IPlayable being = p1.HandZone[1];
            Check(being.ZonePosition == 1 && p1.HandZone.Count == 3, "fixture: Eldritch Being is in the middle of the hand");
            int deckBefore = p1.DeckZone.Count;
            PlayHand(g, p1, being);
            Check(p1.HandZone.Count == 2 && p1.DeckZone.Count == deckBefore && p1.HandZone.Any(c => c.Card.Id == Fireball),
                "played from the middle, the Outcast shuffle does not happen");
            Check(p1.BoardZone.Single().Card.Id == "GDB_116" && p1.BoardZone.Single()[GameTag.SPELLBURST] == 1,
                "the minion is in play with its Spellburst keyword");
            // Spellburst: a friendly spell triggers the shuffle once and spends the keyword.
            IPlayable fb = p1.HandZone.Single(c => c.Card.Id == Fireball);
            PlayHand(g, p1, fb, g.Player2.Hero, baseMana: 10);
            Check(g.Player2.Hero.Health == 24, "the Fireball resolved");
            Check(p1.HandZone.Count == 0 && p1.DeckZone.Count == deckBefore + 1 && p1.DeckZone.Any(c => c.Card.Id == Yeti),
                "the Spellburst shuffled the remaining hand card (Yeti) into the deck (hand=" +
                string.Join(",", p1.HandZone.Select(c => c.Card.Id)) + " deck=" + p1.DeckZone.Count + ")");
            Check(p1.DeckZone.Count == deckBefore + 1 && p1.DeckZone.Any(c => c.Card.Id == Yeti), "Yeti moved from hand into the deck");
            Check(p1.BoardZone.Single()[GameTag.SPELLBURST] == 0, "the Spellburst keyword was spent");
            // Second spell does not shuffle again.
            IPlayable fb2 = AddHand(p1, Fireball);
            IPlayable croc2 = AddHand(p1, Croc);
            PlayHand(g, p1, fb2, g.Player2.Hero, baseMana: 10);
            Check(p1.HandZone.Count == 1 && p1.HandZone.Single().Card.Id == Croc && p1.DeckZone.Count == deckBefore + 1,
                "a second spell does not repeat the spent Spellburst");
        }
        // (3) Outcast at the right edge also triggers; playing from the middle then casting a spell works without Outcast.
        // An empty hand shuffles nothing. CloneExact keeps the Spellburst state.
        {
            var g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE, seed: 37, p1Hand: new[] { Fireball, "GDB_116" });
            Controller p1 = g.Player1;
            IPlayable rightEdge = p1.HandZone[1];
            int deckBefore = p1.DeckZone.Count;
            PlayHand(g, p1, rightEdge);
            Check(p1.HandZone.Count == 0 && p1.DeckZone.Count == deckBefore + 1 && p1.DeckZone.Any(c => c.Card.Id == Fireball),
                "the right Outcast edge also shuffles the rest of the hand");
            // CloneExact: Spellburst minion and pending state clone; the clone's spell shuffles the clone's hand only.
            g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE, seed: 37, p1Hand: new[] { Yeti, "GDB_116", Croc });
            p1 = g.Player1;
            PlayHand(g, p1, p1.HandZone[1]); // middle: no Outcast shuffle
            var clone = g.CloneExact();
            Controller cp = clone.Player1;
            Check(cp.BoardZone.Single().Card.Id == "GDB_116" && cp.BoardZone.Single()[GameTag.SPELLBURST] == 1 &&
                cp.HandZone.Count == 2, "CloneExact keeps the Spellburst minion and the two hand cards");
            int cloneDeckBefore = cp.DeckZone.Count;
            IPlayable cloneFb = AddHand(cp, Fireball);
            PlayHand(clone, cp, cloneFb, cp.Opponent.Hero, baseMana: 10);
            Check(cp.HandZone.Count == 0 && cp.DeckZone.Count == cloneDeckBefore + 2 &&
                cp.DeckZone.Any(c => c.Card.Id == Yeti) && cp.DeckZone.Any(c => c.Card.Id == Croc),
                "the clone's Spellburst shuffled the clone's two hand cards into its deck (hand=" + cp.HandZone.Count + " deck=" + cp.DeckZone.Count + ")");
            Check(p1.HandZone.Count == 2 && p1.HandZone.Any(c => c.Card.Id == Yeti) && p1.HandZone.Any(c => c.Card.Id == Croc),
                "the original game's hand is untouched by the clone");
        }
        // (4) Empty hand: Outcast play shuffles nothing and does not draw.
        {
            var g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE, seed: 37, p1Hand: new[] { "GDB_116" });
            Controller p1 = g.Player1;
            int deckBefore = p1.DeckZone.Count;
            PlayHand(g, p1, p1.HandZone[0]);
            Check(p1.HandZone.Count == 0 && p1.DeckZone.Count == deckBefore, "an empty hand shuffles nothing");
        }
    }
}
