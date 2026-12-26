using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using HsSim;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.CardSets.Client.Sets.Wild;
using SabberStoneCore.Config;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;

// TITANS Titan batch: the shared Titan ability mechanism plus TTN_429 阿曼苏尔 (Priest, last gap of the 37.2
// "quest-big-priest" deck) and TTN_903 生命的缚誓者艾欧娜尔 (Druid, in the masked 40-card sample).
//
// Official data:
//   facts/violet-hold-2026-09.json (English name/text/DBF/cost/class/rarity/set/tags) and
//   zhCN 37.2.0.258741 names/text:
//     TTN_429  阿曼苏尔 (Aman'Thul), 7-mana Priest Legendary 3/10 Titan:
//              "泰坦 在本随从使用一个技能后，发现任意职业的传说随从牌。"
//              TTN_429t  塑造星辰 (Shape the Stars): 选择一个非泰坦随从，召唤一个具有+2/+2的复制。
//              TTN_429t2 扫出历史 (Strike from History): 选择两个敌方随从，将其移出对战。
//              TTN_429t3 英雄视界 (Vision of Heroes): 随机召唤一个法力值消耗为（6）的随从。使其获得嘲讽和吸血。
//              TTN_429e  众神之父的威能 (Power of the Highfather): +2/+2 (already registered by TitanographerOsk).
//     TTN_903  生命的缚誓者艾欧娜尔 (Eonar, the Life-Binder), 10-mana Druid Legendary 5/7 Titan:
//              "泰坦 在本随从使用一个技能后，召唤一棵5/5并具有嘲讽的古树。"
//              TTN_903t  自行生长 (Spontaneous Growth): 抽牌直到手牌数量达到上限。
//              TTN_903t2 丰饶收获 (Bountiful Harvest): 为你的英雄恢复所有生命值。
//              TTN_903t3 繁茂似锦 (Flourish): 复原你的法力水晶。
//              TTN_903t4 永恒古树 (Timeless Ancient): 5-mana 5/5 Druid Taunt token.
//
// Titan rules (https://hearthstone.wiki.gg/wiki/Titan): 3 abilities, each once; one action per turn instead of
// attacking; effective Charge for ability use (played, summoned, copied with abilities left); Windfury/Mega-Windfury
// add actions; attack only after all three abilities; Silence removes abilities (and its Charge); a Frozen Titan skips
// its next action; Can't attack disables ability use; copies keep the used-ability state; bounce/transform/resurrect
// resets it; abilities are minion actions (not spells).
internal static class TitanBatchProof
{
    private const string Aman = "TTN_429";
    private const string AmanT = "TTN_429t";      // 塑造星辰
    private const string AmanT2 = "TTN_429t2";    // 扫出历史
    private const string AmanT3 = "TTN_429t3";    // 英雄视界
    private const string AmanE = "TTN_429e";      // 众神之父的威能
    private const string Eonar = "TTN_903";
    private const string EonarT = "TTN_903t";     // 自行生长
    private const string EonarT2 = "TTN_903t2";   // 丰饶收获
    private const string EonarT3 = "TTN_903t3";   // 繁茂似锦
    private const string Ancient = "TTN_903t4"; // 永恒古树
    private const string Yeti = "CS2_182";
    private const string Ogre = "CS2_200";
    private const string Croc = "CS2_120";
    private const string Wisp = "CS2_231";

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception("titan-batch: " + message);
    }

    internal static void Run()
    {
        Registration();
        TitanRulesAndActionBudget();
        AmanThul();
        EonarCards();
        CopyLifecycleAndHistory();
        Console.WriteLine("PASS titan-batch: TTN_429 阿曼苏尔 + TTN_903 生命的缚誓者艾欧娜尔, generic Titan rules, tokens and evidence");
    }

    // ------------------------------------------------------------------ fixtures

    private static Game NewGame(CardClass p1 = CardClass.PRIEST, CardClass p2 = CardClass.MAGE, int seed = 37,
        string[] p1Hand = null, string[] p2Hand = null, string[] p1Deck = null, string[] p2Deck = null,
        GenerationFormat poolFormat = GenerationFormat.Wild)
    {
        var config = new GameConfig
        {
            StartPlayer = 1, Player1HeroClass = p1, Player2HeroClass = p2,
            Player1Deck = Enumerable.Repeat(Cards.FromId(Yeti), 30).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId(Croc), 30).ToList(),
            Shuffle = false, SkipMulligan = true, SkipCoin = true, History = true, Logging = false,
            FormatType = FormatType.FT_WILD, PoolFormat = poolFormat, RandomSeed = seed,
            Player1StartingHand = new[] { Yeti }, Player2StartingHand = new[] { Croc },
        };
        var game = new Game(config);
        game.StartGame();
        foreach (var player in new[] { game.Player1, game.Player2 })
        {
            foreach (var card in player.HandZone.ToArray()) player.SetasideZone.Add(player.HandZone.Remove(card));
            foreach (var card in player.DeckZone.ToArray()) player.DeckZone.Remove(card);
        }
        foreach (string id in p1Hand ?? Array.Empty<string>()) AddHand(game.Player1, id);
        foreach (string id in p2Hand ?? Array.Empty<string>()) AddHand(game.Player2, id);
        foreach (string id in p1Deck ?? Enumerable.Repeat(Yeti, 20).ToArray()) AddDeck(game.Player1, id);
        foreach (string id in p2Deck ?? Enumerable.Repeat(Croc, 20).ToArray()) AddDeck(game.Player2, id);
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

    private static Minion Play(Game game, Controller player, string id)
    {
        var card = AddHand(player, id);
        return PlayEntity(game, player, card);
    }

    private static Minion PlayEntity(Game game, Controller player, IPlayable card)
    {
        player.BaseMana = 10; player.UsedMana = 0; player.TemporaryMana = 0;
        int cost = card.Cost;
        var task = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && ReferenceEquals(t.Source, card) && t.ActionTarget == null);
        Check(task != null, "legal play option for " + card.Card.Id);
        Check(game.Process(task), "play accepted for " + card.Card.Id);
        Check(player.UsedMana == cost, card.Card.Id + " paid its printed cost");
        return (Minion)card;
    }

    private static Minion PlayTarget(Game game, Controller player, string id, ICharacter target)
    {
        var card = AddHand(player, id);
        player.BaseMana = 10; player.UsedMana = 0; player.TemporaryMana = 0;
        int cost = card.Cost;
        var task = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && ReferenceEquals(t.Source, card) && t.ActionTarget?.Id == target.Id);
        Check(task != null, "legal targeted play option for " + card.Card.Id);
        Check(game.Process(task), "targeted play accepted for " + card.Card.Id);
        Check(player.UsedMana == cost, card.Card.Id + " paid its printed cost");
        return (Minion)card;
    }

    private static void End(Game game) => Core2026Proof.End(game);

    private static void Pick(Game game, int entityId) => CoreCostProof.Answer(game, entityId);

    private static int[] Offers(Game game) => game.GetPendingDecisions().Single().Options.Select(o => o.EntityId).ToArray();

    private static int OfferOf(Game game, string cardId) => Offers(game).Single(id => game.IdEntityDic[id].Card.Id == cardId);

    private static int FirstOffer(Game game) => Offers(game).First();

    private static bool HasPending(Game game) => game.Player1.Choice != null || game.Player2.Choice != null;

    private static bool TryActivate(Game game, int titanId)
    {
        var player = game.CurrentPlayer;
        var task = player.Options().OfType<ActivateTitanAbilityTask>().FirstOrDefault(t => t.Source.Id == titanId);
        return task != null && game.Process(task);
    }

    private static void Activate(Game game, int titanId)
    {
        Check(TryActivate(game, titanId), "Titan activation accepted");
    }

    // Drive the action through the same Options -> PendingDecision -> TryAnswer path external seats and the AI use.
    private static void ActivateByDecision(Game game, int titanId)
    {
        var pending = game.GetPendingDecisions().Single(d => d.Kind == DecisionKind.Options);
        var option = pending.Options.Single(o => o.TaskType == PlayerTaskType.ACTIVATE_TITAN_ABILITY && o.EntityId == titanId);
        Check(game.TryAnswer(new DecisionAnswer(pending.Id, pending.ControllerId, new[] { option.OptionId }), out string error),
            "Titan activation decision answer: " + error);
    }

    private static void PickAbility(Game game, string abilityId) => Pick(game, OfferOf(game, abilityId));

    private static int[] AttackOptionSources(Game game) => game.CurrentPlayer.Options()
        .OfType<MinionAttackTask>().Select(t => t.Source.Id).Distinct().ToArray();

    // Attack through the offered option only: never force-clears exhaustion, so it proves the real action budget.
    private static void AttackWithOption(Game game, Minion attacker, ICharacter target)
    {
        var task = game.CurrentPlayer.Options().OfType<MinionAttackTask>()
            .FirstOrDefault(t => t.Source.Id == attacker.Id && t.Target.Id == target.Id);
        Check(task != null, "legal attack option for " + attacker.Card.Id);
        Check(game.Process(task), "attack accepted for " + attacker.Card.Id);
    }

    // Deterministic sampling fixture: Standard pool scope only (no Wild extras), with known Legendary minions from
    // several classes, known 6-Cost minions and synthetic TITAN rows that the generation ban must keep out.
    private static readonly string[] LegendaryFixtureIds = { "CS3_024", "CS3_025", "CORE_EX1_383", "CORE_EX1_198" };
    private static readonly string[] SixCostFixtureIds = { "CORE_CS2_042", "CORE_EX1_110", "RLK_720", "CORE_TRL_345" };
    private static readonly string[] LegendaryPoolIds =
        { "CS3_024", "CS3_025", "CORE_EX1_383", "CORE_EX1_198", "CORE_EX1_110", "CORE_TRL_345" };

    private static Game FixtureGame(CardClass p1, CardClass p2, int seed = 37, string[] p1Hand = null, string[] p1Deck = null)
    {
        var game = NewGame(p1, p2, seed, p1Hand: p1Hand, p1Deck: p1Deck, poolFormat: GenerationFormat.Standard);
        UseTitanPoolFixture(game);
        return game;
    }

    private static void UseTitanPoolFixture(Game game)
    {
        string[] ids = LegendaryFixtureIds.Concat(SixCostFixtureIds).ToArray();
        var xml = OfflinePoolFixtures.FixtureCatalog(ids);
        var rows = xml.Root.Element("Members");
        var selected = rows.Elements("Card").Where(r => ids.Contains((string)r.Attribute("cardId"))).ToList();
        Check(selected.Count == ids.Length, "fixture manifest has all sampling cards");
        // Synthetic TITANS rows: same shape as a Standard Legendary minion, tagged TITAN (2772) and ACTIVATABLE_MINION (4786).
        foreach (var (titanId, dbf, cls, cost, atk, health) in new[]
        {
            ("TTN_429", "97103", "PRIEST", "7", "3", "10"),
            ("TTN_903", "96671", "DRUID", "10", "5", "7")
        })
        {
            var row = new XElement(selected[0]);
            row.SetAttributeValue("cardId", titanId); row.SetAttributeValue("dbfId", dbf); row.SetAttributeValue("scope", "Standard");
            row.SetAttributeValue("type", "MINION"); row.SetAttributeValue("cost", cost);
            row.SetAttributeValue("attack", atk); row.SetAttributeValue("health", health);
            row.SetAttributeValue("rarity", "LEGENDARY"); row.SetAttributeValue("spellSchool", "NONE");
            row.SetAttributeValue("proofKey", "TitanBatchProof.Run"); row.SetAttributeValue("registrationKind", "effect-module");
            row.Elements("Class").Remove(); row.Elements("Race").Remove();
            row.AddFirst(new XElement("Class", new XAttribute("name", cls)));
            foreach (var tag in row.Elements("Tag").Where(t => (int)t.Attribute("id") == 2772 || (int)t.Attribute("id") == 4786 || (int)t.Attribute("id") == 190).ToArray())
                tag.Remove();
            row.Add(new XElement("Tag", new XAttribute("id", 2772), new XAttribute("value", 1)));
            row.Add(new XElement("Tag", new XAttribute("id", 4786), new XAttribute("value", 1)));
            selected.Add(row);
        }
        rows.ReplaceNodes(selected);
        typeof(Game).GetProperty(nameof(Game.OfflinePools)).SetValue(game, OfflinePoolFixtures.Manifest(xml));
    }

    // ------------------------------------------------------------------ data / registration

    private static void Registration()
    {
        // Official facts values. DBF + exact English facts text + cost/type/class/rarity/stats/set/tags.
        AssertCard(Aman, 97103, "Aman'Thul", "[x]<b>Titan</b>\nAfter this uses an ability,\n<b>Discover</b> any <b>Legendary</b>\n_minion from any class.",
            CardType.MINION, CardClass.PRIEST, 7, 3, 10, (CardSet)1858, true, rarity: Rarity.LEGENDARY);
        AssertCard(Eonar, 96671, "Eonar, the Life-Binder", "[x]<b>Titan</b>\nAfter this uses an ability,\nsummon a 5/5 Ancient\nwith <b>Taunt</b>.",
            CardType.MINION, CardClass.DRUID, 10, 5, 7, (CardSet)1858, true, rarity: Rarity.LEGENDARY);
        AssertCard(AmanT, 97105, "Shape the Stars", "Choose a non-<b>Titan</b> minion. Summon a copy of it with +2/+2.",
            CardType.SPELL, CardClass.PRIEST, 0, 0, 0, (CardSet)1858, false, hideStats: true);
        AssertCard(AmanT2, 97106, "Strike from History", "Choose two enemy minions. Remove them from the game.",
            CardType.SPELL, CardClass.PRIEST, 0, 0, 0, (CardSet)1858, false, hideStats: true);
        AssertCard(AmanT3, 97107, "Vision of Heroes", "Summon a random\n6-Cost minion. Give it <b>Taunt</b> and <b>Lifesteal</b>.",
            CardType.SPELL, CardClass.PRIEST, 0, 0, 0, (CardSet)1858, false, hideStats: true);
        AssertCard(EonarT, 96707, "Spontaneous Growth", "Draw cards until your hand is full.",
            CardType.SPELL, CardClass.DRUID, 0, 0, 0, (CardSet)1858, false, hideStats: true);
        AssertCard(EonarT2, 96708, "Bountiful Harvest", "Restore your hero\nto full Health.",
            CardType.SPELL, CardClass.DRUID, 0, 0, 0, (CardSet)1858, false, hideStats: true);
        AssertCard(EonarT3, 96709, "Flourish", "Refresh your\nMana Crystals.",
            CardType.SPELL, CardClass.DRUID, 0, 0, 0, (CardSet)1858, false, hideStats: true);
        AssertCard(Ancient, 97457, "Timeless Ancient", "<b>Taunt</b>",
            CardType.MINION, CardClass.DRUID, 5, 5, 5, (CardSet)1858, false);
        Check(Cards.FromId(Ancient).Taunt, "Timeless Ancient (永恒古树) has Taunt");
        foreach (string tokenId in new[] { AmanT, AmanT2, AmanT3, EonarT, EonarT2, EonarT3, Ancient })
        {
            Card token = Cards.FromId(tokenId);
            Check(token != null && token.Collectible == false && !WildCatalog.IsPrinting(token) && !WildCatalog.IsConstructed(tokenId),
                tokenId + " is an uncollectible token, not a deck card");
        }

        // The +2/+2 enchantment already exists (TitanographerOsk); Shape the Stars reuses the same registered entity.
        Card buff = Cards.FromId(AmanE);
        Check(buff != null && buff.AssetId == 101486 && buff.Name == "Power of the Highfather" && buff.Text == "+2/+2."
            && buff.Type == CardType.ENCHANTMENT && buff.Implemented && EffectModules.ByDbfId.TryGetValue(101486, out string buffModule) && buffModule == AmanE,
            "TTN_429e 众神之父的威能 (+2/+2) existing enchantment identity and registration");

        // TITAN marker (tag 2772) and ACTIVATABLE_MINION (4786), as official facts carry them.
        foreach (string titanId in new[] { Aman, Eonar })
        {
            Card titan = Cards.FromId(titanId);
            Check(titan[(GameTag)2772] == 1 && titan[(GameTag)4786] == 1, titanId + " carries TITAN (2772) and ACTIVATABLE_MINION (4786)");
            Check(titan[(GameTag)114] == 1 && titan[(GameTag)321] == 1, titanId + " is Elite and Collectible");
            Check(!titan.Taunt && titan[GameTag.BATTLECRY] == 0, titanId + " has no printed Taunt/Battlecry");
            Check(GenerationBans.AlwaysBanned(titan), titanId + " is banned from random generation and Discover");
            Check(!Cards.StandardSets.Contains((CardSet)1858) && !OfflinePoolPolicy.Load().IsStandard(titan), titanId + " is Wild-only in 37.2");
            Check(WildCatalog.IsPrinting(titan) && WildCatalog.IsConstructed(titanId)
                && LocalDecks.IsLegalWildCard(titanId) && LocalDecks.IsAdmittedWildCard(titanId), titanId + " Wild printing, constructed admission and legal Wild deck card");
        }
        Check(Cards.FromId(AmanT).RefTags.ContainsKey((GameTag)2772) && Cards.FromId(AmanT).RefTags[(GameTag)2772] == 1,
            "Shape the Stars references TITAN (ref tag 2772), the non-Titan target filter");

        // Pool declarations are resolvable by the recipe and large enough for the installed offline catalog.
        var declaration = OfflinePoolDeclarations.Cards.Single(d => d.CardId == Aman);
        Check(declaration.DbfId == 97103 && declaration.Pools.Count == 2, "TTN_429 declares both effect pools");
        Check(declaration.Pools.Single(p => p.Name == "six-cost-minion").Destination == PoolDestination.Summon
            && declaration.Pools.Single(p => p.Name == "six-cost-minion").Filter == WildTitanBatch.SixCostMinion,
            "Vision of Heroes pool is a declared 6-Cost minion Summon pool");
        Check(declaration.Pools.Single(p => p.Name == "legendary-minion-any-class").Destination == PoolDestination.Hand
            && declaration.Pools.Single(p => p.Name == "legendary-minion-any-class").Filter == WildTitanBatch.LegendaryMinionAnyClass
            && WildTitanBatch.LegendaryMinionAnyClass.ClassMode == PoolClassMode.Any,
            "Aman'Thul Discover pool is a declared any-class Legendary minion Hand pool");
        var game = NewGame();
        var report = OfflinePoolAdmission.Evaluate(game.OfflinePools, new[] { declaration });
        report.ValidateRegistered();
        Check(report.Cards.Single().PoolRequirements.All(r => r.Count >= 3), "TTN_429 declared pools meet the installed catalog minimum");

        // Supported Titan ability catalog. The other ten TITANS Titans and their ability scripts live in the
        // WildTitanAbilitiesBatch / TitanAbilitiesProof batch; this batch owns Aman'Thul and Eonar.
        Check(TitanRules.Catalog(Aman).SequenceEqual(new[] { AmanT, AmanT2, AmanT3 }) && TitanRules.Catalog(Eonar).SequenceEqual(new[] { EonarT, EonarT2, EonarT3 }),
            "Ability catalogs follow the official order");
        foreach (string other in new[] { "TTN_075", "TTN_092", "TTN_415", "TTN_721", "TTN_737", "TTN_800", "TTN_858", "TTN_862", "TTN_960", "YOG_516" })
            Check(Cards.FromId(other) != null && Cards.FromId(other).Implemented && TitanRules.Catalog(other).Length == 3,
                other + " is implemented by WildTitanAbilitiesBatch with a three-ability catalog");
    }

    private static void AssertCard(string id, int dbf, string name, string text, CardType type, CardClass cls,
        int cost, int atk, int health, CardSet set, bool collectible, bool hideStats = false, Rarity rarity = (Rarity)0)
    {
        Card card = Cards.FromId(id);
        Check(card != null && card.Id == id && card.AssetId == dbf, id + " dbf " + dbf);
        Check(card.Name == name && card.Text == text, id + " official facts name/text");
        Check(card.Type == type && card.Class == cls && card.Cost == cost && card.ATK == atk && card.Health == health,
            id + " type/class/cost/stats");
        Check(card.Rarity == rarity, id + " rarity " + rarity + " (actual " + card.Rarity + ")");
        Check(card.Set == set && card.Collectible == collectible && card.HideStat == hideStats, id + " set/collectible/hide-stats");
        Check(card.Implemented && card.ExcludeFromLegacyRandomPools && EffectModules.ByDbfId.TryGetValue(dbf, out var module) && module == id,
            id + " registered as implemented effect module, excluded from legacy pools");
    }

    // ------------------------------------------------------------------ rules

    private static void TitanRulesAndActionBudget()
    {
        // Played Aman'Thul on an otherwise empty board: only Vision of Heroes has legal targets.
        var g = FixtureGame(CardClass.PRIEST, CardClass.MAGE);
        var p = g.Player1;
        var titan = Play(g, p, Aman);
        Check(titan.Zone.Type == Zone.PLAY && titan.Controller == p && titan.Card.Id == Aman, "Aman'Thul enters the board");
        Check(titan.IsExhausted && !titan.CanAttack && TitanRules.BlocksAttack(titan), "unused abilities block attack; the played Titan is summoning sick for attacks");
        Check(TitanRules.HasAbilities(titan) && TitanRules.UsedAbilities(titan) == 0 && !TitanRules.AllAbilitiesUsed(titan), "fresh Titan has three unused abilities");
        var acts = p.Options().OfType<ActivateTitanAbilityTask>().Where(t => t.Source.Id == titan.Id).ToArray();
        Check(acts.Length == 1 && acts[0].PlayerTaskType == PlayerTaskType.ACTIVATE_TITAN_ABILITY, "Options offers exactly one Titan activation task");
        Check(!p.Options().OfType<MinionAttackTask>().Any(), "no attack option while abilities remain");
        Check(AttackCounter.ThisTurn(p) == 0 && AttackCounter.NextTurn(p) == 0, "attack counter excludes a Titan with unused abilities");
        Check(LocalBot.Choose(new List<PlayerTask> { EndTurnTask.Any(p), new ActivateTitanAbilityTask(p, titan) }) is ActivateTitanAbilityTask,
            "LocalBot prefers an available Titan action over ending the turn");
        // Action through PendingDecision/TryAnswer (the path external seats and native adapters use).
        ActivateByDecision(g, titan.Id);
        Check(HasPending(g) && g.CurrentPlayer == p, "activation opens the ability choice");
        Check(Offers(g).Select(id => g.IdEntityDic[id].Card.Id).SequenceEqual(new[] { AmanT3 }),
            "empty board: only Vision of Heroes has legal targets (Shape needs a non-Titan minion, Strike two enemies)");
        Check(TitanRules.UsedAbilities(titan) == 0 && titan.NumAttacksThisTurn == 0, "choosing an ability does not spend the action before a pick");
        PickAbility(g, AmanT3);
        Check(HasPending(g), "after Vision of Heroes resolves, the after-ability Discover is pending");
        Check(TitanRules.UsedAbilities(titan) == 4 && titan.NumAttacksThisTurn == 1 && titan.IsExhausted, "Vision spent slot 2 and the only attack action");
        Check(p.HandZone.Count == 0, "the Discover choice has not added a card yet");
        int discovered = FirstOffer(g);
        string discoveredId = g.IdEntityDic[discovered].Card.Id;
        Pick(g, discovered);
        Check(!HasPending(g) && p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == discoveredId,
            "after-ability Discover puts the chosen Legendary minion into hand");
        var summoned6 = p.BoardZone.Single(m => m.Card.Id != Aman);
        Check(SixCostFixtureIds.Contains(summoned6.Card.Id) && summoned6.Cost == 6 && summoned6.HasTaunt && summoned6.HasLifeSteal,
            "Vision of Heroes summoned a random 6-Cost minion from the declared pool with Taunt and Lifesteal");
        Check(!TitanRules.CanActivate(p, titan) && !p.Options().OfType<ActivateTitanAbilityTask>().Any()
            && AttackOptionSources(g).All(id => id != titan.Id), "one action per turn: after the summon-turn ability neither another ability nor an attack is offered");
        Check(g.HistoryFacts.Query.PlayerActions().Any(a => a.Kind == HistoryPlayerActionKind.ActivateTitanAbility && a.SourceId == titan.Id),
            "history records the Titan action as ActivateTitanAbility");

        // Turn 2: the action refreshes; Shape the Stars is the only unused ability with a target (the friendly 6-Cost minion).
        End(g); End(g);
        Check(g.CurrentPlayer == p && titan.NumAttacksThisTurn == 0 && !titan.IsExhausted && TitanRules.CanActivate(p, titan),
            "next turn refreshes the action and allows the second ability");
        Activate(g, titan.Id);
        Check(Offers(g).Select(id => g.IdEntityDic[id].Card.Id).SequenceEqual(new[] { AmanT }),
            "turn 2: Shape the Stars is the only unused ability with a legal target");
        PickAbility(g, AmanT);
        Check(Offers(g).SequenceEqual(new[] { summoned6.Id }), "Shape offers only the friendly non-Titan minion, not the Titan itself");
        Pick(g, summoned6.Id);
        Check(HasPending(g), "Shape triggers the after-ability Discover");
        Pick(g, FirstOffer(g));
        var copy = p.BoardZone.Single(m => m.Card.Id == summoned6.Card.Id && m.Id != summoned6.Id);
        Check(copy.Controller == p && copy.AttackDamage == summoned6.AttackDamage + 2 && copy.Health == summoned6.Health + 2
            && copy.AppliedEnchantments?.Any(e => e.Card.Id == AmanE) == true, "Shape copy has +2/+2 from TTN_429e");
        Check(p.BoardZone.Count == 3 && TitanRules.UsedAbilities(titan) == 5 && titan.NumAttacksThisTurn == 1 && titan.IsExhausted,
            "turn 2 Shape spent slot 0 and the action");
        End(g); End(g);
        Check(!TitanRules.CanActivate(p, titan) && !p.Options().OfType<ActivateTitanAbilityTask>().Any()
            && TitanRules.BlocksAttack(titan) && !titan.CanAttack,
            "abilities left with no legal targets: the Titan can neither use an ability nor attack");

        // Two enemy minions appear: Strike from History becomes the only unused ability with targets.
        var victim1 = Place(p.Opponent, Ogre);
        var victim2 = Place(p.Opponent, Croc);
        Check(TitanRules.CanActivate(p, titan), "Strike from History becomes available when two enemy minions exist");
        Activate(g, titan.Id);
        Check(Offers(g).Select(id => g.IdEntityDic[id].Card.Id).SequenceEqual(new[] { AmanT2 }), "turn 3: only Strike from History is offered");
        PickAbility(g, AmanT2);
        Check(Offers(g).SequenceEqual(new[] { victim1.Id, victim2.Id }), "Strike asks for two enemy minions one at a time");
        Pick(g, victim1.Id);
        Check(Offers(g).SequenceEqual(new[] { victim2.Id }), "the second enemy pick excludes the first");
        Pick(g, victim2.Id);
        Check(HasPending(g), "Strike triggers the after-ability Discover");
        Pick(g, FirstOffer(g));
        Check(victim1[GameTag.ZONE] == (int)Zone.REMOVEDFROMGAME && victim2[GameTag.ZONE] == (int)Zone.REMOVEDFROMGAME && p.Opponent.BoardZone.Count == 0,
            "Strike removed both enemies from the game");
        Check(TitanRules.AllAbilitiesUsed(titan) && !TitanRules.BlocksAttack(titan) && TitanRules.HasAbilities(titan),
            "all three used: abilities no longer block attacks");
        Check(!titan.CanAttack && AttackOptionSources(g).All(id => id != titan.Id), "the action spent on the last ability cannot also attack this turn");
        End(g); End(g);
        Check(titan.CanAttack && AttackOptionSources(g).Contains(titan.Id), "next turn the all-abilities-used Titan can attack normally");
        Check(AttackCounter.ThisTurn(p) >= titan.AttackDamage, "attack counter counts the Titan after all abilities are used");
        int enemyDamage = p.Opponent.Hero.Damage;
        AttackWithOption(g, titan, p.Opponent.Hero);
        Check(p.Opponent.Hero.Damage == enemyDamage + titan.AttackDamage && titan.NumAttacksThisTurn == 1 && titan.IsExhausted,
            "the Titan attacked for its Attack");

        // Summoned rather than played: still immediate ability access (effective Charge without the keyword).
        var g2 = NewGame();
        var q = g2.Player1;
        var summoned = Core2026Proof.Summon(q, Aman);
        Check(summoned.IsExhausted && TitanRules.CanActivate(q, summoned) && q.Options().OfType<ActivateTitanAbilityTask>().Any(t => t.Source.Id == summoned.Id),
            "a summoned Titan ignores summoning sickness for ability use");

        // Windfury: two abilities in one turn; with one ability left, the last ability and an attack fit in one turn.
        var wf = NewGame(CardClass.DRUID, CardClass.MAGE, 37, p1Hand: Enumerable.Repeat(Yeti, 6).ToArray());
        var w = wf.Player1;
        var eonarW = Play(wf, w, Eonar);
        eonarW.HasWindfury = true;
        Check(CombatRules.AttackLimit(eonarW) == 2, "Windfury grants a second action");
        Activate(wf, eonarW.Id); PickAbility(wf, EonarT);
        Check(eonarW.NumAttacksThisTurn == 1 && !eonarW.IsExhausted && TitanRules.CanActivate(w, eonarW), "Windfury Titan can use a second ability");
        Activate(wf, eonarW.Id); PickAbility(wf, EonarT2);
        Check(eonarW.NumAttacksThisTurn == 2 && eonarW.IsExhausted && !TitanRules.CanActivate(w, eonarW) && w.BoardZone.Count(m => m.Card.Id == Ancient) == 2,
            "two abilities consume both Windfury actions; each summons an Ancient");
        End(wf); End(wf);
        Activate(wf, eonarW.Id); PickAbility(wf, EonarT3);
        Check(TitanRules.AllAbilitiesUsed(eonarW) && eonarW.NumAttacksThisTurn == 1 && !eonarW.IsExhausted && eonarW.CanAttack
            && AttackOptionSources(wf).Contains(eonarW.Id), "Windfury: the last ability can be followed by an attack in the same turn");
        AttackWithOption(wf, eonarW, w.Opponent.Hero);
        Check(w.Opponent.Hero.Damage == eonarW.AttackDamage && eonarW.NumAttacksThisTurn == 2 && eonarW.IsExhausted, "Windfury Titan's attack is its second action");

        // Mega-Windfury: three abilities then an attack, four actions in one turn.
        var mega = FixtureGame(CardClass.PRIEST, CardClass.MAGE);
        var m = mega.Player1;
        var megaTitan = Play(mega, m, Aman);
        megaTitan[GameTag.MEGA_WINDFURY] = 1;
        var megaAlly = Place(m, Yeti);
        var megaEnemy1 = Place(m.Opponent, Ogre);
        var megaEnemy2 = Place(m.Opponent, Croc);
        Check(CombatRules.AttackLimit(megaTitan) == 4, "Mega-Windfury grants four actions");
        Activate(mega, megaTitan.Id); PickAbility(mega, AmanT); Pick(mega, megaAlly.Id); Pick(mega, FirstOffer(mega));
        Activate(mega, megaTitan.Id); PickAbility(mega, AmanT2); Pick(mega, megaEnemy1.Id); Pick(mega, megaEnemy2.Id); Pick(mega, FirstOffer(mega));
        Activate(mega, megaTitan.Id); PickAbility(mega, AmanT3); Pick(mega, FirstOffer(mega));
        Check(megaTitan.NumAttacksThisTurn == 3 && !megaTitan.IsExhausted && TitanRules.AllAbilitiesUsed(megaTitan)
            && megaTitan.CanAttack && AttackOptionSources(mega).Contains(megaTitan.Id), "Mega-Windfury: three abilities then an attack in one turn");
        AttackWithOption(mega, megaTitan, m.Opponent.Hero);
        Check(m.Opponent.Hero.Damage == megaTitan.AttackDamage && megaTitan.NumAttacksThisTurn == 4 && megaTitan.IsExhausted,
            "Mega-Windfury: the fourth action is the attack");
    }

    // ------------------------------------------------------------------ TTN_429 阿曼苏尔

    private static void AmanThul()
    {
        AmanShapeAndDiscover();
        AmanEnemyTargetAndFullBoard();
        AmanStrikeFromHistory();
        AmanTargetAvailability();
        AmanVisionOfHeroesPool();
    }

    private static void AmanShapeAndDiscover()
    {
        var g = FixtureGame(CardClass.PRIEST, CardClass.MAGE, 37);
        var p = g.Player1;
        var titan = Play(g, p, Aman);
        var ally = Place(p, Yeti);
        var allyStealth = Place(p, Wisp);
        allyStealth.HasStealth = true;
        var e1 = Place(p.Opponent, Ogre);
        var e2 = Place(p.Opponent, Croc);
        var eStealth = Place(p.Opponent, Ogre); eStealth.HasStealth = true;
        var eImmune = Place(p.Opponent, Ogre); eImmune.IsImmune = true;
        var eElusive = Place(p.Opponent, Ogre); eElusive.CantBeTargetedByOpponents = true;
        var eTitan = Place(p.Opponent, Eonar);
        int titanId = titan.Id, allyId = ally.Id, allyStealthId = allyStealth.Id, e1Id = e1.Id, e2Id = e2.Id;

        // Pool side: the any-class Legendary filter includes Paladin/Shaman/Priest/Neutral but no TITAN (tag 2772).
        var candidates = OfflineCardPools.Candidates(g, CardClass.PRIEST, WildTitanBatch.LegendaryMinionAnyClass, 97103)
            .Select(c => c.Id).OrderBy(id => id, StringComparer.Ordinal).ToArray();
        Check(candidates.SequenceEqual(LegendaryPoolIds.OrderBy(id => id, StringComparer.Ordinal)),
            "any-class Legendary pool spans all classes and excludes synthetic TITANS rows");
        Check(candidates.Contains("CORE_EX1_383") && candidates.Contains("CORE_TRL_345") && candidates.Contains("CORE_EX1_198"),
            "any-class pool includes Paladin, Shaman and Priest Legendaries, not only the controller's class");
        Check(OfflineCardPools.Candidates(g, CardClass.MAGE, WildTitanBatch.LegendaryMinionAnyClass, 97103).Count == candidates.Length,
            "any-class Legendary Discover is independent of the controller's class");

        int handBefore = p.HandZone.Count;
        long drawsBefore = g.Random.DrawCount;
        PoolPilotProof.Resume(g, copy =>
        {
            var c = copy.CurrentPlayer;
            var body = (Minion)copy.IdEntityDic[titanId];
            Check(TryActivate(copy, titanId), "activation accepted on a resumed snapshot");
            Check(Offers(copy).Select(id => copy.IdEntityDic[id].Card.Id).SequenceEqual(new[] { AmanT, AmanT2, AmanT3 }),
                "all three abilities are offered in catalog order when each has a legal target");
            Pick(copy, OfferOf(copy, AmanT));
            Check(Offers(copy).SequenceEqual(new[] { allyId, allyStealthId, e1Id, e2Id }),
                "Shape offers targetable non-Titan minions only: friendly then enemy; friendly Stealth is targetable, enemy Stealth/Immune/Elusive and both Titans are not");
            Pick(copy, allyId);
            Check(HasPending(copy), "after Shape resolves, the after-ability Discover opens");
            var offers = Offers(copy).Select(id => copy.IdEntityDic[id].Card.Id).ToArray();
            Check(offers.Length == 3 && offers.Distinct().Count() == 3 && offers.All(LegendaryPoolIds.Contains),
                "Discover offers three distinct Legendary minions from any class, never a TITAN");
            Pick(copy, FirstOffer(copy));
        });
        Check(!HasPending(g), "the whole Shape + Discover chain completed");
        Check(TitanRules.UsedAbilities(titan) == 1 && titan.NumAttacksThisTurn == 1 && titan.IsExhausted, "Shape spent slot 0 and the turn's action");
        var copies = p.BoardZone.Where(m => m.Card.Id == Yeti && m.Id != allyId).ToArray();
        Check(copies.Length == 1, "Shape summoned exactly one copy of the chosen Yeti");
        var copyMinion = copies[0];
        Check(copyMinion.Controller == p && copyMinion.AttackDamage == ally.AttackDamage + 2 && copyMinion.Health == ally.Health + 2
            && copyMinion.AppliedEnchantments?.Any(e => e.Card.Id == AmanE && e.Card.Name == "Power of the Highfather") == true,
            "copy is ours, keeps the Yeti's state and has +2/+2 from TTN_429e");
        Check(p.BoardZone.Count == 4 && p.Opponent.BoardZone.Count == 6, "only our board gained the copy; the original and all enemies remain");
        Check(p.HandZone.Count == handBefore + 1 && LegendaryPoolIds.Contains(p.HandZone.Last().Card.Id),
            "after-ability Discover added the chosen Legendary minion to hand");
        Check(g.Random.DrawCount - drawsBefore == 3, "the Discover sampled three distinct offers from the six-card pool (three RNG draws)");
        Check(g.HistoryFacts.Query.PlayerActions().Any(a => a.Kind == HistoryPlayerActionKind.ActivateTitanAbility && a.SourceId == titanId),
            "history records one Titan activation");
        // A cloned/loaded state keeps the used mask and budget.
        var cloned = g.CloneExact(history: true);
        var clonedTitan = (Minion)cloned.IdEntityDic[titanId];
        Check(TitanRules.UsedAbilities(clonedTitan) == 1 && clonedTitan.NumAttacksThisTurn == 1 && clonedTitan.IsExhausted,
            "CloneExact preserves Titan used mask, action budget and exhaustion");
    }

    private static void AmanEnemyTargetAndFullBoard()
    {
        // Shape the Stars may copy an enemy non-Titan minion; the copy is summoned on our board.
        var g = FixtureGame(CardClass.PRIEST, CardClass.MAGE);
        var p = g.Player1;
        var titan = Play(g, p, Aman);
        var enemy = Place(p.Opponent, Ogre);
        enemy.Damage = 1;
        Activate(g, titan.Id);
        Check(Offers(g).Select(id => g.IdEntityDic[id].Card.Id).SequenceEqual(new[] { AmanT, AmanT3 }),
            "with one enemy non-Titan and no friendly non-Titan, Shape and Vision are offered; Strike needs two enemies");
        PickAbility(g, AmanT);
        Check(Offers(g).SequenceEqual(new[] { enemy.Id }), "the enemy minion is a legal Shape target");
        Pick(g, enemy.Id);
        Check(HasPending(g), "Shape on an enemy target still triggers Discover");
        Pick(g, FirstOffer(g));
        var copy = p.BoardZone.Single(m => m.Card.Id == Ogre);
        Check(copy.Controller == p && copy.AttackDamage == enemy.AttackDamage + 2 && copy.Health == enemy.Health + 2,
            "copy of an enemy Ogre is ours and has +2/+2");
        Check(p.BoardZone.Count == 2 && p.Opponent.BoardZone.Count == 1 && p.Opponent.BoardZone[0] == enemy,
            "the enemy original stays; the copy is on our board");

        // Full board: the ability is still usable and spent, the copy cannot be summoned, Discover still happens.
        var full = FixtureGame(CardClass.PRIEST, CardClass.MAGE, 41);
        var fp = full.Player1;
        var fullTitan = Play(full, fp, Aman);
        var friendlies = Enumerable.Range(0, 6).Select(_ => Place(fp, Yeti)).ToArray();
        var fullTarget = Place(fp.Opponent, Ogre);
        Check(fp.BoardZone.Count == 7, "fixture board is full");
        int fullHand = fp.HandZone.Count;
        Activate(full, fullTitan.Id);
        PickAbility(full, AmanT);
        Check(Offers(full).Take(6).SequenceEqual(friendlies.Select(m => m.Id)) && Offers(full).Last() == fullTarget.Id,
            "full board still offers all non-Titan targets");
        Pick(full, friendlies[0].Id);
        Check(HasPending(full), "full-board Shape still triggers the after-ability Discover");
        int fullChoice = FirstOffer(full);
        Pick(full, fullChoice);
        Check(fp.BoardZone.Count == 7 && fp.BoardZone.All(m => m.Id != fullChoice), "full board prevents the copy, no extra slot is created");
        Check(fp.HandZone.Count == fullHand + 1 && fp.HandZone.Any(c => c.Card.Id == full.IdEntityDic[fullChoice].Card.Id),
            "full-board Shape still discovers and adds a card");
        Check(TitanRules.UsedAbilities(fullTitan) == 1 && fullTitan.NumAttacksThisTurn == 1, "full-board Shape still spends the ability and action");
    }

    private static void AmanStrikeFromHistory()
    {
        var g = FixtureGame(CardClass.PRIEST, CardClass.MAGE);
        var p = g.Player1;
        var titan = Play(g, p, Aman);
        var ally = Place(p, Yeti);
        var deathrattle = Place(p.Opponent, "EX1_556"); // 2/1 Deathrattle: draw a card
        var ogre = Place(p.Opponent, Ogre);
        var enemyTitan = Place(p.Opponent, Eonar);
        var wisp = Place(p.Opponent, Wisp);
        var stealth = Place(p.Opponent, Ogre); stealth.HasStealth = true;
        int handBefore = p.HandZone.Count;
        Activate(g, titan.Id);
        Check(Offers(g).Select(id => g.IdEntityDic[id].Card.Id).SequenceEqual(new[] { AmanT, AmanT2, AmanT3 }),
            "Strike is offered alongside Shape and Vision when two enemy minions are targetable");
        PickAbility(g, AmanT2);
        Check(Offers(g).SequenceEqual(new[] { deathrattle.Id, ogre.Id, enemyTitan.Id, wisp.Id }),
            "Strike offers only targetable enemy minions, including an enemy Titan, excluding our minion and the Stealthed enemy");
        Pick(g, deathrattle.Id);
        Check(Offers(g).SequenceEqual(new[] { ogre.Id, enemyTitan.Id, wisp.Id }), "second Strike pick excludes the first target");
        Pick(g, ogre.Id);
        Check(HasPending(g), "Strike triggers the after-ability Discover");
        Check(deathrattle[GameTag.ZONE] == (int)Zone.REMOVEDFROMGAME && ogre[GameTag.ZONE] == (int)Zone.REMOVEDFROMGAME,
            "both chosen minions are in REMOVEDFROMGAME");
        Check(!p.Opponent.GraveyardZone.Contains(deathrattle) && !p.Opponent.GraveyardZone.Contains(ogre),
            "removed minions are not dead and do not enter the graveyard");
        Check(p.Opponent.BoardZone.Contains(enemyTitan) && p.Opponent.BoardZone.Contains(wisp) && p.Opponent.BoardZone.Contains(stealth),
            "unchosen enemies remain on the board");
        Check(p.BoardZone.Contains(ally) && p.BoardZone.Contains(titan), "our board is untouched");
        Check(p.HandZone.Count == handBefore, "removing the Deathrattle minion from the game did not trigger its Deathrattle");
        Check(TitanRules.UsedAbilities(titan) == 2 && titan.NumAttacksThisTurn == 1, "Strike spent slot 1 and the action");
        Pick(g, FirstOffer(g));
        Check(!HasPending(g) && p.HandZone.Count == handBefore + 1, "Strike's after-ability Discover adds one Legendary minion");

        // Snapshot/clone mid two-target selection: first pick freeze, second pick excludes it, removal and Discover resume.
        var r = FixtureGame(CardClass.PRIEST, CardClass.MAGE, 53);
        var rp = r.Player1;
        var rtitan = Play(r, rp, Aman);
        var t1 = Place(rp.Opponent, Ogre);
        var t2 = Place(rp.Opponent, Croc);
        var t3 = Place(rp.Opponent, Wisp);
        int rtId = rtitan.Id, t1Id = t1.Id, t2Id = t2.Id, t3Id = t3.Id;
        int rHand = rp.HandZone.Count;
        PoolPilotProof.Resume(r, copy =>
        {
            Check(TryActivate(copy, rtId), "activation accepted on resumed snapshot");
            Pick(copy, OfferOf(copy, AmanT2));
            Check(Offers(copy).SequenceEqual(new[] { t1Id, t2Id, t3Id }), "first Strike pick offers all three enemies");
            Pick(copy, t1Id);
            Check(Offers(copy).SequenceEqual(new[] { t2Id, t3Id }), "resumed second Strike pick excludes the first");
            Pick(copy, t2Id);
            Check(HasPending(copy), "resumed Strike reaches Discover");
            Pick(copy, FirstOffer(copy));
        });
        Check(t1[GameTag.ZONE] == (int)Zone.REMOVEDFROMGAME && t2[GameTag.ZONE] == (int)Zone.REMOVEDFROMGAME && t3.Zone.Type == Zone.PLAY && t3.Controller == rp.Opponent
            && rp.HandZone.Count == rHand + 1 && !HasPending(r), "resumed Strike removed both targets and completed Discover");
    }

    private static void AmanTargetAvailability()
    {
        // Only an enemy Titan and a Stealthed enemy exist: Shape has no non-Titan target and Strike has fewer than two.
        var g = FixtureGame(CardClass.PRIEST, CardClass.MAGE);
        var p = g.Player1;
        var titan = Play(g, p, Aman);
        var enemyTitan = Place(p.Opponent, Eonar);
        var stealth = Place(p.Opponent, Ogre); stealth.HasStealth = true;
        Check(TitanRules.ShapeTheStarsTargets(p).Length == 0 && TitanRules.StrikeTargets(p).Length == 1,
            "Shape ignores Titans; Strike has only one legal enemy (the enemy Titan)");
        Activate(g, titan.Id);
        Check(Offers(g).Select(id => g.IdEntityDic[id].Card.Id).SequenceEqual(new[] { AmanT3 }),
            "only the targetless Vision of Heroes is offered");
        PickAbility(g, AmanT3);
        int visionCard = FirstOffer(g);
        Pick(g, visionCard);
        var summoned = p.BoardZone.Single(m => m.Id != titan.Id);
        Generic.RemoveMinionFromGame(summoned);
        g.AuraUpdate();
        End(g); End(g);
        Check(!p.Options().OfType<ActivateTitanAbilityTask>().Any() && !TitanRules.CanActivate(p, titan),
            "with Vision used and no other legal targets the Titan cannot act");
        Check(TitanRules.BlocksAttack(titan) && !titan.CanAttack && AttackOptionSources(g).All(id => id != titan.Id),
            "unused abilities without legal targets still block attacking");
        // A second enemy Titan: two targetable enemies unlock Strike, while Shape still has no non-Titan target.
        Place(p.Opponent, Aman);
        Check(TitanRules.ShapeTheStarsTargets(p).Length == 0 && TitanRules.StrikeTargets(p).Length == 2 && TitanRules.CanActivate(p, titan),
            "two enemy Titans unlock Strike from History; Shape still ignores Titans and the Stealthed Ogre");
        Activate(g, titan.Id);
        Check(Offers(g).Select(id => g.IdEntityDic[id].Card.Id).SequenceEqual(new[] { AmanT2 }), "only Strike from History is offered when the only non-Titan enemy is Stealthed");
    }

    private static void AmanVisionOfHeroesPool()
    {
        // Six-Cost pool: only the four fixture 6-Cost minions, never a 5/7/8-Cost Legendary or a TITAN. Colossal bodies
        // are excluded by the Summon destination rule; the catalog has no Colossal in this fixture, asserted via candidates.
        foreach (int seed in new[] { 37, 41, 53, 67 })
        {
            var g = FixtureGame(CardClass.PRIEST, CardClass.MAGE, seed);
            var p = g.Player1;
            var candidates = OfflineCardPools.Candidates(g, CardClass.PRIEST, WildTitanBatch.SixCostMinion, 97103, PoolDestination.Summon)
                .Select(c => c.Id).OrderBy(id => id, StringComparer.Ordinal).ToArray();
            Check(candidates.SequenceEqual(SixCostFixtureIds.OrderBy(id => id, StringComparer.Ordinal)),
                "Vision pool is exactly the legal 6-Cost minions");
            var titan = Play(g, p, Aman);
            long drawsBefore = g.Random.DrawCount;
            Activate(g, titan.Id);
            PickAbility(g, AmanT3);
            var summoned = p.BoardZone.Single(m => m.Id != titan.Id);
            Check(SixCostFixtureIds.Contains(summoned.Card.Id) && summoned.Cost == 6, "seed " + seed + ": summoned a random 6-Cost minion");
            Check(summoned.HasTaunt && summoned.HasLifeSteal && summoned[GameTag.TAUNT] == 1 && summoned[GameTag.LIFESTEAL] == 1,
                "seed " + seed + ": summoned minion has Taunt and Lifesteal");
            Check(summoned.Health == summoned.Card.Health && summoned.Damage == 0, "seed " + seed + ": summoned at full Health");
            Check(g.Random.DrawCount - drawsBefore == 4, "seed " + seed + ": one draw for the 6-Cost pick and three for the after-ability Discover");
            Check(HasPending(g), "after Vision resolves, Discover is pending");
            int chosen = FirstOffer(g);
            Pick(g, chosen);
            Check(p.HandZone.Any(c => c.Card.Id == g.IdEntityDic[chosen].Card.Id) && p.HandZone.Count == 1,
                "seed " + seed + ": Discover added the chosen Legendary minion to hand");
        }

        // Full board: Vision spends the ability but summons nothing; it consumes no random pick, and Discover still resolves.
        var full = FixtureGame(CardClass.PRIEST, CardClass.MAGE, 71);
        var fp = full.Player1;
        var fullTitan = Play(full, fp, Aman);
        for (int i = 0; i < 6; i++) Place(fp, Yeti);
        long fullDraws = full.Random.DrawCount;
        Activate(full, fullTitan.Id);
        PickAbility(full, AmanT3);
        Check(fp.BoardZone.Count == 7 && HasPending(full), "full board: no 6-Cost minion summoned, Discover still pending");
        Check(full.Random.DrawCount - fullDraws == 3, "full board: Vision consumed no random pick, only the three Discover draws");
        int offer = FirstOffer(full);
        Pick(full, offer);
        Check(fp.HandZone.Count == 1 && fp.HandZone.Single().Card.Id == full.IdEntityDic[offer].Card.Id, "full-board Vision still gives the Discover card");
        Check(TitanRules.UsedAbilities(fullTitan) == 4 && fullTitan.NumAttacksThisTurn == 1, "full-board Vision still spent the ability");
    }

    // ------------------------------------------------------------------ TTN_903 生命的缚誓者艾欧娜尔

    private static void EonarCards()
    {
        // TTN_903t 自行生长: fills the hand from the top of the deck, costs no mana, then summons the Ancient.
        var g = NewGame(CardClass.DRUID, CardClass.MAGE, 37,
            p1Hand: Enumerable.Repeat(Yeti, 6).ToArray(),
            p1Deck: new[] { Wisp, Wisp, Wisp, Wisp, Croc, Croc, Croc, Croc, Croc, Croc, Croc, Croc });
        var p = g.Player1;
        var titan = Play(g, p, Eonar);
        Check(titan.Zone.Type == Zone.PLAY && titan.Controller == p && p.BoardZone.Count == 1 && p.HandZone.Count == 6 && p.DeckZone.Count == 12 && p.UsedMana == 10,
            "Eonar is played for 10; no Ancient is summoned merely by playing it");
        p.UsedMana = 5; // abilities cost no mana
        long drawsBefore = g.Random.DrawCount;
        Activate(g, titan.Id);
        Check(Offers(g).Select(id => g.IdEntityDic[id].Card.Id).SequenceEqual(new[] { EonarT, EonarT2, EonarT3 }),
            "Eonar offers its three abilities in catalog order");
        PickAbility(g, EonarT);
        Check(p.HandZone.Count == 10 && p.DeckZone.Count == 8 && p.HandZone.Count(c => c.Card.Id == Wisp || c.Card.Id == Croc) == 4,
            "Spontaneous Growth drew four cards from the top until the hand was full");
        Check(p.UsedMana == 5, "using a Titan ability costs no mana");
        Check(p.HandZone.Count(c => c.Card.Id == Yeti) == 6, "the six cards already in hand stayed there");
        var ancient = p.BoardZone.SingleOrDefault(m => m.Card.Id == Ancient);
        Check(ancient != null && ancient.Card.AssetId == 97457 && ancient.Card.Name == "Timeless Ancient"
            && ancient.AttackDamage == 5 && ancient.Health == 5 && ancient.HasTaunt && ancient.Controller == p && ancient.Zone.Type == Zone.PLAY,
            "after-ability trigger summoned the 5/5 Taunt Ancient 永恒古树");
        Check(TitanRules.UsedAbilities(titan) == 1 && titan.NumAttacksThisTurn == 1 && titan.IsExhausted && !TitanRules.CanActivate(p, titan),
            "Growth spent slot 0 and the turn's action; the action is not refreshed after the ability");

        // Full hand: draws nothing, Ancient still arrives.
        var fullHand = NewGame(CardClass.DRUID, CardClass.MAGE, 37, p1Hand: Enumerable.Repeat(Yeti, 6).ToArray());
        var fh = fullHand.Player1;
        var fhTitan = Play(fullHand, fh, Eonar);
        while (fh.HandZone.Count < 10) AddHand(fh, Yeti);
        int fhDeck = fh.DeckZone.Count; long fhDraws = fullHand.Random.DrawCount;
        Activate(fullHand, fhTitan.Id); PickAbility(fullHand, EonarT);
        Check(fh.HandZone.Count == 10 && fh.DeckZone.Count == fhDeck && fullHand.Random.DrawCount == fhDraws,
            "Spontaneous Growth with a full hand draws nothing");
        Check(fh.BoardZone.Any(m => m.Card.Id == Ancient), "full hand still summons the Ancient");

        // Empty deck: the shared DrawUntilHandFull helper stops at an empty deck (same rule as Tick and Tock and
        // Titanographer Osk's Spontaneous Growth copy); no fatigue is taken and the Ancient is still summoned.
        var empty = NewGame(CardClass.DRUID, CardClass.MAGE, 37, p1Hand: Enumerable.Repeat(Yeti, 6).ToArray(), p1Deck: Array.Empty<string>());
        var ep = empty.Player1;
        var emptyTitan = Play(empty, ep, Eonar);
        Check(ep.DeckZone.Count == 0 && ep.HandZone.Count == 6, "empty-deck fixture");
        long emptyDraws = empty.Random.DrawCount;
        Activate(empty, emptyTitan.Id); PickAbility(empty, EonarT);
        Check(ep.HandZone.Count == 6 && ep.DeckZone.Count == 0 && ep.Hero.Damage == 0 && ep.Hero.Fatigue == 0
            && empty.Random.DrawCount == emptyDraws, "empty deck stops the draw loop without fatigue (shared engine rule)");
        Check(ep.BoardZone.Any(m => m.Card.Id == Ancient), "empty deck still summons the Ancient");

        // TTN_903t2 丰饶收获: restores Health to full; Armor is untouched and the Ancient is summoned.
        var harvest = NewGame(CardClass.DRUID, CardClass.MAGE, 37);
        var hp = harvest.Player1;
        var harvestTitan = Play(harvest, hp, Eonar);
        hp.Hero.Damage = 12; hp.Hero.Armor = 3;
        Activate(harvest, harvestTitan.Id); PickAbility(harvest, EonarT2);
        Check(hp.Hero.Damage == 0 && hp.Hero.Health == 30 && hp.Hero.Armor == 3, "Bountiful Harvest restored the hero to 30 Health and kept Armor");
        Check(hp.BoardZone.Any(m => m.Card.Id == Ancient) && TitanRules.UsedAbilities(harvestTitan) == 2, "Harvest summoned the Ancient and spent slot 1");
        var healthy = NewGame(CardClass.DRUID, CardClass.MAGE, 37);
        var hhp = healthy.Player1;
        var healthyTitan = Play(healthy, hhp, Eonar);
        Activate(healthy, healthyTitan.Id); PickAbility(healthy, EonarT2);
        Check(hhp.Hero.Damage == 0 && hhp.Hero.Health == 30 && hhp.BoardZone.Any(m => m.Card.Id == Ancient),
            "Harvest at full Health is usable, changes nothing and still summons the Ancient");

        // TTN_903t3 繁茂似锦: clears used Mana Crystals; temporary Mana stays; the Ancient is summoned.
        var flourish = NewGame(CardClass.DRUID, CardClass.MAGE, 37);
        var fp = flourish.Player1;
        var flourishTitan = Play(flourish, fp, Eonar);
        fp.BaseMana = 10; fp.UsedMana = 7; fp.TemporaryMana = 2;
        Check(fp.RemainingMana == 5, "fixture mana before Flourish: 10 + 2 temporary - 7 used = 5");
        Activate(flourish, flourishTitan.Id); PickAbility(flourish, EonarT3);
        Check(fp.UsedMana == 0 && fp.TemporaryMana == 2 && fp.RemainingMana == 12,
            "Flourish refreshed all used Mana Crystals, preserving temporary Mana");
        Check(fp.BoardZone.Any(m => m.Card.Id == Ancient) && TitanRules.UsedAbilities(flourishTitan) == 4, "Flourish summoned the Ancient and spent slot 2");

        // Each ability once, one per turn; full board loses only the Ancient; after all three the Titan attacks on a later turn.
        var g2 = NewGame(CardClass.DRUID, CardClass.MAGE, 37, p1Hand: Enumerable.Repeat(Yeti, 6).ToArray());
        var q = g2.Player1;
        var t2 = Play(g2, q, Eonar);
        var friends = Enumerable.Range(0, 6).Select(_ => Place(q, Yeti)).ToArray();
        Check(q.BoardZone.Count == 7, "Eonar board is full");
        Activate(g2, t2.Id);
        Check(Offers(g2).Select(id => g2.IdEntityDic[id].Card.Id).SequenceEqual(new[] { EonarT, EonarT2, EonarT3 }), "turn 1: all three abilities offered");
        PickAbility(g2, EonarT);
        Check(q.HandZone.Count == 10 && q.BoardZone.Count == 7 && !q.BoardZone.Any(m => m.Card.Id == Ancient),
            "full board: drawing still fills the hand, the Ancient cannot be summoned and no slot is stolen");
        End(g2); End(g2);
        Activate(g2, t2.Id);
        Check(Offers(g2).Select(id => g2.IdEntityDic[id].Card.Id).SequenceEqual(new[] { EonarT2, EonarT3 }),
            "turn 2: Growth was used once and is no longer offered");
        q.Hero.Damage = 9; q.UsedMana = 6;
        PickAbility(g2, EonarT2);
        Check(q.Hero.Damage == 0 && q.HandZone.Count == 10 && q.BoardZone.Count == 7 && !q.BoardZone.Any(m => m.Card.Id == Ancient) && q.UsedMana == 6,
            "full board: Harvest still heals and costs no mana, the Ancient still cannot enter");
        End(g2); End(g2);
        Generic.RemoveMinionFromGame(friends[0]);
        g2.AuraUpdate();
        Check(q.BoardZone.Count == 6, "one board slot freed before the third ability");
        Activate(g2, t2.Id);
        Check(Offers(g2).Select(id => g2.IdEntityDic[id].Card.Id).SequenceEqual(new[] { EonarT3 }), "turn 3: only the unused Flourish is offered");
        q.UsedMana = 8;
        PickAbility(g2, EonarT3);
        Check(q.UsedMana == 0 && q.BoardZone.Count == 7 && q.BoardZone.Count(m => m.Card.Id == Ancient) == 1,
            "freed slot: Flourish refreshes the Mana and its after-ability fills the new slot with one Ancient");
        Check(TitanRules.AllAbilitiesUsed(t2) && !TitanRules.BlocksAttack(t2) && !t2.CanAttack && t2.IsExhausted,
            "after the third ability the action is spent; attack becomes available next turn");
        End(g2); End(g2);
        Check(t2.CanAttack && AttackOptionSources(g2).Contains(t2.Id), "turn 4: Eonar can attack");
        AttackWithOption(g2, t2, q.Opponent.Hero);
        Check(q.Opponent.Hero.Damage == 5 && t2.NumAttacksThisTurn == 1, "Eonar attacked for 5");
    }

    private static void CopyLifecycleAndHistory()
    {
        // --- Silence before acting: abilities gone; summoning sickness remains because the bundled Charge is gone.
        {
            var g = FixtureGame(CardClass.PRIEST, CardClass.MAGE);
            var p = g.Player1;
            var titan = Play(g, p, Aman);
            titan.Silence();
            Check(!TitanRules.HasAbilities(titan) && !TitanRules.BlocksAttack(titan) && TitanRules.UsedAbilities(titan) == 0,
                "Silence removes Titan abilities and the attack block");
            Check(titan.IsExhausted && !titan.CanAttack && !AttackOptionSources(g).Contains(titan.Id),
                "a Titan Silenced before acting has summoning sickness (the bundled Charge is gone)");
            Check(!p.Options().OfType<ActivateTitanAbilityTask>().Any(), "a Silenced Titan offers no activation");
            End(g); End(g);
            Check(titan.CanAttack && AttackOptionSources(g).Contains(titan.Id), "next turn the Silenced Titan can attack as a regular minion");
            AttackWithOption(g, titan, p.Opponent.Hero);
            Check(p.Opponent.Hero.Damage == 3, "Silenced Aman'Thul attacked for 3");
        }

        // --- Silence after using an ability on a normal Titan: already took its action, cannot attack that turn.
        {
            var g = FixtureGame(CardClass.PRIEST, CardClass.MAGE);
            var p = g.Player1;
            var titan = Play(g, p, Aman);
            Activate(g, titan.Id); PickAbility(g, AmanT3); Pick(g, FirstOffer(g));
            titan.Silence();
            Check(!TitanRules.HasAbilities(titan) && !titan.CanAttack && !AttackOptionSources(g).Contains(titan.Id),
                "used ability then Silenced: no abilities and no attack this turn");
            Check(!p.Options().OfType<ActivateTitanAbilityTask>().Any(), "no activation option after Silence");
            End(g); End(g);
            Check(titan.CanAttack && AttackOptionSources(g).Contains(titan.Id), "next turn the Silenced Titan can attack");
        }

        // --- Windfury Titan: one ability, then Silence strips both abilities and Windfury; no action is left this turn.
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE, 37, p1Hand: Enumerable.Repeat(Yeti, 6).ToArray());
            var p = g.Player1;
            var titan = Play(g, p, Eonar);
            titan.HasWindfury = true;
            Activate(g, titan.Id); PickAbility(g, EonarT);
            Check(titan.NumAttacksThisTurn == 1 && !titan.IsExhausted, "Windfury Titan has one action left after one ability");
            titan.Silence();
            Check(!TitanRules.HasAbilities(titan) && !titan.HasWindfury && !titan.CanAttack && titan.IsExhausted
                && !AttackOptionSources(g).Contains(titan.Id),
                "Silence strips Windfury too: after one ability the Titan has no action left and cannot attack this turn");
            End(g); End(g);
            Check(titan.CanAttack && AttackOptionSources(g).Contains(titan.Id), "next turn the Silenced Titan attacks as a regular minion");
            AttackWithOption(g, titan, p.Opponent.Hero);
            Check(p.Opponent.Hero.Damage == 5 && titan.NumAttacksThisTurn == 1 && titan.IsExhausted, "next turn it attacked for 5 once");
        }

        // --- Frozen Titan skips its next action and thaws at the end of a turn it did not act in.
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE, 37, p1Hand: Enumerable.Repeat(Yeti, 6).ToArray());
            var p = g.Player1;
            var titan = Play(g, p, Eonar);
            titan.IsFrozen = true;
            Check(!TitanRules.CanActivate(p, titan) && !p.Options().OfType<ActivateTitanAbilityTask>().Any() && !AttackOptionSources(g).Contains(titan.Id),
                "Frozen Titan cannot use an ability or attack");
            End(g);
            Check(!titan.IsFrozen, "a Frozen Titan that did not act thaws at the end of its controller's turn");
            End(g);
            Check(TitanRules.CanActivate(p, titan), "next turn it can act");
            Activate(g, titan.Id);
            Check(Offers(g).Length == 3, "all three abilities available after thaw");
            PickAbility(g, EonarT);
            titan.IsFrozen = true;
            End(g);
            Check(titan.IsFrozen, "a Titan that already acted this turn stays Frozen (it skips its next action)");
            End(g);
            Check(titan.IsFrozen && !TitanRules.CanActivate(p, titan), "on its next turn the Frozen Titan still cannot act");
            End(g);
            Check(!titan.IsFrozen, "after skipping that action it thaws at end of turn");
            End(g);
            Check(TitanRules.CanActivate(p, titan) && TitanRules.UsedAbilities(titan) == 1, "the skipped turn did not spend an ability");
        }

        // --- Can't attack disables voluntary ability use (Annoying Fan rule).
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE, 37, p1Hand: Enumerable.Repeat(Yeti, 6).ToArray());
            var p = g.Player1;
            var titan = Play(g, p, Eonar);
            titan.CantAttack = true;
            Check(!TitanRules.CanActivate(p, titan) && !p.Options().OfType<ActivateTitanAbilityTask>().Any(), "Can't attack disables Titan ability use");
            titan.CantAttack = false;
            Check(TitanRules.CanActivate(p, titan) && p.Options().OfType<ActivateTitanAbilityTask>().Any(), "restoring attack permission restores abilities");
        }

        // --- Returned to hand: base definition again; replay has all three abilities and a fresh summon-turn action.
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE, 37, p1Hand: Enumerable.Repeat(Yeti, 6).ToArray());
            var p = g.Player1;
            var titan = Play(g, p, Eonar);
            Activate(g, titan.Id); PickAbility(g, EonarT2);
            Check(TitanRules.UsedAbilities(titan) == 2 && p.BoardZone.Any(m => m.Card.Id == Ancient) && p.HandZone.Count == 6,
                "Eonar used Harvest before being returned (hand has room)");
            new ReturnHandTask(EntityType.TARGET).Process(g, p, titan, titan);
            g.DeathProcessingAndAuraUpdate();
            Check(titan.Zone.Type == Zone.HAND && titan.Controller == p && TitanRules.UsedAbilities(titan) == 0 && titan.NumAttacksThisTurn == 0,
                "a Titan returned to hand reverts to its base definition (used mask 0, budget 0)");
            p.BaseMana = 10; p.UsedMana = 0; p.TemporaryMana = 0;
            var replay = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
                && ReferenceEquals(t.Source, titan) && t.ActionTarget == null);
            Check(replay != null && g.Process(replay), "the bounced Titan can be replayed");
            Check(TitanRules.UsedAbilities(titan) == 0 && TitanRules.CanActivate(p, titan), "replayed Titan has all abilities and summon-turn access again");
            Activate(g, titan.Id);
            Check(Offers(g).Select(id => g.IdEntityDic[id].Card.Id).SequenceEqual(new[] { EonarT, EonarT2, EonarT3 }),
                "all three abilities are offered again after replay");
        }

        // --- Transform: same definition starts fresh; transforming into a non-Titan removes abilities and the attack block.
        {
            var g = FixtureGame(CardClass.PRIEST, CardClass.MAGE);
            var p = g.Player1;
            var titan = Play(g, p, Aman);
            Activate(g, titan.Id); PickAbility(g, AmanT3); Pick(g, FirstOffer(g));
            Check(TitanRules.UsedAbilities(titan) == 4, "Vision used before the transform");
            Generic.ChangeEntityBlock(p, titan, Cards.FromId(Aman), true);
            g.DeathProcessingAndAuraUpdate();
            Check(titan.Card.Id == Aman && TitanRules.UsedAbilities(titan) == 0 && TitanRules.CanActivate(p, titan),
                "same-definition transform resets used abilities and attack/action state");
            Activate(g, titan.Id);
            Check(Offers(g).Select(id => g.IdEntityDic[id].Card.Id).SequenceEqual(new[] { AmanT, AmanT3 }),
                "same-definition transform resets the used mask (Vision is offered again); target-based availability still applies (no two enemies for Strike)");
            PickAbility(g, AmanT);
            var target = Offers(g).Single();
            Pick(g, target);
            Pick(g, FirstOffer(g));
            Check(TitanRules.UsedAbilities(titan) == 1, "the transformed Titan records its new ability use");
            Generic.ChangeEntityBlock(p, titan, Cards.FromId(Yeti), true);
            g.DeathProcessingAndAuraUpdate();
            Check(titan.Card.Id == Yeti && !TitanRules.HasAbilities(titan) && !TitanRules.BlocksAttack(titan)
                && !p.Options().OfType<ActivateTitanAbilityTask>().Any(t => t.Source.Id == titan.Id),
                "transforming into a non-Titan removes Titan abilities and the attack block");
            Check(!p.BoardZone.Any(m => m.Card.Id == Aman), "no Titan body remains after transforming into a Yeti");
        }

        // --- A dead Titan has no actions; a separate Titan body has its own used mask.
        {
            var g = FixtureGame(CardClass.PRIEST, CardClass.MAGE);
            var p = g.Player1;
            var titan = Play(g, p, Aman);
            Activate(g, titan.Id); PickAbility(g, AmanT3); Pick(g, FirstOffer(g));
            Core2026Proof.Kill(g, titan);
            Check(!p.BoardZone.Contains(titan), "the Titan died and left the board");
            Check(!p.Options().OfType<ActivateTitanAbilityTask>().Any(t => t.Source.Id == titan.Id) && !AttackOptionSources(g).Contains(titan.Id),
                "a dead Titan offers no ability or attack option");
            var fresh = Play(g, p, Aman);
            Check(fresh.Id != titan.Id && TitanRules.UsedAbilities(fresh) == 0 && TitanRules.CanActivate(p, fresh),
                "a second Titan body starts with an independent used mask");
        }

        // --- Generic.Copy: mask kept, own action budget, new body acts immediately and progresses only its own mask.
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE, 37, p1Hand: Enumerable.Repeat(Yeti, 6).ToArray());
            var p = g.Player1;
            var titan = Play(g, p, Eonar);
            Activate(g, titan.Id); PickAbility(g, EonarT);
            var copy = (Minion)Generic.Copy(p, p.Hero, titan, Zone.PLAY, preserveBoardMinionState: true);
            g.DeathProcessingAndAuraUpdate();
            Check(copy != null && copy.Id != titan.Id && copy.Controller == p && TitanRules.UsedAbilities(copy) == 1 && copy.NumAttacksThisTurn == 0,
                "Generic.Copy keeps the used-ability mask and gives the copy a fresh action budget");
            Check(TitanRules.CanActivate(p, copy) && p.Options().OfType<ActivateTitanAbilityTask>().Any(t => t.Source.Id == copy.Id),
                "a copied Titan with abilities left can act immediately this turn");
            Check(!TitanRules.CanActivate(p, titan), "the original stays exhausted");
            Activate(g, copy.Id);
            Check(Offers(g).Select(id => g.IdEntityDic[id].Card.Id).SequenceEqual(new[] { EonarT2, EonarT3 }),
                "the copy does not get the ability already used by the original");
            PickAbility(g, EonarT2);
            Check(TitanRules.UsedAbilities(copy) == 3 && TitanRules.UsedAbilities(titan) == 1 && p.BoardZone.Count(m => m.Card.Id == Ancient) == 2,
                "the copy's ability updates its own mask and summons its own Ancient");
            Check(copy.NumAttacksThisTurn == 1 && copy.IsExhausted && !TitanRules.CanActivate(p, copy), "the copy's first action spent its own single action");
        }

        // --- SummonCopyTask and Faceless Manipulator (TransformCopyTask) copy the used mask; a copy across controllers
        // gets a fresh budget for its new controller and advances only its own mask.
        {
            var g = FixtureGame(CardClass.PRIEST, CardClass.MAGE);
            var p = g.Player1;
            var titan = Play(g, p, Aman);
            Activate(g, titan.Id); PickAbility(g, AmanT3); Pick(g, FirstOffer(g));
            var summoned6 = p.BoardZone.Single(m => m.Card.Id != Aman);
            new SummonCopyTask(EntityType.TARGET).Process(g, p, titan, titan);
            g.DeathProcessingAndAuraUpdate();
            var copy = p.BoardZone.Single(m => m.Card.Id == Aman && m.Id != titan.Id);
            Check(TitanRules.UsedAbilities(copy) == 4 && copy.NumAttacksThisTurn == 0 && TitanRules.CanActivate(p, copy),
                "SummonCopyTask keeps the used-ability mask and the new copy can act immediately");
            Activate(g, copy.Id);
            Check(Offers(g).Select(id => g.IdEntityDic[id].Card.Id).SequenceEqual(new[] { AmanT }),
                "the summoned copy skips the already used Vision and can use Shape immediately");
            PickAbility(g, AmanT);
            Check(Offers(g).SequenceEqual(new[] { summoned6.Id }), "the copy's Shape may target the friendly non-Titan minion");
            Pick(g, summoned6.Id);
            Pick(g, FirstOffer(g));
            Check(TitanRules.UsedAbilities(copy) == 5 && TitanRules.UsedAbilities(titan) == 4, "the copy's Shape advanced only the copy's mask");

            var fg = NewGame(CardClass.DRUID, CardClass.MAGE, 37, p1Hand: Enumerable.Repeat(Yeti, 6).ToArray());
            var fp = fg.Player1;
            var feonar = Play(fg, fp, Eonar);
            Activate(fg, feonar.Id); PickAbility(fg, EonarT);
            while (fp.HandZone.Count >= 10) fp.SetasideZone.Add(fp.HandZone.Remove(fp.HandZone[0])); // room to add Faceless Manipulator
            PlayTarget(fg, fp, "EX1_564", feonar); // Faceless Manipulator
            var transformed = fp.BoardZone.Single(m => m.Card.Id == Eonar && m.Id != feonar.Id);
            Check(TitanRules.UsedAbilities(transformed) == 1 && transformed.NumAttacksThisTurn == 0 && TitanRules.CanActivate(fp, transformed),
                "Faceless Manipulator copies the used-ability mask and can act on the same turn");
            Activate(fg, transformed.Id);
            Check(Offers(fg).Select(id => fg.IdEntityDic[id].Card.Id).SequenceEqual(new[] { EonarT2, EonarT3 }),
                "the Faceless copy skips the used ability");
            PickAbility(fg, EonarT2);
            Check(TitanRules.UsedAbilities(transformed) == 3 && fp.BoardZone.Count(m => m.Card.Id == Ancient) == 2,
                "the Faceless copy's ability updates its own mask and summons its own Ancient");

            var cg = NewGame(CardClass.DRUID, CardClass.MAGE, 37);
            var cp = cg.Player1;
            var enemyEonar = Place(cp.Opponent, Eonar);
            enemyEonar[(GameTag)33140] = 3; // Growth and Harvest already used by the opponent
            PlayTarget(cg, cp, "EX1_564", enemyEonar);
            var crossCopy = cp.BoardZone.Single(m => m.Card.Id == Eonar);
            Check(crossCopy.Controller == cp && TitanRules.UsedAbilities(crossCopy) == 3 && TitanRules.CanActivate(cp, crossCopy),
                "copying an opponent's Titan keeps its used mask, on our side with a fresh action budget");
            Activate(cg, crossCopy.Id);
            Check(Offers(cg).Select(id => cg.IdEntityDic[id].Card.Id).SequenceEqual(new[] { EonarT3 }),
                "the copied enemy Titan can use only its remaining ability, for us");
            PickAbility(cg, EonarT3);
            Check(TitanRules.UsedAbilities(crossCopy) == 7 && cp.UsedMana == 0 && cp.BoardZone.Any(m => m.Card.Id == Ancient),
                "the opponent's Titan copy uses our mana pool and summons an Ancient for us");
        }

        // --- A copy of a Titan whose three abilities are used can attack immediately (bundled Charge, no action spent).
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE, 37, p1Hand: Enumerable.Repeat(Yeti, 6).ToArray());
            var p = g.Player1;
            var titan = Play(g, p, Eonar);
            Activate(g, titan.Id); PickAbility(g, EonarT);
            End(g); End(g);
            Activate(g, titan.Id); PickAbility(g, EonarT2);
            End(g); End(g);
            Activate(g, titan.Id); PickAbility(g, EonarT3);
            Check(TitanRules.AllAbilitiesUsed(titan) && !TitanRules.BlocksAttack(titan) && !titan.CanAttack && titan.IsExhausted,
                "the original used its third ability this turn and already spent its action");
            var copy = (Minion)Generic.Copy(p, p.Hero, titan, Zone.PLAY, preserveBoardMinionState: true);
            g.DeathProcessingAndAuraUpdate();
            Check(TitanRules.AllAbilitiesUsed(copy) && !copy.IsExhausted && copy.CanAttack && AttackOptionSources(g).Contains(copy.Id),
                "a copied all-abilities-used Titan can attack immediately (effective Charge, no actions spent)");
            AttackWithOption(g, copy, p.Opponent.Hero);
            Check(p.Opponent.Hero.Damage == 5 && copy.NumAttacksThisTurn == 1 && copy.IsExhausted, "the copied Titan attacked for 5");
        }

        // --- SaveSnapshot / LoadSnapshotWithPools: mask, action budget, hand and Ancient survive; both resume identically.
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE, 37, p1Hand: Enumerable.Repeat(Yeti, 6).ToArray());
            var p = g.Player1;
            var titan = Play(g, p, Eonar);
            Activate(g, titan.Id); PickAbility(g, EonarT);
            byte[] snapshot = g.SaveSnapshot();
            var loaded = Game.LoadSnapshotWithPools(snapshot, g.OfflinePools);
            var lt = (Minion)loaded.IdEntityDic[titan.Id];
            Check(TitanRules.UsedAbilities(lt) == 1 && lt.NumAttacksThisTurn == 1 && lt.IsExhausted && !TitanRules.CanActivate(loaded.Player1, lt),
                "snapshot round trip keeps used mask, action budget and exhaustion");
            Check(loaded.Player1.BoardZone.Count(m => m.Card.Id == Ancient) == 1 && loaded.Player1.HandZone.Count == 10,
                "snapshot round trip keeps the summoned Ancient and the filled hand");
            End(g); End(loaded); End(g); End(loaded);
            Check(Canonical.State(g) == Canonical.State(loaded), "original and loaded game stay canonically equal after two turn ends");
            Check(TitanRules.CanActivate(g.Player1, (Minion)g.IdEntityDic[titan.Id]) && TitanRules.CanActivate(loaded.Player1, lt),
                "both resume with a refreshed action and the remaining abilities");
        }
    }
}
