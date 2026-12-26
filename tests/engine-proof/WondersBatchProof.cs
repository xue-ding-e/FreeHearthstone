using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Conditions;
using SabberStoneCore.Config;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Costs;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;

// WONDERS (set 1898) remake batch: 93 of the 94 WONDERS-set gaps in the Wild coverage baseline.
// Every registered card asserts its printed DBF identity and at least its primary effect; the suite is
// deterministic (fixed seeds, no network/client files). The remaining WONDERS tail card WON_143 and its five
// keyword listeners (Inspire, Frenzy, Spellburst, Honorable Kill, Overkill) are implemented and proved separately
// by WildEventTailBatch / EventTailBatchProof. WON_091 summons CS2_058 Strength Totem, a Legacy basic-Totem token
// missing from the pinned facts file (defined in LegacyTokenDefinitions).
internal static class WondersBatchProof
{
    private static void Check(bool condition, string message) => Core2026Proof.Check(condition, "wonders-batch: " + message);

    private static readonly (string Id, int Dbf)[] Implemented =
    {
        ("WON_010", 102500), ("WON_011", 102530), ("WON_013", 102532), ("WON_014", 102537), ("WON_015", 102538),
        ("WON_018", 102541), ("WON_022", 102545), ("WON_023", 102546), ("WON_025", 102548), ("WON_026", 102549),
        ("WON_027", 102552), ("WON_028", 102553), ("WON_029", 102554), ("WON_031", 102556), ("WON_033", 102558),
        ("WON_035", 102560), ("WON_036", 102561), ("WON_037", 102562), ("WON_038", 102563), ("WON_039", 102564),
        ("WON_040", 102567), ("WON_041", 102568), ("WON_045", 102572), ("WON_048", 102575), ("WON_051", 102578),
        ("WON_052", 102579), ("WON_053", 102580), ("WON_056", 102590), ("WON_057", 102591), ("WON_058", 102592),
        ("WON_063", 102597), ("WON_064", 102598), ("WON_065", 102600), ("WON_066", 102601), ("WON_071", 102607),
        ("WON_077", 102614), ("WON_078", 102617), ("WON_079", 102618), ("WON_082", 102624), ("WON_085", 102627),
        ("WON_090", 102632), ("WON_091", 102633), ("WON_092h", 102634), ("WON_093", 102636), ("WON_095", 102638), ("WON_096", 102639),
        ("WON_098", 102641), ("WON_099", 102642), ("WON_104", 102647), ("WON_105", 102648), ("WON_110", 102654),
        ("WON_115", 102659), ("WON_116", 102660), ("WON_117", 102661), ("WON_118", 102662), ("WON_124", 102668),
        ("WON_125", 102669), ("WON_130", 102674), ("WON_131", 102675), ("WON_135", 102680), ("WON_136", 102681),
        ("WON_137", 102682), ("WON_138", 102684), ("WON_139", 102685), ("WON_140", 102686), ("WON_142", 102688),
        ("WON_144", 102690), ("WON_146", 102692), ("WON_162", 102981), ("WON_300", 102993), ("WON_302", 103109),
        ("WON_304", 103194), ("WON_313", 103216), ("WON_314", 103217), ("WON_316", 103219), ("WON_317", 103220),
        ("WON_318", 103221), ("WON_320", 103223), ("WON_321", 103224), ("WON_322", 103225), ("WON_326", 103229),
        ("WON_331", 103234), ("WON_332", 103235), ("WON_333", 103236), ("WON_336", 103239), ("WON_337", 103240),
        ("WON_340", 105562), ("WON_341", 105563), ("WON_342", 105566), ("WON_344", 105688), ("WON_345", 105693),
        ("WON_350", 106465), ("WON_365", 106568),
    };

    internal static void Run()
    {
        RunCase(Registration, "registration and Wild admission");
        RunCase(DruidCards, "Druid cards");
        RunCase(HunterCards, "Hunter cards");
        RunCase(MageCards, "Mage cards");
        RunCase(PaladinCards, "Paladin cards");
        RunCase(PriestCards, "Priest cards");
        RunCase(RogueCards, "Rogue cards");
        RunCase(ShamanCards, "Shaman cards");
        RunCase(WarlockCards, "Warlock cards");
        RunCase(WarriorCards, "Warrior cards");
        RunCase(NeutralCards, "Neutral cards");
        RunCase(MechanicProofs, "Imposters, Corrupt, Jade Telegram, C'Thun and Overload edges");
        Console.WriteLine("PASS wonders-batch: " + Implemented.Length + " WONDERS cards registered and verified; WON_143 covered by event-tail-batch");
    }

    private static void RunCase(Action proof, string name)
    {
        try { proof(); }
        catch (Exception error) { throw new Exception("wonders-batch/" + name + ": " + error.Message, error); }
    }

    // ------------------------------------------------------------------ helpers

    private static Game NewGame(CardClass p1 = CardClass.MAGE, CardClass p2 = CardClass.MAGE,
        string[] p1Hand = null, string[] p2Hand = null, string[] p1Deck = null, string[] p2Deck = null, int seed = 37)
    {
        var config = new GameConfig
        {
            StartPlayer = 1,
            Player1HeroClass = p1,
            Player2HeroClass = p2,
            Player1Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 30).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_120"), 30).ToList(),
            Shuffle = false,
            SkipMulligan = true,
            SkipCoin = true,
            History = true,
            Logging = false,
            FormatType = FormatType.FT_WILD,
            PoolFormat = GenerationFormat.Wild,
            RandomSeed = seed,
            Player1StartingHand = new[] { "CS2_182" },
            Player2StartingHand = new[] { "CS2_120" },
        };
        var game = new Game(config);
        game.StartGame();
        // The engine always deals an opening hand, so replace both hands and decks with the test fixture.
        foreach (var player in new[] { game.Player1, game.Player2 })
        {
            foreach (var card in player.HandZone.ToArray()) player.SetasideZone.Add(player.HandZone.Remove(card));
            foreach (var card in player.DeckZone.ToArray()) player.DeckZone.Remove(card);
        }
        foreach (string id in p1Hand ?? Array.Empty<string>()) Add(game.Player1, id);
        foreach (string id in p2Hand ?? Array.Empty<string>()) Add(game.Player2, id);
        foreach (string id in p1Deck ?? Enumerable.Repeat("CS2_182", 20).ToArray()) AddDeck(game.Player1, id);
        foreach (string id in p2Deck ?? Enumerable.Repeat("CS2_120", 20).ToArray()) AddDeck(game.Player2, id);
        return game;
    }

    private static IPlayable Add(Controller player, string id)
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

    private static Minion OnBoard(Controller player, string id, int position = -1)
    {
        var minion = (Minion)Entity.FromCard(player, Cards.FromId(id), new EntityData { [GameTag.ZONE] = (int)Zone.PLAY });
        player.BoardZone.Add(minion, position);
        player.Game.DeathProcessingAndAuraUpdate();
        return minion;
    }

    private static void GiveMana(Controller player, int mana = 10)
    {
        player.BaseMana = Math.Max(player.BaseMana, mana);
        player.UsedMana = 0;
        player.TemporaryMana = 0;
    }

    private static IPlayable Play(Game game, Controller player, IPlayable card, ICharacter target = null, int chooseOne = 0)
    {
        GiveMana(player);
        var tasks = player.Options().Where(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == card.Id
            && (target == null ? t.Target == null : t.Target?.Id == target.Id)).ToArray();
        PlayerTask task;
        if (chooseOne > 0)
            task = tasks.FirstOrDefault(t => t is PlayCardTask pc && pc.ChooseOne == chooseOne);
        else
            task = tasks.FirstOrDefault(t => !(t is PlayCardTask pc) || pc.ChooseOne == 0) ?? tasks.FirstOrDefault();
        Check(task != null, "play option for " + card.Card.Id + (target != null ? " on " + target.Card.Id : "") + " choose=" + chooseOne);
        Check(game.Process(task), "play accepted for " + card.Card.Id);
        return card;
    }

    private static IPlayable Play(Game game, Controller player, string id, ICharacter target = null, int chooseOne = 0)
    {
        var card = player.HandZone.FirstOrDefault(c => c.Card.Id == id) ?? Add(player, id);
        return Play(game, player, card, target, chooseOne);
    }

    private static void EndTurn(Game game) => Check(game.Process(EndTurnTask.Any(game.CurrentPlayer)), "end turn accepted");

    private static void Kill(Game game, IPlayable minion)
    {
        minion.Destroy();
        game.DeathProcessingAndAuraUpdate();
    }

    private static IPlayable[] Offers(Game game)
    {
        var decisions = game.GetPendingDecisions();
        Check(decisions.Count == 1, "exactly one pending decision (got " + decisions.Count + ")");
        var decision = decisions[0];
        return decision.Options.Select(o => (IPlayable)game.IdEntityDic[o.OptionId]).ToArray();
    }

    private static IPlayable Choose(Game game, string cardId = null, int index = 0)
    {
        var decision = game.GetPendingDecisions().Single();
        int pick = index;
        if (cardId != null)
        {
            pick = -1;
            for (int i = 0; i < decision.Options.Count; i++)
                if (((IPlayable)game.IdEntityDic[decision.Options[i].OptionId]).Card.Id == cardId) { pick = i; break; }
        }
        Check(pick >= 0 && pick < decision.Options.Count, "choice index valid" + (cardId != null ? " for " + cardId : ""));
        var entity = (IPlayable)game.IdEntityDic[decision.Options[pick].OptionId];
        Check(game.TryAnswer(new DecisionAnswer(decision.Id, decision.ControllerId, new[] { decision.Options[pick].OptionId }), out var why),
            "choice accepted: " + why);
        return entity;
    }

    private static void HeroPower(Game game, Controller player, ICharacter target = null)
    {
        GiveMana(player);
        var task = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER
            && (target == null ? t.Target == null : t.Target?.Id == target.Id));
        Check(task != null, "hero power option for " + player.Name);
        Check(game.Process(task), "hero power accepted for " + player.Name);
    }

    private static void HeroAttack(Game game, Controller player, ICharacter target)
    {
        var task = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_ATTACK && t.Target?.Id == target.Id);
        Check(task != null, "hero attack option on " + target.Card.Id);
        Check(game.Process(task), "hero attack accepted");
    }

    private static void Damage(Game game, Controller owner, IPlayable target, int amount)
    {
        new DamageTask(amount, EntityType.TARGET).Process(game, owner, owner.Hero, target, new TaskStack());
        game.DeathProcessingAndAuraUpdate();
    }

    private static void Heal(Game game, Controller owner, ICharacter target, int amount)
    {
        new HealTask(amount, EntityType.TARGET).Process(game, owner, owner.Hero, target, new TaskStack());
        game.DeathProcessingAndAuraUpdate();
    }

    private static int Cost(IPlayable card) => card.Cost;
    private static Minion M(IPlayable card) => (Minion)card;

    // ------------------------------------------------------------------ registration

    private static void Registration()
    {
        foreach (var (id, dbf) in Implemented)
        {
            Card card = Cards.FromId(id);
            Check(card != null && card.AssetId == dbf && card.Id == id, id + " dbf " + dbf + " loaded");
            Check(card.Implemented, id + " Implemented");
            Check(card.ExcludeFromLegacyRandomPools, id + " excluded from legacy random pools");
            Check(EffectModules.ByDbfId.TryGetValue(dbf, out string module) && module == id, id + " registered effect module");
            Check(WildCatalog.IsPrinting(card) && WildCatalog.IsConstructed(id), id + " Wild printing and constructed-admitted");
            Check(!StandardSets.CollectibleIds.Contains(id) && !Cards.StandardSets.Contains(card.Set), id + " stays out of Standard");
        }
        Check(Cards.FromId("WON_143").Implemented, "WON_143 is implemented by WildEventTailBatch (proved by EventTailBatchProof)");
        Check(Implemented.Length == 93, "93 of the 94 WONDERS gaps registered");
        Card strength = Cards.FromId("CS2_058");
        Check(strength != null && strength.AssetId == 62320 && strength.Name == "Strength Totem" && strength.Type == CardType.MINION &&
            strength.Cost == 1 && strength.ATK == 0 && strength.Health == 2 && strength.IsRace(Race.TOTEM) &&
            strength.Class == CardClass.SHAMAN && strength.Collectible == false && strength.Set == (CardSet)1635,
            "CS2_058 Strength Totem legacy token definition (dbf 62320, 1-Cost 0/2 Totem)");
        Check(strength.Implemented && EffectModules.ByDbfId.TryGetValue(62320, out string strengthModule) && strengthModule == "CS2_058",
            "CS2_058 registered as an effect module");
        Check(!WildCatalog.IsPrinting(strength) && !WildCatalog.IsConstructed("CS2_058"), "CS2_058 stays an uncollectible token");
        Card strengthEnchant = Cards.FromId("CS2_058e");
        Check(strengthEnchant != null && strengthEnchant.AssetId == 62321 && strengthEnchant.Name == "Strength of Earth" &&
            strengthEnchant.Type == CardType.ENCHANTMENT && strengthEnchant.Collectible == false && strengthEnchant.Implemented,
            "CS2_058e Strength of Earth enchantment definition (dbf 62321)");
        Check(Cards.FromId("WON_091").HasOverload && Cards.FromId("WON_091").Overload == 1, "WON_091 carries Overload (1)");
        Check(Cards.BasicTotems.Count == 4 && Cards.BasicTotems.All(t => t.Id != "CS2_058"),
            "Cards.BasicTotems stays the four currently-summoned Totemic Call totems");
    }

    // ------------------------------------------------------------------ Druid

    private static void DruidCards()
    {
        // WON_010 Klaxxi Amber-Weaver: Taunt; Battlecry: if C'Thun has 10+ Attack, gain +5 Health.
        {
            var g = NewGame();
            var p = g.Player1;
            var weak = M(Play(g, p, "WON_010"));
            Check(weak.AttackDamage == 4 && weak.Health == 5 && weak.HasTaunt, "WON_010 base 4/5 Taunt");
            Check(weak.AppliedEnchantments == null || !weak.AppliedEnchantments.Any(e => e.Card.Id == "WON_010e"), "WON_010 no buff below 10 Attack");
            var g2 = NewGame();
            var q = g2.Player1;
            var cthun = (Minion)Add(q, "WON_135");
            Play(g2, q, "WON_304");
            Play(g2, q, "WON_304");
            Check(cthun.AttackDamage >= 10, "WON_304+304 raises C'Thun in hand past 10 Attack");
            var strong = M(Play(g2, q, "WON_010"));
            Check(strong.HasTaunt && strong.Health + strong.Damage == 10, "WON_010 gains +5 Health with C'Thun at 10+ Attack");
        }
        // WON_011 Malorne: Deathrattle: Go Dormant; revive after 2 friendly Beasts die.
        {
            var g = NewGame();
            var p = g.Player1;
            var malorne = OnBoard(p, "WON_011");
            Kill(g, malorne);
            var sleeping = p.BoardZone.FirstOrDefault(m => m.Card.Id == "WON_011");
            Check(sleeping != null && sleeping.IsDormant, "WON_011 goes Dormant on death");
            var beast1 = OnBoard(p, "CS2_120");
            Kill(g, beast1);
            Check(sleeping.IsDormant, "WON_011 stays Dormant after one friendly Beast dies");
            var beast2 = OnBoard(p, "CS2_120");
            Kill(g, beast2);
            Check(!sleeping.IsDormant && sleeping.Zone == p.BoardZone, "WON_011 revives after two friendly Beasts die");
        }
        // WON_013 Rat Sensei: Battlecry and Deathrattle add two 1/1 Turtles with Taunt.
        {
            var g = NewGame();
            var p = g.Player1;
            var sensei = M(Play(g, p, "WON_013"));
            Check(p.HandZone.Count(c => c.Card.Id == "WON_013t") == 2, "WON_013 Battlecry adds two Monk Turtles");
            Kill(g, sensei);
            Check(p.HandZone.Count(c => c.Card.Id == "WON_013t") == 4, "WON_013 Deathrattle adds two more Monk Turtles");
            Check(Cards.FromId("WON_013t").Implemented || Cards.FromId("WON_013t").Type == CardType.MINION, "WON_013t token exists");
        }
        // WON_014 Invigorate: Choose One - empty Mana Crystal; or draw a card.
        {
            var g2 = NewGame();
            var q = g2.Player1;
            var inv2 = Add(q, "WON_014");
            GiveMana(q, 5);
            int before2 = q.BaseMana;
            var branch = inv2.Power == null ? -1 : 1;
            var tasks = q.Options().Where(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == inv2.Id).ToArray();
            Check(tasks.Length == 2, "WON_014 offers both Choose One branches");
            var first = tasks.FirstOrDefault(t => ((PlayCardTask)t).ChooseOne == 1);
            var second = tasks.FirstOrDefault(t => ((PlayCardTask)t).ChooseOne == 2);
            Check(first != null && second != null, "WON_014 branch options 1 and 2 exist");
            Check(g2.Process(first), "WON_014 Rejuvenate accepted");
            Check(q.BaseMana == before2 + 1, "WON_014 Rejuvenate adds an empty Mana Crystal");
            var g3 = NewGame(p1Deck: new[] { "CS2_182", "CS2_120" });
            var r = g3.Player1;
            var inv3 = Add(r, "WON_014");
            GiveMana(r, 5);
            int drawn = r.NumCardsDrawnThisTurn;
            var drawOption = r.Options().First(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == inv3.Id && ((PlayCardTask)t).ChooseOne == 2);
            Check(g3.Process(drawOption), "WON_014 Enliven accepted");
            Check(r.NumCardsDrawnThisTurn == drawn + 1 && r.HandZone.Count == 1, "WON_014 Enliven draws a card (hand=" + r.HandZone.Count +
                " drawn=" + r.NumCardsDrawnThisTurn + " beforeDrawn=" + drawn + " deck=" + r.DeckZone.Count + " choice=" + r.Choice + ")");
        }
        // WON_015 Cenarion Hold: next Choose One card this turn combines both effects.
        {
            var g = NewGame(p1Deck: new[] { "CS2_182", "CS2_120" });
            var p = g.Player1;
            var hold = Play(g, p, "WON_015");
            Check(hold.Zone == p.BoardZone && hold.Card.Type == CardType.LOCATION && p.BoardZone.GetLocations().Contains((BoardObject)hold), "WON_015 is a location on the board");
            Check(LocationRules.Activate(p, hold), "WON_015 location activates");
            Check(p.ChooseBoth, "WON_015 grants CHOOSE_BOTH to the controller");
            p.BaseMana = 5; p.UsedMana = 0; p.TemporaryMana = 0;
            int beforeMana = p.BaseMana, beforeDraw = p.NumCardsDrawnThisTurn;
            var inv = Add(p, "WON_014");
            var task = p.Options().First(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == inv.Id);
            Check(g.Process(task), "WON_014 played with combined Choose One");
            Check(p.BaseMana == beforeMana + 1 && p.NumCardsDrawnThisTurn == beforeDraw + 1, "WON_015 combines both WON_014 branches");
            Check(!p.ChooseBoth, "WON_015's combined aura is consumed by the next Choose One card");
        }
        // WON_300 Virmen Sensei: give a friendly Beast +3/+3.
        {
            var g = NewGame();
            var p = g.Player1;
            var beast = OnBoard(p, "CS2_120");
            var human = OnBoard(p, "CS2_182");
            Play(g, p, "WON_300", beast);
            Check(beast.AttackDamage == 5 && beast.Health + beast.Damage == 6, "WON_300 gives the friendly Beast +3/+3");
            Check(human.AttackDamage == 4, "non-Beast untouched by WON_300");
            var g2 = NewGame();
            var q = g2.Player1;
            var onlyHuman = OnBoard(q, "CS2_182");
            var sensei = Add(q, "WON_300");
            GiveMana(q);
            Check(!q.Options().Any(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == sensei.Id && t.Target?.Id == onlyHuman.Id),
                "WON_300 cannot target a non-Beast");
        }
        // WON_302 Mire Keeper: Choose One - 2/2 Slime; or empty Mana Crystal.
        {
            var g = NewGame();
            var p = g.Player1;
            var keeper = Add(p, "WON_302");
            GiveMana(p);
            var tasks = p.Options().Where(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == keeper.Id).ToArray();
            Check(tasks.Length == 2, "WON_302 offers two Choose One branches");
            int before = p.BaseMana;
            Check(g.Process(tasks.First(t => ((PlayCardTask)t).ChooseOne == 1)), "WON_302 Slime branch accepted");
            Check(p.BoardZone.Any(m => m.Card.Id == "OG_202c" && m.AttackDamage == 2 && m.Health == 2), "WON_302 summons a 2/2 Slime");
            var g2 = NewGame();
            var q = g2.Player1;
            var keeper2 = Add(q, "WON_302");
            GiveMana(q, 5);
            int before2 = q.BaseMana;
            var branch2 = q.Options().First(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == keeper2.Id && ((PlayCardTask)t).ChooseOne == 2);
            Check(g2.Process(branch2), "WON_302 Mana Crystal branch accepted");
            Check(q.BaseMana == before2 + 1, "WON_302 gains an empty Mana Crystal");
        }
        // WON_304 Dark Arakkoa: Taunt; Battlecry: give your C'Thun +4/+4 wherever it is.
        {
            var g = NewGame();
            var p = g.Player1;
            var handCthun = (Minion)Add(p, "WON_135");
            var deckCthun = (Minion)AddDeck(p, "WON_135");
            var arakkoa = M(Play(g, p, "WON_304"));
            Check(arakkoa.HasTaunt, "WON_304 has Taunt");
            Check(handCthun.AttackDamage == 10 && handCthun.BaseHealth == 10, "WON_304 buffs C'Thun in hand +4/+4");
            Generic.Draw(p, deckCthun);
            g.DeathProcessingAndAuraUpdate();
            Check(deckCthun.Zone == p.HandZone && deckCthun.AttackDamage == 10 && deckCthun.BaseHealth == 10,
                "WON_304 buffs C'Thun in deck +4/+4 (copied when drawn)");
        }
    }

    // ------------------------------------------------------------------ Hunter

    private static void HunterCards()
    {
        // WON_018 Snipe: Secret: after the opponent plays a minion, deal 6 damage to it.
        {
            var g = NewGame(CardClass.HUNTER, CardClass.MAGE);
            var p = g.Player1; var o = g.Player2;
            Play(g, p, "WON_018");
            Check(p.SecretZone.Any(s => s.Card.Id == "WON_018"), "WON_018 placed as a Secret");
            EndTurn(g);
            var yeti = (Minion)Add(o, "CS2_182");
            Play(g, o, yeti);
            Check(yeti.IsDead || yeti.Zone == o.GraveyardZone, "WON_018 deals 6 damage to the played minion and kills a 4/5");
            Check(!p.SecretZone.Any(s => s.Card.Id == "WON_018"), "WON_018 revealed");
        }
        // WON_022 Explorer's Hat: +1/+1 and Deathrattle: Get an Explorer's Hat.
        {
            var g = NewGame(CardClass.HUNTER, CardClass.MAGE);
            var p = g.Player1;
            var croc = OnBoard(p, "CS2_120");
            Play(g, p, "WON_022", croc);
            Check(croc.AttackDamage == 3 && croc.Health + croc.Damage == 4, "WON_022 grants +1/+1");
            Kill(g, croc);
            Check(p.HandZone.Count(c => c.Card.Id == "LOE_105") == 1, "WON_022 Deathrattle returns an Explorer's Hat");
        }
        // WON_023 Lock and Load: each spell cast this turn gives a random Hunter card.
        {
            var g = NewGame(CardClass.HUNTER, CardClass.MAGE);
            var p = g.Player1;
            Play(g, p, "WON_023");
            Play(g, p, "CS2_023");
            Check(p.HandZone.Count == 3, "WON_023: Arcane Intellect draws 2 and Lock and Load adds 1 Hunter card");
            Check(p.HandZone.Any(c => c.Card.Class == CardClass.HUNTER), "WON_023 grants a Hunter card");
        }
        // WON_025 Dreadscale: at the end of your turn, deal 1 damage to all enemies.
        {
            var g = NewGame(CardClass.HUNTER, CardClass.MAGE);
            var p = g.Player1; var o = g.Player2;
            Play(g, p, "WON_025");
            var own = OnBoard(p, "CS2_120");
            var enemy = OnBoard(o, "CS2_120");
            EndTurn(g);
            Check(o.Hero.Health == 29 && enemy.Health == 2, "WON_025 deals 1 to the enemy hero and minions");
            Check(p.Hero.Health == 30 && own.Health == 3, "WON_025 does not damage friendly characters");
        }
        // WON_162 King of Beasts: Taunt; has +1 Attack for each other Beast you control.
        {
            var g = NewGame(CardClass.HUNTER, CardClass.MAGE);
            var p = g.Player1;
            var king = M(Play(g, p, "WON_162"));
            Check(king.AttackDamage == 1 && king.HasTaunt, "WON_162 base 1 Attack with Taunt");
            OnBoard(p, "CS2_120"); OnBoard(p, "CS2_120");
            g.DeathProcessingAndAuraUpdate();
            Check(king.AttackDamage == 3, "WON_162 has +1 Attack for each other friendly Beast (2)");
        }
    }

    // ------------------------------------------------------------------ Mage

    private static void MageCards()
    {
        // WON_029 Dalaran Aspirant: Spell Damage +1; Inspire: gain Spell Damage +1.
        {
            var g = NewGame(CardClass.SHAMAN, CardClass.MAGE);
            var p = g.Player1;
            var aspirant = M(Play(g, p, "WON_029"));
            Check(aspirant[GameTag.SPELLPOWER] == 1, "WON_029 starts with Spell Damage +1");
            HeroPower(g, p);
            Check(aspirant[GameTag.SPELLPOWER] == 2, "WON_029 Inspire grants Spell Damage +1");
        }
        // WON_031 Mana Wyrm: whenever you cast a spell, gain +1 Attack.
        {
            var g = NewGame(CardClass.MAGE, CardClass.MAGE);
            var p = g.Player1;
            var wyrm = M(Play(g, p, "WON_031"));
            Check(wyrm.AttackDamage == 1, "WON_031 base 1 Attack");
            Play(g, p, "CS2_029", p.Opponent.Hero);
            Check(wyrm.AttackDamage == 2, "WON_031 gains +1 Attack after a spell");
        }
        // WON_033 Soot Spewer: Spell Damage +1; Battlecry: if you control another Mech, get a random Fire spell.
        {
            var g = NewGame(CardClass.MAGE, CardClass.MAGE);
            var p = g.Player1;
            var noMech = M(Play(g, p, "WON_033"));
            Check(noMech[GameTag.SPELLPOWER] == 1 && p.HandZone.Count == 0, "WON_033 without another Mech gets no spell");
            var g2 = NewGame(CardClass.MAGE, CardClass.MAGE);
            var q = g2.Player1;
            OnBoard(q, "GVG_110t");
            Play(g2, q, "WON_033");
            Check(q.HandZone.Count == 1 && q.HandZone[0].Card.Type == CardType.SPELL && q.HandZone[0].Card[GameTag.SPELL_SCHOOL] == 2,
                "WON_033 with another Mech gets a random Fire spell");
        }
        // WON_035 Goblin Blastmage: if you control a Mech, deal 6 damage randomly split among all enemies.
        {
            var g = NewGame(CardClass.MAGE, CardClass.MAGE);
            var p = g.Player1; var o = g.Player2;
            Play(g, p, "WON_035");
            Check(o.Hero.Health == 30, "WON_035 without a Mech deals no damage");
            var g2 = NewGame(CardClass.MAGE, CardClass.MAGE);
            var q = g2.Player1;
            OnBoard(q, "GVG_110t");
            Play(g2, q, "WON_035");
            Check(q.Opponent.Hero.Health == 24, "WON_035 with a Mech deals 6 damage to the sole enemy hero");
        }
        // WON_036 Servant of Yogg-Saron: cast a random spell that costs (5) or more.
        {
            var g = NewGame(CardClass.MAGE, CardClass.MAGE);
            var p = g.Player1;
            Play(g, p, "WON_036");
            Check(g.Player1.GraveyardZone.Concat(g.Player2.GraveyardZone).Any(c => c.Card.Type == CardType.SPELL && c.Card.Cost >= 5),
                "WON_036 casts a random spell costing 5 or more");
        }
        // WON_037 Cabalist's Tome: get 3 random Mage spells.
        {
            var g = NewGame(CardClass.MAGE, CardClass.MAGE);
            var p = g.Player1;
            Play(g, p, "WON_037");
            Check(p.HandZone.Count == 3, "WON_037 adds 3 cards");
            Check(p.HandZone.All(c => c.Card.Type == CardType.SPELL && (c.Card.Class == CardClass.MAGE || c.Card[GameTag.MULTIPLE_CLASSES] != 0)),
                "WON_037 cards are Mage spells");
        }
        // WON_038 Flame Leviathan: Rush; when drawn, deal 2 damage to all characters except Mechs.
        {
            var g = NewGame(CardClass.MAGE, CardClass.MAGE, p1Deck: new[] { "WON_038", "CS2_182", "CS2_182" });
            var p = g.Player1; var o = g.Player2;
            var leviathan = p.DeckZone.First(c => c.Card.Id == "WON_038");
            var mech = OnBoard(p, "GVG_110t");
            var enemy = OnBoard(o, "CS2_120");
            Check(leviathan.Card.Rush, "WON_038 has Rush");
            Generic.Draw(p, leviathan);
            g.DeathProcessingAndAuraUpdate();
            Check(p.Hero.Health == 28 && o.Hero.Health == 28, "WON_038 draw deals 2 to both heroes");
            Check(enemy.Health == 1, "WON_038 draw deals 2 to non-Mech minions");
            Check(mech.Health == 1 && !mech.IsDead, "WON_038 draw skips Mechs");
        }
        // WON_341: deal 25 damage to a minion.
        {
            var g = NewGame(CardClass.MAGE, CardClass.MAGE);
            var p = g.Player1; var o = g.Player2;
            var yeti = OnBoard(o, "CS2_182");
            Play(g, p, "WON_341", yeti);
            Check(yeti.IsDead || yeti.Zone == o.GraveyardZone, "WON_341 deals 25 damage and kills the target minion");
        }
        // WON_344 Spellslinger: both players get a random spell; yours costs (2) less.
        {
            var g = NewGame(CardClass.MAGE, CardClass.MAGE);
            var p = g.Player1; var o = g.Player2;
            Play(g, p, "WON_344");
            Check(p.HandZone.Count == 1 && o.HandZone.Count == 1, "WON_344 gives each player one spell");
            var mine = p.HandZone[0]; var theirs = o.HandZone[0];
            Check(mine.Card.Type == CardType.SPELL && theirs.Card.Type == CardType.SPELL, "WON_344 gives spells to both players");
            Check(mine.Cost == Math.Max(0, mine.Card.Cost - 2), "WON_344's spell costs (2) less");
            Check(theirs.Cost == theirs.Card.Cost, "the opponent's spell is not discounted");
            Check(mine.AppliedEnchantments?.Any(e => e.Card.Id == "WON_344e") == true, "WON_344e discount attached");
        }
    }

    // ------------------------------------------------------------------ Paladin

    private static void PaladinCards()
    {
        // WON_045 Ivory Knight: Discover a spell; restore Health to your hero equal to its Cost.
        {
            var g = NewGame(CardClass.PALADIN, CardClass.MAGE);
            var p = g.Player1;
            p.Hero.Damage = 10;
            Play(g, p, "WON_045");
            var offers = Offers(g);
            Check(offers.Length == 3 && offers.All(o => o.Card.Type == CardType.SPELL), "WON_045 discovers among 3 spells");
            var chosen = Choose(g, index: 0);
            Check(chosen.Zone == p.HandZone, "WON_045 adds the discovered spell to hand");
            Check(p.Hero.Health == Math.Min(30, 20 + chosen.Card.Cost), "WON_045 restores Health equal to the discovered spell's Cost");
        }
        // WON_048 Lay on Hands: restore 8 Health; draw 3 cards.
        {
            var g = NewGame(CardClass.PALADIN, CardClass.MAGE);
            var p = g.Player1;
            p.Hero.Damage = 10;
            int drawnBefore = p.NumCardsDrawnThisTurn, handBefore = p.HandZone.Count;
            Play(g, p, "WON_048", p.Hero);
            Check(p.Hero.Health == 28, "WON_048 restores 8 Health");
            Check(p.NumCardsDrawnThisTurn == drawnBefore + 3 && p.HandZone.Count == handBefore + 3,
                "WON_048 draws 3 cards (drawn=" + p.NumCardsDrawnThisTurn + " before=" + drawnBefore + " hand=" + p.HandZone.Count +
                " handBefore=" + handBefore + " deck=" + p.DeckZone.Count + " ids=" + string.Join(",", p.HandZone.Select(c => c.Card.Id)) + ")");
            Check(p.UsedMana == 6, "WON_048 costs 6 mana");
            var g2 = NewGame(CardClass.PALADIN, CardClass.MAGE);
            var q = g2.Player1;
            var loh = Add(q, "WON_048");
            GiveMana(q);
            Check(!q.Options().Any(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == loh.Id && t.Target == null),
                "WON_048 requires a target");
        }
        // WON_051 Timeless Blessing: four random minions in hand get +4/+4, +3/+3, +2/+2, +1/+1.
        {
            var g = NewGame(CardClass.PALADIN, CardClass.MAGE);
            var p = g.Player1;
            for (int i = 0; i < 4; i++) Add(p, "CS2_120");
            Add(p, "WON_051");
            GiveMana(p);
            g.Process(p.Options().First(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Card.Id == "WON_051"));
            var minions = p.HandZone.OfType<Minion>().ToArray();
            Check(minions.Length == 4, "WON_051 keeps all four minions in hand");
            Check(minions.Select(m => m.AttackDamage).OrderBy(x => x).SequenceEqual(new[] { 3, 4, 5, 6 }), "WON_051 gives +4,+3,+2,+1 Attack");
            Check(minions.Select(m => m.BaseHealth).OrderBy(x => x).SequenceEqual(new[] { 4, 5, 6, 7 }), "WON_051 gives +4,+3,+2,+1 Health");
            Check(minions.All(m => m.AppliedEnchantments?.Count(e => e.Card.Id == "WON_051e") == 1), "WON_051e applied once per blessed minion");
        }
        // WON_052 Bronze Dragonknight: Taunt; Battlecry: if this has 5 or more Attack, summon a copy of this.
        {
            var g = NewGame(CardClass.PALADIN, CardClass.MAGE);
            var p = g.Player1;
            Play(g, p, "WON_052");
            Check(p.BoardZone.Count(m => m.Card.Id == "WON_052") == 1, "WON_052 with 3 Attack does not copy itself");
            var g2 = NewGame(CardClass.PALADIN, CardClass.MAGE);
            var q = g2.Player1;
            Add(q, "WON_052"); Add(q, "WON_137");
            Play(g2, q, "WON_137");
            var knight = (Minion)q.HandZone.First(c => c.Card.Id == "WON_052");
            Check(knight.AttackDamage == 8, "WON_137 buffs WON_052 to 8 Attack");
            Play(g2, q, knight);
            Check(q.BoardZone.Count(m => m.Card.Id == "WON_052" && m.AttackDamage == 8) == 2, "WON_052 at 5+ Attack summons a copy of itself");
        }
        // WON_333 A Light in the Darkness: Discover a Paladin minion; give it +2/+2.
        {
            var g = NewGame(CardClass.PALADIN, CardClass.MAGE);
            var p = g.Player1;
            Play(g, p, "WON_333");
            var offers = Offers(g);
            Check(offers.Length == 3 && offers.All(o => o.Card.Type == CardType.MINION && o.Card.Class == CardClass.PALADIN),
                "WON_333 discovers among 3 Paladin minions");
            var chosen = Choose(g, index: 1);
            Check(chosen.Zone == p.HandZone, "WON_333 adds the chosen minion to hand");
            Check(chosen is Minion m && m.AttackDamage == chosen.Card.ATK + 2 && m.BaseHealth == chosen.Card.Health + 2,
                "WON_333 gives the discovered Paladin minion +2/+2");
        }
        // WON_350 I Know a Guy: Discover a Taunt minion; give it +1/+2.
        {
            var g = NewGame(CardClass.WARRIOR, CardClass.MAGE);
            var p = g.Player1;
            Play(g, p, "WON_350");
            var offers = Offers(g);
            Check(offers.Length == 3 && offers.All(o => o is Minion mm && mm.HasTaunt), "WON_350 discovers among 3 Taunt minions");
            var chosen = Choose(g, index: 0);
            Check(chosen is Minion m && m.AttackDamage == chosen.Card.ATK + 1 && m.BaseHealth == chosen.Card.Health + 2,
                "WON_350 gives the discovered Taunt minion +1/+2");
        }
    }

    // ------------------------------------------------------------------ Priest

    private static void PriestCards()
    {
        // WON_056 Museum Curator: Discover a Deathrattle card; it costs (1) less.
        {
            var g = NewGame(CardClass.PRIEST, CardClass.MAGE);
            var p = g.Player1;
            Play(g, p, "WON_056");
            var offers = Offers(g);
            Check(offers.Length == 3 && offers.All(o => o.HasDeathrattle), "WON_056 discovers among 3 Deathrattle cards");
            var chosen = Choose(g, index: 0);
            Check(chosen.Zone == p.HandZone, "WON_056 adds the chosen card to hand");
            Check(chosen.Cost == Math.Max(0, chosen.Card.Cost - 1) && chosen.AppliedEnchantments?.Any(e => e.Card.Id == "WON_056e") == true,
                "WON_056 makes the chosen Deathrattle card cost (1) less");
        }
        // WON_057 Onyx Bishop: summon a random friendly minion that died this game.
        {
            var g = NewGame(CardClass.PRIEST, CardClass.MAGE);
            var p = g.Player1;
            var croc = OnBoard(p, "CS2_120");
            Kill(g, croc);
            Play(g, p, "WON_057");
            Check(p.BoardZone.Count == 2 && p.BoardZone.Any(m => m.Card.Id == "CS2_120"), "WON_057 summons the friendly minion that died");
        }
        // WON_058 Spawn of Shadows: Battlecry and Inspire: deal 4 damage to each hero.
        {
            var g = NewGame(CardClass.SHAMAN, CardClass.MAGE);
            var p = g.Player1; var o = g.Player2;
            Play(g, p, "WON_058");
            Check(p.Hero.Health == 26 && o.Hero.Health == 26, "WON_058 Battlecry deals 4 to each hero");
            HeroPower(g, p);
            Check(p.Hero.Health == 22 && o.Hero.Health == 22, "WON_058 Inspire deals 4 to each hero");
        }
        // WON_063 Confessor Paletress: Battlecry and Inspire: summon a random Legendary minion.
        {
            var g = NewGame(CardClass.SHAMAN, CardClass.MAGE);
            var p = g.Player1;
            Play(g, p, "WON_063");
            Check(p.BoardZone.Count(m => m.Card.Rarity == Rarity.LEGENDARY) == 2, "WON_063 Battlecry summons a Legendary minion");
            HeroPower(g, p);
            Check(p.BoardZone.Count(m => m.Card.Rarity == Rarity.LEGENDARY) == 3, "WON_063 Inspire summons another Legendary minion");
        }
        // WON_064 Shadow Word: Forbid: Tradeable; destroy a 4-Attack minion; Corrupt: destroy ALL 4-Attack minions.
        {
            var g = NewGame(CardClass.PRIEST, CardClass.MAGE);
            var p = g.Player1; var o = g.Player2;
            var yeti = OnBoard(o, "CS2_182");
            var croc = OnBoard(o, "CS2_120");
            var forbid = Add(p, "WON_064");
            GiveMana(p);
            var tasks = p.Options().Where(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == forbid.Id).ToArray();
            Check(tasks.Any(t => t.Target?.Id == yeti.Id), "WON_064 can target a 4-Attack minion (options=" + tasks.Length +
                " targets=" + string.Join(",", tasks.Select(t => t.Target?.Card.Id ?? "null")) + " forbids=" +
                string.Join("|", forbid.Card.PlayRequirements.Select(kv => kv.Key + "=" + kv.Value)) + " yetiAtk=" + yeti.AttackDamage + ")");
            Check(!tasks.Any(t => t.Target?.Id == croc.Id), "WON_064 cannot target a 2-Attack minion");
            Play(g, p, forbid, yeti);
            Check(yeti.IsDead || yeti.Zone == o.GraveyardZone, "WON_064 destroys the 4-Attack target");
            var g2 = NewGame(CardClass.PRIEST, CardClass.MAGE);
            var q = g2.Player1; var r = g2.Player2;
            var ownYeti = OnBoard(q, "CS2_182");
            var enemyYeti = OnBoard(r, "CS2_182");
            var small = OnBoard(r, "CS2_120");
            var corruptMe = (Playable)Add(q, "WON_064");
            Play(g2, q, "CS2_023");
            Check(corruptMe.Card.Id == "WON_064ts", "WON_064 Corrupts after a higher-Cost card is played");
            Play(g2, q, corruptMe);
            Check((ownYeti.IsDead || ownYeti.Zone == q.GraveyardZone) && (enemyYeti.IsDead || enemyYeti.Zone == r.GraveyardZone),
                "WON_064ts destroys ALL 4-Attack minions");
            Check(!small.IsDead && small.Health == 3, "WON_064ts leaves non-4-Attack minions alone");
        }
        // WON_065 Ship's Chirurgeon: after you summon a minion, give it +1 Health.
        {
            var g = NewGame(CardClass.PRIEST, CardClass.MAGE);
            var p = g.Player1;
            Play(g, p, "WON_065");
            var croc = Core2026Proof.Summon(p, "CS2_120");
            Check(croc.BaseHealth == 4 && croc.Health == 4, "WON_065 gives a newly summoned minion +1 Health");
            Check(p.BoardZone.First(m => m.Card.Id == "WON_065").BaseHealth == 2, "WON_065 does not buff itself");
        }
        // WON_066 Murozond, Thief of Time: if deck has no duplicates, Discover a Dragon; deal its Cost to all other minions.
        {
            var g = NewGame(CardClass.PRIEST, CardClass.MAGE, p1Deck: new[] { "CS2_121", "CS2_125", "CS2_127" });
            var p = g.Player1; var o = g.Player2;
            var own = OnBoard(p, "CS2_120");
            var enemy = OnBoard(o, "CS2_120");
            Play(g, p, "WON_066");
            var offers = Offers(g);
            Check(offers.Length == 3 && offers.All(x => x.Card.IsRace(Race.DRAGON)), "WON_066 discovers among 3 Dragons");
            int cost = offers[0].Card.Cost;
            Choose(g, index: 0);
            Check(own.IsDead ? cost >= 3 : own.Health == 3 - cost, "WON_066 damages other friendly minions by the Dragon's Cost");
            Check(enemy.IsDead ? cost >= 3 : enemy.Health == 3 - cost, "WON_066 damages other enemy minions by the Dragon's Cost");
            Check(p.BoardZone.Any(m => m.Card.Id == "WON_066" && m.Damage == 0), "WON_066 does not damage itself");
            var g2 = NewGame(CardClass.PRIEST, CardClass.MAGE, p1Deck: new[] { "CS2_120", "CS2_120", "CS2_182" });
            var q = g2.Player1;
            var target = OnBoard(q, "CS2_120");
            Play(g2, q, "WON_066");
            Check(q.Choice == null, "WON_066 does nothing with duplicates in the deck");
            Check(target.Health == 3, "WON_066 duplicate deck deals no damage");
        }
        // WON_314 Shrinkmeister: give a minion -3 Attack this turn.
        {
            var g = NewGame(CardClass.PRIEST, CardClass.MAGE);
            var p = g.Player1;
            var yeti = OnBoard(p, "CS2_182");
            Play(g, p, "WON_314", yeti);
            Check(yeti.AttackDamage == 1, "WON_314 gives -3 Attack this turn");
            EndTurn(g);
            Check(yeti.AttackDamage == 4, "WON_314 Attack reduction expires at end of turn");
        }
        // WON_342 Convert: put a copy of an enemy minion into your hand; it costs (1).
        {
            var g = NewGame(CardClass.PRIEST, CardClass.MAGE);
            var p = g.Player1; var o = g.Player2;
            var yeti = OnBoard(o, "CS2_182");
            var friendly = OnBoard(p, "CS2_120");
            var convert = Add(p, "WON_342");
            GiveMana(p);
            var tasks = p.Options().Where(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == convert.Id).ToArray();
            Check(tasks.Any(t => t.Target?.Id == yeti.Id), "WON_342 can target an enemy minion");
            Check(!tasks.Any(t => t.Target?.Id == friendly.Id), "WON_342 cannot target a friendly minion");
            Play(g, p, convert, yeti);
            var copy = p.HandZone.OfType<Minion>().Single(m => m.Card.Id == "CS2_182");
            Check(copy.Cost == 1, "WON_342 copy costs (1)");
            Check(yeti.Zone == o.BoardZone && yeti.Damage == 0, "WON_342 leaves the enemy minion on the board");
        }
    }

    // ------------------------------------------------------------------ Rogue

    private static void RogueCards()
    {
        // WON_071 Burgle: get 3 random cards from the opponent's class.
        {
            var g = NewGame(CardClass.ROGUE, CardClass.PALADIN);
            var p = g.Player1;
            Play(g, p, "WON_071");
            Check(p.HandZone.Count == 3, "WON_071 adds 3 cards");
            Check(p.HandZone.All(c => c.Card.Class == CardClass.PALADIN || c.Card.Class == CardClass.NEUTRAL || c.Card[GameTag.MULTIPLE_CLASSES] != 0),
                "WON_071 cards come from the opponent's class");
        }
        // WON_316 Shado-Pan Rider: Combo: gain +4 Attack.
        {
            var g = NewGame(CardClass.ROGUE, CardClass.MAGE);
            var p = g.Player1;
            var rider = M(Play(g, p, "WON_316"));
            Check(rider.AttackDamage == 3, "WON_316 without Combo keeps 3 Attack");
            var g2 = NewGame(CardClass.ROGUE, CardClass.MAGE);
            var q = g2.Player1;
            Play(g2, q, "CS2_023");
            var comboRider = M(Play(g2, q, "WON_316"));
            Check(comboRider.AttackDamage == 7, "WON_316 Combo gains +4 Attack");
        }
        // WON_317 Undercity Huckster: Deathrattle: get a random card from the opponent's class.
        {
            var g = NewGame(CardClass.ROGUE, CardClass.PALADIN);
            var p = g.Player1;
            var huckster = M(Play(g, p, "WON_317"));
            Kill(g, huckster);
            Check(p.HandZone.Count == 1 && (p.HandZone[0].Card.Class == CardClass.PALADIN || p.HandZone[0].Card.Class == CardClass.NEUTRAL
                || p.HandZone[0].Card[GameTag.MULTIPLE_CLASSES] != 0), "WON_317 Deathrattle gives an opponent-class card");
        }
        // WON_318 Poisoned Blade: your Hero Power gives this +1 Attack instead of replacing it.
        {
            var g = NewGame(CardClass.ROGUE, CardClass.MAGE);
            var p = g.Player1;
            Play(g, p, "WON_318");
            Check(p.Hero.Weapon != null && p.Hero.Weapon.Card.Id == "WON_318" && p.Hero.Weapon.AttackDamage == 1,
                "WON_318 equips a 1-Attack weapon");
            HeroPower(g, p);
            Check(p.Hero.Weapon != null && p.Hero.Weapon.Card.Id == "WON_318", "WON_318 hero power does not replace the weapon");
            Check(p.Hero.Weapon.AttackDamage == 2 && p.Hero.Weapon.Durability == 3, "WON_318 hero power gives it +1 Attack");
        }
        // WON_326 Brass Knuckles: after your hero attacks, give a random minion in your hand +1/+1.
        {
            var g = NewGame(CardClass.WARRIOR, CardClass.MAGE);
            var p = g.Player1; var o = g.Player2;
            Play(g, p, "WON_326");
            var handMinion = (Minion)Add(p, "CS2_120");
            HeroAttack(g, p, o.Hero);
            Check(p.Hero.Weapon != null && p.Hero.Weapon.Card.Id == "WON_326", "WON_326 is an equipped weapon");
            Check(o.Hero.Health == 28, "WON_326 hero attack deals weapon damage");
            Check(handMinion.AttackDamage == 3 && handMinion.BaseHealth == 4, "WON_326 buffs a random minion in hand +1/+1");
        }
        // WON_340 Tomb Pillager: Deathrattle: get a Coin.
        {
            var g = NewGame(CardClass.ROGUE, CardClass.MAGE);
            var p = g.Player1;
            var pillager = M(Play(g, p, "WON_340"));
            Kill(g, pillager);
            Check(p.HandZone.Count(c => c.Card.Id == "GAME_005") == 1, "WON_340 Deathrattle adds The Coin");
        }
    }

    // ------------------------------------------------------------------ Shaman

    private static void ShamanCards()
    {
        // WON_082 Jade Lightning: deal 3 damage; summon a Jade Golem.
        {
            var g = NewGame(CardClass.SHAMAN, CardClass.MAGE);
            var p = g.Player1; var o = g.Player2;
            Play(g, p, "WON_082", o.Hero);
            Check(o.Hero.Health == 27, "WON_082 deals 3 damage");
            Check(p.BoardZone.Any(m => m.Card.Id == "CFM_712_t01" && m.AttackDamage == 1 && m.Health == 1) && p.JadeGolem == 1,
                "WON_082 summons a 1/1 Jade Golem");
            var second = Add(p, "WON_082");
            Play(g, p, second, o.Hero);
            Check(o.Hero.Health == 24, "WON_082 second cast deals 3 damage");
            Check(p.BoardZone.Any(m => m.Card.Id == "CFM_712_t02" && m.AttackDamage == 2 && m.Health == 2) && p.JadeGolem == 2,
                "WON_082 second cast summons a 2/2 Jade Golem");
        }
        // WON_085 Thunder Bluff Valiant: Battlecry and Inspire: give your Totems +2 Attack.
        {
            var g = NewGame(CardClass.SHAMAN, CardClass.MAGE);
            var p = g.Player1;
            var totem = OnBoard(p, "CS2_050");
            var human = OnBoard(p, "CS2_182");
            Play(g, p, "WON_085");
            Check(totem.AttackDamage == 3, "WON_085 Battlecry gives friendly Totems +2 Attack");
            Check(human.AttackDamage == 4, "WON_085 leaves non-Totems alone");
            HeroPower(g, p);
            Check(totem.AttackDamage == 5, "WON_085 Inspire gives friendly Totems +2 Attack again");
        }
        // WON_090 Pebbly Page: draw an Overload card; you can't be Overloaded this turn.
        {
            var g = NewGame(CardClass.SHAMAN, CardClass.MAGE, p1Deck: new[] { "EX1_248", "CS2_182", "CS2_182" });
            var p = g.Player1;
            Play(g, p, "WON_090");
            Check(p.HandZone.Any(c => c.Card.Id == "EX1_248"), "WON_090 draws an Overload card");
            Play(g, p, "EX1_248");
            Check(p.OverloadOwed == 0, "WON_090 prevents Overload this turn");
            EndTurn(g); EndTurn(g);
            Check(p.OverloadLocked == 0, "WON_090: no Overload is locked next turn");
            var g2 = NewGame(CardClass.SHAMAN, CardClass.MAGE);
            var q = g2.Player1;
            Play(g2, q, "EX1_248");
            int overload = Cards.FromId("EX1_248").Overload;
            Check(overload > 0 && q.OverloadOwed == overload, "control: Feral Spirit overloads");
            EndTurn(g2); EndTurn(g2);
            Check(q.OverloadLocked == overload, "control: overloaded crystals are locked next turn");
        }
        // WON_091 Totally Totems: Overload (1); summon all five Totems that have ever been in Totemic Call's pool.
        {
            var g = NewGame(CardClass.SHAMAN, CardClass.MAGE);
            var p = g.Player1;
            Play(g, p, "WON_091");
            Check(p.OverloadOwed == 1, "WON_091 overloads for (1)");
            var totems = p.BoardZone.Select(m => m.Card.Id).OrderBy(x => x).ToArray();
            Check(totems.SequenceEqual(new[] { "CS2_050", "CS2_051", "CS2_052", "CS2_058", "NEW1_009" }.OrderBy(x => x)),
                "WON_091 summons all five basic Totems (Healing, Searing, Stoneclaw, Strength, Wrath of Air)");
            var healing = p.BoardZone.Single(m => m.Card.Id == "NEW1_009");
            var searing = p.BoardZone.Single(m => m.Card.Id == "CS2_050");
            var stoneclaw = p.BoardZone.Single(m => m.Card.Id == "CS2_051");
            var strength = p.BoardZone.Single(m => m.Card.Id == "CS2_058");
            var wrath = p.BoardZone.Single(m => m.Card.Id == "CS2_052");
            Check(searing.AttackDamage == 1 && searing.Health == 1 && stoneclaw.HasTaunt && stoneclaw.Health == 2 &&
                strength.AttackDamage == 0 && strength.Health == 2 && strength.IsRace(Race.TOTEM) &&
                wrath.Health == 2 && wrath[GameTag.SPELLPOWER] == 1 && healing.Health == 2,
                "WON_091 summoned totems have their printed stats and keywords");
            EndTurn(g); EndTurn(g);
            Check(p.OverloadLocked == 1, "WON_091 locks one Mana Crystal next turn");
            var g2 = NewGame(CardClass.SHAMAN, CardClass.MAGE);
            var q = g2.Player1;
            for (int i = 0; i < 4; i++) OnBoard(q, "CS2_182");
            Play(g2, q, "WON_091");
            Check(q.BoardZone.Count == 7 && q.BoardZone.Count(m => m.Card.Id != "CS2_182") == 3,
                "WON_091 caps at the three free board slots");
        }
        // CS2_058 Strength Totem: at the end of your turn, give another friendly minion +1 Attack.
        {
            var g = NewGame(CardClass.SHAMAN, CardClass.MAGE);
            var p = g.Player1;
            Add(p, "CS2_058");
            var lone = M(Play(g, p, "CS2_058"));
            Check(lone.AttackDamage == 0 && lone.Health == 2 && lone.IsRace(Race.TOTEM), "CS2_058 is a 0/2 Totem");
            EndTurn(g);
            Check(lone.AttackDamage == 0 && lone.Health == 2, "Strength Totem has no buff target when alone");
            var g2 = NewGame(CardClass.SHAMAN, CardClass.MAGE);
            var q = g2.Player1;
            var croc = OnBoard(q, "CS2_120");
            Add(q, "CS2_058");
            var totem = M(Play(g2, q, "CS2_058"));
            EndTurn(g2);
            Check(croc.AttackDamage == 3 && croc.AppliedEnchantments?.Any(e => e.Card.Id == "CS2_058e") == true,
                "Strength Totem gives another friendly minion +1 Attack at end of turn");
            Check(totem.AttackDamage == 0 && totem.Health == 2, "Strength Totem itself is not buffed");
            EndTurn(g2); EndTurn(g2);
            Check(croc.AttackDamage == 4 && croc.AppliedEnchantments.Count(e => e.Card.Id == "CS2_058e") == 2,
                "Strength Totem triggers again at the end of each of your turns");
        }
        // WON_092h Al'Akir, the Winds of Time: Hero card; Battlecry draws one Charge, Divine Shield, Taunt and Windfury minion.
        {
            var g = NewGame(CardClass.SHAMAN, CardClass.MAGE, p1Deck: new[] { "CS2_124", "EX1_008", "CS2_127", "EX1_033" });
            var p = g.Player1;
            Play(g, p, "WON_092h");
            Check(p.Hero.Card.Id == "WON_092h" && p.Hero.HeroPower.Card.Id == "WON_092p", "WON_092h replaces the hero and grants WON_092p");
            Check(p.Hero.Armor == 8, "WON_092h grants 8 Armor");
            var drawn = p.HandZone.Select(c => c.Card.Id).OrderBy(x => x).ToArray();
            Check(drawn.SequenceEqual(new[] { "CS2_124", "CS2_127", "EX1_008", "EX1_033" }), "WON_092h draws one Charge, Divine Shield, Taunt and Windfury minion");
            HeroPower(g, p);
            Check(p.Hero[GameTag.DIVINE_SHIELD] == 1, "WON_092p gives the hero Divine Shield");
            Check(p.Hero.AttackDamage == 2 && p.Hero[GameTag.WINDFURY] == 1, "WON_092p gives +2 Attack and Windfury this turn");
            EndTurn(g);
            Check(p.Hero.AttackDamage == 0 && p.Hero[GameTag.WINDFURY] == 0, "WON_092p Attack and Windfury expire at end of turn");
            Check(p.Hero[GameTag.DIVINE_SHIELD] == 1, "WON_092p Divine Shield persists");
        }
        // WON_320 Healing Wave: restore 8; reveal a minion in each deck; if yours costs more restore 16 instead.
        {
            var g = NewGame(CardClass.SHAMAN, CardClass.MAGE, p1Deck: new[] { "CS2_182", "CS2_182", "CS2_182" }, p2Deck: new[] { "CS2_121", "CS2_121", "CS2_121" });
            var p = g.Player1;
            p.Hero.Damage = 20;
            Play(g, p, "WON_320", p.Hero);
            Check(p.Hero.Health == 26, "WON_320 restores 16 when your revealed minion costs more");
            var g2 = NewGame(CardClass.SHAMAN, CardClass.MAGE, p1Deck: new[] { "CS2_121", "CS2_121", "CS2_121" }, p2Deck: new[] { "CS2_182", "CS2_182", "CS2_182" });
            var q = g2.Player1;
            q.Hero.Damage = 20;
            Play(g2, q, "WON_320", q.Hero);
            Check(q.Hero.Health == 18, "WON_320 restores 8 when your revealed minion costs less");
        }
        // WON_321 Charged Hammer: Deathrattle: your Hero Power becomes 'Deal 2 damage.'
        {
            var g = NewGame(CardClass.SHAMAN, CardClass.MAGE);
            var p = g.Player1; var o = g.Player2;
            Play(g, p, "WON_321");
            var hammer = p.Hero.Weapon;
            Check(hammer != null && hammer.Card.Id == "WON_321", "WON_321 equips Charged Hammer");
            hammer.Destroy();
            g.DeathProcessingAndAuraUpdate();
            Check(p.Hero.HeroPower.Card.Id == "AT_050t", "WON_321 Deathrattle replaces the Hero Power with Lightning Jolt");
            HeroPower(g, p, o.Hero);
            Check(o.Hero.Health == 28, "WON_321's new Hero Power deals 2 damage");
        }
        // WON_336 Hallazeal the Ascended: Spell Damage +1; your spells have Lifesteal.
        {
            var g = NewGame(CardClass.SHAMAN, CardClass.MAGE);
            var p = g.Player1; var o = g.Player2;
            var hallazeal = M(Play(g, p, "WON_336"));
            int sp = hallazeal[GameTag.SPELLPOWER];
            p.Hero.Damage = 10;
            Play(g, p, "CS2_029", o.Hero);
            Check(o.Hero.Health == 30 - 6 - sp, "WON_336 Fireball deals 6 + Spell Damage");
            Check(p.Hero.Health == 20 + 6 + sp, "WON_336 spells heal your hero for the damage dealt");
        }
    }

    // ------------------------------------------------------------------ Warlock

    private static void WarlockCards()
    {
        // WON_093 Demonfuse: give a Demon +3/+3 (no opponent Mana Crystal, unlike the old Demonfuse).
        {
            var g = NewGame(CardClass.WARLOCK, CardClass.MAGE);
            var p = g.Player1; var o = g.Player2;
            var demon = OnBoard(o, "CS2_065");
            var croc = OnBoard(o, "CS2_120");
            int oppMana = o.BaseMana;
            var fuse = Add(p, "WON_093");
            GiveMana(p);
            var tasks = p.Options().Where(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == fuse.Id).ToArray();
            Check(tasks.Any(t => t.Target?.Id == demon.Id), "WON_093 can target a Demon");
            Check(!tasks.Any(t => t.Target?.Id == croc.Id), "WON_093 cannot target a non-Demon");
            Play(g, p, fuse, demon);
            Check(demon.AttackDamage == 4 && demon.BaseHealth == 6, "WON_093 gives a Demon +3/+3");
            Check(o.BaseMana == oppMana, "WON_093 does not give the opponent a Mana Crystal");
        }
        // WON_095 Darkbomb: deal 3 damage to a character; if it dies, draw a Shadow spell.
        {
            var g = NewGame(CardClass.WARLOCK, CardClass.MAGE, p1Deck: new[] { "CS2_234", "CS2_182", "CS2_120" });
            var p = g.Player1; var o = g.Player2;
            var croc = OnBoard(o, "CS2_120");
            Play(g, p, "WON_095", croc);
            Check(croc.IsDead || croc.Zone == o.GraveyardZone, "WON_095 deals 3 damage and kills a 3-Health minion");
            Check(p.HandZone.Any(c => c.Card.Id == "CS2_234"), "WON_095 draws a Shadow spell when the target dies");
            var g2 = NewGame(CardClass.WARLOCK, CardClass.MAGE, p1Deck: new[] { "CS2_234", "CS2_182", "CS2_120" });
            var q = g2.Player1; var r = g2.Player2;
            var yeti = OnBoard(r, "CS2_182");
            Play(g2, q, "WON_095", yeti);
            Check(yeti.Health == 2 && q.HandZone.Count == 0, "WON_095 does not draw when the target survives");
            Play(g2, q, "WON_095", r.Hero);
            Check(r.Hero.Health == 27 && q.HandZone.Count == 0, "WON_095 can target a hero and draws nothing when it does not die");
        }
        // WON_096 Dark Peddler: Discover a 1-Cost card.
        {
            var g = NewGame(CardClass.WARLOCK, CardClass.MAGE);
            var p = g.Player1;
            var peddler = M(Play(g, p, "WON_096"));
            Check(peddler.AttackDamage == 2 && peddler.Health == 3, "WON_096 is a 2/3");
            var offers = Offers(g);
            Check(offers.Length == 3 && offers.All(o => o.Card.Cost == 1), "WON_096 discovers among 3 one-Cost cards");
            var chosen = Choose(g, index: 1);
            Check(chosen.Zone == p.HandZone, "WON_096 adds the chosen one-Cost card to hand");
        }
        // WON_098 Silverware Golem: if you discard this minion, summon it.
        {
            var g = NewGame(CardClass.WARLOCK, CardClass.MAGE);
            var p = g.Player1;
            var golem = Add(p, "WON_098");
            Generic.DiscardBlock(p, golem);
            g.DeathProcessingAndAuraUpdate();
            Check(p.HandZone.Count == 0 && p.BoardZone.Any(m => m.Card.Id == "WON_098" && m.AttackDamage == 3 && m.Health == 4),
                "WON_098 is summoned when discarded");
        }
        // WON_099 Tiny Knight of Evil: whenever you discard a card, gain +2/+1.
        {
            var g = NewGame(CardClass.WARLOCK, CardClass.MAGE);
            var p = g.Player1;
            var knight = M(Play(g, p, "WON_099"));
            var other = Add(p, "CS2_120");
            Generic.DiscardBlock(p, other);
            g.DeathProcessingAndAuraUpdate();
            Check(knight.AttackDamage == 5 && knight.BaseHealth == 3, "WON_099 gains +2/+1 when a card is discarded");
        }
        // WON_104 Witch of the Arch-Thief.
        {
            var g = NewGame(CardClass.WARLOCK, CardClass.MAGE);
            var p = g.Player1; var o = g.Player2;
            OnBoard(o, "CS2_120"); OnBoard(o, "CS2_120"); OnBoard(o, "CS2_120");
            Play(g, p, "WON_104");
            var walkers = p.BoardZone.Where(m => m.Card.Id == "CS2_065").ToArray();
            Check(walkers.Length == 2 && walkers.All(m => m.AttackDamage == 1 && m.Health == 3 && m.HasTaunt),
                "WON_104 summons 1/3 Voidwalkers with Taunt and repeats while the opponent has more minions (2 vs 3)");
            var g2 = NewGame(CardClass.WARLOCK, CardClass.MAGE);
            var q = g2.Player1;
            Play(g2, q, "WON_104");
            Check(q.BoardZone.Count(m => m.Card.Id == "CS2_065") == 1, "WON_104 stops after one Voidwalker when the opponent has no minions");
        }
        // WON_105 Cho'gall: return all cards you discarded this game to your hand; they cost Health instead of Mana.
        {
            var g = NewGame(CardClass.WARLOCK, CardClass.MAGE);
            var p = g.Player1;
            var first = Add(p, "CS2_120");
            var second = Add(p, "CS2_121");
            Add(p, "WON_105");
            Generic.DiscardBlock(p, first);
            Generic.DiscardBlock(p, second);
            Play(g, p, "WON_105");
            Check(p.HandZone.Contains(first) && p.HandZone.Contains(second), "WON_105 returns all discarded cards to hand");
            Check(CostRules.PaymentKind((Playable)first) == CostPaymentKind.Health && CostRules.PaymentKind((Playable)second) == CostPaymentKind.Health,
                "WON_105 returned cards cost Health instead of Mana");
            Check(first.AppliedEnchantments?.Any(e => e.Card.Id == "WON_105e") == true, "WON_105e attached to returned cards");
            GiveMana(p);
            p.UsedMana = 0;
            int healthBefore = p.Hero.Health;
            var playFirst = p.Options().First(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == first.Id && t.Target == null);
            Check(g.Process(playFirst), "WON_105 returned card is playable");
            Check(p.UsedMana == 0 && p.Hero.Health == healthBefore - 2, "WON_105 returned card pays 2 Health instead of 2 Mana");
        }
        // WON_110 Stolen Goods: draw a Taunt minion; give it +2/+2.
        {
            var g = NewGame(CardClass.WARRIOR, CardClass.MAGE, p1Deck: new[] { "CS2_121", "CS2_182" });
            var p = g.Player1;
            Play(g, p, "WON_110");
            var drawn = p.HandZone.OfType<Minion>().Single();
            Check(drawn.Card.Id == "CS2_121" && drawn.AttackDamage == 4 && drawn.BaseHealth == 4,
                "WON_110 draws the Taunt minion and gives it +2/+2");
            Check(p.DeckZone.Any(c => c.Card.Id == "CS2_182") && p.DeckZone.Count == 1, "WON_110 leaves the non-Taunt card in the deck");
        }
        // WON_322 Usher of Souls: whenever a minion dies, give your C'Thun +1/+1.
        {
            var g = NewGame(CardClass.WARLOCK, CardClass.MAGE);
            var p = g.Player1; var o = g.Player2;
            var cthun = (Minion)Add(p, "WON_135");
            Play(g, p, "WON_322");
            var friendly = OnBoard(p, "CS2_120");
            var enemy = OnBoard(o, "CS2_120");
            Kill(g, friendly);
            Check(cthun.AttackDamage == 7 && cthun.BaseHealth == 7, "WON_322 buffs C'Thun when a friendly minion dies");
            Kill(g, enemy);
            Check(cthun.AttackDamage == 8 && cthun.BaseHealth == 8, "WON_322 buffs C'Thun when any minion dies");
        }
    }

    // ------------------------------------------------------------------ Warrior

    private static void WarriorCards()
    {
        // WON_115 Blast from the Past.
        {
            var g = NewGame(CardClass.WARRIOR, CardClass.MAGE);
            var p = g.Player1; var o = g.Player2;
            int deckBefore = o.DeckZone.Count;
            Play(g, p, "WON_115");
            Check(p.HandZone.Count == 2 && p.HandZone.All(c => c.Card.Id.StartsWith("PART_")),
                "WON_115 adds 2 Spare Parts to hand");
            Check(p.BoardZone.Count(m => m.Card.Id == "GVG_110t") == 2, "WON_115 summons two 1/1 Boom Bots");
            Check(o.DeckZone.Count == deckBefore + 1 && o.DeckZone.Any(c => c.Card.Id == "BOT_511t"),
                "WON_115 shuffles a Bomb into the opponent's deck");
        }
        // WON_116 Ivory Rook: Discover a Taunt minion; gain Armor equal to its Cost.
        {
            var g = NewGame(CardClass.WARRIOR, CardClass.MAGE);
            var p = g.Player1;
            Play(g, p, "WON_116");
            var offers = Offers(g);
            Check(offers.Length == 3 && offers.All(o => o is Minion mm && mm.HasTaunt), "WON_116 discovers among 3 Taunt minions");
            int cost = offers[0].Card.Cost;
            var chosen = Choose(g, index: 0);
            Check(chosen.Zone == p.HandZone, "WON_116 adds the discovered Taunt minion to hand");
            Check(p.Hero.Armor == cost, "WON_116 gains Armor equal to the discovered minion's Cost");
        }
        // WON_117 Hobart Grapplehammer: if you have a weapon equipped, give all minions in hand and deck +2/+2.
        {
            var g = NewGame(CardClass.WARRIOR, CardClass.MAGE);
            var p = g.Player1;
            var handMinion = (Minion)Add(p, "CS2_120");
            Play(g, p, "WON_117");
            Check(handMinion.AttackDamage == 2, "WON_117 without a weapon gives no buff");
            var g2 = NewGame(CardClass.WARRIOR, CardClass.MAGE, p1Deck: new[] { "CS2_182", "CS2_029", "CS2_120", "CS2_121" });
            var q = g2.Player1;
            var hand = (Minion)Add(q, "CS2_120");
            Add(q, "WON_117");
            Add(q, "CS2_106");
            var deckMinion = (Minion)q.DeckZone.First(c => c.Card.Id == "CS2_182");
            var deckSpell = q.DeckZone.First(c => c.Card.Id == "CS2_029");
            Play(g2, q, "CS2_106");
            Play(g2, q, "WON_117");
            Check(hand.AttackDamage == 4 && hand.BaseHealth == 5, "WON_117 buffs minions in hand +2/+2 with a weapon equipped");
            Check(deckMinion.AttackDamage == 6 && deckMinion.BaseHealth == 7, "WON_117 buffs minions in deck +2/+2");
            Check(deckSpell.Cost == 4 && deckSpell.Card.Type == CardType.SPELL, "WON_117 leaves spells in deck unchanged");
        }
        // WON_337 Ironforge Portal: gain 4 Armor; summon a random 4-Cost minion.
        {
            var g = NewGame(CardClass.WARRIOR, CardClass.MAGE);
            var p = g.Player1;
            Play(g, p, "WON_337");
            Check(p.Hero.Armor == 4, "WON_337 gains 4 Armor");
            Check(p.BoardZone.Count == 1 && p.BoardZone[0].Card.Cost == 4, "WON_337 summons a random 4-Cost minion");
        }
    }

    // ------------------------------------------------------------------ Neutral

    private static void NeutralCards()
    {
        // WON_118 Jade Spirit: Battlecry: summon a Jade Golem.
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE);
            var p = g.Player1;
            Play(g, p, "WON_118");
            Check(p.BoardZone.Any(m => m.Card.Id == "CFM_712_t01") && p.JadeGolem == 1, "WON_118 summons a 1/1 Jade Golem");
        }
        // WON_124 Twilight Geomancer: Taunt; Battlecry: give your C'Thun +1/+1 and Taunt.
        {
            var g = NewGame();
            var p = g.Player1;
            var cthun = (Minion)Add(p, "WON_135");
            var geomancer = M(Play(g, p, "WON_124"));
            Check(geomancer.HasTaunt, "WON_124 has Taunt");
            Check(cthun.AttackDamage == 7 && cthun.BaseHealth == 7, "WON_124 gives C'Thun +1/+1");
            Check(cthun[GameTag.TAUNT] == 1, "WON_124 gives C'Thun Taunt");
        }
        // WON_125 C'Thun's Chosen: Divine Shield; Battlecry: give your C'Thun +3/+3.
        {
            var g = NewGame();
            var p = g.Player1;
            var cthun = (Minion)Add(p, "WON_135");
            var chosen = M(Play(g, p, "WON_125"));
            Check(chosen[GameTag.DIVINE_SHIELD] == 1, "WON_125 has Divine Shield");
            Check(cthun.AttackDamage == 9 && cthun.BaseHealth == 9, "WON_125 gives C'Thun +3/+3");
        }
        // WON_130 Kabal Courier: Discover a Mage, Priest or Warlock card.
        {
            var g = NewGame();
            var p = g.Player1;
            Play(g, p, "WON_130");
            var offers = Offers(g);
            Check(offers.Length == 3, "WON_130 offers 3 cards");
            Check(offers.All(o => o.Card.Class == CardClass.MAGE || o.Card.Class == CardClass.PRIEST || o.Card.Class == CardClass.WARLOCK
                || o.Card[GameTag.MULTIPLE_CLASSES] != 0), "WON_130 offers Mage/Priest/Warlock cards");
            var picked = Choose(g, index: 0);
            Check(picked.Zone == p.HandZone, "WON_130 adds the chosen card to hand");
        }
        // WON_131 Crazed Worshipper: Taunt; whenever this takes damage, give C'Thun +1/+1.
        {
            var g = NewGame();
            var p = g.Player1;
            var cthun = (Minion)Add(p, "WON_135");
            var worshipper = M(Play(g, p, "WON_131"));
            Check(worshipper.HasTaunt && worshipper.BaseHealth == 6, "WON_131 is a 3/6 with Taunt");
            Damage(g, p, worshipper, 1);
            Check(cthun.AttackDamage == 7 && cthun.BaseHealth == 7, "WON_131 gives C'Thun +1/+1 when it takes damage");
        }
        // WON_135 C'Thun: deal damage equal to its Attack randomly split among all enemies.
        {
            var g = NewGame();
            var p = g.Player1; var o = g.Player2;
            var cthun = (Minion)Add(p, "WON_135");
            Play(g, p, "WON_304");
            Check(cthun.AttackDamage == 10, "WON_135 received the +4/+4 ritual while in hand");
            Play(g, p, cthun);
            Check(o.Hero.Health == 20, "WON_135 Battlecry deals 10 damage to the only enemy hero");
            Check(cthun.Zone == p.BoardZone && cthun.Damage == 0, "WON_135 stays on the board");
        }
        // WON_136 Aya Blackpaw: Battlecry and Deathrattle: summon a Jade Golem.
        {
            var g = NewGame();
            var p = g.Player1;
            var aya = M(Play(g, p, "WON_136"));
            Check(p.BoardZone.Any(m => m.Card.Id == "CFM_712_t01") && p.JadeGolem == 1, "WON_136 Battlecry summons a 1/1 Jade Golem");
            Kill(g, aya);
            Check(p.BoardZone.Any(m => m.Card.Id == "CFM_712_t02" && m.AttackDamage == 2) && p.JadeGolem == 2,
                "WON_136 Deathrattle summons a 2/2 Jade Golem");
        }
        // WON_137 Don Han'Cho: give a random minion in your hand +5/+5.
        {
            var g = NewGame();
            var p = g.Player1;
            var a = (Minion)Add(p, "CS2_120");
            var b = (Minion)Add(p, "CS2_120");
            Play(g, p, "WON_137");
            Check(new[] { a.AttackDamage, b.AttackDamage }.OrderBy(x => x).SequenceEqual(new[] { 2, 7 }), "WON_137 gives one random hand minion +5 Attack");
            Check(new[] { a.BaseHealth, b.BaseHealth }.OrderBy(x => x).SequenceEqual(new[] { 3, 8 }), "WON_137 gives one random hand minion +5 Health");
        }
        // WON_138 Shark Puncher: Deathrattle: give a random friendly Pirate +2/+2.
        {
            var g = NewGame();
            var p = g.Player1;
            var puncher = M(Play(g, p, "WON_138"));
            var pirate = OnBoard(p, "CS2_146");
            var yeti = OnBoard(p, "CS2_182");
            Kill(g, puncher);
            Check(pirate.AttackDamage == 4 && pirate.BaseHealth == 3, "WON_138 gives a random friendly Pirate +2/+2");
            Check(yeti.AttackDamage == 4 && yeti.BaseHealth == 5, "WON_138 leaves non-Pirates alone");
        }
        // WON_139 Timeline Accelerator: Battlecry: draw a Mech; it costs (2) less.
        {
            var g = NewGame(p1Deck: new[] { "GVG_096", "CS2_182" });
            var p = g.Player1;
            Play(g, p, "WON_139");
            var mech = p.HandZone.OfType<Minion>().Single();
            Check(mech.Card.Id == "GVG_096" && mech.Cost == 2, "WON_139 draws a Mech and makes it cost (2) less");
            Check(p.DeckZone.Any(c => c.Card.Id == "CS2_182"), "WON_139 leaves non-Mechs in the deck");
        }
        // WON_140 Future Emissary: reduce Cost of all Dragons in hand by (1); give them +1/+1.
        {
            var g = NewGame();
            var p = g.Player1;
            var played = Add(p, "WON_140");
            var other = (Minion)Add(p, "WON_140");
            var nonDragon = (Minion)Add(p, "CS2_120");
            Play(g, p, played);
            Check(other.Cost == 3 && other.AttackDamage == 5 && other.BaseHealth == 5, "WON_140 discounts and buffs another Dragon in hand");
            Check(nonDragon.Cost == 2 && nonDragon.AttackDamage == 2 && nonDragon.BaseHealth == 3, "WON_140 leaves non-Dragons alone");
        }
        // WON_142 Menagerie Jug: give 3 random friendly minions of different types +2/+2.
        {
            var g = NewGame();
            var p = g.Player1;
            var beast = OnBoard(p, "CS2_120");
            var dragon = OnBoard(p, "WON_140");
            var mech = OnBoard(p, "GVG_110t");
            Play(g, p, "WON_142");
            Check(beast.AttackDamage == 4 && beast.BaseHealth == 5, "WON_142 buffs the Beast +2/+2");
            Check(dragon.AttackDamage == 6 && dragon.BaseHealth == 6, "WON_142 buffs the Dragon +2/+2");
            Check(mech.AttackDamage == 3 && mech.BaseHealth == 3, "WON_142 buffs the Mech +2/+2");
        }
        // WON_144 Eyestalk of C'Thun: gains Attack/Health whenever your C'Thun does (wherever it is).
        {
            var g = NewGame();
            var p = g.Player1;
            var cthun = (Minion)Add(p, "WON_135");
            var handStalk = (Minion)Add(p, "WON_144");
            var deckStalk = (Minion)AddDeck(p, "WON_144");
            var boardStalk = OnBoard(p, "WON_144");
            Play(g, p, "WON_304");
            Check(handStalk.AttackDamage == 5 && handStalk.BaseHealth == 5, "WON_144 in hand gains +4/+4 with C'Thun");
            Check(deckStalk.AttackDamage == 5 && deckStalk.BaseHealth == 5, "WON_144 in deck gains +4/+4 with C'Thun");
            Check(boardStalk.AttackDamage == 5 && boardStalk.BaseHealth == 5, "WON_144 on board gains +4/+4 with C'Thun");
            Check(cthun.AttackDamage == 10, "C'Thun gained +4/+4");
            Play(g, p, "WON_125");
            Check(boardStalk.AttackDamage == 8 && boardStalk.BaseHealth == 8, "WON_144 on board follows a second C'Thun gain (+3/+3)");
        }
        // WON_146 Soridormi: Dormant for 2 turns; when it awakens, Dragons in hand cost (4) less.
        {
            var g = NewGame();
            var p = g.Player1;
            var dragon = (Minion)Add(p, "WON_140");
            var soridormi = M(Play(g, p, "WON_146"));
            Check(soridormi.IsDormant, "WON_146 enters Dormant");
            Check(dragon.Cost == 4, "WON_146 awakening discount not applied yet");
            EndTurn(g); EndTurn(g);
            Check(soridormi.IsDormant && dragon.Cost == 4, "WON_146 still Dormant after one turn cycle");
            EndTurn(g); EndTurn(g);
            Check(!soridormi.IsDormant && soridormi.Zone == p.BoardZone, "WON_146 awakens after 2 turns");
            Check(dragon.Cost == 0, "WON_146 reduces Dragons in hand by (4) on awakening");
        }
        // WON_331 Grimestreet Informant / WON_332 Lotus Agents: tri-class Discover.
        {
            var g = NewGame();
            var p = g.Player1;
            Play(g, p, "WON_331");
            var offers = Offers(g);
            Check(offers.Length == 3 && offers.All(o => o.Card.Class == CardClass.HUNTER || o.Card.Class == CardClass.PALADIN
                || o.Card.Class == CardClass.WARRIOR || o.Card[GameTag.MULTIPLE_CLASSES] != 0), "WON_331 offers Hunter/Paladin/Warrior cards");
            var picked = Choose(g, index: 0);
            Check(picked.Zone == p.HandZone, "WON_331 adds the chosen card to hand");
            var g2 = NewGame();
            var q = g2.Player1;
            Play(g2, q, "WON_332");
            var offers2 = Offers(g2);
            Check(offers2.Length == 3 && offers2.All(o => o.Card.Class == CardClass.DRUID || o.Card.Class == CardClass.ROGUE
                || o.Card.Class == CardClass.SHAMAN || o.Card[GameTag.MULTIPLE_CLASSES] != 0), "WON_332 offers Druid/Rogue/Shaman cards");
            Choose(g2, index: 0);
        }
        // WON_345 Valstann Staghelm: Deathrattle: summon a Taunt minion from your deck.
        {
            var g = NewGame(p1Deck: new[] { "CS2_127", "CS2_182", "CS2_120" });
            var p = g.Player1;
            var staghelm = M(Play(g, p, "WON_345"));
            Kill(g, staghelm);
            Check(p.BoardZone.Any(m => m.Card.Id == "CS2_127"), "WON_345 summons a Taunt minion from the deck");
            Check(p.DeckZone.Any(c => c.Card.Id == "CS2_182") && p.DeckZone.Any(c => c.Card.Id == "CS2_120"), "WON_345 leaves non-Taunt cards in the deck");
        }
        // WON_365 Street Trickster: Spell Damage +2.
        {
            var g = NewGame();
            var p = g.Player1;
            Play(g, p, "WON_365");
            var trickster = p.BoardZone.Single(m => m.Card.Id == "WON_365");
            Check(trickster[GameTag.SPELLPOWER] == 2 && trickster.Health == 7, "WON_365 is a 0/7 with Spell Damage +2");
        }
    }

    // ------------------------------------------------------------------ mechanics

    private static void MechanicProofs()
    {
        // WON_026 / WON_039 / WON_077 Imposters transform each turn in hand and grant the keyword.
        foreach (var (id, cost, keyword, keywordName) in new[]
        {
            ("WON_026", 3, GameTag.POISONOUS, "Poisonous"),
            ("WON_039", 2, GameTag.SPELLPOWER, "Spell Damage +1"),
            ("WON_077", 4, GameTag.STEALTH, "Stealth"),
        })
        {
            var g = NewGame(p1Deck: Array.Empty<string>(), p2Deck: Array.Empty<string>());
            var p = g.Player1;
            Add(p, id);
            EndTurn(g); EndTurn(g);
            Check(p.HandZone.Count == 1, id + " stays one card in hand after transforming");
            var transformed = p.HandZone[0];
            Check(transformed.Card.Id != id && transformed.Card.Cost == cost && transformed.Card.Type == CardType.MINION,
                id + " transforms into a random " + cost + "-Cost minion");
            Check(transformed[keyword] > 0, id + " transformed minion gains " + keywordName);
            Check(transformed.AppliedEnchantments?.Any(e => e.Card.Id.EndsWith("e") && e.Card.Id.StartsWith(id)) == true,
                id + " recurrence enchantment stays attached");
            EndTurn(g); EndTurn(g);
            Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Cost == cost && p.HandZone[0][keyword] > 0,
                id + " keeps transforming with the keyword on later turns");
        }

        // WON_027 Time-Lost Raptor: Echo; Battlecry: Adapt your Time-Lost Raptors.
        {
            var g = NewGame(CardClass.HUNTER, CardClass.MAGE);
            var p = g.Player1;
            var raptor = M(Play(g, p, "WON_027"));
            Check(p.HandZone.Any(c => c.Card.Id == "WON_027"), "WON_027 Echo returns a playable copy to hand");
            Check(p.Choice != null, "WON_027 opens an Adapt choice");
            if (p.Choice != null)
            {
                var options = p.Choice.Choices;
                Check(options.Count == 3, "WON_027 Adapt offers three adaptations");
                Check(g.Process(ChooseTask.Pick(p, options[0])), "WON_027 Adapt pick accepted");
            }
            Check(raptor.AppliedEnchantments != null && raptor.AppliedEnchantments.Count > 0, "WON_027 adapts itself");
        }

        // WON_028 Trial of the Jormungars: summon copies of two Beasts in your deck that cost (3) or less.
        {
            var g = NewGame(CardClass.HUNTER, CardClass.MAGE, p1Deck: new[] { "CS2_120", "CS2_125", "CS2_182" });
            var p = g.Player1;
            Play(g, p, "WON_028");
            Check(p.BoardZone.Count == 2, "WON_028 summons two copies");
            Check(p.BoardZone.Any(m => m.Card.Id == "CS2_120") && p.BoardZone.Any(m => m.Card.Id == "CS2_125"),
                "WON_028 summons copies of the two Beasts costing (3) or less");
            Check(p.DeckZone.Count == 3, "WON_028 leaves the originals in the deck");
        }

        // WON_040 Disco at the End of Time: cast 5 random Secrets; destroy them at the start of your turn.
        {
            var g = NewGame(CardClass.MAGE, CardClass.MAGE);
            var p = g.Player1;
            Play(g, p, "WON_040");
            Check(p.SecretZone.Count == 5 && p.SecretZone.All(s => s.Card.IsSecret), "WON_040 casts 5 random Secrets");
            Check(p.SecretZone.All(s => s.AppliedEnchantments?.Any(e => e.Card.Id == "WON_040e") == true), "WON_040e attached to each cast Secret");
            EndTurn(g); EndTurn(g);
            Check(p.SecretZone.Count == 0, "WON_040 destroys its Secrets at the start of your next turn");
        }

        // WON_041 Chromie, Timehopper: visit one Historical Epoch; shuffle the other three into the deck.
        {
            var g = NewGame(CardClass.MAGE, CardClass.MAGE);
            var p = g.Player1; var o = g.Player2;
            var enemy = OnBoard(o, "CS2_120");
            Play(g, p, "WON_041");
            var offers = Offers(g);
            Check(offers.Length == 4 && offers.Select(o2 => o2.Card.Id).OrderBy(x => x)
                .SequenceEqual(new[] { "WON_041t", "WON_041t2", "WON_041t3", "WON_041t4" }), "WON_041 offers the four Historical Epochs");
            Choose(g, "WON_041t4");
            Check(o.Hero.Health == 28 && enemy.Health == 1, "WON_041 visiting Culling of Stratholme deals 2 damage to all enemies");
            var shuffled = p.DeckZone.Select(c => c.Card.Id).Where(x => x.StartsWith("WON_041t")).OrderBy(x => x).ToArray();
            Check(shuffled.SequenceEqual(new[] { "WON_041t", "WON_041t2", "WON_041t3" }), "WON_041 shuffles the other three Epochs into the deck");
            Check(!p.HandZone.Any(c => c.Card.Id.StartsWith("WON_041t")), "WON_041 does not add the visited Epoch to hand");
        }

        // WON_053 Runi, Time Explorer: Discover a location from the FUTURE; the seven locations work.
        {
            var g = NewGame(CardClass.PALADIN, CardClass.MAGE);
            var p = g.Player1;
            Play(g, p, "WON_053");
            var offers = Offers(g);
            Check(offers.Length == 3 && offers.All(o => o.Card.Type == CardType.LOCATION && o.Card.Id.StartsWith("WON_053t")),
                "WON_053 discovers among 3 FUTURE locations");
            var chosen = Choose(g, index: 0);
            Check(chosen.Zone == p.HandZone, "WON_053 adds the chosen location to hand");
        }
        {
            // Outskirts of Lordaeron: destroy all minions with less Attack than the chosen minion.
            var g = NewGame(CardClass.PALADIN, CardClass.MAGE);
            var p = g.Player1; var o = g.Player2;
            var loc = Play(g, p, "WON_053t");
            var big = OnBoard(p, "CS2_125");   // 3 attack
            var low = OnBoard(o, "CS2_120");   // 2 attack
            var high = OnBoard(o, "EX1_116");  // 6 attack
            Check(LocationRules.Activate(p, loc, big), "Outskirts activates on a minion");
            Check(low.IsDead || low.Zone == o.GraveyardZone, "Outskirts destroys minions with less Attack than the chosen one");
            Check(!big.IsDead && !high.IsDead, "Outskirts keeps the chosen minion and minions with at least its Attack");
        }
        {
            // Wind Rider Roost: summon a random 3-Cost minion; give it Charge.
            var g = NewGame(CardClass.PALADIN, CardClass.MAGE);
            var p = g.Player1;
            var loc = Play(g, p, "WON_053t2");
            Check(LocationRules.Activate(p, loc), "Wind Rider Roost activates");
            var rider = p.BoardZone.Interactable.Single();
            Check(rider.Card.Cost == 3, "Wind Rider Roost summons a random 3-Cost minion");
            Check(rider[GameTag.CHARGE] == 1, "Wind Rider Roost gives the summoned minion Charge");
        }
        {
            // Xenedar: your next Battlecry this turn triggers twice.
            var g = NewGame(CardClass.PALADIN, CardClass.MAGE);
            var p = g.Player1;
            var loc = Play(g, p, "WON_053t3");
            Check(LocationRules.Activate(p, loc), "Xenedar activates");
            Play(g, p, "WON_013");
            Check(p.HandZone.Count(c => c.Card.Id == "WON_013t") == 4, "Xenedar makes the next Battlecry trigger twice");
        }
        {
            // The Nighthold: cast three random Paladin Secrets.
            var g = NewGame(CardClass.PALADIN, CardClass.MAGE);
            var p = g.Player1;
            var loc = Play(g, p, "WON_053t4");
            Check(LocationRules.Activate(p, loc), "The Nighthold activates");
            Check(p.SecretZone.Count == 3 && p.SecretZone.All(s => s.Card.Class == CardClass.PALADIN),
                "The Nighthold casts three random Paladin Secrets");
        }
        {
            // Valdrakken: get two random Dragons with +2/+2.
            var g = NewGame(CardClass.PALADIN, CardClass.MAGE);
            var p = g.Player1;
            var loc = Play(g, p, "WON_053t5");
            Check(LocationRules.Activate(p, loc), "Valdrakken activates");
            Check(p.HandZone.Count == 2 && p.HandZone.OfType<Minion>().All(m => m.Card.IsRace(Race.DRAGON)),
                "Valdrakken gives two random Dragons");
            Check(p.HandZone.OfType<Minion>().All(m => m.AttackDamage == m.Card.ATK + 2 && m.BaseHealth == m.Card.Health + 2),
                "Valdrakken gives the Dragons +2/+2");
        }
        {
            // Ruins of Korune: draw 2 cards; swap their Costs.
            var g = NewGame(CardClass.PALADIN, CardClass.MAGE, p1Deck: new[] { "CS2_120", "CS2_029" });
            var p = g.Player1;
            var loc = Play(g, p, "WON_053t6");
            Check(LocationRules.Activate(p, loc), "Ruins of Korune activates");
            Check(p.HandZone.Count == 2, "Ruins of Korune draws 2 cards");
            Check(p.HandZone.Single(c => c.Card.Id == "CS2_120").Cost == 4 && p.HandZone.Single(c => c.Card.Id == "CS2_029").Cost == 2,
                "Ruins of Korune swaps the two drawn cards' Costs");
        }
        {
            // Temple of Earth: summon a copy of a friendly minion with +3 Health and Taunt that can't attack.
            var g = NewGame(CardClass.PALADIN, CardClass.MAGE);
            var p = g.Player1; var o = g.Player2;
            var loc = Play(g, p, "WON_053t7");
            var yeti = OnBoard(p, "CS2_182");
            var enemy = OnBoard(o, "CS2_120");
            Check(!LocationRules.Activate(p, loc, enemy), "Temple of Earth rejects an enemy minion");
            Check(LocationRules.Activate(p, loc, yeti), "Temple of Earth activates on a friendly minion");
            var copy = p.BoardZone.Interactable.Single(m => m.Id != yeti.Id);
            Check(copy.Card.Id == "CS2_182" && copy.AttackDamage == 4 && copy.BaseHealth == 8,
                "Temple of Earth summons a copy with +3 Health");
            Check(copy.HasTaunt && copy.CantAttack, "Temple of Earth copy has Taunt and can't attack");
        }

        // WON_078 Jade Telegram: look at 3 cards in the opponent's hand, shuffle one into their deck, summon a Jade Golem.
        {
            var g = NewGame(CardClass.ROGUE, CardClass.MAGE);
            var p = g.Player1; var o = g.Player2;
            var watched = new[] { Add(o, "CS2_120"), Add(o, "CS2_121"), Add(o, "CS2_182") };
            int oppDeck = o.DeckZone.Count;
            Play(g, p, "WON_078");
            var offers = Offers(g);
            Check(offers.Length == 3, "WON_078 looks at 3 cards in the opponent's hand");
            Choose(g, index: 0);
            Check(o.HandZone.Count == 2 && o.DeckZone.Count == oppDeck + 1 && watched.Count(c => c.Zone == o.DeckZone) == 1 &&
                watched.Count(c => c.Zone == o.HandZone) == 2, "WON_078 shuffles one of the three looked-at cards into the opponent's deck");
            Check(p.BoardZone.Any(m => m.Card.Id == "CFM_712_t01") && p.JadeGolem == 1, "WON_078 summons a 1/1 Jade Golem");
        }

        // WON_079 The Scarab Lord: Battlecry summons a 0/1 Gong for the opponent; Combo grants Rush; Gong fills our board with Scarabs.
        {
            var g = NewGame(CardClass.ROGUE, CardClass.MAGE);
            var p = g.Player1; var o = g.Player2;
            var lord = M(Play(g, p, "WON_079"));
            var gong = o.BoardZone.SingleOrDefault(m => m.Card.Id == "WON_079t");
            Check(gong != null && gong.AttackDamage == 0 && gong.Health == 1, "WON_079 summons a 0/1 Scarab Gong for the opponent");
            Check(lord[GameTag.RUSH] == 0, "WON_079 has no Rush without Combo");
            Damage(g, p, gong, 1);
            Check(p.BoardZone.Count == 7 && p.BoardZone.Count(m => m.Card.Id == "WON_079t2") == 6,
                "Scarab Gong fills the enemy board with six 1/1 Scarabs beside The Scarab Lord");
            var g2 = NewGame(CardClass.ROGUE, CardClass.MAGE);
            var q = g2.Player1;
            Play(g2, q, "CS2_023");
            var comboLord = M(Play(g2, q, "WON_079"));
            Check(comboLord[GameTag.RUSH] == 1, "WON_079 Combo grants Rush");
        }

        // WON_117-like C'Thun hand/deck + WON_135 ritual interaction already covered above.
    }
}
