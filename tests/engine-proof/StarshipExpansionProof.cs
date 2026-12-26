using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.CardSets.Client.Sets.Wild;
using SabberStoneCore.Config;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;

// SPACE Starship expansion batch (`--starship-expansion-only`): the remaining Starship / launch support cards.
//   Launch discounts : SC_401 SCV, SC_404 Salvage the Bunker, SC_407 Lock On, SC_411 Concussive Shells
//   Launch triggers  : SC_406 Yamato Cannon, SC_409 Missile Pod, GDB_466 The Gravitational Displacer
//   Starport / Lift Off: SC_403 Starport + SC_403a/b/c/d/f/t tokens, SC_410 Lift Off
//   Transform in hand: SC_413 Siege Tank / SC_413t Siege Tank, Deployed; SC_414 Thor / SC_414t Thor, Explosive Payload
//   Starship condition: SC_408 Ghost, GDB_856 Exarch Othaar, GDB_102 Starship Schematic, GDB_340 Star Vulpera
//   Persistent Pieces  : GDB_103 Sha'tari Cloakfield (+ GDB_103e2 inherited aura), GDB_107 Specimen Claw (+ GDB_107e)
// Official data: facts/violet-hold-2026-09.json + zhCN-258741.json. The generic Starship build/launch rules live in
// StarshipRules; existing Starship proofs remain in StarshipBatchProof.cs.
internal static class StarshipExpansionProof
{
    private const string Battlecruiser = "SC_999t";
    private const string Marine = "SC_403t";
    private const string Yeti = "CS2_182";
    private const string Croc = "CS2_120";
    private const string ArcaneIntellect = "CS2_023";
    private const string Fireball = "CS2_029";

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception("starship-expansion: " + message);
    }

    internal static void Run()
    {
        Registration();
        DiscountBasics();
        DiscountStackingAndOptions();
        LaunchTriggerPieces();
        GravitationalDisplacer();
        StarportAndLiftOff();
        TransformInHand();
        GhostAndExarchOthaar();
        StarshipSchematic();
        StarVulpera();
        CloakfieldAndClaw();
        HeroAndRelaunch();
        Console.WriteLine("PASS starship-expansion: SC_401/403/404/406/407/408/409/410/411/413/414/400 + GDB_102/103/107/340/466/856 + launch discounts/triggers/inherited effects/tokens/history/relaunch");
    }

    // ------------------------------------------------------------------ fixtures

    private static Game NewGame(CardClass p1 = CardClass.PALADIN, CardClass p2 = CardClass.MAGE, int seed = 37,
        string[] p1Hand = null, string[] p2Hand = null, string[] p1Deck = null, string[] p2Deck = null)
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
        foreach (string id in p1Deck ?? Array.Empty<string>()) AddDeck(game.Player1, id);
        foreach (string id in p2Deck ?? Array.Empty<string>()) AddDeck(game.Player2, id);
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

    // Play a card for its printed cost at the given mana (default 10). Works for spells, minions and locations.
    private static IPlayable PlayAny(Game game, Controller player, string id, ICharacter target = null, int baseMana = 10, int used = 0)
    {
        var card = AddHand(player, id);
        SetMana(player, baseMana, used);
        var task = FindPlay(game, player, card, target);
        Check(task != null, "legal play option for " + id + (target == null ? "" : " targeting " + target.Id));
        Check(game.Process(task), "play accepted for " + id);
        return card;
    }

    private static Minion PlayMinion(Game game, Controller player, string id, int baseMana = 10, int used = 0)
    {
        var card = PlayAny(game, player, id, baseMana: baseMana, used: used);
        Check(card is Minion m && m.Zone == player.BoardZone, id + " entered the board");
        return (Minion)card;
    }

    private static bool Launch(Game game)
    {
        var task = game.CurrentPlayer.Options().OfType<LaunchStarshipTask>().SingleOrDefault();
        return task != null && game.Process(task);
    }

    private static int LaunchOptions(Game game) => game.CurrentPlayer.Options().OfType<LaunchStarshipTask>().Count();

    private static bool NotStandard(Card card) =>
        !StandardSets.CollectibleIds.Contains(card.Id) && !OfflinePoolPolicy.Load().IsStandard(card) &&
        !Cards.StandardSets.Contains(card.Set) && !Cards.IsFormatLegal(card, FormatType.FT_STANDARD);

    private static void Answer(Game g, int selectedEntityId)
    {
        var decision = g.GetPendingDecisions().Single(d => d.ControllerId == g.CurrentPlayer.Id);
        Check(g.TryAnswer(new DecisionAnswer(decision.Id, decision.ControllerId, new[] { selectedEntityId }), out var error),
            "choice answer accepted: " + error);
    }

    private static int EnhantsOf(Minion minion, string cardId) =>
        minion.AppliedEnchantments?.Count(e => e.Card.Id == cardId) ?? 0;

    // ------------------------------------------------------------------ registration / admission

    private static void Registration()
    {
        var collectible = new (string Id, int Dbf, CardType Type, int Cost, int Atk, int Health, CardClass Class, Rarity Rarity, bool Terran)[]
        {
            ("SC_401", 112820, CardType.MINION, 1, 1, 3, CardClass.INVALID, Rarity.RARE, true),
            ("SC_403", 112856, CardType.LOCATION, 2, 0, 2, CardClass.INVALID, Rarity.COMMON, true),
            ("SC_404", 112858, CardType.SPELL, 3, 0, 0, CardClass.PALADIN, Rarity.COMMON, true),
            ("SC_406", 112873, CardType.MINION, 4, 3, 3, CardClass.WARRIOR, Rarity.RARE, true),
            ("SC_407", 112876, CardType.SPELL, 1, 0, 0, CardClass.SHAMAN, Rarity.COMMON, true),
            ("SC_408", 112912, CardType.MINION, 4, 6, 2, CardClass.INVALID, Rarity.COMMON, true),
            ("SC_409", 113209, CardType.MINION, 2, 1, 3, CardClass.SHAMAN, Rarity.COMMON, true),
            ("SC_410", 113211, CardType.SPELL, 3, 0, 0, CardClass.INVALID, Rarity.COMMON, true),
            ("SC_411", 113212, CardType.SPELL, 1, 0, 0, CardClass.WARRIOR, Rarity.COMMON, true),
            ("SC_413", 113864, CardType.MINION, 5, 5, 5, CardClass.SHAMAN, Rarity.RARE, true),
            ("SC_414", 113869, CardType.MINION, 8, 8, 8, CardClass.WARRIOR, Rarity.RARE, true),
            ("GDB_102", 110110, CardType.SPELL, 1, 0, 0, CardClass.ROGUE, Rarity.RARE, false),
            ("GDB_103", 110111, CardType.MINION, 2, 1, 4, CardClass.DRUID, Rarity.COMMON, false),
            ("GDB_107", 110119, CardType.MINION, 3, 2, 6, CardClass.HUNTER, Rarity.EPIC, false),
            ("GDB_340", 112060, CardType.MINION, 5, 4, 5, CardClass.NEUTRAL, Rarity.EPIC, false),
            ("GDB_466", 111597, CardType.MINION, 5, 5, 4, CardClass.ROGUE, Rarity.LEGENDARY, false),
            ("GDB_856", 111009, CardType.MINION, 3, 3, 3, CardClass.DRUID, Rarity.LEGENDARY, false),
            ("SC_400", 112815, CardType.HERO, 7, 0, 30, CardClass.INVALID, Rarity.LEGENDARY, true),
        };
        foreach (var row in collectible)
        {
            Card card = Cards.FromId(row.Id);
            Check(card != null && card.Implemented && EffectModules.ByDbfId.ContainsKey(row.Dbf), row.Id + " implemented and registered");
            Check(card.Type == row.Type && card.Cost == row.Cost && card.ATK == row.Atk && card.Health == row.Health &&
                card.Class == row.Class && card.Rarity == row.Rarity && card.Collectible && (int)card.Set == 1935, row.Id + " printed row");
            Check(WildCatalog.IsPrinting(card) && WildCatalog.IsConstructed(row.Id) && Cards.IsFormatLegal(card, FormatType.FT_WILD) &&
                NotStandard(card), row.Id + " is Wild constructed-legal and not Standard-legal");
            if (row.Class == CardClass.INVALID)
                Check(card[(GameTag)476] == 656, row.Id + " is a Terran multi-class card");
            if (row.Terran) Check(card[(GameTag)3458] == 1, row.Id + " carries the printed Terran tag (3458)");
        }
        // Starship Pieces vs non-Piece Starship cards.
        foreach (string id in new[] { "SC_406", "SC_409", "GDB_466", "GDB_103", "GDB_107" })
            Check(StarshipRules.IsStarshipPiece(Cards.FromId(id)), id + " is a Starship Piece (tag 3568)");
        foreach (string id in new[] { "SC_401", "SC_403", "SC_404", "SC_407", "SC_408", "SC_410", "SC_411", "SC_413", "SC_414", "GDB_102", "GDB_340", "GDB_856" })
            Check(!StarshipRules.IsStarshipPiece(Cards.FromId(id)), id + " is not a Starship Piece");
        Check(Cards.FromId("GDB_340")[GameTag.TRADEABLE] == 1, "GDB_340 prints Tradeable");
        Check(Cards.FromId("GDB_102")[GameTag.DISCOVER] == 1, "GDB_102 prints Discover");
        Check(Cards.FromId("GDB_103")[(GameTag)1211] == 1 && Cards.FromId("GDB_103").CantBeTargetedBySpells, "GDB_103 prints Elusive");
        Check(Cards.FromId("SC_408").Stealth && Cards.FromId("SC_408")[GameTag.BATTLECRY] == 1, "SC_408 prints Stealth Battlecry");

        // Upgraded forms: implemented uncollectible tokens, not deck-admitted.
        foreach (var (id, dbf, name) in new[] { ("SC_413t", 113865, "Siege Tank, Deployed"), ("SC_414t", 113871, "Thor, Explosive Payload") })
        {
            Card token = Cards.FromId(id);
            Check(token != null && token.Implemented && EffectModules.ByDbfId.ContainsKey(dbf) && token.Name == name &&
                token.Rarity == Rarity.RARE && (int)token.Set == 1935 && !token.Collectible &&
                WildCatalog.IsPrinting(token) == false && WildCatalog.IsConstructed(id) == false && NotStandard(token),
                id + " upgraded form registration");
        }
        // Starport Piece tokens + Marines.
        foreach (var (id, dbf, name) in new[] {
            ("SC_403a", 113237, "Viking"), ("SC_403b", 113240, "Liberator"), ("SC_403c", 113242, "Raven"),
            ("SC_403d", 113244, "Banshee"), ("SC_403f", 113247, "Medivac") })
        {
            Card token = Cards.FromId(id);
            Check(token != null && token.Implemented && EffectModules.ByDbfId.ContainsKey(dbf) && token.Name == name &&
                token.Type == CardType.MINION && token.Cost == 1 && token.ATK == 2 && token.Health == 1 && token.Rarity == Rarity.INVALID &&
                !token.Collectible && (int)token.Set == 1935 && token.Class == CardClass.INVALID && token[(GameTag)476] == 656 &&
                token[(GameTag)3458] == 1 && StarshipRules.IsStarshipPiece(token) && !WildCatalog.IsConstructed(id),
                id + " Starport Piece token registration");
        }
        Card marine = Cards.FromId(Marine);
        Check(marine != null && marine.Implemented && EffectModules.ByDbfId.ContainsKey(112861) && marine.Name == "Marine" &&
            marine.Type == CardType.MINION && marine.Cost == 2 && marine.ATK == 2 && marine.Health == 2 && marine.Taunt &&
            !marine.Collectible && !StarshipRules.IsStarshipPiece(marine) && !WildCatalog.IsConstructed(Marine),
            "SC_403t Marine token registration");
        // Terran hero card + Stimpack hero power + printed +2 Attack enchantment.
        Card raynor = Cards.FromId("SC_400");
        Check(raynor != null && raynor.Implemented && EffectModules.ByDbfId.ContainsKey(112815) && raynor.Type == CardType.HERO &&
            raynor.Cost == 7 && raynor.Health == 30 && raynor[GameTag.ARMOR] == 5 && raynor.Rarity == Rarity.LEGENDARY &&
            raynor.Collectible && (int)raynor.Set == 1935 && raynor[(GameTag)476] == 656 &&
            raynor[(GameTag)3458] == 1 && raynor[GameTag.BATTLECRY] == 1 && raynor[GameTag.HERO_POWER] == 112818,
            "SC_400 Terran hero card registration");
        Card stimpack = Cards.FromId("SC_400p");
        Check(stimpack != null && stimpack.Implemented && EffectModules.ByDbfId.ContainsKey(112818) && stimpack.Type == CardType.HERO_POWER &&
            stimpack.Cost == 2 && !stimpack.Collectible && stimpack[(GameTag)476] == 656 && stimpack.Class == CardClass.INVALID,
            "SC_400p Stimpack hero power registration");
        Card stimBoost = Cards.FromId("SC_400e");
        Check(stimBoost != null && stimBoost.Implemented && EffectModules.ByDbfId.ContainsKey(112816) &&
            stimBoost.Type == CardType.ENCHANTMENT && stimBoost.Name == "Stimpack Boost" && stimBoost.Text == "+2 Attack." &&
            stimBoost.Rarity == Rarity.INVALID && !stimBoost.Collectible && (int)stimBoost.Set == 1935,
            "SC_400e Stimpack Boost enchantment registration");
        // Printed support enchantments.
        foreach (var (id, dbf, cls, name, text) in new[] {
            ("GDB_103e2", 117863, CardClass.DRUID, "Cloaked", "Your first spell each turn costs (1) less."),
            ("GDB_107e", 110120, CardClass.HUNTER, "Specimen Claw", "After your opponent plays a minion, attack it.") })
        {
            Card enchant = Cards.FromId(id);
            Check(enchant != null && enchant.Implemented && EffectModules.ByDbfId.ContainsKey(dbf) && enchant.Type == CardType.ENCHANTMENT &&
                enchant.Class == cls && enchant.Name == name && enchant.Text == text && enchant.Rarity == Rarity.INVALID &&
                (int)enchant.Set == 1935 && !enchant.Collectible, id + " printed enchantment registration");
        }
    }

    // ------------------------------------------------------------------ launch cost discounts

    private static void DiscountBasics()
    {
        // SC_401 SCV: Battlecry: Your next Starship launch costs (2) less. 1 mana 1/3 Mech.
        {
            var g = NewGame(p1Hand: new[] { "SC_401" });
            Controller p1 = g.Player1;
            Check(StarshipRules.PendingLaunchDiscount(p1) == 0 && StarshipRules.LaunchCost(p1) == 5, "no discount: launch costs 5");
            var scv = PlayMinion(g, p1, "SC_401");
            Check(scv.AttackDamage == 1 && scv.BaseHealth == 3, "SC_401 is a 1/3 body");
            Check(StarshipRules.PendingLaunchDiscount(p1) == 2 && StarshipRules.LaunchCost(p1) == 3, "SCV reduces the next launch by (2): 5 -> 3");
            // The discount persists across turns until a launch consumes it.
            BackToP1(g);
            Check(StarshipRules.PendingLaunchDiscount(p1) == 2 && StarshipRules.LaunchCost(p1) == 3, "SCV discount persists across turns");
            // Build a waiting Starship from one GDB_101 Dimensional Core (2/2 Divine Shield).
            Kill(g, Place(p1, "GDB_101"));
            Check(StarshipRules.IsBuilding(p1), "fixture: waiting Starship after a Piece died");
            // At 2 mana the 3-mana launch is NOT a legal action; at 3 mana it is and pays exactly 3.
            SetMana(p1, 2);
            Check(LaunchOptions(g) == 0, "discounted launch costs 3: not offered at 2 mana");
            SetMana(p1, 3);
            Check(LaunchOptions(g) == 1, "discounted launch offered at 3 mana");
            Check(Launch(g), "discounted launch accepted");
            Check(p1.UsedMana == 3 && p1.RemainingMana == 0, "SCV launch paid 3 mana (not 5)");
            Check(StarshipRules.PendingLaunchDiscount(p1) == 0 && StarshipRules.LaunchCost(p1) == 5, "the pending discount is consumed by the launch");
            var ship = StarshipRules.WaitingStarship(p1) == null ? p1.BoardZone.Interactable.Single(m => m.Card.Id == Battlecruiser) : null;
            Check(ship != null && ship.AttackDamage == 2 && ship.BaseHealth == 2 && StarshipRules.LaunchedThisGame(p1), "the discounted launch produced the 2/2 Starship");
            // A second launch (after building again) costs the full 5 again.
            Kill(g, Place(p1, "GDB_101"));
            SetMana(p1, 4);
            Check(LaunchOptions(g) == 0, "after the discount is consumed, 4 mana is not enough for the next launch");
            SetMana(p1, 5);
            Check(LaunchOptions(g) == 1 && Launch(g) && p1.UsedMana == 5, "the following launch costs the full 5 again");
        }

        // SC_404 Salvage the Bunker: summon two 2/2 Taunt Marines; next launch costs (2) less.
        {
            var g = NewGame();
            Controller p1 = g.Player1;
            var spell = PlayAny(g, p1, "SC_404");
            Check(p1.BoardZone.Count == 2 && p1.BoardZone.All(m => m.Card.Id == Marine && m.AttackDamage == 2 && m.BaseHealth == 2 && m.HasTaunt),
                "SC_404 summons two 2/2 Taunt Marines");
            Check(p1.UsedMana == 3, "SC_404 paid 3 mana");
            Check(spell.Zone == p1.GraveyardZone, "SC_404's spell card went to the graveyard");
            Check(StarshipRules.PendingLaunchDiscount(p1) == 2 && StarshipRules.LaunchCost(p1) == 3, "SC_404 reduces the next launch by (2)");
            // Full board: the two Marines still summon as far as space allows, and the discount still applies.
            var full = NewGame();
            Controller q = full.Player1;
            for (int i = 0; i < 6; i++) Place(q, Yeti);
            PlayAny(full, q, "SC_404");
            Check(q.BoardZone.Count == 7 && q.BoardZone.Count(m => m.Card.Id == Marine) == 1, "SC_404 on a 6-minion board summons only one Marine");
            Check(StarshipRules.PendingLaunchDiscount(q) == 2, "SC_404 still discounts the next launch when the board fills up");
        }

        // SC_407 Lock On: set a minion's Health to 1 (current Health only); next launch costs (2) less.
        {
            var g = NewGame();
            Controller p1 = g.Player1;
            var yeti = Place(p1, Yeti); // 4/5
            PlayAny(g, p1, "SC_407", yeti);
            Check(yeti.Health == 1 && yeti.Damage == 4 && yeti.BaseHealth == 5, "SC_407 sets the target's current Health to 1 (max Health stays 5)");
            Check(StarshipRules.PendingLaunchDiscount(p1) == 2, "SC_407 reduces the next launch by (2)");
            // An enemy minion can be locked too, and a minion already at 1 Health is unchanged but still discounts.
            BackToP1(g);
            var croc = Place(g.Player2, Croc); // 2/3
            PlayAny(g, p1, "SC_407", croc);
            Check(croc.Health == 1 && croc.BaseHealth == 3, "SC_407 can lock an enemy minion to 1 Health");
            Check(StarshipRules.PendingLaunchDiscount(p1) == 4, "two Lock Ons stack to a (4) discount");
            // Locking a 1-Health minion: no negative damage, no kill, discount still applies.
            var rat = Place(p1, "CS2_120");
            rat.Damage = 2;
            Check(rat.Health == 1, "fixture: 1-Health minion");
            int before = StarshipRules.PendingLaunchDiscount(p1);
            PlayAny(g, p1, "SC_407", rat);
            Check(rat.Health == 1 && rat.Zone == p1.BoardZone && StarshipRules.PendingLaunchDiscount(p1) == before + 2,
                "Lock On on a 1-Health minion changes nothing and still discounts the next launch");
            // Waiting Starships are not valid minion targets for Lock On.
            Kill(g, Place(p1, "GDB_101"));
            var waiting = StarshipRules.WaitingStarship(p1);
            var lockOn = AddHand(p1, "SC_407");
            SetMana(p1, 10);
            Check(FindPlay(g, p1, lockOn, waiting) == null, "Lock On cannot target the untouchable waiting Starship");
        }

        // SC_411 Concussive Shells: deal 2 damage, gain 2 Armor, next launch costs (2) less. Target may be a hero.
        {
            var g = NewGame();
            Controller p1 = g.Player1, p2 = g.Player2;
            var croc = Place(p2, Croc); // 2/3
            PlayAny(g, p1, "SC_411", croc);
            Check(croc.Health == 1 && croc.Damage == 2, "SC_411 deals 2 damage to the target minion");
            Check(p1.Hero.Armor == 2, "SC_411 grants 2 Armor to the caster's hero");
            Check(StarshipRules.PendingLaunchDiscount(p1) == 2, "SC_411 reduces the next launch by (2)");
            // Target the enemy hero: 2 damage to the hero, 2 more Armor, another (2) discount.
            PlayAny(g, p1, "SC_411", p2.Hero);
            Check(p2.Hero.Health == 28 && p1.Hero.Armor == 4 && StarshipRules.PendingLaunchDiscount(p1) == 4,
                "SC_411 aimed at the enemy hero deals 2 to the hero and stacks Armor and the launch discount (hero " +
                p2.Hero.Health + ", armor " + p1.Hero.Armor + ", discount " + StarshipRules.PendingLaunchDiscount(p1) + ")");
        }
    }

    private static void DiscountStackingAndOptions()
    {
        // All four discounts stack additively; the cost is floored at 0; the whole pending amount is consumed by one launch.
        {
            var g = NewGame(p1Hand: new[] { "SC_401", "SC_404", "SC_407", "SC_411" });
            Controller p1 = g.Player1;
            PlayMinion(g, p1, "SC_401"); // -2
            PlayAny(g, p1, "SC_404");    // -2 (and two Marines)
            var yeti = Place(p1, Yeti);
            PlayAny(g, p1, "SC_407", yeti); // -2
            PlayAny(g, p1, "SC_411", g.Player2.Hero); // -2
            Check(StarshipRules.PendingLaunchDiscount(p1) == 8 && StarshipRules.LaunchCost(p1) == 0, "(8) of stacked discounts floor the launch cost at 0");
            Kill(g, Place(p1, "GDB_101"));
            SetMana(p1, 10, used: 10);
            Check(LaunchOptions(g) == 1, "a 0-cost launch is legal with 0 mana remaining");
            Check(Launch(g), "0-cost launch accepted");
            Check(p1.UsedMana == 10 && p1.RemainingMana == 0, "0-cost launch spent no mana");
            Check(StarshipRules.PendingLaunchDiscount(p1) == 0, "all stacked discounts are consumed by the launch");
            Check(StarshipRules.LaunchCount(p1) == 1, "launch count incremented once");
        }
        // Repeated casts stack and the cost never goes below zero: three SCV = (6) discount -> cost 0; payment = 0.
        {
            var g = NewGame(p1Hand: new[] { "SC_401", "SC_401", "SC_401" });
            Controller p1 = g.Player1;
            for (int i = 0; i < 3; i++) PlayMinion(g, p1, "SC_401");
            Check(StarshipRules.PendingLaunchDiscount(p1) == 6 && StarshipRules.LaunchCost(p1) == 0, "three SCVs give a (6) discount floored at 0 mana");
            Kill(g, Place(p1, "GDB_101"));
            SetMana(p1, 0);
            Check(LaunchOptions(g) == 1 && Launch(g) && p1.UsedMana == 0, "the floored launch costs and pays 0 mana");
            Check(StarshipRules.PendingLaunchDiscount(p1) == 0, "the excess discount is still consumed");
        }
        // Two Concussive Shells: (4) discount -> launch costs 1, paid exactly 1.
        {
            var g = NewGame(p1Hand: new[] { "SC_411", "SC_411" });
            Controller p1 = g.Player1, p2 = g.Player2;
            PlayAny(g, p1, "SC_411", p2.Hero);
            PlayAny(g, p1, "SC_411", p2.Hero);
            Check(StarshipRules.PendingLaunchDiscount(p1) == 4 && StarshipRules.LaunchCost(p1) == 1, "two SC_411s: launch costs 1");
            Kill(g, Place(p1, "GDB_101"));
            SetMana(p1, 10, used: 9);
            Check(LaunchOptions(g) == 1, "1-mana discounted launch offered with 1 mana left");
            Check(Launch(g) && p1.UsedMana == 10, "the launch paid exactly 1 mana (used 9 -> 10)");
            Check(StarshipRules.PendingLaunchDiscount(p1) == 0 && p1.RemainingMana == 0, "discount consumed and mana reaches 0");
        }
        // A rejected launch attempt (forged/stale/insufficient mana) must not consume the discount.
        {
            var g = NewGame(p1Hand: new[] { "SC_401" });
            Controller p1 = g.Player1;
            PlayMinion(g, p1, "SC_401");
            var waiting = StarshipRules.WaitingStarship(p1);
            Check(waiting == null, "fixture: no Starship yet");
            Kill(g, Place(p1, "GDB_101"));
            waiting = StarshipRules.WaitingStarship(p1);
            SetMana(p1, 2);
            Check(!Launch(g) && LaunchOptions(g) == 0, "2 mana cannot pay the discounted 3-mana launch");
            Check(StarshipRules.PendingLaunchDiscount(p1) == 2 && StarshipRules.IsBuilding(p1), "a refused launch leaves the discount pending");
            // Snapshot round-trip mid-discount: the private controller tag survives CloneExact.
            SetMana(p1, 3);
            var clone = g.CloneExact();
            var cp = clone.Player1;
            Check(StarshipRules.PendingLaunchDiscount(cp) == 2 && StarshipRules.LaunchCost(cp) == 3, "CloneExact keeps the pending launch discount");
            Check(Launch(clone) && clone.Player1.UsedMana == 3 && StarshipRules.PendingLaunchDiscount(clone.Player1) == 0,
                "the cloned game launches for the discounted 3 and consumes the discount");
            Check(StarshipRules.PendingLaunchDiscount(p1) == 2 && StarshipRules.IsBuilding(p1), "the original game still holds its pending discount");
        }
    }

    // ------------------------------------------------------------------ launch-trigger Starship Pieces

    private static void LaunchTriggerPieces()
    {
        // SC_406 Yamato Cannon: Battlecry destroys a random enemy minion; also triggers on launch.
        {
            var g = NewGame(p2Hand: new[] { Yeti });
            Controller p1 = g.Player1, p2 = g.Player2;
            PlayMinion(g, p1, "SC_406"); // 3/3
            var croc = Place(p2, Croc);
            // Re-play its Battlecry through the real card: the first SC_406 already ran its Battlecry when the board was empty.
            Check(croc.Zone == p2.BoardZone, "fixture: Croc survived the empty-board Battlecry");
            var second = AddHand(p1, "SC_406");
            SetMana(p1, 10);
            var task = FindPlay(g, p1, second);
            Check(task != null && g.Process(task), "second Yamato Cannon play accepted");
            Check(croc.IsDead && p2.BoardZone.Count == 0, "SC_406 Battlecry destroyed the only enemy minion");
            Check(p1.BoardZone.Count(m => m.Card.Id == "SC_406") == 2, "two Yamato Cannons on the board");
            // Launch a Starship containing SC_406: its on-launch trigger destroys an enemy minion again.
            var g2 = NewGame();
            Controller q = g2.Player1, r = g2.Player2;
            Kill(g2, Place(q, "SC_406")); // 3/3 piece -> waiting Starship
            var op1 = Place(r, Croc);
            var op2 = Place(r, Yeti);
            Check(StarshipRules.IsBuilding(q) && StarshipRules.WaitingStarship(q).AttackDamage == 3, "fixture: waiting 3/3 Starship from Yamato Cannon");
            SetMana(q, 10);
            Check(Launch(g2), "Yamato Cannon Starship launched");
            var ship = q.BoardZone.Interactable.Single(m => m.Card.Id == Battlecruiser);
            Check(ship.AttackDamage == 3 && ship.BaseHealth == 3, "launched Starship has the Yamato Cannon's printed 3/3 stats");
            Check(r.BoardZone.Count(m => !m.IsDead) == 1 && (op1.IsDead ^ op2.IsDead), "on launch Yamato Cannon destroyed exactly one random enemy minion");
            Check(StarshipRules.LaunchCount(q) == 1, "launch recorded");
        }
        // SC_406 with no enemy minions on launch does nothing (no crash, hero untouched).
        {
            var g = NewGame();
            Controller p1 = g.Player1, p2 = g.Player2;
            Kill(g, Place(p1, "SC_406"));
            SetMana(p1, 10);
            Check(Launch(g), "Yamato Cannon Starship launched into an empty enemy board");
            Check(p2.Hero.Health == 30 && p2.BoardZone.Count == 0, "no enemy minions: Yamato Cannon's launch trigger does nothing");
        }

        // SC_409 Missile Pod: Battlecry deals 1 damage to all enemies; also triggers on launch.
        {
            var g = NewGame();
            Controller p1 = g.Player1, p2 = g.Player2;
            var a = Place(p2, Croc);  // 2/3
            var b = Place(p2, Yeti);  // 4/5
            PlayMinion(g, p1, "SC_409");
            Check(p2.Hero.Health == 29 && a.Health == 2 && b.Health == 4, "SC_409 Battlecry deals 1 to the enemy hero and every enemy minion");
            Check(p1.Hero.Health == 30 && p1.BoardZone.Single(m => m.Card.Id == "SC_409").Health == 3, "Missile Pod does not hit friendly characters");
            // Launch with another Missile Pod in the ledger: hits all enemies again.
            var g2 = NewGame();
            Controller q = g2.Player1, r = g2.Player2;
            Kill(g2, Place(q, "SC_409"));
            var c = Place(r, Croc);
            var d = Place(r, Yeti);
            SetMana(q, 10);
            Check(Launch(g2), "Missile Pod Starship launched");
            Check(r.Hero.Health == 29 && c.Health == 2 && d.Health == 4, "on launch Missile Pod deals 1 to all enemies");
            var ship = q.BoardZone.Interactable.Single(m => m.Card.Id == Battlecruiser);
            Check(ship.AttackDamage == 1 && ship.BaseHealth == 3, "launched Starship has the Missile Pod's printed 1/3 stats");
        }
        // Two Missile Pod copies in one Starship: the on-launch script runs once per copy (2 damage to all enemies).
        {
            var g = NewGame();
            Controller p1 = g.Player1, p2 = g.Player2;
            Kill(g, Place(p1, "SC_409"));
            Kill(g, Place(p1, "SC_409"));
            var croc = Place(p2, Croc); // 2/3
            SetMana(p1, 10);
            Check(Launch(g), "double Missile Pod Starship launched");
            Check(p2.Hero.Health == 28 && croc.Health == 1, "each Missile Pod copy triggers on launch (1 damage twice)");
        }
    }

    private static void GravitationalDisplacer()
    {
        // GDB_466 + GDB_100: launched Starship is 8/8 Taunt with "Deathrattle: Gain 4 Armor"; the Displacer summons a
        // full copy of the launched Starship with the same ledger, stats, keyword and inherited Deathrattle.
        {
            var g = NewGame(p1Hand: new[] { "GDB_466" });
            Controller p1 = g.Player1;
            PlayMinion(g, p1, "GDB_466"); // standalone 5/4 body, no immediate effect
            Check(p1.BoardZone.Count == 1 && p1.BoardZone.Single().Card.Id == "GDB_466", "GDB_466 is a 5/4 Starship Piece body on the board");
            // Build a fresh Starship from GDB_466 + GDB_100 (Arkonite Defense Crystal 3/4 Taunt, Deathrattle gain 4 Armor).
            Kill(g, Place(p1, "GDB_100"));
            Kill(g, Place(p1, "GDB_466"));
            var waiting = StarshipRules.WaitingStarship(p1);
            Check(waiting != null && waiting.AttackDamage == 8 && waiting.BaseHealth == 8, "fixture: waiting 8/8 Starship (5/4 + 3/4)");
            SetMana(p1, 10);
            Check(Launch(g), "Displacer Starship launched");
            var ships = p1.BoardZone.Interactable.Where(m => m.Card.Id == Battlecruiser).ToArray();
            Check(ships.Length == 2, "GDB_466 launch trigger summons a copy of the launched Starship");
            var original = ships[0];
            var copy = ships[1];
            foreach (var ship in ships)
            {
                Check(ship.AttackDamage == 8 && ship.BaseHealth == 8 && ship.HasTaunt && ship.HasDeathrattle &&
                    StarshipRules.IsLaunchedStarship(ship) && !StarshipRules.IsPermanent(ship) && !ship.Untouchable,
                    "launched Starship and its copy are 8/8 Taunt launched minions");
                Check(string.Join(",", StarshipRules.Pieces(ship).Select(p => p.Id)) == "GDB_100,GDB_466",
                    "both the original and the copy carry the full two-piece ledger");
            }
            Check(copy.Id != original.Id && !ReferenceEquals(copy, original), "the copy is a distinct entity");
            Check(StarshipRules.LaunchCount(p1) == 1, "the copy does not count as another launch");
            // The copied Starship inherits the Arkonite Defense Crystal's Deathrattle: killing the copy gains 4 Armor.
            int armorBefore = p1.Hero.Armor;
            Kill(g, copy);
            Check(p1.Hero.Armor == armorBefore + 4, "the copied Starship keeps the ledger's Deathrattle (Gain 4 Armor)");
            Check(original.Zone == p1.BoardZone && p1.BoardZone.Interactable.Count(m => m.Card.Id == Battlecruiser) == 1,
                "the original Starship stays on the board after the copy dies");
        }
        // Full board: launch still succeeds in place, but the copy has no slot to be summoned into.
        {
            var g = NewGame();
            Controller p1 = g.Player1;
            Kill(g, Place(p1, "GDB_466"));
            for (int i = 0; i < 6; i++) Place(p1, Yeti); // waiting Permanent + 6 Yetis = full 7 slots
            Check(p1.BoardZone.IsFull && StarshipRules.IsBuilding(p1), "fixture: full board with a waiting Starship");
            SetMana(p1, 10);
            Check(Launch(g), "launch is still possible on a full board (the Permanent stays in place)");
            Check(p1.BoardZone.Count(m => m.Card.Id == Battlecruiser) == 1, "full board: no room for the Displacer's copy");
            Check(p1.BoardZone.Count == 7, "board stays at 7 minions");
        }
        // Displacer alone: the waiting Starship is 5/4; launch makes it 5/4 and summons a second 5/4 copy.
        {
            var g = NewGame();
            Controller p1 = g.Player1;
            Kill(g, Place(p1, "GDB_466"));
            SetMana(p1, 10);
            Check(Launch(g), "single Displacer Starship launched");
            var ships = p1.BoardZone.Interactable.Where(m => m.Card.Id == Battlecruiser).ToArray();
            Check(ships.Length == 2 && ships.All(m => m.AttackDamage == 5 && m.BaseHealth == 4), "two 5/4 Starships after launching GDB_466");
        }
    }

    // ------------------------------------------------------------------ Starport / Lift Off and their tokens

    private static void StarportAndLiftOff()
    {
        // SC_403 Starport: a 2-mana Location (2 Durability) that summons a random 2/1 Starship Piece with a launch effect.
        {
            var g = NewGame(p1Hand: new[] { "SC_403" });
            Controller p1 = g.Player1;
            var loc = PlayAny(g, p1, "SC_403");
            Check(loc is BoardObject board && board.Zone == p1.BoardZone && board.Card.Id == "SC_403", "Starport enters play as a Location");
            Check(p1.UsedMana == 2, "Starport paid 2 mana");
            var activate = p1.Options().OfType<ActivateLocationTask>().SingleOrDefault(t => t.Source?.Id == loc.Id);
            Check(activate != null, "Starport activation is offered");
            Check(g.Process(activate), "Starport activation accepted");
            Check(p1.BoardZone.Count == 1 && StarshipRules.IsStarshipPiece(p1.BoardZone[0].Card) &&
                p1.BoardZone[0].AttackDamage == 2 && p1.BoardZone[0].BaseHealth == 1 && p1.BoardZone[0].Card.Cost == 1 &&
                new[] { "SC_403a", "SC_403b", "SC_403c", "SC_403d", "SC_403f" }.Contains(p1.BoardZone[0].Card.Id) &&
                p1.BoardZone[0][(GameTag)3458] == 1,
                "Starport summoned a random 2/1 Terran Starship Piece token with a launch effect");
            Check(loc is BoardObject after && after[GameTag.LOCATION_ACTION_COOLDOWN] != 0, "using the Location puts it on cooldown");
            Check(activate is ActivateLocationTask && loc.Zone == p1.BoardZone && loc.Card.Health == 2 && p1.BoardZone.Slots.Contains(loc),
                "Starport stays on the board with 2 Durability");
        }
        // SC_410 Lift Off: draw 2 Terran cards (printed tag 3458), then summon a random 2/1 launch-effect Piece.
        {
            var g = NewGame(p1Deck: new[] { Croc, "SC_401", Yeti, "SC_404", "GDB_101", Fireball, "SC_408" });
            Controller p1 = g.Player1;
            var spell = PlayAny(g, p1, "SC_410");
            var drawn = p1.HandZone.OrderBy(c => 0).ToArray();
            Check(p1.HandZone.Count == 2, "Lift Off drew exactly two Terran cards");
            Check(p1.HandZone.All(c => c.Card[(GameTag)3458] == 1), "both drawn cards carry the printed Terran tag");
            Check(string.Join(",", p1.HandZone.Select(c => c.Card.Id).OrderBy(x => x)) == "SC_401,SC_404",
                "the two earliest Terran cards in deck order were drawn (SC_401 and SC_404)");
            Check(p1.DeckZone.Count == 5, "non-Terran cards were skipped and left in the deck");
            Check(p1.BoardZone.Count == 1 && StarshipRules.IsStarshipPiece(p1.BoardZone[0].Card) &&
                p1.BoardZone[0].AttackDamage == 2 && p1.BoardZone[0].BaseHealth == 1 &&
                new[] { "SC_403a", "SC_403b", "SC_403c", "SC_403d", "SC_403f" }.Contains(p1.BoardZone[0].Card.Id),
                "Lift Off summoned a 2/1 launch-effect Starship Piece");
            Check(p1.UsedMana == 3 && spell.Zone == p1.GraveyardZone, "Lift Off paid 3 mana and went to the graveyard");
        }
        // Lift Off with fewer than two Terran cards in deck: draws what exists and still summons the Piece.
        {
            var g = NewGame(p1Deck: new[] { Croc, "SC_401", Yeti });
            Controller p1 = g.Player1;
            PlayAny(g, p1, "SC_410");
            Check(p1.HandZone.Count == 1 && p1.HandZone.Single().Card.Id == "SC_401" && p1.BoardZone.Count == 1,
                "Lift Off with one Terran card in deck draws it and still summons the Piece");
        }
        // SC_403a Viking: when launched, gain 5 Armor.
        {
            var g = NewGame();
            Controller p1 = g.Player1;
            Kill(g, Place(p1, "SC_403a"));
            SetMana(p1, 10);
            Check(Launch(g) && p1.Hero.Armor == 5, "Viking's launch effect gains 5 Armor");
            Check(p1.BoardZone.Interactable.Single(m => m.Card.Id == Battlecruiser).AttackDamage == 2 &&
                p1.BoardZone.Interactable.Single(m => m.Card.Id == Battlecruiser).BaseHealth == 1, "Viking Starship is a 2/1");
        }
        // SC_403b Liberator: when launched, deal 2 damage to all enemy minions (not the enemy hero).
        {
            var g = NewGame();
            Controller p1 = g.Player1, p2 = g.Player2;
            Kill(g, Place(p1, "SC_403b"));
            var croc = Place(p2, Croc); // 2/3
            var yeti = Place(p2, Yeti); // 4/5
            SetMana(p1, 10);
            Check(Launch(g), "Liberator Starship launched");
            Check(croc.Health == 1 && yeti.Health == 3 && p2.Hero.Health == 30, "Liberator's launch effect deals 2 to all enemy minions only");
        }
        // SC_403c Raven: when launched, gain 2 random Bonus Effects.
        {
            var g = NewGame();
            Controller p1 = g.Player1;
            Kill(g, Place(p1, "SC_403c"));
            SetMana(p1, 10);
            Check(Launch(g), "Raven Starship launched");
            var ship = p1.BoardZone.Interactable.Single(m => m.Card.Id == Battlecruiser);
            Check(ship[BonusEffects.State] != 0, "Raven's launch effect marks the Starship as having Bonus Effects");
            int active = BonusEffects.Pool.Count(k => BonusEffects.Active(ship, k));
            Check(active == 2, "Raven grants exactly 2 distinct random Bonus Effects (got " + active + ")");
        }
        // SC_403d Banshee: when launched, deal 3 damage to a random enemy (hero or minion); with no enemy minions the
        // enemy hero is the only enemy.
        {
            var g = NewGame();
            Controller p1 = g.Player1, p2 = g.Player2;
            Kill(g, Place(p1, "SC_403d"));
            SetMana(p1, 10);
            Check(Launch(g), "Banshee Starship launched");
            Check(p2.Hero.Health == 27 && p2.BoardZone.Count == 0, "Banshee's launch effect deals 3 to a random enemy (the enemy hero when no enemy minions exist)");
            // With an enemy minion and the enemy hero, the 3 damage lands on exactly one of them.
            var g2 = NewGame();
            Controller q = g2.Player1, r = g2.Player2;
            Kill(g2, Place(q, "SC_403d"));
            var croc = Place(r, Croc); // 2/3
            SetMana(q, 10);
            Check(Launch(g2), "second Banshee Starship launched");
            bool hitHero = r.Hero.Health == 27 && croc.Health == 3;
            bool hitMinion = r.Hero.Health == 30 && croc.Health == 0 || r.Hero.Health == 30 && croc.IsDead;
            Check(hitHero || hitMinion, "Banshee's launch effect deals 3 to one random enemy: the hero or the minion");
        }
        // SC_403f Medivac: when launched, summon two 2/2 Taunt Marines.
        {
            var g = NewGame();
            Controller p1 = g.Player1;
            Kill(g, Place(p1, "SC_403f"));
            SetMana(p1, 10);
            Check(Launch(g), "Medivac Starship launched");
            var marines = p1.BoardZone.Interactable.Where(m => m.Card.Id == Marine).ToArray();
            Check(marines.Length == 2 && marines.All(m => m.AttackDamage == 2 && m.BaseHealth == 2 && m.HasTaunt),
                "Medivac's launch effect summons two 2/2 Taunt Marines");
            Check(p1.BoardZone.Count == 3, "Starship + two Marines on the board");
        }
    }

    // ------------------------------------------------------------------ transform-in-hand cards: Siege Tank / Thor

    private static void TransformInHand()
    {
        // Before any launch SC_413 / SC_414 stay base in hand and on the board.
        {
            var g = NewGame(p1Hand: new[] { "SC_413", "SC_414" });
            Controller p1 = g.Player1;
            g.DeathProcessingAndAuraUpdate();
            Check(p1.HandZone.Any(c => c.Card.Id == "SC_413") && p1.HandZone.Any(c => c.Card.Id == "SC_414"),
                "without a launch, Siege Tank and Thor stay in their base forms");
        }
        // After a launch: SC_413 -> SC_413t and SC_414 -> SC_414t in hand; on-board copies stay base; enemy hand untouched.
        {
            var g = NewGame(p1Hand: new[] { "SC_413", "SC_414" }, p2Hand: new[] { "SC_413", "SC_414" });
            Controller p1 = g.Player1, p2 = g.Player2;
            var onBoardTank = Place(p1, "SC_413");
            Kill(g, Place(p1, "GDB_101"));
            SetMana(p1, 10);
            Check(Launch(g), "launch to enable the in-hand transforms");
            Check(p1.HandZone.Count(c => c.Card.Id == "SC_413t") == 1 && p1.HandZone.Count(c => c.Card.Id == "SC_414t") == 1 &&
                p1.HandZone.All(c => c.Card.Id != "SC_413" && c.Card.Id != "SC_414"),
                "SC_413 and SC_414 transformed into SC_413t / SC_414t in hand after the launch");
            Check(p1.HandZone.Single(c => c.Card.Id == "SC_413t").Cost == 5 && p1.HandZone.Single(c => c.Card.Id == "SC_414t").Cost == 8,
                "the transformed forms keep their printed Costs (5 and 8)");
            Check(onBoardTank.Card.Id == "SC_413" && onBoardTank.Zone == p1.BoardZone, "an on-board Siege Tank does not transform (transform is in hand only)");
            Check(p2.HandZone.Count(c => c.Card.Id == "SC_413") == 1 && p2.HandZone.Count(c => c.Card.Id == "SC_414") == 1,
                "the enemy hand is not transformed by our launch");
            // A card drawn/added after the launch transforms as well.
            var late = AddHand(p1, "SC_413");
            g.DeathProcessingAndAuraUpdate();
            Check(late.Card.Id == "SC_413t", "a Siege Tank entering hand after the launch transforms into SC_413t");
        }
        // SC_413 Siege Tank: Battlecry deals 10 damage to a random enemy minion.
        {
            var g = NewGame(p1Hand: new[] { "SC_413" });
            Controller p1 = g.Player1, p2 = g.Player2;
            var yeti = Place(p2, Yeti); // 4/5
            var tank = PlayMinion(g, p1, "SC_413");
            Check(tank.Card.Id == "SC_413" && yeti.IsDead && p2.Hero.Health == 30,
                "base Siege Tank deals 10 to the only enemy minion (a 4/5 dies), no excess to the hero");
        }
        // SC_413t Siege Tank, Deployed: 10 damage to a random enemy minion; excess damage hits the enemy hero.
        {
            var g = NewGame(p1Hand: new[] { "SC_413" });
            Controller p1 = g.Player1, p2 = g.Player2;
            Kill(g, Place(p1, "GDB_101"));
            SetMana(p1, 10);
            Check(Launch(g), "fixture: launch so SC_413 becomes SC_413t");
            var croc = Place(p2, Croc); // 2/3: excess 7
            PlayMinion(g, p1, "SC_413t");
            Check(croc.IsDead && p2.Hero.Health == 23, "SC_413t deals 10 to the 2/3 minion; the 7 excess damage hits the enemy hero");
            // Surviving target: no excess damage.
            var g2 = NewGame();
            Controller q = g2.Player1, r = g2.Player2;
            var big = Place(r, "CS2_200"); // Boulderfist Ogre 6/7
            PlayMinion(g2, q, "SC_413t");
            Check(big.Health == -3 || big.IsDead, "SC_413t kills a 6/7 Ogre");
            Check(r.Hero.Health == 27, "SC_413t's 3 excess damage (10 - 7) hits the enemy hero");
        }
        // SC_414 Thor: targeted 5 damage; SC_414t repeats at a random enemy for each Starship launched this game.
        {
            var g = NewGame(p1Hand: new[] { "SC_414" });
            Controller p1 = g.Player1, p2 = g.Player2;
            var croc = Place(p2, Croc); // 2/3
            PlayAny(g, p1, "SC_414", croc);
            Check(croc.IsDead && p2.Hero.Health == 30, "base Thor deals 5 damage to the chosen minion");
            // After one launch, Thor in hand is SC_414t: targeted 5 + one random-enemy repeat of 5.
            var g2 = NewGame(p1Hand: new[] { "SC_414" });
            Controller q = g2.Player1, r = g2.Player2;
            Kill(g2, Place(q, "GDB_101"));
            SetMana(q, 10);
            Check(Launch(g2), "fixture: one launch so Thor becomes SC_414t");
            Check(q.HandZone.Single(c => c.Card.Id == "SC_414t").Card.Cost == 8, "SC_414t is in hand at cost 8");
            SetMana(q, 10);
            PlayAny(g2, q, "SC_414t", r.Hero);
            Check(r.Hero.Health == 20, "SC_414t with one launch: 5 to the chosen hero + one random enemy repeat of 5 (hero only target) -> 10 damage");
            // With two launches: 5 + 5 + 5 = 15 to the enemy hero when no enemy minions exist.
            var g3 = NewGame(p1Hand: new[] { "SC_414" });
            Controller a = g3.Player1, b = g3.Player2;
            Kill(g3, Place(a, "GDB_101"));
            SetMana(a, 10);
            Check(Launch(g3), "fixture: first launch");
            Kill(g3, Place(a, "GDB_101"));
            SetMana(a, 10);
            Check(Launch(g3) && StarshipRules.LaunchCount(a) == 2, "fixture: second launch (launch count 2)");
            PlayAny(g3, a, "SC_414t", b.Hero);
            Check(b.Hero.Health == 15, "SC_414t with two launches: 5 + two random repeats of 5 -> 15 damage to the lone enemy hero");
            // Repeat at a random enemy can hit an enemy minion instead of the hero.
            var g4 = NewGame(p1Hand: new[] { "SC_414" });
            Controller x = g4.Player1, y = g4.Player2;
            Kill(g4, Place(x, "GDB_101"));
            SetMana(x, 10);
            Check(Launch(g4), "fixture: one launch for the minion-repeat case");
            var ogre = Place(y, "CS2_200"); // 6/7
            PlayAny(g4, x, "SC_414t", y.Hero);
            // Targeted hit always lands on the chosen hero (5); the one repeat lands on the hero or the Ogre.
            bool heroHit = y.Hero.Health == 20 && ogre.Health == 7;
            bool ogreHit = y.Hero.Health == 25 && ogre.Health == 2;
            Check(heroHit || ogreHit, "SC_414t's repeat hits a random enemy: the hero or the enemy minion");
        }
    }

    // ------------------------------------------------------------------ SC_408 Ghost / GDB_856 Exarch Othaar

    private static void GhostAndExarchOthaar()
    {
        // SC_408 Ghost: Stealth 6/2; Battlecry only while building a Starship: destroy the lowest-Cost enemy hand card.
        {
            var g = NewGame(p2Hand: new[] { Yeti, ArcaneIntellect, Croc, Fireball, "CS2_200" });
            Controller p1 = g.Player1, p2 = g.Player2;
            var ghost = PlayMinion(g, p1, "SC_408");
            Check(ghost.Card.Id == "SC_408" && ghost.AttackDamage == 6 && ghost.BaseHealth == 2 && ghost.HasStealth, "Ghost is a 6/2 with Stealth");
            Check(p2.HandZone.Count == 5, "not building a Starship: Ghost's Battlecry destroys nothing");
            // Build a waiting Starship, then play a second Ghost.
            Kill(g, Place(p1, "GDB_101"));
            Check(StarshipRules.IsBuilding(p1), "fixture: building a Starship");
            var second = AddHand(p1, "SC_408");
            SetMana(p1, 10);
            var play = FindPlay(g, p1, second);
            Check(play != null && g.Process(play), "Ghost Battlecry play accepted");
            Check(p2.HandZone.Count == 4 && p2.HandZone.All(c => c.Card.Id != Croc),
                "Ghost destroyed the lowest-Cost card in the opponent's hand (River Crocolisk, 2 mana)");
            Check(p2.HandZone.Count(c => c.Card.Id == ArcaneIntellect) == 1 && p2.HandZone.Count(c => c.Card.Id == Fireball) == 1 &&
                p2.HandZone.Count(c => c.Card.Id == Yeti) == 1 && p2.HandZone.Count(c => c.Card.Id == "CS2_200") == 1,
                "only the cheapest card left the enemy hand; the other four cards stay");
            Check(p2.GraveyardZone.Any(c => c.Card.Id == Croc), "the destroyed card went to the opponent's graveyard");
            Check(p1.HandZone.Count == 0 && p1.BoardZone.Count == 3 && p1.BoardZone.Interactable.Count(m => m.Card.Id == "SC_408") == 2 &&
                StarshipRules.IsBuilding(p1), "both Ghosts and the waiting Starship are on the board; nothing was added to our hand");
        }
        // Tied lowest-Cost cards: exactly one of the tied cards is destroyed.
        {
            var g = NewGame(p2Hand: new[] { Yeti, Croc, Croc, Fireball, "CS2_200" });
            Controller p1 = g.Player1, p2 = g.Player2;
            Kill(g, Place(p1, "GDB_101"));
            PlayMinion(g, p1, "SC_408");
            Check(p2.HandZone.Count == 4 && p2.GraveyardZone.Count == 1 && p2.GraveyardZone.Single().Card.Id == Croc &&
                p2.HandZone.Count(c => c.Card.Id == Croc) == 1 && p2.HandZone.Any(c => c.Card.Id == Yeti),
                "with tied lowest-Cost cards, Ghost destroys exactly one of them");
        }
        // Opponent with an empty hand: nothing happens.
        {
            var g = NewGame();
            Controller p1 = g.Player1;
            Kill(g, Place(p1, "GDB_101"));
            PlayMinion(g, p1, "SC_408");
            Check(g.Player2.HandZone.Count == 0 && g.Player2.GraveyardZone.Count == 0, "Ghost with an empty enemy hand does nothing");
        }

        // GDB_856 Exarch Othaar: Battlecry: If you're building a Starship, get 3 different Arcane spells, costs (2) less.
        {
            var g = NewGame();
            Controller p1 = g.Player1;
            PlayMinion(g, p1, "GDB_856");
            Check(p1.HandZone.Count == 0, "not building a Starship: Exarch Othaar gets no spells");
            Kill(g, Place(p1, "GDB_101"));
            var second = AddHand(p1, "GDB_856");
            SetMana(p1, 10);
            var play = FindPlay(g, p1, second);
            Check(play != null && g.Process(play), "Exarch Othaar Battlecry play accepted");
            Check(p1.HandZone.Count == 3, "building a Starship: Exarch Othaar adds 3 Arcane spells");
            var spells = p1.HandZone.ToArray();
            Check(spells.All(c => c.Card.Type == CardType.SPELL && c.Card[GameTag.SPELL_SCHOOL] == 1 && c.Card.Implemented && c.Card.Collectible),
                "all three generated cards are collectible implemented Arcane spells");
            Check(spells.Select(c => c.Card.Id).Distinct().Count() == 3, "the three Arcane spells are different");
            Check(spells.All(c => c.Cost == Math.Max(0, c.Card.Cost - 2)), "each generated Arcane spell costs (2) less");
            foreach (var spell in spells.Where(c => c.Card.Cost >= 2).ToArray())
                Check(spell.Cost == spell.Card.Cost - 2, "a (2)+ cost Arcane spell is discounted by exactly 2: " + spell.Card.Id);
            Check(p1.UsedMana == 3 && second.Zone == p1.BoardZone, "Exarch Othaar is on the board; paid 3 mana");
        }
        // Arcane spells costing (1): the discount cannot push the cost below 0.
        {
            var g = NewGame();
            Controller p1 = g.Player1;
            Kill(g, Place(p1, "GDB_101"));
            // All generated spells must end up at max(0, printed - 2); check the floor for any 1-cost Arcane spell generated.
            PlayMinion(g, p1, "GDB_856");
            Check(p1.HandZone.Count == 3 && p1.HandZone.All(c => c.Cost >= 0 && c.Cost == Math.Max(0, c.Card.Cost - 2)),
                "generated Arcane spells never cost less than 0");
        }
        // Hand space: with 8 cards in hand only 2 Arcane spells are added; the third is not generated into a full hand.
        {
            var g = NewGame();
            Controller p1 = g.Player1;
            for (int i = 0; i < 8; i++) AddHand(p1, Yeti);
            Kill(g, Place(p1, "GDB_101"));
            PlayMinion(g, p1, "GDB_856");
            Check(p1.HandZone.Count == 10, "Exarch Othaar fills an 8-card hand to 10 with 2 Arcane spells");
            Check(p1.HandZone.Count(c => c.Card.Type == CardType.SPELL) == 2, "only the 2 spells that fit were generated");
        }
    }

    // ------------------------------------------------------------------ GDB_102 Starship Schematic

    private static void StarshipSchematic()
    {
        var g = NewGame(CardClass.ROGUE);
        Controller p1 = g.Player1;
        var card = AddHand(p1, "GDB_102");
        SetMana(p1, 10);
        var play = FindPlay(g, p1, card);
        Check(play != null && g.Process(play), "Starship Schematic spell play accepted");
        Check(p1.UsedMana == 1, "Starship Schematic paid 1 mana");
        Check(p1.Choice != null, "Starship Schematic opens a Discover choice");
        var offers = p1.Choice.Choices.ToArray();
        Check(offers.Length == 3, "Starship Schematic offers three Starship Pieces");
        var offerCards = offers.Select(id => g.IdEntityDic[id].Card).ToArray();
        Check(offerCards.All(c => StarshipRules.IsStarshipPiece(c) && c.Collectible && c.Implemented && c.Class != CardClass.ROGUE && c.Class != CardClass.NEUTRAL),
            "every offer is an implemented collectible Starship Piece from a class other than Rogue (neutral excluded)");
        Check(offerCards.Select(c => c.Id).Distinct().Count() == 3, "the three offered Starship Pieces are different");
        Check(p1.Choice.HistoryDiscoverId != 0, "the choice is recorded as a real Discover");
        int chosenEntityId = offers[1];
        Card chosenCard = g.IdEntityDic[chosenEntityId].Card;
        int printedCost = chosenCard.Cost;
        Answer(g, chosenEntityId);
        Check(p1.Choice == null && !g.Resolution.HasSuspendedEffect, "answering the Discover completes the spell");
        Check(card.Zone == p1.GraveyardZone, "Starship Schematic went to the graveyard after its Discover resolved");
        Check(p1.HandZone.Count == 1, "the chosen Starship Piece enters the hand");
        var delivered = p1.HandZone.Single();
        Check(delivered.Card.Id == chosenCard.Id, "the delivered card is the chosen offer: " + chosenCard.Id);
        Check(delivered.Cost == Math.Max(0, printedCost - 1), "the chosen Starship Piece costs (1) less (" + printedCost + " -> " + delivered.Cost + ")");
        // The discount is a real cost modifier on that hand card (not a global rule): a second copy at printed cost stays full price.
        var plain = AddHand(p1, chosenCard.Id);
        Check(plain.Cost == printedCost, "another copy of the same Piece is not discounted");
        Check(StarshipRules.IsStarshipPiece(delivered.Card) && delivered.Zone == p1.HandZone, "the discounted card is a Starship Piece in hand");
    }

    // ------------------------------------------------------------------ GDB_340 Star Vulpera

    private static void StarVulpera()
    {
        // Target the enemy waiting Permanent Starship: it is destroyed (and is not a Piece, so no new Starship starts).
        {
            var g = NewGame(p1Hand: new[] { "GDB_340" });
            Controller p1 = g.Player1, p2 = g.Player2;
            var enemyPiece = Place(p2, "GDB_101"); // 2/2 Divine Shield piece -> killing it builds the enemy's waiting Starship
            Kill(g, enemyPiece);
            var waiting = StarshipRules.WaitingStarship(p2);
            Check(waiting != null && StarshipRules.IsPermanent(waiting), "fixture: enemy is building a waiting Starship");
            var vulpera = AddHand(p1, "GDB_340");
            SetMana(p1, 10);
            var target = FindPlay(g, p1, vulpera, waiting);
            Check(target != null, "Star Vulpera can target the enemy waiting Starship Permanent");
            Check(!p1.Options().OfType<PlayCardTask>().Any(t => ReferenceEquals(t.Source, vulpera) && t.ActionTarget == null),
                "Star Vulpera cannot be played without a legal Starship/Piece target");
            Check(g.Process(target), "Star Vulpera targeting the waiting Starship accepted");
            Check(p1.UsedMana == 5, "Star Vulpera paid 5 mana");
            Check(waiting.Zone == p2.GraveyardZone && StarshipRules.WaitingStarship(p2) == null && !StarshipRules.IsBuilding(p2),
                "the enemy waiting Starship was destroyed and is no longer waiting to launch");
            Check(p1.BoardZone.Count == 1 && p1.BoardZone.Single().Card.Id == "GDB_340", "Star Vulpera itself entered the board as a 4/5");
        }
        // Target an enemy launched Starship minion: it is destroyed.
        {
            var g = NewGame(p1Hand: new[] { "GDB_340" });
            Controller p1 = g.Player1, p2 = g.Player2;
            Kill(g, Place(p2, "GDB_101"));
            End(g); // Player2's turn
            SetMana(p2, 10);
            Check(Launch(g), "fixture: enemy launched its Starship");
            var enemyShip = p2.BoardZone.Interactable.Single(m => StarshipRules.IsLaunchedStarship(m));
            End(g); // back to Player1
            SetMana(p1, 10);
            var vulpera = AddHand(p1, "GDB_340");
            var target = FindPlay(g, p1, vulpera, enemyShip);
            Check(target != null, "Star Vulpera can target an enemy launched Starship");
            Check(g.Process(target) && enemyShip.IsDead && p2.BoardZone.Count == 0, "Star Vulpera destroyed the enemy launched Starship");
        }
        // Target an enemy Starship Piece minion: it is destroyed, and its death starts the enemy's waiting Starship.
        {
            var g = NewGame(p1Hand: new[] { "GDB_340" });
            Controller p1 = g.Player1, p2 = g.Player2;
            var piece = Place(p2, "GDB_106"); // 3/2 Deathrattle-less Spellburst Starship Piece
            Check(StarshipRules.IsStarshipPiece(piece.Card) && StarshipRules.WaitingStarship(p2) == null, "fixture: enemy Starship Piece on board, no waiting Starship yet");
            var vulpera = AddHand(p1, "GDB_340");
            SetMana(p1, 10);
            var target = FindPlay(g, p1, vulpera, piece);
            Check(target != null, "Star Vulpera can target an enemy Starship Piece minion");
            Check(g.Process(target), "Star Vulpera targeting the enemy Piece accepted");
            Check(piece.Zone == p2.GraveyardZone, "the enemy Starship Piece was destroyed");
            Check(StarshipRules.IsBuilding(p2) && StarshipRules.WaitingStarship(p2) != null, "the destroyed enemy Piece builds the enemy's waiting Starship");
        }
        // Regular enemy minions, own minions and own Starships are not valid targets; with none eligible the card is unplayable.
        {
            var g = NewGame(p1Hand: new[] { "GDB_340" });
            Controller p1 = g.Player1, p2 = g.Player2;
            var enemyYeti = Place(p2, Yeti);
            Kill(g, Place(p1, "GDB_101"));
            var ownWaiting = p1.BoardZone.Slots.OfType<Minion>().Single(m => StarshipRules.IsPermanent(m));
            var vulpera = AddHand(p1, "GDB_340");
            SetMana(p1, 10);
            Check(FindPlay(g, p1, vulpera, enemyYeti) == null, "a regular enemy minion is not a valid Star Vulpera target");
            Check(FindPlay(g, p1, vulpera, ownWaiting) == null, "our own waiting Starship is not a valid Star Vulpera target");
            Check(!p1.Options().OfType<PlayCardTask>().Any(t => ReferenceEquals(t.Source, vulpera)), "with no enemy Starship or Piece, Star Vulpera has no legal play");
            // Own launched Starship is not a valid target either.
            SetMana(p1, 10);
            Check(Launch(g), "fixture: our own Starship launches");
            var ownShip = p1.BoardZone.Interactable.Single(m => m.Card.Id == Battlecruiser);
            Check(FindPlay(g, p1, vulpera, ownShip) == null, "our own launched Starship is not a valid Star Vulpera target");
        }
        // Tradeable: the printed tag makes the generic Trade option available; the card stays unplayed.
        {
            var g = NewGame(p1Hand: new[] { "GDB_340" }, p1Deck: new[] { Yeti, Croc, Yeti });
            Controller p1 = g.Player1;
            var vulpera = p1.HandZone.Single();
            Check(vulpera.Card[GameTag.TRADEABLE] == 1, "fixture: Tradeable tag on Star Vulpera");
            var trade = p1.Options().OfType<TradeCardTask>().SingleOrDefault(t => ReferenceEquals(t.Source, vulpera));
            Check(trade != null, "TradeCardTask is offered for Star Vulpera");
            SetMana(p1, 10);
            int deckBefore = p1.DeckZone.Count;
            Check(g.Process(trade), "Star Vulpera can be traded");
            Check(p1.DeckZone.Count == deckBefore && p1.DeckZone.Any(c => c.Card.Id == "GDB_340") && p1.HandZone.Count == 1,
                "trading shuffles Star Vulpera into the deck and draws the top card");
            Check(p1.UsedMana == 1 && p1.BoardZone.Count == 0, "trading costs 1 mana and does not play the Battlecry");
        }
    }

    // ------------------------------------------------------------------ GDB_103 Sha'tari Cloakfield / GDB_107 Specimen Claw

    private static void CloakfieldAndClaw()
    {
        // GDB_103: Elusive. Your first spell each turn costs (1) less.
        {
            var g = NewGame(CardClass.DRUID, p1Hand: new[] { ArcaneIntellect, ArcaneIntellect, "CS2_025" });
            Controller p1 = g.Player1, p2 = g.Player2;
            var first = p1.HandZone.First(c => c.Card.Id == ArcaneIntellect);
            var second = p1.HandZone.Last(c => c.Card.Id == ArcaneIntellect);
            g.DeathProcessingAndAuraUpdate();
            Check(first.Cost == 3 && second.Cost == 3, "without Cloakfield, spells cost their printed cost");
            var cloak = PlayMinion(g, p1, "GDB_103");
            Check(cloak.AttackDamage == 1 && cloak.BaseHealth == 4 && cloak.CantBeTargetedBySpells, "Cloakfield is a 1/4 Elusive body");
            Check(first.Cost == 2 && second.Cost == 2, "Cloakfield reduces the cost of spells in hand by (1) while the first-spell window is open");
            // Elusive: an enemy spell cannot target Cloakfield (our own spells can't either, but enemy is the real test).
            End(g); // Player2 turn
            var enemyLock = AddHand(p2, "SC_407");
            SetMana(p2, 10);
            Check(!p2.Options().OfType<PlayCardTask>().Any(t => ReferenceEquals(t.Source, enemyLock) && t.ActionTarget?.Id == cloak.Id),
                "Elusive: enemy single-target spell cannot target Cloakfield");
            End(g); // Player1 turn
            // First spell consumes the window for the rest of the turn.
            var cast = first;
            SetMana(p1, 10);
            var play = FindPlay(g, p1, cast);
            Check(play != null && g.Process(play), "first spell is cast at its discounted cost");
            Check(p1.UsedMana == 2, "first spell paid 2 (discounted from 3)");
            Check(second.Cost == 3, "after the first spell, remaining spells cost full price this turn");
            // Next turn the first-spell window reopens.
            End(g); End(g);
            Check(second.Cost == 2, "on the next turn the first spell is discounted again");
            // When Cloakfield leaves the board, the discount disappears.
            Kill(g, cloak);
            Check(second.Cost == 3, "after Cloakfield leaves play, spells cost full price again");
        }
        // Inherited by a launched Starship: GDB_103 + GDB_101 -> launch: the Starship is Elusive and its controller's first
        // spell each turn costs (1) less (via the printed GDB_103e2 aura attached by OnInherit).
        {
            var g = NewGame(CardClass.DRUID, p1Hand: new[] { ArcaneIntellect, ArcaneIntellect });
            Controller p1 = g.Player1;
            var first = p1.HandZone.First(c => c.Card.Id == ArcaneIntellect);
            var second = p1.HandZone.Last(c => c.Card.Id == ArcaneIntellect);
            Kill(g, Place(p1, "GDB_101"));
            Kill(g, Place(p1, "GDB_103"));
            // While waiting (unlaunched), the dead Cloakfield grants nothing.
            Check(StarshipRules.IsBuilding(p1) && first.Cost == 3, "an unlaunched Starship does not yet grant the Cloakfield aura");
            SetMana(p1, 10);
            Check(Launch(g), "Cloakfield Starship launched");
            var ship = p1.BoardZone.Interactable.Single(m => StarshipRules.IsLaunchedStarship(m));
            Check(ship.AttackDamage == 3 && ship.BaseHealth == 6 && ship.CantBeTargetedBySpells, "launched Starship merges 2/2 + 1/4 into a 3/6 Elusive minion");
            Check(EnhantsOf(ship, "GDB_103e2") == 1, "the launched Starship carries one inherited Cloaked aura enchantment");
            Check(first.Cost == 2 && second.Cost == 2, "the launched Starship's inherited Cloakfield aura discounts the first spell by (1)");
            SetMana(p1, 10);
            var play = FindPlay(g, p1, first);
            Check(play != null && g.Process(play) && p1.UsedMana == 2, "first spell cast at the inherited discount");
            Check(second.Cost == 3, "the inherited first-spell discount is spent for the turn");
            End(g); End(g);
            Check(second.Cost == 2, "the inherited discount returns on the next turn");
            // Killing the launched Starship removes the inherited aura.
            Kill(g, ship);
            Check(second.Cost == 3, "killing the launched Starship removes the inherited Cloakfield discount");
        }
        // Two Cloakfield copies in one Starship stack: first spell costs (2) less.
        {
            var g = NewGame(CardClass.DRUID, p1Hand: new[] { ArcaneIntellect });
            Controller p1 = g.Player1;
            var spell = p1.HandZone.Single();
            Kill(g, Place(p1, "GDB_103"));
            Kill(g, Place(p1, "GDB_103"));
            SetMana(p1, 10);
            Check(Launch(g), "double Cloakfield Starship launched");
            Check(spell.Cost == 1, "two inherited Cloakfield copies stack to (2) off the first spell");
        }

        // GDB_107: After your opponent plays a minion, attack it.
        {
            var g = NewGame(CardClass.HUNTER, p1Hand: new[] { "GDB_107" });
            Controller p1 = g.Player1, p2 = g.Player2;
            var claw = PlayMinion(g, p1, "GDB_107");
            Check(claw.AttackDamage == 2 && claw.BaseHealth == 6, "Specimen Claw is a 2/6 Starship Piece");
            End(g); // Player2's turn
            var croc = PlayMinion(g, p2, Croc); // 2/3
            Check(croc.Health == 1 && claw.Health == 4 && claw.Zone == p1.BoardZone,
                "after the opponent played a minion, Specimen Claw attacked it: Croc 3 -> 1, Claw took 2 retaliation (6 -> 4)");
            // Opponent plays a second minion: Claw attacks again (each trigger attacks the newly played minion).
            var secondCroc = AddHand(p2, Croc);
            SetMana(p2, 10);
            var play = FindPlay(g, p2, secondCroc);
            Check(play != null && g.Process(play), "opponent plays a second Croc");
            Check(claw.Zone == p1.BoardZone && ((Minion)secondCroc).Health == 1 && claw.Health == 2, "Claw attacked the second played minion too (Croc 3 -> 1, Claw 4 -> 2)");
        }
        // Inherited by a launched Starship: GDB_107 + GDB_101 -> 4/8 Starship with the retaliate trigger.
        {
            var g = NewGame(CardClass.HUNTER);
            Controller p1 = g.Player1, p2 = g.Player2;
            Kill(g, Place(p1, "GDB_107"));
            Kill(g, Place(p1, "GDB_101"));
            SetMana(p1, 10);
            Check(Launch(g), "Specimen Claw Starship launched");
            var ship = p1.BoardZone.Interactable.Single(m => StarshipRules.IsLaunchedStarship(m));
            Check(ship.AttackDamage == 4 && ship.BaseHealth == 8 && EnhantsOf(ship, "GDB_107e") == 1,
                "launched Starship merges 2/6 + 2/2 into a 4/8 with the inherited Specimen Claw trigger");
            End(g); // Player2's turn
            var crocCard = AddHand(p2, Croc); // 2/3
            SetMana(p2, 10);
            var crocPlay = FindPlay(g, p2, crocCard);
            Check(crocPlay != null && g.Process(crocPlay), "opponent plays a River Crocolisk");
            var croc = (Minion)crocCard;
            // The merged 2/2 Dimensional Core gave the Starship Divine Shield, so the Croc's 2 retaliation pops the shield
            // and leaves the 4/8 body untouched.
            Check(croc.IsDead && ship.Zone == p1.BoardZone && ship.Health == 8 && !ship.HasDivineShield,
                "after the opponent played a minion, the launched Starship attacked and killed it; the Croc's retaliation popped Divine Shield (8 health remains)");
            // Our own minions do not trigger the retaliate attack.
            End(g); // back to Player1
            int attacksBefore = ship.NumAttacksThisTurn;
            var mine = PlayMinion(g, p1, Yeti);
            Check(mine.Zone == p1.BoardZone && mine.Health == 5 && ship.Health == 8 && ship.NumAttacksThisTurn == attacksBefore,
                "playing our own minion does not trigger the inherited Specimen Claw attack");
        }
    }

    // ------------------------------------------------------------------ SC_400 Jim Raynor hero card + SC_400p Stimpack

    private static void HeroAndRelaunch()
    {
        // Hero card with no launches this game: replaces the hero, grants 5 Armor, installs the Stimpack hero power and
        // relaunches nothing. The multi-class hero keeps the player's class (Paladin here), so the Starship token stays
        // the Battlecruiser.
        {
            var g = NewGame(CardClass.PALADIN);
            Controller p1 = g.Player1;
            Check(StarshipRules.RecordedLaunches(p1) == 0, "fixture: nothing launched yet");
            var heroCard = PlayAny(g, p1, "SC_400");
            Check(ReferenceEquals(p1.Hero, heroCard) && p1.Hero.Card.Id == "SC_400" && p1.Hero.Card.Type == CardType.HERO,
                "playing SC_400 replaces the hero with the hero card entity");
            Check(p1.UsedMana == 7 && p1.Hero.Armor == 5, "SC_400 paid 7 mana and granted 5 Armor");
            Check(p1.Hero.HeroPower != null && p1.Hero.HeroPower.Card.Id == "SC_400p" && p1.Hero.HeroPower.Cost == 2,
                "SC_400 installs the 2-mana Stimpack hero power");
            Check(p1.HeroClass == CardClass.PALADIN && StarshipRules.TokenId(p1) == Battlecruiser,
                "the multi-class Terran hero keeps the Paladin class and its Battlecruiser Starship token");
            Check(p1.BoardZone.Count == 0 && StarshipRules.LaunchCount(p1) == 0 && StarshipRules.RecordedLaunches(p1) == 0,
                "with no prior launches, the Battlecry relaunches nothing");
            // Stimpack: summon a 2/2 Taunt Marine, give friendly Terran minions +2 Attack permanently; non-Terran minions
            // and enemy Terran minions are not buffed; the freshly summoned Terran Marine is.
            var scv = Place(p1, "SC_401"); // 1/3 Terran
            var yeti = Place(p1, Yeti);     // 4/5 non-Terran
            var enemyScv = Place(g.Player2, "SC_401"); // enemy Terran
            SetMana(p1, 10);
            Check(g.Process(HeroPowerTask.Any(p1)), "Stimpack hero power accepted");
            Check(p1.UsedMana == 2, "Stimpack costs 2 mana");
            var marine = p1.BoardZone.Interactable.SingleOrDefault(m => m.Card.Id == Marine);
            Check(marine != null && marine.HasTaunt && marine.BaseHealth == 2 && marine.AttackDamage == 4,
                "Stimpack summons a 2/2 Taunt Marine and buffs it to 4/2 as a Terran minion");
            Check(scv.AttackDamage == 3 && scv.BaseHealth == 3 && EnhantsOf(scv, "SC_400e") == 1,
                "Stimpack gives the friendly Terran SCV +2 Attack permanently (1/3 -> 3/3)");
            Check(yeti.AttackDamage == 4 && yeti.BaseHealth == 5 && EnhantsOf(yeti, "SC_400e") == 0,
                "Stimpack leaves non-Terran friendly minions untouched");
            Check(enemyScv.AttackDamage == 1 && EnhantsOf(enemyScv, "SC_400e") == 0, "Stimpack does not buff enemy Terran minions");
            Check(p1.Hero.HeroPower.IsExhausted && !g.Process(HeroPowerTask.Any(p1)), "the hero power can only be used once per turn");
        }
        // Relaunch every Starship launched this game: two recorded launches (one already dead), the Battlecry rebuilds
        // both as fresh launched Starships with combined stats, merged keywords and their "when launched" triggers again;
        // relaunching is free, does not raise the launch count and does not change recorded history.
        {
            var g = NewGame(CardClass.PALADIN);
            Controller p1 = g.Player1, p2 = g.Player2;
            // Ship A: GDB_101 (2/2 Divine Shield) + GDB_105 (2/4 Rush, Windfury) = 4/6 Rush Windfury Divine Shield.
            Kill(g, Place(p1, "GDB_101"));
            Kill(g, Place(p1, "GDB_105"));
            SetMana(p1, 10);
            Check(Launch(g), "fixture: Starship A launched");
            var shipA = p1.BoardZone.Interactable.Single(m => StarshipRules.IsLaunchedStarship(m));
            Check(shipA.AttackDamage == 4 && shipA.BaseHealth == 6 && shipA.HasDivineShield && shipA.IsRush && shipA.HasWindfury,
                "fixture: ship A is a 4/6 Rush Windfury Divine Shield Starship");
            Check(StarshipRules.LaunchCount(p1) == 1 && StarshipRules.RecordedLaunches(p1) == 1, "fixture: one recorded launch");
            Kill(g, shipA);
            Check(p1.BoardZone.Count == 0 && StarshipRules.RecordedLaunches(p1) == 1, "the launched ship died; its launch stays recorded");
            // Ship B: SC_406 (3/3) + SC_409 (1/3) = 4/6 with "on launch: destroy a random enemy minion" and "deal 1 to all enemies".
            Kill(g, Place(p1, "SC_406"));
            Kill(g, Place(p1, "SC_409"));
            SetMana(p1, 10);
            Check(Launch(g), "fixture: Starship B launched");
            var shipB = p1.BoardZone.Interactable.Single(m => StarshipRules.IsLaunchedStarship(m));
            Check(shipB.AttackDamage == 4 && shipB.BaseHealth == 6 && StarshipRules.LaunchCount(p1) == 2 && StarshipRules.RecordedLaunches(p1) == 2,
                "fixture: ship B is a 4/6 and two launches are recorded");
            // Empty the enemy board and reset the enemy hero to a known 30 Health so the re-triggered Missile Pod is exact.
            var leftover = p2.BoardZone.Interactable.ToArray();
            foreach (var m in leftover) Kill(g, m);
            p2.Hero.Damage = 0;
            int heroBefore = p2.Hero.Health;
            SetMana(p1, 10);
            var heroCard = PlayAny(g, p1, "SC_400");
            Check(p1.UsedMana == 7 && EqualityComparer<Controller>.Default.Equals(p1, g.Player1), "SC_400 paid 7 mana");
            Check(ReferenceEquals(p1.Hero, heroCard) && p1.Hero.Card.Id == "SC_400" && p1.Hero.Armor == 5, "SC_400 became the hero with 5 Armor");
            var ships = p1.BoardZone.Interactable.Where(m => StarshipRules.IsLaunchedStarship(m)).ToArray();
            Check(ships.Length == 3, "SC_400 relaunched both recorded Starships: existing ship B + relaunched A + relaunched B (got " + ships.Length + ")");
            var relaunchedA = ships.Single(m => StarshipRules.Pieces(m).Select(pc => pc.Id).SequenceEqual(new[] { "GDB_101", "GDB_105" })
                && !ReferenceEquals(m, shipB));
            Check(relaunchedA.AttackDamage == 4 && relaunchedA.BaseHealth == 6 && relaunchedA.HasDivineShield && relaunchedA.IsRush &&
                relaunchedA.HasWindfury && relaunchedA.Zone == p1.BoardZone,
                "relaunched ship A is a fresh 4/6 Starship with the merged Divine Shield, Rush and Windfury keywords");
            var relaunchedBs = ships.Where(m => StarshipRules.Pieces(m).Select(pc => pc.Id).SequenceEqual(new[] { "SC_406", "SC_409" })).ToArray();
            Check(relaunchedBs.Length == 2 && relaunchedBs.All(m => m.AttackDamage == 4 && m.BaseHealth == 6 && m.Zone == p1.BoardZone),
                "relaunched ship B is a fresh 4/6 Starship next to the original ship B");
            Check(p2.Hero.Health == heroBefore - 1, "relaunched ship B re-triggered Missile Pod's launch effect: 1 damage to the enemy hero");
            Check(StarshipRules.LaunchCount(p1) == 2 && StarshipRules.RecordedLaunches(p1) == 2,
                "relaunching does not count as a new launch and does not grow the recorded history");
            Check(StarshipRules.IsLaunchedStarship(relaunchedA) && !StarshipRules.IsPermanent(relaunchedA), "relaunched ships are launched minions, not waiting Permanents");
        }
        // Board space: SC_400 relaunches in launch order until the board is full; a relaunched ship's launch-triggered
        // summons (here none) never exceed the 7-slot limit.
        {
            var g = NewGame(CardClass.PALADIN);
            Controller p1 = g.Player1;
            Kill(g, Place(p1, "GDB_101")); // ship A = 2/2
            SetMana(p1, 10);
            Check(Launch(g), "fixture: first recorded launch");
            Kill(g, Place(p1, "GDB_105")); // ship B = 2/4
            SetMana(p1, 10);
            Check(Launch(g), "fixture: second recorded launch");
            // Board now has the two launched ships (2 minions). Add 4 Yetis: 6 minions, one free slot.
            for (int i = 0; i < 4; i++) Place(p1, Yeti);
            Check(p1.BoardZone.Count == 6, "fixture: 6 minions (2 ships + 4 Yetis), one free slot");
            SetMana(p1, 10);
            PlayAny(g, p1, "SC_400");
            Check(p1.BoardZone.Count == 7, "SC_400 with one free slot relaunches only the first recorded Starship (board capped at 7)");
            Check(p1.BoardZone.Interactable.Count(m => m.AttackDamage == 2 && m.BaseHealth == 2 && StarshipRules.IsLaunchedStarship(m)) == 2,
                "only one 2/2 ship A copy was relaunched; ship B was not relaunched into a full board");
        }
        // Relaunch survives CloneExact (the recorded ledger lives in private controller tags).
        {
            var g = NewGame(CardClass.PALADIN);
            Controller p1 = g.Player1;
            Kill(g, Place(p1, "GDB_101"));
            Kill(g, Place(p1, "GDB_105"));
            SetMana(p1, 10);
            Check(Launch(g), "fixture: launch before snapshot");
            var clone = g.CloneExact();
            var cp = clone.Player1;
            Check(StarshipRules.RecordedLaunches(cp) == 1, "CloneExact keeps the recorded launch ledger");
            SetMana(cp, 10);
            var heroCard = PlayAny(clone, cp, "SC_400");
            Check(ReferenceEquals(cp.Hero, heroCard) && cp.Hero.Card.Id == "SC_400", "the cloned game plays SC_400");
            Check(cp.BoardZone.Count(m => StarshipRules.IsLaunchedStarship(m)) == 2,
                "the cloned game relaunches the recorded Starship next to the original copy");
            Check(StarshipRules.LaunchCount(cp) == 1 && StarshipRules.RecordedLaunches(cp) == 1, "the clone's relaunch did not change the launch count or history");
        }
    }
}
