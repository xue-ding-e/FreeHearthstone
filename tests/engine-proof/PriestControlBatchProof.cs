using System;
using System.Collections.Generic;
using System.Linq;
using HsSim;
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

// Priest control batch for the 37.2 "quest-big-priest" deck. Official zhCN names from the pinned 37.2.0.258741
// catalog, with the matching engine facts (English name/text/DBF/cost/class/type/rarity/set/tags) asserted below:
//   ETC_335   真爱永恒 (Love Everlasting)       — 3-mana Priest Legendary Holy Objective spell; ETC_335e 永恒真爱
//                                                 (Everlasting Love) is its player enchantment.
//   TSC_210   金光闪耀 (Illuminate)             — 0-mana Priest Common Holy spell, Dredge; chosen spell costs (3) less.
//   VAC_457   安息 (Rest in Peace)               — 3-mana Priest Rare Shadow spell; each player summons their highest
//                                                 Cost minion that died this game.
//   LEG_CS3_028 暗中生长 (Thrive in the Shadows) — 2-mana Priest Rare Shadow Legacy spell; Discover a spell from deck.
//   SW_433    寻求指引 (Seek Guidance)           — 1-mana Priest Legendary Questline; stages SW_433t 发现虚空碎片
//                                                 (Discover the Void Shard), SW_433t2 照亮虚空 (Illuminate the Void),
//                                                 reward SW_433t3 圣徒泽瑞拉 (Xyrella, the Sanctified) and token
//                                                 SW_433t3a 净化的碎片 (Purified Shard).
//   TTN_429 阿曼苏尔 is intentionally NOT part of this batch: it is a Titan and handled separately/blocked by the
//   missing Titan skill infrastructure. It is not registered here and stays unimplemented.
internal static class PriestControlBatchProof
{
    private const string Love = "ETC_335";
    private const string LoveEnchant = "ETC_335e";
    private const string Illuminate = "TSC_210";
    private const string RestInPeace = "VAC_457";
    private const string Thrive = "LEG_CS3_028";
    private const string Seek = "SW_433";
    private const string Seek1 = "SW_433t";
    private const string Seek2 = "SW_433t2";
    private const string Xyrella = "SW_433t3";
    private const string Shard = "SW_433t3a";
    private const string Titan = "TTN_429";

    // Vanilla fixtures (costs asserted before use): 2..8-Cost cards and target-free spells.
    private const string Cost1 = "CS2_171";   // Stonetusk Boar (1)
    private const string Cost2 = "CS2_120";   // River Crocolisk (2)
    private const string Cost3 = "CS2_127";   // Silverback Patriarch (3)
    private const string Cost4 = "CS2_182";   // Chillwind Yeti (4)
    private const string Cost5 = "CS2_187";   // Booty Bay Bodyguard (5)
    private const string Cost6 = "CS2_200";   // Boulderfist Ogre (6)
    private const string Cost7 = "CS2_186";   // War Golem (7)
    private const string Cost8 = "CS2_232";   // Ironbark Protector (8)
    private const string Weapon3 = "CS2_106"; // Fiery War Axe (3)
    private const string ArcaneExplosion = "CS2_025"; // 2-cost Mage spell, no target
    private const string Fireball = "CS2_029";        // 4-cost Mage spell, target
    private const string Frostbolt = "CS2_024";       // 2-cost Mage spell, target
    private const string ArcaneIntellect = "CS2_023"; // 3-cost Mage spell, draw 2
    private const string Blizzard = "CS2_028";        // 6-cost Mage spell
    private const string LayOnHands = "EX1_354";      // 8-cost Paladin spell, restore 8 and draw 3
    private const string Counterspell = "EX1_287";    // 3-cost Mage Secret
    private const string GnomishInventor = "CS2_147"; // 4-cost 4/2 Battlecry: draw a card

    private static void Check(bool condition, string message) => Core2026Proof.Check(condition, message);

    private static string[] Repeat(string id, int count) => Enumerable.Repeat(id, count).ToArray();

    private static Game NewGame(int seed = 29, string[] p1Hand = null, string[] p2Hand = null,
        string[] p1Board = null, string[] p2Board = null)
    {
        var config = new GameConfig
        {
            StartPlayer = 1,
            Player1HeroClass = CardClass.PRIEST,
            Player2HeroClass = CardClass.MAGE,
            Player1Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 20).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_120"), 20).ToList(),
            Shuffle = false,
            SkipMulligan = true,
            SkipCoin = true,
            History = true,
            Logging = false,
            FormatType = FormatType.FT_WILD,
            PoolFormat = GenerationFormat.Wild,
            RandomSeed = seed,
            Player1StartingHand = p1Hand,
            Player2StartingHand = p2Hand,
            Player1StartingBoard = p1Board,
            Player2StartingBoard = p2Board
        };
        var game = new Game(config);
        game.StartGame();
        return game;
    }

    private static IPlayable ToHand(Controller c, string id)
    {
        var entity = Entity.FromCard(c, Cards.FromId(id));
        c.HandZone.Add(entity);
        return entity;
    }

    private static IPlayable ToDeck(Controller c, string id)
    {
        var entity = Entity.FromCard(c, Cards.FromId(id));
        c.DeckZone.Add(entity);
        return entity;
    }

    private static Minion PutOnBoard(Controller c, string id)
    {
        var minion = (Minion)Entity.FromCard(c, Cards.FromId(id));
        Generic.SummonBlock(c.Game, minion, -1, null);
        c.Game.DeathProcessingAndAuraUpdate();
        return minion;
    }

    private static void ClearHand(Controller c)
    {
        foreach (var card in c.HandZone.ToArray())
            c.SetasideZone.Add(c.HandZone.Remove(card));
    }

    private static void ClearBoard(Controller c)
    {
        foreach (var minion in c.BoardZone.ToArray())
            c.BoardZone.Remove(minion);
    }

    private static void SetDeck(Controller c, params string[] ids)
    {
        foreach (var card in c.DeckZone.ToArray()) c.DeckZone.Remove(card);
        for (int i = 0; i < ids.Length; i++)
            c.DeckZone.Add(Entity.FromCard(c, Cards.FromId(ids[i])), i);
    }

    private static void GiveMana(Controller c, int mana = 10)
    {
        c.BaseMana = Math.Max(c.BaseMana, mana);
        c.UsedMana = 0;
    }

    private static void PlayCard(Game game, Controller c, IPlayable card, ICharacter target = null, int mana = 10)
    {
        GiveMana(c, mana);
        var task = c.Options().FirstOrDefault(t =>
            t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == card.Id
            && (target == null || t.Target?.Id == target.Id));
        if (task == null)
            throw new Exception("play card option missing: " + card.Card.Id + " state=" + game.State + " step=" + game.Step
                + " current=" + game.CurrentPlayer?.Name + " controller=" + c.Name + " options=" + c.Options().Count
                + " suspended=" + game.Resolution.HasSuspendedEffect + " spellCompletion=" + (game.SpellCompletion != null)
                + " choice=" + (game.Player1.Choice != null || game.Player2.Choice != null)
                + (c.Choice == null ? "" : " choiceSource=" + c.Choice.SourceId + ":" + game.IdEntityDic[c.Choice.SourceId]?.Card.Id
                    + " action=" + c.Choice.ChoiceAction + " offers=" + c.Choice.Choices.Count
                    + " offers=[" + string.Join(",", c.Choice.Choices.Select(id => game.IdEntityDic[id].Card.Id)) + "]")
                + " hand=[" + string.Join(",", c.HandZone.Select(x => x.Card.Id + ":" + x.Zone?.Type + ":" + x.Cost + ":" + x.IsPlayableByPlayer)) + "]"
                + " mana=" + c.RemainingMana + " used=" + c.UsedMana + " base=" + c.BaseMana);
        if (!game.Process(task))
            throw new Exception("play card rejected: " + card.Card.Id + " suspected=" + game.Resolution.HasSuspendedEffect
                + " spellCompletion=" + (game.SpellCompletion != null) + " choice=" + (game.Player1.Choice != null || game.Player2.Choice != null)
                + " state=" + game.State + " step=" + game.Step + " current=" + game.CurrentPlayer?.Name + " mana=" + c.RemainingMana
                + " cost=" + card.Cost + " zone=" + card.Zone?.Type + " used=" + c.UsedMana + " base=" + c.BaseMana);
    }

    private static IPlayable PlayFromHand(Game game, Controller c, string id, ICharacter target = null, int mana = 10)
    {
        var card = ToHand(c, id);
        PlayCard(game, c, card, target, mana);
        return card;
    }

    private static void EndTurn(Game game, Controller c)
    {
        Check(game.CurrentPlayer == c, "end turn belongs to current player: " + c.Name);
        Check(game.Process(EndTurnTask.Any(c)), "end turn accepted: " + c.Name);
    }

    // End the first player's turn and the opponent's reply, returning to the first player's next turn.
    private static void RoundTrip(Game game, Controller first)
    {
        EndTurn(game, first);
        EndTurn(game, first.Opponent);
    }

    private static void Kill(Game game, Minion minion)
    {
        minion.ToBeDestroyed = true;
        game.DeathProcessingAndAuraUpdate();
    }

    private static void AnswerChoice(Game game, int optionIndex, string what)
    {
        var decision = game.GetPendingDecisions().Single();
        Check(optionIndex >= 0 && optionIndex < decision.Options.Count, what + ": option index in range");
        Check(game.TryAnswer(new DecisionAnswer(decision.Id, decision.ControllerId,
            new[] { decision.Options[optionIndex].OptionId }), out var why), what + ": choice accepted " + why);
    }

    private static IPlayable[] Offers(Game game, Controller c)
    {
        Check(c.Choice != null, "an offer choice is pending");
        return c.Choice.Choices.Select(id => (IPlayable)game.IdEntityDic[id]).ToArray();
    }

    private static int OfferIndexFor(Game game, Controller c, IPlayable deckCard)
    {
        var offers = Offers(game, c);
        for (int i = 0; i < offers.Length; i++)
            if (offers[i][DiscoverRealRules.BoundEntity] == deckCard.Id) return i;
        return -1;
    }

    private static Spell ModernQuest(Controller c, string id) =>
        c.SecretZone.ModernQuests.FirstOrDefault(q => q.Card.Id == id);

    private static Spell ObjectiveInPlay(Game game, Controller c, string id) =>
        game.IdEntityDic.Values.OfType<Spell>().FirstOrDefault(s => s.Controller == c && s.Card.Id == id
            && s.Zone == c.SecretZone);

    private static bool HasEnchant(Controller c, string id) =>
        c.AppliedEnchantments != null && c.AppliedEnchantments.Any(e => e.Card.Id == id);

    [GroupProof("priest2-batch")]
    internal static void Run()
    {
        RunCase(Registration, "registration, printed facts and Wild admission");
        RunCase(LoveEverlastingWindowAndExpiry, "ETC_335 first-spell window and end-of-turn expiry");
        RunCase(LoveEverlastingCounteredAndStacking, "ETC_335 countered first spell, stacking and floor");
        RunCase(LoveEverlastingClone, "ETC_335 clone/snapshot");
        RunCase(IlluminateDredgeDiscount, "TSC_210 Dredge, spell discount and normal draw");
        RunCase(IlluminateEdges, "TSC_210 empty/short deck, floor and clone");
        RunCase(RestInPeaceBasics, "VAC_457 both players, fresh copies and summon order");
        RunCase(RestInPeaceRanking, "VAC_457 printed-Cost ranking and live-cost independence");
        RunCase(RestInPeaceTieAndPrintedRanking_Entry, "VAC_457 random tie among highest printed-Cost deaths");
        RunCase(RestInPeaceEdges, "VAC_457 board space, no deaths, bounced/transformed and RNG");
        RunCase(RestInPeaceClone, "VAC_457 clone/snapshot with death ledger");
        RunCase(ThriveDeckDiscover, "LEG_CS3_028 deck Discover draws the chosen spell");
        RunCase(ThriveEdges, "LEG_CS3_028 duplicates, empty deck, full hand boundary and clone");
        RunCase(SeekGuidanceFullQuestline, "SW_433 Questline stages, Discover rewards, Xyrella and Purified Shard");
        RunCase(SeekGuidanceCostsAndTypes, "SW_433 paid/current Cost, wrong order and non-minion cards");
        RunCase(SeekGuidanceDiscoverEdges, "SW_433 deck Discover: duplicates, empty deck and full-hand burn");
        RunCase(SeekGuidanceFullHandReward, "SW_433 full-hand Xyrella reward waits for space");
        RunCase(SeekGuidanceRestrictionsAndClone, "SW_433 single-questline rule, enemy independence and clone");
        Console.WriteLine("PASS priest2-batch: ETC_335 (+ETC_335e) TSC_210 VAC_457 LEG_CS3_028 SW_433 (+SW_433t/t2/t3/t3a) "
            + "registered and verified; TTN_429 remains unimplemented (Titan, not in this batch)");
    }

    private static void RunCase(Action proof, string name)
    {
        try { proof(); }
        catch (Exception error) { throw new Exception("priest2-batch/" + name + ": " + error.Message, error); }
    }

    // ------------------------------------------------------------------ registration

    private static void Registration()
    {
        void WildOnly(Card card, string id)
        {
            Check(WildCatalog.IsPrinting(card) && WildCatalog.IsConstructed(id),
                id + " is a Wild printing and constructed-admitted");
            Check(CardClassRules.IsAllowedInDeck(card, CardClass.PRIEST), id + " legal in a Priest deck");
            Check(!CardClassRules.IsAllowedInDeck(card, CardClass.MAGE), id + " is not a Mage card");
            Check(!OfflinePoolPolicy.Load().IsStandard(card) && !StandardSets.CollectibleIds.Contains(id)
                && !Cards.StandardSets.Contains(card.Set), id + " stays out of Standard at 37.2");
            Check(EffectModules.ByDbfId.GetValueOrDefault(card.AssetId) == id, id + " registered as an effect module");
            Check(card.Implemented && card.ExcludeFromLegacyRandomPools, id + " implemented and out of legacy random pools");
        }

        void TokenOnly(Card card, string id)
        {
            Check(card != null && card.Id == id && card.Implemented && card.ExcludeFromLegacyRandomPools && !card.Collectible,
                id + " registered implemented, out of legacy random pools and not a collectible printing");
            Check(!WildCatalog.IsPrinting(card) && !WildCatalog.IsConstructed(id), id + " is not a constructed printing");
            Check(EffectModules.ByDbfId.GetValueOrDefault(card.AssetId) == id, id + " registered as an effect module");
            Check(card.Power != null, id + " has its script attached");
        }

        // ETC_335 真爱永恒 — official zhCN: 3-mana Priest Legendary Holy spell (BATTLE_OF_THE_BANDS), text
        // "你每个回合使用的第一张法术牌的法力值消耗减少（2）点。此效果持续到你在你的回合中未使用法术牌为止。"
        Card love = Cards.FromId(Love);
        Check(love != null && love.AssetId == 90959 && love.Id == Love && love.Name == "Love Everlasting"
            && love.Text == "Your first spell each turn costs (2) less. Lasts until you don't play a spell on your turn."
            && love.Type == CardType.SPELL && love.Cost == 3 && love.Class == CardClass.PRIEST
            && love.Rarity == Rarity.LEGENDARY && (int)love.Set == 1809 && love.Collectible,
            "ETC_335 DBF 90959, official facts name/text, 3-mana Priest Legendary spell, Festival of Legends 1809");
        Check(love[GameTag.ELITE] == 1 && love[GameTag.MULTIPLE_CLASSES] == 0 && love[GameTag.SPELL_SCHOOL] == 5
            && love[GameTag.QUEST_PROGRESS_TOTAL] == 1 && love[(GameTag)2311] == 1 && love[(GameTag)2329] == 1
            && love[GameTag.QUEST] == 0 && love[GameTag.SIDEQUEST] == 0 && love.Races.Count == 0 && love.RefTags.Count == 0,
            "ETC_335 pinned tags: Objective 2311, Objective Aura 2329, progress total 1, Holy 5, single-class Elite");
        Check(love.Power?.PowerTask != null && love.Power.Trigger != null, "ETC_335 Objective install + end-turn trigger");
        WildOnly(love, Love);

        // ETC_335e 永恒真爱 — official zhCN: "你每个回合使用的第一张法术牌的法力值消耗减少（2）点。"
        Card loveEnchant = Cards.FromId(LoveEnchant);
        Check(loveEnchant != null && loveEnchant.AssetId == 90960 && loveEnchant.Id == LoveEnchant
            && loveEnchant.Name == "Everlasting Love" && loveEnchant.Text == "Your first spell each turn costs (2) less."
            && loveEnchant.Type == CardType.ENCHANTMENT && loveEnchant.Cost == 0 && loveEnchant.Class == CardClass.PRIEST
            && (int)loveEnchant.Set == 1809 && !loveEnchant.Collectible
            && loveEnchant[GameTag.ELITE] == 0 && loveEnchant[GameTag.SPELL_SCHOOL] == 0
            && loveEnchant.Races.Count == 0 && loveEnchant.RefTags.Count == 0,
            "ETC_335e DBF 90960, official facts name/text, Priest enchantment (set 1809), uncollectible");
        Check(loveEnchant.Power?.Aura != null, "ETC_335e carries the Restless hand cost aura");
        TokenOnly(loveEnchant, LoveEnchant);

        // TSC_210 金光闪耀 — official zhCN: 0-mana Priest Common Holy spell (THE_SUNKEN_CITY), text
        // "探底。如果选中的是法术牌，使其法力值消耗减少（3）点。"
        Card illuminate = Cards.FromId(Illuminate);
        Check(illuminate != null && illuminate.AssetId == 72482 && illuminate.Id == Illuminate && illuminate.Name == "Illuminate"
            && illuminate.Text == "<b>Dredge</b>. If it's a spell,\nreduce its Cost by (3)."
            && illuminate.Type == CardType.SPELL && illuminate.Cost == 0 && illuminate.Class == CardClass.PRIEST
            && illuminate.Rarity == Rarity.COMMON && (int)illuminate.Set == 1658 && illuminate.Collectible,
            "TSC_210 DBF 72482, official facts name/text, 0-mana Priest Common spell, The Sunken City 1658");
        Check(illuminate[GameTag.ELITE] == 0 && illuminate[GameTag.MULTIPLE_CLASSES] == 0
            && illuminate[GameTag.SPELL_SCHOOL] == 5 && illuminate[(GameTag)2332] == 1 && illuminate.Races.Count == 0
            && illuminate.RefTags.Count == 0, "TSC_210 pinned tags: Dredge 2332, Holy 5, single-class Common");
        WildOnly(illuminate, Illuminate);

        // VAC_457 安息 — official zhCN: 3-mana Priest Rare Shadow spell (ISLAND_VACATION), text
        // "每个玩家分别召唤其在本局对战中死亡的法力值消耗最高的随从。"
        Card rest = Cards.FromId(RestInPeace);
        Check(rest != null && rest.AssetId == 109260 && rest.Id == RestInPeace && rest.Name == "Rest in Peace"
            && rest.Text == "[x]Each player summons\ntheir highest Cost minion\nthat died this game."
            && rest.Type == CardType.SPELL && rest.Cost == 3 && rest.Class == CardClass.PRIEST
            && rest.Rarity == Rarity.RARE && (int)rest.Set == 1905 && rest.Collectible,
            "VAC_457 DBF 109260, official facts name/text, 3-mana Priest Rare spell, Perils in Paradise 1905");
        Check(rest[GameTag.ELITE] == 0 && rest[GameTag.MULTIPLE_CLASSES] == 0 && rest[GameTag.SPELL_SCHOOL] == 6
            && rest.Races.Count == 0 && rest.RefTags.Count == 0, "VAC_457 pinned tags: Shadow 6, single-class Rare");
        Check(rest.Power?.PowerTask != null && rest.ConsumesHistory, "VAC_457 death-ledger script and history consumer");
        WildOnly(rest, RestInPeace);

        // LEG_CS3_028 暗中生长 — official zhCN: 2-mana Priest Rare Shadow spell (LEGACY, countAsCopyOfDbfId 66861),
        // mechanics DISCOVER; text "从你的牌库中发现一张法术牌。"
        Card thrive = Cards.FromId(Thrive);
        Check(thrive != null && thrive.AssetId == 130585 && thrive.Id == Thrive && thrive.Name == "Thrive in the Shadows"
            && thrive.Text == "<b>Discover</b> a spell from your deck."
            && thrive.Type == CardType.SPELL && thrive.Cost == 2 && thrive.Class == CardClass.PRIEST
            && thrive.Rarity == Rarity.RARE && (int)thrive.Set == 1635 && thrive.Collectible,
            "LEG_CS3_028 DBF 130585, official facts name/text, 2-mana Priest Rare spell, Legacy set 1635");
        Check(thrive[GameTag.ELITE] == 0 && thrive[GameTag.MULTIPLE_CLASSES] == 0 && thrive[GameTag.DISCOVER] == 1
            && thrive[GameTag.USE_DISCOVER_VISUALS] == 1 && thrive[GameTag.SPELL_SCHOOL] == 6
            && thrive[(GameTag)858] == 66861 && thrive[GameTag.DECK_RULE_COUNT_AS_COPY_OF_CARD_ID] == 66861
            && thrive.Races.Count == 0 && thrive.RefTags.Count == 0,
            "LEG_CS3_028 pinned tags: Discover visuals, Shadow 6, count-as-copy 66861 (both tags)");
        WildOnly(thrive, Thrive);

        // SW_433 寻求指引 — official zhCN: 1-mana Priest Legendary spell (STORMWIND), referencedTags DISCOVER; text
        // "任务线：使用法力值消耗为（2），（3），（4）的牌各一张。奖励：从你的牌库中发现一张牌。"
        Card seek = Cards.FromId(Seek);
        Check(seek != null && seek.AssetId == 64349 && seek.Id == Seek && seek.Name == "Seek Guidance"
            && seek.Text == "[x]<b>Questline:</b> Play a 2, 3,\nand 4-Cost card.\n<b>Reward:</b> <b>Discover</b> a card\nfrom your deck."
            && seek.Type == CardType.SPELL && seek.Cost == 1 && seek.Class == CardClass.PRIEST
            && seek.Rarity == Rarity.LEGENDARY && (int)seek.Set == 1578 && seek.Collectible,
            "SW_433 DBF 64349, official facts name/text, 1-mana Priest Legendary spell, Stormwind 1578");
        Check(seek[GameTag.ELITE] == 1 && seek[GameTag.MULTIPLE_CLASSES] == 0 && seek[GameTag.SPELL_SCHOOL] == 0
            && seek[GameTag.QUEST] == 0 && seek[GameTag.QUEST_PROGRESS_TOTAL] == 3
            && seek[QuestRules.QuestlineTag] == 1 && seek[GameTag.QUEST_REWARD_DATABASE_ID] == 64350
            && seek[GameTag.USE_DISCOVER_VISUALS] == 1 && seek.Races.Count == 0
            && seek.RefTags.Count == 1 && seek.RefTags[GameTag.DISCOVER] == 1,
            "SW_433 pinned tags: Questline 1725 without QUEST, progress total 3, reward DB 64350, Discover ref");
        Check(seek.IsQuest && seek.Power?.Trigger != null, "SW_433 is a playable modern quest with its stage trigger");
        WildOnly(seek, Seek);

        // SW_433t 发现虚空碎片 — official zhCN: "任务线：使用法力值消耗为（5）和（6）的牌各一张。奖励：从你的牌库中发现一张牌。"
        Card seek1 = Cards.FromId(Seek1);
        Check(seek1 != null && seek1.AssetId == 64350 && seek1.Id == Seek1 && seek1.Name == "Discover the Void Shard"
            && seek1.Text == "[x]<b>Questline:</b> Play a 5\nand 6-Cost card.\n<b>Reward:</b> <b>Discover</b> a card\nfrom your deck."
            && seek1.Type == CardType.SPELL && seek1.Cost == 1 && seek1.Class == CardClass.PRIEST
            && seek1.Rarity == Rarity.LEGENDARY && (int)seek1.Set == 1578 && !seek1.Collectible
            && seek1[GameTag.ELITE] == 1 && seek1[GameTag.MULTIPLE_CLASSES] == 0 && seek1[GameTag.SPELL_SCHOOL] == 0
            && seek1[GameTag.QUEST] == 0 && seek1[GameTag.QUEST_PROGRESS_TOTAL] == 2
            && seek1[QuestRules.QuestlineTag] == 1 && seek1[GameTag.HIDE_COST] == 1 && seek1[GameTag.DISCOVER] == 1
            && seek1[GameTag.USE_DISCOVER_VISUALS] == 1 && seek1[GameTag.QUEST_REWARD_DATABASE_ID] == 64352
            && seek1[(GameTag)1993] == 2 && seek1.IsQuest && seek1.Races.Count == 0 && seek1.RefTags.Count == 0,
            "SW_433t DBF 64350, second questline stage: hidden-cost 1-mana Legendary non-collectible, total 2, next 64352");
        TokenOnly(seek1, Seek1);

        // SW_433t2 照亮虚空 — official zhCN: "任务线：使用法力值消耗为（7）和（8）的牌各一张。奖励：圣徒泽瑞拉。"
        Card seek2 = Cards.FromId(Seek2);
        Check(seek2 != null && seek2.AssetId == 64352 && seek2.Id == Seek2 && seek2.Name == "Illuminate the Void"
            && seek2.Text == "[x]<b>Questline:</b> Play a 7\nand 8-Cost card.\n<b>Reward:</b> Xyrella,\nthe Sanctified."
            && seek2.Type == CardType.SPELL && seek2.Cost == 1 && seek2.Class == CardClass.PRIEST
            && seek2.Rarity == Rarity.LEGENDARY && (int)seek2.Set == 1578 && !seek2.Collectible
            && seek2[GameTag.ELITE] == 1 && seek2[GameTag.MULTIPLE_CLASSES] == 0 && seek2[GameTag.SPELL_SCHOOL] == 0
            && seek2[GameTag.QUEST] == 0 && seek2[GameTag.QUEST_PROGRESS_TOTAL] == 2
            && seek2[QuestRules.QuestlineTag] == 1 && seek2[GameTag.HIDE_COST] == 1
            && seek2[GameTag.QUEST_REWARD_DATABASE_ID] == 65723 && seek2[(GameTag)1993] == 3
            && seek2.IsQuest && seek2.Races.Count == 0 && seek2.RefTags.Count == 0,
            "SW_433t2 DBF 64352, final questline stage: hidden-cost 1-mana Legendary non-collectible, total 2, reward Xyrella");
        TokenOnly(seek2, Seek2);

        // SW_433t3 圣徒泽瑞拉 — official zhCN: 5-mana 7/7 Draenei minion, Taunt, Battlecry: shuffle the Purified Shard
        // into your deck. Text "嘲讽，战吼：将净化的碎片洗入你的牌库。"
        Card xy = Cards.FromId(Xyrella);
        Check(xy != null && xy.AssetId == 65723 && xy.Id == Xyrella && xy.Name == "Xyrella, the Sanctified"
            && xy.Text == "[x]<b>Taunt</b>\n<b>Battlecry:</b> Shuffle the\nPurified Shard into\nyour deck."
            && xy.Type == CardType.MINION && xy.Cost == 5 && xy.Class == CardClass.PRIEST
            && (int)xy.Set == 1578 && !xy.Collectible
            && xy[GameTag.ELITE] == 1 && xy[GameTag.MULTIPLE_CLASSES] == 0 && xy.ATK == 7 && xy.Health == 7
            && xy.Taunt && xy[GameTag.BATTLECRY] == 1 && xy.Races.Count == 1 && xy.IsRace(Race.DRAENEI)
            && xy.RefTags.Count == 0 && xy.Power?.PowerTask != null,
            "SW_433t3 DBF 65723, Xyrella: 5-mana Priest 7/7 Draenei Taunt Battlecry, non-collectible Legendary");
        TokenOnly(xy, Xyrella);

        // SW_433t3a 净化的碎片 — official zhCN: 10-mana Priest Holy spell, "消灭敌方英雄。"
        Card shard = Cards.FromId(Shard);
        Check(shard != null && shard.AssetId == 70897 && shard.Id == Shard && shard.Name == "Purified Shard"
            && shard.Text == "[x]Destroy the enemy hero."
            && shard.Type == CardType.SPELL && shard.Cost == 10 && shard.Class == CardClass.PRIEST
            && (int)shard.Set == 1578 && !shard.Collectible && shard[GameTag.ELITE] == 1
            && shard[GameTag.MULTIPLE_CLASSES] == 0 && shard[GameTag.SPELL_SCHOOL] == 5
            && shard.Races.Count == 0 && shard.RefTags.Count == 0 && shard.Power?.PowerTask != null,
            "SW_433t3a DBF 70897, Purified Shard: 10-mana Priest Holy spell, non-collectible Legendary, destroy enemy hero");
        TokenOnly(shard, Shard);

        // Registered quest definitions: totals 3 / 2 / 2, CardToHand reward Xyrella (stages 1-2 replace the reward
        // with their own Discover recipe). Xyrella, the Sanctified is the final reward in every stage definition.
        Check(QuestDefinition.TryGet(64349, out var def1) && def1.RequiredProgress == 3
            && def1.RewardKind == QuestRewardKind.CardToHand && def1.RewardCardId == Xyrella && !def1.Repeatable
            && QuestDefinition.TryGet(64350, out var def2) && def2.RequiredProgress == 2
            && def2.RewardKind == QuestRewardKind.CardToHand && def2.RewardCardId == Xyrella
            && QuestDefinition.TryGet(64352, out var def3) && def3.RequiredProgress == 2
            && def3.RewardKind == QuestRewardKind.CardToHand && def3.RewardCardId == Xyrella,
            "SW_433 stage quest definitions: 3 / 2 / 2 progress, CardToHand reward Xyrella (SW_433t3)");

        // Aman'Thul is implemented and registered by the separate Titan batch (WildTitanBatch / TitanRules), not by
        // this Priest module; it stays constructed-admitted there (round-3 Titan integration).
        Card titan = Cards.FromId(Titan);
        Check(titan != null && titan.Id == Titan && titan.AssetId == 97103 && titan.Name == "Aman'Thul"
            && titan.Implemented && titan.Power != null && WildCatalog.IsConstructed(Titan)
            && EffectModules.ByDbfId.ContainsKey(97103),
            "TTN_429 阿曼苏尔 is implemented and registered by the Titan batch outside this module");

        // Prior batch cards are untouched (sanity).
        Check(Cards.FromId("DEEP_026").Implemented && Cards.FromId("DEEP_026").ExcludeFromLegacyRandomPools,
            "prior Priest batch module DEEP_026 untouched");
    }

    // ------------------------------------------------------------------ ETC_335 真爱永恒

    private static void LoveEverlastingWindowAndExpiry()
    {
        var g = NewGame(seed: 41);
        var p = g.Player1; var opp = g.Player2;
        ClearHand(p); ClearHand(opp);
        SetDeck(p, Repeat(Cost4, 12)); SetDeck(opp, Repeat(Cost2, 12));
        var love = ToHand(p, Love);
        var explosion = ToHand(p, ArcaneExplosion); // 2-Cost spell, no target
        var fireball = ToHand(p, Fireball);         // 4-Cost spell, target
        var yeti = ToHand(p, Cost4);                // 4-Cost minion
        Check(explosion.Card.Cost == 2 && fireball.Card.Cost == 4 && yeti.Card.Cost == 4 && love.Card.Cost == 3,
            "fixture costs: 真爱永恒 3, Arcane Explosion 2, Fireball 4, Yeti 4");

        // Turn 1: Love Everlasting itself is the first spell played this turn. It costs its full 3 Mana and the
        // remaining hand spells are not discounted this turn.
        PlayCard(g, p, love);
        Check(p.UsedMana == 3 && love.Zone == p.SecretZone && ObjectiveRules.IsActive(love),
            "ETC_335 pays 3 and installs itself as the hero-zone Objective");
        var objective = ObjectiveInPlay(g, p, Love);
        Check(objective != null && ObjectiveRules.IsObjective(objective) && ObjectiveRules.IsActive(objective)
            && objective.Card[(GameTag)2311] == 1 && objective.Card[(GameTag)2329] == 1
            && objective.QuestProgress == 0 && objective.QuestTotalProgress == 1,
            "ETC_335 installs its Objective actor in the hero zone with the printed progress total 1");
        Check(HasEnchant(p, LoveEnchant) && p.AppliedEnchantments.Count(e => e.Card.Id == LoveEnchant) == 1,
            "ETC_335 attaches exactly one official ETC_335e player enchantment to its controller");
        Check(explosion.Cost == 2 && fireball.Cost == 4 && yeti.Cost == 4,
            "the casting turn's first spell is Love Everlasting itself: no hand spell is discounted on turn 1");

        // Turn 2: the effect persisted because a spell was played on turn 1; the Restless hand aura turns back on
        // at turn start. The first spell this turn costs 2 less, the second costs full, minions are untouched.
        EndTurn(g, p);
        Check(g.CurrentPlayer == opp && ObjectiveInPlay(g, p, Love) != null && HasEnchant(p, LoveEnchant),
            "after a turn with a spell, ETC_335 survives into the opponent's turn");
        EndTurn(g, opp);
        Check(g.CurrentPlayer == p && p.Hero.Health == 30, "back on the controller's next turn");
        Check(explosion.Cost == 0 && fireball.Cost == 2 && yeti.Cost == 4,
            "turn 2 first-spell window: 2-cost spell -> 0, 4-cost spell -> 2, 4-cost minion unchanged");
        PlayCard(g, p, explosion);
        Check(p.UsedMana == 0 && explosion.Zone == p.GraveyardZone, "the first spell is paid at its discounted Cost 0");
        Check(fireball.Cost == 4 && yeti.Cost == 4, "after the first spell, later spells return to full Cost immediately");
        Check(ObjectiveInPlay(g, p, Love) != null && HasEnchant(p, LoveEnchant),
            "ETC_335 remains active after the first spell; it only cares that a spell was played");
        PlayCard(g, p, fireball, target: opp.Hero);
        Check(p.UsedMana == 4 && opp.Hero.Health == 24,
            "the second spell this turn is paid at full Cost 4 and deals 6 damage");
        Check(ObjectiveInPlay(g, p, Love) != null && HasEnchant(p, LoveEnchant),
            "ETC_335 is still active after a turn with spells");

        // Turn 3: still active because turn 2 had spells. Add a spell to hand for the expiry check, then end the
        // turn without playing any spell: the effect ends at the end of that turn.
        RoundTrip(g, p);
        var blizzard = ToHand(p, Blizzard); // 6-cost spell
        g.DeathProcessingAndAuraUpdate();
        Check(ObjectiveInPlay(g, p, Love) != null && HasEnchant(p, LoveEnchant),
            "ETC_335 persists across consecutive turns that each played a spell");
        Check(blizzard.Cost == 4, "turn 3 first-spell window discounts Blizzard 6 -> 4");
        int handCount = p.HandZone.Count;
        EndTurn(g, p);
        Check(g.CurrentPlayer == opp, "turn ended normally");
        Check(ObjectiveInPlay(g, p, Love) == null && !HasEnchant(p, LoveEnchant),
            "ending a turn without playing a spell retires the Objective and removes its ETC_335e enchantment");
        Check(p.GraveyardZone.Any(card => card.Card.Id == Love) && p.SecretZone.ModernQuests.Count == 0,
            "the Objective leaves the hero zone for the graveyard on expiry");
        Check(blizzard.Cost == 6 && p.HandZone.Count == handCount,
            "expiry immediately restores the full Cost of spells still in hand");
        Check(p.HandZone.OfType<Spell>().All(s => s.Cost == s.Card.Cost),
            "no ETC_335e cost aura remains applied to any hand spell after expiry");
        EndTurn(g, opp);
        Check(ObjectiveInPlay(g, p, Love) == null && !HasEnchant(p, LoveEnchant) && blizzard.Cost == 6,
            "expired ETC_335 does not come back on later turns");

        // Drawing/adding a spell while the window is open discounts it; a spell in the deck is not touched.
        {
            var g2 = NewGame(seed: 43);
            var p2 = g2.Player1; var o2 = g2.Player2;
            ClearHand(p2); ClearHand(o2);
            SetDeck(p2, Repeat(Cost2, 8)); SetDeck(o2, Repeat(Cost2, 8));
            PlayCard(g2, p2, ToHand(p2, Love));
            RoundTrip(g2, p2);
            var drawn = ToHand(p2, ArcaneIntellect); // 3-cost spell enters hand during the open window
            var inDeck = ToDeck(p2, Fireball);
            g2.DeathProcessingAndAuraUpdate();
            Check(drawn.Cost == 1 && inDeck.Cost == 4,
                "a spell entering hand during the first-spell window costs 2 less; a spell in the deck keeps full Cost");
        }
    }

    private static void LoveEverlastingCounteredAndStacking()
    {
        // Patch 27.4.0: "Fixed a bug where Love Everlasting's discount was not used up if the first spell played
        // was Countered." The countered spell still consumes the first-spell window and still keeps the Objective
        // alive for that turn (a spell was played).
        {
            var g = NewGame(seed: 47);
            var p = g.Player1; var opp = g.Player2;
            ClearHand(p); ClearHand(opp);
            SetDeck(p, Repeat(Cost4, 12)); SetDeck(opp, Repeat(Cost2, 12));
            PlayCard(g, p, ToHand(p, Love));
            RoundTrip(g, p);
            var secret = (Spell)Entity.FromCard(opp, Cards.FromId(Counterspell));
            opp.SecretZone.Add(secret);
            secret.Power.Trigger.Activate(secret);
            var bolt = ToHand(p, Frostbolt);           // 2-cost spell, target
            var intellect = ToHand(p, ArcaneIntellect); // 3-cost spell
            var ball = ToHand(p, Fireball);            // 4-cost spell, target
            g.DeathProcessingAndAuraUpdate();
            Check(bolt.Cost == 0 && ball.Cost == 2 && intellect.Cost == 1,
                "before the counter, every hand spell is discounted by 2: Frostbolt 2 -> 0, Fireball 4 -> 2, Arcane Intellect 3 -> 1");
            PlayCard(g, p, bolt, target: opp.Hero);
            Check(opp.Hero.Health == 30 && bolt.Zone == p.GraveyardZone && opp.SecretZone.Count == 0,
                "the first spell is Countered and never deals damage");
            Check(p.UsedMana == 0 && p.CardsPlayedThisTurn.Any(c => c.Type == CardType.SPELL),
                "the Countered spell was still played and paid at its discounted 0 Mana");
            Check(ball.Cost == 4 && intellect.Cost == 3,
                "the countered first spell used up the discount: later spells this turn cost full");
            PlayCard(g, p, intellect);
            Check(p.UsedMana == 3, "second spell after the counter pays full 3 Mana");
            Check(ObjectiveInPlay(g, p, Love) != null && HasEnchant(p, LoveEnchant),
                "a Countered spell still counts as playing a spell, so the Objective survives");
            RoundTrip(g, p);
            Check(ObjectiveInPlay(g, p, Love) != null && ball.Cost == 2,
                "the following turn the window opens again (Fireball 4 -> 2)");
        }

        // Two copies stack: each active Objective contributes its own ETC_335e -2 aura to the first spell, floored
        // at 0. The second copy played in the same turn as the first is not discounted (the first consumed the
        // window); both expire together after a turn without any spell.
        {
            var g = NewGame(seed: 53);
            var p = g.Player1; var opp = g.Player2;
            ClearHand(p); ClearHand(opp);
            SetDeck(p, Repeat(Cost4, 12)); SetDeck(opp, Repeat(Cost2, 12));
            var love1 = ToHand(p, Love); var love2 = ToHand(p, Love);
            var bolt = ToHand(p, Frostbolt);   // 2-cost spell
            var ball = ToHand(p, Fireball);    // 4-cost spell
            PlayCard(g, p, love1);
            Check(p.UsedMana == 3 && ObjectiveInPlay(g, p, Love) != null, "first Love Everlasting installed");
            Check(love2.Cost == 3, "the second Love Everlasting in the same turn is not discounted");
            PlayCard(g, p, love2);
            Check(p.UsedMana == 3 && p.AppliedEnchantments.Count(e => e.Card.Id == LoveEnchant) == 2,
                "second Love Everlasting paid full 3 and added its own ETC_335e; two enchantments active");
            Check(g.IdEntityDic.Values.OfType<Spell>().Count(s => s.Controller == p && s.Card.Id == Love && s.Zone == p.SecretZone) == 2,
                "two Objective actors in the hero zone");
            RoundTrip(g, p);
            Check(bolt.Cost == 0 && ball.Cost == 0,
                "two -2 auras stack on the first spell: Frostbolt 2 -> 0 and Fireball 4 -> 0");
            PlayCard(g, p, ball, target: opp.Hero);
            Check(p.UsedMana == 0 && opp.Hero.Health == 24, "stacked first spell is free and resolves");
            Check(bolt.Cost == 2, "after the first spell both stacked auras are off: Frostbolt returns to 2");
            Check(ObjectiveInPlay(g, p, Love) != null && p.AppliedEnchantments.Count(e => e.Card.Id == LoveEnchant) == 2,
                "both Objectives survive the turn with a spell");
            RoundTrip(g, p);
            Check(bolt.Cost == 0, "next turn both auras open again");
            // End this turn without casting anything: both Objectives expire and both enchantments are removed.
            EndTurn(g, p);
            Check(ObjectiveInPlay(g, p, Love) == null && !HasEnchant(p, LoveEnchant),
                "a spell-less turn expires both copies at once");
            Check(p.GraveyardZone.Count(c => c.Card.Id == Love) == 2 && bolt.Cost == 2,
                "both Objective actors are in the graveyard and no discount remains");

            // A spell that costs 1 floors at 0 under a single aura.
            var g3 = NewGame(seed: 59);
            var p3 = g3.Player1;
            ClearHand(p3); SetDeck(p3, Repeat(Cost4, 12));
            PlayCard(g3, p3, ToHand(p3, Love));
            RoundTrip(g3, p3);
            var missile = ToHand(p3, "EX1_277"); // Arcane Missiles, 1-cost Mage spell
            g3.DeathProcessingAndAuraUpdate();
            Check(missile.Card.Cost == 1 && missile.Cost == 0, "a 1-cost first spell floors at 0 under -2");
            PlayCard(g3, p3, missile);
            Check(p3.UsedMana == 0 && missile.Zone == p3.GraveyardZone, "1-cost first spell is paid at 0");
        }
    }

    private static void LoveEverlastingClone()
    {
        var g = NewGame(seed: 61);
        var p = g.Player1; var opp = g.Player2;
        ClearHand(p); ClearHand(opp);
        SetDeck(p, Repeat(Cost4, 12)); SetDeck(opp, Repeat(Cost2, 12));
        var love = ToHand(p, Love);
        var bolt = ToHand(p, Frostbolt);
        var ball = ToHand(p, Fireball);
        PlayCard(g, p, love);
        RoundTrip(g, p);
        Check(ObjectiveInPlay(g, p, Love) != null && HasEnchant(p, LoveEnchant) && bolt.Cost == 0 && ball.Cost == 2,
            "active Objective + open window before cloning");
        var clone = g.CloneExact(history: true);
        Check(Canonical.State(g) == Canonical.State(clone), "ETC_335 active-state clone is canonical-identical");
        var c = clone.Player1; var co = clone.Player2;
        var cloneBolt = c.HandZone.OfType<Spell>().First(x => x.Card.Id == Frostbolt);
        var cloneBall = c.HandZone.OfType<Spell>().First(x => x.Card.Id == Fireball);
        Check(cloneBolt.Cost == 0 && cloneBall.Cost == 2 && HasEnchant(c, LoveEnchant)
            && ObjectiveInPlay(clone, c, Love) != null,
            "clone restores the Objective, ETC_335e aura and discounted costs");
        PlayCard(clone, c, cloneBolt, target: co.Hero);
        Check(co.Hero.Health == 27 && cloneBall.Cost == 4, "clone's first spell resolves, discounts are consumed only in clone");
        Check(Canonical.State(g) != Canonical.State(clone), "clone play diverges from original");
        Check(ball.Cost == 2 && opp.Hero.Health == 30 && ObjectiveInPlay(g, p, Love) != null,
            "original game is untouched by clone play");
        // The clone survives its spell turn, then expires on a spell-less turn without touching the original.
        RoundTrip(clone, c);
        Check(ObjectiveInPlay(clone, c, Love) != null, "clone Objective survived its spell turn");
        EndTurn(clone, c);
        Check(ObjectiveInPlay(clone, c, Love) == null && !HasEnchant(c, LoveEnchant),
            "clone Objective expires on the spell-less turn");
        Check(ObjectiveInPlay(g, p, Love) != null && HasEnchant(p, LoveEnchant),
            "original Objective unaffected by clone expiry");
    }

    // ------------------------------------------------------------------ TSC_210 金光闪耀

    private static void IlluminateDredgeDiscount()
    {
        // Bottom three (deck index 0 is the bottom; Dredge offers bottom-to-top left-to-right):
        // [Fireball (4 spell), Stonetusk Boar (1 minion), Frostbolt (2 spell)], filler, top Boulderfist Ogre.
        for (int pick = 0; pick < 3; pick++)
        {
            var g = NewGame(seed: 67);
            var p = g.Player1;
            ClearHand(p); SetDeck(p);
            var bottom = new[] { (IPlayable)ToDeck(p, Fireball), ToDeck(p, Cost1), ToDeck(p, Frostbolt) };
            var filler = ToDeck(p, Cost4);
            var top = ToDeck(p, Cost6);
            Check(bottom[0].Cost == 4 && bottom[1].Cost == 1 && bottom[2].Cost == 2,
                "Dredge fixture costs are 4 (Fireball spell), 1 (Boar minion), 2 (Frostbolt spell)");
            var spell = ToHand(p, Illuminate);
            PlayCard(g, p, spell, mana: 10);
            Check(p.RemainingMana == 10 && p.Choice != null && g.GetPendingDecisions().Single().Options.Count == 3,
                "TSC_210 is free and suspends on a three-card Dredge choice");
            Check(spell.Zone != p.GraveyardZone, "TSC_210 stays resolving while the Dredge choice is pending");
            AnswerChoice(g, pick, "TSC_210 pick " + pick);
            var chosen = bottom[pick];
            Check(p.Choice == null && !g.Resolution.HasSuspendedEffect && spell.Zone == p.GraveyardZone,
                "TSC_210 completes after the choice and resolves to the graveyard");
            Check(chosen.Zone == p.DeckZone && p.DeckZone.Last() == chosen && p.DeckZone.Count == 5,
                "TSC_210 puts the chosen physical card on top of the deck and does not draw");
            Check(p.HandZone.Count == 0, "Dredge does not draw or add cards to hand");
            Check(chosen.Card.Type == CardType.SPELL ? chosen.Cost == Math.Max(0, chosen.Card.Cost - 3) : chosen.Cost == chosen.Card.Cost,
                "the chosen spell has its Cost reduced by (3) floored at 0; a chosen non-spell keeps its Cost");
            Check(bottom.Where((card, index) => index != pick).All(card => card.Zone == p.DeckZone
                && card.Cost == card.Card.Cost), "unchosen cards stay in the deck at their original Costs");
            Check(filler.Zone == p.DeckZone && filler.Cost == 4 && top.Zone == p.DeckZone && top.Cost == 6,
                "deeper deck cards are untouched");
            // The other two bottom cards keep their relative order after the chosen one is moved to the top.
            var expectedOrder = new List<IPlayable>();
            for (int i = 0; i < 3; i++) if (i != pick) expectedOrder.Add(bottom[i]);
            expectedOrder.Add(filler); expectedOrder.Add(top); expectedOrder.Add(chosen);
            Check(p.DeckZone.ToArray().SequenceEqual(expectedOrder), "Dredge preserves the order of the rest of the deck");
            // Normal draw yields the discounted physical spell; the reduction is permanent in hand.
            var drawn = Generic.Draw(p);
            Check(drawn == chosen && chosen.Zone == p.HandZone && p.HandZone.Count == 1,
                "the chosen card is the next normal draw");
            if (chosen.Card.Type == CardType.SPELL)
            {
                Check(chosen.Cost == Math.Max(0, chosen.Card.Cost - 3), "drawn spell keeps its -3 Cost in hand");
                if (chosen.Card.Id == Fireball)
                {
                    PlayCard(g, p, chosen, target: p.Opponent.Hero);
                    Check(p.UsedMana == 1 && p.Opponent.Hero.Health == 24,
                        "the 4-cost Fireball chosen by TSC_210 is paid at 1 Mana and deals 6 damage");
                }
                else if (chosen.Card.Id == Frostbolt)
                {
                    PlayCard(g, p, chosen, target: p.Opponent.Hero);
                    Check(p.UsedMana == 0 && p.Opponent.Hero.Health == 27,
                        "the 2-cost Frostbolt chosen by TSC_210 floors at 0 Mana and deals 3 damage");
                }
            }
            else
            {
                Check(chosen.Cost == 1, "the chosen 1-cost minion is not discounted");
                PlayCard(g, p, chosen);
                Check(p.UsedMana == 1 && chosen.Zone == p.BoardZone, "chosen minion is played at its unchanged Cost 1");
            }
        }

        // Cost floor: 2-, 3-, 0-cost and a pre-discounted 1-cost spell all end at 0 (a 4-cost at 1).
        foreach (var (id, preset) in new[] { (Frostbolt, -1), (ArcaneIntellect, -1), ("CS2_008", -1), (Fireball, 1) })
        {
            var g = NewGame(seed: 71);
            var p = g.Player1;
            ClearHand(p); SetDeck(p);
            var chosen = ToDeck(p, id);
            if (preset >= 0) Effects.SetCost(preset).ApplyTo(chosen);
            ToDeck(p, Cost1); ToDeck(p, Cost4);
            int before = chosen.Cost;
            PlayCard(g, p, ToHand(p, Illuminate), mana: 10);
            AnswerChoice(g, 0, "TSC_210 floor pick " + id);
            Check(p.DeckZone.Last() == chosen && chosen.Cost == Math.Max(0, before - 3),
                id + " at current Cost " + before + " becomes " + Math.Max(0, before - 3) + " after TSC_210");
        }
    }

    private static void IlluminateEdges()
    {
        // Empty deck: no offers, no choice, no crash, spell resolves to the graveyard.
        {
            var g = NewGame(seed: 73);
            var p = g.Player1;
            ClearHand(p); SetDeck(p);
            var spell = ToHand(p, Illuminate);
            PlayCard(g, p, spell);
            Check(p.Choice == null && !g.Resolution.HasSuspendedEffect && spell.Zone == p.GraveyardZone
                && p.HandZone.Count == 0 && p.DeckZone.IsEmpty, "TSC_210 on an empty deck resolves with no choice or draw");
        }

        // Two-card deck: only the two available bottom cards are offered; choosing the spell discounts it.
        {
            var g = NewGame(seed: 79);
            var p = g.Player1;
            ClearHand(p); SetDeck(p);
            var boar = ToDeck(p, Cost1);
            var ball = ToDeck(p, Fireball);
            var spell = ToHand(p, Illuminate);
            PlayCard(g, p, spell);
            Check(p.Choice != null && Offers(g, p).Length == 2, "short two-card deck offers exactly its two cards");
            AnswerChoice(g, 1, "TSC_210 two-card pick Fireball");
            Check(ball.Zone == p.DeckZone && p.DeckZone.Last() == ball && ball.Cost == 1 && boar.Cost == 1
                && p.DeckZone.Count == 2 && p.HandZone.Count == 0,
                "two-card Dredge puts the chosen discounted Fireball on top; the Boar stays below");
        }

        // A permanently discounted spell on top stays discounted through the next turn (no temporary expiry).
        {
            var g = NewGame(seed: 83);
            var p = g.Player1; var opp = g.Player2;
            ClearHand(p); ClearHand(opp);
            SetDeck(p, Repeat(Cost4, 8)); SetDeck(opp, Repeat(Cost2, 8));
            SetDeck(p, Fireball, Cost1, Frostbolt);
            PlayCard(g, p, ToHand(p, Illuminate));
            AnswerChoice(g, 0, "TSC_210 persistent discount pick");
            var ball = p.DeckZone.Last();
            Check(ball.Card.Id == Fireball && ball.Cost == 1, "Fireball on top is at 1 before passing turns");
            EndTurn(g, p);
            Check(ball.Zone == p.DeckZone && p.DeckZone.Last() == ball && ball.Cost == 1,
                "discount persists on the deck card across the end of the turn");
            EndTurn(g, opp);
            Check(ball.Zone == p.HandZone && ball.Cost == 1 && p.HandZone.Contains(ball),
                "drawn by the next turn start, the Fireball is still at 1 Mana");
        }

        // Clone/snapshot: canonical equality with a discounted spell sitting on top of the deck; drawing in the
        // clone keeps the reduction and does not change the original.
        {
            var g = NewGame(seed: 89);
            var p = g.Player1;
            ClearHand(p); SetDeck(p, Fireball, Cost1, Frostbolt);
            PlayCard(g, p, ToHand(p, Illuminate));
            AnswerChoice(g, 2, "TSC_210 clone pick Frostbolt");
            var frost = p.DeckZone.Last();
            Check(frost.Card.Id == Frostbolt && frost.Cost == 0, "Frostbolt on top at 0 before cloning");
            var clone = g.CloneExact(history: true);
            Check(Canonical.State(g) == Canonical.State(clone), "TSC_210 deck-card discount clone is canonical-identical");
            var cp = clone.Player1;
            var cloneFrost = cp.DeckZone.Last();
            Check(cloneFrost.Card.Id == Frostbolt && cloneFrost.Cost == 0, "clone keeps the discounted top card");
            var cdrawn = Generic.Draw(cp);
            Check(cdrawn == cloneFrost && cp.HandZone.Single() == cloneFrost && cloneFrost.Cost == 0,
                "clone draws its own discounted Frostbolt");
            Check(p.HandZone.Count == 0 && p.DeckZone.Last() == frost && frost.Cost == 0,
                "original deck unchanged by clone draw");
        }
    }

    // ------------------------------------------------------------------ VAC_457 安息

    private static void RestInPeaceBasics()
    {
        var g = NewGame(seed: 97);
        var p = g.Player1; var opp = g.Player2;
        ClearHand(p); ClearHand(opp); SetDeck(p, Repeat(Cost4, 12)); SetDeck(opp, Repeat(Cost2, 12));
        Check(Cards.FromId(Cost2).Cost == 2 && Cards.FromId(Cost4).Cost == 4 && Cards.FromId(Cost6).Cost == 6
            && Cards.FromId(Cost8).Cost == 8, "fixture printed costs 2/4/6/8");

        // Friendly deaths: 2, 6 (buffed before death), 4. Enemy deaths: 2 then 6 (buffed). Highest is 6 on both sides.
        var pLow = PutOnBoard(p, Cost2); Kill(g, pLow);
        var pHigh = PutOnBoard(p, Cost6);
        pHigh.AttackDamage = 12; pHigh.BaseHealth = 3;
        Kill(g, pHigh);
        var pMid = PutOnBoard(p, Cost4); Kill(g, pMid);
        var oLow = PutOnBoard(opp, Cost2); Kill(g, oLow);
        var oHigh = PutOnBoard(opp, Cost6); oHigh.AttackDamage = 11; oHigh.BaseHealth = 2;
        Kill(g, oHigh);
        Check(p.BoardZone.Count == 0 && opp.BoardZone.Count == 0, "all fixture minions died");
        Check(pLow.Zone == p.GraveyardZone && pHigh.Zone == p.GraveyardZone && oHigh.Zone == opp.GraveyardZone,
            "dead minions rest in their controllers' graveyards");
        Check(g.HistoryFacts.Query.Deaths().Count() == 5, "all five minion deaths are recorded in the ledger");

        // Play Rest in Peace. Both players get fresh base copies of their own highest-Cost dead minion.
        PlayFromHand(g, p, RestInPeace, mana: 10);
        Check(p.BoardZone.Count == 1 && opp.BoardZone.Count == 1,
            "VAC_457 summons one minion for the caster and one for the opponent");
        var mine = p.BoardZone.Single(); var theirs = opp.BoardZone.Single();
        Check(mine.Card.Id == Cost6 && theirs.Card.Id == Cost6, "both players summon their 6-Cost dead minion");
        Check(mine.Id != pHigh.Id && theirs.Id != oHigh.Id, "resurrected minions are new entities, not the dead ones");
        Check(mine.Cost == 6 && mine.AttackDamage == 6 && mine.Health == 7 && mine.BaseHealth == 7
            && (mine.AppliedEnchantments == null || mine.AppliedEnchantments.Count == 0),
            "friendly resurrection is a fresh base Boulderfist Ogre (6 Mana 6/7), without the dead copy's +Attack and reduced Health");
        Check(theirs.Cost == 6 && theirs.AttackDamage == 6 && theirs.Health == 7 && theirs.BaseHealth == 7
            && (theirs.AppliedEnchantments == null || theirs.AppliedEnchantments.Count == 0),
            "enemy resurrection is a fresh base Boulderfist Ogre as well");
        Check(p.HandZone.Count == 0 && pHigh.Zone == p.GraveyardZone && oHigh.Zone == opp.GraveyardZone,
            "the dead originals remain in the graveyards and VAC_457 itself was played from hand");
        var summons = g.HistoryFacts.Query.Summons().ToArray();
        Check(summons.Length >= 2 && summons[^2].ControllerId == p.Id && summons[^1].ControllerId == opp.Id
            && summons[^2].EntityId == mine.Id && summons[^1].EntityId == theirs.Id,
            "caster's summon resolves before the opponent's");

        // A second cast again summons one fresh copy per player from the same persistent death ledger.
        PlayFromHand(g, p, RestInPeace, mana: 10);
        Check(p.BoardZone.Count == 2 && opp.BoardZone.Count == 2
            && p.BoardZone.Count(m => m.Card.Id == Cost6) == 2 && opp.BoardZone.Count(m => m.Card.Id == Cost6) == 2,
            "a second VAC_457 summons another fresh copy for each player");
    }

    // Printed Cost of the dead form decides; a live Cost reduction/increase on the minion does not change ranking,
    // and the resurrected copy returns at base stats/Cost/keywords.
    private static void RestInPeaceRanking()
    {
        {
            var g = NewGame(seed: 139);
            var p = g.Player1; var opp = g.Player2;
            ClearHand(p); ClearHand(opp); SetDeck(p, Repeat(Cost4, 10)); SetDeck(opp, Repeat(Cost2, 10));
            var cheapPrinted = PutOnBoard(p, Cost2); cheapPrinted.Cost = 9; Kill(g, cheapPrinted);
            var bigPrinted = PutOnBoard(p, Cost8); bigPrinted.Cost = 0; Kill(g, bigPrinted);
            PlayFromHand(g, p, RestInPeace, mana: 10);
            var summoned = p.BoardZone.Single();
            Check(summoned.Card.Id == Cost8 && summoned.Cost == 8 && summoned.AttackDamage == 8 && summoned.Health == 8,
                "a printed-8 minion played at live Cost 0 outranks a printed-2 minion raised to live Cost 9, and returns at 8 Mana 8/8");
        }
        {
            var g = NewGame(seed: 149);
            var p = g.Player1; var opp = g.Player2;
            ClearHand(p); ClearHand(opp); SetDeck(p, Repeat(Cost4, 10)); SetDeck(opp, Repeat(Cost2, 10));
            var yeti = PutOnBoard(p, Cost4);
            yeti.AttackDamage = 1; yeti.BaseHealth = 1;
            Kill(g, yeti);
            var taunt = PutOnBoard(p, Cost8); // Ironbark Protector, printed Taunt
            taunt.HasTaunt = false;           // taunt removed before death comes back from the base card
            Kill(g, taunt);
            PlayFromHand(g, p, RestInPeace, mana: 10);
            var copy = p.BoardZone.Single();
            Check(copy.Card.Id == Cost8 && copy.Cost == 8 && copy.AttackDamage == 8 && copy.Health == 8 && copy.HasTaunt
                && (copy.AppliedEnchantments == null || copy.AppliedEnchantments.Count == 0),
                "resurrected Ironbark Protector is a fresh 8/8 Taunt at base Cost 8");
        }
    }

    // A tie at the highest printed Cost is broken uniformly at random with the game RNG over the tied deaths in
    // death order. A 6-Cost death outranks lower-cost deaths that carried higher live Cost.
    private static void RestInPeaceTieAndPrintedRanking()
    {
        for (int seed = 101; seed <= 106; seed++)
        {
            var g = NewGame(seed: seed);
            var p = g.Player1; var opp = g.Player2;
            ClearHand(p); ClearHand(opp); SetDeck(p, Repeat(Cost4, 10)); SetDeck(opp, Repeat(Cost2, 10));
            var first6 = PutOnBoard(p, Cost6); Kill(g, first6);
            var second6 = PutOnBoard(p, "CS2_213"); // Reckless Rocketeer, also printed 6
            second6.Cost = 0; Kill(g, second6);
            var raised2 = PutOnBoard(p, Cost2); raised2.Cost = 9; Kill(g, raised2);
            var enemy4 = PutOnBoard(opp, Cost4); enemy4.Cost = 0; Kill(g, enemy4);
            var enemy6 = PutOnBoard(opp, "CS2_213"); enemy6.Cost = 1; Kill(g, enemy6);
            Check(Cards.FromId("CS2_213").Cost == 6, "Reckless Rocketeer printed Cost 6");
            var friendlyDeaths = g.HistoryFacts.Query.Deaths().Where(d => d.ControllerId == p.Id).ToArray();
            var friendlyTies = friendlyDeaths.Where(d => d.Definition.ReadDefinition().Cost == 6).ToArray();
            Check(friendlyDeaths.Length == 3 && friendlyTies.Length == 2
                && friendlyTies.Any(d => d.EntityId == first6.Id) && friendlyTies.Any(d => d.EntityId == second6.Id)
                && friendlyDeaths.Any(d => d.EntityId == raised2.Id && d.CostAtDeath == 9),
                "printed-Cost ties rank a discounted 6 and a 0-Cost-played 6 together; a 9-live-Cost 2 stays at printed 2");
            var random = g.Random.Clone();
            string expectedFriendly = friendlyTies[random.Next(friendlyTies.Length)].Definition.Materialize().Id;
            var enemyDeaths = g.HistoryFacts.Query.Deaths().Where(d => d.ControllerId == opp.Id).ToArray();
            var enemyTies = enemyDeaths.Where(d => d.Definition.ReadDefinition().Cost == 6).ToArray();
            Check(enemyTies.Length == 1 && enemyTies[0].EntityId == enemy6.Id,
                "enemy's discounted 6-Cost death outranks the discounted 4-Cost death");
            PlayFromHand(g, p, RestInPeace, mana: 10);
            Check(p.BoardZone.Count == 1 && p.BoardZone.Single().Card.Id == expectedFriendly,
                "seed " + seed + ": random tie pick among printed-6 deaths matches the seeded RNG oracle; 9-Cost live 2 ignored");
            Check(opp.BoardZone.Count == 1 && opp.BoardZone.Single().Card.Id == "CS2_213" && opp.BoardZone.Single().Cost == 6,
                "enemy receives the fresh printed-6 Reckless Rocketeer");
        }
    }

    private static void RestInPeaceTieAndPrintedRanking_Entry()
    {
        RestInPeaceTieAndPrintedRanking();
    }

    private static void RestInPeaceEdges()
    {
        // No dead minions at all: nothing happens.
        {
            var g = NewGame(seed: 107);
            var p = g.Player1; var opp = g.Player2;
            ClearHand(p); ClearHand(opp); SetDeck(p, Repeat(Cost4, 10)); SetDeck(opp, Repeat(Cost2, 10));
            var spell = ToHand(p, RestInPeace);
            PlayCard(g, p, spell, mana: 10);
            Check(p.BoardZone.Count == 0 && opp.BoardZone.Count == 0 && spell.Zone == p.GraveyardZone
                && p.UsedMana == 3, "VAC_457 with no deaths summons nothing for either player");
        }

        // Only the enemy has dead minions: caster gets nothing, enemy gets its highest.
        {
            var g = NewGame(seed: 109);
            var p = g.Player1; var opp = g.Player2;
            ClearHand(p); ClearHand(opp); SetDeck(p, Repeat(Cost4, 10)); SetDeck(opp, Repeat(Cost2, 10));
            var deadLow = PutOnBoard(opp, Cost2); Kill(g, deadLow);
            var deadHigh = PutOnBoard(opp, Cost5); Kill(g, deadHigh);
            PlayFromHand(g, p, RestInPeace, mana: 10);
            Check(p.BoardZone.Count == 0 && opp.BoardZone.Count == 1 && opp.BoardZone.Single().Card.Id == Cost5
                && opp.BoardZone.Single().Cost == 5, "enemy-only death ledger: only the opponent summons their highest");
        }

        // Only the caster has dead minions: enemy gets nothing.
        {
            var g = NewGame(seed: 113);
            var p = g.Player1; var opp = g.Player2;
            ClearHand(p); ClearHand(opp); SetDeck(p, Repeat(Cost4, 10)); SetDeck(opp, Repeat(Cost2, 10));
            var deadLow = PutOnBoard(p, Cost1); Kill(g, deadLow);
            var deadHigh = PutOnBoard(p, Cost7); Kill(g, deadHigh);
            PlayFromHand(g, p, RestInPeace, mana: 10);
            Check(p.BoardZone.Count == 1 && p.BoardZone.Single().Card.Id == Cost7 && opp.BoardZone.Count == 0,
                "caster-only death ledger: only the caster summons their highest");
        }

        // Full board: that player cannot summon; the other player still resolves independently. Board full on both
        // sides summons nothing and consults no RNG.
        {
            var g = NewGame(seed: 127);
            var p = g.Player1; var opp = g.Player2;
            ClearHand(p); ClearHand(opp); SetDeck(p, Repeat(Cost4, 10)); SetDeck(opp, Repeat(Cost2, 10));
            var dead = PutOnBoard(p, Cost6); Kill(g, dead);
            var deadEnemy = PutOnBoard(opp, Cost4); Kill(g, deadEnemy);
            for (int i = 0; i < 7; i++) PutOnBoard(p, Cost1);
            Check(p.BoardZone.IsFull && !opp.BoardZone.IsFull, "caster board is full");
            PlayFromHand(g, p, RestInPeace, mana: 10);
            Check(p.BoardZone.Count == 7 && p.BoardZone.All(m => m.Card.Id == Cost1),
                "caster with a full board summons nothing (their 6-Cost dead minion is not placed or lost)");
            Check(opp.BoardZone.Count == 1 && opp.BoardZone.Single().Card.Id == Cost4,
                "opponent still summons their highest dead minion while caster's board is full");
        }
        {
            var g = NewGame(seed: 131);
            var p = g.Player1; var opp = g.Player2;
            ClearHand(p); ClearHand(opp); SetDeck(p, Repeat(Cost4, 10)); SetDeck(opp, Repeat(Cost2, 10));
            var dead = PutOnBoard(p, Cost6); Kill(g, dead);
            var deadEnemy = PutOnBoard(opp, Cost4); Kill(g, deadEnemy);
            for (int i = 0; i < 7; i++) PutOnBoard(p, Cost1);
            for (int i = 0; i < 7; i++) PutOnBoard(opp, Cost2);
            var rngBefore = g.Random.Clone();
            PlayFromHand(g, p, RestInPeace, mana: 10);
            Check(p.BoardZone.Count == 7 && opp.BoardZone.Count == 7, "both full boards: VAC_457 summons nothing");
            Check(g.Random.Next(1000) == rngBefore.Next(1000), "no RNG consumed when both summons are skipped");
        }

        // Minions that leave play without dying are not in the death ledger. Transform a high-Cost minion into a
        // 1-Cost Boar before it dies: only the Boar form died and only it can be summoned.
        {
            var g = NewGame(seed: 137);
            var p = g.Player1; var opp = g.Player2;
            ClearHand(p); ClearHand(opp); SetDeck(p, Repeat(Cost4, 10)); SetDeck(opp, Repeat(Cost2, 10));
            var dead5 = PutOnBoard(p, Cost5); Kill(g, dead5);
            var bounced = PutOnBoard(p, Cost8);
            Check(Generic.ReturnToHandBlock(p, bounced), "bounce accepted");
            g.DeathProcessingAndAuraUpdate();
            Check(bounced.Zone == p.HandZone && !g.HistoryFacts.Query.Deaths().Any(d => d.EntityId == bounced.Id),
                "a bounced 8-Cost minion never died");
            var transformed = PutOnBoard(p, Cost7);
            Generic.ChangeEntityBlock(p, transformed, Cards.FromId(Cost1), true);
            g.DeathProcessingAndAuraUpdate();
            var boar = p.BoardZone.Single();
            Check(boar.Card.Id == Cost1, "the 7-Cost minion was transformed into a 1-Cost Boar");
            Kill(g, boar);
            PlayFromHand(g, p, RestInPeace, mana: 10);
            Check(p.BoardZone.Count == 1 && p.BoardZone.Single().Card.Id == Cost5,
                "only minions that actually died on the board are eligible: the highest dead is the 5-Cost minion, "
                + "not the bounced 8-Cost or the original 7-Cost before the transform");
        }
    }

    private static void RestInPeaceClone()
    {
        // Clone/snapshot after deaths but before VAC_457: canonical state includes the death ledger (ConsumesHistory),
        // the clone resolves its own summon, and the original stays untouched with identical history facts.
        var g = NewGame(seed: 151);
        var p = g.Player1; var opp = g.Player2;
        ClearHand(p); ClearHand(opp); SetDeck(p, Repeat(Cost4, 10)); SetDeck(opp, Repeat(Cost2, 10));
        var dead = PutOnBoard(p, Cost6); dead.AttackDamage = 15; Kill(g, dead);
        var deadEnemy = PutOnBoard(opp, Cost5); Kill(g, deadEnemy);
        var spell = ToHand(p, RestInPeace);
        Check(g.HistoryFacts.HasConsumers && g.HistoryFacts.Query.Deaths().Count() == 2,
            "history facts and death ledger present before cloning");
        var clone = g.CloneExact(history: true);
        Check(Canonical.State(g) == Canonical.State(clone), "VAC_457 pre-resolution clone is canonical-identical");
        var cp = clone.Player1; var cOpp = clone.Player2;
        var cloneSpell = cp.HandZone.Single(card => card.Card.Id == RestInPeace);
        PlayCard(clone, cp, cloneSpell, mana: 10);
        Check(cp.BoardZone.Count == 1 && cp.BoardZone.Single().Card.Id == Cost6 && cp.BoardZone.Single().AttackDamage == 6
            && cOpp.BoardZone.Count == 1 && cOpp.BoardZone.Single().Card.Id == Cost5,
            "clone resurrects fresh base copies for both players");
        Check(p.BoardZone.Count == 0 && opp.BoardZone.Count == 0 && spell.Zone == p.HandZone,
            "original game unaffected by clone's VAC_457");
        Check(Canonical.State(g) != Canonical.State(clone), "clone and original diverge");
    }

    // ------------------------------------------------------------------ LEG_CS3_028 暗中生长

    private static void ThriveDeckDiscover()
    {
        var g = NewGame(seed: 157);
        var p = g.Player1;
        ClearHand(p); SetDeck(p);
        var boar = ToDeck(p, Cost1);        // minion: never offered
        var ball = ToDeck(p, Fireball);     // spell
        var frost = ToDeck(p, Frostbolt);   // spell
        var intellect = ToDeck(p, ArcaneIntellect); // spell
        var yeti = ToDeck(p, Cost4);        // minion
        int deckBefore = p.DeckZone.Count;
        var spell = ToHand(p, Thrive);
        PlayCard(g, p, spell, mana: 10);
        Check(p.UsedMana == 2 && p.Choice != null && Offers(g, p).Length == 3,
            "LEG_CS3_028 costs 2 and opens a three-offer Discover");
        var offers = Offers(g, p);
        var realIds = offers.Select(o => o[DiscoverRealRules.BoundEntity]).ToArray();
        Check(realIds.All(id => id != 0) && realIds.Distinct().Count() == 3
            && new[] { ball.Id, frost.Id, intellect.Id }.OrderBy(x => x).SequenceEqual(realIds.OrderBy(x => x)),
            "only the three distinct spells in the actual deck are offered, bound to their physical entities");
        Check(offers.All(o => o.Card.Type == CardType.SPELL), "every offer is a spell");
        Check(p.HandZone.Count == 0 && p.DeckZone.Count == deckBefore, "the deck is untouched while Discover is pending");
        int pick = OfferIndexFor(g, p, frost);
        Check(pick >= 0, "Frostbolt offer is bound to the physical Frostbolt in the deck");
        AnswerChoice(g, pick, "LEG_CS3_028 pick Frostbolt");
        Check(p.Choice == null && !g.Resolution.HasSuspendedEffect && spell.Zone == p.GraveyardZone,
            "LEG_CS3_028 resolves to the graveyard after the choice");
        Check(frost.Zone == p.HandZone && p.HandZone.Single() == frost && p.DeckZone.Count == deckBefore - 1,
            "the chosen spell is drawn to hand as the same physical card (no extra copy, deck shrinks by 1)");
        Check(p.DeckZone.Contains(ball) && p.DeckZone.Contains(intellect) && p.DeckZone.Contains(boar) && p.DeckZone.Contains(yeti)
            && ball.Zone == p.DeckZone && intellect.Zone == p.DeckZone, "unchosen spells and non-spell cards stay in the deck");
        Check(frost.Cost == 2, "drawing the chosen spell does not change its Cost");
    }

    private static void ThriveEdges()
    {
        // Duplicates collapse to distinct spell identities; one physical copy is bound and drawn, the other stays.
        {
            var g = NewGame(seed: 167);
            var p = g.Player1;
            ClearHand(p); SetDeck(p);
            var ballA = ToDeck(p, Fireball);
            var ballB = ToDeck(p, Fireball);
            var frost = ToDeck(p, Frostbolt);
            var boar = ToDeck(p, Cost1);
            PlayCard(g, p, ToHand(p, Thrive), mana: 10);
            Check(p.Choice != null && Offers(g, p).Length == 2, "two distinct spell identities in deck -> two offers");
            var offers = Offers(g, p);
            int fireballOffer = -1;
            long fireballBound = 0;
            for (int i = 0; i < offers.Length; i++)
                if (offers[i].Card.Id == Fireball) { fireballOffer = i; fireballBound = offers[i][DiscoverRealRules.BoundEntity]; }
            Check(fireballOffer >= 0 && (fireballBound == ballA.Id || fireballBound == ballB.Id),
                "the Fireball offer is bound to exactly one of the two physical Fireballs");
            AnswerChoice(g, fireballOffer, "LEG_CS3_028 duplicate identity pick");
            var chosen = fireballBound == ballA.Id ? ballA : ballB;
            var other = ReferenceEquals(chosen, ballA) ? ballB : ballA;
            Check(p.HandZone.Single() == chosen && chosen.Zone == p.HandZone && other.Zone == p.DeckZone
                && p.DeckZone.Contains(other) && p.DeckZone.Contains(frost) && p.DeckZone.Contains(boar),
                "one physical copy of the duplicated spell is drawn; its twin and the other cards remain in the deck");
        }

        // Empty deck / no spells in deck: no Discover, no draw, no fatigue.
        foreach (var deck in new[] { new string[0], new[] { Cost1, Cost4, Cost6 } })
        {
            var g = NewGame(seed: 173);
            var p = g.Player1;
            ClearHand(p); SetDeck(p, deck);
            var spell = ToHand(p, Thrive);
            PlayCard(g, p, spell, mana: 10);
            Check(p.Choice == null && !g.Resolution.HasSuspendedEffect && spell.Zone == p.GraveyardZone
                && p.UsedMana == 2 && p.HandZone.Count == 0 && p.Hero.Health == 30 && p.DeckZone.Count == deck.Length,
                "Thrive with " + (deck.Length == 0 ? "an empty deck" : "no spells in deck") + ": no Discover, no draw, no fatigue");
        }

        // A single spell in deck is the only offer; playing Thrive from a 10-card hand leaves 9, so the chosen
        // normal draw fills the freed 10th slot (it is not an overdraw; Thrive has no other draw to refill the hand).
        {
            var g = NewGame(seed: 179);
            var p = g.Player1;
            ClearHand(p); SetDeck(p, Frostbolt, Cost4);
            while (p.HandZone.Count < 9) ToHand(p, Cost2);
            var spell = ToHand(p, Thrive);
            Check(p.HandZone.Count == 10, "Thrive is in a 10-card hand");
            var frost = p.DeckZone.OfType<Spell>().Single(x => x.Card.Id == Frostbolt);
            PlayCard(g, p, spell, mana: 10);
            Check(p.Choice != null && Offers(g, p).Length == 1 && Offers(g, p)[0].Card.Id == Frostbolt,
                "a one-spell deck offers exactly that spell");
            AnswerChoice(g, 0, "LEG_CS3_028 single offer");
            Check(frost.Zone == p.HandZone && p.HandZone.Count == 10 && p.HandZone.Contains(frost) && frost.Cost == 2,
                "with 9 cards left after playing Thrive, the chosen spell fills the 10th slot as a normal draw");
        }

        // Five distinct spells in the deck: exactly three distinct spell offers are sampled from the real deck.
        {
            var g = NewGame(seed: 185);
            var p = g.Player1;
            ClearHand(p); SetDeck(p);
            var spells = new[] { Fireball, Frostbolt, ArcaneIntellect, ArcaneExplosion, Blizzard };
            foreach (string id in spells) ToDeck(p, id);
            PlayCard(g, p, ToHand(p, Thrive), mana: 10);
            var offers = Offers(g, p);
            Check(offers.Length == 3 && offers.All(o => spells.Contains(o.Card.Id))
                && offers.Select(o => o.Card.Id).Distinct().Count() == 3
                && offers.Select(o => o[DiscoverRealRules.BoundEntity]).Distinct().Count() == 3
                && offers.All(o => p.DeckZone.Any(real => real.Id == o[DiscoverRealRules.BoundEntity] && real.Card.Id == o.Card.Id)),
                "five distinct spells in deck: three distinct spell identities are sampled and bound to physical deck cards");
            Check(p.DeckZone.Count == 5 && p.HandZone.Count == 0, "the deck stays intact while the three offers are pending");
            var chosen = p.DeckZone.First(real => real.Id == offers[0][DiscoverRealRules.BoundEntity]);
            AnswerChoice(g, 0, "LEG_CS3_028 five-spell pick");
            Check(chosen.Zone == p.HandZone && p.DeckZone.Count == 4 && p.HandZone.Single() == chosen,
                "the chosen spell is drawn and the other four stay in the deck");
        }

        // Clone/snapshot while the Discover choice is pending: canonical equality; answering in the clone draws its
        // own physical spell and leaves the original's pending choice and deck untouched.
        {
            var g = NewGame(seed: 181);
            var p = g.Player1;
            ClearHand(p); SetDeck(p, Fireball, Frostbolt, Cost4);
            PlayCard(g, p, ToHand(p, Thrive), mana: 10);
            Check(p.Choice != null, "choice pending");
            var clone = g.CloneExact(history: true);
            Check(Canonical.State(g) == Canonical.State(clone), "Thrive pending-choice clone is canonical-identical");
            var cp = clone.Player1;
            var cloneFrost = cp.DeckZone.Single(x => x.Card.Id == Frostbolt);
            var cOffers = Offers(clone, cp);
            int index = -1;
            for (int i = 0; i < cOffers.Length; i++) if (cOffers[i][DiscoverRealRules.BoundEntity] == cloneFrost.Id) index = i;
            AnswerChoice(clone, index, "clone Thrive pick Frostbolt");
            Check(cloneFrost.Zone == cp.HandZone && cp.HandZone.Single() == cloneFrost && cloneFrost.Cost == 2,
                "clone resolves its own Discover and draws the chosen spell");
            Check(p.Choice != null && p.HandZone.Count == 0 && p.DeckZone.Any(x => x.Card.Id == Frostbolt)
                && p.DeckZone.Any(x => x.Card.Id == Fireball), "original pending choice and deck are untouched");
        }

        // A chosen spell moves as the original physical deck entity, not a generated copy; firing the Discover
        // removes the source from hand to the graveyard and leaves non-offered cards (minions) in the deck.
        {
            var g = NewGame(seed: 191);
            var p = g.Player1;
            ClearHand(p); SetDeck(p);
            var ball = ToDeck(p, Fireball);
            var boar = ToDeck(p, Cost1);
            var spell = ToHand(p, Thrive);
            PlayCard(g, p, spell, mana: 10);
            AnswerChoice(g, 0, "LEG_CS3_028 last copy check");
            Check(p.HandZone.Single() == ball && p.DeckZone.Single() == boar && ball.Cost == 4
                && ball.Id != 0 && spell.Zone == p.GraveyardZone,
                "the chosen deck spell moves to hand as the original entity, not a generated copy");
        }
    }

    // ------------------------------------------------------------------ SW_433 寻求指引

    private static int PrintedCost(string id) => Cards.FromId(id).Cost;

    private static void SeekGuidanceFullQuestline()
    {
        var g = NewGame(seed: 197);
        var p = g.Player1; var opp = g.Player2;
        ClearHand(p); ClearHand(opp);
        SetDeck(p);
        // Distinct deck cards for the two Discover rewards (all types, not just spells).
        var deckYeti = ToDeck(p, Cost4);
        var deckOgre = ToDeck(p, Cost6);
        var deckBoar = ToDeck(p, Cost1);
        SetDeck(opp, Repeat(Cost2, 6));
        Check(p.DeckZone.Count == 3 && PrintedCost(Cost2) == 2 && PrintedCost(Cost3) == 3 && PrintedCost(Cost4) == 4
            && PrintedCost(Cost5) == 5 && PrintedCost(Cost6) == 6 && PrintedCost(Cost7) == 7 && PrintedCost(Cost8) == 8,
            "fixture cost ladder 2..8");

        var seek = ToHand(p, Seek);
        PlayCard(g, p, seek, mana: 10);
        var stage1 = ModernQuest(p, Seek);
        Check(p.UsedMana == 1 && stage1 != null && stage1.QuestProgress == 0
            && stage1.QuestTotalProgress == 3 && stage1.Zone == p.SecretZone
            && p.SecretZone.ModernQuests.Count == 1 && QuestRules.ControlsQuest(p) && QuestRules.HasPlayedQuest(p),
            "SW_433 installs in the hero zone at 0/3 progress, counts as a quest for Quest-related cards");
        Check(seek.Zone == p.SecretZone && p.HandZone.Count == 0, "SW_433 itself is the installed Questline, not in hand");
        Check(stage1.IsExhausted && stage1.ActivatedTrigger != null, "the Questline trigger is active and exhausted");

        // Stage 1: 2, then 3, then 4 in order. Wrong costs are ignored and never banked.
        PlayFromHand(g, p, Cost3); // 3 before 2: ignored
        Check(stage1.QuestProgress == 0, "3-Cost before 2-Cost does not advance the Questline");
        PlayFromHand(g, p, Cost2);
        Check(stage1.QuestProgress == 1, "2-Cost card advances stage 1 to 1/3");
        PlayFromHand(g, p, Cost4);
        Check(stage1.QuestProgress == 1, "4-Cost while 3 is required does not advance or bank progress");
        PlayFromHand(g, p, Cost3);
        Check(stage1.QuestProgress == 2, "3-Cost card advances stage 1 to 2/3");
        PlayFromHand(g, p, Cost3);
        Check(stage1.QuestProgress == 2 && p.Choice == null, "another 3-Cost does not over-achieve or repeat stage progress");
        PlayFromHand(g, p, Cost4);
        Check(p.Choice != null && g.GetPendingDecisions().Count == 1 && stage1.Zone == p.GraveyardZone
            && p.SecretZone.ModernQuests.Count == 0,
            "the 4-Cost card completes stage 1, removes it to the graveyard and opens the Discover reward before stage 2");
        var offers = Offers(g, p);
        Check(offers.Length == 3 && offers.Any(o => o.Card.Id == Cost6) && offers.Any(o => o.Card.Id == Cost4)
            && offers.Any(o => o.Card.Id == Cost1),
            "stage 1 reward discovers from the actual deck: all three distinct cards (minions and spells) are offered");
        Check(p.DeckZone.Count == 3 && p.HandZone.Count == 0, "no card moves while the reward Discover is pending");
        int ogreOffer = OfferIndexFor(g, p, deckOgre);
        Check(ogreOffer >= 0, "Boulderfist Ogre offer is bound to the physical deck entity");
        AnswerChoice(g, ogreOffer, "SW_433 stage 1 Discover pick Ogre");
        Check(p.Choice == null && !g.Resolution.HasSuspendedEffect, "stage 1 Discover resolves");
        Check(deckOgre.Zone == p.HandZone && p.HandZone.Single() == deckOgre && p.DeckZone.Count == 2
            && p.DeckZone.Contains(deckYeti) && p.DeckZone.Contains(deckBoar),
            "the chosen card is drawn to hand: the same physical deck card, no extra copy, unchosen cards stay in deck");
        var stage2 = ModernQuest(p, Seek1);
        Check(stage2 != null && stage2.Zone == p.SecretZone && stage2.QuestProgress == 0 && stage2.QuestTotalProgress == 2
            && p.SecretZone.ModernQuests.Count == 1, "stage 2 (SW_433t Discover the Void Shard) is installed at 0/2");
        Check(seek.Zone == p.GraveyardZone, "the completed first stage stays in the graveyard");
        ClearBoard(p);

        // Stage 2: 5 then 6. The Ogre drawn from the deck is a 6-Cost card; playing it first is ignored.
        PlayFromHand(g, p, Cost6);
        Check(stage2.QuestProgress == 0, "6-Cost before 5-Cost does not advance stage 2");
        PlayFromHand(g, p, Cost5);
        Check(stage2.QuestProgress == 1, "5-Cost card advances stage 2 to 1/2");
        PlayFromHand(g, p, Cost7);
        Check(stage2.QuestProgress == 1, "7-Cost while 6 is required is ignored");
        PlayFromHand(g, p, Cost6);
        Check(p.Choice != null && stage2.Zone == p.GraveyardZone && p.SecretZone.ModernQuests.Count == 0,
            "the 6-Cost card completes stage 2, removes it and opens the second Discover reward");
        offers = Offers(g, p);
        Check(offers.Length == 2 && offers.Any(o => o.Card.Id == Cost4) && offers.Any(o => o.Card.Id == Cost1),
            "stage 2 reward offers the two remaining deck cards (Yeti and Boar)");
        int yetiOffer = OfferIndexFor(g, p, deckYeti);
        AnswerChoice(g, yetiOffer, "SW_433 stage 2 Discover pick Yeti");
        Check(p.Choice == null && deckYeti.Zone == p.HandZone && p.HandZone.Count == 2 && p.DeckZone.Count == 1
            && p.DeckZone.Single() == deckBoar, "stage 2's chosen card is drawn; one card (Boar) remains in the deck");
        var stage3 = ModernQuest(p, Seek2);
        Check(stage3 != null && stage3.Zone == p.SecretZone && stage3.QuestProgress == 0 && stage3.QuestTotalProgress == 2
            && p.SecretZone.ModernQuests.Count == 1, "stage 3 (SW_433t2 Illuminate the Void) is installed at 0/2");
        Check(QuestRules.ControlsQuest(p) && QuestRules.HasPlayedQuest(p), "the Questline still counts as an active quest");
        ClearBoard(p);

        // Stage 3: 7 then 8. Playing 8 first is ignored; 7 then 8 completes and rewards Xyrella in hand.
        PlayFromHand(g, p, Cost8);
        Check(stage3.QuestProgress == 0, "8-Cost before 7-Cost does not advance stage 3");
        PlayFromHand(g, p, Cost7);
        Check(stage3.QuestProgress == 1, "7-Cost card advances stage 3 to 1/2");
        PlayFromHand(g, p, Cost8);
        Check(p.Choice == null && g.GetPendingDecisions().All(d => d.Kind == DecisionKind.Options)
            && stage3.Zone == p.GraveyardZone
            && p.SecretZone.ModernQuests.Count == 0 && !QuestRules.ControlsQuest(p),
            "the 8-Cost card completes the Questline; no Discover choice and no active quest remains");
        var xy = p.HandZone.FirstOrDefault(card => card.Card.Id == Xyrella);
        Check(xy != null && xy.Zone == p.HandZone && p.HandZone.Count == 3, "final reward Xyrella, the Sanctified is added to hand");
        Check(p.GraveyardZone.Any(card => card.Card.Id == Seek) && p.GraveyardZone.Any(card => card.Card.Id == Seek1)
            && p.GraveyardZone.Any(card => card.Card.Id == Seek2), "all three stage cards are in the graveyard");
        Check(QuestRules.HasPlayedQuest(p) && !QuestRules.ControlsQuest(p), "Quest-related cards still know a quest was played");
        Check(p.DeckZone.Single() == deckBoar, "the remaining deck card is untouched by the final reward");
        ClearBoard(p);

        // Play Xyrella: 5-mana 7/7 Draenei Taunt; Battlecry shuffles the Purified Shard into the deck.
        int deckBeforeXy = p.DeckZone.Count;
        PlayCard(g, p, xy, mana: 10);
        var xyOnBoard = p.BoardZone.FirstOrDefault(m => m.Card.Id == Xyrella);
        Check(xyOnBoard != null && xyOnBoard.Zone == p.BoardZone && xyOnBoard.Cost == 5 && xyOnBoard.AttackDamage == 7
            && xyOnBoard.Health == 7 && xyOnBoard.HasTaunt && xyOnBoard.IsRace(Race.DRAENEI) && p.UsedMana == 5,
            "Xyrella is played as a 5-Mana 7/7 Draenei Taunt minion");
        var shard = p.DeckZone.OfType<Spell>().SingleOrDefault(card => card.Card.Id == Shard);
        Check(shard != null && p.DeckZone.Count == deckBeforeXy + 1 && shard.Cost == 10 && shard.Card.Name == "Purified Shard",
            "Xyrella's Battlecry shuffles one Purified Shard into the controller's deck");
        Check(!opp.DeckZone.Any(card => card.Card.Id == Shard), "the Purified Shard is shuffled into Xyrella's controller's deck only");

        // Play the Purified Shard: 10 mana, Destroy the enemy hero -> the game ends with the enemy hero destroyed.
        p.DeckZone.Remove(shard);
        p.HandZone.Add(shard);
        int oppHealth = opp.Hero.Health;
        PlayCard(g, p, shard, mana: 10);
        Check(p.UsedMana == 10 && shard.Zone == p.GraveyardZone, "the Purified Shard is paid at its full 10 Mana");
        Check(g.State == State.COMPLETE, "game state is COMPLETE after the enemy hero is destroyed");
        Check(opp.Hero.ToBeDestroyed || opp.Hero.Health <= 0, "Purified Shard destroys the enemy hero");
        Check(p.Hero.Health > 0 && !p.Hero.ToBeDestroyed && oppHealth == 30,
            "only the enemy hero is destroyed; the caster remains alive");
    }

    private static void SeekGuidanceCostsAndTypes()
    {
        // Costs are judged by what was actually paid (current Cost at play). A 4-Cost card discounted to 2 counts
        // as the 2-Cost step; a 2-Cost card raised to 3 counts as the 3-Cost step; a discounted card that no longer
        // matches the required Cost does not advance.
        {
            var g = NewGame(seed: 211);
            var p = g.Player1;
            ClearHand(p); SetDeck(p, Repeat(Cost4, 10));
            PlayCard(g, p, ToHand(p, Seek), mana: 10);
            var q = ModernQuest(p, Seek);
            Check(q != null && q.QuestProgress == 0, "SW_433 installed");
            var discounted4 = ToHand(p, Cost4);
            Effects.SetCost(2).ApplyTo(discounted4);
            Check(discounted4.Cost == 2, "Yeti reduced to current Cost 2");
            PlayCard(g, p, discounted4, mana: 10);
            Check(p.UsedMana == 2 && q.QuestProgress == 1,
                "a 4-Cost card paid at current Cost 2 counts as the 2-Cost step (patch 21.0.3 paid/current Cost rule)");
            var raised2 = ToHand(p, Cost2);
            Effects.SetCost(3).ApplyTo(raised2);
            Check(raised2.Cost == 3, "Crocolisk raised to current Cost 3");
            PlayCard(g, p, raised2, mana: 10);
            Check(p.UsedMana == 3 && q.QuestProgress == 2,
                "a 2-Cost card paid at current Cost 3 counts as the 3-Cost step");
            var discounted4Again = ToHand(p, Cost4);
            Effects.SetCost(2).ApplyTo(discounted4Again);
            PlayCard(g, p, discounted4Again, mana: 10);
            Check(q.QuestProgress == 2 && p.Choice == null,
                "a 4-Cost card discounted to 2 does not satisfy the 4-Cost step");
            PlayCard(g, p, ToHand(p, Cost4), mana: 10);
            Check(p.Choice != null && q.Zone == p.GraveyardZone, "full-Cost 4-Cost card completes stage 1");
            AnswerChoice(g, 0, "SW_433 cost test Discover pick");
            var stage2 = ModernQuest(p, Seek1);
            Check(stage2 != null && stage2.QuestProgress == 0, "stage 2 installed at 0/2 after the reward");
        }
        // A 2-Cost card raised to 4 is not the required 2; a 3-Cost weapon counts for the 3-Cost step.
        {
            var g = NewGame(seed: 223);
            var p = g.Player1;
            ClearHand(p); SetDeck(p, Repeat(Cost4, 10));
            PlayCard(g, p, ToHand(p, Seek), mana: 10);
            var q = ModernQuest(p, Seek);
            var raised2 = ToHand(p, Cost2);
            Effects.SetCost(4).ApplyTo(raised2);
            PlayCard(g, p, raised2, mana: 10);
            Check(q.QuestProgress == 0, "a 2-Cost card raised to 4 does not satisfy the 2-Cost step");
            var wisp = ToHand(p, "CS2_231");
            Check(wisp.Cost == 0, "Wisp costs 0");
            PlayCard(g, p, wisp, mana: 10);
            Check(q.QuestProgress == 0, "a 0-Cost card does not count");
            PlayFromHand(g, p, Cost2);
            Check(q.QuestProgress == 1, "normal 2-Cost minion advances to 1/3");
            var axe = ToHand(p, Weapon3);
            Check(axe.Card.Type == CardType.WEAPON && axe.Cost == 3, "Fiery War Axe is a 3-Cost weapon");
            PlayCard(g, p, axe, mana: 10);
            Check(q.QuestProgress == 2 && p.Hero.Weapon != null && p.Hero.Weapon.Card.Id == Weapon3,
                "a 3-Cost weapon is a card: it advances stage 1 to 2/3");
            var ball = ToHand(p, Fireball);
            PlayCard(g, p, ball, target: p.Opponent.Hero, mana: 10);
            Check(p.Choice != null && q.Zone == p.GraveyardZone && p.Opponent.Hero.Health == 24,
                "a 4-Cost spell counts as the 4-Cost card and completes stage 1");
        }
        // Stage 2 and 3 also use the paid Cost: stage 2 expects 5 then 6; stage 3 expects 7 then 8.
        {
            var g = NewGame(seed: 227);
            var p = g.Player1;
            ClearHand(p); SetDeck(p, Repeat(Cost4, 10));
            PlayCard(g, p, ToHand(p, Seek), mana: 10);
            PlayFromHand(g, p, Cost2); PlayFromHand(g, p, Cost3); PlayFromHand(g, p, Cost4);
            Check(p.Choice != null, "stage 1 completed for stage 2 cost test");
            AnswerChoice(g, 0, "stage 2 cost test reward");
            var s2 = ModernQuest(p, Seek1);
            PlayFromHand(g, p, Cost5);
            Check(s2 != null && s2.QuestProgress == 1, "stage 2: paid 5 advances to 1/2");
            var six = ToHand(p, Cost5);
            Effects.SetCost(6).ApplyTo(six);
            PlayCard(g, p, six, mana: 10);
            Check(p.UsedMana == 6 && p.Choice != null && s2.Zone == p.GraveyardZone,
                "stage 2: a 5-Cost card paid at current 6 counts as the 6-Cost step and completes");
            AnswerChoice(g, 0, "stage 3 cost test reward");
            var s3 = ModernQuest(p, Seek2);
            PlayFromHand(g, p, Cost7);
            Check(s3 != null && s3.QuestProgress == 1, "stage 3: paid 7 advances to 1/2");
            var eight = ToHand(p, Cost7);
            Effects.SetCost(8).ApplyTo(eight);
            PlayCard(g, p, eight, mana: 10);
            Check(s3.Zone == p.GraveyardZone && p.HandZone.Any(card => card.Card.Id == Xyrella),
                "stage 3: a 7-Cost card paid at current 8 counts as the 8-Cost step and awards Xyrella");
        }
        // Enemy cards never advance the Questline; the controller's cards played on their own turn do.
        {
            var g = NewGame(seed: 229);
            var p = g.Player1; var opp = g.Player2;
            ClearHand(p); ClearHand(opp); SetDeck(p, Repeat(Cost4, 10)); SetDeck(opp, Repeat(Cost4, 10));
            PlayCard(g, p, ToHand(p, Seek), mana: 10);
            var q = ModernQuest(p, Seek);
            var opp2 = ToHand(opp, Cost2);
            EndTurn(g, p);
            Check(g.CurrentPlayer == opp, "opponent's turn");
            PlayCard(g, opp, opp2, mana: 10);
            Check(q.QuestProgress == 0, "an opponent's 2-Cost card does not advance the controller's Questline");
            EndTurn(g, opp);
            Check(g.CurrentPlayer == p, "controller's turn again");
            PlayFromHand(g, p, Cost2);
            Check(q.QuestProgress == 1, "controller's own 2-Cost card advances the Questline");
        }
        // Modeled scope: stage triggers are AFTER_PLAY_CARD events. The engine's Counterspell invalidates all
        // play/cast triggers before they run (a Countered spell is "never played" for trigger purposes), so a
        // Countered spell does not advance Seek Guidance; its paid Cost rule applies to every spell that resolves.
    }

    private static void SeekGuidanceDiscoverEdges()
    {
        // Duplicate card identities in the deck collapse to one offer; choosing it draws one physical copy and
        // leaves its duplicate in the deck. Offers cover any card type (spells, minions, weapons).
        {
            var g = NewGame(seed: 233);
            var p = g.Player1;
            ClearHand(p);
            SetDeck(p);
            var ogreA = ToDeck(p, Cost6); var ogreB = ToDeck(p, Cost6);
            var axe = ToDeck(p, Weapon3); var ball = ToDeck(p, Fireball);
            PlayCard(g, p, ToHand(p, Seek), mana: 10);
            PlayFromHand(g, p, Cost2); PlayFromHand(g, p, Cost3); PlayFromHand(g, p, Cost4);
            Check(p.Choice != null, "stage 1 reward Discover opened");
            var offers = Offers(g, p);
            Check(offers.Length == 3 && offers.Count(o => o.Card.Id == Cost6) == 1
                && offers.Any(o => o.Card.Id == Weapon3) && offers.Any(o => o.Card.Id == Fireball),
                "duplicate Ogre identities collapse: offers are Ogre, Fiery War Axe and Fireball");
            int ogreOffer = -1; long bound = 0;
            for (int i = 0; i < offers.Length; i++) if (offers[i].Card.Id == Cost6) { ogreOffer = i; bound = offers[i][DiscoverRealRules.BoundEntity]; }
            Check(bound == ogreA.Id || bound == ogreB.Id, "Ogre offer is bound to one physical copy");
            AnswerChoice(g, ogreOffer, "SW_433 duplicate Ogre pick");
            var drawn = bound == ogreA.Id ? ogreA : ogreB;
            var other = ReferenceEquals(drawn, ogreA) ? ogreB : ogreA;
            Check(drawn.Zone == p.HandZone && p.HandZone.Contains(drawn) && other.Zone == p.DeckZone
                && p.DeckZone.Contains(other) && p.DeckZone.Contains(axe) && p.DeckZone.Contains(ball),
                "one physical Ogre is drawn; its duplicate, the weapon and the spell remain in the deck");
            Check(ModernQuest(p, Seek1) != null, "stage 2 is installed after the duplicate-collapsed Discover");
        }

        // Empty deck: the stage completes, no Discover is opened, no card is drawn and no fatigue damage is taken;
        // the next stage still installs.
        {
            var g = NewGame(seed: 239);
            var p = g.Player1;
            ClearHand(p); SetDeck(p);
            PlayCard(g, p, ToHand(p, Seek), mana: 10);
            PlayFromHand(g, p, Cost2); PlayFromHand(g, p, Cost3);
            PlayFromHand(g, p, Cost4, mana: 10);
            Check(p.Choice == null && !g.Resolution.HasSuspendedEffect && p.Hero.Health == 30 && p.HandZone.Count == 0
                && p.DeckZone.Count == 0 && g.GetPendingDecisions().All(d => d.Kind == DecisionKind.Options),
                "empty-deck stage 1 completion opens no Discover, draws nothing and takes no fatigue");
            Check(ModernQuest(p, Seek1) != null && ModernQuest(p, Seek1).QuestProgress == 0,
                "with an empty deck the next stage is still installed immediately");
            PlayFromHand(g, p, Cost5); PlayFromHand(g, p, Cost6);
            Check(p.Choice == null && ModernQuest(p, Seek2) != null && p.Hero.Health == 30 && p.HandZone.Count == 0,
                "empty-deck stage 2 also skips its Discover and installs the final stage");
        }

        // Full hand at the moment the Discover reward draw resolves: the chosen card is drawn and burned, never
        // copied or left in the deck. Gnomish Inventor (4-Cost, Battlecry: draw a card) refills the hand: the hand
        // is topped up to 10 with Gnomish Inventor as the 4-Cost play; playing it leaves 9 and its Battlecry draws
        // the 10th card; the stage-1 reward's chosen spell is then drawn into the full hand and burned.
        {
            var g = NewGame(seed: 241);
            var p = g.Player1;
            ClearHand(p); SetDeck(p);
            var frost = ToDeck(p, Frostbolt);
            var ball = ToDeck(p, Fireball);
            var topBoar = ToDeck(p, Cost1); // top card: Gnomish Inventor's Battlecry draws this Boar
            PlayCard(g, p, ToHand(p, Seek), mana: 10);
            PlayFromHand(g, p, Cost2);
            PlayFromHand(g, p, Cost3);
            var gnomish = ToHand(p, GnomishInventor);
            while (p.HandZone.Count < 10) ToHand(p, Cost1);
            Check(p.HandZone.Count == 10 && p.HandZone.Contains(gnomish), "10-card hand with Gnomish Inventor as the 4-Cost play");
            PlayCard(g, p, gnomish, mana: 10);
            Check(p.BoardZone.Any(m => m.Card.Id == GnomishInventor) && p.HandZone.Count == 10
                && topBoar.Zone == p.HandZone, "Gnomish leaves hand (9) and its Battlecry draws the top Boar back to a full 10-card hand");
            Check(p.Choice != null && Offers(g, p).Length == 2, "the stage-1 Discover reward still opens with a full hand");
            int pick = -1;
            var offerNow = Offers(g, p);
            for (int i = 0; i < offerNow.Length; i++) if (offerNow[i].Card.Id == Frostbolt) pick = i;
            Check(pick >= 0, "Frostbolt offer present");
            AnswerChoice(g, pick, "SW_433 full-hand reward pick Frostbolt");
            Check(p.HandZone.Count == 10 && !p.HandZone.Contains(frost) && frost.Zone == p.GraveyardZone,
                "with a full hand the chosen spell is drawn and burned to the graveyard: not added to hand or left in deck");
            Check(p.DeckZone.Count == 1 && p.DeckZone.Single() == ball, "the unchosen Fireball remains as the only deck card");
            Check(ModernQuest(p, Seek1) != null, "stage 2 is installed after the burned reward");
        }
    }

    private static void SeekGuidanceFullHandReward()
    {
        // Xyrella is a card reward (not a Discover): when the hand is full as stage 3 completes, she waits in
        // PendingQuestRewards and enters the hand as soon as a slot frees up (Questline rule; patch note).
        var g = NewGame(seed: 251);
        var p = g.Player1;
        ClearHand(p); SetDeck(p, Repeat(Cost4, 10));
        PlayCard(g, p, ToHand(p, Seek), mana: 10);
        PlayFromHand(g, p, Cost2); PlayFromHand(g, p, Cost3); PlayFromHand(g, p, Cost4);
        Check(p.Choice != null, "stage 1 Discover pending");
        AnswerChoice(g, 0, "stage 1 reward for hand test");
        Check(ModernQuest(p, Seek1) != null, "stage 2 installed");
        PlayFromHand(g, p, Cost5); PlayFromHand(g, p, Cost6);
        Check(p.Choice != null, "stage 2 Discover pending");
        AnswerChoice(g, 0, "stage 2 reward for hand test");
        var stage3 = ModernQuest(p, Seek2);
        Check(stage3 != null && stage3.QuestProgress == 0, "stage 3 installed at 0/2");
        PlayFromHand(g, p, Cost7);
        Check(stage3.QuestProgress == 1, "stage 3 at 1/2");
        // Fill the hand to 10 including Lay on Hands (8-Cost: restore 8, draw 3). Playing it leaves 9 cards, then
        // drawing fills the hand back to 10 (the third draw burns); the stage trigger then runs with a full hand.
        var lay = ToHand(p, LayOnHands);
        while (p.HandZone.Count < 10) ToHand(p, Cost1);
        Check(lay.Card.Cost == 8 && p.HandZone.Count == 10 && p.HandZone.Contains(lay), "10-card hand with 8-Cost Lay on Hands");
        PlayCard(g, p, lay, mana: 10);
        Check(p.HandZone.Count == 10 && stage3.Zone == p.GraveyardZone && p.SecretZone.ModernQuests.Count == 0,
            "Lay on Hands refills the hand to 10; the 8-Cost card completes stage 3 while the hand is full");
        Check(!p.HandZone.Any(card => card.Card.Id == Xyrella) && p.PendingQuestRewards.Count == 1
            && p.PendingQuestRewards.Peek().CardId == Xyrella,
            "Xyrella, the Sanctified does not enter a full hand: one pending quest reward waits");
        Check(p.Choice == null && g.GetPendingDecisions().All(d => d.Kind == DecisionKind.Options),
            "the final reward is not a Discover and opens no choice");
        // Clone while the reward is waiting: canonical state includes the pending reward; delivery is independent.
        var clone = g.CloneExact(history: true);
        Check(Canonical.State(g) == Canonical.State(clone), "pending-quest-reward clone is canonical-identical");
        var cp = clone.Player1;
        var cFreed = cp.HandZone.First(card => card.Card.Id == Cost1);
        cp.SetasideZone.Add(cp.HandZone.Remove(cFreed));
        Check(cp.HandZone.Any(card => card.Card.Id == Xyrella) && cp.PendingQuestRewards.Count == 0,
            "freeing a hand slot in the clone delivers the waiting Xyrella immediately");
        Check(!p.HandZone.Any(card => card.Card.Id == Xyrella) && p.PendingQuestRewards.Count == 1,
            "the original still waits; clone delivery does not affect it");
        // Free one slot in the original: HandZone.Remove settles hand-count quest rewards.
        var freed = p.HandZone.First(card => card.Card.Id == Cost1);
        p.SetasideZone.Add(p.HandZone.Remove(freed));
        var xy = p.HandZone.FirstOrDefault(card => card.Card.Id == Xyrella);
        Check(xy != null && xy.Zone == p.HandZone && p.PendingQuestRewards.Count == 0 && p.HandZone.Count == 10,
            "freeing a slot in the original delivers Xyrella into the hand; pending list is drained");
        Check(xy[GameTag.DISPLAYED_CREATOR] == stage3.Id,
            "delivered Xyrella records the completed final stage as displayed creator");
    }

    private static void SeekGuidanceRestrictionsAndClone()
    {
        // Only one Questline/Quest may be active: a second Seek Guidance (or a regular Quest) is not playable while
        // stage 1 is in the hero zone.
        {
            var g = NewGame(seed: 257);
            var p = g.Player1;
            ClearHand(p); SetDeck(p, Repeat(Cost4, 10));
            PlayCard(g, p, ToHand(p, Seek), mana: 10);
            var second = ToHand(p, Seek);
            GiveMana(p, 10);
            Check(!second.IsPlayableByPlayer && !p.Options().Any(t => t.Source?.Id == second.Id)
                && !g.Process(PlayCardTask.Any(p, second)) && second.Zone == p.HandZone && p.UsedMana == 0,
                "a second SW_433 is rejected before payment while the Questline is active");
            var quest = ToHand(p, "UNG_942"); // Un'Goro Priest Quest (legacy path)
            GiveMana(p, 10);
            Check(quest.Card.IsQuest && !quest.IsPlayableByPlayer && !p.Options().Any(t => t.Source?.Id == quest.Id),
                "a regular Quest is not playable while SW_433 is active");
        }
        {
            var g = NewGame(seed: 259);
            var p = g.Player1;
            ClearHand(p); SetDeck(p, Repeat(Cost4, 10));
            var legacyQuest = ToHand(p, "UNG_942");
            Check(legacyQuest.Card.IsQuest, "UNG_942 is a regular Quest");
            PlayCard(g, p, legacyQuest, mana: 10);
            Check(p.SecretZone.Quest != null || p.SecretZone.ModernQuests.Count > 0, "regular Quest installed");
            var seek = ToHand(p, Seek);
            GiveMana(p, 10);
            Check(!seek.IsPlayableByPlayer && !p.Options().Any(t => t.Source?.Id == seek.Id),
                "SW_433 cannot be played while another Quest is active");
        }

        // Clone mid-Questline: canonical equality at 1/3 progress; progress in the clone is independent.
        {
            var g = NewGame(seed: 263);
            var p = g.Player1;
            ClearHand(p); SetDeck(p, Cost6, Cost4, Cost1);
            PlayCard(g, p, ToHand(p, Seek), mana: 10);
            PlayFromHand(g, p, Cost2);
            var q = ModernQuest(p, Seek);
            Check(q.QuestProgress == 1, "stage 1 at 1/3");
            var clone = g.CloneExact(history: true);
            Check(Canonical.State(g) == Canonical.State(clone), "SW_433 mid-progress clone is canonical-identical");
            var cp = clone.Player1;
            var cq = ModernQuest(cp, Seek);
            PlayFromHand(clone, cp, Cost3);
            Check(cq.QuestProgress == 2 && cq.Zone == cp.SecretZone, "clone advances its own Questline to 2/3");
            Check(q.QuestProgress == 1 && q.Zone == p.SecretZone, "original Questline remains at 1/3");
            Check(Canonical.State(g) != Canonical.State(clone), "clone and original diverge");
            // Advance the original to 2/3 (paid 3) and then complete it (paid 4): its Discover reward opens; the
            // clone has no pending choice.
            PlayFromHand(g, p, Cost3);
            Check(q.QuestProgress == 2 && p.Choice == null, "original advances to 2/3 with a 3-Cost card");
            PlayFromHand(g, p, Cost4);
            Check(p.Choice != null && clone.Player1.Choice == null, "original opens its reward; clone unaffected");
            // The clone can continue independently: play its staged 4-cost to complete stage 1 and open its own reward.
            PlayFromHand(clone, cp, Cost4);
            Check(cp.Choice != null, "clone opens its own stage-1 Discover reward");
            Check(Offers(g, p).Length == 3 && Offers(clone, cp).Length == 3, "both games offer their own three deck cards");
        }

        // Clone after stage 2 is installed: stage actor, trigger and progress all clone identically.
        {
            var g = NewGame(seed: 269);
            var p = g.Player1;
            ClearHand(p); SetDeck(p, Cost6, Cost4, Cost1);
            PlayCard(g, p, ToHand(p, Seek), mana: 10);
            PlayFromHand(g, p, Cost2); PlayFromHand(g, p, Cost3); PlayFromHand(g, p, Cost4);
            AnswerChoice(g, 0, "stage 2 clone setup pick");
            var stage2 = ModernQuest(p, Seek1);
            Check(stage2 != null, "stage 2 installed before clone");
            var clone = g.CloneExact(history: true);
            Check(Canonical.State(g) == Canonical.State(clone), "SW_433 stage-2 clone is canonical-identical");
            var cp = clone.Player1;
            Check(ModernQuest(cp, Seek1) != null && cp.SecretZone.ModernQuests.Count == 1,
                "clone restores stage 2 in the hero zone");
            PlayFromHand(clone, cp, Cost5);
            Check(ModernQuest(cp, Seek1).QuestProgress == 1 && stage2.QuestProgress == 0,
                "clone stage 2 progresses independently; original still at 0/2");
        }
    }
}
