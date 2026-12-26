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
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;

// Special tail of the 37.2 catalog: the six non-set gaps toward "all cards work".
//
// BE_EVENT_104 最初的被腐蚀者 (The First Corrupted, dbf 132666): 3-mana Paladin Epic 2/4 minion.
//   Official zhCN text: "<b>战吼：</b>如果你在本牌在你手中时使用过法力值消耗更高的牌，<b>发现</b>一张来自过去的任意<b>已腐蚀</b>的牌。"
//   Official enUS text: "Battlecry: If you've played a higher Cost card while holding this, Discover any Corrupted card from the past."
//   The holding condition reuses the committed-play hook and cost comparison of the official Corrupt rule: a play whose
//   pre-payment cost is strictly greater than the held card's current cost stamps every BE_EVENT_104 still in hand; each
//   new hand entry clears the stamp. The Discover pool is the complete official 33-card set of printed CORRUPTED (tag
//   1551) cards, which is only possible because this batch now implements the two previously missing members:
//   DMF_105t Ring Toss (Corrupted) and SCH_199t26t Transfer Student (Corrupted).
//
// BG31_BOB 调酒师鲍勃 (Bob the Bartender, dbf 117723): 6-mana Neutral Legendary 4/5 minion.
//   Official zhCN text: "<b>战吼：</b>选择一项酒馆战棋绝技！" Official enUS: "Battlecry: Choose an action from the Battlegrounds!"
//   Four official 0-cost Neutral EVENT choice tokens (absent from the pinned facts export; rows added to
//   EventDefinitions from official 37.2.0.258741 data, DBF 117724..117727):
//     BG31_BOBt  冻结商店 / Freeze the Shop     - Freeze all enemy minions.
//     BG31_BOBt2 招募随从 / Recruit a Minion - Add a copy of an enemy minion to your hand. Your opponent gets 3 Coins.
//     BG31_BOBt3 刷新酒馆 / Refresh the Tavern  - Discover a 3-Cost minion. Refresh 3 Mana Crystals.
//     BG31_BOBt4 寻找三连 / Find a Triple       - Draw a minion. Get 2 copies of it.
//   Official targetingArrowText on BG31_BOB ("Choose an enemy minion to add a copy of it to your hand") makes the
//   Recruit a Minion target Bob's optional enemy-minion Battlecry target (required when an enemy minion exists).
//
// BE_EVENT_105 堕落的霍鲁萨斯 (Fallen Horusath, dbf 132665) - 6-mana Mage Epic 6/6 EVENT minion:
//   "Battlecry: If you've played an Old God this game, spin Yogg-Saron's Wheel of Fate." Old God = printed tag 4754
//   (exactly BE_009/BE_013/BE_017/BE_784 in the pinned facts); the condition reads the controller's committed plays.
//   DMF_004 尤格-萨隆，命运主宰 (Yogg-Saron, Master of Fate, dbf 60445) - 10-mana Neutral Legendary 7/5 DARKMOON_FAIRE
//   minion: "Battlecry: If you've cast 10 spells this game, spin the Wheel of Yogg-Saron." Both spin the same wheel:
//   one weighted roll (Rod of Roasting 5%, each other outcome 19%) then the chosen official 0-cost outcome token
//   DMF_004t1..t6 is cast for free: Mysterybox (random spell per completed spell cast this game), Hand of Fate (fill
//   hand with random spells, cost (0) this turn via DMF_188e2), Curse of Flesh (fill both boards with random minions,
//   give yours Rush), Mindflayer Goggles (take control of 3 random enemy minions), Devouring Hunger (destroy all other
//   minions, spinner gains their Attack and Health), Rod of Roasting (up to 60 random-target Pyroblasts; if both heroes
//   survive, the player who played Yogg-Saron wins).
internal static class SpecialTailProof
{
    private const string FirstCorrupted = "BE_EVENT_104";
    private const string RingTossCorrupted = "DMF_105t";
    private const string TransferStudentCorrupted = "SCH_199t26t";
    private const string Bob = "BG31_BOB";
    private const string FreezeShop = "BG31_BOBt";
    private const string RefreshTavern = "BG31_BOBt3";
    private const string FindTriple = "BG31_BOBt4";
    private const string Yeti = "CS2_182";
    private const string Croc = "CS2_120";
    private const string ArcaneIntellect = "CS2_023";
    private const string Wisp = "CS2_231";
    private const string Yogg = "DMF_004";
    private const string Horusath = "BE_EVENT_105";
    private const string OldGod = "BE_013";
    private const string Mysterybox = "DMF_004t1";
    private const string HandOfFate = "DMF_004t2";
    private const string CurseOfFlesh = "DMF_004t3";
    private const string MindflayerGoggles = "DMF_004t4";
    private const string DevouringHunger = "DMF_004t5";
    private const string RodOfRoasting = "DMF_004t6";
    private const string Pyroblast = "EX1_279";
    private const string Coin = "GAME_005";
    private const string Moonfire = "CS2_008";
    private const GameTag WheelSpinnerTag = (GameTag)34872;

    // Official 33-card corrupted pool (sorted DBF ids from facts/violet-hold-2026-09.json: tag 1551 == 1).
    private static readonly int[] CorruptedPoolDbfs =
    {
        61219, 61270, 61272, 61277, 61290, 61292, 61427, 61466, 61608, 61623, 61624, 61630, 61638, 61655,
        61666, 61667, 61668, 61671, 61675, 61678, 61688, 61848, 61976, 61981, 62001, 62039, 62074, 62076,
        62151, 63080, 63268, 64307, 102599
    };

    private static void Check(bool condition, string message) => Core2026Proof.Check(condition, "special-tail: " + message);

    internal static void Run()
    {
        RegistrationAndAdmission();
        WheelCatalog();
        CorruptedPool();
        FirstCorruptedHoldWindow();
        FirstCorruptedDiscover();
        CorruptedMembersPlayable();
        RingTossCorruptedSpell();
        BobChoiceAndTechniques();
        BobTokensDirect();
        YoggAndHorusathConditions();
        WheelOutcomes();
        Console.WriteLine("PASS special-tail: BE_EVENT_104 holding watcher + 33-card Corrupted Discover incl. DMF_105t/SCH_199t26t; "
            + "BG31_BOB four official technique tokens (Freeze/Recruit/Refresh/Find a Triple); BE_EVENT_105 Old God condition + DMF_004 10-spell condition + Wheel of Fate six outcomes/60-cap win");
    }

    // ------------------------------------------------------------------ harness

    private static Game NewGame(CardClass p1 = CardClass.MAGE, CardClass p2 = CardClass.MAGE, int seed = 37,
        string[] p1Hand = null, string[] p2Hand = null, string[] p1Board = null, string[] p2Board = null,
        string[] p1Deck = null, string[] p2Deck = null)
    {
        var config = new GameConfig
        {
            StartPlayer = 1,
            Player1HeroClass = p1,
            Player2HeroClass = p2,
            Player1Deck = Enumerable.Repeat(Cards.FromId(Yeti), 30).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId(Croc), 30).ToList(),
            Shuffle = false,
            SkipMulligan = true,
            SkipCoin = true,
            History = true,
            Logging = false,
            FormatType = FormatType.FT_WILD,
            PoolFormat = GenerationFormat.Wild,
            RandomSeed = seed,
        };
        var game = new Game(config);
        game.StartGame();
        foreach (var player in new[] { game.Player1, game.Player2 })
        {
            foreach (var card in player.HandZone.ToArray()) player.SetasideZone.Add(player.HandZone.Remove(card));
            foreach (var card in player.DeckZone.ToArray()) player.DeckZone.Remove(card);
        }
        foreach (string id in p1Hand ?? Array.Empty<string>()) AddToHand(game.Player1, id);
        foreach (string id in p2Hand ?? Array.Empty<string>()) AddToHand(game.Player2, id);
        foreach (string id in p1Board ?? Array.Empty<string>()) OnBoard(game.Player1, id);
        foreach (string id in p2Board ?? Array.Empty<string>()) OnBoard(game.Player2, id);
        foreach (string id in p1Deck ?? Array.Empty<string>()) game.Player1.DeckZone.Add(Entity.FromCard(game.Player1, Cards.FromId(id)));
        foreach (string id in p2Deck ?? Array.Empty<string>()) game.Player2.DeckZone.Add(Entity.FromCard(game.Player2, Cards.FromId(id)));
        return game;
    }

    private static IPlayable AddToHand(Controller player, string id)
    {
        var entity = Entity.FromCard(player, Cards.FromId(id));
        player.HandZone.Add(entity);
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

    private static IPlayable Play(Game game, Controller player, IPlayable card, ICharacter target = null)
    {
        GiveMana(player);
        var task = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == card.Id
            && (target == null ? t.Target == null : t.Target?.Id == target.Id));
        Check(task != null, "play option for " + card.Card.Id + (target != null ? " on " + target.Card.Id : "")
            + " (mana " + player.RemainingMana + "/" + player.BaseMana + ")");
        Check(game.Process(task), "play accepted for " + card.Card.Id);
        return card;
    }

    private static IPlayable Play(Game game, Controller player, string id, ICharacter target = null)
    {
        var card = player.HandZone.FirstOrDefault(c => c.Card.Id == id) ?? AddToHand(player, id);
        return Play(game, player, card, target);
    }

    private static int[] Offers(Controller owner)
    {
        Check(owner.Choice != null, "a pending choice exists for " + owner.Name);
        return owner.Choice.Choices.ToArray();
    }

    private static void Answer(Game game, int entityId) => PlayerDecisionProof.Answer(game, entityId);

    private static void EndTurn(Game game) => Check(game.Process(EndTurnTask.Any(game.CurrentPlayer)), "end turn accepted");

    // GetPendingDecisions() also reports the normal MAIN_ACTION Options decision when no choice is open; "no choice"
    // therefore means no SuspendedEffect/GeneralChoice decision is pending (the player's Choice is null).
    private static bool NoSuspended(Game game) => !game.GetPendingDecisions().Any(d =>
        d.Kind == DecisionKind.SuspendedEffect || d.Kind == DecisionKind.GeneralChoice);

    // ------------------------------------------------------------------ registration / printed data / admission

    private static void RegistrationAndAdmission()
    {
        // BE_EVENT_104 The First Corrupted: 3-mana Paladin Epic 2/4 EVENT minion.
        Card first = Cards.FromId(FirstCorrupted);
        Check(first != null && first.Id == FirstCorrupted && first.AssetId == 132666, "BE_EVENT_104 / dbf 132666 loaded");
        Check(first.Type == CardType.MINION && first.Cost == 3 && first.ATK == 2 && first.Health == 4
            && first.Class == CardClass.PALADIN && first.Rarity == Rarity.EPIC && (int)first.Set == 1941
            && first.Collectible && first[GameTag.BATTLECRY] == 1, "BE_EVENT_104 is the printed 3-mana 2/4 Paladin Epic Battlecry in EVENT");
        Check(first.Implemented && first.ExcludeFromLegacyRandomPools, "BE_EVENT_104 implemented and out of frozen legacy pools");
        Check(EffectModules.ByDbfId.TryGetValue(132666, out string firstModule) && firstModule == FirstCorrupted,
            "BE_EVENT_104 registered as effect module");
        Check(first.Power?.PowerTask is SuspendableTask { RecipeKey: "event/132666/v1" }, "BE_EVENT_104 carries its registered suspendable recipe");
        Check(WildCatalog.IsPrinting(first) && WildCatalog.IsConstructed(FirstCorrupted), "BE_EVENT_104 is a Wild printing and constructed-admitted");
        Check(Cards.IsFormatLegal(first, FormatType.FT_WILD) && !Cards.IsFormatLegal(first, FormatType.FT_STANDARD)
            && !OfflinePoolPolicy.Load().IsStandard(first) && !StandardSets.CollectibleIds.Contains(FirstCorrupted),
            "BE_EVENT_104 is Wild-legal only in the pinned 37.2 catalog (not Standard/pack pool)");

        // DMF_105t Ring Toss (Corrupted): 4-mana Mage Rare DARKMOON_FAIRE spell token, collectible=false, CORRUPTED=1.
        Card ring = Cards.FromId(RingTossCorrupted);
        Check(ring != null && ring.Id == RingTossCorrupted && ring.AssetId == 61292, "DMF_105t / dbf 61292 loaded");
        Check(ring.Name == "Ring Toss" && ring.Type == CardType.SPELL && ring.Cost == 4 && ring.Class == CardClass.MAGE
            && ring.Rarity == Rarity.RARE && (int)ring.Set == 1466 && !ring.Collectible
            && ring[(GameTag)1551] == 1, "DMF_105t is the printed 4-mana Mage Rare Corrupted Ring Toss token");
        Check(ring.Implemented && ring.ExcludeFromLegacyRandomPools, "DMF_105t implemented and out of frozen legacy pools");
        Check(EffectModules.ByDbfId.TryGetValue(61292, out string ringModule) && ringModule == RingTossCorrupted,
            "DMF_105t registered as effect module");
        Check(ring.Power?.PowerTask is DecisionSpellTask, "DMF_105t carries its registered Discover-and-cast recipe");
        Check(!WildCatalog.IsPrinting(ring) && !WildCatalog.IsConstructed(RingTossCorrupted) && !OfflinePoolPolicy.Load().IsStandard(ring),
            "DMF_105t is a non-collectible token (not a Wild/Standard deck card)");

        // SCH_199t26t Transfer Student (Corrupted): 2-mana Neutral Epic 4/4 SCHOLOMANCE minion, only "<b>已腐蚀</b>".
        Card student = Cards.FromId(TransferStudentCorrupted);
        Check(student != null && student.Id == TransferStudentCorrupted && student.AssetId == 64307,
            "SCH_199t26t / dbf 64307 loaded");
        Check(student.Name == "Transfer Student" && student.Type == CardType.MINION && student.Cost == 2
            && student.ATK == 4 && student.Health == 4 && student.Class == CardClass.NEUTRAL && student.Rarity == Rarity.EPIC
            && (int)student.Set == 1443 && !student.Collectible && student[(GameTag)1551] == 1,
            "SCH_199t26t is the printed 2-mana 4/4 Neutral Epic Corrupted Transfer Student token");
        Check(student.Implemented && student.ExcludeFromLegacyRandomPools, "SCH_199t26t implemented and out of frozen legacy pools");
        Check(EffectModules.ByDbfId.TryGetValue(64307, out string studentModule) && studentModule == TransferStudentCorrupted,
            "SCH_199t26t registered as effect module");
        Check(student.Power?.PowerTask == null && student.Power?.Trigger == null && student.Power?.DeathrattleTask == null,
            "SCH_199t26t is a vanilla 4/4 with no scripted ability");
        Check(!WildCatalog.IsPrinting(student) && !WildCatalog.IsConstructed(TransferStudentCorrupted) && !OfflinePoolPolicy.Load().IsStandard(student),
            "SCH_199t26t is a non-collectible token (not a Wild/Standard deck card)");

        // BG31_BOB Bob the Bartender: 6-mana Neutral Legendary 4/5 LEGACY minion with Battlecry and official targetingArrowText.
        Card bob = Cards.FromId(Bob);
        Check(bob != null && bob.Id == Bob && bob.AssetId == 117723, "BG31_BOB / dbf 117723 loaded");
        Check(bob.Name == "Bob the Bartender" && bob.Type == CardType.MINION && bob.Cost == 6 && bob.ATK == 4 && bob.Health == 5
            && bob.Class == CardClass.NEUTRAL && bob.Rarity == Rarity.LEGENDARY && (int)bob.Set == 1635
            && bob.Collectible && bob[GameTag.BATTLECRY] == 1, "BG31_BOB is the printed 6-mana 4/5 Neutral Legendary Battlecry in LEGACY");
        Check(bob.Implemented && bob.ExcludeFromLegacyRandomPools, "BG31_BOB implemented and out of frozen legacy pools");
        Check(EffectModules.ByDbfId.TryGetValue(117723, out string bobModule) && bobModule == Bob, "BG31_BOB registered as effect module");
        Check(bob.Power?.PowerTask is SuspendableTask { RecipeKey: "client/BG31_BOB/v1" }, "BG31_BOB carries its registered technique recipe");
        Check(bob.PlayRequirements != null && bob.PlayRequirements.ContainsKey(PlayReq.REQ_TARGET_IF_AVAILABLE)
            && bob.PlayRequirements.ContainsKey(PlayReq.REQ_MINION_TARGET) && bob.PlayRequirements.ContainsKey(PlayReq.REQ_ENEMY_TARGET),
            "BG31_BOB has the optional enemy-minion target (official targetingArrowText for Recruit a Minion)");
        Check(WildCatalog.IsPrinting(bob) && WildCatalog.IsConstructed(Bob) && Cards.IsFormatLegal(bob, FormatType.FT_WILD)
            && !Cards.IsFormatLegal(bob, FormatType.FT_STANDARD) && !OfflinePoolPolicy.Load().IsStandard(bob)
            && !StandardSets.CollectibleIds.Contains(Bob), "BG31_BOB is Wild-legal only in the pinned 37.2 catalog");

        // Four official technique tokens from EventDefinitions (DBF 117724..117727), EVENT-set 0-cost Neutral spells.
        var expectedTokens = new (int Dbf, string Id, int Discover)[]
        {
            (117724, FreezeShop, 0), (117725, Cards.FromAssetId(117725).Id, 0), (117726, RefreshTavern, 1), (117727, FindTriple, 0)
        };
        foreach (var token in expectedTokens)
        {
            Card card = Cards.FromAssetId(token.Dbf);
            Check(card != null && card.Id == token.Id && card.AssetId == token.Dbf, "Bob technique token " + token.Dbf + " / " + token.Id + " loaded");
            Check(card.Type == CardType.SPELL && card.Cost == 0 && card.Class == CardClass.NEUTRAL && (int)card.Set == 1941
                && !card.Collectible && card.Implemented && card.ExcludeFromLegacyRandomPools,
                "Bob technique token " + card.Id + " is an implemented non-collectible 0-cost Neutral EVENT spell");
            Check(card[GameTag.DISCOVER] == token.Discover, "Bob technique token " + card.Id + " DISCOVER tag " + token.Discover);
            Check(card.Power?.PowerTask != null, "Bob technique token " + card.Id + " has its own executable script");
            Check(EffectModules.ByDbfId.TryGetValue(token.Dbf, out string module) && module == card.Id, "Bob technique token " + card.Id + " registered as effect module");
            Check(!WildCatalog.IsPrinting(card) && !WildCatalog.IsConstructed(card.Id), "Bob technique token " + card.Id + " is not a collectible deck card");
        }
        Check(Cards.FromAssetId(117725).Id != FreezeShop && Cards.FromAssetId(117725).Id != RefreshTavern && Cards.FromAssetId(117725).Id != FindTriple,
            "Recruit a Minion is a distinct fourth token");
    }

    // ------------------------------------------------------------------ complete 33-card Corrupted pool

    private static void CorruptedPool()
    {
        Card[] pool = Cards.All.Where(c => c != null && c[(GameTag)1551] == 1).OrderBy(c => c.AssetId).ToArray();
        Check(pool.Length == 33, "official corrupted-card pool has exactly 33 CORRUPTED tag-1551 cards (got " + pool.Length + ")");
        Check(pool.Select(c => c.AssetId).SequenceEqual(CorruptedPoolDbfs), "corrupted pool DBF ids match the pinned official 33");
        Check(pool.All(c => c.Implemented), "every corrupted pool member has an executable script");
        Check(pool.All(c => c.ExcludeFromLegacyRandomPools), "every corrupted pool member is kept out of frozen legacy pools");
        Check(pool.Any(c => c.Id == RingTossCorrupted) && pool.Any(c => c.Id == TransferStudentCorrupted),
            "the two previously missing members DMF_105t / SCH_199t26t are in the pool");
        string[] offPool = new[] { "DMF_105t", "DMF_117t2", "DMF_186a", "SCH_199t26t", "WON_064ts", "YOP_003t", "YOP_011t", "YOP_015t", "YOP_025t" };
        Check(offPool.All(id => pool.Any(c => c.Id == id)), "representative Corrupted tokens across DMF/YOP/SCH/WON are registered");
    }

    // ------------------------------------------------------------------ BE_EVENT_104 holding watcher and Discover

    private static void FirstCorruptedHoldWindow()
    {
        // No qualifying play while holding: Battlecry resolves with no Discover and no card added.
        {
            var g = NewGame(p1Hand: new[] { FirstCorrupted });
            var p = g.Player1;
            Play(g, p, FirstCorrupted);
            Check(p.Choice == null && NoSuspended(g), "no higher-Cost play while held -> no Discover decision");
            Check(p.BoardZone.Any(m => m.Card.Id == FirstCorrupted), "BE_EVENT_104 resolved onto the board");
            Check(p.HandZone.Count == 0, "no Corrupted card was added without the holding condition");
        }
        // A higher-Cost play made BEFORE the card entered hand does not count.
        {
            var g = NewGame(p1Hand: new[] { Yeti });
            var p = g.Player1;
            Play(g, p, Yeti); // 4-cost while BE_EVENT_104 is not yet in hand
            AddToHand(p, FirstCorrupted);
            Play(g, p, FirstCorrupted);
            Check(p.Choice == null && NoSuspended(g), "higher-Cost play before BE_EVENT_104 entered hand does not count");
            Check(p.HandZone.Count == 0, "no card added when the qualifying play predates the hand residence");
        }
        // A higher-Cost play while BE_EVENT_104 was still in the deck, then drawn, does not count (fresh hand residence).
        {
            var g = NewGame(p1Hand: new[] { Yeti, ArcaneIntellect }, p1Deck: new[] { FirstCorrupted, Croc });
            var p = g.Player1;
            Play(g, p, Yeti);              // 4-cost while BE_EVENT_104 is still in the deck
            Play(g, p, ArcaneIntellect);   // draws BE_EVENT_104 and River Crocolisk into hand
            Check(p.HandZone.Any(c => c.Card.Id == FirstCorrupted), "Arcane Intellect drew BE_EVENT_104 into hand");
            Play(g, p, FirstCorrupted);
            Check(p.Choice == null && NoSuspended(g), "higher-Cost play made while BE_EVENT_104 sat in the deck does not count");
        }
        // Equal-Cost and lower-Cost plays while holding do not count: Arcane Intellect (3) equals, Croc (2) is lower.
        {
            var g = NewGame(p1Hand: new[] { FirstCorrupted, ArcaneIntellect, Croc });
            var p = g.Player1;
            Play(g, p, ArcaneIntellect); // cost 3 == BE_EVENT_104's cost 3
            Play(g, p, Croc);            // cost 2 < 3
            Play(g, p, FirstCorrupted);
            Check(p.Choice == null && NoSuspended(g), "equal-Cost (3) and lower-Cost (2) plays do not satisfy the higher-Cost condition");
        }
        // Opponent's higher-Cost play never stamps the controller's hand.
        {
            var g = NewGame(p1Hand: new[] { FirstCorrupted }, p2Hand: new[] { Yeti });
            var p = g.Player1;
            var q = g.Player2;
            EndTurn(g); // pass to the opponent so they can actually play their higher-Cost card
            Check(g.CurrentPlayer == q, "opponent holds the turn");
            Play(g, q, Yeti);
            EndTurn(g); // back to the BE_EVENT_104 holder
            Check(g.CurrentPlayer == p, "holder holds the turn again");
            Play(g, p, FirstCorrupted);
            Check(p.Choice == null && NoSuspended(g), "opponent's higher-Cost play does not count for the holder");
        }
        // Current-cost comparison (same as Corrupt): a discounted 4-Cost card played for 2 does not exceed BE_EVENT_104's 3.
        {
            var g = NewGame(p1Hand: new[] { FirstCorrupted, Yeti });
            var p = g.Player1;
            IPlayable yeti = p.HandZone.First(c => c.Card.Id == Yeti);
            CostRules.AddModifier((Playable)yeti, EffectOperator.SUB, 2);
            Check(yeti.Cost == 2, "Chillwind Yeti discounted to 2 while held");
            Play(g, p, yeti);
            Play(g, p, FirstCorrupted);
            Check(p.Choice == null && NoSuspended(g), "4-Cost card paid at 2 does not satisfy the higher-Cost condition");
        }
        // Current-cost comparison: BE_EVENT_104 discounted to 1 counts a 2-Cost play while held (its current cost is the bar).
        {
            var g = NewGame(p1Hand: new[] { FirstCorrupted, Croc });
            var p = g.Player1;
            IPlayable be = p.HandZone.First(c => c.Card.Id == FirstCorrupted);
            CostRules.AddModifier((Playable)be, EffectOperator.SUB, 2);
            Check(be.Cost == 1, "BE_EVENT_104 discounted to 1 while held");
            Play(g, p, Croc); // 2 > 1
            Play(g, p, be);
            Check(p.Choice != null && g.GetPendingDecisions().Count == 1, "2-Cost play exceeds the discounted current cost (1) and opens the Discover");
            var offers = Offers(p);
            Check(offers.Length == 3, "discounted holder still offers three Corrupted cards");
            Answer(g, offers[0]);
            Check(p.HandZone.Count == 1 && p.HandZone.Single().Card[(GameTag)1551] == 1, "chosen Corrupted card delivered after the discounted-cost trigger");
        }
        // The stamp is per hand residence: after a bounce back to hand, an old higher-Cost play no longer counts.
        {
            var g = NewGame(p1Hand: new[] { FirstCorrupted, Yeti });
            var p = g.Player1;
            IPlayable yeti = p.HandZone.First(c => c.Card.Id == Yeti);
            IPlayable be = p.HandZone.First(c => c.Card.Id == FirstCorrupted);
            Play(g, p, yeti);
            Play(g, p, be);
            var offers = Offers(p);
            Answer(g, offers[0]);
            Check(p.HandZone.Count == 1 && p.HandZone.Single().Card[(GameTag)1551] == 1, "first Battlecry discovered a Corrupted card");
            // Bounce the same physical BE_EVENT_104 back to hand; it starts a new holding window.
            Check(p.BoardZone.Remove((Minion)be) != null, "BE_EVENT_104 removed from board for the bounce");
            Check(Generic.AddHandPhase(p, be) && be.Zone == p.HandZone, "BE_EVENT_104 returned to hand through AddHandPhase");
            Check(be[(GameTag)34870] == 0, "higher-Cost-play stamp cleared when the card re-entered hand");
            Play(g, p, be);
            Check(p.Choice == null && NoSuspended(g), "replayed BE_EVENT_104 without a new higher-Cost play does not Discover");
            Check(p.HandZone.Count == 1, "bounced hand keeps only the earlier discovered card");
        }
        // Two copies held: one higher-Cost play stamps every BE_EVENT_104 in hand; each copy can Discover once.
        {
            var g = NewGame(p1Hand: new[] { FirstCorrupted, FirstCorrupted, Yeti });
            var p = g.Player1;
            Play(g, p, Yeti);
            IPlayable[] copies = p.HandZone.Where(c => c.Card.Id == FirstCorrupted).ToArray();
            Check(copies.Length == 2, "two BE_EVENT_104 held");
            Play(g, p, copies[0]);
            var firstOffers = Offers(p);
            Answer(g, firstOffers[0]);
            Play(g, p, copies[1]);
            Check(p.Choice != null && g.GetPendingDecisions().Count == 1, "the second held copy was stamped by the same higher-Cost play");
            var secondOffers = Offers(p);
            Answer(g, secondOffers[0]);
            Check(p.HandZone.Count == 2 && p.HandZone.All(c => c.Card[(GameTag)1551] == 1), "both copies discovered a Corrupted card");
        }
    }

    private static void FirstCorruptedDiscover()
    {
        // Answer each of the three offer slots: the picked offer becomes the exact hand card; other offers stay set aside.
        for (int slot = 0; slot < 3; slot++)
        {
            var g = NewGame(p1Hand: new[] { FirstCorrupted, Yeti }, seed: 50 + slot);
            var p = g.Player1;
            Play(g, p, Yeti);
            IPlayable be = p.HandZone.First(c => c.Card.Id == FirstCorrupted);
            Play(g, p, be);
            Check(p.Choice != null && p.Opponent.Choice == null, "BE_EVENT_104 opens one Discover choice for its controller");
            var pending = g.GetPendingDecisions().Single();
            Check(pending.Kind == DecisionKind.SuspendedEffect && pending.ControllerId == p.Id && pending.SourceId == be.Id
                && pending.MinSelections == 1 && pending.MaxSelections == 1 && pending.Options.Count == 3,
                "one three-option SuspendedEffect decision anchored to BE_EVENT_104");
            var choice = p.Choice;
            Check(choice.ChoiceType == ChoiceType.GENERAL && choice.ChoiceAction == ChoiceAction.STACK && choice.SourceId == be.Id,
                "GENERAL/STACK choice anchored to the played BE_EVENT_104");
            int[] ids = choice.Choices.ToArray();
            Check(ids.SequenceEqual(pending.Options.Select(o => o.OptionId)), "decision options are the offered entities in order");
            Check(ids.Length == 3 && ids.Distinct().Count() == 3, "three distinct offers");
            Check(ids.Select(id => g.IdEntityDic[id].Card.Id).Distinct().Count() == 3, "three distinct card identities");
            foreach (int id in ids)
            {
                var offer = g.IdEntityDic[id];
                Check(offer.Zone == p.SetasideZone && offer.Card.Implemented && offer.Card[(GameTag)1551] == 1
                    && CorruptedPoolDbfs.Contains(offer.Card.AssetId), "offer " + offer.Card.Id + " is an implemented official CORRUPTED pool card in set-aside");
                Check(offer[Generic.PrivateDecisionOfferTag] == p.PlayerId, "offer " + offer.Card.Id + " carries the private decision marker");
            }
            Check(p.HandZone.Count == 0 && g.Player1.HandZone.All(c => c.Card.Id != FirstCorrupted), "no Corrupted card is in hand while choosing");
            int pick = ids[slot];
            Answer(g, pick);
            var chosen = g.IdEntityDic[pick];
            Check(p.Choice == null && NoSuspended(g), "Discover closes after the answer (slot " + slot + ")");
            Check(chosen.Zone == p.HandZone && p.HandZone.Count == 1 && p.HandZone.Single().Id == pick,
                "slot " + slot + ": picked offer is the physical card added to hand");
            Check(chosen.Card[(GameTag)1551] == 1 && chosen.Card.Implemented, "slot " + slot + ": delivered card is implemented and Corrupted");
            foreach (int other in ids.Where(id => id != pick))
                Check(g.IdEntityDic[other].Zone == p.SetasideZone && !p.HandZone.Contains(g.IdEntityDic[other]),
                    "rejected offer " + g.IdEntityDic[other].Card.Id + " is not in hand");
        }
        // Across fixed seeds the whole 33-card pool is reachable and both formerly missing cards are offered.
        var seen = new HashSet<string>();
        bool sawRing = false, sawStudent = false;
        for (int seed = 1; seed <= 40; seed++)
        {
            var g = NewGame(p1Hand: new[] { FirstCorrupted, Yeti }, seed: seed);
            var p = g.Player1;
            Play(g, p, Yeti);
            Play(g, p, FirstCorrupted);
            int[] ids = Offers(p);
            Check(ids.Length == 3, "seed " + seed + ": three offers");
            foreach (int id in ids)
            {
                var card = g.IdEntityDic[id].Card;
                Check(card[(GameTag)1551] == 1 && card.Implemented && CorruptedPoolDbfs.Contains(card.AssetId),
                    "seed " + seed + ": offer " + card.Id + " is in the official Corrupted pool");
                seen.Add(card.Id);
                if (card.Id == RingTossCorrupted) sawRing = true;
                if (card.Id == TransferStudentCorrupted) sawStudent = true;
            }
            Answer(g, ids[0]);
        }
        Check(sawRing, "DMF_105t Ring Toss (Corrupted) is offered by the Discover pool");
        Check(sawStudent, "SCH_199t26t Transfer Student (Corrupted) is offered by the Discover pool");
        Check(seen.Count >= 20, "the 40 seeded Discovers reach a broad slice of the 33-card pool (saw " + seen.Count + ")");
        Check(seen.All(id => CorruptedPoolDbfs.Contains(Cards.FromId(id).AssetId)), "every observed offer belongs to the pinned 33");
    }

    private static void CorruptedMembersPlayable()
    {
        // SCH_199t26t Transfer Student (Corrupted) is a real 2-mana 4/4 body.
        {
            var g = NewGame(p1Hand: new[] { TransferStudentCorrupted });
            var p = g.Player1;
            Play(g, p, TransferStudentCorrupted);
            Check(p.Choice == null && NoSuspended(g), "Transfer Student (Corrupted) has no choices or triggers");
            Check(p.BoardZone.Count == 1 && p.BoardZone[0].Card.Id == TransferStudentCorrupted
                && p.BoardZone[0].AttackDamage == 4 && p.BoardZone[0].Health == 4, "Transfer Student (Corrupted) enters as a 4/4");
            Check(p.UsedMana == 2 && p.RemainingMana == 8, "Transfer Student (Corrupted) costs 2 mana");
            Check(p.HandZone.Count == 0, "Transfer Student (Corrupted) left hand onto the board");
        }
    }

    // ------------------------------------------------------------------ DMF_105t Ring Toss (Corrupted)

    private static void RingTossCorruptedSpell()
    {
        var g = NewGame(p1: CardClass.MAGE, p2: CardClass.WARRIOR, p1Hand: new[] { RingTossCorrupted }, p1Deck: new[] { Yeti, Croc, ArcaneIntellect });
        var p = g.Player1;
        Play(g, p, RingTossCorrupted);
        Check(p.Choice != null && g.GetPendingDecisions().Count == 1, "Ring Toss (Corrupted) opens the first Discover");
        Check(p.UsedMana == 4 && p.RemainingMana == 6, "Ring Toss (Corrupted) costs 4 mana");
        var d1 = g.GetPendingDecisions().Single();
        Check(d1.Kind == DecisionKind.SuspendedEffect && d1.ControllerId == p.Id && d1.Options.Count == 3, "first Secret Discover offers three options");
        int[] firstOffers = Offers(p);
        Check(firstOffers.Length == 3 && firstOffers.Select(id => g.IdEntityDic[id].Card.Id).Distinct().Count() == 3,
            "first Discover offers three distinct Secrets");
        foreach (int id in firstOffers)
        {
            var offer = g.IdEntityDic[id];
            Check(offer.Zone == p.SetasideZone && offer.Card.Type == CardType.SPELL && offer.Card.IsSecret && !offer.Card.IsQuest
                && offer.Card.Class == CardClass.MAGE && offer.Card.Implemented && offer.Card.Collectible,
                "offer " + offer.Card.Id + " is an implemented collectible Mage Secret in set-aside");
            Check(offer[Generic.PrivateDecisionOfferTag] == p.PlayerId, "offer " + offer.Card.Id + " carries the private decision marker");
        }
        int firstPick = firstOffers[0];
        Answer(g, firstPick);
        var firstSecret = g.IdEntityDic[firstPick];
        Check(firstSecret.Zone == p.SecretZone && p.SecretZone.Count == 1 && p.SecretZone.Contains(firstSecret),
            "first chosen Secret was cast straight into the Secret zone");
        Check(p.Choice != null && g.GetPendingDecisions().Count == 1, "second Discover opened after the first Secret was cast");
        int[] secondOffers = Offers(p);
        Check(secondOffers.Length == 3 && secondOffers.Select(id => g.IdEntityDic[id].Card.Id).Distinct().Count() == 3,
            "second Discover offers three distinct Secrets");
        Check(secondOffers.All(id => g.IdEntityDic[id].Card.Id != firstSecret.Card.Id && g.IdEntityDic[id].Card.Id != g.IdEntityDic[firstPick].Card.Id),
            "the already-active first Secret is excluded from the second Discover");
        Check(p.UsedMana == 4 && p.RemainingMana == 6, "casting the first Secret is free");
        Check(p.HandZone.Count == 0, "discovered Secrets go to the Secret zone, not hand");
        int secondPick = secondOffers[1];
        Answer(g, secondPick);
        var secondSecret = g.IdEntityDic[secondPick];
        Check(secondSecret.Zone == p.SecretZone && p.SecretZone.Count == 2 && p.SecretZone.Contains(secondSecret),
            "second chosen Secret was cast into the Secret zone; two active Secrets");
        Check(secondSecret.Card.IsSecret && secondSecret.Card.Implemented && secondSecret.Card.Class == CardClass.MAGE,
            "second active Secret is an implemented Mage Secret");
        Check(p.Choice == null && NoSuspended(g), "both Discovers finished");
        Check(p.HandZone.Count == 0 && p.UsedMana == 4 && p.RemainingMana == 6, "no Secret was added to hand and no extra mana was paid");
        Check(p.SecretZone.All(s => s.Card.Id != RingTossCorrupted), "Ring Toss (Corrupted) is not itself a Secret");

        // A Secret activated while the second Discover is already open is still excluded from the offered identities
        // (the offers callback is evaluated when the second Discover opens, after the first Secret was cast).
        {
            var h = NewGame(p1: CardClass.MAGE, p2: CardClass.WARRIOR, p1Hand: new[] { RingTossCorrupted });
            var hp = h.Player1;
            Play(h, hp, RingTossCorrupted);
            int[] first = Offers(hp);
            int[] secondBefore = new int[0];
            // Plant the identity of the first Discover's second offer into the active zone BEFORE answering the first
            // pick: the first chosen Secret plus the planted one are both active when the second Discover opens.
            string plantedId = h.IdEntityDic[first[1]].Card.Id;
            var planted = (Spell)Entity.FromCard(hp, Cards.FromId(plantedId));
            hp.SecretZone.Add(planted);
            Answer(h, first[0]);
            secondBefore = Offers(hp);
            Check(hp.SecretZone.Count == 2 && hp.SecretZone.Contains(planted), "first Secret cast alongside the pre-activated Secret");
            Check(secondBefore.All(id => h.IdEntityDic[id].Card.Id != plantedId), "an already-active Secret is excluded from the second Discover offers");
            Check(secondBefore.All(id => h.IdEntityDic[id].Card.Id != h.IdEntityDic[first[0]].Card.Id), "the just-cast first Secret is excluded from the second Discover offers");
            Check(secondBefore.Length == 3, "second Discover still offers three Secrets");
        }
    }

    // ------------------------------------------------------------------ BG31_BOB Bob the Bartender

    private static void BobChoiceAndTechniques()
    {
        // Choice shape + Freeze the Shop.
        {
            var g = NewGame(p1Hand: new[] { Bob }, p2Board: new[] { Yeti, Croc });
            var p = g.Player1;
            var q = g.Player2;
            IPlayable bob = p.HandZone.Single();
            Minion target = q.BoardZone[0];
            Play(g, p, bob, target);
            Check(p.Choice != null && q.Choice == null, "Bob opens one technique choice for its controller");
            var pending = g.GetPendingDecisions().Single();
            Check(pending.Kind == DecisionKind.SuspendedEffect && pending.ControllerId == p.Id && pending.SourceId == bob.Id
                && pending.MinSelections == 1 && pending.MaxSelections == 1 && pending.Options.Count == 4,
                "one four-option SuspendedEffect decision anchored to BG31_BOB");
            int[] ids = Offers(p);
            Check(ids.Length == 4 && ids.Distinct().Count() == 4, "four distinct technique offers");
            var tokens = ids.Select(id => g.IdEntityDic[id]).ToArray();
            Check(tokens.All(t => t.Zone == p.SetasideZone && t.Card.Type == CardType.SPELL && t.Card.Cost == 0
                && t.Card.Implemented && !t.Card.Collectible), "four implemented 0-cost non-collectible spell tokens set aside");
            Check(tokens.Select(t => t.Card.AssetId).SequenceEqual(new[] { 117724, 117725, 117726, 117727 }),
                "offers are Freeze the Shop, Recruit a Minion, Refresh the Tavern, Find a Triple in token order");
            Check(tokens.Select(t => t.Card.Id).Distinct().Count() == 4, "four distinct token identities");
            Check(p.HandZone.Count == 0 && p.BoardZone.Any(m => m.Card.Id == Bob && m.Id == bob.Id) && p.UsedMana == 6,
                "Bob cost 6 and resolved onto the board; hand is empty during the choice");
            Answer(g, ids[0]);
            Check(p.Choice == null && NoSuspended(g), "Freeze the Shop resolves the choice with no follow-up");
            Check(q.BoardZone.Count == 2 && q.BoardZone.All(m => m.IsFrozen), "Freeze the Shop froze both enemy minions");
            Check(!p.BoardZone.Any(m => m.IsFrozen) && p.HandZone.Count == 0 && q.HandZone.Count == 0,
                "Freeze the Shop touches only enemy minions; no copy and no Coins");
            Check(p.UsedMana == 6, "Freeze the Shop is a free choice (no extra mana)");
        }
        // Recruit a Minion: copy the targeted enemy minion to hand; opponent gets 3 Coins.
        {
            var g = NewGame(p1Hand: new[] { Bob }, p2Board: new[] { Yeti, Croc });
            var p = g.Player1;
            var q = g.Player2;
            Minion enemy = q.BoardZone[0]; // Chillwind Yeti 4/5
            Play(g, p, Bob, enemy);
            int[] ids = Offers(p);
            Answer(g, ids[1]);
            Check(p.Choice == null && NoSuspended(g), "Recruit a Minion resolves outright");
            Check(p.HandZone.Count == 1, "Recruit a Minion adds one card to hand");
            IPlayable copy = p.HandZone.Single();
            Check(copy.Card.Id == enemy.Card.Id && copy.Card.AssetId == enemy.Card.AssetId && copy.Controller == p && copy.Zone == p.HandZone,
                "hand card is a copy of the targeted enemy minion's identity owned by Bob's controller");
            Check(copy.Id != enemy.Id && enemy.Zone == q.BoardZone && !enemy.IsDead && enemy.Health == 5 && enemy.AttackDamage == 4,
                "the original enemy minion stays on board untouched; the copy is a fresh entity");
            Check(copy.Card.Type == CardType.MINION && copy.Card.Cost == 4, "copy is the 4-Cost Chillwind Yeti");
            Check(q.HandZone.Count == 3 && q.HandZone.All(c => c.Card.Id == "GAME_005" && c.Card.Type == CardType.SPELL && c.Card.Cost == 0),
                "the opponent gets exactly 3 Coins (GAME_005)");
            Check(p.UsedMana == 6, "Recruit a Minion is a free choice");
        }
        // Bob with no enemy minions is playable without a target; Recruit a Minion then has no copy and gives no Coins.
        {
            var g = NewGame(p1Hand: new[] { Bob });
            var p = g.Player1;
            Play(g, p, Bob);
            Check(p.Choice != null, "Bob with no enemy minions is playable without a target and still offers the choice");
            int[] ids = Offers(p);
            Answer(g, ids[1]);
            Check(p.HandZone.Count == 0 && p.Opponent.HandZone.Count == 0, "Recruit a Minion with no enemy minion adds no copy and gives no Coins");
            Check(p.BoardZone.Any(m => m.Card.Id == Bob), "Bob still resolved");
        }
        // Refresh the Tavern: Discover a 3-Cost minion and refresh 3 Mana Crystals.
        {
            var g = NewGame(p1Hand: new[] { Bob }, p2Board: new[] { Yeti });
            var p = g.Player1;
            Minion enemy = g.Player2.BoardZone[0];
            Play(g, p, Bob, enemy);
            Check(p.UsedMana == 6 && p.RemainingMana == 4, "Bob paid 6 of 10 mana before the technique");
            int[] ids = Offers(p);
            Answer(g, ids[2]);
            Check(p.Choice != null && g.GetPendingDecisions().Count == 1, "Refresh the Tavern opens the 3-Cost Discover");
            var pending = g.GetPendingDecisions().Single();
            Check(pending.Kind == DecisionKind.SuspendedEffect && pending.SourceId == p.BoardZone.First(m => m.Card.Id == Bob).Id
                && pending.Options.Count == 3, "one three-option Discover anchored to Bob");
            int[] offers = Offers(p);
            Check(offers.Length == 3 && offers.Select(id => g.IdEntityDic[id].Card.Id).Distinct().Count() == 3,
                "three distinct 3-Cost minion offers");
            foreach (int id in offers)
            {
                var offer = g.IdEntityDic[id];
                Check(offer.Zone == p.SetasideZone && offer.Card.Type == CardType.MINION && offer.Card.Cost == 3
                    && offer.Card.Implemented && offer.Card.Collectible
                    && (offer.Card.Class == CardClass.MAGE || offer.Card.Class == CardClass.NEUTRAL),
                    "offer " + offer.Card.Id + " is an implemented collectible class/neutral 3-Cost minion in set-aside");
            }
            Check(p.HandZone.Count == 0, "no offer is in hand before the Discover answer");
            int pick = offers[1];
            Answer(g, pick);
            var chosen = g.IdEntityDic[pick];
            Check(p.Choice == null && NoSuspended(g), "Refresh the Tavern finishes after the Discover");
            Check(chosen.Zone == p.HandZone && p.HandZone.Count == 1 && p.HandZone.Single().Id == pick,
                "chosen 3-Cost minion is the physical card added to hand");
            Check(chosen.Card.Cost == 3 && chosen.Cost == 3, "chosen minion arrives at its 3-Cost");
            Check(p.UsedMana == 3 && p.RemainingMana == 7, "Refresh the Tavern refreshed 3 Mana Crystals (6 used -> 3 used, 7 remaining)");
            Check(p.HandZone.All(c => !(c is Minion m) || m.Card.Cost == 3), "no other card was added");
        }
        // Find a Triple: draw a minion (tutor past a spell) and get 2 copies of it.
        {
            var g = NewGame(p1Hand: new[] { Bob }, p1Deck: new[] { ArcaneIntellect, Yeti, Yeti });
            var p = g.Player1;
            Play(g, p, Bob);
            int[] ids = Offers(p);
            Answer(g, ids[3]);
            Check(p.Choice == null && NoSuspended(g), "Find a Triple resolves outright");
            Check(p.HandZone.Count == 3 && p.HandZone.All(c => c.Card.Id == Yeti && c.Card.Type == CardType.MINION && c.Card.Cost == 4),
                "Find a Triple put the drawn minion plus 2 copies (three Chillwind Yetis) into hand");
            Check(p.HandZone.Select(c => c.Id).Distinct().Count() == 3, "three distinct physical copies in hand");
            Check(p.HandZone.All(c => c.Controller == p && c.Zone == p.HandZone), "all three copies are owned by Bob's controller in hand");
            Check(p.DeckZone.Count == 2 && p.DeckZone.Any(c => c.Card.Id == ArcaneIntellect) && p.DeckZone.Any(c => c.Card.Id == Yeti),
                "Find a Triple drew a minion past the spell; the spell and the other minion stay in deck");
            Check(p.DeckZone.All(c => c.Zone == p.DeckZone), "remaining deck cards stayed in the deck");
            Check(p.UsedMana == 6, "Find a Triple is a free choice");
        }
    }

    // ------------------------------------------------------------------ the four technique tokens as real spells

    private static void BobTokensDirect()
    {
        // BG31_BOBt Freeze the Shop.
        {
            var g = NewGame(p1Hand: new[] { FreezeShop }, p2Board: new[] { Yeti, Croc });
            var p = g.Player1;
            Play(g, p, FreezeShop);
            Check(g.Player2.BoardZone.Count == 2 && g.Player2.BoardZone.All(m => m.IsFrozen), "BG31_BOBt cast directly froze all enemy minions");
            Check(p.UsedMana == 0 && p.Choice == null, "BG31_BOBt costs 0 and opens no choice");
        }
        // Recruit a Minion token.
        {
            string recruitId = Cards.FromAssetId(117725).Id;
            var g = NewGame(p1Hand: new[] { recruitId }, p2Board: new[] { Yeti });
            var p = g.Player1;
            var q = g.Player2;
            Minion enemy = q.BoardZone[0];
            Play(g, p, recruitId, enemy);
            Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == Yeti && p.HandZone.Single().Id != enemy.Id,
                "Recruit a Minion token adds a fresh copy of the targeted enemy minion to hand");
            Check(q.HandZone.Count == 3 && q.HandZone.All(c => c.Card.Id == "GAME_005"), "Recruit a Minion token gives the opponent 3 Coins");
            Check(!p.BoardZone.Any(m => m.Card.Id == recruitId) && p.UsedMana == 0, "Recruit a Minion token is a 0-cost spell that leaves hand");
        }
        // Refresh the Tavern token.
        {
            var g = NewGame(p1Hand: new[] { RefreshTavern });
            var p = g.Player1;
            Play(g, p, RefreshTavern);
            int[] offers = Offers(p);
            Check(offers.Length == 3, "BG31_BOBt3 cast directly opens a three-option Discover");
            Check(offers.All(id => g.IdEntityDic[id].Card.Type == CardType.MINION && g.IdEntityDic[id].Card.Cost == 3
                && g.IdEntityDic[id].Card.Implemented), "BG31_BOBt3 offers implemented 3-Cost minions");
            Answer(g, offers[0]);
            Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Cost == 3 && p.HandZone.Single().Card.Implemented,
                "BG31_BOBt3 adds the chosen 3-Cost minion to hand");
            Check(p.UsedMana == 0 && p.RemainingMana == 10 && p.Choice == null, "BG31_BOBt3 costs 0 and refreshes 3 mana clamped at 10/10");
        }
        // Find a Triple token.
        {
            var g = NewGame(p1Hand: new[] { FindTriple }, p1Deck: new[] { Croc, Croc, ArcaneIntellect });
            var p = g.Player1;
            Play(g, p, FindTriple);
            Check(p.HandZone.Count == 3 && p.HandZone.All(c => c.Card.Id == Croc), "BG31_BOBt4 cast directly draws a minion and adds 2 copies (three River Crocolisks)");
            Check(p.HandZone.Select(c => c.Id).Distinct().Count() == 3, "BG31_BOBt4 creates three physical copies");
            Check(p.DeckZone.Count == 2 && p.DeckZone.Any(c => c.Card.Id == ArcaneIntellect), "BG31_BOBt4 leaves the spell in deck");
        }
    }

    // ------------------------------------------------------------------ Yogg-Saron's Wheel of Fate catalog

    private static void WheelCatalog()
    {
        Card yogg = Cards.FromId(Yogg);
        Check(yogg != null && yogg.AssetId == 60445 && yogg.Name == "Yogg-Saron, Master of Fate" && yogg.Type == CardType.MINION
            && yogg.Cost == 10 && yogg.ATK == 7 && yogg.Health == 5 && yogg.Class == CardClass.NEUTRAL && yogg.Rarity == Rarity.LEGENDARY
            && (int)yogg.Set == 1466 && yogg.Collectible && yogg[GameTag.BATTLECRY] == 1,
            "DMF_004 Yogg-Saron, Master of Fate is the printed 10-mana 7/5 Neutral Legendary Battlecry in DARKMOON_FAIRE");
        Check(yogg.Implemented && yogg.ExcludeFromLegacyRandomPools, "DMF_004 implemented and out of frozen legacy pools");
        Check(EffectModules.ByDbfId.TryGetValue(60445, out string yoggModule) && yoggModule == Yogg, "DMF_004 registered as effect module");
        Check(yogg.Power?.PowerTask is CustomTask, "DMF_004 carries its wheel Battlecry script");
        Check(WildCatalog.IsPrinting(yogg) && WildCatalog.IsConstructed(Yogg) && Cards.IsFormatLegal(yogg, FormatType.FT_WILD)
            && !Cards.IsFormatLegal(yogg, FormatType.FT_STANDARD) && !OfflinePoolPolicy.Load().IsStandard(yogg)
            && !StandardSets.CollectibleIds.Contains(Yogg), "DMF_004 is Wild-legal only in the pinned 37.2 catalog");

        Card horusath = Cards.FromId(Horusath);
        Check(horusath != null && horusath.Id == Horusath && horusath.AssetId == 132665, "BE_EVENT_105 / dbf 132665 loaded");
        Check(horusath.Type == CardType.MINION && horusath.Cost == 6 && horusath.ATK == 6 && horusath.Health == 6
            && horusath.Class == CardClass.MAGE && horusath.Rarity == Rarity.EPIC && (int)horusath.Set == 1941
            && horusath.Collectible && horusath[GameTag.BATTLECRY] == 1,
            "BE_EVENT_105 Fallen Horusath is the printed 6-mana 6/6 Mage Epic Battlecry in EVENT");
        Check(horusath.Implemented && horusath.ExcludeFromLegacyRandomPools, "BE_EVENT_105 implemented and out of frozen legacy pools");
        Check(EffectModules.ByDbfId.TryGetValue(132665, out string horusathModule) && horusathModule == Horusath,
            "BE_EVENT_105 registered as effect module");
        Check(horusath.Power?.PowerTask is CustomTask, "BE_EVENT_105 carries its Old God wheel Battlecry script");
        Check(WildCatalog.IsPrinting(horusath) && WildCatalog.IsConstructed(Horusath) && Cards.IsFormatLegal(horusath, FormatType.FT_WILD)
            && !Cards.IsFormatLegal(horusath, FormatType.FT_STANDARD) && !OfflinePoolPolicy.Load().IsStandard(horusath)
            && !StandardSets.CollectibleIds.Contains(Horusath), "BE_EVENT_105 is Wild-legal only in the pinned 37.2 catalog");

        var tokens = new (int Dbf, string Id, string Name)[]
        {
            (62081, Mysterybox, "Mysterybox"), (62083, HandOfFate, "Hand of Fate"), (62085, CurseOfFlesh, "Curse of Flesh"),
            (62086, MindflayerGoggles, "Mindflayer Goggles"), (62087, DevouringHunger, "Devouring Hunger"), (62088, RodOfRoasting, "Rod of Roasting"),
        };
        foreach (var token in tokens)
        {
            Card card = Cards.FromId(token.Id);
            Check(card != null && card.AssetId == token.Dbf && card.Name == token.Name, "Wheel token " + token.Id + " / " + token.Name + " loaded");
            Check(card.Type == CardType.SPELL && card.Cost == 0 && card.Class == CardClass.NEUTRAL && (int)card.Set == 1466
                && !card.Collectible && card[GameTag.HIDE_COST] == 1 && card.Implemented && card.ExcludeFromLegacyRandomPools,
                "Wheel token " + token.Id + " is an implemented non-collectible 0-cost Neutral DARKMOON_FAIRE spell");
            Check(card.Power?.PowerTask is CustomTask, "Wheel token " + token.Id + " has its own executable script");
            Check(EffectModules.ByDbfId.TryGetValue(token.Dbf, out string module) && module == token.Id, "Wheel token " + token.Id + " registered as effect module");
            Check(!WildCatalog.IsPrinting(card) && !WildCatalog.IsConstructed(token.Id), "Wheel token " + token.Id + " is not a collectible deck card");
        }
        Card[] oldGods = Cards.All.Where(c => c != null && c[(GameTag)4754] > 0).OrderBy(c => c.AssetId).ToArray();
        Check(oldGods.Length == 4 && oldGods.Select(c => c.AssetId).SequenceEqual(new[] { 128389, 131851, 132339, 132547 }),
            "exactly four cards carry the printed Old God tag 4754: BE_017, BE_784, BE_013, BE_009");
        Check(oldGods.All(c => c.Implemented && c.Collectible), "every Old God definition is implemented and collectible");
        Check(Cards.FromId(Yogg)[(GameTag)4754] == 0, "DMF_004 Yogg-Saron, Master of Fate is not a printed Old God (tag 4754 absent)");
    }

    private static int CompletedCasts(Controller player) =>
        player.Game.HistoryFacts.Query.Casts().Count(f => f.ControllerId == player.Id && f.Outcome == HistoryCastOutcome.Completed);

    private static int PyroblastCasts(Controller player) =>
        player.Game.HistoryFacts.Query.Casts().Count(f => f.ControllerId == player.Id && f.Outcome == HistoryCastOutcome.Completed
            && f.DefinitionKnown && f.Definition.ReadDefinition().Id == Pyroblast);

    // ------------------------------------------------------------------ BE_EVENT_105 Old God condition + DMF_004 10 spells

    private static void YoggAndHorusathConditions()
    {
        // BE_EVENT_105 with no Old God played: no wheel, no extra cast.
        {
            var g = NewGame(p1: CardClass.MAGE, p2: CardClass.MAGE, p1Hand: new[] { Horusath });
            var p = g.Player1;
            Play(g, p, Horusath);
            Check(CompletedCasts(p) == 0, "BE_EVENT_105 without an Old God played does not spin the wheel");
            Check(p.BoardZone.Any(m => m.Card.Id == Horusath) && NoSuspended(g), "BE_EVENT_105 still resolves as a 6/6 body");
        }
        // A non-Old-God Yogg-Saron (DMF_004, no tag 4754) does not satisfy BE_EVENT_105.
        {
            var g = NewGame(p1: CardClass.MAGE, p2: CardClass.MAGE, p1Hand: new[] { Yogg, Horusath });
            var p = g.Player1;
            Play(g, p, Yogg);
            Check(CompletedCasts(p) == 0 && NoSuspended(g), "DMF_004 with fewer than 10 spells does not spin the wheel");
            Play(g, p, Horusath);
            Check(CompletedCasts(p) == 0, "playing DMF_004 Yogg-Saron (not an Old God tag 4754 card) does not enable BE_EVENT_105");
            Check(p.BoardZone.Any(m => m.Card.Id == Horusath), "BE_EVENT_105 resolved with no wheel");
        }
        // Playing an Old God (BE_013 C'Thun) counts for BE_EVENT_105: the wheel spins and casts an outcome spell.
        {
            var g = NewGame(p1: CardClass.MAGE, p2: CardClass.MAGE, p1Hand: new[] { OldGod, Horusath });
            var p = g.Player1;
            Play(g, p, OldGod);
            Check(p.BoardZone.Any(m => m.Card.Id == OldGod) && NoSuspended(g), "BE_013 C'Thun, Eye of the Empire resolves onto the board");
            Play(g, p, Horusath);
            Check(CompletedCasts(p) >= 1, "playing an Old God this game makes BE_EVENT_105 spin the Wheel of Fate (an outcome spell was cast)");
        }
        // The Old God counts after it has left play (history-backed, not a board check).
        {
            var g = NewGame(p1: CardClass.MAGE, p2: CardClass.MAGE, p1Hand: new[] { OldGod, Horusath });
            var p = g.Player1;
            Play(g, p, OldGod);
            Minion oldGod = p.BoardZone.First(m => m.Card.Id == OldGod);
            new DestroyTask(EntityType.TARGET).Process(g, p, p.Hero, oldGod, new TaskStack());
            g.DeathProcessingAndAuraUpdate();
            Check(oldGod.IsDead && !p.BoardZone.Contains(oldGod), "the played Old God was destroyed before Horusath was played");
            Play(g, p, Horusath);
            Check(CompletedCasts(p) >= 1, "a played Old God counts for BE_EVENT_105 even after it left the board");
        }
        // The opponent's Old God never counts for the controller.
        {
            var g = NewGame(p1: CardClass.MAGE, p2: CardClass.MAGE, p1Hand: new[] { Horusath }, p2Hand: new[] { OldGod });
            var p = g.Player1;
            var q = g.Player2;
            EndTurn(g);
            Play(g, q, OldGod);
            EndTurn(g);
            Check(g.Player2.BoardZone.Any(m => m.Card.Id == OldGod), "opponent played BE_013 on their own turn");
            Play(g, p, Horusath);
            Check(CompletedCasts(p) == 0 && p.BoardZone.Any(m => m.Card.Id == Horusath),
                "opponent's Old God does not enable the controller's BE_EVENT_105");
        }
        // DMF_004 with 9 completed spells this game: no wheel. Nine Moonfires at the enemy hero do not draw cards.
        {
            var g = NewGame(p1: CardClass.MAGE, p2: CardClass.MAGE,
                p1Hand: new[] { Yogg, Moonfire, Moonfire, Moonfire, Moonfire, Moonfire, Moonfire, Moonfire, Moonfire, Moonfire });
            var p = g.Player1;
            for (int i = 0; i < 9; i++) Play(g, p, Moonfire, g.Player2.Hero);
            Check(CompletedCasts(p) == 9, "nine Moonfires were cast this game");
            Play(g, p, Yogg);
            Check(CompletedCasts(p) == 9 && p.BoardZone.Any(m => m.Card.Id == Yogg) && NoSuspended(g),
                "DMF_004 with only 9 spells cast this game does not spin the wheel");
        }
        // DMF_004 with 10 completed spells this game: the wheel spins (at least the outcome spell is cast).
        {
            var g = NewGame(p1: CardClass.MAGE, p2: CardClass.MAGE,
                p1Hand: new[] { Yogg, Moonfire, Moonfire, Moonfire, Moonfire, Moonfire, Moonfire, Moonfire, Moonfire, Moonfire },
                p1Deck: Enumerable.Repeat(Yeti, 12).ToArray());
            var p = g.Player1;
            for (int i = 0; i < 9; i++) Play(g, p, Moonfire, g.Player2.Hero);
            AddToHand(p, Coin);
            Play(g, p, Coin);
            Check(CompletedCasts(p) == 10, "nine Moonfires plus The Coin are ten completed spells this game");
            Play(g, p, Yogg);
            Check(CompletedCasts(p) >= 11, "DMF_004 with 10 spells cast this game spins the Wheel of Fate (outcome spell cast)");
            Check(g.State == State.RUNNING || g.State == State.COMPLETE, "the game is running or finished after the wheel resolves");
        }
    }

    // ------------------------------------------------------------------ the six Wheel of Fate outcomes (direct token casts)

    private static void WheelOutcomes()
    {
        // DMF_004t1 Mysterybox: one random spell per completed spell already cast this game (the token itself excluded).
        {
            var g = NewGame(p1Hand: new[] { Mysterybox });
            var p = g.Player1;
            Play(g, p, Mysterybox);
            Check(CompletedCasts(p) == 1 && PyroblastCasts(p) == 0, "Mysterybox with zero prior spells casts no random spell (only itself completes)");
            Check(g.State == State.RUNNING, "Mysterybox with zero prior spells leaves the game running");
        }
        {
            var g = NewGame(p1Hand: new[] { Mysterybox, ArcaneIntellect, ArcaneIntellect }, p1Deck: Enumerable.Repeat(Yeti, 12).ToArray());
            var p = g.Player1;
            Play(g, p, ArcaneIntellect);
            Play(g, p, ArcaneIntellect);
            int before = CompletedCasts(p);
            Check(before == 2, "two spells completed before Mysterybox");
            Play(g, p, Mysterybox);
            int after = CompletedCasts(p);
            Check(after >= before + 3, "Mysterybox cast a random spell for each of the 2 prior spells (completed casts " + before + " -> " + after + ")");
        }
        // DMF_004t2 Hand of Fate: fill the hand with random spells; they cost (0) this turn.
        {
            var g = NewGame(p1: CardClass.MAGE, p2: CardClass.MAGE, p1Hand: new[] { HandOfFate }, p1Deck: Enumerable.Repeat(Yeti, 12).ToArray());
            var p = g.Player1;
            Play(g, p, HandOfFate);
            Check(p.HandZone.Count == 10, "Hand of Fate filled the hand to 10 cards (got " + p.HandZone.Count + ")");
            Check(p.HandZone.All(c => c.Card.Type == CardType.SPELL && c.Card.Implemented && c.Card.Collectible && c.Card.Id != HandOfFate),
                "every Hand of Fate card is an implemented collectible spell from the pool (not the source token)");
            Check(p.HandZone.All(c => c.Cost == 0), "every Hand of Fate spell costs (0) this turn");
            Check(p.HandZone.All(c => c.AppliedEnchantments?.Any(e => e.Card.Id == "DMF_188e2") == true),
                "every Hand of Fate spell carries the printed DMF_188e2 one-turn cost-(0) enchantment");
            Check(p.HandZone.Select(c => c.Id).Distinct().Count() == 10, "ten distinct spell entities in hand");
            Check(p.UsedMana == 0 && p.DeckZone.Count == 12, "Hand of Fate is a free 0-cost token and draws nothing from the deck");
            Check(p.HandZone.Any(c => c.Card.Cost > 0), "at least one random spell has a positive printed cost (so the cost-(0) effect is meaningful)");
            EndTurn(g);
            Check(p.HandZone.Count == 10 && p.HandZone.All(c => c.Cost == c.Card.Cost),
                "the cost-(0) effect expires at end of turn: every card returns to its printed cost");
        }
        // DMF_004t3 Curse of Flesh: fill both boards with random minions, then give the controller's minions Rush.
        {
            var g = NewGame(p1: CardClass.MAGE, p2: CardClass.MAGE, p1Hand: new[] { CurseOfFlesh }, seed: 37);
            var p = g.Player1;
            var q = g.Player2;
            Play(g, p, CurseOfFlesh);
            Check(p.BoardZone.Count == 7 && q.BoardZone.Count == 7,
                "Curse of Flesh filled both boards to 7 minions (yours " + p.BoardZone.Count + ", opponent " + q.BoardZone.Count + ")");
            Check(p.BoardZone.Concat(q.BoardZone).All(m => m.Card.Type == CardType.MINION && m.Card.Implemented && m.Card.Collectible
                && m.Controller == (p.BoardZone.Contains(m) ? p : q)), "every summoned minion is an implemented collectible minion on the correct side");
            Check(p.BoardZone.All(m => m.IsRush && m[GameTag.RUSH] == 1), "Curse of Flesh gave every friendly minion Rush");
            Check(p.BoardZone.Any(m => m.Card[GameTag.RUSH] == 0), "Rush was granted to minions without printed Rush");
            Check(q.BoardZone.Where(m => m.Card[GameTag.RUSH] == 0).All(m => !m.IsRush && m[GameTag.RUSH] == 0),
                "Curse of Flesh did not give the opponent's ordinary minions Rush");
            Check(p.UsedMana == 0 && NoSuspended(g), "Curse of Flesh is a free token with no choice");
        }
        // DMF_004t4 Mindflayer Goggles: take control of 3 random enemy minions.
        {
            var g = NewGame(p1: CardClass.MAGE, p2: CardClass.MAGE, p1Hand: new[] { MindflayerGoggles },
                p2Board: new[] { Yeti, Croc, Wisp, "CS2_172" });
            var p = g.Player1;
            var q = g.Player2;
            int[] before = q.BoardZone.Select(m => m.Id).ToArray();
            Play(g, p, MindflayerGoggles);
            Check(before.Length == 4, "opponent had four minions before Mindflayer Goggles");
            Check(p.BoardZone.Count == 3 && q.BoardZone.Count == 1, "Mindflayer Goggles took control of exactly 3 of the 4 enemy minions");
            Check(p.BoardZone.All(m => m.Controller == p && !m.IsDead && m.Zone == p.BoardZone), "the three taken minions are now controlled by the caster");
            Check(q.BoardZone.All(m => m.Controller == q), "the untaken minion remains under the opponent's control");
            Check(p.BoardZone.Select(m => m.Id).Concat(q.BoardZone.Select(m => m.Id)).OrderBy(id => id).SequenceEqual(before.OrderBy(id => id)),
                "the four minions are the same physical entities, redistributed 3/1");
            Check(p.BoardZone.Count(m => m.Zone == p.BoardZone) == 3 && p.UsedMana == 0 && NoSuspended(g),
                "Mindflayer Goggles is a free token with no choice");
        }
        // DMF_004t5 Devouring Hunger: destroy all other minions (both sides); the spinner gains their Attack and Health.
        {
            var g = NewGame(p1: CardClass.MAGE, p2: CardClass.MAGE, p1Hand: new[] { DevouringHunger },
                p1Board: new[] { Yeti, Wisp }, p2Board: new[] { Croc });
            var p = g.Player1;
            var q = g.Player2;
            Minion spinner = p.BoardZone[0]; // Chillwind Yeti 4/5 (spinner)
            Minion friendlyOther = p.BoardZone[1]; // Wisp 1/1
            Minion enemyOther = q.BoardZone[0]; // River Crocolisk 2/3
            Check(spinner.Card.Id == Yeti && friendlyOther.Card.Id == Wisp && enemyOther.Card.Id == Croc, "Devouring Hunger fixture minions loaded");
            IPlayable token = p.HandZone.Single(c => c.Card.Id == DevouringHunger);
            token[WheelSpinnerTag] = spinner.Id;
            Play(g, p, token);
            Check(friendlyOther.IsDead && enemyOther.IsDead && q.BoardZone.Count == 0, "Devouring Hunger destroyed all other minions on both sides");
            Check(p.BoardZone.Count == 1 && p.BoardZone[0].Id == spinner.Id && !spinner.IsDead, "the spinning minion survived and is the only minion left");
            Check(spinner.AttackDamage == 7 && spinner.Health == 9,
                "the spinner gained the destroyed minions' Attack and Health (4/5 Yeti + 1/1 Wisp + 2/3 Croc = 7/9; got "
                + spinner.AttackDamage + "/" + spinner.Health + "; tags ATK=" + spinner[GameTag.ATK] + " HEALTH=" + spinner[GameTag.HEALTH]
                + " native=" + string.Join(",", spinner.NativeTags.Where(kv => kv.Key == GameTag.ATK || kv.Key == GameTag.HEALTH).Select(kv => kv.Key + "=" + kv.Value)) + ")");
            Check(p.UsedMana == 0 && NoSuspended(g), "Devouring Hunger is a free token with no choice");
        }
        // DMF_004t6 Rod of Roasting: Pyroblasts until a hero dies.
        {
            var g = NewGame(p1: CardClass.MAGE, p2: CardClass.MAGE, p1Hand: new[] { RodOfRoasting }, seed: 37);
            var p = g.Player1;
            var q = g.Player2;
            q.Hero.Health = 10;
            Play(g, p, RodOfRoasting);
            int casts = PyroblastCasts(p);
            Check(casts >= 1 && casts <= 3, "Rod of Roasting cast Pyroblast until a hero died (" + casts + " casts; both heroes started at 30 and 10 Health)");
            Check(g.State == State.COMPLETE, "Rod of Roasting ends the game when a hero dies");
            Check((p.PlayState == PlayState.WON && q.PlayState == PlayState.LOST) || (q.PlayState == PlayState.WON && p.PlayState == PlayState.LOST),
                "exactly one hero won after the lethal Pyroblast");
            Check(p.Hero.IsDead || q.Hero.IsDead, "the losing hero is dead");
            Check(p.UsedMana == 0, "Rod of Roasting itself costs 0");
        }
        // DMF_004t6 Rod of Roasting: capped at 60 Pyroblasts; if both heroes survive, the caster wins.
        {
            var g = NewGame(p1: CardClass.MAGE, p2: CardClass.MAGE, p1Hand: new[] { RodOfRoasting }, seed: 37);
            var p = g.Player1;
            var q = g.Player2;
            p.Hero.Armor = 1000;
            q.Hero.Armor = 1000;
            Play(g, p, RodOfRoasting);
            int casts = PyroblastCasts(p);
            Check(casts == 60, "Rod of Roasting is capped at 60 Pyroblasts when both heroes remain alive (got " + casts + ")");
            Check(p.PlayState == PlayState.WON && q.PlayState == PlayState.LOST && g.State == State.COMPLETE,
                "if both heroes survive the 60-cast cap, the player who played Yogg-Saron (the caster) wins");
            Check((1000 - p.Hero.Armor) + (1000 - q.Hero.Armor) == 600,
                "60 Pyroblasts dealt 600 total damage across both heroes (armor lost " + (1000 - p.Hero.Armor) + " + " + (1000 - q.Hero.Armor) + ")");
            Check(p.Hero.Health == 30 && q.Hero.Health == 30 && p.Hero.Armor > 0 && q.Hero.Armor > 0,
                "both heroes were still alive at the cap (armor absorbed all 600 damage)");
        }
        // Devouring Hunger keeps the spinning Battlecry minion: Horusath played with no Old God (no wheel) is the spinner,
        // and gains the Attack and Health of every other minion destroyed on both sides.
        {
            var g = NewGame(p1: CardClass.MAGE, p2: CardClass.MAGE, p1Hand: new[] { DevouringHunger, Horusath },
                p1Board: new[] { Yeti, Wisp }, p2Board: new[] { Croc });
            var p = g.Player1;
            var q = g.Player2;
            Play(g, p, Horusath); // no Old God played: the Battlecry does not spin the wheel
            Check(CompletedCasts(p) == 0 && NoSuspended(g), "Horusath with no Old God played did not spin the wheel in this fixture");
            Minion horusath = p.BoardZone.First(m => m.Card.Id == Horusath);
            Check(horusath.Zone == p.BoardZone && horusath.AttackDamage == 6 && horusath.Health == 6, "Horusath is on the board as a 6/6");
            // Gather the current stats of all other minions (Yeti 4/5 + Wisp 1/1 + Croc 2/3 = +7/+9) before the outcome.
            int atk = p.BoardZone.Where(m => m.Id != horusath.Id).Sum(m => m.AttackDamage) + q.BoardZone.Sum(m => m.AttackDamage);
            int hp = p.BoardZone.Where(m => m.Id != horusath.Id).Sum(m => m.Health) + q.BoardZone.Sum(m => m.Health);
            var token = (Spell)Entity.FromCard(p, Cards.FromId(DevouringHunger));
            token[WheelSpinnerTag] = horusath.Id; // same tag SpinYoggWheel writes on the outcome spell
            Generic.CastSpell.Invoke(p, g, token, null, 0);
            g.DeathProcessingAndAuraUpdate();
            Check(p.BoardZone.Count == 1 && p.BoardZone[0].Id == horusath.Id && q.BoardZone.Count == 0,
                "Devouring Hunger cast for Horusath destroyed every other minion on both sides");
            Check(horusath.AttackDamage == 6 + atk && horusath.Health == 6 + hp,
                "the spinning Battlecry minion (Horusath 6/6) gained the destroyed minions' Attack and Health (expected "
                + (6 + atk) + "/" + (6 + hp) + "; got " + horusath.AttackDamage + "/" + horusath.Health + ")");
        }
    }
}
