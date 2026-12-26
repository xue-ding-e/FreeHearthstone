using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;
using HsSim;

// Last four HERO-type collectible gaps (`--heroes-last-only`). Official data: facts/violet-hold-2026-09.json
// (overlay build 37.0.0.254477) and zhCN-258741 official names/text.
//   AV_258 元素使者布鲁坎 Bru'kan of the Elements (+ AV_258p/pt7/pt/p2/pt3/pt4 Invocation hero powers,
//          AV_258t/t2/t3/t4 choice cards, AV_258t6 Earthen Guardian)
//   AV_207 虔诚祭司泽瑞拉 Xyrella, the Devout (+ AV_207p Holy Touch, AV_207p2 Void Spike)
//   TOY_829 无头骑士 The Headless Horseman (+ TOY_829t Horseman's Head, TOY_829t2 with-head hero,
//          TOY_829hp3 initial and TOY_829hp upgraded Pulsing Pumpkins hero powers)
//   AV_113 野兽追猎者塔维什 Beaststalker Tavish (+ AV_113p Summon Pet, the nine Improved Hunter Secrets
//          AV_113t1/AV_113t2/AV_113t3/AV_113t7/AV_113t8/AV_113t9/MAW_010t/
//          NX2_013t2/TSC_929t with tokens AV_113t3t2 Snake, NX2_013t3 Zombee and enchantments AV_113t2e/AV_113t9e)
internal static class HeroesLastProof
{
    private const string Yeti = "CS2_182";       // 4/5
    private const string Croc = "CS2_120";       // 2/3
    private const string WarGolem = "CS2_186";   // 7/7
    private const string LeperGnome = "EX1_029"; // Deathrattle: Deal 2 damage to the enemy hero.
    private const string LootHoarder = "EX1_096"; // Deathrattle: Draw a card.
    private const string HarvestGolem = "EX1_556"; // Deathrattle: Summon a 2/1 Damaged Golem (skele21).
    private const string Mindbreaker = "ICC_902";  // Hero Powers are disabled.
    private const string Brann = "LOE_077";        // Your Battlecries trigger twice.
    private const string Frostbolt = "CS2_024";    // 2-mana Mage spell: Deal 3 damage. Freeze it.

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception("heroes-last: " + message);
    }

    internal static void Run()
    {
        Registration();
        BrukanBattlecry();
        BrukanHeroPowers();
        BrukanBrann();
        BrukanSuppression();
        BrukanCloneSnapshotCanonical();
        XyrellaBattlecry();
        XyrellaDeathrattleOrderAndCap();
        XyrellaHeroPower();
        XyrellaSuppressionClone();
        HeadlessBattlecry();
        HeadlessHeroPower();
        HeadlessHeadDrawAndUpgradedPower();
        HeadlessCloneSnapshotCanonical();
        TavishBattlecryAndDiscover();
        TavishActiveSecretExclusion();
        TavishBrann();
        TavishHeroPower();
        TavishSuppression();
        TavishSecrets();
        TavishCloneSnapshotCanonical();
        Console.WriteLine("PASS heroes-last: AV_258 Bru'kan of the Elements (two sequential Invocation choices, Invocation hero powers, swap, Brann), "
            + "AV_207 Xyrella, the Devout (base Deathrattle replay, flip hero power), TOY_829 The Headless Horseman (highest-Attack destroy, "
            + "Head shuffle/cast-when-drawn, upgraded Pulsing Pumpkins + Undead Discover), AV_113 Beaststalker Tavish (Discover-and-cast two "
            + "Improved Secrets, Summon Pet, all eight Improved Secrets + printed tokens/enchantments); hero replacement/armor/powers, "
            + "Mindbreaker suppression, clone/snapshot/history/canonical state");
    }

    private static readonly string[] ImprovedSecretPool =
    {
        "AV_113t1", "AV_113t2", "AV_113t3", "AV_113t7", "AV_113t8", "AV_113t9",
        "MAW_010t", "NX2_013t2", "TSC_929t"
    };

    // ------------------------------------------------------------------ fixtures

    private static Game NewGame(CardClass p1 = CardClass.SHAMAN, CardClass p2 = CardClass.MAGE, int seed = 37,
        string[] p1Hand = null, string[] p2Hand = null, string[] p1Deck = null, string[] p2Deck = null)
    {
        var config = new GameConfig
        {
            StartPlayer = 1, Player1HeroClass = p1, Player2HeroClass = p2,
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

    private static void Kill(Game game, Minion minion)
    {
        Check(minion != null && minion.Zone == minion.Controller.BoardZone, "kill target is on the board");
        minion.Destroy();
        game.DeathProcessingAndAuraUpdate();
    }

    private static PlayCardTask FindPlay(Game game, Controller player, IPlayable card, ICharacter target = null)
    {
        return player.Options().OfType<PlayCardTask>().FirstOrDefault(t =>
            ReferenceEquals(t.Source, card) && (target == null ? t.ActionTarget == null : t.ActionTarget?.Id == target.Id));
    }

    private static IPlayable PlayAny(Game game, Controller player, string id)
    {
        var card = AddHand(player, id);
        SetMana(player, 10);
        var task = FindPlay(game, player, card);
        Check(task != null, "legal play option for " + id + " [mana=" + player.RemainingMana + " hand=" + player.HandZone.Count + "]");
        Check(game.Process(task), "play accepted for " + id);
        return card;
    }

    private static void PlayHand(Game game, Controller player, IPlayable card, ICharacter target = null, int baseMana = 10)
    {
        SetMana(player, baseMana);
        var task = FindPlay(game, player, card, target);
        Check(task != null, "legal play option for " + card.Card.Id + (target == null ? "" : " targeting " + target.Id));
        Check(game.Process(task), "play accepted for " + card.Card.Id);
    }

    private static HeroPowerTask HeroPowerOption(Controller player, ICharacter target = null)
    {
        return player.Options().OfType<HeroPowerTask>().FirstOrDefault(t =>
            target == null ? t.ActionTarget == null : ReferenceEquals(t.ActionTarget, target));
    }

    private static bool UseHeroPower(Game game, Controller player, ICharacter target, int baseMana = 10)
    {
        SetMana(player, baseMana);
        var task = HeroPowerOption(player, target);
        return task != null && game.Process(task);
    }

    private static void DrawFromDeck(Game game, Controller player, IPlayable card)
    {
        Check(card != null && card.Zone == player.DeckZone, "fixture: the chosen card is in the deck");
        var drawn = Generic.Draw(player, card);
        Check(ReferenceEquals(drawn, card), "fixture: the chosen card was drawn");
    }

    private static string[] Offers(Game game, Controller player) =>
        player.Choice == null ? Array.Empty<string>() : player.Choice.Choices.Select(id => game.IdEntityDic[id].Card.Id).ToArray();

    private static void Answer(Game game, string cardId)
    {
        Check(game.Player1.Choice != null, "expected a pending choice for Player1");
        int offer = game.Player1.Choice.Choices.Single(id => game.IdEntityDic[id].Card.Id == cardId);
        PlayerDecisionProof.Answer(game, offer);
    }

    private static bool NotStandard(Card card) =>
        !StandardSets.CollectibleIds.Contains(card.Id) && !OfflinePoolPolicy.Load().IsStandard(card) &&
        !Cards.StandardSets.Contains(card.Set) && !Cards.IsFormatLegal(card, FormatType.FT_STANDARD);

    private static void RequireWildCollectible(string id, int dbf, CardType type, int cost, int atk, int health, CardClass cls, Rarity rarity)
    {
        Card card = Cards.FromId(id);
        Check(card != null && card.AssetId == dbf && card.Implemented && EffectModules.ByDbfId.ContainsKey(dbf), id + " implemented and registered at dbf " + dbf);
        Check(card.Type == type && card.Cost == cost && card.ATK == atk && card.Health == health && card.Class == cls && card.Rarity == rarity && card.Collectible,
            id + " printed row (type/cost/atk/health/class/rarity/collectible)");
        Check(WildCatalog.IsPrinting(card) && WildCatalog.IsConstructed(id) && Cards.IsFormatLegal(card, FormatType.FT_WILD) && NotStandard(card),
            id + " is Wild constructed-legal, admitted and not Standard-legal");
    }

    private static void RequireToken(string id, int dbf, CardType type)
    {
        Card card = Cards.FromId(id);
        Check(card != null && card.AssetId == dbf && card.Type == type && card.Implemented && EffectModules.ByDbfId.ContainsKey(dbf) && !card.Collectible,
            id + " non-collectible token/power registered at dbf " + dbf);
        Check(!WildCatalog.IsConstructed(id) && NotStandard(card) && !WildCatalog.IsPrinting(card), id + " is outside deck admission and Standard");
    }

    // ------------------------------------------------------------------ registration / official data

    private static void Registration()
    {
        // Collectibles: implemented hero cards.
        RequireWildCollectible("AV_258", 67779, CardType.HERO, 8, 0, 30, CardClass.SHAMAN, Rarity.LEGENDARY);
        RequireWildCollectible("AV_207", 67048, CardType.HERO, 8, 0, 30, CardClass.PRIEST, Rarity.LEGENDARY);
        RequireWildCollectible("TOY_829", 104637, CardType.HERO, 6, 0, 30, CardClass.DEATHKNIGHT, Rarity.LEGENDARY);
        RequireWildCollectible("AV_113", 67803, CardType.HERO, 6, 0, 30, CardClass.HUNTER, Rarity.LEGENDARY);

        Card brukan = Cards.FromId("AV_258");
        Check(brukan.Name == "Bru'kan of the Elements" && (int)brukan.Set == 1626 && brukan[GameTag.ARMOR] == 5 && brukan[GameTag.ELITE] == 1
            && brukan[GameTag.BATTLECRY] == 1 && brukan[GameTag.HERO_POWER] == 82021
            && brukan.Text == "[x]<b>Battlecry:</b> Call upon the\npower of two Elements!", "AV_258 official row");
        Card xyrella = Cards.FromId("AV_207");
        Check(xyrella.Name == "Xyrella, the Devout" && (int)xyrella.Set == 1626 && xyrella[GameTag.ARMOR] == 5 && xyrella[GameTag.ELITE] == 1
            && xyrella[GameTag.BATTLECRY] == 1 && xyrella[GameTag.HERO_POWER] == 67049
            && xyrella.Text == "[x]<b>Battlecry:</b> Trigger the\n<b>Deathrattle</b> of every\nfriendly minion that\ndied this game.", "AV_207 official row");
        Card horseman = Cards.FromId("TOY_829");
        Check(horseman.Name == "The Headless Horseman" && (int)horseman.Set == 1897 && horseman[GameTag.ARMOR] == 5 && horseman[GameTag.ELITE] == 1
            && horseman[GameTag.BATTLECRY] == 1 && horseman[GameTag.HERO_POWER] == 109196 && horseman[GameTag.COST_BLOOD] == 1
            && horseman[GameTag.COST_UNHOLY] == 1 && horseman[GameTag.COST_FROST] == 0
            && horseman.Text == "[x]<b>Battlecry:</b> Destroy the enemy\nminion with the most <i>Attack!</i>\nShuffle my Head into your\ndeck, you must get it <i>back!</i>", "TOY_829 official row");
        Card tavish = Cards.FromId("AV_113");
        Check(tavish.Name == "Beaststalker Tavish" && (int)tavish.Set == 1626 && tavish[GameTag.ARMOR] == 5 && tavish[GameTag.ELITE] == 1
            && tavish[GameTag.BATTLECRY] == 1 && tavish[GameTag.DISCOVER] == 1 && tavish[GameTag.HERO_POWER] == 67807
            && tavish.Text == "[x]<b>Battlecry:</b> <b>Discover</b>\nand cast 2 Improved\n<b>Secrets</b>.", "AV_113 official row");

        // Non-collectible printed hero powers, choice cards and tokens.
        var tokens = new (string Id, int Dbf, CardType Type)[]
        {
            ("AV_258p", 67802, CardType.HERO_POWER), ("AV_258pt7", 82021, CardType.HERO_POWER),
            ("AV_258pt", 70519, CardType.HERO_POWER), ("AV_258p2", 70520, CardType.HERO_POWER),
            ("AV_258pt3", 70521, CardType.HERO_POWER), ("AV_258pt4", 70522, CardType.HERO_POWER),
            ("AV_258t", 67815, CardType.SPELL), ("AV_258t2", 67816, CardType.SPELL),
            ("AV_258t3", 67817, CardType.SPELL), ("AV_258t4", 67818, CardType.SPELL),
            ("AV_258t6", 70123, CardType.MINION),
            ("AV_207p", 67049, CardType.HERO_POWER), ("AV_207p2", 67050, CardType.HERO_POWER),
            ("TOY_829hp3", 109196, CardType.HERO_POWER), ("TOY_829hp", 104639, CardType.HERO_POWER),
            ("TOY_829t", 104638, CardType.SPELL), ("TOY_829t2", 111901, CardType.HERO),
            ("AV_113p", 67807, CardType.HERO_POWER),
            ("AV_113t1", 67804, CardType.SPELL), ("AV_113t2", 67805, CardType.SPELL), ("AV_113t2e", 67806, CardType.ENCHANTMENT),
            ("AV_113t3", 67808, CardType.SPELL), ("AV_113t3t2", 75069, CardType.MINION), ("AV_113t7", 70207, CardType.SPELL),
            ("AV_113t8", 70208, CardType.SPELL), ("AV_113t9", 71468, CardType.SPELL), ("AV_113t9e", 71469, CardType.ENCHANTMENT),
            ("MAW_010t", 79785, CardType.SPELL), ("NX2_013t2", 87910, CardType.SPELL), ("NX2_013t3", 87911, CardType.MINION),
        };
        foreach (var (id, dbf, type) in tokens) RequireToken(id, dbf, type);

        // Hero powers: costs, class, names and official texts.
        var powers = new (string Id, string Name, int Cost, CardClass Class, string Text)[]
        {
            ("AV_258p", "Elemental Mastery", 2, CardClass.SHAMAN, "Call upon a different\nElement every turn!"),
            ("AV_258pt7", "Command the Elements", 2, CardClass.SHAMAN, "Call upon a different\nElement every turn!"),
            ("AV_258pt", "Earth Invocation", 2, CardClass.SHAMAN, "Summon two 2/3\nElementals with <b>Taunt</b>.\nSwaps each turn."),
            ("AV_258p2", "Water Invocation", 2, CardClass.SHAMAN, "Restore #6 Health to all friendly characters.\nSwaps each turn."),
            ("AV_258pt3", "Fire Invocation", 2, CardClass.SHAMAN, "Deal $6 damage\nto the enemy hero.\nSwaps each turn."),
            ("AV_258pt4", "Lightning Invocation", 2, CardClass.SHAMAN, "Deal $2 damage to\nall enemy minions.\nSwaps each turn."),
            ("AV_207p", "Holy Touch", 2, CardClass.PRIEST, "[x]Restore #5 Health.\nFlip each turn."),
            ("AV_207p2", "Void Spike", 2, CardClass.PRIEST, "Deal $5 damage.\nFlip each turn."),
            ("TOY_829hp3", "Pulsing Pumpkins", 2, CardClass.DEATHKNIGHT, "[x]Deal $3 damage,\nwith crushing <i>brawn!</i>\nMy army shall be yours,\nif my Head is <i>drawn!</i>"),
            ("TOY_829hp", "Pulsing Pumpkins", 2, CardClass.DEATHKNIGHT, "[x]Deal $3 damage,\nwith crushing <i>brawn!</i>\n<b>Discover</b> an Undead,\nto serve as your <i>pawn!</i>"),
        };
        foreach (var (id, name, cost, cls, text) in powers)
        {
            Card p = Cards.FromId(id);
            Check(p.Name == name && p.Cost == cost && p.Class == cls && p.Text == text && p.Rarity == Rarity.INVALID && p[GameTag.HERO_POWER] == 0,
                id + " official hero power row (" + name + ")");
        }
        Check(Cards.FromId("TOY_829hp")[GameTag.DISCOVER] == 1 && Cards.FromId("TOY_829hp3")[GameTag.DISCOVER] == 0,
            "only the upgraded Pulsing Pumpkins prints Discover");

        // Invocation choice cards and the Earthen Guardian token.
        var choices = new (string Id, string Name, string Text)[]
        {
            ("AV_258t", "Earth Invocation", "Summon two 2/3 Elementals with <b>Taunt</b>."),
            ("AV_258t2", "Water Invocation", "Restore 6 Health to all friendly characters."),
            ("AV_258t3", "Fire Invocation", "Deal 6 damage to the enemy hero."),
            ("AV_258t4", "Lightning Invocation", "Deal 2 damage to all enemy minions."),
        };
        foreach (var (id, name, text) in choices)
        {
            Card c = Cards.FromId(id);
            Check(c.Name == name && c.Type == CardType.SPELL && c.Cost == 0 && c.Class == CardClass.SHAMAN && (int)c.Set == 1626
                && c[GameTag.HIDE_COST] == 1 && c[GameTag.ImmuneToSpellpower] == 1 && c.Text == text, id + " official Invocation choice card");
        }
        Card guardian = Cards.FromId("AV_258t6");
        Check(guardian.Name == "Earthen Guardian" && guardian.Cost == 2 && guardian.ATK == 2 && guardian.Health == 3 && guardian.Class == CardClass.SHAMAN
            && guardian.IsRace(Race.ELEMENTAL) && guardian[GameTag.TAUNT] == 1 && guardian.Text == "<b>Taunt</b>" && (int)guardian.Set == 1626,
            "AV_258t6 Earthen Guardian 2-mana 2/3 Taunt Elemental token");

        // Horseman's Head and the with-head hero token.
        Card head = Cards.FromId("TOY_829t");
        Check(head.Name == "Horseman's Head" && head.Cost == 2 && head.Class == CardClass.DEATHKNIGHT && head[GameTag.CASTSWHENDRAWN] == 1
            && head[GameTag.ELITE] == 1 && (int)head.Set == 1897
            && head.Text == "[x]<b>When Drawn, this Casts</b>\nand your enemy will <i>cower!</i>\nImbue the souls of Undead\ninto your <i>Hero Power!</i>", "TOY_829t Horseman's Head official row");
        Card withHead = Cards.FromId("TOY_829t2");
        Check(withHead.Name == "The Headless Horseman" && withHead.Cost == 6 && withHead.Health == 30 && withHead[GameTag.ARMOR] == 0
            && withHead.Class == CardClass.DEATHKNIGHT && withHead.Rarity == Rarity.LEGENDARY && withHead[GameTag.ELITE] == 1
            && withHead[GameTag.HERO_POWER] == 104639 && (int)withHead.Set == 1897, "TOY_829t2 with-head hero token (no printed Armor, upgraded HERO_POWER 104639)");

        // AV_113 Beaststalker Tavish: Summon Pet hero power, the Improved Secrets, their tokens and enchantments.
        Card summonPet = Cards.FromId("AV_113p");
        Check(summonPet.Name == "Summon Pet" && summonPet.Cost == 2 && summonPet.Class == CardClass.HUNTER && summonPet.Text == "Summon an Animal Companion."
            && summonPet.Rarity == Rarity.INVALID && summonPet[GameTag.HERO_POWER] == 0 && summonPet[GameTag.DISCOVER] == 0, "AV_113p Summon Pet official hero power row");
        var improved = new (string Id, string Name, string Text, int Set)[]
        {
            ("AV_113t1", "Improved Explosive Trap", "<b>Secret:</b> When your hero is attacked, deal $3 damage to all enemies.", 1626),
            ("AV_113t2", "Improved Freezing Trap", "<b>Secret:</b> When an enemy minion attacks, return it to its owner's hand. It costs (4) more.", 1626),
            ("AV_113t3", "Improved Snake Trap", "<b>Secret:</b> When one of your minions is attacked, summon three 2/2 Snakes.", 1626),
            ("AV_113t7", "Improved Pack Tactics", "<b>Secret:</b> When a friendly minion is attacked, summon two 3/3 copies.", 1626),
            ("AV_113t8", "Improved Open the Cages", "[x]<b>Secret:</b> When your\nturn starts, if you control\n two minions, summon two\nAnimal Companions.", 1626),
            ("AV_113t9", "Improved Ice Trap", "<b>Secret:</b> When your opponent casts a spell, return it to their hand instead. It costs (2) more. ", 1626),
            ("MAW_010t", "Improved Motion Denied", "[x]<b>Secret:</b> After your\nopponent plays three cards\nin a turn, deal $9 damage\nto the enemy hero.", 1691),
            ("NX2_013t2", "Improved ZOMBEEEES!!!", "<b>Secret:</b> After your opponent plays a minion, summon four 2/2 Zombees to attack it.", 1776),
            ("TSC_929t", "Improved Emergency Maneuvers", "<b>Secret:</b> When a friendly minion dies, summon two copies of it.\nThey're <b>Dormant</b> for 1 turn.", 1658),
        };
        foreach (var (id, name, text, set) in improved)
        {
            Card c = Cards.FromId(id);
            Check(c != null && c.Implemented && c.Name == name && c.Type == CardType.SPELL && c.Cost == 2 && c.Class == CardClass.HUNTER
                && !c.Collectible && c[GameTag.SECRET] == 1 && c[GameTag.ELITE] == 1 && (int)c.Set == set && c.Text == text,
                id + " official Improved Secret row (" + name + ")");
        }
        Check(Cards.FromId("TSC_929t").Implemented && EffectModules.ByDbfId.ContainsKey(77245) && !Cards.FromId("TSC_929t").Collectible,
            "TSC_929t Improved Emergency Maneuvers is already registered and implemented (WildSunkenBatch)");
        Card freezing = Cards.FromId("AV_113t2e");
        Check(freezing.Name == "Freezing" && freezing.Type == CardType.ENCHANTMENT && freezing.Class == CardClass.HUNTER && freezing.Text == "Costs (4) more."
            && freezing.Rarity == Rarity.INVALID && !freezing.Collectible && (int)freezing.Set == 1626, "AV_113t2e Freezing enchant row");
        Card megaFrosty = Cards.FromId("AV_113t9e");
        Check(megaFrosty.Type == CardType.ENCHANTMENT && megaFrosty.Class == CardClass.HUNTER && megaFrosty.Text == "Costs (2) more."
            && megaFrosty.Rarity == Rarity.INVALID && !megaFrosty.Collectible && (int)megaFrosty.Set == 1626, "AV_113t9e Costs (2) more enchant row");
        Card snake = Cards.FromId("AV_113t3t2");
        Check(snake.Name == "Snake" && snake.Type == CardType.MINION && snake.Cost == 2 && snake.ATK == 2 && snake.Health == 2
            && snake.Class == CardClass.HUNTER && !snake.Collectible && (int)snake.Set == 1626 && snake.IsRace(Race.BEAST) && snake.Text == "",
            "AV_113t3t2 Snake 2-mana 2/2 Beast token");
        Card zombee = Cards.FromId("NX2_013t3");
        Check(zombee.Name == "Zombee" && zombee.Type == CardType.MINION && zombee.Cost == 2 && zombee.ATK == 2 && zombee.Health == 2
            && zombee.Class == CardClass.HUNTER && !zombee.Collectible && (int)zombee.Set == 1776 && zombee.IsRace(Race.BEAST) && zombee.IsRace(Race.UNDEAD)
            && zombee.Text == "", "NX2_013t3 Zombee 2-mana 2/2 Undead Beast token");
        Check(ImprovedSecretPool.All(poolId => Cards.FromId(poolId) is Card pc && pc.Implemented && pc[GameTag.SECRET] == 1 && !pc.Collectible
            && pc.Class == CardClass.HUNTER), "the Improved Secret Discover pool is exactly nine implemented non-collectible Hunter Secrets");
    }

    // ------------------------------------------------------------------ AV_258 Bru'kan of the Elements

    private static void BrukanBattlecry()
    {
        var g = NewGame(CardClass.SHAMAN, CardClass.MAGE, seed: 37);
        Controller p1 = g.Player1, p2 = g.Player2;
        var heroCard = PlayAny(g, p1, "AV_258");
        Check(ReferenceEquals(p1.Hero, heroCard) && p1.Hero.Card.Id == "AV_258" && p1.Hero.Card.Type == CardType.HERO, "playing AV_258 replaces the hero");
        Check(p1.UsedMana == 8 && p1.Hero.Armor == 5 && p1.Hero.Health == 30 && p1.HeroClass == CardClass.SHAMAN && p1.Hero.Damage == 0,
            "AV_258 paid 8 mana, granted 5 Armor and kept the Shaman class and 30 Health");
        Check(p1.Hero.HeroPower != null && p1.Hero.HeroPower.Card.Id == "AV_258pt7" && p1.Hero.HeroPower.Cost == 2,
            "the printed placeholder hero power Command the Elements (AV_258pt7) is installed while the Battlecry resolves");
        Check(p1.Choice != null && g.Resolution.HasSuspendedEffect, "the Battlecry suspends on its first Invocation choice");
        Check(Offers(g, p1).SequenceEqual(new[] { "AV_258t", "AV_258t2", "AV_258t3", "AV_258t4" }),
            "first choice offers exactly the four printed Invocations: " + string.Join(",", Offers(g, p1)));
        Check(p1.Options().OfType<ChooseTask>().Count() == 4, "the pending choice exposes four pick options");

        // First choice: Earth Invocation.
        Answer(g, "AV_258t");
        Check(g.Resolution.HasSuspendedEffect && p1.Choice != null, "the second Invocation choice opens after the first resolves");
        var guardians = p1.BoardZone.Where(m => m.Card.Id == "AV_258t6").ToArray();
        Check(guardians.Length == 2 && guardians.All(m => m.AttackDamage == 2 && m.Health == 3 && m[GameTag.TAUNT] == 1 && m.IsRace(Race.ELEMENTAL)),
            "Earth Invocation resolved immediately: two 2/3 Elementals with Taunt (AV_258t6)");
        Check(p2.Hero.Health == 30, "Earth Invocation does not damage the enemy hero");
        Check(Offers(g, p1).SequenceEqual(new[] { "AV_258t2", "AV_258t3", "AV_258t4" }),
            "the second choice offers the three Invocations not chosen first: " + string.Join(",", Offers(g, p1)));
        Check(!Offers(g, p1).Contains("AV_258t"), "the same Invocation cannot be chosen twice in a Battlecry");
        Check(p1.Hero.HeroPower.Card.Id == "AV_258pt7", "the placeholder stays installed until both choices complete");

        // Second choice: Fire Invocation.
        Answer(g, "AV_258t3");
        Check(p1.Choice == null && !g.Resolution.HasSuspendedEffect, "the Battlecry finished after the second choice");
        Check(p2.Hero.Health == 24 && p2.Hero.Damage == 6, "Fire Invocation dealt 6 damage to the enemy hero");
        string installed = p1.Hero.HeroPower.Card.Id;
        Check(installed == "AV_258p2" || installed == "AV_258pt4", "the installed power is one of the two Invocations not chosen (Water or Lightning): " + installed);
        Check(p1.Hero.HeroPower.Cost == 2 && p1.Hero.Armor == 5 && p1.UsedMana == 8 && !p1.Hero.HeroPower.IsExhausted,
            "the installed Invocation power costs 2, is ready, and the hero keeps 5 Armor / 8 mana spent");
        Check(p1.BoardZone.Count(m => m.Card.Id == "AV_258t6") == 2, "the two Earthen Guardians remain after the Battlecry completes");
        Check(g.HistoryFacts.Query.Plays().Any(f => f.ControllerId == p1.Id && f.DefinitionKnown && f.Definition.ReadDefinition().Id == "AV_258"),
            "history records the AV_258 hero card play");
        Check(g.HistoryFacts.Query.Damage().Any(f => f.VictimId == p2.Hero.Id && f.Amount == 6), "history records the 6 Fire Invocation damage");
        Check(g.HistoryFacts.Query.Summons().Count(f => f.DefinitionKnown && f.Definition.ReadDefinition().Id == "AV_258t6") == 2,
            "history records both Earthen Guardian summons");

        // Random installed power: across seeds both non-chosen Invocations appear; neither chosen Invocation ever does.
        var seen = new HashSet<string>();
        for (int seed = 1; seed <= 32; seed++)
        {
            var s = NewGame(CardClass.SHAMAN, CardClass.MAGE, seed: seed);
            var sp1 = s.Player1;
            PlayAny(s, sp1, "AV_258");
            Answer(s, "AV_258t4"); // Lightning first
            Answer(s, "AV_258t2"); // Water second
            string hp = sp1.Hero.HeroPower.Card.Id;
            Check(hp == "AV_258pt" || hp == "AV_258pt3", "seed " + seed + ": installed power must be Earth or Fire, got " + hp);
            Check(s.Player1.Choice == null && !s.Resolution.HasSuspendedEffect, "seed " + seed + ": Battlecry settled");
            seen.Add(hp);
        }
        Check(seen.Count == 2, "both unchosen Invocations appear as the installed power across seeds (" + string.Join(",", seen.OrderBy(x => x)) + ")");

        // Water and Lightning resolve immediately as well (chosen first/second): healed hero and damaged enemy minions.
        {
            var w = NewGame(CardClass.SHAMAN, CardClass.MAGE, seed: 5);
            var wp = w.Player1; var wo = w.Player2;
            w.Player1.Hero.TakeDamage(wo.Hero, 9);
            var croc = Place(wo, Croc); // 2/3: Lightning's 2 damage leaves a 2/1
            PlayAny(w, wp, "AV_258");
            Answer(w, "AV_258t2"); // Water: restore 6 to friendly characters
            Check(wp.Hero.Damage == 3, "Water Invocation resolved immediately: friendly hero healed 9 -> 3 damage");
            Check(Offers(w, wp).SequenceEqual(new[] { "AV_258t", "AV_258t3", "AV_258t4" }), "Water cannot be chosen again");
            Answer(w, "AV_258t4"); // Lightning: 2 damage to all enemy minions
            Check(croc.Damage == 2 && croc.Health == 1 && wo.Hero.Damage == 0, "Lightning Invocation dealt 2 to all enemy minions only (Croc 2/3 -> 2/1, enemy hero untouched)");
            string hp = wp.Hero.HeroPower.Card.Id;
            Check(hp == "AV_258pt" || hp == "AV_258pt3", "after choosing Water then Lightning the power is Earth or Fire: " + hp);
        }
    }

    private static void BrukanHeroPowers()
    {
        void Install(Game game, Controller p1, string powerId)
        {
            new ReplaceHeroPower(Cards.FromId(powerId)).Process(game, p1, p1.Hero, null, new TaskStack());
            Check(p1.Hero.HeroPower.Card.Id == powerId, "fixture: installed " + powerId);
        }

        // Earth Invocation (AV_258pt): Summon two 2/3 Taunt Elementals; once per turn; swaps to a different Invocation at
        // end of turn; the swapped power is ready on the next own turn.
        {
            var g = NewGame(CardClass.SHAMAN, CardClass.MAGE, seed: 37);
            var p1 = g.Player1;
            Install(g, p1, "AV_258pt");
            SetMana(p1, 10);
            var opt = HeroPowerOption(p1);
            Check(opt != null && g.Process(opt), "Earth Invocation hero power accepted without a target");
            Check(p1.UsedMana == 2 && p1.BoardZone.Count == 2
                && p1.BoardZone.All(m => m.Card.Id == "AV_258t6" && m.AttackDamage == 2 && m.Health == 3 && m[GameTag.TAUNT] == 1),
                "Earth Invocation hero power summoned two 2/3 Taunt Earthen Guardians for 2 mana");
            Check(p1.Hero.HeroPower.IsExhausted && HeroPowerOption(p1) == null && !p1.Options().OfType<HeroPowerTask>().Any(),
                "Earth Invocation hero power is once per turn");
            Check(p1.Hero.HeroPower.Card.Id == "AV_258pt", "the Invocation power does not swap before the end of the turn");
            End(g);
            string swapped = p1.Hero.HeroPower.Card.Id;
            Check(swapped == "AV_258p2" || swapped == "AV_258pt3" || swapped == "AV_258pt4", "at end of turn Earth swaps to a different Invocation: " + swapped);
            Check(!p1.Hero.HeroPower.IsExhausted && p1.Hero.HeroPower.Cost == 2, "the swapped Invocation power is ready");
            End(g);
            Check(g.CurrentPlayer == p1 && p1.Hero.HeroPower.Card.Id == swapped, "no swap at the opponent's turn end");
            Check(HeroPowerOption(p1) != null, "the swapped Invocation power is usable on the next own turn");
        }

        // Water Invocation (AV_258p2): Restore 6 Health to all friendly characters (hero and minions), not enemies.
        {
            var g = NewGame(CardClass.SHAMAN, CardClass.MAGE, seed: 37);
            var p1 = g.Player1; var p2 = g.Player2;
            var yeti = Place(p1, Yeti);
            p1.Hero.TakeDamage(p2.Hero, 10);
            yeti.TakeDamage(p2.Hero, 4);
            var enemy = Place(p2, Croc);
            enemy.TakeDamage(p1.Hero, 1);
            Install(g, p1, "AV_258p2");
            SetMana(p1, 10);
            var opt = HeroPowerOption(p1);
            Check(opt != null && g.Process(opt), "Water Invocation hero power accepted without a target");
            Check(p1.Hero.Damage == 4 && yeti.Damage == 0 && yeti.Health == 5, "Water Invocation restored 6 Health to the friendly hero (10 -> 4 damage) and Yeti (4 damage -> full)");
            Check(enemy.Damage == 1, "Water Invocation does not heal enemy characters");
            Check(p1.UsedMana == 2 && p1.Hero.HeroPower.IsExhausted && HeroPowerOption(p1) == null, "Water Invocation hero power costs 2 and is once per turn");
        }

        // Fire Invocation (AV_258pt3): Deal 6 damage to the enemy hero only.
        {
            var g = NewGame(CardClass.SHAMAN, CardClass.MAGE, seed: 37);
            var p1 = g.Player1; var p2 = g.Player2;
            var croc = Place(p2, Croc);
            Install(g, p1, "AV_258pt3");
            SetMana(p1, 10);
            var opt = HeroPowerOption(p1);
            Check(opt != null && g.Process(opt), "Fire Invocation hero power accepted without a target");
            Check(p2.Hero.Damage == 6 && p2.Hero.Health == 24 && p1.Hero.Damage == 0 && croc.Damage == 0,
                "Fire Invocation dealt 6 damage to the enemy hero only");
            Check(p1.UsedMana == 2 && p1.Hero.HeroPower.IsExhausted && HeroPowerOption(p1) == null, "Fire Invocation hero power costs 2 and is once per turn");
            Check(g.HistoryFacts.Query.Damage().Any(f => f.VictimId == p2.Hero.Id && f.Amount == 6), "history records the 6 Fire Invocation hero power damage");
        }

        // Lightning Invocation (AV_258pt4): Deal 2 damage to all enemy minions only.
        {
            var g = NewGame(CardClass.SHAMAN, CardClass.MAGE, seed: 37);
            var p1 = g.Player1; var p2 = g.Player2;
            var crocA = Place(p2, Croc); var crocB = Place(p2, Croc); var yeti = Place(p2, Yeti);
            var ally = Place(p1, Yeti);
            Install(g, p1, "AV_258pt4");
            SetMana(p1, 10);
            var opt = HeroPowerOption(p1);
            Check(opt != null && g.Process(opt), "Lightning Invocation hero power accepted without a target");
            Check(crocA.Damage == 2 && crocA.Health == 1 && crocB.Damage == 2 && crocB.Health == 1 && yeti.Damage == 2 && yeti.Health == 3,
                "Lightning Invocation dealt 2 damage to all enemy minions (Croc 2/3 -> 2/1, Yeti 4/5 -> 4/3)");
            Check(p2.Hero.Damage == 0 && ally.Damage == 0 && p1.Hero.Damage == 0, "Lightning Invocation leaves both heroes and friendly minions untouched");
            Check(p1.UsedMana == 2 && p1.Hero.HeroPower.IsExhausted && HeroPowerOption(p1) == null, "Lightning Invocation hero power costs 2 and is once per turn");
        }

        // Swap randomness: starting from Earth, every seed ends on a different Invocation and at least two of Water /
        // Fire / Lightning are reached.
        {
            var seen = new HashSet<string>();
            for (int seed = 1; seed <= 24; seed++)
            {
                var g = NewGame(CardClass.SHAMAN, CardClass.MAGE, seed: seed);
                var p1 = g.Player1;
                Install(g, p1, "AV_258pt");
                End(g);
                string hp = p1.Hero.HeroPower.Card.Id;
                Check(hp == "AV_258p2" || hp == "AV_258pt3" || hp == "AV_258pt4", "seed " + seed + ": Earth swaps to a different Invocation, got " + hp);
                seen.Add(hp);
            }
            Check(seen.Count >= 2, "Invocation swap is random across the other Invocations: " + string.Join(",", seen.OrderBy(x => x)));
        }
    }

    private static void BrukanBrann()
    {
        // Brann Bronzebeard (LOE_077): the Battlecry triggers twice. Each repetition is a complete two-choice recipe:
        // first Earth then Fire, then Water then Lightning. Both immediate effects resolve, the second choice of each
        // repetition excludes its own first choice, and the final hero power comes from the two Invocations that the
        // second repetition did not choose.
        var g = NewGame(CardClass.SHAMAN, CardClass.MAGE, seed: 37);
        var p1 = g.Player1; var p2 = g.Player2;
        Place(p1, Brann);
        var yeti = Place(p1, Yeti);
        yeti.TakeDamage(p2.Hero, 3);
        p1.Hero.TakeDamage(p2.Hero, 8);
        var wispA = Place(p2, "CS2_231"); // 1/1
        var wispB = Place(p2, "CS2_231"); // 1/1
        var heroCard = PlayAny(g, p1, "AV_258");
        Check(ReferenceEquals(p1.Hero, heroCard) && p1.Hero.Armor == 5 && p1.Hero.Damage == 8, "fixture: Brann + AV_258 installed; prior hero damage 8 carried over");
        Check(Offers(g, p1).SequenceEqual(new[] { "AV_258t", "AV_258t2", "AV_258t3", "AV_258t4" }), "Brann first repetition opens the four Invocation offers");
        Answer(g, "AV_258t"); // Earth
        Check(p1.BoardZone.Count(m => m.Card.Id == "AV_258t6") == 2, "first repetition Earth Invocation summoned two Earthen Guardians");
        Check(Offers(g, p1).SequenceEqual(new[] { "AV_258t2", "AV_258t3", "AV_258t4" }), "first repetition's second choice excludes Earth");
        Answer(g, "AV_258t3"); // Fire
        Check(p2.Hero.Damage == 6, "first repetition Fire Invocation dealt 6 to the enemy hero");
        Check(g.Resolution.HasSuspendedEffect && p1.Choice != null, "after the first repetition Brann's extra Battlecry suspends on its first choice");
        Check(Offers(g, p1).SequenceEqual(new[] { "AV_258t", "AV_258t2", "AV_258t3", "AV_258t4" }),
            "Brann's second repetition offers all four Invocations again: " + string.Join(",", Offers(g, p1)));
        string between = p1.Hero.HeroPower.Card.Id;
        Check(between == "AV_258p2" || between == "AV_258pt4", "the first repetition installed its unchosen Invocation (Water or Lightning): " + between);

        Answer(g, "AV_258t2"); // Water: restore 6 Health to all friendly characters
        Check(p1.Hero.Damage == 2 && yeti.Damage == 0 && yeti.Health == 5, "second repetition Water Invocation healed the friendly hero (8 -> 2 damage) and Yeti");
        Check(Offers(g, p1).SequenceEqual(new[] { "AV_258t", "AV_258t3", "AV_258t4" }), "second repetition's second choice excludes Water only");
        Answer(g, "AV_258t4"); // Lightning: 2 damage to all enemy minions
        Check(wispA.Zone == p2.GraveyardZone && wispB.Zone == p2.GraveyardZone && p2.Hero.Damage == 6,
            "second repetition Lightning Invocation killed both 1/1 Wisps and left the enemy hero at 6 damage");
        Check(p1.Choice == null && !g.Resolution.HasSuspendedEffect, "both Battlecry repetitions settled");
        string final = p1.Hero.HeroPower.Card.Id;
        Check(final == "AV_258pt" || final == "AV_258pt3", "the final hero power is one of the two Invocations not chosen by the second repetition (Earth or Fire): " + final);
        Check(p1.Hero.HeroPower.Cost == 2 && !p1.Hero.HeroPower.IsExhausted && p1.Hero.Armor == 5 && p1.UsedMana == 8,
            "final state: 5 Armor, 8 mana, ready 2-mana Invocation power");
        Check(p1.BoardZone.Count(m => m.Card.Id == "AV_258t6") == 2 && p1.BoardZone.Count == 4,
            "board has Brann, the Yeti and exactly the two Earthen Guardians from the first repetition");
    }

    private static void BrukanSuppression()
    {
        var g = NewGame(CardClass.SHAMAN, CardClass.MAGE, seed: 37);
        var p1 = g.Player1; var p2 = g.Player2;
        PlayAny(g, p1, "AV_258");
        Answer(g, "AV_258t");
        Answer(g, "AV_258t3");
        string installed = p1.Hero.HeroPower.Card.Id;
        Check(installed == "AV_258p2" || installed == "AV_258pt4", "fixture: Water or Lightning installed");
        var mb = Place(p2, Mindbreaker);
        Check(!p1.Options().OfType<HeroPowerTask>().Any() && HeroPowerOption(p1) == null && HeroPowerOption(p1, p2.Hero) == null,
            "Mindbreaker (ICC_902) disables Bru'kan's Invocation hero power");
        Kill(g, mb);
        Check(p1.Options().OfType<HeroPowerTask>().Any(), "the Invocation hero power is usable again once Mindbreaker leaves play");
    }

    private static void BrukanCloneSnapshotCanonical()
    {
        // Suspend at the second Invocation choice: CloneExact and SaveSnapshot/LoadSnapshot restore the same canonical
        // and recorded state, the same pending choice, and the remembered first pick; finishing the recipe in each
        // branch reaches the same state (including the random installed power).
        var g = NewGame(CardClass.SHAMAN, CardClass.MAGE, seed: 37);
        var p1 = g.Player1;
        PlayAny(g, p1, "AV_258");
        Answer(g, "AV_258t");
        Check(g.Resolution.HasSuspendedEffect && Offers(g, p1).SequenceEqual(new[] { "AV_258t2", "AV_258t3", "AV_258t4" }), "fixture: suspended at the second choice");
        string state = Canonical.State(g);
        string recorded = Canonical.RecordedState(g);
        var branches = new List<(string Label, Game Copy)>
        {
            ("original", g), ("CloneExact", g.CloneExact(history: true)), ("snapshot", Game.LoadSnapshot(g.SaveSnapshot()))
        };
        foreach (var (label, copy) in branches)
        {
            var cp = copy.Player1; var co = copy.ControllerById(g.Player2.Id);
            Check(Canonical.State(copy) == state && Canonical.RecordedState(copy) == recorded,
                label + ": pending second Invocation choice keeps canonical and recorded state byte-identical");
            Check(cp.Hero.Card.Id == "AV_258" && cp.Hero.Armor == 5 && cp.Hero.HeroPower.Card.Id == "AV_258pt7",
                label + ": hero, 5 Armor and placeholder power survive restore");
            Check(copy.Resolution.HasSuspendedEffect && cp.Choice != null && Offers(copy, cp).SequenceEqual(new[] { "AV_258t2", "AV_258t3", "AV_258t4" }),
                label + ": restored pending choice offers the three remaining Invocations");
            Answer(copy, "AV_258t3");
            Check(cp.Choice == null && !copy.Resolution.HasSuspendedEffect && co.Hero.Damage == 6,
                label + ": restored recipe resolves Fire and settles");
            string hp = cp.Hero.HeroPower.Card.Id;
            Check(hp == "AV_258p2" || hp == "AV_258pt4", label + ": restored recipe installs one of the two unchosen Invocations: " + hp);
        }
        string final = Canonical.State(g);
        string recordedFinal = Canonical.RecordedState(g);
        Check(branches.All(b => Canonical.State(b.Copy) == final && Canonical.RecordedState(b.Copy) == recordedFinal),
            "original, CloneExact and snapshot reach the same canonical/recorded state after the same second pick");
        Check(p1.Hero.HeroPower.Card.Id == "AV_258p2" || p1.Hero.HeroPower.Card.Id == "AV_258pt4", "original installed an unchosen Invocation after the restored branches completed");

        // Pending-choice isolation: answering in a clone must not advance the original suspended game.
        var g2 = NewGame(CardClass.SHAMAN, CardClass.MAGE, seed: 37);
        var p2 = g2.Player1;
        PlayAny(g2, p2, "AV_258");
        Answer(g2, "AV_258t");
        var clone = g2.CloneExact(history: true);
        Answer(clone, "AV_258t2");
        Check(clone.Player1.Choice == null && !clone.Resolution.HasSuspendedEffect
            && (clone.Player1.Hero.HeroPower.Card.Id == "AV_258pt3" || clone.Player1.Hero.HeroPower.Card.Id == "AV_258pt4"),
            "the clone finishes the recipe independently and installs Fire or Lightning");
        Check(g2.Player1.Choice != null && g2.Resolution.HasSuspendedEffect && Offers(g2, p2).SequenceEqual(new[] { "AV_258t2", "AV_258t3", "AV_258t4" })
            && p2.Hero.HeroPower.Card.Id == "AV_258pt7" && g2.Player1.Opponent.Hero.Damage == 0,
            "the original game remains suspended at the second choice and untouched");
    }

    // ------------------------------------------------------------------ AV_207 Xyrella, the Devout

    private static void XyrellaBattlecry()
    {
        var g = NewGame(CardClass.PRIEST, CardClass.MAGE, seed: 37);
        Controller p1 = g.Player1, p2 = g.Player2;
        // Friendly Deathrattle deaths, in this order: Leper Gnome (2 to enemy hero), Loot Hoarder (draw), Harvest Golem (2/1).
        var leper = Place(p1, LeperGnome); Kill(g, leper);
        Check(p2.Hero.Damage == 2, "fixture: the dying Leper Gnome's own Deathrattle dealt 2 to the enemy hero");
        AddDeck(p1, Yeti); // drawn by Loot Hoarder's own Deathrattle
        var loot = Place(p1, LootHoarder); int handBeforeLootDeath = p1.HandZone.Count; Kill(g, loot);
        Check(p1.HandZone.Count == handBeforeLootDeath + 1 && p1.HandZone.Any(c => c.Card.Id == Yeti), "fixture: the dying Loot Hoarder drew a card");
        AddDeck(p1, Croc); // drawn by the Deathrattle Xyrella replays
        var golem = Place(p1, HarvestGolem); Kill(g, golem);
        var golemToken = p1.BoardZone.Single(m => m.Card.Id == "skele21");
        Check(golemToken.AttackDamage == 2 && golemToken.Health == 1, "fixture: the dying Harvest Golem summoned a 2/1 Damaged Golem");
        var yeti = Place(p1, Yeti); Kill(g, yeti);
        var enemyLeper = Place(p2, LeperGnome); Kill(g, enemyLeper);
        Check(p1.Hero.Damage == 2, "fixture: the dying enemy Leper Gnome dealt 2 to the friendly hero");
        var aliveLeper = Place(p1, LeperGnome); // still alive when Xyrella is played: its Deathrattle must not be triggered
        int p2DamageBefore = p2.Hero.Damage;     // 2 from its own death
        int p1DamageBefore = p1.Hero.Damage;     // 2 from the enemy Leper Gnome
        int handBefore = p1.HandZone.Count;
        var heroCard = PlayAny(g, p1, "AV_207");
        Check(ReferenceEquals(p1.Hero, heroCard) && p1.Hero.Card.Id == "AV_207" && p1.UsedMana == 8 && p1.Hero.Armor == 5 && p1.HeroClass == CardClass.PRIEST,
            "AV_207 replaced the hero for 8 mana, granted 5 Armor and kept the Priest class");
        Check(p1.Hero.HeroPower.Card.Id == "AV_207p" && p1.Hero.HeroPower.Cost == 2 && !p1.Hero.HeroPower.IsExhausted,
            "AV_207 starts with the 2-mana Holy Touch hero power (AV_207p)");
        Check(p1.Choice == null && !g.Resolution.HasSuspendedEffect, "Xyrella's Battlecry has no player choices");
        Check(p2.Hero.Damage == p2DamageBefore + 2, "the Battlecry re-triggered Leper Gnome's printed Deathrattle: +2 damage to the enemy hero (" + p2.Hero.Damage + ")");
        Check(p1.HandZone.Count == handBefore + 1, "the Battlecry re-triggered Loot Hoarder's printed Deathrattle: drew one card");
        var tokens = p1.BoardZone.Where(m => m.Card.Id == "skele21").ToArray();
        Check(tokens.Length == 2, "the Battlecry re-triggered Harvest Golem's printed Deathrattle: a second 2/1 Damaged Golem was summoned");
        Check(p1.Hero.Damage == p1DamageBefore, "the enemy Leper Gnome's Deathrattle was not triggered by the friendly-only Battlecry");
        Check(p2.Hero.Damage == 4, "exactly the friendly Leper Gnome's Deathrattle hit the enemy hero again (total 4 damage)");
        Check(aliveLeper.Zone == p1.BoardZone && aliveLeper.IsDead == false, "the friendly Deathrattle minion still alive on the board was not triggered");
        Check(g.HistoryFacts.Query.Plays().Any(f => f.ControllerId == p1.Id && f.DefinitionKnown && f.Definition.ReadDefinition().Id == "AV_207"),
            "history records the AV_207 hero card play");
        var leperHits = g.HistoryFacts.Query.Damage().Where(f => f.VictimId == p2.Hero.Id && f.SourceId == leper.Id).ToArray();
        Check(leperHits.Length == 2 && leperHits.All(f => f.Amount == 2),
            "history records two 2-damage Leper Gnome hits: the natural death and Xyrella's replay from the dead minion's body (the source a natural Deathrattle uses)");
        Check(g.HistoryFacts.Query.Summons().Count(f => f.DefinitionKnown && f.Definition.ReadDefinition().Id == "skele21") == 2,
            "history records both Damaged Golem summons (death + Xyrella replay)");
    }

    private static void XyrellaDeathrattleOrderAndCap()
    {
        // Death order: the replayed effects resolve oldest death first: Loot Hoarder draw -> Leper Gnome damage ->
        // Harvest Golem summon. There is no randomness in the order.
        {
            var g = NewGame(CardClass.PRIEST, CardClass.MAGE, seed: 37);
            var p1 = g.Player1; var p2 = g.Player2;
            AddDeck(p1, Yeti); // drawn by Loot Hoarder's own death
            var loot = Place(p1, LootHoarder); Kill(g, loot);
            Check(p1.HandZone.Any(c => c.Card.Id == Yeti), "fixture: Loot Hoarder's own Deathrattle drew the Yeti");
            AddDeck(p1, Croc); // drawn by the replayed Loot Hoarder Deathrattle
            var leper = Place(p1, LeperGnome); Kill(g, leper);
            var golem = Place(p1, HarvestGolem); Kill(g, golem);
            int summonsBefore = g.HistoryFacts.Query.Summons().Count();
            int p2HeroBefore = p2.Hero.Damage;
            Check(p2HeroBefore == 2 && p1.BoardZone.Any(m => m.Card.Id == "skele21"), "fixture: Leper Gnome death damage and the Damaged Golem token already exist");
            PlayAny(g, p1, "AV_207");
            var drawnCroc = p1.HandZone.Single(c => c.Card.Id == Croc);
            var drawFact = g.HistoryFacts.Query.HandEntries().Single(f => f.EntryKind == HistoryHandEntryKind.Draw && f.EntityId == drawnCroc.Id);
            var damageFact = g.HistoryFacts.Query.Damage().Where(f => f.SourceId == leper.Id && f.VictimId == p2.Hero.Id && f.Amount == 2).OrderBy(f => f.Sequence).Last();
            var summonFact = g.HistoryFacts.Query.Summons().Skip(summonsBefore).Single(f => f.DefinitionKnown && f.Definition.ReadDefinition().Id == "skele21");
            Check(p2.Hero.Damage == p2HeroBefore + 2, "fixture: Xyrella re-triggered the Leper Gnome Deathrattle once");
            Check(drawFact.Sequence < damageFact.Sequence && damageFact.Sequence < summonFact.Sequence,
                "Xyrella triggers the Deathrattles in death order: Loot Hoarder draw (" + drawFact.Sequence + ") -> Leper Gnome damage (" + damageFact.Sequence + ") -> Harvest Golem summon (" + summonFact.Sequence + ")");
        }

        // Cap: a Battlecry triggers at most 30 Deathrattles (wiki ruling), even when 31 friendly Deathrattle minions
        // died this game. 31 Leper Gnomes death-trigger 62 damage into the enemy hero's Armor; Xyrella adds exactly 60.
        {
            var g = NewGame(CardClass.PRIEST, CardClass.MAGE, seed: 37);
            var p1 = g.Player1; var p2 = g.Player2;
            p2.Hero.GainArmor(p2.Hero, 200);
            Check(p2.Hero.Armor == 200 && p2.Hero.Health == 30, "fixture: enemy hero holds 200 Armor");
            for (int i = 0; i < 31; i++)
            {
                var leper = Place(p1, LeperGnome);
                Kill(g, leper);
            }
            Check(g.HistoryFacts.Query.Deaths().Count(f => f.ControllerId == p1.Id && f.DefinitionKnown && f.Definition.ReadDefinition().Id == LeperGnome) == 31,
                "fixture: 31 friendly Leper Gnome deaths recorded");
            Check(p2.Hero.Armor == 200 - 62 && p2.Hero.Health == 30 && p2.Hero.Damage == 0, "fixture: the 31 dying Leper Gnomes dealt 62 to the enemy hero's Armor");
            PlayAny(g, p1, "AV_207");
            Check(p2.Hero.Armor == 200 - 62 - 60 && p2.Hero.Health == 30 && p2.Hero.Damage == 0,
                "Xyrella triggered only the first 30 Deathrattles: 200 - 62 - 60 = 78 Armor remains (31 would leave 76)");
            Check(p1.Hero.Armor == 5 && p1.Hero.Damage == 0, "Xyrella herself granted 5 Armor and took no damage");
        }
    }

    private static void XyrellaHeroPower()
    {
        var g = NewGame(CardClass.PRIEST, CardClass.MAGE, seed: 37);
        var p1 = g.Player1; var p2 = g.Player2;
        AddDeck(p1, Yeti); AddDeck(p1, Yeti); AddDeck(p2, Croc); AddDeck(p2, Croc); // turn-start draws, no fatigue
        var yeti = Place(p1, Yeti);
        yeti.TakeDamage(p2.Hero, 3);
        p1.Hero.TakeDamage(p2.Hero, 4);
        var heroCard = PlayAny(g, p1, "AV_207");
        Check(ReferenceEquals(p1.Hero, heroCard) && p1.Hero.Card.Id == "AV_207" && p1.UsedMana == 8 && p1.Hero.Armor == 5, "AV_207 replaces the hero, costs 8 and grants 5 Armor");
        Check(p1.Hero.HeroPower.Card.Id == "AV_207p" && p1.Hero.HeroPower.Cost == 2 && !p1.Hero.HeroPower.IsExhausted, "Xyrella starts with Holy Touch (AV_207p, 2 mana)");
        Check(p1.Hero.Damage == 4, "hero card replacement keeps the hero's current damage (4)");

        // Targeted power: options for both heroes and all minions, no untargeted option.
        var hpOptions = p1.Options().OfType<HeroPowerTask>().ToArray();
        Check(HeroPowerOption(p1) == null && hpOptions.Length > 0 && hpOptions.All(t => t.ActionTarget is ICharacter), "Holy Touch requires a character target (no untargeted option)");
        Check(hpOptions.Any(t => ReferenceEquals(t.ActionTarget, p1.Hero)) && hpOptions.Any(t => ReferenceEquals(t.ActionTarget, p2.Hero))
            && hpOptions.Any(t => ReferenceEquals(t.ActionTarget, yeti)), "Holy Touch can target any character (both heroes and minions)");

        SetMana(p1, 10);
        Check(UseHeroPower(g, p1, yeti), "Holy Touch accepted targeting the damaged friendly Yeti");
        Check(yeti.Damage == 0 && yeti.Health == 5 && p1.UsedMana == 2, "Holy Touch restored 5 Health: Yeti at 3 damage -> full 4/5, for 2 mana");
        Check(p1.Hero.HeroPower.IsExhausted && HeroPowerOption(p1, p2.Hero) == null && !p1.Options().OfType<HeroPowerTask>().Any(), "Holy Touch is once per turn");
        Check(p1.Hero.HeroPower.Card.Id == "AV_207p", "the hero power does not flip before the end of the turn");

        End(g);
        Check(p1.Hero.HeroPower.Card.Id == "AV_207p2" && p1.Hero.HeroPower.Cost == 2 && !p1.Hero.HeroPower.IsExhausted,
            "at the end of the turn Holy Touch flips to Void Spike (AV_207p2), freshly usable");
        Check(g.CurrentPlayer == p2, "fixture: opponent's turn");
        End(g);
        Check(g.CurrentPlayer == p1 && p1.Hero.HeroPower.Card.Id == "AV_207p2", "Void Spike stays through the opponent's turn");
        SetMana(p1, 10);
        Check(UseHeroPower(g, p1, p2.Hero), "Void Spike accepted targeting the enemy hero");
        Check(p2.Hero.Damage == 5 && p2.Hero.Health == 25 && p1.UsedMana == 2, "Void Spike dealt 5 damage to the enemy hero for 2 mana");
        Check(p1.Hero.HeroPower.IsExhausted && HeroPowerOption(p1, p2.Hero) == null, "Void Spike is once per turn");
        Check(g.HistoryFacts.Query.Damage().Any(f => f.VictimId == p2.Hero.Id && f.Amount == 5), "history records the 5 Void Spike damage");
        End(g);
        Check(p1.Hero.HeroPower.Card.Id == "AV_207p", "at the end of the next own turn Void Spike flips back to Holy Touch");
        End(g);
        Check(g.CurrentPlayer == p1 && p1.Hero.HeroPower.Card.Id == "AV_207p" && !p1.Hero.HeroPower.IsExhausted && HeroPowerOption(p1, p2.Hero) != null,
            "Holy Touch is usable again on the following own turn");

        // Void Spike damages and kills minions too: a 2/3 Croc dies to 5 damage.
        var g2 = NewGame(CardClass.PRIEST, CardClass.MAGE, seed: 37);
        var p21 = g2.Player1; var p22 = g2.Player2;
        var croc = Place(p22, Croc);
        PlayAny(g2, p21, "AV_207");
        End(g2); End(g2);
        Check(g2.CurrentPlayer == p21 && p21.Hero.HeroPower.Card.Id == "AV_207p2", "fixture: Void Spike active after the flip");
        SetMana(p21, 10);
        Check(UseHeroPower(g2, p21, croc), "Void Spike accepted targeting an enemy 2/3 Croc");
        Check(croc.Zone == p22.GraveyardZone && p22.BoardZone.Count == 0, "Void Spike's 5 damage killed the 2/3 Croc");
        Check(g2.HistoryFacts.Query.Damage().Any(f => f.VictimId == croc.Id && f.HealthDamage > 0), "history records the Void Spike damage to the Croc");
    }

    private static void XyrellaSuppressionClone()
    {
        // Hero power suppression by Mindbreaker.
        var g = NewGame(CardClass.PRIEST, CardClass.MAGE, seed: 37);
        var p1 = g.Player1; var p2 = g.Player2;
        AddDeck(p1, Yeti); AddDeck(p1, Yeti); AddDeck(p2, Croc); AddDeck(p2, Croc); // turn-start draws, no fatigue
        PlayAny(g, p1, "AV_207");
        var mb = Place(p2, Mindbreaker);
        SetMana(p1, 10);
        Check(!p1.Options().OfType<HeroPowerTask>().Any() && HeroPowerOption(p1, p2.Hero) == null, "Mindbreaker (ICC_902) disables Holy Touch");
        Kill(g, mb);
        Check(HeroPowerOption(p1, p2.Hero) != null, "Holy Touch is usable again once Mindbreaker leaves play");

        // Clone / snapshot / history / canonical at a used-Void-Spike state.
        var yeti = Place(p1, Yeti);
        yeti.TakeDamage(p2.Hero, 3);
        Check(UseHeroPower(g, p1, yeti), "fixture: Holy Touch heals the Yeti");
        Check(yeti.Damage == 0, "fixture: Yeti healed to full");
        End(g); End(g);
        Check(g.CurrentPlayer == p1 && p1.Hero.HeroPower.Card.Id == "AV_207p2", "fixture: Void Spike active on turn 2");
        Check(UseHeroPower(g, p1, p2.Hero), "fixture: Void Spike hits the enemy hero");
        Check(p2.Hero.Damage == 5, "fixture: enemy hero took 5 damage");
        string state = Canonical.State(g);
        string recorded = Canonical.RecordedState(g);
        var branches = new List<(string Label, Game Copy)>
        {
            ("original", g), ("CloneExact", g.CloneExact(history: true)), ("snapshot", Game.LoadSnapshot(g.SaveSnapshot()))
        };
        foreach (var (label, copy) in branches)
        {
            var cp = copy.Player1; var ce = copy.ControllerById(p2.Id);
            Check(Canonical.State(copy) == state && Canonical.RecordedState(copy) == recorded, label + ": canonical and recorded state identical");
            Check(cp.Hero.Card.Id == "AV_207" && cp.Hero.Armor == 5 && cp.Hero.HeroPower.Card.Id == "AV_207p2" && ce.Hero.Damage == 5,
                label + ": Xyrella, 5 Armor, Void Spike and enemy hero damage survive restore");
            Check(cp.Hero.HeroPower.IsExhausted, label + ": the used Void Spike remains exhausted");
        }
        // Independence: ending the turn in a clone flips its power; the original game stays on the exhausted Void Spike.
        var clone = g.CloneExact(history: true);
        End(clone);
        Check(clone.Player1.Hero.HeroPower.Card.Id == "AV_207p", "the clone's Void Spike flips to Holy Touch at the end of its turn");
        Check(p1.Hero.HeroPower.Card.Id == "AV_207p2" && p1.Hero.HeroPower.IsExhausted, "the original game's Void Spike is unaffected by the clone's turn");
        Check(g.HistoryFacts.Query.Plays().Any(f => f.ControllerId == p1.Id && f.DefinitionKnown && f.Definition.ReadDefinition().Id == "AV_207"), "history records the AV_207 hero play");
        Check(g.HistoryFacts.Query.Damage().Any(f => f.VictimId == p2.Hero.Id && f.SourceId == p1.Hero.HeroPower.Id && f.Amount == 5),
            "history attributes the 5 Void Spike damage to the hero power entity");
    }

    // ------------------------------------------------------------------ TOY_829 The Headless Horseman

    private static void HeadlessBattlecry()
    {
        var g = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE, seed: 37);
        Controller p1 = g.Player1, p2 = g.Player2;
        var golem = Place(p2, WarGolem); // 7/7: highest Attack
        var yeti = Place(p2, Yeti);       // 4/5
        var croc = Place(p2, Croc);       // 2/3
        var heroCard = PlayAny(g, p1, "TOY_829");
        Check(ReferenceEquals(p1.Hero, heroCard) && p1.Hero.Card.Id == "TOY_829" && p1.Hero.Card.Type == CardType.HERO, "playing TOY_829 replaces the hero");
        Check(p1.UsedMana == 6 && p1.Hero.Armor == 5 && p1.Hero.Health == 30 && p1.HeroClass == CardClass.DEATHKNIGHT, "TOY_829 paid 6 mana, granted 5 Armor and kept the Death Knight class and 30 Health");
        Check(p1.Hero.HeroPower != null && p1.Hero.HeroPower.Card.Id == "TOY_829hp3" && p1.Hero.HeroPower.Cost == 2 && !p1.Hero.HeroPower.IsExhausted,
            "TOY_829 installs the printed initial Pulsing Pumpkins hero power (TOY_829hp3, 2 mana)");
        Check(p1.Choice == null && !g.Resolution.HasSuspendedEffect, "the Battlecry has no player choices");
        Check(golem.Zone == p2.GraveyardZone, "the highest-Attack enemy minion (7/7 War Golem) was destroyed");
        Check(yeti.Zone == p2.BoardZone && croc.Zone == p2.BoardZone && yeti.Damage == 0 && croc.Damage == 0, "the lower-Attack enemy minions survive untouched");
        Check(p1.DeckZone.Count == 1 && p1.DeckZone.Single().Card.Id == "TOY_829t" && p1.DeckZone.Single().Card[GameTag.CASTSWHENDRAWN] == 1,
            "the printed Horseman's Head (TOY_829t, Casts When Drawn) was shuffled into the controller's deck");
        Check(!p1.HandZone.Any(c => c.Card.Id == "TOY_829t") && p1.Hero.Card.Id == "TOY_829", "the Head is in the deck and the hero is still the headless form");
        Check(g.HistoryFacts.Query.Plays().Any(f => f.ControllerId == p1.Id && f.DefinitionKnown && f.Definition.ReadDefinition().Id == "TOY_829"),
            "history records The Headless Horseman hero play");
        Check(g.HistoryFacts.Query.Deaths().Any(f => f.ControllerId == p2.Id && f.DefinitionKnown && f.Definition.ReadDefinition().Id == WarGolem),
            "history records the destroyed War Golem's death");
        Check(g.HistoryFacts.Query.Shuffles().Any(f => f.DestinationControllerId == p1.Id && g.IdEntityDic.TryGetValue(f.EntityId, out var shuffled) && shuffled.Card.Id == "TOY_829t"),
            "history records the Head shuffle into the controller's deck");

        // No enemy minion: nothing is destroyed, the Head is still shuffled and the hero is installed.
        {
            var n = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE, seed: 37);
            var np1 = n.Player1; var np2 = n.Player2;
            PlayAny(n, np1, "TOY_829");
            Check(np2.BoardZone.Count == 0 && np2.Hero.Damage == 0 && np1.Hero.Card.Id == "TOY_829" && np1.Hero.Armor == 5, "with no enemy minions nothing is destroyed; hero still replaced with 5 Armor");
            Check(np1.DeckZone.Count == 1 && np1.DeckZone.Single().Card.Id == "TOY_829t", "the Head is shuffled even when no enemy minion was destroyed");
        }

        // Tie among the highest-Attack enemy minions: exactly one tied minion is destroyed, uniformly at random.
        {
            var seen = new HashSet<int>();
            for (int seed = 1; seed <= 24; seed++)
            {
                var t = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE, seed: seed);
                var tp1 = t.Player1; var tp2 = t.Player2;
                var a = Place(tp2, Yeti);
                var b = Place(tp2, Yeti);
                var low = Place(tp2, Croc);
                PlayAny(t, tp1, "TOY_829");
                bool aDead = a.Zone == tp2.GraveyardZone;
                bool bDead = b.Zone == tp2.GraveyardZone;
                Check(aDead ^ bDead, "seed " + seed + ": exactly one of the two tied highest-Attack Yetis is destroyed");
                Check(low.Zone == tp2.BoardZone && tp2.BoardZone.Count == 2, "seed " + seed + ": the lower-Attack Croc and the surviving Yeti remain on the board");
                seen.Add(aDead ? 0 : 1);
            }
            Check(seen.Count == 2, "the highest-Attack tie is broken uniformly at random: both tied Yetis were destroyed across seeds");
        }
    }

    private static void HeadlessHeroPower()
    {
        // Initial Pulsing Pumpkins (TOY_829hp3): targeted 3 damage, no Discover; once per turn; refreshes next own turn.
        {
            var g = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE, seed: 37);
            var p1 = g.Player1; var p2 = g.Player2;
            AddDeck(p1, Yeti); AddDeck(p1, Yeti); AddDeck(p2, Croc); AddDeck(p2, Croc); // turn-start draws, no fatigue
            var croc = Place(p2, Croc);
            var yeti = Place(p2, Yeti); // 4 Attack: destroyed by the Battlecry, leaving Croc
            PlayAny(g, p1, "TOY_829");
            Check(yeti.Zone == p2.GraveyardZone && croc.Zone == p2.BoardZone, "fixture: the Battlecry destroyed the 4-Attack Yeti; the 2/3 Croc remains");
            Check(HeroPowerOption(p1) == null, "Pulsing Pumpkins is a targeted hero power: no untargeted option exists");
            SetMana(p1, 10);
            var hpOptions = p1.Options().OfType<HeroPowerTask>().ToArray();
            Check(hpOptions.Length == 3 && hpOptions.Any(t => ReferenceEquals(t.ActionTarget, p1.Hero)) && hpOptions.Any(t => ReferenceEquals(t.ActionTarget, p2.Hero))
                && hpOptions.Any(t => ReferenceEquals(t.ActionTarget, croc)),
                "initial Pulsing Pumpkins offers one option per character (both heroes and the enemy Croc are legal targets): " + hpOptions.Length);
            Check(UseHeroPower(g, p1, p2.Hero), "initial Pulsing Pumpkins accepted targeting the enemy hero");
            Check(p2.Hero.Damage == 3 && p2.Hero.Health == 27 && p1.UsedMana == 2, "initial Pulsing Pumpkins dealt 3 damage to the enemy hero for 2 mana");
            Check(p1.Choice == null && p1.HandZone.Count == 0 && p1.GraveyardZone.All(c => c.Card.Id != "TOY_829t"),
                "initial Pulsing Pumpkins does not Discover and does not touch the Head");
            Check(p1.Hero.HeroPower.IsExhausted && !p1.Options().OfType<HeroPowerTask>().Any(), "initial Pulsing Pumpkins is once per turn");
            End(g);
            Check(g.CurrentPlayer == p2, "fixture: opponent's turn");
            End(g);
            Check(g.CurrentPlayer == p1 && !p1.Hero.HeroPower.IsExhausted && HeroPowerOption(p1, p2.Hero) != null,
                "the hero power refreshes at the start of the next own turn");
            SetMana(p1, 10);
            Check(UseHeroPower(g, p1, croc), "initial Pulsing Pumpkins accepted targeting the 2/3 Croc on the next turn");
            Check(croc.Zone == p2.GraveyardZone && p2.BoardZone.Count == 0 && p2.Hero.Damage == 3, "initial Pulsing Pumpkins' 3 damage killed the 2/3 Croc");
            Check(p1.Hero.HeroPower.Card.Id == "TOY_829hp3" && p1.UsedMana == 2, "the initial power stays installed (no swap) until the Head is drawn");
            Check(g.HistoryFacts.Query.Damage().Any(f => f.VictimId == p2.Hero.Id && f.Amount == 3), "history records the 3 Pulsing Pumpkins damage");
        }

        // Hero power suppression by Mindbreaker.
        {
            var g = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE, seed: 37);
            var p1 = g.Player1; var p2 = g.Player2;
            PlayAny(g, p1, "TOY_829");
            var mb = Place(p2, Mindbreaker);
            SetMana(p1, 10);
            Check(!p1.Options().OfType<HeroPowerTask>().Any() && HeroPowerOption(p1, p2.Hero) == null, "Mindbreaker (ICC_902) disables Pulsing Pumpkins");
            Kill(g, mb);
            Check(HeroPowerOption(p1, p2.Hero) != null, "Pulsing Pumpkins is usable again once Mindbreaker leaves play");
        }
    }

    private static void HeadlessHeadDrawAndUpgradedPower()
    {
        var g = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE, seed: 37);
        var p1 = g.Player1; var p2 = g.Player2;
        AddDeck(p1, Yeti); AddDeck(p1, Yeti); AddDeck(p2, Croc); AddDeck(p2, Croc); // turn-start draws, no fatigue
        var croc = Place(p2, Croc);   // 2/3: survives the Battlecry
        var yeti = Place(p2, Yeti);   // 4/5: destroyed by the Battlecry
        PlayAny(g, p1, "TOY_829");
        Check(yeti.Zone == p2.GraveyardZone && croc.Zone == p2.BoardZone, "fixture: Battlecry destroyed the 4-Attack Yeti, Croc survives");
        Check(p1.Hero.Armor == 5 && p1.Hero.Damage == 0 && p1.Hero.Health == 30, "fixture: fresh Headless Horseman has 5 Armor and 30 Health");
        p1.Hero.TakeDamage(p2.Hero, 7); // 5 Armor absorbs 5, 2 damage to Health
        Check(p1.Hero.Armor == 0 && p1.Hero.Damage == 2 && p1.Hero.Health == 28, "fixture: hero is at 28 Health (2 damage) with no Armor left");
        p1.Hero.GainArmor(p1.Hero, 6);
        Check(p1.Hero.Armor == 6, "fixture: hero now holds 6 Armor");
        var head = p1.DeckZone.Single(c => c.Card.Id == "TOY_829t");
        int deckBefore = p1.DeckZone.Count;
        int handBefore = p1.HandZone.Count;
        DrawFromDeck(g, p1, head);
        Check(p1.Hero.Card.Id == "TOY_829t2" && p1.Hero.Card.Type == CardType.HERO, "drawing and casting the Head replaces the hero with TOY_829t2 (with-head form)");
        Check(p1.Hero.Armor == 6 && p1.Hero.Damage == 2 && p1.Hero.Health == 28 && p1.Hero.BaseHealth == 30,
            "the with-head form keeps the current 6 Armor, 2 damage and 28 Health; no extra Armor is granted (TOY_829t2 prints none)");
        Check(p1.Hero.HeroPower.Card.Id == "TOY_829hp" && p1.Hero.HeroPower.Cost == 2 && !p1.Hero.HeroPower.IsExhausted && p1.Hero.HeroPower.Card[GameTag.DISCOVER] == 1,
            "the hero power is upgraded to TOY_829hp Pulsing Pumpkins (Deal 3 damage. Discover an Undead), unbuffed 2-mana and ready");
        Check(p1.HeroClass == CardClass.DEATHKNIGHT && p1.Hero.Card[GameTag.ARMOR] == 0, "hero class stays Death Knight; the token prints no Armor");
        Check(head.Zone == p1.GraveyardZone && p1.HandZone.Count == handBefore && p1.DeckZone.Count == deckBefore - 1 && p1.DeckZone.All(c => c.Card.Id != "TOY_829t"),
            "the drawn Head is cast and consumed to the graveyard (not kept in hand or deck)");
        Check(g.HistoryFacts.Query.Casts().Any(f => f.ControllerId == p1.Id && f.DefinitionKnown && f.Definition.ReadDefinition().Id == "TOY_829t"),
            "history records the Head as a cast spell");
        Check(p1.Hero.Weapon == null && p1.Hero.HeroPower.Card.Id == "TOY_829hp", "fixture: with-head hero and upgraded power installed");

        // Upgraded Pulsing Pumpkins: Deal 3 damage first, then Discover an Undead (three distinct implemented Undead
        // minions); the chosen card goes to hand.
        Check(HeroPowerOption(p1) == null, "upgraded Pulsing Pumpkins is targeted (no untargeted option)");
        SetMana(p1, 10);
        var hpOptions = p1.Options().OfType<HeroPowerTask>().ToArray();
        Check(hpOptions.Length == 3 && hpOptions.Any(t => ReferenceEquals(t.ActionTarget, p2.Hero)) && hpOptions.Any(t => ReferenceEquals(t.ActionTarget, croc))
            && hpOptions.Any(t => ReferenceEquals(t.ActionTarget, p1.Hero)), "upgraded Pulsing Pumpkins can target any character");
        Check(UseHeroPower(g, p1, p2.Hero), "upgraded Pulsing Pumpkins accepted targeting the enemy hero");
        Check(p2.Hero.Damage == 3 && p2.Hero.Health == 27 && p1.UsedMana == 2, "upgraded Pulsing Pumpkins dealt 3 damage first, for 2 mana");
        Check(p1.Choice != null && g.Resolution.HasSuspendedEffect, "then the Undead Discover opened as a suspended choice");
        var offers = p1.Choice.Choices.Select(id => g.IdEntityDic[id].Card).ToArray();
        Check(offers.Length == 3 && offers.Select(c => c.Id).Distinct().Count() == 3, "the Undead Discover offers three distinct cards: " + string.Join(",", offers.Select(c => c.Id)));
        Check(offers.All(c => c.Type == CardType.MINION && c.IsRace(Race.UNDEAD) && c.Implemented && c.Collectible),
            "every Undead Discover offer is an implemented collectible Undead minion: " + string.Join(",", offers.Select(c => c.Id)));
        int chosenOffer = p1.Choice.Choices[0];
        string chosenCard = g.IdEntityDic[chosenOffer].Card.Id;
        Answer(g, chosenCard);
        Check(p1.Choice == null && !g.Resolution.HasSuspendedEffect, "the Undead Discover resolved");
        Check(p1.HandZone.Count == 1 && p1.HandZone.Single().Card.Id == chosenCard, "the chosen Undead went to hand: " + chosenCard);
        Check(p1.UsedMana == 2 && p1.Hero.HeroPower.IsExhausted && !p1.Options().OfType<HeroPowerTask>().Any(), "upgraded Pulsing Pumpkins is once per turn");
        Check(g.HistoryFacts.Query.Damage().Any(f => f.VictimId == p2.Hero.Id && f.Amount == 3), "history records the 3 upgraded Pulsing Pumpkins damage");

        // End of turn: the upgraded power neither swaps nor resets; it refreshes on the next own turn.
        End(g); End(g);
        Check(g.CurrentPlayer == p1 && p1.Hero.Card.Id == "TOY_829t2" && p1.Hero.HeroPower.Card.Id == "TOY_829hp"
            && !p1.Hero.HeroPower.IsExhausted && HeroPowerOption(p1, p2.Hero) != null && p1.Hero.Armor == 6 && p1.Hero.Damage == 2,
            "the upgraded Pulsing Pumpkins refreshes on the next own turn and does not swap; hero/armor/damage persist");
        int handBeforeSecond = p1.HandZone.Count;
        SetMana(p1, 10);
        Check(UseHeroPower(g, p1, croc), "upgraded Pulsing Pumpkins accepted targeting the 2/3 Croc on the next turn");
        Check(croc.Zone == p2.GraveyardZone && p2.Hero.Damage == 3, "upgraded Pulsing Pumpkins' 3 damage killed the 2/3 Croc");
        Check(p1.Choice != null && p1.Choice.Choices.Count == 3, "a second use opens another three-offer Undead Discover");
        var secondPick = p1.Choice.Choices[0];
        string secondCard = g.IdEntityDic[secondPick].Card.Id;
        Answer(g, secondCard);
        Check(p1.Choice == null && p1.HandZone.Count == handBeforeSecond + 1 && p1.HandZone.Any(c => c.Card.Id == secondCard), "the second chosen Undead also went to hand");
    }

    private static void HeadlessCloneSnapshotCanonical()
    {
        // Pending upgraded-Pulsing-Pumpkins Undead Discover: CloneExact and SaveSnapshot/LoadSnapshot keep the
        // canonical/recorded state, the with-head hero, the spent hero power, the damage already dealt and the same
        // three offers; the same pick in each branch delivers the same Undead and reaches the same final state.
        var g = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE, seed: 37);
        var p1 = g.Player1; var p2 = g.Player2;
        Place(p2, Yeti);
        Place(p2, Croc);
        PlayAny(g, p1, "TOY_829"); // destroys Yeti; Croc survives; Head shuffled
        p1.Hero.TakeDamage(p2.Hero, 7); // 5 Armor -> 0, 2 damage to Health
        var head = p1.DeckZone.Single(c => c.Card.Id == "TOY_829t");
        DrawFromDeck(g, p1, head);
        Check(p1.Hero.Card.Id == "TOY_829t2" && p1.Hero.Damage == 2 && p1.Hero.Armor == 0, "fixture: with-head hero at 28 Health");
        Check(UseHeroPower(g, p1, p2.Hero), "fixture: upgraded Pulsing Pumpkins hits the enemy hero");
        Check(p1.Choice != null && g.Resolution.HasSuspendedEffect && p2.Hero.Damage == 3, "fixture: suspended on the Undead Discover after 3 damage");
        string state = Canonical.State(g);
        string recorded = Canonical.RecordedState(g);
        var offers = Offers(g, p1);
        var branches = new List<(string Label, Game Copy)>
        {
            ("original", g), ("CloneExact", g.CloneExact(history: true)), ("snapshot", Game.LoadSnapshot(g.SaveSnapshot()))
        };
        foreach (var (label, copy) in branches)
        {
            var cp = copy.Player1; var co = copy.ControllerById(p2.Id);
            Check(Canonical.State(copy) == state && Canonical.RecordedState(copy) == recorded,
                label + ": pending Undead Discover keeps canonical/recorded state byte-identical");
            Check(cp.Hero.Card.Id == "TOY_829t2" && cp.Hero.HeroPower.Card.Id == "TOY_829hp" && cp.Hero.HeroPower.IsExhausted
                && cp.Hero.Damage == 2 && cp.Hero.Armor == 0 && co.Hero.Damage == 3,
                label + ": with-head hero, spent upgraded power, hero damage and 3 damage to the enemy hero survive restore");
            Check(cp.Choice != null && Offers(copy, cp).SequenceEqual(offers), label + ": restored Discover offers the same three Undead: " + string.Join(",", Offers(copy, cp)));
            string pickedCard = copy.IdEntityDic[cp.Choice.Choices[0]].Card.Id;
            Answer(copy, pickedCard);
            Check(cp.Choice == null && !copy.Resolution.HasSuspendedEffect && cp.HandZone.Any(c => c.Card.Id == pickedCard),
                label + ": restored Discover delivers the chosen Undead to hand: " + pickedCard);
        }
        string final = Canonical.State(g);
        string recordedFinal = Canonical.RecordedState(g);
        Check(branches.All(b => Canonical.State(b.Copy) == final && Canonical.RecordedState(b.Copy) == recordedFinal),
            "original, CloneExact and snapshot reach the same canonical/recorded state after the same Undead pick");

        // Pre-draw clone/snapshot: the shuffled Head in the deck survives restore; drawing it in each copy transforms the
        // hero and upgrades the power, while the original stays headless with the Head still in its deck.
        {
            var g2 = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE, seed: 37);
            var p21 = g2.Player1; var p22 = g2.Player2;
            Place(p22, Yeti);
            Place(p22, Croc);
            PlayAny(g2, p21, "TOY_829");
            p21.Hero.TakeDamage(p22.Hero, 7);
            Check(p21.Hero.Card.Id == "TOY_829" && p21.Hero.Armor == 0 && p21.Hero.Damage == 2 && p21.Hero.HeroPower.Card.Id == "TOY_829hp3"
                && p21.DeckZone.Any(c => c.Card.Id == "TOY_829t"), "fixture: headless hero at 28 Health with the Head in the deck");
            string before = Canonical.State(g2);
            foreach (var (label, copy) in new[] { ("CloneExact", g2.CloneExact(history: true)), ("snapshot", Game.LoadSnapshot(g2.SaveSnapshot())) })
            {
                var cp = copy.Player1;
                Check(Canonical.State(copy) == before, label + ": pre-draw state identical");
                var chead = cp.DeckZone.Single(c => c.Card.Id == "TOY_829t");
                DrawFromDeck(copy, cp, chead);
                Check(cp.Hero.Card.Id == "TOY_829t2" && cp.Hero.HeroPower.Card.Id == "TOY_829hp" && cp.Hero.Damage == 2 && cp.Hero.Armor == 0
                    && chead.Zone == cp.GraveyardZone, label + ": drawing the Head in the restored copy transforms the hero, upgrades the power and consumes the Head");
            }
            Check(g2.Player1.Hero.Card.Id == "TOY_829" && g2.Player1.Hero.HeroPower.Card.Id == "TOY_829hp3"
                && g2.Player1.Hero.Damage == 2 && g2.Player1.Hero.Armor == 0
                && g2.Player1.DeckZone.Any(c => c.Card.Id == "TOY_829t") && Canonical.State(g2) == before,
                "drawing in the copies leaves the original headless hero, its deck and canonical state untouched");
        }
    }

    // ------------------------------------------------------------------ AV_113 Beaststalker Tavish

    private static void CheckImprovedSecretOffers(Game g, Controller p, string[] offers, string label)
    {
        Check(offers.Length == 3 && offers.Distinct().Count() == 3, label + ": three distinct Improved Secrets offered: " + string.Join(",", offers));
        Check(offers.All(id => ImprovedSecretPool.Contains(id)), label + ": every offer is from the nine-card Improved Secret pool: " + string.Join(",", offers));
        Check(offers.All(id => Cards.FromId(id).Implemented && Cards.FromId(id)[GameTag.SECRET] == 1 && Cards.FromId(id).Class == CardClass.HUNTER),
            label + ": every offer is an implemented Hunter Secret");
        Check(offers.All(id => !p.SecretZone.Any(s => s.Card.Id == id)), label + ": offers exclude every already active Secret");
    }

    private static void TavishBattlecryAndDiscover()
    {
        var g = NewGame(CardClass.HUNTER, CardClass.MAGE, seed: 37);
        Controller p1 = g.Player1, p2 = g.Player2;
        var heroCard = PlayAny(g, p1, "AV_113");
        Check(ReferenceEquals(p1.Hero, heroCard) && p1.Hero.Card.Id == "AV_113" && p1.Hero.Card.Type == CardType.HERO, "playing AV_113 replaces the hero");
        Check(p1.UsedMana == 6 && p1.Hero.Armor == 5 && p1.Hero.Health == 30 && p1.HeroClass == CardClass.HUNTER, "AV_113 paid 6 mana, granted 5 Armor and kept the Hunter class and 30 Health");
        Check(p1.Hero.HeroPower != null && p1.Hero.HeroPower.Card.Id == "AV_113p" && p1.Hero.HeroPower.Cost == 2 && !p1.Hero.HeroPower.IsExhausted,
            "AV_113 installs the printed 2-mana Summon Pet hero power (AV_113p)");
        Check(p1.Choice != null && g.Resolution.HasSuspendedEffect, "the Battlecry suspends on its first Discover");
        var first = Offers(g, p1);
        CheckImprovedSecretOffers(g, p1, first, "first Discover");
        Check(p1.Options().OfType<ChooseTask>().Count() == 3, "the pending Discover exposes three pick options");
        string pick1 = first[0];
        Answer(g, pick1);
        Check(p1.SecretZone.Count == 1 && p1.SecretZone.Single().Card.Id == pick1, "the first chosen Improved Secret was cast into the Secret zone: " + pick1);
        Check(p1.Choice != null && g.Resolution.HasSuspendedEffect, "the second Discover opens after the first Secret is cast");
        var second = Offers(g, p1);
        CheckImprovedSecretOffers(g, p1, second, "second Discover");
        Check(!second.Contains(pick1), "the second Discover excludes the already active first pick");
        string pick2 = second[0];
        Answer(g, pick2);
        Check(p1.Choice == null && !g.Resolution.HasSuspendedEffect, "the Battlecry settled after two Discovers");
        Check(pick1 != pick2 && p1.SecretZone.Count == 2 && p1.SecretZone.Any(s => s.Card.Id == pick1) && p1.SecretZone.Any(s => s.Card.Id == pick2),
            "two different Improved Secrets are active: " + pick1 + "," + pick2);
        Check(p1.HandZone.All(c => c.Card.Id != pick1 && c.Card.Id != pick2), "the cast Secrets are not left in hand");
        Check(p1.UsedMana == 6 && p1.Hero.Armor == 5 && p1.Hero.HeroPower.Card.Id == "AV_113p", "after the Battlecry: 6 mana spent, 5 Armor, Summon Pet installed");
        Check(g.HistoryFacts.Query.Discoveries().Count(f => f.ControllerId == p1.Id) == 2, "two Discover completions were recorded in history");
        Check(g.HistoryFacts.Query.Plays().Any(f => f.ControllerId == p1.Id && f.DefinitionKnown && f.Definition.ReadDefinition().Id == "AV_113"),
            "history records the AV_113 hero play");
        Check(p2.Hero.Damage == 0, "the Battlecry itself deals no damage");
    }

    private static void TavishActiveSecretExclusion()
    {
        // A Secret already active before the Battlecry is never offered again; the first pick is excluded from the
        // second Discover; the pre-existing Secret stays armed.
        var g = NewGame(CardClass.HUNTER, CardClass.MAGE, seed: 37);
        var p1 = g.Player1;
        PlayAny(g, p1, "AV_113t8"); // Improved Open the Cages armed before Tavish
        Check(p1.SecretZone.Count == 1 && p1.SecretZone.Single().Card.Id == "AV_113t8" && p1.UsedMana == 2, "fixture: Improved Open the Cages armed for 2 mana");
        SetMana(p1, 10);
        PlayAny(g, p1, "AV_113");
        var first = Offers(g, p1);
        CheckImprovedSecretOffers(g, p1, first, "first Discover with one active Secret");
        Check(!first.Contains("AV_113t8"), "the already active Improved Open the Cages is not offered");
        string pick1 = first[0];
        Answer(g, pick1);
        var second = Offers(g, p1);
        CheckImprovedSecretOffers(g, p1, second, "second Discover with two active Secrets");
        Check(!second.Contains("AV_113t8") && !second.Contains(pick1), "the second Discover excludes both the pre-active Secret and the first pick");
        string pick2 = second[0];
        Answer(g, pick2);
        Check(p1.SecretZone.Count == 3 && new[] { "AV_113t8", pick1, pick2 }.Distinct().Count() == 3
            && new[] { "AV_113t8", pick1, pick2 }.All(id => p1.SecretZone.Any(s => s.Card.Id == id)),
            "three different Secrets are active (pre-existing + two cast): AV_113t8," + pick1 + "," + pick2);
        Check(p1.Choice == null && !g.Resolution.HasSuspendedEffect && p1.UsedMana == 6, "the Battlecry settled");
    }

    private static void TavishBrann()
    {
        // Brann Bronzebeard doubles the Battlecry: four sequential Discovers, each casting its Secret; every Discover
        // excludes all active Secrets, so the four cast Secrets are different.
        var g = NewGame(CardClass.HUNTER, CardClass.MAGE, seed: 37);
        var p1 = g.Player1;
        Place(p1, Brann);
        var heroCard = PlayAny(g, p1, "AV_113");
        Check(ReferenceEquals(p1.Hero, heroCard) && p1.Hero.Armor == 5, "fixture: Brann + AV_113 installed");
        var picks = new List<string>();
        for (int round = 0; round < 4; round++)
        {
            Check(g.Resolution.HasSuspendedEffect && p1.Choice != null, "Brann Discover " + (round + 1) + " is pending");
            var offers = Offers(g, p1);
            CheckImprovedSecretOffers(g, p1, offers, "Brann Discover " + (round + 1));
            string pick = offers[0];
            Answer(g, pick);
            picks.Add(pick);
            Check(p1.SecretZone.Count == round + 1 && p1.SecretZone.Any(s => s.Card.Id == pick),
                "Brann Discover " + (round + 1) + ": the chosen Secret was cast and armed (" + pick + ")");
        }
        Check(picks.Distinct().Count() == 4, "Brann's two Battlecries cast four different Improved Secrets: " + string.Join(",", picks));
        Check(p1.Choice == null && !g.Resolution.HasSuspendedEffect, "both Battlecry repetitions settled");
        Check(p1.SecretZone.Count == 4 && p1.Hero.Card.Id == "AV_113" && p1.Hero.Armor == 5 && p1.Hero.HeroPower.Card.Id == "AV_113p" && p1.UsedMana == 6,
            "four Secrets armed; hero, 5 Armor and Summon Pet kept");
        Check(g.HistoryFacts.Query.Discoveries().Count(f => f.ControllerId == p1.Id) == 4, "four Discover completions were recorded in history");
    }

    private static void TavishHeroPower()
    {
        // Summon Pet: untargeted 2-mana hero power summoning one random Animal Companion (Huffer 4/2 Charge, Leokk 2/4,
        // Misha 4/4 Taunt). Across seeds all three appear; once per turn; refreshes next own turn; Mindbreaker suppression.
        var seen = new HashSet<string>();
        for (int seed = 1; seed <= 40; seed++)
        {
            var g = NewGame(CardClass.HUNTER, CardClass.MAGE, seed: seed);
            var p1 = g.Player1;
            new ReplaceHeroPower(Cards.FromId("AV_113p")).Process(g, p1, p1.Hero, null, new TaskStack());
            Check(p1.Hero.HeroPower.Card.Id == "AV_113p", "fixture: Summon Pet installed (seed " + seed + ")");
            Check(p1.Options().OfType<HeroPowerTask>().All(t => t.ActionTarget == null) && HeroPowerOption(p1) != null, "Summon Pet is an untargeted hero power");
            SetMana(p1, 10);
            Check(UseHeroPower(g, p1, null), "Summon Pet accepted (seed " + seed + ")");
            var companions = p1.BoardZone.Where(m => m.Card.Id == "NEW1_032" || m.Card.Id == "NEW1_033" || m.Card.Id == "NEW1_034").ToArray();
            Check(companions.Length == 1 && p1.BoardZone.Count == 1, "seed " + seed + ": Summon Pet summoned exactly one Animal Companion: " + string.Join(",", p1.BoardZone.Select(m => m.Card.Id)));
            var companion = companions[0];
            Check(companion.IsRace(Race.BEAST) && companion.Zone == p1.BoardZone, "seed " + seed + ": the summoned body is a friendly Beast");
            if (companion.Card.Id == "NEW1_034") Check(companion.AttackDamage == 4 && companion.Health == 2 && companion[GameTag.CHARGE] == 1, "Huffer is the 4/2 Charge Animal Companion");
            if (companion.Card.Id == "NEW1_033") Check(companion.AttackDamage == 2 && companion.Health == 4, "Leokk is the 2/4 Animal Companion");
            if (companion.Card.Id == "NEW1_032") Check(companion.AttackDamage == 4 && companion.Health == 4 && companion[GameTag.TAUNT] == 1, "Misha is the 4/4 Taunt Animal Companion");
            seen.Add(companion.Card.Id);
            Check(p1.UsedMana == 2 && p1.Hero.HeroPower.IsExhausted && !p1.Options().OfType<HeroPowerTask>().Any(), "seed " + seed + ": Summon Pet costs 2 mana and is once per turn");
        }
        Check(seen.SetEquals(new[] { "NEW1_032", "NEW1_033", "NEW1_034" }), "Summon Pet reaches all three Animal Companions across seeds: " + string.Join(",", seen.OrderBy(x => x)));

        // Refresh on the next own turn and a second use; installed by playing AV_113.
        var g2 = NewGame(CardClass.HUNTER, CardClass.MAGE, seed: 37);
        var p21 = g2.Player1; var p22 = g2.Player2;
        AddDeck(p21, Yeti); AddDeck(p21, Yeti); AddDeck(p22, Croc); AddDeck(p22, Croc);
        PlayAny(g2, p21, "AV_113");
        Answer(g2, Offers(g2, p21)[0]);
        Answer(g2, Offers(g2, p21)[0]);
        Check(p21.Hero.HeroPower.Card.Id == "AV_113p" && p21.Choice == null, "fixture: AV_113 Battlecry completed with Summon Pet installed");
        SetMana(p21, 10);
        Check(UseHeroPower(g2, p21, null), "Summon Pet accepted after the Battlecry");
        Check(p21.BoardZone.Count == 1 && p21.Hero.HeroPower.IsExhausted && !p21.Options().OfType<HeroPowerTask>().Any(), "first Summon Pet: one companion, power exhausted");
        Check(p21.UsedMana == 2, "Summon Pet paid 2 mana");
        End(g2); End(g2);
        Check(g2.CurrentPlayer == p21 && !p21.Hero.HeroPower.IsExhausted && HeroPowerOption(p21) != null, "Summon Pet refreshes at the start of the next own turn");
        SetMana(p21, 10);
        Check(UseHeroPower(g2, p21, null), "second Summon Pet accepted on the next own turn");
        Check(p21.BoardZone.Count == 2 && p21.BoardZone.All(m => m.Card.Id == "NEW1_032" || m.Card.Id == "NEW1_033" || m.Card.Id == "NEW1_034"),
            "second Summon Pet: a second Animal Companion on the board");
    }

    private static void TavishSuppression()
    {
        var g = NewGame(CardClass.HUNTER, CardClass.MAGE, seed: 37);
        var p1 = g.Player1; var p2 = g.Player2;
        new ReplaceHeroPower(Cards.FromId("AV_113p")).Process(g, p1, p1.Hero, null, new TaskStack());
        var mb = Place(p2, Mindbreaker);
        SetMana(p1, 10);
        Check(!p1.Options().OfType<HeroPowerTask>().Any() && HeroPowerOption(p1) == null, "Mindbreaker (ICC_902) disables Summon Pet");
        Kill(g, mb);
        Check(HeroPowerOption(p1) != null, "Summon Pet is usable again once Mindbreaker leaves play");
    }

    private static void TavishSecrets()
    {
        // 1) Improved Explosive Trap: when your hero is attacked, deal 3 damage to all enemies (enemy hero + enemy
        //    minions only).
        {
            var g = NewGame(CardClass.HUNTER, CardClass.MAGE, seed: 37);
            var p1 = g.Player1; var p2 = g.Player2;
            AddDeck(p1, Yeti); AddDeck(p1, Yeti); AddDeck(p2, Croc); AddDeck(p2, Croc);
            var croc = Place(p2, Croc); // 2/3
            var yeti = Place(p2, Yeti); // 4/5
            var ally = Place(p1, Yeti);
            PlayAny(g, p1, "AV_113t1");
            Check(p1.SecretZone.Count == 1 && p1.SecretZone.Single().Card.Id == "AV_113t1" && p1.UsedMana == 2, "Improved Explosive Trap armed for 2 mana");
            End(g);
            Check(g.CurrentPlayer == p2, "fixture: opponent's turn");
            Core2026Proof.Attack(g, croc, p1.Hero);
            Check(p1.SecretZone.Count == 0, "Improved Explosive Trap revealed and consumed");
            Check(p2.Hero.Damage == 3 && p2.Hero.Health == 27, "Improved Explosive Trap dealt 3 damage to the enemy hero");
            Check(croc.Zone == p2.GraveyardZone && yeti.Zone == p2.BoardZone && yeti.Damage == 3 && yeti.Health == 2,
                "Improved Explosive Trap dealt 3 damage to all enemy minions: 2/3 Croc died, 4/5 Yeti -> 4/2");
            Check(ally.Damage == 0 && p1.Hero.Damage == 0 && p1.Hero.Armor == 0, "friendly characters took no damage and the attack did not land");
        }

        // 2) Improved Freezing Trap: when an enemy minion attacks, return it to its owner's hand; it costs (4) more.
        {
            var g = NewGame(CardClass.HUNTER, CardClass.MAGE, seed: 37);
            var p1 = g.Player1; var p2 = g.Player2;
            AddDeck(p1, Yeti); AddDeck(p1, Yeti); AddDeck(p2, Croc); AddDeck(p2, Croc);
            var croc = Place(p2, Croc); // 2-mana 2/3
            PlayAny(g, p1, "AV_113t2");
            Check(p1.SecretZone.Count == 1 && p1.UsedMana == 2, "Improved Freezing Trap armed for 2 mana");
            End(g);
            Core2026Proof.Attack(g, croc, p1.Hero);
            Check(p1.SecretZone.Count == 0, "Improved Freezing Trap revealed and consumed");
            Check(croc.Zone == p2.HandZone && p2.HandZone.Contains(croc), "the attacking enemy minion was returned to its owner's hand");
            Check(croc.Card.Cost == 2 && croc.Cost == 6, "the returned minion costs (4) more: River Crocolisk 2 -> " + croc.Cost);
            Check(p1.Hero.Damage == 0 && p1.Hero.Armor == 0 && p2.Hero.Damage == 0, "the frozen attacker dealt no combat damage");
            Check(croc.AttackDamage == 2 && croc.Health == 3, "the returned minion keeps its printed 2/3 stats");
        }

        // 3) Improved Snake Trap: when one of your minions is attacked, summon three 2/2 Snakes (AV_113t3t2).
        {
            var g = NewGame(CardClass.HUNTER, CardClass.MAGE, seed: 37);
            var p1 = g.Player1; var p2 = g.Player2;
            AddDeck(p1, Yeti); AddDeck(p1, Yeti); AddDeck(p2, Croc); AddDeck(p2, Croc);
            var ally = Place(p1, Yeti);     // 4/5
            var attacker = Place(p2, Yeti); // 4/5
            PlayAny(g, p1, "AV_113t3");
            Check(p1.SecretZone.Count == 1 && p1.UsedMana == 2, "Improved Snake Trap armed for 2 mana");
            End(g);
            Core2026Proof.Attack(g, attacker, ally);
            Check(p1.SecretZone.Count == 0, "Improved Snake Trap revealed and consumed");
            var snakes = p1.BoardZone.Where(m => m.Card.Id == "AV_113t3t2").ToArray();
            Check(snakes.Length == 3 && snakes.All(s => s.AttackDamage == 2 && s.Health == 2 && s.IsRace(Race.BEAST) && s.Controller == p1),
                "summoned three 2/2 Beast Snakes: " + string.Join(",", p1.BoardZone.Select(m => m.Card.Id)));
            Check(ally.Damage == 4 && attacker.Damage == 4 && ally.Zone == p1.BoardZone && attacker.Zone == p2.BoardZone,
                "combat resolved afterwards: both 4/5 Yetis took 4 damage and survived");
        }

        // 4) Improved Pack Tactics: when a friendly minion is attacked, summon two 3/3 copies of it.
        {
            var g = NewGame(CardClass.HUNTER, CardClass.MAGE, seed: 37);
            var p1 = g.Player1; var p2 = g.Player2;
            AddDeck(p1, Yeti); AddDeck(p1, Yeti); AddDeck(p2, Croc); AddDeck(p2, Croc);
            var ally = Place(p1, Yeti);    // 4/5
            var attacker = Place(p2, Croc); // 2/3
            PlayAny(g, p1, "AV_113t7");
            Check(p1.SecretZone.Count == 1 && p1.UsedMana == 2, "Improved Pack Tactics armed for 2 mana");
            End(g);
            Core2026Proof.Attack(g, attacker, ally);
            Check(p1.SecretZone.Count == 0, "Improved Pack Tactics revealed and consumed");
            var copies = p1.BoardZone.Where(m => m.Card.Id == Yeti && !ReferenceEquals(m, ally)).ToArray();
            Check(copies.Length == 2 && copies.All(c => c.AttackDamage == 3 && c.Health == 3 && c.Controller == p1 && c.Zone == p1.BoardZone),
                "summoned two 3/3 copies of the attacked Yeti: " + string.Join(",", copies.Select(c => c.AttackDamage + "/" + c.Health)));
            Check(ally.Damage == 2 && ally.Health == 3 && attacker.Zone == p2.GraveyardZone,
                "combat resolved afterwards: Yeti 4/5 -> 4/3, attacking 2/3 Croc died to the 4 Attack retaliation");
        }

        // 5) Improved Open the Cages: at the start of your turn, if you control two minions, summon two Animal Companions.
        {
            var g = NewGame(CardClass.HUNTER, CardClass.MAGE, seed: 37);
            var p1 = g.Player1; var p2 = g.Player2;
            AddDeck(p1, Yeti); AddDeck(p1, Yeti); AddDeck(p2, Croc); AddDeck(p2, Croc);
            Place(p1, Yeti); Place(p1, Croc);
            PlayAny(g, p1, "AV_113t8");
            Check(p1.SecretZone.Count == 1 && p1.UsedMana == 2, "Improved Open the Cages armed for 2 mana");
            End(g);
            Check(p1.SecretZone.Count == 1 && p1.BoardZone.Count == 2, "the Secret does not fire at the end of the owner's turn");
            End(g);
            Check(g.CurrentPlayer == p1, "fixture: back on the owner's turn");
            Check(p1.SecretZone.Count == 0, "Improved Open the Cages revealed at the start of the owner's turn");
            var companions = p1.BoardZone.Where(m => m.Card.Id == "NEW1_032" || m.Card.Id == "NEW1_033" || m.Card.Id == "NEW1_034").ToArray();
            Check(companions.Length == 2 && companions.Select(m => m.Card.Id).Distinct().Count() == 2,
                "summoned two different Animal Companions: " + string.Join(",", companions.Select(m => m.Card.Id)));
            Check(p1.BoardZone.Count == 4, "board holds the two original minions plus the two Animal Companions");
        }
        {
            var g = NewGame(CardClass.HUNTER, CardClass.MAGE, seed: 37);
            var p1 = g.Player1; var p2 = g.Player2;
            AddDeck(p1, Yeti); AddDeck(p1, Yeti); AddDeck(p2, Croc); AddDeck(p2, Croc);
            Place(p1, Yeti); // only one friendly minion
            PlayAny(g, p1, "AV_113t8");
            End(g); End(g);
            Check(p1.SecretZone.Count == 1 && p1.SecretZone.Single().Card.Id == "AV_113t8" && p1.BoardZone.Count == 1,
                "with fewer than two friendly minions the Secret stays armed and summons nothing");
        }

        // 6) Improved Ice Trap: when your opponent casts a spell, return it to their hand instead. It costs (2) more.
        {
            var g = NewGame(CardClass.HUNTER, CardClass.MAGE, seed: 37);
            var p1 = g.Player1; var p2 = g.Player2;
            AddDeck(p1, Yeti); AddDeck(p1, Yeti); AddDeck(p2, Croc); AddDeck(p2, Croc);
            PlayAny(g, p1, "AV_113t9");
            Check(p1.SecretZone.Count == 1 && p1.SecretZone.Single().Card.Id == "AV_113t9" && p1.UsedMana == 2, "Improved Ice Trap armed for 2 mana");
            // The owner's own spell does not trigger the trap.
            PlayAny(g, p1, "AV_113t8");
            Check(p1.SecretZone.Count == 2 && p1.SecretZone.Count(s => s.Card.Id == "AV_113t9") == 1 && p1.UsedMana == 2,
                "casting a friendly Secret does not trigger Improved Ice Trap");
            End(g);
            Check(g.CurrentPlayer == p2, "fixture: opponent's turn");
            var frostbolt = AddHand(p2, Frostbolt); // 2-mana Mage spell: Deal 3 damage. Freeze it.
            Check(frostbolt.Cost == 2, "fixture: Frostbolt costs 2");
            PlayHand(g, p2, frostbolt, p1.Hero, baseMana: 10);
            Check(p2.UsedMana == 2 && p2.Hero.Damage == 0, "the opponent paid the original 2 mana and took no damage");
            Check(p1.Hero.Damage == 0 && p1.Hero.Armor == 0 && p1.Hero.IsFrozen == false, "the spell did not resolve: no damage and no Freeze");
            Check(frostbolt.Zone == p2.HandZone && p2.HandZone.Contains(frostbolt), "the countered spell was returned to its owner's hand");
            Check(frostbolt.Card.Cost == 2 && frostbolt.Cost == 4, "the returned spell costs (2) more: Frostbolt 2 -> " + frostbolt.Cost);
            Check(frostbolt.AppliedEnchantments?.Any(e => e.Card.Id == "AV_113t9e") == true, "the returned spell carries the printed AV_113t9e hand actor");
            Check(p1.SecretZone.Count == 1 && p1.SecretZone.Single().Card.Id == "AV_113t8" && p1.SecretZone.All(s => s.Card.Id != "AV_113t9"),
                "Improved Ice Trap revealed and was consumed; the other Secret remains armed");
            Check(g.HistoryFacts.Query.Counters().Any(f => f.SpellEntityId == frostbolt.Id && f.CasterControllerId == p2.Id && f.BaseCost == 2),
                "history records the countered Frostbolt (caster, base cost 2)");
            // Replay the returned spell: the counter tag was cleared, so it is playable at its new 4-mana cost and,
            // with the trap gone, resolves normally.
            PlayHand(g, p2, frostbolt, p1.Hero, baseMana: 10);
            Check(p2.UsedMana == 4, "the returned Frostbolt was replayed at its new 4-mana cost");
            Check(p1.Hero.Damage == 3 && frostbolt.Zone == p2.GraveyardZone && p1.Hero.IsFrozen, "the replayed Frostbolt resolved normally: 3 damage and Freeze");
            Check(p1.SecretZone.Count == 1 && p1.SecretZone.Single().Card.Id == "AV_113t8", "no Secret was triggered by the replay");
        }

        // 7) Improved Motion Denied: after your opponent plays three cards in a turn, deal 9 damage to the enemy hero.
        {
            var g = NewGame(CardClass.HUNTER, CardClass.MAGE, seed: 37);
            var p1 = g.Player1; var p2 = g.Player2;
            AddDeck(p1, Yeti); AddDeck(p1, Yeti); AddDeck(p2, Croc); AddDeck(p2, Croc);
            PlayAny(g, p1, "MAW_010t");
            Check(p1.SecretZone.Count == 1 && p1.UsedMana == 2, "Improved Motion Denied armed for 2 mana");
            End(g);
            Check(g.CurrentPlayer == p2, "fixture: opponent's turn");
            PlayAny(g, p2, "CS2_231"); // Wisp
            PlayAny(g, p2, "CS2_231");
            Check(p1.SecretZone.Count == 1 && p2.Hero.Damage == 0, "after two opponent cards the Secret stays armed and deals nothing");
            PlayAny(g, p2, "CS2_231");
            Check(p1.SecretZone.Count == 0, "Improved Motion Denied revealed and consumed after the third opponent card");
            Check(p2.Hero.Damage == 9 && p2.Hero.Health == 21, "Improved Motion Denied dealt 9 damage to the enemy hero");
            Check(p1.Hero.Damage == 0, "the Secret owner took no damage");
        }

        // 8) Improved ZOMBEEEES!!!: after your opponent plays a minion, summon four 2/2 Zombees (NX2_013t3) to attack it.
        {
            var g = NewGame(CardClass.HUNTER, CardClass.MAGE, seed: 37);
            var p1 = g.Player1; var p2 = g.Player2;
            AddDeck(p1, Yeti); AddDeck(p1, Yeti); AddDeck(p2, Croc); AddDeck(p2, Croc);
            PlayAny(g, p1, "NX2_013t2");
            Check(p1.SecretZone.Count == 1 && p1.UsedMana == 2, "Improved ZOMBEEEES!!! armed for 2 mana");
            End(g);
            Check(g.CurrentPlayer == p2, "fixture: opponent's turn");
            // Doomsayer is a 0-Attack 0/7: the four attacking 2/2 Zombees take no retaliation and deal 8 damage, so the
            // Doomsayer dies on the fourth attack and all four Zombees survive on the Hunter's board.
            var doomsayer = PlayAny(g, p2, "NEW1_021");
            Check(p1.SecretZone.Count == 0, "Improved ZOMBEEEES!!! revealed and consumed when the opponent played a minion");
            var zombees = p1.BoardZone.Where(m => m.Card.Id == "NX2_013t3").ToArray();
            Check(zombees.Length == 4 && zombees.All(z => z.AttackDamage == 2 && z.Health == 2 && z.Controller == p1 && z.IsRace(Race.UNDEAD) && z.IsRace(Race.BEAST)),
                "summoned four 2/2 Undead Beast Zombees: " + string.Join(",", p1.BoardZone.Select(m => m.Card.Id + ":" + m.AttackDamage + "/" + m.Health)));
            Check(doomsayer.Zone == p2.GraveyardZone && p2.BoardZone.Count == 0, "the four Zombees attacked the played minion for 8 damage and destroyed the 0/7 Doomsayer");
            Check(p2.Hero.Damage == 0 && p1.Hero.Damage == 0 && zombees.All(z => z.Damage == 0), "the Zombees attacked only the minion and took no retaliation from its 0 Attack");
        }
    }

    private static void TavishCloneSnapshotCanonical()
    {
        // Pending second Discover: CloneExact and SaveSnapshot/LoadSnapshot restore the same canonical/recorded state,
        // the hero and first armed Secret, and the same offers; the same second pick in each branch casts the same
        // second Secret and reaches the same final state.
        var g = NewGame(CardClass.HUNTER, CardClass.MAGE, seed: 37);
        var p1 = g.Player1;
        PlayAny(g, p1, "AV_113");
        var first = Offers(g, p1);
        string pick1 = first[0];
        Answer(g, pick1);
        Check(g.Resolution.HasSuspendedEffect && p1.Choice != null && p1.SecretZone.Count == 1 && p1.SecretZone.Single().Card.Id == pick1,
            "fixture: suspended at the second Discover with the first Secret armed");
        string state = Canonical.State(g);
        string recorded = Canonical.RecordedState(g);
        var second = Offers(g, p1);
        string pick2 = second[0];
        var branches = new List<(string Label, Game Copy)>
        {
            ("original", g), ("CloneExact", g.CloneExact(history: true)), ("snapshot", Game.LoadSnapshot(g.SaveSnapshot()))
        };
        foreach (var (label, copy) in branches)
        {
            var cp = copy.Player1;
            Check(Canonical.State(copy) == state && Canonical.RecordedState(copy) == recorded,
                label + ": pending second Discover keeps canonical/recorded state byte-identical");
            Check(cp.Hero.Card.Id == "AV_113" && cp.Hero.Armor == 5 && cp.Hero.HeroPower.Card.Id == "AV_113p"
                && cp.SecretZone.Count == 1 && cp.SecretZone.Single().Card.Id == pick1,
                label + ": hero, 5 Armor, Summon Pet and the first armed Secret survive restore");
            Check(cp.Choice != null && Offers(copy, cp).SequenceEqual(second), label + ": restored Discover offers the same three Improved Secrets: " + string.Join(",", Offers(copy, cp)));
            Answer(copy, pick2);
            Check(cp.Choice == null && !copy.Resolution.HasSuspendedEffect && cp.SecretZone.Count == 2
                && cp.SecretZone.Any(s => s.Card.Id == pick1) && cp.SecretZone.Any(s => s.Card.Id == pick2),
                label + ": restored recipe casts the second Secret and settles (" + pick2 + ")");
        }
        string final = Canonical.State(g);
        string recordedFinal = Canonical.RecordedState(g);
        Check(branches.All(b => Canonical.State(b.Copy) == final && Canonical.RecordedState(b.Copy) == recordedFinal),
            "original, CloneExact and snapshot reach the same canonical/recorded state after the same second pick");

        // Armed state + hero power: clone/snapshot keep both Secrets and the RNG; Summon Pet summons the same Animal
        // Companion in every branch and the hero power ends exhausted.
        string armedState = Canonical.State(g);
        string armedRecorded = Canonical.RecordedState(g);
        var branches2 = new List<(string Label, Game Copy)>
        {
            ("original", g), ("CloneExact", g.CloneExact(history: true)), ("snapshot", Game.LoadSnapshot(g.SaveSnapshot()))
        };
        string companionId = null;
        foreach (var (label, copy) in branches2)
        {
            var cp = copy.Player1;
            Check(Canonical.State(copy) == armedState && Canonical.RecordedState(copy) == armedRecorded, label + ": armed state identical");
            Check(cp.SecretZone.Count == 2 && cp.SecretZone.Any(s => s.Card.Id == pick1) && cp.SecretZone.Any(s => s.Card.Id == pick2),
                label + ": both armed Improved Secrets survive restore");
            SetMana(cp, 10);
            var opt = HeroPowerOption(cp);
            Check(opt != null && copy.Process(opt), label + ": restored Summon Pet accepted");
            var companions = p1.BoardZone.Where(m => m.Card.Id == "NEW1_032" || m.Card.Id == "NEW1_033" || m.Card.Id == "NEW1_034").ToArray();
            Check(companions.Length == 1 && cp.Hero.HeroPower.IsExhausted && cp.UsedMana == 2, label + ": Summon Pet summoned one Animal Companion and exhausted the power");
            if (companionId == null) companionId = companions[0].Card.Id;
            else Check(companions[0].Card.Id == companionId, label + ": restored RNG summons the same Animal Companion: " + companions[0].Card.Id);
        }
        Check(HeroPowerOption(g.Player1) == null && g.Player1.SecretZone.Count == 2, "original holds two armed Secrets and the exhausted Summon Pet");
        string afterCompanion = Canonical.State(g);
        string afterCompanionRecorded = Canonical.RecordedState(g);
        Check(branches2.All(b => Canonical.State(b.Copy) == afterCompanion && Canonical.RecordedState(b.Copy) == afterCompanionRecorded),
            "original, CloneExact and snapshot reach the same canonical/recorded state after Summon Pet");
    }
}
