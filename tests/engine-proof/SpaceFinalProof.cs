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

// SPACE final (`--space-final-only`): the last twelve GDB/SC "The Great Dark Beyond" gaps on top of the integrated
// WildSpaceBatch / WildStarshipSpaces / WildSpacePackage / WildSpaceTailBatch baseline. Official data:
// facts/violet-hold-2026-09.json overlay + zhCN-258741.json + wiki.gg card notes.
//   GDB_108 Starlight Reactor (+ GDB_108e)        GDB_140 Celestial Aura (+ GDB_140e)
//   GDB_234 Spore Empress Moldara (+ GDB_234t)    GDB_118 Xor'toth, Breaker of Stars (+ GDB_118t/GDB_118t2)
//   GDB_133 Pocket Dimension                       GDB_136 Exarch Hataaru (+ GDB_136e)
//   GDB_120 The Exodar (+ GDB_100a/GDB_100b/GDB_100c Protocols)
internal static class SpaceFinalProof
{
    private const string Yeti = "CS2_182";       // 4/5 vanilla
    private const string Croc = "CS2_120";       // 2/3 vanilla
    private const string Wisp = "CS2_231";       // 1/1
    private const string Fireball = "CS2_029";   // 4-mana Fire spell, 6 damage
    private const string Frostbolt = "CS2_024";  // 2-mana Frost spell, 3 damage
    private const string ArcaneMissiles = "EX1_277"; // 1-mana Arcane spell, three 1-damage missiles
    private const string ArcaneIntellect = "CS2_023"; // 3-mana Arcane spell, draw 2
    private const string Polymorph = "CS2_022";  // 4-mana Arcane spell, transform a minion into a 1/1
    private const string Spore = "GDB_234t";
    private const string StarLeft = "GDB_118t";
    private const string StarRight = "GDB_118t2";
    private const string ProtocolArmor = "GDB_100a";
    private const string ProtocolDamage = "GDB_100b";
    private const string ProtocolPieces = "GDB_100c";

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception("space-final: " + message);
    }

    internal static void Run()
    {
        Registration();
        StarlightReactor();
        CelestialAura();
        SporeEmpressMoldara();
        XorToth();
        PocketDimension();
        ExarchHataaru();
        TheExodar();
        Console.WriteLine("PASS space-final: GDB_108/140/234/118/133/136/120 with tokens/enchantments, Arcane random-target recast "
            + "(board + launched Starship), Celestial 10/10 sole-minion aura with re-application, damage preservation and three-turn "
            + "expiry, Moldara Start of Game shuffle + stored Replicating Spores, Xor'toth end-of-hand Stars and one-time collision, "
            + "Pocket Dimension repeated Discover with repeated-offer stop, Hataaru discount/after-play repeat/one-turn expiry, "
            + "Exodar launch + three Protocols, clone/snapshot/history state");
    }

    // ------------------------------------------------------------------ fixtures

    private static Game NewGame(CardClass p1 = CardClass.MAGE, CardClass p2 = CardClass.MAGE, int seed = 37,
        string[] p1Hand = null, string[] p2Hand = null)
    {
        var config = new GameConfig
        {
            StartPlayer = 1, Player1HeroClass = p1, Player2HeroClass = p2,
            Player1Deck = Enumerable.Repeat(Cards.FromId(Yeti), 30).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId(Croc), 30).ToList(),
            Shuffle = false, SkipMulligan = true, SkipCoin = true, History = true, Logging = false,
            FormatType = FormatType.FT_WILD, PoolFormat = GenerationFormat.Wild, RandomSeed = seed,
            Player1StartingHand = new[] { Yeti }, Player2StartingHand = new[] { Croc },
        };
        var game = new Game(config);
        game.StartGame();
        foreach (var player in new[] { game.Player1, game.Player2 })
        {
            foreach (var card in player.HandZone.ToArray()) player.SetasideZone.Add(player.HandZone.Remove(card));
            foreach (var card in player.DeckZone.ToArray()) player.DeckZone.Remove(card);
            player.BaseMana = 10;
            player.UsedMana = 0;
            player.TemporaryMana = 0;
        }
        foreach (string id in p1Hand ?? Array.Empty<string>()) AddHand(game.Player1, id);
        foreach (string id in p2Hand ?? Array.Empty<string>()) AddHand(game.Player2, id);
        return game;
    }

    private static IPlayable AddHand(Controller player, string id)
    {
        var entity = Entity.FromCard(player, Cards.FromId(id));
        player.HandZone.Add(entity);
        return entity;
    }

    private static Minion Place(Controller player, string id, int position = -1)
    {
        var minion = (Minion)Entity.FromCard(player, Cards.FromId(id), new EntityData { [GameTag.ZONE] = (int)Zone.PLAY });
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

    private static void RestartTurn(Game game)
    {
        for (int i = 0; i < 4 && game.CurrentPlayer != game.Player1; i++) End(game);
    }

    private static PlayCardTask FindPlay(Game game, Controller player, IPlayable card, ICharacter target = null, int chooseOne = 0)
    {
        return player.Options().OfType<PlayCardTask>().FirstOrDefault(t =>
            ReferenceEquals(t.Source, card) && (chooseOne == 0 ? t.ChooseOne <= 0 : t.ChooseOne == chooseOne) &&
            (target == null ? t.ActionTarget == null : t.ActionTarget?.Id == target.Id));
    }

    private static IPlayable PlayAny(Game game, Controller player, string id, ICharacter target = null, int baseMana = 10,
        int used = 0, int chooseOne = 0)
    {
        var card = AddHand(player, id);
        SetMana(player, baseMana, used);
        var task = FindPlay(game, player, card, target, chooseOne);
        if (task == null && chooseOne != 0)
            task = new PlayCardTask(player, card, target, -1, chooseOne);
        Check(task != null, "legal play option for " + id + " [turn=" + game.CurrentPlayer.Id + "/" + player.Id + " state=" + game.State
            + " mana=" + player.RemainingMana + " hand=" + player.HandZone.Count + " board=" + player.BoardZone.Count
            + " inHand=" + (card.Zone == player.HandZone) + " options=" + string.Join(" | ", player.Options().OfType<PlayCardTask>().Select(t => t.FullPrint())) + "]");
        Check(game.Process(task), "play accepted for " + id);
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

    private static int EnchantCount(IPlayable entity, string cardId) =>
        entity.AppliedEnchantments?.Count(e => e.Card.Id == cardId) ?? 0;

    private static bool HasEnchant(IPlayable entity, string cardId) => EnchantCount(entity, cardId) > 0;

    private static bool NotStandard(Card card) =>
        !StandardSets.CollectibleIds.Contains(card.Id) && !OfflinePoolPolicy.Load().IsStandard(card) &&
        !Cards.StandardSets.Contains(card.Set) && !Cards.IsFormatLegal(card, FormatType.FT_STANDARD);

    // ------------------------------------------------------------------ registration / admission (official data)

    private static void Registration()
    {
        var collectibles = new (string Id, int Dbf, CardType Type, int Cost, int Atk, int Health, CardClass Class, Rarity Rarity, string Name)[]
        {
            ("GDB_108", 110233, CardType.MINION, 3, 3, 3, CardClass.DRUID, Rarity.RARE, "Starlight Reactor"),
            ("GDB_140", 111651, CardType.SPELL, 6, 0, 0, CardClass.PALADIN, Rarity.EPIC, "Celestial Aura"),
            ("GDB_234", 110921, CardType.MINION, 6, 6, 7, CardClass.WARRIOR, Rarity.LEGENDARY, "Spore Empress Moldara"),
            ("GDB_118", 110923, CardType.MINION, 5, 5, 5, CardClass.DEMONHUNTER, Rarity.LEGENDARY, "Xor'toth, Breaker of Stars"),
            ("GDB_133", 111344, CardType.SPELL, 4, 0, 0, CardClass.MAGE, Rarity.EPIC, "Pocket Dimension"),
            ("GDB_136", 111893, CardType.MINION, 5, 5, 5, CardClass.MAGE, Rarity.LEGENDARY, "Exarch Hataaru"),
            ("GDB_120", 110326, CardType.MINION, 7, 6, 8, CardClass.NEUTRAL, Rarity.LEGENDARY, "The Exodar"),
        };
        foreach (var row in collectibles)
        {
            Card card = Cards.FromId(row.Id);
            Check(card != null && card.Implemented && EffectModules.ByDbfId.ContainsKey(row.Dbf), row.Id + " implemented and registered at dbf " + row.Dbf);
            Check(card.Name == row.Name, row.Id + " official English name " + row.Name + " (got " + card.Name + ")");
            Check(card.Type == row.Type && card.Cost == row.Cost && card.ATK == row.Atk && card.Health == row.Health &&
                card.Class == row.Class && card.Rarity == row.Rarity && card.Collectible && (int)card.Set == 1935, row.Id + " printed row");
            Check(card.ExcludeFromLegacyRandomPools, row.Id + " kept out of the frozen legacy random pools");
            Check(WildCatalog.IsPrinting(card) && WildCatalog.IsConstructed(row.Id) && Cards.IsFormatLegal(card, FormatType.FT_WILD) &&
                NotStandard(card), row.Id + " is Wild constructed-legal, admitted and not Standard-legal");
            Check(card[GameTag.ELITE] == 0 || card.Rarity == Rarity.LEGENDARY, row.Id + " elite/legendary consistency");
        }

        var tokens = new (string Id, int Dbf, CardType Type)[]
        {
            ("GDB_108e", 110234, CardType.ENCHANTMENT), ("GDB_140e", 117898, CardType.ENCHANTMENT),
            ("GDB_234t", 111919, CardType.SPELL), ("GDB_118t", 110924, CardType.SPELL),
            ("GDB_118t2", 114260, CardType.SPELL), ("GDB_136e", 114355, CardType.ENCHANTMENT),
            ("GDB_100a", 110105, CardType.SPELL), ("GDB_100b", 110106, CardType.SPELL),
            ("GDB_100c", 110107, CardType.SPELL),
        };
        foreach (var (id, dbf, type) in tokens)
        {
            Card token = Cards.FromId(id);
            Check(token != null && token.Implemented && EffectModules.ByDbfId.ContainsKey(dbf) && !token.Collectible &&
                token.Type == type && (int)token.Set == 1935 && NotStandard(token) && !WildCatalog.IsConstructed(id),
                id + " token/enchantment registration");
        }

        // Official rows for tokens/enchantments (printed names, classes, texts and keywords from facts + zhCN).
        Check(Cards.FromId("GDB_108").Name == "Starlight Reactor" && StarshipRules.IsStarshipPiece(Cards.FromId("GDB_108"))
            && Cards.FromId("GDB_108")[GameTag.TRIGGER_VISUAL] == 1, "GDB_108 Starship Piece body");
        Check(Cards.FromId("GDB_108e").Name == "Starlight Reactor" && Cards.FromId("GDB_108e").Class == CardClass.DRUID,
            "GDB_108e actor row");
        Check(Cards.FromId("GDB_140e").Name == "Celestial" && Cards.FromId("GDB_140e").Class == CardClass.NEUTRAL
            && Cards.FromId("GDB_140e").Text == "Celestial Aura is making this a 10/10.", "GDB_140e Celestial row");
        Check(Cards.FromId("GDB_140")[GameTag.SPELL_SCHOOL] == 5 && Cards.FromId("GDB_140")[GameTag.QUEST_PROGRESS_TOTAL] == 3
            && Cards.FromId("GDB_140")[(GameTag)2311] == 1 && Cards.FromId("GDB_140")[(GameTag)3429] == 1, "GDB_140 three-turn Holy Aura row");
        Check(Cards.FromId("GDB_234t").Name == "Replicating Spore" && Cards.FromId("GDB_234t").Class == CardClass.WARRIOR
            && Cards.FromId("GDB_234t").Cost == 5 && Cards.FromId("GDB_234t").Type == CardType.SPELL
            && Cards.FromId("GDB_234t").Text == "Summon a random 5-Cost minion. Your future Replicating Spores summon it as well.",
            "GDB_234t Replicating Spore token row");
        Check(Cards.FromId("GDB_234").Name == "Spore Empress Moldara" && Cards.FromId("GDB_234")[GameTag.BATTLECRY] == 1
            && StartOfGameRules.HasEffect(Cards.FromId("GDB_234")), "GDB_234 Start of Game + Battlecry");
        Check(Cards.FromId(StarLeft).Name == "Star of Origination" && Cards.FromId(StarRight).Name == "Star of Conclusion"
            && Cards.FromId(StarLeft).Cost == 0 && Cards.FromId(StarRight).Cost == 0
            && Cards.FromId(StarLeft)[GameTag.HIDE_COST] == 1 && Cards.FromId(StarRight)[GameTag.HIDE_COST] == 1
            && Cards.FromId(StarLeft).Text == "Once this is next to Star of Conclusion, deal $5 damage to all enemies."
            && Cards.FromId(StarRight).Text == "Once this is next to Star of Origination, deal $5 damage to all enemies.",
            "GDB_118t/GDB_118t2 hand Star tokens");
        Check(Cards.FromId("GDB_118").Name == "Xor'toth, Breaker of Stars" && Cards.FromId("GDB_118").IsRace(Race.DEMON)
            && Cards.FromId("GDB_118")[GameTag.BATTLECRY] == 1, "GDB_118 Demon Battlecry body");
        Check(Cards.FromId("GDB_133").Name == "Pocket Dimension" && Cards.FromId("GDB_133")[GameTag.DISCOVER] == 1
            && Cards.FromId("GDB_133")[GameTag.SPELL_SCHOOL] == 1 && Cards.FromId("GDB_133").Class == CardClass.MAGE,
            "GDB_133 Arcane Discover spell");
        Check(Cards.FromId("GDB_136").Name == "Exarch Hataaru" && Cards.FromId("GDB_136").IsRace(Race.DRAENEI)
            && Cards.FromId("GDB_136")[GameTag.DISCOVER] == 1 && Cards.FromId("GDB_136")[GameTag.BATTLECRY] == 1,
            "GDB_136 Draenei Discover Battlecry");
        Check(Cards.FromId("GDB_136e").Name == "Exarch Hataaru" && Cards.FromId("GDB_136e").Class == CardClass.MAGE
            && Cards.FromId("GDB_136e")[GameTag.TAG_ONE_TURN_EFFECT] == 1
            && Cards.FromId("GDB_136e").Text.Trim() == "If played this turn, <b>Discover</b> another spell.",
            "GDB_136e one-turn actor row");
        Check(Cards.FromId("GDB_120").Name == "The Exodar" && Cards.FromId("GDB_120")[GameTag.BATTLECRY] == 1
            && !StarshipRules.IsStarshipPiece(Cards.FromId("GDB_120")), "GDB_120 Exodar Battlecry body");
        Check(Cards.FromId(ProtocolArmor).Name == "Emergency Repairs" && Cards.FromId(ProtocolDamage).Name == "Offensive Formation"
            && Cards.FromId(ProtocolPieces).Name == "Crew Transport" && Cards.FromId(ProtocolArmor).Class == CardClass.NEUTRAL
            && Cards.FromId(ProtocolDamage).Class == CardClass.NEUTRAL && Cards.FromId(ProtocolPieces).Class == CardClass.NEUTRAL
            && Cards.FromId(ProtocolArmor)[GameTag.HIDE_COST] == 1 && Cards.FromId(ProtocolDamage)[GameTag.HIDE_COST] == 1
            && Cards.FromId(ProtocolPieces)[GameTag.HIDE_COST] == 1, "GDB_100a/b/c Protocol choice rows");
    }

    // ------------------------------------------------------------------ GDB_108 Starlight Reactor

    private static void StarlightReactor()
    {
        // (1) On-board piece: an Arcane spell is cast and then recast once at random targets. Arcane Missiles with an empty
        // enemy board: 3 + 3 = 6 damage to the enemy hero; the paid cast costs 1 mana and the recast is free.
        {
            var g = NewGame(CardClass.MAGE, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            var reactor = Place(p1, "GDB_108");
            Check(reactor.Card.Name == "Starlight Reactor" && reactor.AttackDamage == 3 && reactor.Health == 3
                && StarshipRules.IsStarshipPiece(reactor.Card), "Starlight Reactor is a 3/3 Starship Piece");
            var missiles = AddHand(p1, ArcaneMissiles);
            PlayHand(g, p1, missiles);
            Check(p1.UsedMana == 1, "Arcane Missiles costs 1 mana (the recast is free)");
            Check(p2.Hero.Health == 24, "an Arcane spell is recast once: 3 + 3 missiles hit the enemy hero (30 -> " + p2.Hero.Health + ")");
            Check(p1.BoardZone.Count == 1 && p1.BoardZone[0].Card.Id == "GDB_108", "the Reactor stays on the board");
            Check(p1.HandZone.Count == 0, "the recast creates no card in hand");
        }
        // (2) Two Reactors: every copy recasts the Arcane spell once (3 casts x 3 missiles = 9 damage).
        {
            var g = NewGame(CardClass.MAGE, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            Place(p1, "GDB_108");
            Place(p1, "GDB_108");
            PlayHand(g, p1, AddHand(p1, ArcaneMissiles));
            Check(p2.Hero.Health == 21, "two Starlight Reactors recast the Arcane spell twice (9 damage; hero " + p2.Hero.Health + ")");
        }
        // (3) A non-Arcane spell is not recast: Fireball deals exactly 6 to the enemy hero.
        {
            var g = NewGame(CardClass.MAGE, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            Place(p1, "GDB_108");
            PlayHand(g, p1, AddHand(p1, Fireball), p2.Hero);
            Check(p2.Hero.Health == 24, "a Fire spell is not recast by Starlight Reactor");
        }
        // (4) Arcane Intellect: the cast draws 2 and the recast draws 2 more (4 cards drawn from a 10-card deck).
        {
            var g = NewGame(CardClass.MAGE, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1;
            for (int i = 0; i < 10; i++)
            {
                var card = Entity.FromCard(p1, Cards.FromId(Yeti));
                p1.DeckZone.Add(card);
            }
            Place(p1, "GDB_108");
            PlayHand(g, p1, AddHand(p1, ArcaneIntellect));
            Check(p1.UsedMana == 3 && p1.HandZone.Count == 4 && p1.DeckZone.Count == 6,
                "Arcane Intellect is recast: 2 + 2 cards drawn (hand " + p1.HandZone.Count + ", deck " + p1.DeckZone.Count + ")");
        }
        // (5) Targeted Arcane spell recast with a random legal target: Polymorph an enemy Yeti (4/5 -> 1/1 Sheep); the
        // recast picks a random legal minion target (the only minion is the Sheep, so it is transformed again/kept 1/1)
        // and the enemy board still holds exactly one 1/1 Sheep while the Fireball-worthy body is gone.
        {
            var g = NewGame(CardClass.MAGE, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            Place(p1, "GDB_108");
            var yeti = Place(p2, Yeti);
            PlayHand(g, p1, AddHand(p1, Polymorph), yeti);
            Check(p2.BoardZone.Count == 1 && p2.BoardZone[0].AttackDamage == 1 && p2.BoardZone[0].Health == 1
                && p2.BoardZone[0].Card.Id != Yeti, "Polymorph is recast at a random legal target: one 1/1 Sheep remains");
            Check(p1.UsedMana == 4, "the recast cost no additional mana");
        }
        // (6) Launched Starship inherits the printed GDB_108e actor once per ledger copy: a 3/3 Reactor dies, the waiting
        // Permanent is launched, the launched ship carries GDB_108e and recasts the next Arcane spell (3 + 3 = 6 damage),
        // and two copies in the ledger carry two actors (9 damage).
        {
            var g = NewGame(CardClass.MAGE, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            var piece = Place(p1, "GDB_108");
            Kill(g, piece);
            var waiting = StarshipRules.WaitingStarship(p1);
            Check(waiting != null && StarshipRules.IsBuilding(p1) && StarshipRules.IsPermanent(waiting), "dead Reactor summons the waiting Starship Permanent");
            SetMana(p1, 10);
            Check(StarshipRules.Launch(p1, waiting), "the waiting Starship launches legally");
            Minion ship = StarshipRules.WaitingStarship(p1) == null ? p1.BoardZone.FirstOrDefault(m => StarshipRules.IsLaunchedStarship(m)) : null;
            Check(ship != null && ReferenceEquals(ship, waiting) && ship.AttackDamage == 3 && ship.Health == 3, "launched ship is the 3/3 Reactor Starship");
            Check(EnchantCount(ship, "GDB_108e") == 1, "launched ship carries GDB_108e once for the one Reactor in its ledger");
            PlayHand(g, p1, AddHand(p1, ArcaneMissiles), baseMana: 10);
            Check(p2.Hero.Health == 24, "the launched Starship's inherited Starlight Reactor recasts the Arcane spell (30 -> " + p2.Hero.Health + ")");
            // CloneExact/snapshot keep the inherited actor: cast in the clone as well.
            foreach (var (label, copy) in new[] { ("CloneExact", g.CloneExact()), ("snapshot", Game.LoadSnapshot(g.SaveSnapshot())) })
            {
                var cp = copy.Player1;
                var cship = cp.BoardZone.FirstOrDefault(m => StarshipRules.IsLaunchedStarship(m));
                Check(cship != null && EnchantCount(cship, "GDB_108e") == 1, label + ": launched ship keeps GDB_108e");
                int before = copy.Player2.Hero.Health;
                PlayHand(copy, cp, AddHand(cp, ArcaneMissiles), baseMana: 10);
                Check(copy.Player2.Hero.Health == before - 6, label + ": inherited Reactor recasts in the copy ("
                    + before + " -> " + copy.Player2.Hero.Health + ")");
            }
        }
        {
            var g = NewGame(CardClass.MAGE, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            Kill(g, Place(p1, "GDB_108"));
            Kill(g, Place(p1, "GDB_108"));
            var waiting = StarshipRules.WaitingStarship(p1);
            Check(waiting != null && waiting.AttackDamage == 6 && waiting.Health == 6, "two dead Reactors build a 6/6 waiting Starship");
            SetMana(p1, 10);
            Check(StarshipRules.Launch(p1, waiting), "6/6 Starship launches");
            Check(EnchantCount(waiting, "GDB_108e") == 2, "two Reactor ledger copies attach two GDB_108e actors");
            PlayHand(g, p1, AddHand(p1, ArcaneMissiles), baseMana: 10);
            Check(p2.Hero.Health == 21, "two inherited actors recast the Arcane spell twice (9 damage; hero " + p2.Hero.Health + ")");
        }
    }

    // ------------------------------------------------------------------ GDB_140 Celestial Aura

    private static void CelestialAura()
    {
        var g = NewGame(CardClass.PALADIN, CardClass.MAGE, seed: 37);
        Controller p1 = g.Player1, p2 = g.Player2;
        var yeti = Place(p1, Yeti); // 4/5 sole minion
        PlayAny(g, p1, "GDB_140");
        g.DeathProcessingAndAuraUpdate();
        var actor = p1.SecretZone.Auras.SingleOrDefault(a => a.Card.Id == "GDB_140");
        Check(actor != null && AuraSpellRules.IsActive(actor) && actor.Zone == p1.SecretZone, "Celestial Aura installs as an active timed Aura");
        Check(actor[GameTag.TAG_SCRIPT_DATA_NUM_1] == 3 && AuraSpellRules.Remaining(actor) == 3, "displayed duration starts at 3");
        Check(p1.UsedMana == 6, "Celestial Aura costs 6 mana");
        Check(yeti.AttackDamage == 10 && yeti.Health == 10 && EnchantCount(yeti, "GDB_140e") == 1,
            "the sole friendly minion becomes 10/10 with GDB_140e (4/5 -> " + yeti.AttackDamage + "/" + yeti.Health + ")");

        // Damage is preserved inside the 10/10 stats and is NOT refreshed while the minion stays the only one.
        int dealt = yeti.TakeDamage(p2.Hero, 2);
        g.DeathProcessingAndAuraUpdate();
        Check(dealt == 2 && yeti.AttackDamage == 10 && yeti.Health == 8 && EnchantCount(yeti, "GDB_140e") == 1,
            "damage taken stays in the modified stats: 10/10 -> 10/8, not refreshed (" + yeti.AttackDamage + "/" + yeti.Health + ")");
        g.AuraUpdate();
        Check(yeti.AttackDamage == 10 && yeti.Health == 8, "an aura update while still the only minion does not re-set the stats");

        // A second minion removes the adjustment from the first; killing it re-applies 10/10 (damage kept: 10/8).
        var wisp = Place(p1, Wisp);
        Check(wisp.AttackDamage == 1 && wisp.Health == 1 && !HasEnchant(wisp, "GDB_140e"), "a second minion does not get GDB_140e");
        Check(yeti.AttackDamage == 4 && yeti.Health == 3 && !HasEnchant(yeti, "GDB_140e"),
            "with two minions the first reverts to its printed 4/5 plus 2 damage (4/3; got " + yeti.AttackDamage + "/" + yeti.Health + ")");
        Kill(g, wisp);
        g.DeathProcessingAndAuraUpdate();
        Check(yeti.AttackDamage == 10 && yeti.Health == 8 && EnchantCount(yeti, "GDB_140e") == 1,
            "dropping back to exactly one minion re-applies 10/10 with the 2 damage kept (10/8; got " + yeti.AttackDamage + "/" + yeti.Health + ")");

        // Three owner turns: the first two owner-turn ends keep the Aura, the third expires it and removes GDB_140e.
        End(g); // P1 end: tick 1
        Check(AuraSpellRules.IsActive(actor) && AuraSpellRules.Remaining(actor) == 2 && actor[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2
            && yeti.AttackDamage == 10 && yeti.Health == 8, "after the first owner turn end the Aura lasts 2 more turns and still applies");
        End(g); // P2 end: no tick
        Check(AuraSpellRules.Remaining(actor) == 2 && yeti.AttackDamage == 10, "the enemy turn end does not consume the clock");
        End(g); // P1 end: tick 2
        Check(AuraSpellRules.IsActive(actor) && AuraSpellRules.Remaining(actor) == 1 && yeti.AttackDamage == 10 && yeti.Health == 8,
            "after two owner turns the Aura still applies");
        End(g); // P2 end
        var branches = new List<(string Label, Game Copy)>
        {
            ("original", g), ("CloneExact", g.CloneExact(true)), ("snapshot", Game.LoadSnapshot(g.SaveSnapshot()))
        };
        foreach (var (label, copy) in branches)
        {
            var cp = copy.Player1;
            var cactor = cp.SecretZone.Auras.SingleOrDefault(a => a.Card.Id == "GDB_140");
            Check(cactor != null && AuraSpellRules.Remaining(cactor) == 1, label + ": clone/snapshot keeps the timed Aura at 1 remaining");
            var sole = cp.BoardZone.SingleOrDefault();
            Check(sole != null && sole.AttackDamage == 10 && sole.Health == 8 && EnchantCount(sole, "GDB_140e") == 1,
                label + ": cloned Aura still makes the sole minion 10/8 with 2 damage");
            End(copy); // owner's third turn end: expires
            copy.AuraUpdate();
            Check(!cp.SecretZone.Auras.Any() && cactor.Zone == cp.GraveyardZone, label + ": the Aura expires at the third owner turn end");
            Check(sole.AttackDamage == 4 && sole.Health == 3 && !HasEnchant(sole, "GDB_140e"),
                label + ": expiry removes GDB_140e and restores the damaged 4/3 body (" + sole.AttackDamage + "/" + sole.Health + ")");
            End(copy); End(copy);
            Check(!cp.SecretZone.Auras.Any() && sole.AttackDamage == 4 && sole.Health == 3, label + ": no Aura returns on later turns");
        }

        // Cast with no friendly minion, then summon one: the Aura applies to the first minion to arrive.
        {
            var solo = NewGame(CardClass.PALADIN, CardClass.MAGE, seed: 37);
            Controller pal = solo.Player1;
            PlayAny(solo, pal, "GDB_140");
            Check(!pal.BoardZone.Any() && pal.SecretZone.Auras.Count == 1, "no minion in play: the Aura waits active");
            var croc = Place(pal, Croc);
            Check(croc.AttackDamage == 10 && croc.Health == 10 && HasEnchant(croc, "GDB_140e"), "the first minion summoned afterwards becomes 10/10");
            var yeti2 = Place(pal, Yeti);
            Check(croc.AttackDamage == 2 && croc.Health == 3 && !HasEnchant(croc, "GDB_140e") && yeti2.AttackDamage == 4,
                "a second minion removes the adjustment from the first");
        }
    }

    // ------------------------------------------------------------------ GDB_234 Spore Empress Moldara

    private static void SporeEmpressMoldara()
    {
        var config = new GameConfig
        {
            StartPlayer = 1, Player1HeroClass = CardClass.WARRIOR, Player2HeroClass = CardClass.MAGE,
            Player1Deck = Enumerable.Repeat(Cards.FromId(Yeti), 29).Prepend(Cards.FromId("GDB_234")).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId(Croc), 30).ToList(),
            Shuffle = false, SkipMulligan = true, SkipCoin = true, History = true, Logging = false,
            FormatType = FormatType.FT_WILD, PoolFormat = GenerationFormat.Wild, RandomSeed = 37,
        };
        var g = new Game(config);
        g.StartGame();
        Controller p1 = g.Player1;
        Minion[] Summoned() => p1.BoardZone.Where(m => m.Card.Id != "GDB_234").ToArray();
        Check(p1.DeckZone.Any(c => c.Card.Id == "GDB_234") || p1.HandZone.Any(c => c.Card.Id == "GDB_234"), "fixture: Moldara is in the starting deck");
        var spores = p1.DeckZone.Concat(p1.HandZone).Where(c => c.Card.Id == Spore).ToArray();
        Check(spores.Length == 7 && spores.All(s => s.Zone == p1.DeckZone), "Start of Game shuffles exactly 7 Replicating Spores into the deck (found " + spores.Length + ")");
        Check(spores.All(s => s.Card.Type == CardType.SPELL && s.Card.Cost == 5 && s.Card.Class == CardClass.WARRIOR && !s.Card.Collectible),
            "the shuffled cards are the printed 5-mana Warrior Replicating Spore tokens");
        Check(spores.All(s => s[GameTag.DISPLAYED_CREATOR] != 0 && s[GameTag.CREATOR] == s[GameTag.DISPLAYED_CREATOR]),
            "each shuffled Spore is credited to the start-of-game Moldara source");
        Check(SpaceFinalRules.MoldaraStored(p1).Length == 0, "no Spore minion is stored before any Spore is cast");
        foreach (var c in p1.DeckZone.Concat(p1.HandZone).Where(c => c.Card.Id != "GDB_234" && c.Card.Id != Spore).ToArray())
        {
            // keep opening-hand cards out of the way so the hand is deterministic for the Battlecry checks
            if (c.Zone == p1.HandZone) { p1.HandZone.Remove(c); p1.SetasideZone.Add(c); }
        }
        SetMana(p1, 10);
        PlayAny(g, p1, "GDB_234");
        Check(Summoned().Length == 1, "Battlecry casts one Replicating Spore: one 5-Cost minion is summoned");
        Minion first = Summoned()[0];
        Check(first.Card.Type == CardType.MINION && first.Card.Cost == 5, "the summoned minion is a 5-Cost minion (" + first.Card.Id + ", cost " + first.Card.Cost + ")");
        Check(first.Controller == p1 && first.Health > 0, "the minion belongs to the Spore's controller");
        var stored1 = SpaceFinalRules.MoldaraStored(p1);
        Check(stored1.Length == 1 && stored1[0].IsSameCardAs(first.Card), "the first summoned 5-Cost minion is stored for future Spores");
        Check(p1.DeckZone.Count(c => c.Card.Id == Spore) == 7, "the Battlecry cast does not consume a Spore from the deck (still 7)");
        // Clear the board between casts so the board limit does not hide the stored-minion replay (the stored list is
        // independent of the minions still in play).
        foreach (var m in p1.BoardZone.ToArray()) Kill(g, m);

        // Second Spore (a second Moldara copy): summons the stored minion again, then one new random 5-Cost minion.
        SetMana(p1, 10);
        PlayAny(g, p1, "GDB_234");
        Check(Summoned().Length == 2, "second Spore cast summons two minions");
        Check(Summoned()[0].Card.IsSameCardAs(stored1[0]) && Summoned()[1].Card.Type == CardType.MINION
            && Summoned()[1].Card.Cost == 5, "second cast: stored minion first, then a new 5-Cost minion");
        var stored2 = SpaceFinalRules.MoldaraStored(p1);
        Check(stored2.Length == 2 && stored2[0].IsSameCardAs(stored1[0]) && stored2[1].IsSameCardAs(Summoned()[1].Card),
            "the stored list grows with the new minion and keeps the old one");

        foreach (var m in p1.BoardZone.ToArray()) Kill(g, m);
        // Third Spore: play the printed 5-mana token itself from hand. All earlier stored minions are summoned in order
        // plus a new one; the cast costs 5 mana.
        var spore = AddHand(p1, Spore);
        SetMana(p1, 10);
        var sporeTask = FindPlay(g, p1, spore);
        Check(sporeTask != null && g.Process(sporeTask), "printed Replicating Spore is playable for 5 mana");
        Check(p1.UsedMana == 5, "Replicating Spore costs its printed 5 mana");
        Check(Summoned().Length == 3, "third Spore cast summons three minions");
        Check(Summoned()[0].Card.IsSameCardAs(stored2[0]) && Summoned()[1].Card.IsSameCardAs(stored2[1])
            && Summoned()[2].Card.Type == CardType.MINION && Summoned()[2].Card.Cost == 5,
            "third cast: both stored minions in order, then one new random 5-Cost minion");
        var stored3 = SpaceFinalRules.MoldaraStored(p1);
        Check(stored3.Length == 3 && stored3[2].IsSameCardAs(Summoned()[2].Card), "the third cast stores its new minion");

        // CloneExact/snapshot keep the stored list: another Spore in the clone repeats the three stored minions in order.
        foreach (var (label, copy) in new[] { ("CloneExact", g.CloneExact()), ("snapshot", Game.LoadSnapshot(g.SaveSnapshot())) })
        {
            var cp = copy.Player1;
            var cstored = SpaceFinalRules.MoldaraStored(cp);
            Check(cstored.Length == 3 && cstored.Select(c => c.Id).SequenceEqual(stored3.Select(c => c.Id)), label + ": stored minions survive");
            Check(cp.BoardZone.Count == 3, label + ": the three summoned minions survive the copy");
            var cspore = AddHand(cp, Spore);
            PlayHand(copy, cp, cspore, baseMana: 10);
            Minion[] csummoned = cp.BoardZone.Where(m => m.Card.Id != "GDB_234").ToArray();
            Check(csummoned.Length == 7 && csummoned.Skip(3).Take(3).Select(m => m.Card.Id).SequenceEqual(stored3.Select(c => c.Id)),
                label + ": the next Spore repeats the three stored minions in order");
            Check(csummoned[6].Card.Cost == 5 && SpaceFinalRules.MoldaraStored(cp).Length == 4, label + ": and stores one new 5-Cost minion");
        }
    }

    // ------------------------------------------------------------------ GDB_118 Xor'toth, Breaker of Stars

    private static void XorToth()
    {
        // (1) Non-adjacent at first: two hand cards sit between the Stars. Playing one keeps them apart; playing the last
        // one makes them collide once: 5 damage to all enemies (hero 30 -> 25, enemy 2/3 Croc dies) and both Stars vanish.
        {
            var g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            var croc = AddHand(p1, Croc);
            var yeti = AddHand(p1, Yeti);
            var enemyCroc = Place(p2, Croc);
            PlayAny(g, p1, "GDB_118");
            Check(p1.BoardZone.Single().Card.Id == "GDB_118" && p1.BoardZone.Single().AttackDamage == 5 && p1.BoardZone.Single().Health == 5,
                "Xor'toth is a 5-mana 5/5 Demon");
            Check(p1.HandZone.Count == 4 && p1.HandZone[0].Card.Id == StarLeft && p1.HandZone[1].Card.Id == Croc
                && p1.HandZone[2].Card.Id == Yeti && p1.HandZone[3].Card.Id == StarRight,
                "Battlecry adds Star of Origination to the left end and Star of Conclusion to the right end");
            Check(p2.Hero.Health == 30 && enemyCroc.Health == 3, "no collision while two cards sit between the Stars");
            var leftStar = p1.HandZone[0];
            var rightStar = p1.HandZone[3];
            Check(!p1.Options().OfType<PlayCardTask>().Any(t => t.Source == leftStar || t.Source == rightStar),
                "the Stars cannot be played by themselves");
            PlayHand(g, p1, croc);
            Check(p2.Hero.Health == 30 && p1.HandZone.Count == 3 && p1.HandZone[0].Card.Id == StarLeft && p1.HandZone[2].Card.Id == StarRight,
                "after playing the first middle card the Stars are still separated and no damage was dealt");
            PlayHand(g, p1, yeti);
            Check(p2.Hero.Health == 25, "collision deals 5 damage to the enemy hero (30 -> " + p2.Hero.Health + ")");
            Check(!p2.BoardZone.Any() && enemyCroc.IsDead, "collision deals 5 damage to enemy minions (2/3 Croc dies)");
            Check(p1.HandZone.Count == 0 && !p1.HandZone.Any(c => c.Card.Id == StarLeft || c.Card.Id == StarRight),
                "the two colliding Stars are consumed");
            Check(p1.GraveyardZone.Count(c => c.Card.Id == StarLeft) == 1 && p1.GraveyardZone.Count(c => c.Card.Id == StarRight) == 1,
                "both Stars went to the graveyard");
            Check(p1.BoardZone.Count == 3 && p1.BoardZone.Any(m => m.Card.Id == "GDB_118")
                && p1.BoardZone.Any(m => m.Card.Id == Croc) && p1.BoardZone.Any(m => m.Card.Id == Yeti),
                "the played middle cards resolve normally (Xor'toth, Croc and Yeti are in play)");
            // Once only: another play does not deal the damage again.
            PlayHand(g, p1, AddHand(p1, Wisp));
            Check(p2.Hero.Health == 25, "the collision damage is dealt only once");
        }
        // (2) Empty hand: the two Stars are adjacent the moment the second one is added and collide immediately.
        {
            var g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            PlayAny(g, p1, "GDB_118");
            Check(p2.Hero.Health == 25 && p1.HandZone.Count == 0, "with no other cards in hand the Stars collide immediately (hero 30 -> 25)");
            Check(p1.GraveyardZone.Count(c => c.Card.Id == StarLeft || c.Card.Id == StarRight) == 2, "both Stars are consumed immediately");
        }
        // (3) One Star discarded: the other is stuck in hand (unplayable) and no collision damage ever happens.
        {
            var g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            var croc = AddHand(p1, Croc);
            PlayAny(g, p1, "GDB_118");
            Check(p1.HandZone.Count == 3 && p1.HandZone[0].Card.Id == StarLeft && p1.HandZone[2].Card.Id == StarRight,
                "one middle card keeps the Stars apart");
            var leftStar = p1.HandZone[0];
            p1.HandZone.Remove(leftStar);
            p1.GraveyardZone.Add(leftStar);
            Check(p1.HandZone.Count == 2 && p1.HandZone[0].Card.Id == Croc && p1.HandZone[1].Card.Id == StarRight,
                "discarding one Star leaves the other alone in hand");
            PlayHand(g, p1, croc);
            Check(p2.Hero.Health == 30 && p1.HandZone.Single().Card.Id == StarRight, "with one Star gone no collision happens; the other is stuck in hand");
            Check(!p1.Options().OfType<PlayCardTask>().Any(t => t.Source == p1.HandZone[0]), "the remaining Star is still unplayable");
        }
        // (4) CloneExact/snapshot while both Stars wait between middle cards: the copy collides on the same play.
        {
            var g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            var croc = AddHand(p1, Croc);
            PlayAny(g, p1, "GDB_118");
            foreach (var (label, copy) in new[] { ("CloneExact", g.CloneExact()), ("snapshot", Game.LoadSnapshot(g.SaveSnapshot())) })
            {
                var cp = copy.Player1;
                Check(cp.HandZone.Count == 3 && cp.HandZone[0].Card.Id == StarLeft && cp.HandZone[2].Card.Id == StarRight,
                    label + ": both Stars and the middle card survive");
                var ccroc = cp.HandZone[1];
                PlayHand(copy, cp, ccroc, baseMana: 10);
                Check(copy.Player2.Hero.Health == 25 && cp.HandZone.Count == 0, label + ": the copied Stars collide once when the middle card is played");
            }
        }
    }

    // ------------------------------------------------------------------ GDB_133 Pocket Dimension

    private static readonly string[] SafeMageSpells =
    {
        "Arcane Intellect", "Arcane Missiles", "Arcane Explosion", "Fireball", "Frostbolt", "Polymorph", "Frost Nova",
        "Arcane Blast", "Mirror Image", "Counterspell", "Ice Barrier", "Vaporize", "Mana Bind", "Arcane Brilliance",
        "Cone of Cold", "Blizzard", "Flamestrike", "Ice Lance", "Ice Clone"
    };

    private static int PickSafeOffer(Game g, Controller player, int[] offers)
    {
        var cards = offers.Select(id => g.IdEntityDic[id].Card).ToArray();
        for (int i = 0; i < cards.Length; i++)
            if (SafeMageSpells.Contains(cards[i].Name)) return offers[i];
        for (int i = 0; i < cards.Length; i++)
            if (cards[i][GameTag.DISCOVER] != 1 && cards[i][GameTag.CHOOSE_ONE] != 1 && cards[i][GameTag.QUEST] != 1) return offers[i];
        return offers[0];
    }

    private static void PocketDimension()
    {
        var g = NewGame(CardClass.MAGE, CardClass.MAGE, seed: 37);
        Controller p1 = g.Player1;
        var pocket = PlayAny(g, p1, "GDB_133");
        Check(p1.UsedMana == 4, "Pocket Dimension costs 4 mana");
        Check(p1.Choice != null && OfferCount(p1) == 3 && p1.Choice.HistoryDiscoverId != 0,
            "the first round opens a real three-offer Discover");
        var seen = new HashSet<int>();
        var pickedCards = new List<IPlayable>();
        int rounds = 0;
        bool midChoiceCloned = false;
        while (p1.Choice != null)
        {
            Check(rounds < 40, "Pocket Dimension loop must terminate before the recipe safety cap");
            int[] offers = OfferIds(p1);
            var offerCards = offers.Select(id => g.IdEntityDic[id].Card).ToArray();
            Check(offers.Length == 3 && offerCards.Select(c => c.Identity).Distinct().Count() == 3,
                "each round offers three distinct spells");
            Check(offerCards.All(c => c.Type == CardType.SPELL && c.Collectible && c.Implemented
                && WildCatalog.IsConstructed(c.Id) && (c.Class == CardClass.MAGE || c.Class == CardClass.NEUTRAL) && c.Id != "GDB_133"),
                "every offer is an implemented Wild-legal Mage/Neutral spell other than Pocket Dimension");
            Check(!offerCards.Any(c => seen.Contains(c.Identity)),
                "the round that repeats a previously seen spell is not offered");
            foreach (var c in offerCards) seen.Add(c.Identity);
            Check(SpaceFinalRules.PocketSeen(pocket).Length == rounds * 3 + 3
                && SpaceFinalRules.PocketSeen(pocket).OrderBy(x => x).SequenceEqual(seen.OrderBy(x => x)),
                "the offered identities (picked or not) are recorded on the cast before the answer");
            // Mid-choice suspension: clone and snapshot keep the pending choice and the recorded seen set; answering
            // the copy with the same offer continues independently.
            if (rounds == 0 && !midChoiceCloned)
            {
                midChoiceCloned = true;
                foreach (var (label, copy) in new[] { ("CloneExact", g.CloneExact()), ("snapshot", Game.LoadSnapshot(g.SaveSnapshot())) })
                {
                    var cp = copy.Player1;
                    Check(cp.Choice != null && OfferIds(cp).SequenceEqual(offers), label + ": pending Pocket Dimension Discover survives");
                    var cs = copy.IdEntityDic.Values.OfType<Spell>().FirstOrDefault(s => s.Card.Id == "GDB_133");
                    Check(cs != null && SpaceFinalRules.PocketSeen(cs).Length == 3 && !SpaceFinalRules.PocketStopped(cs),
                        label + ": the seen offers survive the suspended effect");
                    Answer(copy, offers[0]);
                    Check(cp.HandZone.Any(c => c.Card.Id == offerCards[0].Id), label + ": the picked spell reaches the copy's hand");
                }
            }
            int handBefore = p1.HandZone.Count;
            Answer(g, offers[0]);
            rounds++;
            pickedCards.Add(g.IdEntityDic[offers[0]] is IPlayable p ? p : null);
            if (p1.Choice == null && rounds > 1)
            {
                // Loop ended: the source is marked stopped and the remaining recipe steps were no-ops.
                Check(SpaceFinalRules.PocketStopped(pocket), "the cast is marked stopped once a repeated offer ends the loop");
            }
            if (p1.Choice != null)
                Check(SpaceFinalRules.PocketSeen(pocket).Length == rounds * 3 + 3, "the next non-repeating round recorded its three new offers");
        }
        Check(!g.Resolution.HasSuspendedEffect && p1.Choice == null, "Pocket Dimension completed without a dangling suspension");
        Check(rounds >= 1 && rounds < 40, "the loop ended on a repeated offer before the safety cap (rounds=" + rounds + ")");
        var allSeen = SpaceFinalRules.PocketSeen(pocket);
        Check(allSeen.Length == rounds * 3 && allSeen.Distinct().Count() == allSeen.Length, "the seen set has exactly the 3 x rounds offered identities, all distinct");
        Check(SpaceFinalRules.PocketStopped(pocket), "Pocket Dimension ends because the next offer round repeated a seen card");
        Check(p1.HandZone.All(c => allSeen.Contains(c.Card.Identity)), "every spell in hand is one of the recorded offers");
        Check(p1.HandZone.Count <= rounds, "each answered round adds its picked spell to hand (no more cards than rounds)");

        // CloneExact/snapshot after completion keep the stopped seen set and hand.
        foreach (var (label, copy) in new[] { ("CloneExact", g.CloneExact()), ("snapshot", Game.LoadSnapshot(g.SaveSnapshot())) })
        {
            var cp = copy.Player1;
            var cs = copy.IdEntityDic.Values.OfType<Spell>().FirstOrDefault(s => s.Card.Id == "GDB_133");
            Check(cs != null && SpaceFinalRules.PocketStopped(cs) && SpaceFinalRules.PocketSeen(cs).Length == allSeen.Length,
                label + ": the stopped Pocket Dimension keeps its seen set");
            Check(cp.HandZone.Count == p1.HandZone.Count && !copy.Resolution.HasSuspendedEffect, label + ": the hand and completed state survive");
        }
    }

    // ------------------------------------------------------------------ GDB_136 Exarch Hataaru

    private static bool PlayChosenSpell(Game g, Controller player, IPlayable chosen)
    {
        SetMana(player, 10);
        ICharacter target = null;
        if (chosen.Card.TargetingType != TargetingType.None && chosen is Playable playable)
            target = playable.ValidPlayTargets.FirstOrDefault(t => playable.IsValidPlayTarget(t));
        var task = FindPlay(g, player, chosen, target);
        if (task == null && target != null) task = FindPlay(g, player, chosen, null);
        if (task == null) return false;
        return g.Process(task);
    }

    private static void ExarchHataaru()
    {
        // (1) Battlecry Discovers a spell, reduces its Cost by (1) and attaches the one-turn GDB_136e actor. Playing the
        // discounted spell this turn repeats the effect (a second Discover, discount and fresh actor). Not playing the
        // second spell lets its actor expire at end of turn.
        {
            var g = NewGame(CardClass.MAGE, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1;
            var hataaru = PlayMinion(g, p1, "GDB_136");
            Check(hataaru.AttackDamage == 5 && hataaru.Health == 5 && hataaru.Card.IsRace(Race.DRAENEI) && p1.UsedMana == 5,
                "Exarch Hataaru is a 5-mana 5/5 Mage Draenei");
            Check(p1.Choice != null && OfferCount(p1) == 3 && p1.Choice.HistoryDiscoverId != 0, "Battlecry opens a real three-offer spell Discover");
            var offers1 = OfferIds(p1);
            var cards1 = offers1.Select(id => g.IdEntityDic[id].Card).ToArray();
            Check(cards1.All(c => c.Type == CardType.SPELL && c.Collectible && c.Implemented && (c.Class == CardClass.MAGE || c.Class == CardClass.NEUTRAL) && c.Id != "GDB_136"),
                "Hataaru's Discover offers implemented Wild-legal Mage/Neutral spells");
            int pick1 = PickSafeOffer(g, p1, offers1);
            Card pick1Def = g.IdEntityDic[pick1].Card;
            Answer(g, pick1);
            Check(p1.Choice == null, "answering the first Discover completes the Battlecry");
            IPlayable chosen1 = p1.HandZone.LastOrDefault(c => c.Card.IsSameCardAs(pick1Def));
            Check(chosen1 != null && chosen1.Card.IsSameCardAs(pick1Def), "the picked spell is added to hand");
            Check(chosen1.Cost == Math.Max(0, pick1Def.Cost - 1),
                "the picked spell costs (1) less in hand (" + pick1Def.Cost + " -> " + chosen1.Cost + ")");
            Check(HasEnchant(chosen1, "GDB_136e"), "the picked spell carries the printed GDB_136e one-turn actor");
            Check(p1.HandZone.Count == 1, "only the picked spell is in hand");

            // Playing the discounted spell resolves it and then repeats the effect: a new three-offer Discover opens.
            Check(PlayChosenSpell(g, p1, chosen1), "the discounted spell can be played this turn");
            Check(p1.UsedMana == Math.Max(0, pick1Def.Cost - 1), "the discounted spell is paid at its reduced Cost");
            Check(p1.Choice != null && OfferCount(p1) == 3, "playing the discounted spell repeats the Discover");
            Check(p1.Choice != null && g.IdEntityDic[p1.Choice.SourceId].Card.Id == "GDB_136e",
                "the repeated Discover comes from the GDB_136e after-play actor");
            var offers2 = OfferIds(p1);
            int pick2 = PickSafeOffer(g, p1, offers2);
            Card pick2Def = g.IdEntityDic[pick2].Card;
            Answer(g, pick2);
            IPlayable chosen2 = p1.HandZone.LastOrDefault(c => c.Card.IsSameCardAs(pick2Def));
            Check(chosen2 != null && chosen2.Card.IsSameCardAs(pick2Def), "the second Discover adds its spell to hand");
            Check(chosen2.Cost == Math.Max(0, pick2Def.Cost - 1) && HasEnchant(chosen2, "GDB_136e"),
                "the second picked spell is also reduced by (1) and carries a fresh GDB_136e actor");
            Check(!HasEnchant(chosen1, "GDB_136e") || chosen1.Zone != p1.HandZone, "the first actor was consumed by playing the first spell");
            Check(chosen1.Zone != p1.HandZone, "the first discounted spell was played and left the hand");

            // CloneExact/snapshot while the second actor waits in hand: the discount and actor survive.
            foreach (var (label, copy) in new[] { ("CloneExact", g.CloneExact()), ("snapshot", Game.LoadSnapshot(g.SaveSnapshot())) })
            {
                var cp = copy.Player1;
                var cc = cp.HandZone.FirstOrDefault(c => c.Card.IsSameCardAs(pick2Def));
                Check(cc != null && cc.Cost == Math.Max(0, pick2Def.Cost - 1) && HasEnchant(cc, "GDB_136e"),
                    label + ": the waiting discounted spell keeps its reduced Cost and GDB_136e actor");
            }

            // Not playing the second spell this turn: GDB_136e expires at end of turn, so no third Discover is granted.
            End(g);
            Check(!HasEnchant(chosen2, "GDB_136e") && chosen2.Zone == p1.HandZone, "the unplayed GDB_136e actor expires at end of turn");
            Check(p1.Choice == null && !g.Resolution.HasSuspendedEffect, "no Discover is pending after the turn ends");
            RestartTurn(g);
            Check(g.CurrentPlayer == p1 && p1.HandZone.Contains(chosen2), "back on Player1's turn with the second discounted spell still in hand");
            Check(PlayChosenSpell(g, p1, chosen2), "the second spell can still be played next turn at its reduced Cost");
            Check(p1.Choice == null, "playing it next turn does not repeat the effect (the one-turn actor expired)");
        }
        // (2) The repeat belongs to the printed actor on the spell, not to Hataaru's body: even if Hataaru dies after the
        // first Discover, playing the discounted spell still repeats the effect.
        {
            var g = NewGame(CardClass.MAGE, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1;
            var hataaru = PlayMinion(g, p1, "GDB_136");
            int pick1 = PickSafeOffer(g, p1, OfferIds(p1));
            Card def1 = g.IdEntityDic[pick1].Card;
            Answer(g, pick1);
            IPlayable chosen = p1.HandZone.Single(c => c.Card.IsSameCardAs(def1));
            Kill(g, hataaru);
            Check(!p1.BoardZone.Any() && p1.Choice == null, "fixture: Hataaru is dead after the first Discover");
            Check(PlayChosenSpell(g, p1, chosen), "the discounted spell is still playable");
            Check(p1.Choice != null && OfferCount(p1) == 3, "the effect still repeats without Hataaru on the board (actor on the spell)");
            Check(g.IdEntityDic[p1.Choice.SourceId].Card.Id == "GDB_136e", "the repeat is owned by GDB_136e");
            Answer(g, PickSafeOffer(g, p1, OfferIds(p1)));
            Check(p1.HandZone.Count == 1 && HasEnchant(p1.HandZone[0], "GDB_136e"), "the repeated Discover still discounts and attaches GDB_136e");
        }
        // (3) Discarding the discounted spell removes the grant with the hand exit: no actor is left behind.
        {
            var g = NewGame(CardClass.MAGE, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1;
            PlayMinion(g, p1, "GDB_136");
            int pick = PickSafeOffer(g, p1, OfferIds(p1));
            Card def = g.IdEntityDic[pick].Card;
            Answer(g, pick);
            IPlayable chosen = p1.HandZone.Single(c => c.Card.IsSameCardAs(def));
            Check(HasEnchant(chosen, "GDB_136e"), "fixture: GDB_136e attached");
            p1.HandZone.Remove(chosen);
            p1.GraveyardZone.Add(chosen);
            Check(!HasEnchant(chosen, "GDB_136e"), "leaving hand without being played removes the GDB_136e grant");
        }
    }

    // ------------------------------------------------------------------ GDB_120 The Exodar + Protocols

    private static Minion BuildAndLaunch(Game g, Controller p1, int reactors = 2)
    {
        for (int i = 0; i < reactors; i++) Kill(g, Place(p1, "GDB_108"));
        var waiting = StarshipRules.WaitingStarship(p1);
        Check(waiting != null && StarshipRules.IsBuilding(p1) && waiting.AttackDamage == 3 * reactors && waiting.Health == 3 * reactors,
            "fixture: " + reactors + " dead Starlight Reactors build a " + (3 * reactors) + "/" + (3 * reactors) + " waiting Starship");
        return waiting;
    }

    private static void TheExodar()
    {
        string[] protocols = { ProtocolArmor, ProtocolDamage, ProtocolPieces };

        // (1) Emergency Repairs: launch two Reactors (6/6 Starship) and choose the Armor Protocol -> gain Armor equal to
        // the Starship's Health (6) twice = 12 Armor. The launch is free (Exodar costs 7, no launch mana is charged).
        {
            var g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1;
            var waiting = BuildAndLaunch(g, p1, 2);
            int armorBefore = p1.Hero.Armor;
            PlayAny(g, p1, "GDB_120");
            Check(p1.UsedMana == 7, "The Exodar costs 7 mana; its Battlecry launch is free (used " + p1.UsedMana + ")");
            Check(p1.BoardZone.Count == 2 && p1.BoardZone.Any(m => m.Card.Id == "GDB_120")
                && p1.BoardZone.Any(m => StarshipRules.IsLaunchedStarship(m)), "Exodar (6/8) is on the board and the Starship was launched");
            Check(StarshipRules.WaitingStarship(p1) == null && StarshipRules.LaunchedThisGame(p1) && StarshipRules.LaunchCount(p1) == 1,
                "the waiting Starship is launched (launch count 1, no longer building)");
            Check(p1.Choice != null && OfferCount(p1) == 3 && p1.Choice.HistoryDiscoverId == 0,
                "The Exodar opens a three-Protocol choice (not a Discover)");
            var offerCards = OfferIds(p1).Select(id => g.IdEntityDic[id].Card).ToArray();
            Check(offerCards.Select(c => c.Id).OrderBy(x => x).SequenceEqual(protocols.OrderBy(x => x)),
                "the three offers are the printed Protocol cards GDB_100a/b/c");
            Minion ship = p1.BoardZone.FirstOrDefault(m => StarshipRules.IsLaunchedStarship(m));
            Check(ship != null && ReferenceEquals(ship, waiting) && ship.AttackDamage == 6 && ship.Health == 6,
                "the launched Starship is the 6/6 combined Reactor ship");
            Check(EnchantCount(ship, "GDB_108e") == 2, "the launched ship carries both inherited GDB_108e actors");
            int armorOffer = OfferIds(p1).Single(id => g.IdEntityDic[id].Card.Id == ProtocolArmor);
            Answer(g, armorOffer);
            Check(p1.Choice == null && !g.Resolution.HasSuspendedEffect, "answering the Protocol completes the Battlecry");
            Check(p1.Hero.Armor == armorBefore + 12, "Emergency Repairs gains Armor equal to the Starship's 6 Health twice (+12; armor " + p1.Hero.Armor + ")");
            Check(StarshipRules.LaunchCount(p1) == 1 && ship.Zone == p1.BoardZone, "the launched ship stays in play");
        }
        // (2) Offensive Formation: a 6/6 Starship (two Reactors) fires 6 one-damage missiles at the enemy hero (empty enemy
        // board) -> 30 -> 24.
        {
            var g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            BuildAndLaunch(g, p1, 2);
            int hpBefore = p2.Hero.Health;
            PlayAny(g, p1, "GDB_120");
            int damageOffer = OfferIds(p1).Single(id => g.IdEntityDic[id].Card.Id == ProtocolDamage);
            Answer(g, damageOffer);
            Check(p2.Hero.Health == hpBefore - 6, "Offensive Formation deals the Starship's Attack (6) to the enemy hero ("
                + hpBefore + " -> " + p2.Hero.Health + ")");
            Check(p1.Hero.Armor == 0, "the other Protocols are not applied");
        }
        // (3) Crew Transport: get copies of all of the Starship's Pieces with their Costs set to (1): two Reactors -> two
        // GDB_108 copies in hand, each costing 1 instead of 3.
        {
            var g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1;
            BuildAndLaunch(g, p1, 2);
            PlayAny(g, p1, "GDB_120");
            int piecesOffer = OfferIds(p1).Single(id => g.IdEntityDic[id].Card.Id == ProtocolPieces);
            Answer(g, piecesOffer);
            Check(p1.HandZone.Count == 2, "Crew Transport adds one copy per Starship Piece to hand (hand " + p1.HandZone.Count + ")");
            Check(p1.HandZone.All(c => c.Card.Id == "GDB_108"), "both copies are the Reactor Starship Piece");
            Check(p1.HandZone.All(c => c.Cost == 1), "the copies' Costs are set to (1) (" + string.Join(",", p1.HandZone.Select(c => c.Cost)) + ")");
            Check(p1.HandZone.All(c => c.Zone == p1.HandZone && c.Card.Implemented && c.Card.Collectible), "the copies are real collectible piece cards in hand");
            // CloneExact/snapshot keep the discounted copies.
            foreach (var (label, copy) in new[] { ("CloneExact", g.CloneExact()), ("snapshot", Game.LoadSnapshot(g.SaveSnapshot())) })
            {
                var cp = copy.Player1;
                Check(cp.HandZone.Count == 2 && cp.HandZone.All(c => c.Card.Id == "GDB_108" && c.Cost == 1),
                    label + ": the Protocol copies keep their (1) Cost");
            }
        }
        // (4) Not building a Starship: the Battlecry launches nothing and opens no Protocol choice.
        {
            var g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1;
            PlayAny(g, p1, "GDB_120");
            Check(p1.Choice == null && !g.Resolution.HasSuspendedEffect && !StarshipRules.LaunchedThisGame(p1) && p1.BoardZone.Count == 1,
                "without a waiting Starship The Exodar opens no Protocol and launches nothing");
            Check(p1.UsedMana == 7, "The Exodar still costs its 7 mana");
        }
    }
}
