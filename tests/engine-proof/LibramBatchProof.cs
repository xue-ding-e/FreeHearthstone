using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.CardSets.Client.Sets.Wild;
using SabberStoneCore.CardSets.Client.Sets.Wild.BlackTemple;
using SabberStoneCore.Config;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

// Libram Paladin completion batch, official zhCN names from the pinned 37.2.0.258741 catalog:
//   阳光汲取者莱妮莎 (VAC_507, Sunsapper Lynessa) — Rogue Tourist; your spells that cost (2) or less cast twice.
//   斩星巨刃 (GDB_726, Interstellar Starslicer) — Battlecry and Deathrattle: reduce the Cost of your Librams by (1) this game.
//   星际研究员 (GDB_728, Interstellar Researcher) — Battlecry and Spellburst: draw a Libram.
//   明澈圣契 (GDB_137, Libram of Clarity) — draw 2 minions; if this costs (0), give them +2/+1.
//   神性圣契 (GDB_138, Libram of Divinity) — give a minion +3/+3; if this costs (0), return this to your hand at end of turn.
internal static class LibramBatchProof
{
    private const string Lynessa = "VAC_507";
    private const string Starslicer = "GDB_726";
    private const string Researcher = "GDB_728";
    private const string Clarity = "GDB_137";
    private const string Divinity = "GDB_138";
    private const string ClarityBuff = "GDB_137e1";
    private const string DivinityBuff = "GDB_138e";
    private const string DivinityTimer = "GDB_138e2";
    private const string StarslicerEnchantment = "GDB_726e";

    private const string Yeti = "CS2_182";
    private const string Croc = "CS2_120";
    private const string Wisp = "CS2_231";
    private const string Kobold = "CS2_142";
    private const string BlessingOfMight = "CS2_087";
    private const string HandOfProtection = "EX1_371";
    private const string HolyLight = "CS2_089";
    private const string Consecration = "CS2_093";
    private const string Moonfire = "CS2_008";
    private const string ArcaneIntellect = "CS2_023";
    private const string ArcaneMissiles = "EX1_277";
    private const string Fireball = "CS2_029";
    private const string Wrath = "EX1_154";
    private const string Avenge = "FP1_020";
    private const string Counterspell = "EX1_287";
    private const string Spellbender = "tt_010";
    private const string Necromechanic = "BOT_039";
    private const string LibramOfWisdom = "BT_025";
    private const string LibramOfJustice = "BT_011";
    private const string LibramOfHope = "BT_024";
    private const string AldorAttendant = "BT_020";
    private const string AldorTruthseeker = "BT_026";
    private const string LibramOfFaith = "GDB_139";
    private const string LibramOfJudgment = "YOP_011";

    private static readonly GameTag LibramTag = (GameTag)1546;

    private static void Check(bool condition, string message) =>
        Core2026Proof.Check(condition, "LibramBatch: " + message);

    [GroupProof("libram-batch")]
    internal static void Run()
    {
        RunCase(RegistrationAndAdmission, "registration and Wild admission");
        RunCase(LibramDiscountCosts, "Libram cost auras and floor");
        RunCase(StarslicerBattlecryAndBreak, "GDB_726 Battlecry, attacks and Deathrattle");
        RunCase(StarslicerReplaceDestroyAndMultiplier, "GDB_726 replacement, destruction and doubled Deathrattle");
        RunCase(StarslicerStacksWithAldor, "GDB_726 stacking with BT_020/BT_026");
        RunCase(StarslicerCloneAndSnapshot, "GDB_726 clone and snapshot");
        RunCase(StarslicerFeedsNewLibrams, "GDB_726 discounts feed GDB_137/GDB_138");
        RunCase(ResearcherBattlecryAndSpellburst, "GDB_728 Battlecry and Spellburst draws");
        RunCase(ResearcherLibramFamily, "GDB_728 draws every Libram tag and nothing else");
        RunCase(ResearcherNoLibramAndEmptyDeck, "GDB_728 empty Libram pool, empty deck and fatigue");
        RunCase(ResearcherScope, "GDB_728 opponent spell, death and Silence");
        RunCase(ResearcherTwoCopies, "GDB_728 two copies and shared Libram pool");
        RunCase(ResearcherBurn, "GDB_728 full-hand burn for Battlecry and Spellburst");
        RunCase(ResearcherCloneAndSnapshot, "GDB_728 clone and snapshot");
        RunCase(ClarityNonZeroCast, "GDB_137 non-zero cost draws minions only");
        RunCase(ClarityZeroCostBuffs, "GDB_137 zero-cost draw and +2/+1");
        RunCase(ClarityReductionSources, "GDB_137 zero-cost from Libram and non-Libram reductions");
        RunCase(ClarityFewerMinions, "GDB_137 fewer than two minions, no minions and empty deck");
        RunCase(ClarityBurn, "GDB_137 full-hand and partial-hand overdraw");
        RunCase(ClarityCloneAndSnapshot, "GDB_137 clone and snapshot");
        RunCase(AutomaticCastsUseCurrentCost, "GDB_137/GDB_138 automatic casts use current cost");
        RunCase(DivinityNonZero, "GDB_138 nonzero-cost buff, targets and no return");
        RunCase(DivinityZeroReturn, "GDB_138 zero-cost return at end of turn");
        RunCase(DivinityZeroCostNonLibram, "GDB_138 zero-cost via non-Libram reduction returns at printed cost");
        RunCase(DivinityFullHand, "GDB_138 full hand at end of turn");
        RunCase(DivinityCountered, "GDB_138 Counterspell never schedules a return");
        RunCase(DivinityCloneAndSnapshot, "GDB_138 pending return clone and snapshot");
        RunCase(LynessaCostThresholds, "VAC_507 cost thresholds and playing VAC_507");
        RunCase(LynessaNonSpellsAndScope, "VAC_507 non-spells, opponent spells and hero power");
        RunCase(LynessaAuraLiveness, "VAC_507 Silence, death, Dormant and multiple copies");
        RunCase(LynessaRandomChooseSecrets, "VAC_507 random, Choose One, Secret and Counterspell");
        RunCase(LynessaAndLibramSpells, "VAC_507 with Libram spells");
        RunCase(BT025SilenceRegression, "BT_025 buff is removed by Silence");
        RunCase(LynessaCloneAndSnapshot, "VAC_507 clone and snapshot");
        RunCase(WorksWithoutPowerHistory, "new cards with power history disabled");
        Console.WriteLine("PASS libram-batch: VAC_507, GDB_726, GDB_728, GDB_137, GDB_138 registered and verified "
            + "(registration/Wild admission, Libram cost auras and floor, GDB_726 weapon Battlecry/Deathrattle on break/replace/"
            + "Ooze/doubled Deathrattle/clone/snapshot, GDB_728 Battlecry+Spellburst draws/scope/two copies/burn/clone/snapshot, "
            + "GDB_137 minion-only draw and zero-cost +2/+1 with partial/full burn and clone/snapshot, GDB_138 target/buff/zero-cost "
            + "end-of-turn return/non-Libram zero cost/full hand/Counterspell/clone/snapshot, VAC_507 cost thresholds and repeat "
            + "casts for 0/1/2-cost spells, cost changes, random/Choose One/Spellbender/Secret/Counterspell, non-spells and opponent "
            + "scope, Silence/death/Dormant/two copies, all Libram pairings and automatic casts)");
    }

    private static void RunCase(Action proof, string name)
    {
        try { proof(); }
        catch (Exception error) { throw new Exception("libram-batch/" + name + ": " + error.Message, error); }
    }

    // ------------------------------------------------------------------ fixtures

    private static Game NewGame(CardClass p1Class = CardClass.PALADIN, CardClass p2Class = CardClass.MAGE, int seed = 29,
        string[] p1Board = null, string[] p2Board = null, string[] p1Hand = null, string[] p2Hand = null,
        string[] p1Deck = null, string[] p2Deck = null, bool history = true)
    {
        var config = new GameConfig
        {
            StartPlayer = 1,
            Player1HeroClass = p1Class,
            Player2HeroClass = p2Class,
            Player1Deck = (p1Deck ?? Enumerable.Repeat(Yeti, 20).ToArray()).Select(Cards.FromId).ToList(),
            Player2Deck = (p2Deck ?? Enumerable.Repeat(Croc, 20).ToArray()).Select(Cards.FromId).ToList(),
            Shuffle = false,
            SkipMulligan = true,
            SkipCoin = true,
            History = history,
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

    private static IPlayable InHand(Controller c, string id) => c.HandZone.First(x => x.Card.Id == id);

    private static IPlayable PlayToHand(Controller c, string id)
    {
        var entity = Entity.FromCard(c, Cards.FromId(id));
        c.HandZone.Add(entity);
        return entity;
    }

    private static Minion PlayToBoard(Controller c, string id)
    {
        var minion = (Minion)Entity.FromCard(c, Cards.FromId(id), new EntityData { [GameTag.ZONE] = (int)Zone.PLAY });
        c.BoardZone.Add(minion);
        return minion;
    }

    private static void ClearHand(Controller c)
    {
        foreach (var card in c.HandZone.ToArray())
            c.SetasideZone.Add(c.HandZone.Remove(card));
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
        c.TemporaryMana = 0;
    }

    private static void Play(Game game, IPlayable card, ICharacter target = null)
    {
        var task = card.Controller.Options().FirstOrDefault(t =>
            t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == card.Id
            && (target == null ? t.Target == null : t.Target?.Id == target.Id));
        Check(task != null && game.Process(task), "legal play: " + card.Card.Id);
    }

    private static void PlayBranch(Game game, IPlayable card, int branch, ICharacter target = null)
    {
        var task = card.Controller.Options().FirstOrDefault(t =>
            t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == card.Id && t.ChooseOne == branch
            && (target == null ? t.Target == null : t.Target?.Id == target.Id));
        Check(task != null && game.Process(task), "legal branch play: " + card.Card.Id + " branch " + branch);
    }

    private static void EndTurn(Game game) =>
        Check(game.Process(EndTurnTask.Any(game.CurrentPlayer)), "end turn accepted for " + game.CurrentPlayer.Name);

    private static Minion Summon(Controller c, string id) => Core2026Proof.Summon(c, id);

    private static void Kill(Game game, Minion minion) => Core2026Proof.Kill(game, minion);

    private static void AttackHero(Game game, Controller c, ICharacter target)
    {
        var task = c.Options().FirstOrDefault(t =>
            t.PlayerTaskType == PlayerTaskType.HERO_ATTACK && t.Target?.Id == target.Id);
        Check(task != null && game.Process(task), "legal hero attack: " + c.Name);
    }

    // ------------------------------------------------------------------ registration and admission

    // Official 37.2.0.258741 zhCN names: 阳光汲取者莱妮莎 VAC_507, 斩星巨刃 GDB_726, 星际研究员 GDB_728,
    // 明澈圣契 GDB_137, 神性圣契 GDB_138. Engine facts carry the printed English names.
    private static void RegistrationAndAdmission()
    {
        void WildOnly(Card card, string id)
        {
            Check(WildCatalog.IsPrinting(card) && WildCatalog.IsConstructed(id), id + " is a Wild printing and constructed-admitted");
            Check(LocalDecks.IsLegalWildCard(id) && LocalDecks.IsAdmittedWildCard(id) && LocalDecks.IsPlayableWildCard(id),
                id + " passes the engine and plugin Wild constructed gates");
            Check(!OfflinePoolPolicy.Load().IsStandard(card) && !StandardSets.CollectibleIds.Contains(id)
                && !Cards.StandardSets.Contains(card.Set), id + " stays out of Standard at 37.2");
            Check(Cards.IsFormatLegal(card, FormatType.FT_WILD) && !Cards.IsFormatLegal(card, FormatType.FT_STANDARD),
                id + " legal in Wild, not in the current Standard meta");
            Check(EffectModules.ByDbfId.TryGetValue(card.AssetId, out string module) && module == id,
                id + " registered as an effect module");
            Check(card.Implemented && card.ExcludeFromLegacyRandomPools && card.Collectible,
                id + " registered implemented, collectible and out of legacy random pools");
        }

        // VAC_507 阳光汲取者莱妮莎 — 5-mana 2/6 Paladin Legendary minion, Island Vacation (1905), Rogue Tourist, Aura.
        var lynessa = Cards.FromId(Lynessa);
        Check(lynessa != null && lynessa.AssetId == 105682 && lynessa.Id == Lynessa && lynessa.Name == "Sunsapper Lynessa",
            "VAC_507 dbf 105682 identity");
        Check(lynessa.Type == CardType.MINION && lynessa.Cost == 5 && lynessa.ATK == 2 && lynessa.Health == 6
            && lynessa[GameTag.HEALTH] == 6 && lynessa.ATK == 2 && lynessa.Class == CardClass.PALADIN
            && lynessa.Rarity == Rarity.LEGENDARY && (int)lynessa.Set == 1905 && lynessa.Races.Count == 0
            && lynessa[GameTag.ELITE] == 1 && lynessa[GameTag.AURA] == 1
            && lynessa[GameTag.BATTLECRY] == 0 && lynessa[GameTag.DEATHRATTLE] == 0
            && lynessa[GameTag.TRIGGER_VISUAL] == 0 && lynessa[GameTag.TAUNT] == 0
            && lynessa[(GameTag)1724] == 1 && lynessa[(GameTag)2589] == 1 && lynessa[(GameTag)2936] == 1
            && lynessa[(GameTag)3228] == 7 && lynessa[(GameTag)3597] == 1 && lynessa[(GameTag)4357] == 1
            && lynessa.Text == "[x]<b>Rogue Tourist</b>\nYour spells that cost (2)\nor less cast twice.",
            "VAC_507 Island Vacation 5-mana 2/6 Paladin Legendary Rogue Tourist Aura with official facts text and tags");
        Check(lynessa.Power != null && lynessa.Power.PowerTask == null && lynessa.Power.Aura == null
            && lynessa.Power.Trigger == null && lynessa.Power.DeathrattleTask == null,
            "VAC_507 is a static repeat declaration with no played-power or trigger tasks");
        WildOnly(lynessa, Lynessa);
        Check(CardClassRules.IsAllowedInDeck(lynessa, CardClass.PALADIN) && !CardClassRules.IsAllowedInDeck(lynessa, CardClass.MAGE),
            "VAC_507 is a Paladin-only deck card");

        // GDB_726 斩星巨刃 — 3-mana 3/2 Paladin Rare weapon, Space (1935), Battlecry and Deathrattle.
        var slicer = Cards.FromId(Starslicer);
        Check(slicer != null && slicer.AssetId == 110573 && slicer.Id == Starslicer && slicer.Name == "Interstellar Starslicer",
            "GDB_726 dbf 110573 identity");
        Check(slicer.Type == CardType.WEAPON && slicer.Cost == 3 && slicer.ATK == 3 && slicer.Health == 2
            && slicer[GameTag.HEALTH] == 2 && slicer[GameTag.DURABILITY] == 2 && slicer[GameTag.DAMAGE] == 0
            && slicer.Class == CardClass.PALADIN && slicer.Rarity == Rarity.RARE && (int)slicer.Set == 1935
            && slicer[GameTag.BATTLECRY] == 1 && slicer[GameTag.DEATHRATTLE] == 1
            && slicer[GameTag.TRIGGER_VISUAL] == 0 && slicer[GameTag.SPELLBURST] == 0
            && slicer.Text == "<b>Battlecry and Deathrattle:</b> Reduce the Cost of your Librams by (1)\nthis game.",
            "GDB_726 Space 3-mana 3/2 Paladin Rare weapon with Battlecry/Deathrattle and official facts text/tags");
        Check(slicer.Power?.PowerTask is CustomTask && slicer.Power.DeathrattleTask is CustomTask
            && slicer.Power.Aura == null && slicer.Power.Trigger == null,
            "GDB_726 Battlecry and Deathrattle are scripted custom tasks with no other power parts");
        WildOnly(slicer, Starslicer);
        Check(CardClassRules.IsAllowedInDeck(slicer, CardClass.PALADIN) && !CardClassRules.IsAllowedInDeck(slicer, CardClass.MAGE),
            "GDB_726 is a Paladin-only deck card");

        // GDB_728 星际研究员 — 2-mana 2/2 Paladin Common Draenei minion, Space (1935), Battlecry and Spellburst.
        var researcher = Cards.FromId(Researcher);
        Check(researcher != null && researcher.AssetId == 110610 && researcher.Id == Researcher
            && researcher.Name == "Interstellar Researcher", "GDB_728 dbf 110610 identity");
        Check(researcher.Type == CardType.MINION && researcher.Cost == 2 && researcher.ATK == 2 && researcher.Health == 2
            && researcher[GameTag.ATK] == 2 && researcher[GameTag.HEALTH] == 2
            && researcher.Class == CardClass.PALADIN && researcher.Rarity == Rarity.COMMON && (int)researcher.Set == 1935
            && researcher.IsRace(Race.DRAENEI) && researcher.Races.Count == 1 && researcher[GameTag.CARDRACE] == 2
            && researcher[GameTag.BATTLECRY] == 1 && researcher[GameTag.SPELLBURST] == 1
            && researcher[GameTag.TRIGGER_VISUAL] == 0 && researcher[GameTag.SPELL_SCHOOL] == 0
            && researcher.Text == "<b>Battlecry and <b>Spellburst</b>:</b> Draw a Libram.",
            "GDB_728 Space 2-mana 2/2 Paladin Common Draenei with Battlecry/Spellburst and official facts text/tags");
        Check(researcher.Power?.PowerTask != null && researcher.Power.Trigger != null
            && researcher.Power.Trigger.Type == TriggerType.SPELLBURST
            && researcher.Power.Aura == null && researcher.Power.DeathrattleTask == null,
            "GDB_728 has a Battlecry task and a shared Spellburst trigger");
        WildOnly(researcher, Researcher);
        Check(CardClassRules.IsAllowedInDeck(researcher, CardClass.PALADIN) && !CardClassRules.IsAllowedInDeck(researcher, CardClass.MAGE),
            "GDB_728 is a Paladin-only deck card");

        // GDB_137 明澈圣契 — 3-mana Paladin Common Holy spell, Space (1935), Libram tag 1546.
        var clarity = Cards.FromId(Clarity);
        Check(clarity != null && clarity.AssetId == 111644 && clarity.Id == Clarity && clarity.Name == "Libram of Clarity",
            "GDB_137 dbf 111644 identity");
        Check(clarity.Type == CardType.SPELL && clarity.Cost == 3 && clarity.Class == CardClass.PALADIN
            && clarity.Rarity == Rarity.COMMON && (int)clarity.Set == 1935
            && clarity[GameTag.SPELL_SCHOOL] == 5 && clarity[LibramTag] == 1
            && clarity[GameTag.MULTIPLE_CLASSES] == 0 && clarity[GameTag.TRIGGER_VISUAL] == 0
            && clarity.PlayRequirements.Count == 0
            && clarity.Text == "Draw 2 minions.\nIf this costs (0), give them +2/+1.",
            "GDB_137 Space 3-mana Paladin Common Holy Libram spell with official facts text/tags and no target requirement");
        Check(clarity.Power?.PowerTask is CustomTask && clarity.Power.Aura is AdaptiveCostEffect
            && clarity.Power.Trigger == null && clarity.ConsumesHistory,
            "GDB_137 has a custom draw/buff task and the shared Libram adaptive cost aura");
        WildOnly(clarity, Clarity);
        Check(CardClassRules.IsAllowedInDeck(clarity, CardClass.PALADIN) && !CardClassRules.IsAllowedInDeck(clarity, CardClass.MAGE),
            "GDB_137 is a Paladin-only deck card");

        // GDB_138 神性圣契 — 4-mana Paladin Epic Holy spell, Space (1935), Libram tag 1546, minion target.
        var divinity = Cards.FromId(Divinity);
        Check(divinity != null && divinity.AssetId == 111647 && divinity.Id == Divinity && divinity.Name == "Libram of Divinity",
            "GDB_138 dbf 111647 identity");
        Check(divinity.Type == CardType.SPELL && divinity.Cost == 4 && divinity.Class == CardClass.PALADIN
            && divinity.Rarity == Rarity.EPIC && (int)divinity.Set == 1935
            && divinity[GameTag.SPELL_SCHOOL] == 5 && divinity[LibramTag] == 1
            && divinity[GameTag.MULTIPLE_CLASSES] == 0 && divinity[GameTag.TRIGGER_VISUAL] == 0
            && divinity.PlayRequirements.Count == 2
            && divinity.PlayRequirements.TryGetValue(PlayReq.REQ_TARGET_TO_PLAY, out int targetNeed) && targetNeed == 0
            && divinity.PlayRequirements.TryGetValue(PlayReq.REQ_MINION_TARGET, out int minionNeed) && minionNeed == 0
            && !divinity.PlayRequirements.ContainsKey(PlayReq.REQ_FRIENDLY_TARGET)
            && !divinity.PlayRequirements.ContainsKey(PlayReq.REQ_TARGET_IF_AVAILABLE)
            && divinity.Text == "Give a minion +3/+3. If this costs (0), return this to your hand\nat the end of your turn.",
            "GDB_138 Space 4-mana Paladin Epic Holy Libram spell with official facts text/tags and mandatory minion target");
        Check(divinity.Power?.PowerTask is CustomTask && divinity.Power.Aura is AdaptiveCostEffect
            && divinity.Power.Trigger == null && divinity.ConsumesHistory,
            "GDB_138 has a custom buff/timer task and the shared Libram adaptive cost aura");
        WildOnly(divinity, Divinity);
        Check(CardClassRules.IsAllowedInDeck(divinity, CardClass.PALADIN) && !CardClassRules.IsAllowedInDeck(divinity, CardClass.MAGE),
            "GDB_138 is a Paladin-only deck card");

        // Printed token definitions carried by those cards.
        var clarityBuff = Cards.FromId(ClarityBuff);
        Check(clarityBuff != null && clarityBuff.AssetId == 111887 && clarityBuff.Name == "Clarity"
            && clarityBuff.Type == CardType.ENCHANTMENT && (int)clarityBuff.Set == 1935 && clarityBuff.Class == CardClass.PALADIN
            && !clarityBuff.Collectible && clarityBuff.Text == "+2/+1."
            && clarityBuff.Implemented && clarityBuff.ExcludeFromLegacyRandomPools
            && EffectModules.ByDbfId.TryGetValue(111887, out string clarityModule) && clarityModule == ClarityBuff
            && clarityBuff.Power?.Enchant != null, "GDB_137e1 Clarity +2/+1 enchantment token registered");
        var divinityBuff = Cards.FromId(DivinityBuff);
        Check(divinityBuff != null && divinityBuff.AssetId == 111649 && divinityBuff.Name == "Divine Learnings"
            && divinityBuff.Type == CardType.ENCHANTMENT && (int)divinityBuff.Set == 1935 && divinityBuff.Class == CardClass.PALADIN
            && !divinityBuff.Collectible && divinityBuff.Text == "+3/+3."
            && divinityBuff.Implemented && divinityBuff.ExcludeFromLegacyRandomPools
            && EffectModules.ByDbfId.TryGetValue(111649, out string buffModule) && buffModule == DivinityBuff
            && divinityBuff.Power?.Enchant != null, "GDB_138e Divine Learnings +3/+3 enchantment token registered");
        var divinityTimer = Cards.FromId(DivinityTimer);
        Check(divinityTimer != null && divinityTimer.AssetId == 115363 && divinityTimer.Name == "Libram of Divinity"
            && divinityTimer.Type == CardType.ENCHANTMENT && (int)divinityTimer.Set == 1935
            && divinityTimer.Class == CardClass.PALADIN && !divinityTimer.Collectible
            && divinityTimer.Text == "At the end of your turn, get a Libram of Divinity."
            && divinityTimer.Implemented && divinityTimer.ExcludeFromLegacyRandomPools
            && EffectModules.ByDbfId.TryGetValue(115363, out string timerModule) && timerModule == DivinityTimer
            && divinityTimer.Power?.Trigger != null && divinityTimer.Power.Trigger.Type == TriggerType.TURN_END
            && divinityTimer.Power.PowerTask == null && divinityTimer.Power.Aura == null,
            "GDB_138e2 end-of-turn timer enchantment token registered");
        var slicerEnchantment = Cards.FromId(StarslicerEnchantment);
        Check(slicerEnchantment != null && slicerEnchantment.AssetId == 110574
            && slicerEnchantment.Name == "Interstellar Libram Enchantment"
            && slicerEnchantment.Type == CardType.ENCHANTMENT && (int)slicerEnchantment.Set == 1935
            && slicerEnchantment.Class == CardClass.PALADIN && !slicerEnchantment.Collectible
            && slicerEnchantment.Text == "Your Librams cost (1) less this game."
            && slicerEnchantment.Implemented && slicerEnchantment.ExcludeFromLegacyRandomPools
            && EffectModules.ByDbfId.TryGetValue(110574, out string slicerModule) && slicerModule == StarslicerEnchantment
            && slicerEnchantment.Power != null,
            "GDB_726e Interstellar Libram Enchantment token registered");
        foreach (string token in new[] { ClarityBuff, DivinityBuff, DivinityTimer, StarslicerEnchantment })
            Check(!WildCatalog.IsConstructed(token) && !WildCatalog.IsPrinting(Cards.FromId(token)),
                token + " is an enchantment token, not a constructed Wild card");

        // The official Libram family is exactly the cards carrying tag 1546; the support pieces are not Librams.
        string[] librams = Cards.All.Where(c => c[LibramTag] == 1).Select(c => c.Id).OrderBy(id => id, StringComparer.Ordinal).ToArray();
        Check(librams.SequenceEqual(new[] { LibramOfJustice, LibramOfHope, LibramOfWisdom, Clarity, Divinity, LibramOfFaith, LibramOfJudgment, "YOP_011t" }),
            "tag 1546 marks exactly the eight official Libram definitions: " + string.Join(",", librams));
        foreach (string support in new[] { Lynessa, Starslicer, Researcher, AldorAttendant, AldorTruthseeker })
            Check(Cards.FromId(support)[LibramTag] == 0, support + " is not itself a Libram");

        // Existing Libram support keeps its shared cost aura and counter tasks.
        foreach (string existing in new[] { LibramOfJustice, LibramOfHope, LibramOfWisdom })
            Check(Cards.FromId(existing).Power?.Aura is AdaptiveCostEffect && Cards.FromId(existing)[LibramTag] == 1,
                existing + " keeps its Libram tag and adaptive discount aura");
        Check(Cards.FromId(AldorAttendant).Power?.PowerTask is CustomTask && Cards.FromId(AldorTruthseeker).Power?.PowerTask is CustomTask,
            "BT_020/BT_026 keep their discount battlecry tasks");
    }

    // ------------------------------------------------------------------ Libram cost auras

    private static void CheckCost(IPlayable card, int expected, string what)
    {
        Check(card.Cost == expected && card[GameTag.COST] == expected,
            what + ": " + card.Card.Id + " costs " + expected + ", got " + card.Cost + "/" + card[GameTag.COST]);
    }

    private static void LibramDiscountCosts()
    {
        var game = NewGame(seed: 33);
        var p1 = game.Player1;
        ClearHand(p1);
        ClearHand(game.Player2);
        var clarity = PlayToHand(p1, Clarity);
        var divinity = PlayToHand(p1, Divinity);
        var wisdom = PlayToHand(p1, LibramOfWisdom);
        var justice = PlayToHand(p1, LibramOfJustice);
        var hope = PlayToHand(p1, LibramOfHope);
        var holy = PlayToHand(p1, HolyLight);
        var yeti = PlayToHand(p1, Yeti);
        var researcher = (Minion)PlayToHand(p1, Researcher);
        var lynessa = PlayToHand(p1, Lynessa);
        var slicer = PlayToHand(p1, Starslicer);

        // No discount: GDB_137/GDB_138 start at their printed costs, like the existing Librams.
        CheckCost(clarity, 3, "stack 0");
        CheckCost(divinity, 4, "stack 0");
        CheckCost(wisdom, 2, "stack 0");
        CheckCost(justice, 5, "stack 0");
        CheckCost(hope, 9, "stack 0");
        CheckCost(holy, 2, "stack 0 non-Libram");
        CheckCost(yeti, 4, "stack 0 non-Libram");
        CheckCost(researcher, 2, "stack 0 support");
        CheckCost(lynessa, 5, "stack 0 support");
        CheckCost(slicer, 3, "stack 0 support");

        // Each point of the shared counter reduces every Libram by one; other cards never move.
        int[][] expected =
        {
            new[] { 2, 3, 1, 4, 8 }, new[] { 1, 2, 0, 3, 7 }, new[] { 0, 1, 0, 2, 6 },
            new[] { 0, 0, 0, 1, 5 }, new[] { 0, 0, 0, 0, 0 }, new[] { 0, 0, 0, 0, 0 }
        };
        int[] stacks = { 1, 2, 3, 4, 9, 20 };
        for (int i = 0; i < stacks.Length; i++)
        {
            p1[BtPaladinCards.LibramDiscount] = stacks[i];
            game.AuraUpdate();
            CheckCost(clarity, expected[i][0], "stack " + stacks[i]);
            CheckCost(divinity, expected[i][1], "stack " + stacks[i]);
            CheckCost(wisdom, expected[i][2], "stack " + stacks[i]);
            CheckCost(justice, expected[i][3], "stack " + stacks[i]);
            CheckCost(hope, expected[i][4], "stack " + stacks[i]);
            CheckCost(holy, 2, "stack " + stacks[i] + " non-Libram");
            CheckCost(yeti, 4, "stack " + stacks[i] + " non-Libram");
            CheckCost(researcher, 2, "stack " + stacks[i] + " support");
            CheckCost(lynessa, 5, "stack " + stacks[i] + " support");
            CheckCost(slicer, 3, "stack " + stacks[i] + " support");
        }

        // Existing support sources feed the exact same counter and therefore the two new Librams too.
        var old = NewGame(seed: 35);
        var o1 = old.Player1;
        ClearHand(o1);
        ClearHand(old.Player2);
        SetDeck(o1, Enumerable.Repeat(Kobold, 10).ToArray());
        var oClarity = PlayToHand(o1, Clarity);
        var oDivinity = PlayToHand(o1, Divinity);
        var oWisdom = PlayToHand(o1, LibramOfWisdom);
        GiveMana(o1, 10);
        Play(old, PlayToHand(o1, AldorAttendant));
        Check(o1[BtPaladinCards.LibramDiscount] == 1, "BT_020 battlecry adds one Libram discount");
        CheckCost(oClarity, 2, "BT_020");
        CheckCost(oDivinity, 3, "BT_020");
        CheckCost(oWisdom, 1, "BT_020");
        EndTurn(old);
        EndTurn(old);
        GiveMana(o1, 10);
        Play(old, PlayToHand(o1, AldorTruthseeker));
        Check(o1[BtPaladinCards.LibramDiscount] == 3, "BT_026 battlecry adds two more Libram discount");
        CheckCost(oClarity, 0, "BT_020+BT_026");
        CheckCost(oDivinity, 1, "BT_020+BT_026");
        CheckCost(oWisdom, 0, "BT_020+BT_026");
    }

    // ------------------------------------------------------------------ GDB_726 斩星巨刃

    private static Game StarslicerFixture(out Controller p1, out Controller p2, out Weapon weapon, out IPlayable clarity,
        out IPlayable divinity, out IPlayable wisdom, out IPlayable justice, out IPlayable hope, out IPlayable holy,
        out IPlayable yeti, int seed)
    {
        var game = NewGame(seed: seed);
        p1 = game.Player1;
        p2 = game.Player2;
        ClearHand(p1);
        ClearHand(p2);
        SetDeck(p1, Enumerable.Repeat(Kobold, 10).ToArray());
        SetDeck(p2, Enumerable.Repeat(Croc, 10).ToArray());
        clarity = PlayToHand(p1, Clarity);
        divinity = PlayToHand(p1, Divinity);
        wisdom = PlayToHand(p1, LibramOfWisdom);
        justice = PlayToHand(p1, LibramOfJustice);
        hope = PlayToHand(p1, LibramOfHope);
        holy = PlayToHand(p1, HolyLight);
        yeti = PlayToHand(p1, Yeti);
        weapon = (Weapon)PlayToHand(p1, Starslicer);
        return game;
    }

    private static void StarslicerBattlecryAndBreak()
    {
        var game = StarslicerFixture(out var p1, out var p2, out var weapon, out var clarity, out var divinity,
            out var wisdom, out var justice, out var hope, out var holy, out var yeti, seed: 41);
        GiveMana(p1, 10);
        Play(game, weapon);
        Check(p1.UsedMana == 3 && p1.Hero.Weapon == weapon && weapon.Card.Id == Starslicer,
            "GDB_726 is played for 3 Mana and equips as the hero's weapon");
        Check(weapon.AttackDamage == 3 && weapon.Durability == 2 && weapon.Damage == 0,
            "GDB_726 is a 3/2 weapon on the board");
        Check(p1[BtPaladinCards.LibramDiscount] == 1 && p1.Opponent[BtPaladinCards.LibramDiscount] == 0,
            "Battlecry adds one Libram discount to the caster only");
        CheckCost(clarity, 2, "after GDB_726 Battlecry");
        CheckCost(divinity, 3, "after GDB_726 Battlecry");
        CheckCost(wisdom, 1, "after GDB_726 Battlecry");
        CheckCost(justice, 4, "after GDB_726 Battlecry");
        CheckCost(hope, 8, "after GDB_726 Battlecry");
        CheckCost(holy, 2, "after GDB_726 Battlecry non-Libram");
        CheckCost(yeti, 4, "after GDB_726 Battlecry non-Libram");

        // One attack consumes one Durability and does not fire the Deathrattle.
        AttackHero(game, p1, p2.Hero);
        Check(p2.Hero.Damage == 3 && weapon.Durability == 1 && p1.Hero.Weapon == weapon,
            "first hero attack deals 3 and leaves GDB_726 equipped with 1 Durability");
        Check(p1[BtPaladinCards.LibramDiscount] == 1 && clarity.Cost == 2 && divinity.Cost == 3,
            "attacking without breaking does not trigger the Deathrattle");

        // Second attack breaks the weapon: Deathrattle grants the second point of discount.
        EndTurn(game);
        EndTurn(game);
        GiveMana(p1, 10);
        AttackHero(game, p1, p2.Hero);
        Check(p2.Hero.Damage == 6 && p1.Hero.Weapon == null && weapon.Zone == p1.GraveyardZone,
            "last Durability breaks GDB_726 into the owner's graveyard");
        Check(p1[BtPaladinCards.LibramDiscount] == 2, "GDB_726 Deathrattle adds the second Libram discount");
        CheckCost(clarity, 1, "after GDB_726 Deathrattle");
        CheckCost(divinity, 2, "after GDB_726 Deathrattle");
        CheckCost(wisdom, 0, "after GDB_726 Deathrattle");
        CheckCost(justice, 3, "after GDB_726 Deathrattle");
        CheckCost(hope, 7, "after GDB_726 Deathrattle");
        CheckCost(holy, 2, "after GDB_726 Deathrattle non-Libram");
        CheckCost(yeti, 4, "after GDB_726 Deathrattle non-Libram");

        // The discount survives the weapon and subsequent turns (it is a game-long controller counter).
        EndTurn(game);
        EndTurn(game);
        Check(p1[BtPaladinCards.LibramDiscount] == 2 && clarity.Cost == 1 && divinity.Cost == 2
            && wisdom.Cost == 0 && justice.Cost == 3 && hope.Cost == 7,
            "after the weapon is gone the Libram discounts persist across turns");
    }

    private static void StarslicerReplaceDestroyAndMultiplier()
    {
        // Replacing GDB_726 with another weapon triggers the old weapon's Deathrattle.
        var replaced = StarslicerFixture(out var r1, out var r2, out var first, out var rClarity, out var rDivinity,
            out var rWisdom, out _, out _, out _, out _, seed: 43);
        GiveMana(r1, 10);
        Play(replaced, first);
        Check(r1[BtPaladinCards.LibramDiscount] == 1 && r1.Hero.Weapon == first, "fixture: GDB_726 equipped, discount 1");
        var axe = PlayToHand(r1, "CS2_106");
        GiveMana(r1, 10);
        Play(replaced, axe);
        Check(r1.Hero.Weapon == axe && first.Zone == r1.GraveyardZone && axe.Card.Id == "CS2_106",
            "playing another weapon replaces GDB_726 and puts it in the graveyard");
        Check(r1[BtPaladinCards.LibramDiscount] == 2, "replacement fires GDB_726's Deathrattle for another discount");
        CheckCost(rClarity, 1, "GDB_726 replaced");
        CheckCost(rDivinity, 2, "GDB_726 replaced");
        CheckCost(rWisdom, 0, "GDB_726 replaced");

        // A weapon destroyed by Acidic Swamp Ooze also triggers the Deathrattle.
        var destroyed = StarslicerFixture(out var d1, out var d2, out var victim, out var dClarity, out var dDivinity,
            out _, out _, out _, out _, out _, seed: 45);
        GiveMana(d1, 10);
        Play(destroyed, victim);
        EndTurn(destroyed);
        GiveMana(d2, 10);
        Play(destroyed, PlayToHand(d2, "EX1_066"));
        Check(d1.Hero.Weapon == null && victim.Zone == d1.GraveyardZone,
            "Acidic Swamp Ooze destroys GDB_726");
        Check(d1[BtPaladinCards.LibramDiscount] == 2, "a destroyed GDB_726 triggers its Deathrattle");
        CheckCost(dClarity, 1, "GDB_726 destroyed");
        CheckCost(dDivinity, 2, "GDB_726 destroyed");

        // Existing doubled-Deathrattle rule: Necromechanic repeats the weapon's Deathrattle twice.
        var doubled = StarslicerFixture(out var n1, out var n2, out var repeated, out var nClarity, out _, out _, out _,
            out _, out _, out _, seed: 47);
        Summon(n1, Necromechanic);
        GiveMana(n1, 10);
        Play(doubled, repeated);
        Check(n1[BtPaladinCards.LibramDiscount] == 1, "fixture: Battlecry gives one discount");
        EndTurn(doubled);
        EndTurn(doubled);
        GiveMana(n1, 10);
        AttackHero(doubled, n1, n2.Hero);
        EndTurn(doubled);
        EndTurn(doubled);
        GiveMana(n1, 10);
        AttackHero(doubled, n1, n2.Hero);
        Check(n1.Hero.Weapon == null && repeated.Zone == n1.GraveyardZone, "GDB_726 broke on the second attack");
        Check(n1[BtPaladinCards.LibramDiscount] == 3,
            "with Necromechanic the Deathrattle repeats once more (Battlecry 1 + Deathrattle 2 = 3)");
        CheckCost(nClarity, 0, "doubled GDB_726 Deathrattle");
    }

    private static void StarslicerStacksWithAldor()
    {
        var game = StarslicerFixture(out var p1, out _, out var weapon, out var clarity, out var divinity, out var wisdom,
            out var justice, out _, out var holy, out var yeti, seed: 49);
        GiveMana(p1, 10);
        Play(game, PlayToHand(p1, AldorAttendant));
        Check(p1[BtPaladinCards.LibramDiscount] == 1, "BT_020 grants +1");
        EndTurn(game);
        EndTurn(game);
        GiveMana(p1, 10);
        Play(game, PlayToHand(p1, AldorTruthseeker));
        Check(p1[BtPaladinCards.LibramDiscount] == 3, "BT_026 grants +2 more");
        CheckCost(clarity, 0, "old sources only");
        CheckCost(divinity, 1, "old sources only");
        CheckCost(wisdom, 0, "old sources only");
        CheckCost(justice, 2, "old sources only");
        EndTurn(game);
        EndTurn(game);
        GiveMana(p1, 10);
        Play(game, weapon);
        Check(p1[BtPaladinCards.LibramDiscount] == 4, "GDB_726 Battlecry stacks on the existing counter (3 + 1)");
        CheckCost(clarity, 0, "old sources + GDB_726 Battlecry");
        CheckCost(divinity, 0, "old sources + GDB_726 Battlecry");
        CheckCost(wisdom, 0, "old sources + GDB_726 Battlecry");
        CheckCost(justice, 1, "old sources + GDB_726 Battlecry");
        CheckCost(holy, 2, "non-Libram unaffected by stacked discounts");
        CheckCost(yeti, 4, "non-Libram unaffected by stacked discounts");

        // Break the weapon in the same turn with hero attack after clearing exhaustion via turn transition is not
        // needed for a fresh hero: first attack is legal on the turn GDB_726 was played.
        AttackHero(game, p1, p1.Opponent.Hero);
        if (p1.Hero.Weapon != null)
        {
            EndTurn(game);
            EndTurn(game);
            AttackHero(game, p1, p1.Opponent.Hero);
        }
        Check(p1.Hero.Weapon == null && weapon.Zone == p1.GraveyardZone, "GDB_726 broke after two attacks");
        Check(p1[BtPaladinCards.LibramDiscount] == 5, "GDB_726 Deathrattle stacks to 5");
        CheckCost(clarity, 0, "stack 5");
        CheckCost(divinity, 0, "stack 5");
        CheckCost(justice, 0, "stack 5");
        CheckCost(holy, 2, "stack 5 non-Libram");
    }

    private static void StarslicerCloneAndSnapshot()
    {
        var game = StarslicerFixture(out var p1, out var p2, out var weapon, out var clarity, out var divinity,
            out var wisdom, out var justice, out _, out var holy, out var yeti, seed: 51);
        GiveMana(p1, 10);
        Play(game, weapon);
        Check(p1[BtPaladinCards.LibramDiscount] == 1 && p1.Hero.Weapon == weapon && clarity.Cost == 2 && divinity.Cost == 3,
            "fixture: GDB_726 equipped with one discount");

        byte[] snapshot = game.SaveSnapshot();
        var restored = Game.LoadSnapshot(snapshot);
        var r1 = restored.Player1;
        var r2 = restored.Player2;
        var restoredWeapon = r1.Hero.Weapon;
        Check(restoredWeapon != null && restoredWeapon.Card.Id == Starslicer && restoredWeapon.AttackDamage == 3
            && restoredWeapon.Durability == 2 && r1[BtPaladinCards.LibramDiscount] == 1
            && InHand(r1, Clarity).Cost == 2 && InHand(r1, Divinity).Cost == 3 && InHand(r1, LibramOfWisdom).Cost == 1,
            "snapshot restores the equipped GDB_726, its counter and the discounted Libram costs");
        AttackHero(restored, r1, r2.Hero);
        EndTurn(restored);
        EndTurn(restored);
        AttackHero(restored, r1, r2.Hero);
        Check(r1.Hero.Weapon == null && restoredWeapon.Zone == r1.GraveyardZone && r1[BtPaladinCards.LibramDiscount] == 2
            && InHand(r1, Clarity).Cost == 1 && InHand(r1, LibramOfJustice).Cost == 3,
            "breaking the restored weapon adds the Deathrattle discount in the restored game");
        Check(p1[BtPaladinCards.LibramDiscount] == 1 && p1.Hero.Weapon == weapon && weapon.Durability == 2
            && clarity.Cost == 2 && divinity.Cost == 3,
            "the original game is unaffected by the restored game's weapon break");

        var clone = game.CloneExact();
        var c1 = clone.Player1;
        var cloneWeapon = c1.Hero.Weapon;
        Check(cloneWeapon != null && cloneWeapon.Card.Id == Starslicer && cloneWeapon.Durability == 2
            && c1[BtPaladinCards.LibramDiscount] == 1 && InHand(c1, Clarity).Cost == 2 && InHand(c1, Divinity).Cost == 3,
            "CloneExact copies the equipped GDB_726, counter and discounted costs");
        AttackHero(clone, c1, clone.Player2.Hero);
        EndTurn(clone);
        EndTurn(clone);
        AttackHero(clone, c1, clone.Player2.Hero);
        Check(c1.Hero.Weapon == null && c1[BtPaladinCards.LibramDiscount] == 2 && InHand(c1, Clarity).Cost == 1,
            "clone's GDB_726 break resolves independently");
        Check(p1[BtPaladinCards.LibramDiscount] == 1 && p1.Hero.Weapon == weapon && weapon.Durability == 2
            && clarity.Cost == 2 && divinity.Cost == 3 && holy.Cost == 2 && yeti.Cost == 4,
            "original game and hand stay unchanged after the clone's weapon break");
    }

    // ------------------------------------------------------------------ GDB_728 星际研究员

    private static int LibramsIn(IEnumerable<IPlayable> cards) => cards.Count(c => c.Card[LibramTag] == 1);

    private static void ResearcherBattlecryAndSpellburst()
    {
        var game = NewGame(seed: 61);
        var p1 = game.Player1;
        var p2 = game.Player2;
        ClearHand(p1);
        ClearHand(p2);
        SetDeck(p1, Yeti, Clarity, Croc, LibramOfWisdom, HolyLight, Divinity, LibramOfJustice, Kobold, LibramOfHope, Wisp);
        var researcher = (Minion)PlayToHand(p1, Researcher);
        GiveMana(p1, 10);
        Play(game, researcher);
        Check(p1.UsedMana == 2 && researcher.Zone == p1.BoardZone && researcher.AttackDamage == 2 && researcher.Health == 2
            && researcher.IsRace(Race.DRAENEI), "GDB_728 is played for 2 as a 2/2 Draenei");
        Check(researcher[GameTag.SPELLBURST] == 1, "GDB_728 keeps its fresh Spellburst after the Battlecry");
        Check(p1.HandZone.Count == 1 && LibramsIn(p1.HandZone) == 1 && p1.HandZone[0].Card[LibramTag] == 1,
            "Battlecry draws exactly one Libram into the hand");
        Check(p1.DeckZone.Count == 9 && LibramsIn(p1.DeckZone) == 4 && LibramsIn(p1.HandZone) == 1,
            "one Libram left the deck; the other four Librams and five non-Librams remain in the deck");
        foreach (string nonLibram in new[] { Yeti, Croc, HolyLight, Kobold, Wisp })
            Check(p1.DeckZone.Any(c => c.Card.Id == nonLibram), "Battlecry does not draw non-Libram " + nonLibram);
        IPlayable battlecryDraw = p1.HandZone[0];
        Check(p1.GraveyardZone.Count == 0 && p1.Hero.Health == 30, "Battlecry draw is not fatigue and nothing was burned");

        // Casting a spell triggers the Spellburst once: one more Libram is drawn and the keyword is spent.
        var might = PlayToHand(p1, BlessingOfMight);
        GiveMana(p1, 10);
        Play(game, might, researcher);
        Check(researcher.AttackDamage == 5 && researcher.Zone == p1.BoardZone,
            "Blessing of Might resolves on GDB_728 normally");
        Check(researcher[GameTag.SPELLBURST] == 0, "the first friendly spell spends Spellburst");
        Check(p1.HandZone.Count == 2 && LibramsIn(p1.HandZone) == 2 && p1.HandZone.Contains(battlecryDraw),
            "Spellburst draws exactly one more Libram; the Battlecry draw stays in hand");
        Check(p1.DeckZone.Count == 8 && LibramsIn(p1.DeckZone) == 3 && LibramsIn(p1.HandZone) == 2,
            "the Spellburst Libram came from the deck");
        foreach (string nonLibram in new[] { Yeti, Croc, HolyLight, Kobold, Wisp })
            Check(p1.DeckZone.Any(c => c.Card.Id == nonLibram), "Spellburst does not draw non-Libram " + nonLibram);

        // A second spell after the keyword is spent draws nothing.
        var protection = PlayToHand(p1, HandOfProtection);
        GiveMana(p1, 10);
        Play(game, protection, researcher);
        Check(researcher.HasDivineShield && researcher[GameTag.SPELLBURST] == 0,
            "a later friendly spell resolves normally but Spellburst stays spent");
        Check(p1.HandZone.Count == 2 && LibramsIn(p1.HandZone) == 2 && p1.DeckZone.Count == 8
            && p1.GraveyardZone.All(c => c.Card.Id != Clarity && c.Card.Id != Divinity),
            "the second spell draws nothing; no extra Libram left the deck");
    }

    private static void ResearcherLibramFamily()
    {
        foreach (string libram in new[]
                 {
                     LibramOfJustice, LibramOfHope, LibramOfWisdom, Clarity, Divinity, LibramOfFaith, LibramOfJudgment, "YOP_011t"
                 })
        {
            Check(Cards.FromId(libram)[LibramTag] == 1, "fixture: " + libram + " carries Libram tag 1546");
            var game = NewGame(seed: 63);
            var p1 = game.Player1;
            ClearHand(p1);
            ClearHand(game.Player2);
            SetDeck(p1, libram, Yeti, HolyLight);
            GiveMana(p1, 10);
            Play(game, PlayToHand(p1, Researcher));
            Check(p1.HandZone.Count == 1 && p1.HandZone[0].Card.Id == libram,
                "GDB_728 Battlecry draws Libram " + libram + " from a mixed deck");
            Check(p1.DeckZone.Count == 2 && p1.DeckZone.All(c => c.Card[LibramTag] == 0)
                && p1.DeckZone.Any(c => c.Card.Id == Yeti) && p1.DeckZone.Any(c => c.Card.Id == HolyLight),
                "non-Librams stay in the deck when the only Libram is " + libram);
        }
    }

    private static void ResearcherNoLibramAndEmptyDeck()
    {
        // No Libram in the deck: Battlecry draws nothing and Spellburst stays live until a spell is cast.
        var none = NewGame(seed: 65);
        var p1 = none.Player1;
        ClearHand(p1);
        ClearHand(none.Player2);
        SetDeck(p1, Yeti, Croc, HolyLight);
        var researcher = (Minion)PlayToHand(p1, Researcher);
        GiveMana(p1, 10);
        Play(none, researcher);
        Check(p1.HandZone.IsEmpty && p1.DeckZone.Count == 3 && p1.Hero.Health == 30
            && researcher[GameTag.SPELLBURST] == 1,
            "with no Libram in the deck Battlecry draws nothing, takes no fatigue and leaves Spellburst live");
        GiveMana(p1, 10);
        Play(none, PlayToHand(p1, BlessingOfMight), researcher);
        Check(p1.HandZone.IsEmpty && p1.DeckZone.Count == 3 && p1.Hero.Health == 30
            && researcher[GameTag.SPELLBURST] == 0,
            "with still no Libram the Spellburst is spent without a draw or fatigue");
        GiveMana(p1, 10);
        Play(none, PlayToHand(p1, HandOfProtection), researcher);
        Check(p1.HandZone.IsEmpty && p1.DeckZone.Count == 3, "a later spell after the spent Spellburst still draws nothing");

        // Empty deck: neither the Battlecry nor the Spellburst draws or fatigues.
        var empty = NewGame(seed: 67);
        var e1 = empty.Player1;
        ClearHand(e1);
        ClearHand(empty.Player2);
        SetDeck(e1);
        var emptyResearcher = (Minion)PlayToHand(e1, Researcher);
        GiveMana(e1, 10);
        Play(empty, emptyResearcher);
        Check(e1.DeckZone.Count == 0 && e1.HandZone.IsEmpty && e1.Hero.Health == 30
            && emptyResearcher[GameTag.SPELLBURST] == 1,
            "with an empty deck Battlecry draws nothing and takes no fatigue");
        GiveMana(e1, 10);
        Play(empty, PlayToHand(e1, BlessingOfMight), emptyResearcher);
        Check(e1.DeckZone.Count == 0 && e1.HandZone.IsEmpty && e1.Hero.Health == 30
            && emptyResearcher[GameTag.SPELLBURST] == 0,
            "with an empty deck Spellburst draws nothing and takes no fatigue");
    }

    private static void ResearcherScope()
    {
        // Opponent's spell does not fire or spend our Spellburst.
        var opp = NewGame(seed: 69);
        var p1 = opp.Player1;
        var p2 = opp.Player2;
        ClearHand(p1);
        ClearHand(p2);
        SetDeck(p1, Clarity, Yeti);
        SetDeck(p2, Yeti, Croc);
        var researcher = Summon(p1, Researcher);
        Check(researcher[GameTag.SPELLBURST] == 1, "fixture: GDB_728 summoned with live Spellburst");
        EndTurn(opp);
        GiveMana(p2, 10);
        Play(opp, PlayToHand(p2, ArcaneIntellect));
        Check(researcher[GameTag.SPELLBURST] == 1 && p1.HandZone.IsEmpty && p1.DeckZone.Count == 2
            && p1.Hero.Health == 30,
            "an opponent's spell neither fires nor spends GDB_728's Spellburst");
        EndTurn(opp);
        GiveMana(p1, 10);
        Play(opp, PlayToHand(p1, BlessingOfMight), researcher);
        Check(researcher[GameTag.SPELLBURST] == 0 && p1.HandZone.Count == 2
            && p1.HandZone.Any(c => c.Card.Id == Clarity) && p1.HandZone.Any(c => c.Card.Id == Yeti)
            && p1.DeckZone.Count == 0,
            "the owner's own spell fires the still-live Spellburst and draws the Libram");

        // A spell that kills GDB_728 removes the listener before it can fire.
        var killed = NewGame(seed: 71);
        var k1 = killed.Player1;
        ClearHand(k1);
        ClearHand(killed.Player2);
        SetDeck(k1, Clarity, Yeti);
        var victim = Summon(k1, Researcher);
        GiveMana(k1, 10);
        Play(killed, PlayToHand(k1, Fireball), victim);
        Check(victim.Zone == k1.GraveyardZone, "Fireball kills the 2/2 GDB_728");
        Check(k1.HandZone.IsEmpty && k1.DeckZone.Count == 2 && LibramsIn(k1.DeckZone) == 1,
            "a GDB_728 killed by the spell does not draw on its own death");

        // Silence clears the keyword and its listener.
        var silenced = NewGame(seed: 73);
        var s1 = silenced.Player1;
        ClearHand(s1);
        ClearHand(silenced.Player2);
        SetDeck(s1, Clarity, Yeti);
        var muted = Summon(s1, Researcher);
        muted.Silence();
        Check(muted.IsSilenced && muted[GameTag.SPELLBURST] == 0, "Silence clears GDB_728's Spellburst keyword");
        GiveMana(s1, 10);
        Play(silenced, PlayToHand(s1, BlessingOfMight), muted);
        Check(muted.AttackDamage == 5 && s1.HandZone.IsEmpty && s1.DeckZone.Count == 2,
            "a silenced GDB_728 never draws from Spellburst");
    }

    private static void ResearcherTwoCopies()
    {
        // Two live copies and two Librams: each fires once on the same spell, drawing one Libram each.
        var two = NewGame(seed: 75);
        var p1 = two.Player1;
        ClearHand(p1);
        ClearHand(two.Player2);
        SetDeck(p1, Clarity, Divinity, Yeti, Croc);
        var first = Summon(p1, Researcher);
        var second = Summon(p1, Researcher);
        GiveMana(p1, 10);
        Play(two, PlayToHand(p1, BlessingOfMight), first);
        Check(first[GameTag.SPELLBURST] == 0 && second[GameTag.SPELLBURST] == 0,
            "both GDB_728 copies spend their Spellburst on the same friendly spell");
        Check(p1.HandZone.Count == 2 && LibramsIn(p1.HandZone) == 2 && p1.DeckZone.Count == 2
            && p1.DeckZone.All(c => c.Card[LibramTag] == 0),
            "two GDB_728 copies draw two Librams and leave the non-Librams in the deck");

        // Two copies but only one Libram left: only one draw is possible; both copies spend Spellburst.
        var one = NewGame(seed: 77);
        var q1 = one.Player1;
        ClearHand(q1);
        ClearHand(one.Player2);
        SetDeck(q1, LibramOfWisdom, Yeti);
        var a = Summon(q1, Researcher);
        var b = Summon(q1, Researcher);
        GiveMana(q1, 10);
        Play(one, PlayToHand(q1, BlessingOfMight), a);
        Check(a[GameTag.SPELLBURST] == 0 && b[GameTag.SPELLBURST] == 0,
            "with one Libram both GDB_728 copies still spend Spellburst");
        Check(q1.HandZone.Count == 1 && q1.HandZone[0].Card.Id == LibramOfWisdom
            && q1.DeckZone.Count == 1 && q1.DeckZone[0].Card.Id == Yeti && q1.Hero.Health == 30,
            "only one Libram can be drawn; the second copy draws nothing and deals no fatigue");
    }

    private static void ResearcherBurn()
    {
        // Battlecry overdraw: GDB_728 is played while the hand already holds ten cards; the Libram is burned.
        var battlecry = NewGame(seed: 79);
        var b1 = battlecry.Player1;
        ClearHand(b1);
        ClearHand(battlecry.Player2);
        SetDeck(b1, LibramOfWisdom, Clarity, Yeti);
        for (int i = 0; i < 10; i++) PlayToHand(b1, Kobold);
        var forced = (Minion)Entity.FromCard(b1, Cards.FromId(Researcher), zone: b1.SetasideZone);
        GiveMana(b1, 10);
        Check(Generic.PlayCard(b1, forced, null, -1, 0, skipPrePhase: true), "forced GDB_728 play accepted");
        Check(forced.Zone == b1.BoardZone && b1.UsedMana == 2 && forced[GameTag.SPELLBURST] == 1,
            "GDB_728 enters for 2 Mana with Spellburst still live");
        Check(b1.HandZone.Count == 10 && b1.HandZone.All(c => c.Card.Id == Kobold),
            "full hand is unchanged by the burned Battlecry draw");
        Check(b1.GraveyardZone.Count == 1 && b1.GraveyardZone[0].Card[LibramTag] == 1
            && b1.DeckZone.Count == 2 && LibramsIn(b1.DeckZone) == 1 && b1.DeckZone.Any(c => c.Card.Id == Yeti),
            "Battlecry draws one Libram from the deck and burns it to the graveyard");
        Check(b1.Hero.Health == 30, "burning the drawn Libram is not fatigue damage");

        // Free one slot and cast a spell: the Spellburst draws the second Libram into the freed hand slot.
        IPlayable removed = b1.HandZone[0];
        b1.SetasideZone.Add(b1.HandZone.Remove(removed));
        var might = PlayToHand(b1, BlessingOfMight);
        GiveMana(b1, 10);
        Play(battlecry, might, forced);
        Check(forced[GameTag.SPELLBURST] == 0 && b1.HandZone.Count == 10 && LibramsIn(b1.HandZone) == 1,
            "Spellburst draws the remaining Libram into the freed hand slot");
        Check(LibramsIn(b1.GraveyardZone) == 1 && LibramsIn(b1.HandZone) == 1
            && b1.GraveyardZone.Any(c => c.Card.Id == BlessingOfMight)
            && b1.DeckZone.Count == 1 && b1.DeckZone[0].Card.Id == Yeti,
            "only the first Libram was burned; the second reached the hand");

        // Spellburst overdraw: the hand stays full through the spell's resolution, so its Libram draw burns.
        var burst = NewGame(seed: 81);
        var s1 = burst.Player1;
        ClearHand(s1);
        ClearHand(burst.Player2);
        SetDeck(s1, Clarity, Yeti);
        var listener = Summon(s1, Researcher);
        for (int i = 0; i < 10; i++) PlayToHand(s1, Kobold);
        var cast = Entity.FromCard(s1, Cards.FromId(BlessingOfMight), zone: s1.SetasideZone);
        GiveMana(s1, 10);
        Check(Generic.PlayCard(s1, cast, listener, -1, 0, skipPrePhase: true), "forced spell play accepted");
        Check(listener.AttackDamage == 5 && listener[GameTag.SPELLBURST] == 0,
            "the forced spell resolves on GDB_728 and spends its Spellburst");
        Check(s1.HandZone.Count == 10 && s1.HandZone.All(c => c.Card.Id == Kobold),
            "full hand is unchanged by the burned Spellburst draw");
        Check(LibramsIn(s1.GraveyardZone) == 1 && s1.GraveyardZone.Any(c => c.Card.Id == Clarity)
            && s1.GraveyardZone.Any(c => c.Card.Id == BlessingOfMight)
            && s1.DeckZone.Count == 1 && s1.DeckZone[0].Card.Id == Yeti,
            "Spellburst draws the Libram and burns it to the graveyard; the non-Libram stays in the deck");
        Check(s1.Hero.Health == 30, "burning the Spellburst Libram is not fatigue damage");
        s1.SetasideZone.Add(s1.HandZone.Remove(s1.HandZone[0]));
        var after = PlayToHand(s1, HandOfProtection);
        GiveMana(s1, 10);
        Play(burst, after, listener);
        Check(listener.HasDivineShield && listener[GameTag.SPELLBURST] == 0 && s1.DeckZone.Count == 1,
            "the spent Spellburst never burns or draws another card");
    }

    private static void ResearcherCloneAndSnapshot()
    {
        var game = NewGame(seed: 83);
        var p1 = game.Player1;
        var p2 = game.Player2;
        ClearHand(p1);
        ClearHand(p2);
        SetDeck(p1, Clarity, Divinity, Yeti, Croc);
        var researcher = (Minion)PlayToHand(p1, Researcher);
        GiveMana(p1, 10);
        Play(game, researcher);
        Check(researcher[GameTag.SPELLBURST] == 1 && p1.HandZone.Count == 1 && LibramsIn(p1.HandZone) == 1,
            "fixture: Battlecry drew one Libram, Spellburst fresh");
        string battlecryCard = p1.HandZone[0].Card.Id;

        // Fresh snapshot restores a live Spellburst and the remaining Librams.
        var restored = Game.LoadSnapshot(game.SaveSnapshot());
        var restoredResearcher = restored.Player1.BoardZone.Single(m => m.Card.Id == Researcher);
        Check(restoredResearcher[GameTag.SPELLBURST] == 1 && LibramsIn(restored.Player1.HandZone) == 1
            && LibramsIn(restored.Player1.DeckZone) == 1 && restored.Player1.DeckZone.Count == 3,
            "snapshot restores fresh GDB_728 Spellburst and the remaining deck/hand Librams");
        GiveMana(restored.Player1, 10);
        Play(restored, PlayToHand(restored.Player1, BlessingOfMight), restoredResearcher);
        Check(restoredResearcher[GameTag.SPELLBURST] == 0 && restored.Player1.HandZone.Count == 2
            && LibramsIn(restored.Player1.HandZone) == 2 && restored.Player1.DeckZone.Count == 2,
            "the restored GDB_728 fires Spellburst and draws the remaining Libram");
        Check(researcher[GameTag.SPELLBURST] == 1 && p1.HandZone.Count == 1 && LibramsIn(p1.HandZone) == 1
            && p1.DeckZone.Count == 3,
            "original game's GDB_728 is still fresh after the restored game fired");

        // Fresh clone behaves independently too.
        var clone = game.CloneExact();
        var cloneResearcher = clone.Player1.BoardZone.Single(m => m.Card.Id == Researcher);
        Check(cloneResearcher[GameTag.SPELLBURST] == 1 && LibramsIn(clone.Player1.HandZone) == 1
            && LibramsIn(clone.Player1.DeckZone) == 1,
            "CloneExact copies fresh GDB_728 Spellburst and the Libram pool");
        GiveMana(clone.Player1, 10);
        Play(clone, PlayToHand(clone.Player1, BlessingOfMight), cloneResearcher);
        Check(cloneResearcher[GameTag.SPELLBURST] == 0 && LibramsIn(clone.Player1.HandZone) == 2
            && clone.Player1.DeckZone.Count == 2,
            "the clone's GDB_728 fires and draws the remaining Libram");
        Check(researcher[GameTag.SPELLBURST] == 1 && p1.HandZone.Count == 1 && p1.DeckZone.Count == 3,
            "original stays fresh after the clone fired");

        // Spent state round-trips: after the original fires, snapshot and clone stay spent.
        GiveMana(p1, 10);
        Play(game, PlayToHand(p1, BlessingOfMight), researcher);
        Check(researcher[GameTag.SPELLBURST] == 0 && LibramsIn(p1.HandZone) == 2 && p1.DeckZone.Count == 2,
            "original GDB_728 fires and draws the second Libram");
        var spentSnapshot = Game.LoadSnapshot(game.SaveSnapshot());
        var spentClone = game.CloneExact();
        foreach (Game copy in new[] { spentSnapshot, spentClone })
        {
            var spent = copy.Player1.BoardZone.Single(m => m.Card.Id == Researcher);
            int held = copy.Player1.HandZone.Count;
            int deck = copy.Player1.DeckZone.Count;
            Check(spent[GameTag.SPELLBURST] == 0, "spent GDB_728 stays spent after clone/snapshot");
            GiveMana(copy.Player1, 10);
            Play(copy, PlayToHand(copy.Player1, HandOfProtection), spent);
            Check(spent[GameTag.SPELLBURST] == 0 && copy.Player1.HandZone.Count == held && copy.Player1.DeckZone.Count == deck,
                "a spent GDB_728 in a clone/snapshot never draws again");
        }
    }

    // ------------------------------------------------------------------ GDB_137 明澈圣契

    private static void CheckClarityBuff(Minion minion, int attackDelta, int healthDelta, string what)
    {
        int buffs = minion.AppliedEnchantments?.Count(e => e.Card.Id == ClarityBuff) ?? 0;
        Check(buffs == 1, what + ": one GDB_137e1 Clarity enchantment, got " + buffs);
        Check(minion.AttackDamage == minion.Card.ATK + attackDelta && minion.Health == minion.Card.Health + healthDelta,
            what + ": expected " + (minion.Card.ATK + attackDelta) + "/" + (minion.Card.Health + healthDelta)
            + " on " + minion.Card.Id + ", got " + minion.AttackDamage + "/" + minion.Health);
    }

    private static void CheckNoClarityBuff(Minion minion, string what)
    {
        int buffs = minion.AppliedEnchantments?.Count(e => e.Card.Id == ClarityBuff) ?? 0;
        Check(buffs == 0, what + ": no GDB_137e1 enchantment expected, got " + buffs);
        Check(minion.AttackDamage == minion.Card.ATK && minion.Health == minion.Card.Health,
            what + ": expected printed " + minion.Card.ATK + "/" + minion.Card.Health + " on " + minion.Card.Id
            + ", got " + minion.AttackDamage + "/" + minion.Health);
    }

    private static void ClarityNonZeroCast()
    {
        var game = NewGame(seed: 91);
        var p1 = game.Player1;
        ClearHand(p1);
        ClearHand(game.Player2);
        SetDeck(p1, Yeti, HolyLight, Croc, Consecration, Wisp, Kobold);
        var heldYeti = (Minion)PlayToHand(p1, Yeti);
        var spell = PlayToHand(p1, Clarity);
        Check(spell.Cost == 3, "fixture: GDB_137 costs its printed 3 with no Libram discount");
        GiveMana(p1, 10);
        Play(game, spell);
        Check(p1.UsedMana == 3, "GDB_137 at cost 3 charges 3 Mana");
        Check(spell.Zone == p1.GraveyardZone && p1.GraveyardZone.Count == 1,
            "a non-zero-cost GDB_137 retires to the graveyard");
        Check(p1.HandZone.Count == 3 && p1.HandZone.OfType<Minion>().Count() == 3,
            "GDB_137 draws exactly two minion cards; the held Yeti stays");
        var drawn = p1.HandZone.OfType<Minion>().Where(m => m != heldYeti).ToArray();
        Check(drawn.Length == 2 && drawn.All(m => m.Zone == p1.HandZone && m.Card.Type == CardType.MINION),
            "both drawn cards are minions in the hand");
        Check(drawn.All(m => m.Card.Id == Yeti || m.Card.Id == Croc || m.Card.Id == Wisp || m.Card.Id == Kobold),
            "only minion identities were drawn from the deck");
        Check(p1.DeckZone.Count == 4 && p1.DeckZone.Count(c => c.Card.Type == CardType.MINION) == 2
            && p1.DeckZone.Any(c => c.Card.Id == HolyLight) && p1.DeckZone.Any(c => c.Card.Id == Consecration),
            "non-minion spells stay in the deck and two of the four minions remain");
        Check(p1.DeckZone.Where(c => c.Card.Type == CardType.MINION).All(m => m.Card[LibramTag] == 0),
            "no non-minion card was removed from the deck");
        foreach (Minion minion in drawn)
            CheckNoClarityBuff(minion, "cost-3 GDB_137 drawn minion");
        CheckNoClarityBuff(heldYeti, "held Yeti next to a cost-3 GDB_137");
        foreach (Minion left in p1.DeckZone.OfType<Minion>())
            Check(left.AttackDamage == left.Card.ATK && left.Health == left.Card.Health,
                "undrawn minion in deck stays at printed stats");

        // At cost 2 (one Libram discount) the card is still not free: it draws two minions and does not buff them.
        var discounted = NewGame(seed: 93);
        var d1 = discounted.Player1;
        ClearHand(d1);
        ClearHand(discounted.Player2);
        SetDeck(d1, Yeti, Croc, Wisp, HolyLight);
        d1[BtPaladinCards.LibramDiscount] = 1;
        discounted.AuraUpdate();
        var dSpell = PlayToHand(d1, Clarity);
        Check(dSpell.Cost == 2, "fixture: one Libram discount makes GDB_137 cost 2");
        GiveMana(d1, 10);
        Play(discounted, dSpell);
        Check(d1.UsedMana == 2, "GDB_137 at cost 2 charges 2 Mana");
        Check(d1.HandZone.Count == 2 && d1.HandZone.All(c => c.Card.Type == CardType.MINION),
            "cost-2 GDB_137 draws two minions");
        foreach (Minion minion in d1.HandZone.OfType<Minion>())
            CheckNoClarityBuff(minion, "cost-2 GDB_137 drawn minion");
    }

    private static void ClarityZeroCostBuffs()
    {
        var game = NewGame(seed: 95);
        var p1 = game.Player1;
        ClearHand(p1);
        ClearHand(game.Player2);
        SetDeck(p1, Yeti, HolyLight, Croc, Wisp, Consecration);
        var heldYeti = (Minion)PlayToHand(p1, Yeti);
        var spell = PlayToHand(p1, Clarity);
        p1[BtPaladinCards.LibramDiscount] = 3;
        game.AuraUpdate();
        Check(spell.Cost == 0 && heldYeti.Cost == 4, "fixture: three Libram discounts make GDB_137 cost 0 and leave Yeti at 4");
        GiveMana(p1, 10);
        Play(game, spell);
        Check(p1.UsedMana == 0, "zero-cost GDB_137 charges no Mana");
        Check(spell.Zone == p1.GraveyardZone, "GDB_137 retires to the graveyard after resolving");
        var drawn = p1.HandZone.OfType<Minion>().Where(m => m != heldYeti).ToArray();
        Check(drawn.Length == 2 && p1.HandZone.Count == 3, "zero-cost GDB_137 draws two minion cards");
        foreach (Minion minion in drawn)
            CheckClarityBuff(minion, 2, 1, "zero-cost GDB_137 drawn " + minion.Card.Id);
        CheckNoClarityBuff(heldYeti, "unrelated held Yeti");
        Check(p1.DeckZone.Count == 3 && p1.DeckZone.Count(c => c.Card.Type == CardType.MINION) == 1
            && p1.DeckZone.Any(c => c.Card.Id == HolyLight) && p1.DeckZone.Any(c => c.Card.Id == Consecration),
            "the undrawn minion and both spells remain in the deck");
        foreach (Minion left in p1.DeckZone.OfType<Minion>())
            CheckNoClarityBuff(left, "undrawn deck minion");
        Check(p1.GraveyardZone.OfType<Minion>().Count() == 0, "no minion was burned or destroyed by the draw");

        // The +2/+1 hand buff persists onto the board and is removed by Silence.
        Minion played = drawn[0];
        int baseAtk = played.Card.ATK;
        int baseHealth = played.Card.Health;
        string playedId = played.Card.Id;
        GiveMana(p1, 10);
        Play(game, played);
        Check(played.Zone == p1.BoardZone && played.Card.Id == playedId,
            "a buffed drawn minion can be played from the hand");
        Check(played.AttackDamage == baseAtk + 2 && played.Health == baseHealth + 1,
            "the +2/+1 hand buff persists on the board (" + played.AttackDamage + "/" + played.Health + ")");
        Check(played.AppliedEnchantments?.Count(e => e.Card.Id == ClarityBuff) == 1,
            "the board minion keeps its GDB_137e1 enchantment");
        played.Silence();
        Check(played.AttackDamage == baseAtk && played.Health == baseHealth
            && (played.AppliedEnchantments?.Count(e => e.Card.Id == ClarityBuff) ?? 0) == 0,
            "Silence removes the Clarity buff and restores printed stats");
        Minion stillHeld = drawn[1];
        CheckClarityBuff(stillHeld, 2, 1, "other drawn minion stays buffed in hand");
        CheckNoClarityBuff(heldYeti, "unrelated held Yeti after playing one drawn minion");
    }

    private static void ClarityReductionSources()
    {
        // Real Libram discount sources: Aldor Attendant (1) + Aldor Truthseeker (2) make GDB_137 cost 0.
        var real = NewGame(seed: 97);
        var p1 = real.Player1;
        ClearHand(p1);
        ClearHand(real.Player2);
        SetDeck(p1, Yeti, Croc, Wisp, HolyLight);
        var spell = PlayToHand(p1, Clarity);
        GiveMana(p1, 10);
        Play(real, PlayToHand(p1, AldorAttendant));
        Play(real, PlayToHand(p1, AldorTruthseeker));
        Check(p1[BtPaladinCards.LibramDiscount] == 3 && spell.Cost == 0,
            "BT_020 + BT_026 make GDB_137 cost 0");
        int used = p1.UsedMana;
        Check(used == 6, "fixture: the two Aldor minions cost 6 Mana");
        Play(real, spell);
        Check(p1.UsedMana == used, "the zero-cost GDB_137 charges no additional Mana");
        Check(p1.HandZone.Count == 2 && p1.HandZone.All(c => c.Card.Type == CardType.MINION),
            "the real Libram discounts draw two minions");
        foreach (Minion minion in p1.HandZone.OfType<Minion>())
            CheckClarityBuff(minion, 2, 1, "BT_020+BT_026 zero-cost drawn " + minion.Card.Id);

        // Any other cost reduction to 0 also satisfies "If this costs (0)".
        var other = NewGame(seed: 99);
        var o1 = other.Player1;
        ClearHand(o1);
        ClearHand(other.Player2);
        SetDeck(o1, Yeti, Croc, Wisp, HolyLight);
        var otherSpell = PlayToHand(o1, Clarity);
        CostRules.AddModifier((Playable)otherSpell, EffectOperator.SUB, 3);
        other.AuraUpdate();
        Check(o1[BtPaladinCards.LibramDiscount] == 0 && otherSpell.Cost == 0,
            "a non-Libram -3 modifier also makes GDB_137 cost 0");
        GiveMana(o1, 10);
        Play(other, otherSpell);
        Check(o1.UsedMana == 0 && o1.HandZone.Count == 2, "the non-Libram zero-cost GDB_137 charges 0 and draws two minions");
        foreach (Minion minion in o1.HandZone.OfType<Minion>())
            CheckClarityBuff(minion, 2, 1, "non-Libram zero-cost drawn " + minion.Card.Id);

        // A reduction to 1 is still not zero: no buff.
        var partial = NewGame(seed: 101);
        var q1 = partial.Player1;
        ClearHand(q1);
        ClearHand(partial.Player2);
        SetDeck(q1, Yeti, Croc, Wisp, HolyLight);
        var partialSpell = PlayToHand(q1, Clarity);
        CostRules.AddModifier((Playable)partialSpell, EffectOperator.SUB, 2);
        partial.AuraUpdate();
        Check(partialSpell.Cost == 1, "fixture: -2 modifier makes GDB_137 cost 1");
        GiveMana(q1, 10);
        Play(partial, partialSpell);
        Check(q1.UsedMana == 1 && q1.HandZone.Count == 2, "cost-1 GDB_137 charges 1 and draws two minions");
        foreach (Minion minion in q1.HandZone.OfType<Minion>())
            CheckNoClarityBuff(minion, "cost-1 GDB_137 drawn minion");
    }

    private static void ClarityFewerMinions()
    {
        // One minion in the deck: draw that one, buff it, leave the spells, take no fatigue.
        var one = NewGame(seed: 103);
        var p1 = one.Player1;
        ClearHand(p1);
        ClearHand(one.Player2);
        SetDeck(p1, Yeti, HolyLight, Consecration);
        p1[BtPaladinCards.LibramDiscount] = 3;
        one.AuraUpdate();
        var spell = PlayToHand(p1, Clarity);
        GiveMana(p1, 10);
        Play(one, spell);
        Check(p1.UsedMana == 0 && p1.HandZone.Count == 1 && p1.HandZone[0].Card.Id == Yeti,
            "with one minion in the deck GDB_137 draws exactly that Yeti");
        CheckClarityBuff((Minion)p1.HandZone[0], 2, 1, "single drawn minion");
        Check(p1.DeckZone.Count == 2 && p1.DeckZone.All(c => c.Card.Type == CardType.SPELL)
            && p1.Hero.Health == 30 && p1.GraveyardZone.Count == 1,
            "the two spells stay in the deck, there is no fatigue and only GDB_137 is in the graveyard");

        // No minions at all: no draw, no fatigue, no buff.
        var none = NewGame(seed: 105);
        var n1 = none.Player1;
        ClearHand(n1);
        ClearHand(none.Player2);
        SetDeck(n1, HolyLight, Consecration);
        n1[BtPaladinCards.LibramDiscount] = 3;
        none.AuraUpdate();
        var noneSpell = PlayToHand(n1, Clarity);
        GiveMana(n1, 10);
        Play(none, noneSpell);
        Check(n1.UsedMana == 0 && n1.HandZone.IsEmpty && n1.DeckZone.Count == 2
            && n1.Hero.Health == 30 && n1.GraveyardZone.Count == 1,
            "with only spells in the deck GDB_137 draws nothing, takes no fatigue and buffs nothing");

        // Empty deck: still no fatigue.
        var empty = NewGame(seed: 107);
        var e1 = empty.Player1;
        ClearHand(e1);
        ClearHand(empty.Player2);
        SetDeck(e1);
        e1[BtPaladinCards.LibramDiscount] = 3;
        empty.AuraUpdate();
        var emptySpell = PlayToHand(e1, Clarity);
        GiveMana(e1, 10);
        Play(empty, emptySpell);
        Check(e1.UsedMana == 0 && e1.HandZone.IsEmpty && e1.DeckZone.Count == 0
            && e1.Hero.Health == 30 && e1.GraveyardZone.Count == 1,
            "with an empty deck GDB_137 draws nothing and takes no fatigue");
    }

    private static void ClarityBurn()
    {
        // Full hand: the two selected minions are drawn and burned without receiving the buff.
        var full = NewGame(seed: 109);
        var p1 = full.Player1;
        ClearHand(p1);
        ClearHand(full.Player2);
        SetDeck(p1, Yeti, Croc, HolyLight);
        p1[BtPaladinCards.LibramDiscount] = 3;
        full.AuraUpdate();
        for (int i = 0; i < 10; i++) PlayToHand(p1, Kobold);
        var staged = (Spell)Entity.FromCard(p1, Cards.FromId(Clarity), zone: p1.SetasideZone);
        // Staged outside the hand for a forced full-hand cast (the hand stays at ten cards while GDB_137 resolves);
        // its hand-only Libram aura is not active in SETASIDE, so give this staged copy the zero cost the test needs.
        staged.Cost = 0;
        Check(staged.Cost == 0, "fixture: staged GDB_137 costs 0");
        GiveMana(p1, 10);
        Check(Generic.PlayCard(p1, staged, null, -1, 0, skipPrePhase: true), "forced GDB_137 play accepted");
        Check(p1.UsedMana == 0 && staged.Zone == p1.GraveyardZone, "zero-cost GDB_137 resolves and retires");
        Check(p1.HandZone.Count == 10 && p1.HandZone.All(c => c.Card.Id == Kobold),
            "full hand stays ten Kobolds; neither drawn minion entered the hand");
        Check(p1.DeckZone.Count == 1 && p1.DeckZone[0].Card.Id == HolyLight,
            "both minions left the deck; the spell stayed");
        var burned = p1.GraveyardZone.OfType<Minion>().ToArray();
        Check(burned.Length == 2 && burned.Any(m => m.Card.Id == Yeti) && burned.Any(m => m.Card.Id == Croc),
            "both drawn minions were burned to the graveyard");
        foreach (Minion minion in burned)
            CheckNoClarityBuff(minion, "burned " + minion.Card.Id);
        Check(p1.Hero.Health == 30, "burning drawn minions is not fatigue damage");

        // Partial hand: the first drawn minion enters the hand and is buffed; the second is burned and is not.
        var partial = NewGame(seed: 111);
        var q1 = partial.Player1;
        ClearHand(q1);
        ClearHand(partial.Player2);
        SetDeck(q1, Yeti, Croc, HolyLight);
        q1[BtPaladinCards.LibramDiscount] = 3;
        partial.AuraUpdate();
        for (int i = 0; i < 9; i++) PlayToHand(q1, Kobold);
        var spell = PlayToHand(q1, Clarity);
        Check(q1.HandZone.Count == 10 && spell.Cost == 0, "fixture: nine Kobolds plus zero-cost GDB_137 fill the hand");
        GiveMana(q1, 10);
        Play(partial, spell);
        Check(q1.UsedMana == 0 && spell.Zone == q1.GraveyardZone, "zero-cost GDB_137 resolves");
        Check(q1.HandZone.Count == 10, "one drawn minion enters the freed slot; the second overdraws");
        Minion kept = q1.HandZone.OfType<Minion>().Single(m => m.Card.Id != Kobold);
        Check(kept.Card.Id == Yeti || kept.Card.Id == Croc, "the in-hand minion is one of the two drawn minions");
        CheckClarityBuff(kept, 2, 1, "in-hand drawn " + kept.Card.Id);
        Minion burnedMinion = q1.GraveyardZone.OfType<Minion>().Single();
        Check(burnedMinion.Card.Id != kept.Card.Id && (burnedMinion.Card.Id == Yeti || burnedMinion.Card.Id == Croc),
            "the other drawn minion is the burned one");
        CheckNoClarityBuff(burnedMinion, "partially burned " + burnedMinion.Card.Id);
        Check(q1.DeckZone.Count == 1 && q1.DeckZone[0].Card.Id == HolyLight,
            "the non-minion spell stays in the deck");
        Check(q1.Hero.Health == 30, "partial overdraw is not fatigue damage");
    }

    private static void ClarityCloneAndSnapshot()
    {
        var game = NewGame(seed: 113);
        var p1 = game.Player1;
        var p2 = game.Player2;
        ClearHand(p1);
        ClearHand(p2);
        SetDeck(p1, Yeti, Croc, Wisp, HolyLight);
        var heldYeti = (Minion)PlayToHand(p1, Yeti);
        var clarity = PlayToHand(p1, Clarity);
        p1[BtPaladinCards.LibramDiscount] = 3;
        game.AuraUpdate();
        Check(clarity.Cost == 0 && heldYeti.Cost == 4, "fixture: zero-cost GDB_137 and an unrelated held Yeti");

        byte[] snapshot = game.SaveSnapshot();
        var restored = Game.LoadSnapshot(snapshot);
        var r1 = restored.Player1;
        Check(r1[BtPaladinCards.LibramDiscount] == 3 && InHand(r1, Clarity).Cost == 0
            && InHand(r1, Yeti).Cost == 4 && r1.DeckZone.Count == 4,
            "snapshot restores the Libram discount and zero-cost GDB_137 before the cast");
        int restoredHeldId = InHand(r1, Yeti).Id;
        GiveMana(r1, 10);
        Play(restored, InHand(r1, Clarity));
        Check(r1.UsedMana == 0 && r1.HandZone.Count == 3, "the restored GDB_137 draws two minions for free");
        Minion rHeld = (Minion)restored.IdEntityDic[restoredHeldId];
        CheckNoClarityBuff(rHeld, "restored held Yeti");
        foreach (Minion minion in r1.HandZone.OfType<Minion>().Where(m => m != rHeld))
            CheckClarityBuff(minion, 2, 1, "restored drawn " + minion.Card.Id);
        Check(p1.HandZone.Count == 2 && InHand(p1, Clarity).Cost == 0 && heldYeti.AttackDamage == 4
            && p1.DeckZone.Count == 4,
            "original game is untouched by the restored game's GDB_137");

        var clone = game.CloneExact();
        var c1 = clone.Player1;
        Check(c1[BtPaladinCards.LibramDiscount] == 3 && InHand(c1, Clarity).Cost == 0 && c1.DeckZone.Count == 4,
            "CloneExact copies the Libram discount and zero-cost GDB_137");
        GiveMana(c1, 10);
        Play(clone, InHand(c1, Clarity));
        Check(c1.UsedMana == 0 && c1.HandZone.Count == 3
            && c1.HandZone.OfType<Minion>().Count(m => (m.AppliedEnchantments?.Count(e => e.Card.Id == ClarityBuff) ?? 0) == 1) == 2,
            "the clone's GDB_137 draws two buffed minions");
        Check(p1.HandZone.Count == 2 && InHand(p1, Clarity).Cost == 0 && heldYeti.AttackDamage == 4,
            "original stays untouched after the clone's GDB_137");

        // Cast in the original and verify the buffed hand round-trips through snapshot and clone.
        GiveMana(p1, 10);
        Play(game, clarity);
        Check(p1.HandZone.Count == 3 && heldYeti.AttackDamage == 4 && p1.DeckZone.Count == 2,
            "original GDB_137 resolves on the original game");
        var drawn = p1.HandZone.OfType<Minion>().Where(m => m != heldYeti).ToArray();
        Check(drawn.Length == 2, "two drawn minions in the original hand");
        foreach (Minion minion in drawn) CheckClarityBuff(minion, 2, 1, "original drawn " + minion.Card.Id);

        var afterSnapshot = Game.LoadSnapshot(game.SaveSnapshot());
        var afterClone = game.CloneExact();
        foreach (Game copy in new[] { afterSnapshot, afterClone })
        {
            var owner = copy.Player1;
            Check(owner.HandZone.Count == 3 && owner.DeckZone.Count == 2
                && owner.GraveyardZone.Any(c => c.Card.Id == Clarity),
                "clone/snapshot preserves the post-cast hand, deck and graveyard");
            var copiedHeld = owner.HandZone.OfType<Minion>().Single(m => m.Card.Id == Yeti
                && (m.AppliedEnchantments?.Count(e => e.Card.Id == ClarityBuff) ?? 0) == 0);
            CheckNoClarityBuff(copiedHeld, "copied unrelated held Yeti");
            var copiedDrawn = owner.HandZone.OfType<Minion>().Where(m => m != copiedHeld).ToArray();
            Check(copiedDrawn.Length == 2, "two copied buffed minions");
            foreach (Minion minion in copiedDrawn)
                CheckClarityBuff(minion, 2, 1, "copied drawn " + minion.Card.Id);
            Minion played = copiedDrawn[0];
            int baseAtk = played.Card.ATK;
            int baseHealth = played.Card.Health;
            GiveMana(owner, 10);
            Play(copy, played);
            Check(played.Zone == owner.BoardZone && played.AttackDamage == baseAtk + 2 && played.Health == baseHealth + 1,
                "copied buffed minion enters the board with +2/+1");
        }
        // The original drawn minions remain in hand untouched by the copies' plays.
        Check(drawn.All(m => m.Zone == p1.HandZone && m.AppliedEnchantments.Count(e => e.Card.Id == ClarityBuff) == 1),
            "original buffed minions stay in hand with their enchantment");
    }

    // ------------------------------------------------------------------ GDB_138 神性圣契

    private static Enchantment[] DivinityTimers(Controller c) =>
        c.AppliedEnchantments?.Where(e => e.Card.Id == DivinityTimer).ToArray() ?? Array.Empty<Enchantment>();

    private static void CheckDivinityBuff(Minion minion, int attack, int health, string what)
    {
        Check(minion.AttackDamage == attack && minion.Health == health,
            what + ": expected " + attack + "/" + health + ", got " + minion.AttackDamage + "/" + minion.Health);
        int buffs = minion.AppliedEnchantments?.Count(e => e.Card.Id == DivinityBuff) ?? 0;
        Check(buffs == 1, what + ": expected one GDB_138e enchantment, got " + buffs);
    }

    private static void DivinityNonZero()
    {
        var game = NewGame(seed: 121);
        var p1 = game.Player1;
        var p2 = game.Player2;
        ClearHand(p1);
        ClearHand(p2);
        SetDeck(p1, Enumerable.Repeat(Kobold, 10).ToArray());
        SetDeck(p2, Enumerable.Repeat(Croc, 10).ToArray());
        var friendly = Summon(p1, Yeti);
        var enemy = Summon(p2, Croc);
        var divinity = PlayToHand(p1, Divinity);
        Check(divinity.Cost == 4, "fixture: GDB_138 costs its printed 4 with no discount");
        GiveMana(p1, 10);
        var options = p1.Options().Where(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == divinity.Id).ToArray();
        Check(options.Length >= 2 && options.All(t => t.Target is Minion)
            && options.Any(t => t.Target?.Id == friendly.Id) && options.Any(t => t.Target?.Id == enemy.Id),
            "GDB_138 offers both friendly and enemy minions as targets");
        Check(options.All(t => t.Target?.Id != p1.Hero.Id && t.Target?.Id != p2.Hero.Id),
            "GDB_138 never offers a hero target");
        Check(!options.Any(t => t.Target == null), "GDB_138 has no no-target play option");

        Play(game, divinity, friendly);
        Check(p1.UsedMana == 4, "GDB_138 at cost 4 charges 4 Mana");
        Check(friendly.Zone == p1.BoardZone, "the friendly Yeti survives the buff");
        CheckDivinityBuff(friendly, 7, 8, "friendly Yeti after +3/+3");
        Check(enemy.AttackDamage == 2 && enemy.Health == 3
            && (enemy.AppliedEnchantments?.Count(e => e.Card.Id == DivinityBuff) ?? 0) == 0,
            "the other minion is not buffed");
        Check(divinity.Zone == p1.GraveyardZone && DivinityTimers(p1).Length == 0,
            "a cost-4 GDB_138 retires to the graveyard without scheduling a return");
        Check(p1.HandZone.IsEmpty, "no card returns immediately");
        EndTurn(game);
        EndTurn(game);
        Check(divinity.Zone == p1.GraveyardZone && p1.HandZone.All(c => c.Card.Id != Divinity)
            && DivinityTimers(p1).Length == 0,
            "a cost-4 GDB_138 never returns at the end of the turn");
        friendly.Silence();
        Check(friendly.AttackDamage == 4 && friendly.Health == 5
            && (friendly.AppliedEnchantments?.Count(e => e.Card.Id == DivinityBuff) ?? 0) == 0,
            "Silence removes the GDB_138e +3/+3 buff and restores printed stats");

        // Any minion is a legal target, including an enemy minion.
        var onEnemy = NewGame(seed: 123);
        var e1 = onEnemy.Player1;
        var e2 = onEnemy.Player2;
        ClearHand(e1);
        ClearHand(e2);
        SetDeck(e1, Kobold);
        SetDeck(e2, Croc);
        var ally = Summon(e1, Yeti);
        var target = Summon(e2, Croc);
        var enemySpell = PlayToHand(e1, Divinity);
        GiveMana(e1, 10);
        Play(onEnemy, enemySpell, target);
        CheckDivinityBuff(target, 5, 6, "enemy Croc after +3/+3");
        Check(ally.AttackDamage == 4 && ally.Health == 5, "the friendly minion stays unbuffed when the enemy is targeted");
        Check(enemySpell.Zone == e1.GraveyardZone && DivinityTimers(e1).Length == 0,
            "buffing an enemy minion at cost 4 still does not return");
        EndTurn(onEnemy);
        Check(enemySpell.Zone == e1.GraveyardZone && e1.HandZone.All(c => c.Card.Id != Divinity),
            "buffing an enemy minion at cost 4 never returns at end of turn");

        // Discounted but non-zero costs never schedule a return either.
        foreach (int stack in new[] { 1, 2, 3 })
        {
            var discounted = NewGame(seed: 125 + stack);
            var d1 = discounted.Player1;
            ClearHand(d1);
            ClearHand(discounted.Player2);
            SetDeck(d1, Enumerable.Repeat(Kobold, 5).ToArray());
            var yeti = Summon(d1, Yeti);
            d1[BtPaladinCards.LibramDiscount] = stack;
            discounted.AuraUpdate();
            var spell = PlayToHand(d1, Divinity);
            int expectedCost = 4 - stack;
            Check(spell.Cost == expectedCost, "fixture: " + stack + " Libram discounts make GDB_138 cost " + expectedCost);
            GiveMana(d1, 10);
            Play(discounted, spell, yeti);
            Check(d1.UsedMana == expectedCost, "GDB_138 at cost " + expectedCost + " charges that much Mana");
            CheckDivinityBuff(yeti, 7, 8, "stack " + stack + " GDB_138 buff");
            Check(spell.Zone == d1.GraveyardZone && DivinityTimers(d1).Length == 0,
                "cost " + expectedCost + " GDB_138 does not schedule a return");
            EndTurn(discounted);
            Check(spell.Zone == d1.GraveyardZone && d1.HandZone.All(c => c.Card.Id != Divinity)
                && DivinityTimers(d1).Length == 0,
                "cost " + expectedCost + " GDB_138 never returns at end of turn");
        }
    }

    private static void DivinityZeroReturn()
    {
        var game = NewGame(seed: 131);
        var p1 = game.Player1;
        ClearHand(p1);
        ClearHand(game.Player2);
        SetDeck(p1, Enumerable.Repeat(Kobold, 10).ToArray());
        var target = Summon(p1, Yeti);
        var divinity = PlayToHand(p1, Divinity);
        p1[BtPaladinCards.LibramDiscount] = 4;
        game.AuraUpdate();
        Check(divinity.Cost == 0, "fixture: four Libram discounts make GDB_138 cost 0");
        GiveMana(p1, 10);
        Play(game, divinity, target);
        Check(p1.UsedMana == 0, "zero-cost GDB_138 charges no Mana");
        CheckDivinityBuff(target, 7, 8, "zero-cost GDB_138 buff");
        Check(divinity.Zone == p1.GraveyardZone && p1.HandZone.IsEmpty,
            "zero-cost GDB_138 resolves to the graveyard before the end of turn");
        Enchantment[] timers = DivinityTimers(p1);
        Check(timers.Length == 1 && timers[0].Creator == divinity && timers[0].CapturedCard == null
            && timers[0].Target == p1,
            "zero-cost GDB_138 attaches exactly one GDB_138e2 timer owned by the caster and the spell");
        Check(p1.HandZone.IsEmpty, "the card does not return before the turn ends");

        // Own end of turn: the same spell entity returns to hand and the timer is spent.
        EndTurn(game);
        Check(divinity.Zone == p1.HandZone && p1.HandZone.Contains(divinity) && !p1.GraveyardZone.Contains(divinity),
            "at the end of the turn the original GDB_138 entity moves from graveyard to hand");
        Check(DivinityTimers(p1).Length == 0, "the GDB_138e2 timer is removed after returning");
        Check(p1.HandZone.Count(c => c.Card.Id == Divinity) == 1, "exactly one Libram of Divinity is in hand");
        Check(divinity.Cost == 0 && divinity[GameTag.COST] == 0,
            "the returned card still costs 0 because the four Libram discounts still apply");

        // Not recast: later turns never return or duplicate it again.
        EndTurn(game);
        EndTurn(game);
        EndTurn(game);
        EndTurn(game);
        EndTurn(game);
        Check(divinity.Zone == p1.HandZone && p1.HandZone.Count(c => c.Card.Id == Divinity) == 1
            && DivinityTimers(p1).Length == 0 && p1.GraveyardZone.All(c => c.Card.Id != Divinity),
            "without being recast, the returned Libram never returns again or duplicates on later turns");

        // Recasting it at 0 schedules exactly one new end-of-turn return of the same entity.
        GiveMana(p1, 10);
        Play(game, divinity, target);
        Check(p1.UsedMana == 0 && target.AttackDamage == 10 && target.Health == 11,
            "the returned GDB_138 can be cast again at 0 for another +3/+3");
        Check(divinity.Zone == p1.GraveyardZone && DivinityTimers(p1).Length == 1,
            "the second zero-cost cast schedules one new return");
        EndTurn(game);
        Check(divinity.Zone == p1.HandZone && p1.HandZone.Contains(divinity)
            && p1.HandZone.Count(c => c.Card.Id == Divinity) == 1 && DivinityTimers(p1).Length == 0,
            "the recast card returns to hand once with the same entity and no lingering timer");
    }

    private static void DivinityZeroCostNonLibram()
    {
        var game = NewGame(seed: 133);
        var p1 = game.Player1;
        ClearHand(p1);
        ClearHand(game.Player2);
        SetDeck(p1, Enumerable.Repeat(Kobold, 10).ToArray());
        var target = Summon(p1, Yeti);
        var divinity = PlayToHand(p1, Divinity);
        divinity.Cost = 0;
        game.AuraUpdate();
        Check(p1[BtPaladinCards.LibramDiscount] == 0 && divinity.Cost == 0,
            "fixture: a non-Libram cost set to 0 makes GDB_138 free without any Libram discount");
        GiveMana(p1, 10);
        Play(game, divinity, target);
        Check(p1.UsedMana == 0, "the non-Libram zero-cost GDB_138 charges no Mana");
        CheckDivinityBuff(target, 7, 8, "non-Libram zero-cost GDB_138 buff");
        Check(DivinityTimers(p1).Length == 1 && divinity.Zone == p1.GraveyardZone,
            "any zero-cost cast schedules the end-of-turn return");
        EndTurn(game);
        Check(divinity.Zone == p1.HandZone && p1.HandZone.Contains(divinity)
            && DivinityTimers(p1).Length == 0 && p1.HandZone.Count(c => c.Card.Id == Divinity) == 1,
            "the non-Libram zero-cost GDB_138 returns the same entity at end of turn");
        Check(divinity.Cost == 4 && divinity[GameTag.COST] == 4,
            "the returned card has its printed cost 4 back; no stale zero cost lingers");

        // The returned card now costs 4 and no longer qualifies for the return.
        EndTurn(game);
        GiveMana(p1, 10);
        Play(game, divinity, target);
        Check(p1.UsedMana == 4, "the returned GDB_138 is charged its printed 4 Mana on the next cast");
        Check(target.AttackDamage == 10 && target.Health == 11 && divinity.Zone == p1.GraveyardZone
            && DivinityTimers(p1).Length == 0,
            "at cost 4 the second cast buffs +3/+3 but schedules no return");
        EndTurn(game);
        Check(divinity.Zone == p1.GraveyardZone && p1.HandZone.All(c => c.Card.Id != Divinity)
            && DivinityTimers(p1).Length == 0 && p1.GraveyardZone.Contains(divinity),
            "the cost-4 cast stays in the graveyard at end of turn");
    }

    private static void DivinityFullHand()
    {
        var game = NewGame(seed: 135);
        var p1 = game.Player1;
        ClearHand(p1);
        ClearHand(game.Player2);
        SetDeck(p1);
        var target = Summon(p1, Yeti);
        var divinity = PlayToHand(p1, Divinity);
        p1[BtPaladinCards.LibramDiscount] = 4;
        game.AuraUpdate();
        Check(divinity.Cost == 0, "fixture: zero-cost GDB_138");
        GiveMana(p1, 10);
        Play(game, divinity, target);
        Check(target.AttackDamage == 7 && target.Health == 8 && DivinityTimers(p1).Length == 1
            && divinity.Zone == p1.GraveyardZone,
            "zero-cost GDB_138 resolves and schedules one return");
        for (int i = 0; i < 10; i++) PlayToHand(p1, Kobold);
        Check(p1.HandZone.IsFull && p1.HandZone.All(c => c.Card.Id == Kobold),
            "fixture: the hand is full of ten Kobolds when the turn ends");
        EndTurn(game);
        Check(p1.HandZone.Count == 10 && p1.HandZone.All(c => c.Card.Id == Kobold)
            && p1.HandZone.All(c => c.Card.Id != Divinity),
            "with a full hand the return does not enter the hand or replace a card");
        Check(divinity.Zone == p1.GraveyardZone && p1.GraveyardZone.Contains(divinity),
            "with a full hand the Libram stays in the graveyard");
        Check(DivinityTimers(p1).Length == 0, "the timer is spent even when the hand was full");
        EndTurn(game);
        EndTurn(game);
        Check(p1.HandZone.All(c => c.Card.Id != Divinity) && divinity.Zone == p1.GraveyardZone
            && DivinityTimers(p1).Length == 0,
            "the lost return is never retried on later turns");
    }

    private static void DivinityCountered()
    {
        var game = NewGame(seed: 137);
        var p1 = game.Player1;
        var p2 = game.Player2;
        ClearHand(p1);
        ClearHand(p2);
        SetDeck(p1);
        var target = Summon(p1, Yeti);
        var divinity = PlayToHand(p1, Divinity);
        p1[BtPaladinCards.LibramDiscount] = 4;
        game.AuraUpdate();
        Check(divinity.Cost == 0, "fixture: zero-cost GDB_138");
        var secret = (Spell)Entity.FromCard(p2, Cards.FromId(Counterspell));
        p2.SecretZone.Add(secret);
        secret.Power.Trigger.Activate(secret);
        GiveMana(p1, 10);
        Play(game, divinity, target);
        Check(p2.SecretZone.IsEmpty && p2.GraveyardZone.Any(c => c.Card.Id == Counterspell && c[GameTag.REVEALED] == 1),
            "Counterspell is revealed and counters the zero-cost GDB_138");
        Check(target.AttackDamage == 4 && target.Health == 5
            && (target.AppliedEnchantments?.Count(e => e.Card.Id == DivinityBuff) ?? 0) == 0,
            "a countered GDB_138 never gives the +3/+3 buff");
        Check(divinity.Zone == p1.GraveyardZone && DivinityTimers(p1).Length == 0 && p1.UsedMana == 0,
            "a countered GDB_138 pays its 0 Mana, goes to the graveyard and schedules no timer");
        EndTurn(game);
        Check(divinity.Zone == p1.GraveyardZone && p1.HandZone.All(c => c.Card.Id != Divinity)
            && DivinityTimers(p1).Length == 0,
            "a countered zero-cost GDB_138 never returns at end of turn");
    }

    private static void DivinityCloneAndSnapshot()
    {
        var game = NewGame(seed: 139);
        var p1 = game.Player1;
        ClearHand(p1);
        ClearHand(game.Player2);
        SetDeck(p1, Enumerable.Repeat(Kobold, 10).ToArray());
        var target = Summon(p1, Yeti);
        var divinity = PlayToHand(p1, Divinity);
        p1[BtPaladinCards.LibramDiscount] = 4;
        game.AuraUpdate();
        GiveMana(p1, 10);
        Play(game, divinity, target);
        Check(target.AttackDamage == 7 && target.Health == 8 && divinity.Zone == p1.GraveyardZone
            && DivinityTimers(p1).Length == 1,
            "fixture: zero-cost GDB_138 resolved with one pending timer");

        // Snapshot with the timer pending: each game returns its own copy of the spell independently.
        var restored = Game.LoadSnapshot(game.SaveSnapshot());
        var r1 = restored.Player1;
        var rSpell = (Spell)r1.GraveyardZone.Single(c => c.Card.Id == Divinity);
        Enchantment[] rTimers = DivinityTimers(r1);
        Check(rSpell.Id == divinity.Id && rTimers.Length == 1 && rTimers[0].Creator == rSpell
            && rTimers[0].CapturedCard == null,
            "snapshot restores the pending GDB_138e2 timer bound to the graveyard spell");
        Check(r1.HandZone.Count(c => c.Card.Id == Divinity) == 0 && r1.DeckZone.Count == 10,
            "restored game has not returned the spell yet");
        EndTurn(restored);
        Check(rSpell.Zone == r1.HandZone && r1.HandZone.Contains(rSpell) && DivinityTimers(r1).Length == 0,
            "the restored game's end of turn returns the spell and removes its timer");
        Check(divinity.Zone == p1.GraveyardZone && DivinityTimers(p1).Length == 1
            && p1.HandZone.All(c => c.Card.Id != Divinity),
            "the original game is still pending after the restored copy returned");

        // CloneExact with the timer pending behaves the same way and independently.
        var clone = game.CloneExact();
        var c1 = clone.Player1;
        var cSpell = (Spell)c1.GraveyardZone.Single(c => c.Card.Id == Divinity);
        Check(DivinityTimers(c1).Length == 1 && DivinityTimers(c1)[0].Creator == cSpell,
            "CloneExact copies the pending GDB_138e2 timer bound to the clone's spell");
        EndTurn(clone);
        Check(cSpell.Zone == c1.HandZone && c1.HandZone.Contains(cSpell) && DivinityTimers(c1).Length == 0,
            "the clone's end of turn returns the clone spell and removes its timer");
        Check(divinity.Zone == p1.GraveyardZone && DivinityTimers(p1).Length == 1,
            "the original stays pending after the clone returned");

        // Original end of turn returns the original entity.
        EndTurn(game);
        Check(divinity.Zone == p1.HandZone && p1.HandZone.Contains(divinity) && DivinityTimers(p1).Length == 0,
            "the original game's end of turn returns the original GDB_138 entity");

        // After the return the state has no timer; snapshot/clone stay returned and never duplicate on later turns.
        var after = Game.LoadSnapshot(game.SaveSnapshot());
        var afterClone = game.CloneExact();
        foreach (Game copy in new[] { after, afterClone })
        {
            var owner = copy.Player1;
            Check(DivinityTimers(owner).Length == 0 && owner.HandZone.Count(c => c.Card.Id == Divinity) == 1
                && owner.GraveyardZone.All(c => c.Card.Id != Divinity),
                "clone/snapshot after the return has the spell in hand and no timer");
            EndTurn(copy);
            Check(owner.HandZone.Count(c => c.Card.Id == Divinity) == 1 && DivinityTimers(owner).Length == 0
                && owner.GraveyardZone.All(c => c.Card.Id != Divinity),
                "a returned spell in clone/snapshot never returns or duplicates again on later turns");
        }
    }

    // ------------------------------------------------------------------ VAC_507 阳光汲取者莱妮莎

    private static Game NewLynessaGame(int seed, out Controller p1, out Controller p2, out Minion lynessa,
        string[] p1Deck = null)
    {
        var game = NewGame(seed: seed);
        p1 = game.Player1;
        p2 = game.Player2;
        ClearHand(p1);
        ClearHand(p2);
        SetDeck(p1, p1Deck ?? Enumerable.Repeat(Kobold, 10).ToArray());
        SetDeck(p2, Enumerable.Repeat(Croc, 10).ToArray());
        lynessa = (Minion)PlayToHand(p1, Lynessa);
        GiveMana(p1, 10);
        Play(game, lynessa);
        return game;
    }

    private static void LynessaCostThresholds()
    {
        // Playing VAC_507 itself costs 5 and leaves a 2/6 on the board.
        var first = NewLynessaGame(151, out var f1, out var f2, out var firstLynessa);
        Check(f1.UsedMana == 5 && firstLynessa.Zone == f1.BoardZone && firstLynessa.Card.Id == Lynessa
            && firstLynessa.AttackDamage == 2 && firstLynessa.Health == 6 && firstLynessa[GameTag.AURA] == 1,
            "VAC_507 is played for 5 Mana as a 2/6 with her Aura");
        Check(f1.BoardZone.Single() == firstLynessa && f2.BoardZone.IsEmpty, "fixture: only VAC_507 is on the board");

        // 0-cost spell: Moonfire deals 1 twice to the enemy hero.
        GiveMana(f1, 10);
        Play(first, PlayToHand(f1, Moonfire), f2.Hero);
        Check(f2.Hero.Damage == 2 && f1.UsedMana == 0, "a cost-0 spell cast twice: Moonfire deals 2, pays 0 Mana");

        // 1-cost spell: Blessing of Might gives +3 Attack twice.
        GiveMana(f1, 10);
        Play(first, PlayToHand(f1, BlessingOfMight), firstLynessa);
        Check(firstLynessa.AttackDamage == 8 && f1.UsedMana == 1,
            "a cost-1 spell cast twice: Blessing of Might gives +6 Attack for 1 Mana");

        // 2-cost spell: Holy Light restores 6 Health twice (10 damage healed to full).
        f1.Hero.Damage = 10;
        GiveMana(f1, 10);
        Play(first, PlayToHand(f1, HolyLight), f1.Hero);
        Check(f1.Hero.Damage == 0 && f1.UsedMana == 2,
            "a cost-2 spell cast twice: Holy Light restores 12, healing 10 damage, for 2 Mana");

        // 3-cost spell: Arcane Intellect draws 2, not 4.
        SetDeck(f1, Enumerable.Repeat(Kobold, 10).ToArray());
        GiveMana(f1, 10);
        Play(first, PlayToHand(f1, ArcaneIntellect));
        Check(f1.HandZone.Count == 2 && f1.DeckZone.Count == 8 && f1.UsedMana == 3,
            "a cost-3 spell is cast once: Arcane Intellect draws 2 for 3 Mana");

        // 4-cost spell: Consecration deals 2 to the enemy hero, not 4.
        GiveMana(f1, 10);
        Play(first, PlayToHand(f1, Consecration));
        Check(f2.Hero.Damage == 4 && f1.UsedMana == 4,
            "a cost-4 spell is cast once: Consecration deals 2 damage for 4 Mana");

        // Cost reductions are read from the current cost: 3-cost Arcane Intellect reduced to 2 casts twice.
        var reduced = NewLynessaGame(153, out var r1, out _, out _);
        SetDeck(r1, Enumerable.Repeat(Kobold, 10).ToArray());
        var reducedIntellect = PlayToHand(r1, ArcaneIntellect);
        CostRules.AddModifier((Playable)reducedIntellect, EffectOperator.SUB, 1);
        reduced.AuraUpdate();
        Check(reducedIntellect.Cost == 2, "fixture: Arcane Intellect reduced from 3 to 2");
        GiveMana(r1, 10);
        Play(reduced, reducedIntellect);
        Check(r1.HandZone.Count == 4 && r1.DeckZone.Count == 6 && r1.UsedMana == 2,
            "a 3-cost spell reduced to 2 casts twice: Arcane Intellect draws 4 for 2 Mana");

        // Cost increases are read too: 2-cost Holy Light raised to 3 casts once.
        var increased = NewLynessaGame(155, out var i1, out _, out _);
        var raisedLight = PlayToHand(i1, HolyLight);
        CostRules.AddModifier((Playable)raisedLight, EffectOperator.ADD, 1);
        increased.AuraUpdate();
        Check(raisedLight.Cost == 3, "fixture: Holy Light raised from 2 to 3");
        i1.Hero.Damage = 10;
        GiveMana(i1, 10);
        Play(increased, raisedLight, i1.Hero);
        Check(i1.Hero.Damage == 4 && i1.UsedMana == 3,
            "a 2-cost spell raised to 3 casts once: Holy Light heals only 6 for 3 Mana");

        // 4-cost Consecration reduced to 2 casts twice; reduced only to 3 casts once.
        var beam = NewLynessaGame(157, out var k1, out var k2, out _);
        var cheapBeam = PlayToHand(k1, Consecration);
        CostRules.AddModifier((Playable)cheapBeam, EffectOperator.SUB, 2);
        beam.AuraUpdate();
        Check(cheapBeam.Cost == 2, "fixture: Consecration reduced from 4 to 2");
        GiveMana(k1, 10);
        Play(beam, cheapBeam);
        Check(k2.Hero.Damage == 4 && k1.UsedMana == 2,
            "a 4-cost spell reduced to 2 casts twice: Consecration deals 4 damage for 2 Mana");
        var expensiveBeam = PlayToHand(k1, Consecration);
        CostRules.AddModifier((Playable)expensiveBeam, EffectOperator.SUB, 1);
        beam.AuraUpdate();
        Check(expensiveBeam.Cost == 3, "fixture: Consecration reduced from 4 to 3");
        GiveMana(k1, 10);
        Play(beam, expensiveBeam);
        Check(k2.Hero.Damage == 6 && k1.UsedMana == 3,
            "a 4-cost spell reduced only to 3 casts once: Consecration deals 2 more damage for 3 Mana");
    }

    private static void LynessaNonSpellsAndScope()
    {
        // A 2-cost minion's Battlecry is not doubled: GDB_728 draws one Libram, not two.
        var minion = NewLynessaGame(159, out var m1, out _, out _, new[] { Clarity, Divinity, Yeti });
        var researcher = (Minion)PlayToHand(m1, Researcher);
        GiveMana(m1, 10);
        Play(minion, researcher);
        Check(m1.UsedMana == 2 && researcher.Zone == m1.BoardZone && m1.HandZone.Count == 1
            && LibramsIn(m1.HandZone) == 1 && m1.DeckZone.Count == 2 && researcher[GameTag.SPELLBURST] == 1,
            "VAC_507 does not double minion Battlecries: GDB_728 draws exactly one Libram when played");

        // A weapon's Battlecry is not doubled either: GDB_726 adds only one discount.
        var weaponGame = NewLynessaGame(161, out var w1, out _, out _);
        var slicer = (Weapon)PlayToHand(w1, Starslicer);
        GiveMana(w1, 10);
        Play(weaponGame, slicer);
        Check(w1.UsedMana == 3 && w1.Hero.Weapon == slicer && w1[BtPaladinCards.LibramDiscount] == 1,
            "VAC_507 does not double weapon Battlecries: GDB_726 grants one Libram discount");

        // A minion's discount Battlecry is not doubled: BT_020 grants one.
        var aldor = NewLynessaGame(163, out var a1, out _, out _);
        GiveMana(a1, 10);
        Play(aldor, PlayToHand(a1, AldorAttendant));
        Check(a1[BtPaladinCards.LibramDiscount] == 1 && a1.UsedMana == 1,
            "VAC_507 does not double BT_020's Battlecry discount");

        // A Hero Power is not a spell: Paladin's Reinforce summons one Recruit.
        var power = NewLynessaGame(165, out var h1, out _, out var lynessa);
        GiveMana(h1, 10);
        h1.Hero.HeroPower.IsExhausted = false;
        Check(power.Process(HeroPowerTask.Any(h1)), "Paladin hero power accepted");
        Check(h1.UsedMana == 2 && h1.BoardZone.Count == 2 && h1.BoardZone.Count(m => m != lynessa) == 1,
            "VAC_507 does not double the Hero Power: Reinforce summons one 1/1 Recruit for 2 Mana");
        Minion recruit = h1.BoardZone.First(m => m != lynessa);
        Check(recruit.Card.Id == "CS2_101t" && recruit.AttackDamage == 1 && recruit.Health == 1,
            "the single summoned minion is a 1/1 Silver Hand Recruit");

        // Opponent's spells are not doubled by our Lynessa; an enemy Lynessa doubles only the enemy's spells.
        var turns = NewLynessaGame(167, out var t1, out var t2, out _);
        EndTurn(turns);
        GiveMana(t2, 10);
        Play(turns, PlayToHand(t2, Moonfire), t1.Hero);
        Check(t1.Hero.Damage == 1 && t2.UsedMana == 0,
            "our VAC_507 does not double the opponent's cost-0 spell");
        Summon(t2, Lynessa);
        GiveMana(t2, 10);
        Play(turns, PlayToHand(t2, Moonfire), t1.Hero);
        Check(t1.Hero.Damage == 3 && t2.UsedMana == 0,
            "an enemy VAC_507 doubles the enemy's cost-0 spell: Moonfire deals 2 more");
        EndTurn(turns);
        GiveMana(t1, 10);
        Play(turns, PlayToHand(t1, Moonfire), t2.Hero);
        Check(t2.Hero.Damage == 2 && t1.UsedMana == 0,
            "our own VAC_507 still doubles our spell with an enemy VAC_507 on the board");
        GiveMana(t1, 10);
        Play(turns, PlayToHand(t1, BlessingOfMight), Summon(t1, Yeti));
        Check(t1.UsedMana == 1 && t1.BoardZone.Single(m => m.Card.Id == Yeti).AttackDamage == 10,
            "cost-1 Blessing of Might on a friendly Yeti gives +6 Attack with VAC_507");
    }

    private static void LynessaAuraLiveness()
    {
        // Silence removes the aura.
        var silenced = NewLynessaGame(169, out var s1, out var s2, out var muted);
        muted.Silence();
        Check(muted.IsSilenced, "fixture: VAC_507 silenced");
        GiveMana(s1, 10);
        Play(silenced, PlayToHand(s1, Moonfire), s2.Hero);
        Check(s2.Hero.Damage == 1 && s1.UsedMana == 0, "a silenced VAC_507 does not double cost-0 spells");
        GiveMana(s1, 10);
        Play(silenced, PlayToHand(s1, BlessingOfMight), muted);
        Check(muted.AttackDamage == 5 && s1.UsedMana == 1, "a silenced VAC_507 does not double cost-1 spells");

        // Death removes the aura.
        var dead = NewLynessaGame(171, out var d1, out var d2, out var killed);
        Kill(dead, killed);
        Check(killed.Zone == d1.GraveyardZone && d1.BoardZone.IsEmpty, "fixture: VAC_507 killed");
        GiveMana(d1, 10);
        Play(dead, PlayToHand(d1, Moonfire), d2.Hero);
        Check(d2.Hero.Damage == 1 && d1.UsedMana == 0, "a dead VAC_507 does not double cost-0 spells");

        // Dormant VAC_507 is outside the game and does not double; waking her restores the aura.
        var asleep = NewLynessaGame(173, out var z1, out var z2, out var sleeper);
        sleeper[GameTag.DORMANT] = 1;
        Check(sleeper.IsDormant, "fixture: VAC_507 set Dormant");
        GiveMana(z1, 10);
        Play(asleep, PlayToHand(z1, Moonfire), z2.Hero);
        Check(z2.Hero.Damage == 1 && z1.UsedMana == 0, "a Dormant VAC_507 does not double cost-0 spells");
        sleeper[GameTag.DORMANT] = 0;
        Check(!sleeper.IsDormant, "fixture: VAC_507 awake again");
        GiveMana(z1, 10);
        Play(asleep, PlayToHand(z1, Moonfire), z2.Hero);
        Check(z2.Hero.Damage == 3 && z1.UsedMana == 0, "after waking, VAC_507 doubles cost-0 spells again");

        // Two copies of the same source do not stack: exactly one extra cast, never three or four.
        var two = NewLynessaGame(175, out var q1, out var q2, out var firstCopy);
        Minion secondCopy = Summon(q1, Lynessa);
        Check(q1.BoardZone.Count == 2, "fixture: two VAC_507 copies on the board");
        GiveMana(q1, 10);
        Play(two, PlayToHand(q1, Moonfire), q2.Hero);
        Check(q2.Hero.Damage == 2 && q1.UsedMana == 0,
            "two VAC_507 copies cast a cost-0 spell twice total, not three or four times");
        firstCopy.Silence();
        GiveMana(q1, 10);
        Play(two, PlayToHand(q1, Moonfire), q2.Hero);
        Check(q2.Hero.Damage == 4 && q1.UsedMana == 0, "with one copy silenced the other copy still casts twice");
        secondCopy.Silence();
        GiveMana(q1, 10);
        Play(two, PlayToHand(q1, Moonfire), q2.Hero);
        Check(q2.Hero.Damage == 5 && q1.UsedMana == 0, "with both copies silenced the spell casts once");
        Kill(two, firstCopy);
        Kill(two, secondCopy);
        GiveMana(q1, 10);
        Play(two, PlayToHand(q1, Moonfire), q2.Hero);
        Check(q2.Hero.Damage == 6 && q1.UsedMana == 0, "with both copies dead the spell casts once");
    }

    private static void LynessaRandomChooseSecrets()
    {
        // Random-target spell: Arcane Missiles (cost 1) fires its three missiles twice into the lone enemy hero.
        var random = NewLynessaGame(177, out var r1, out var r2, out _);
        GiveMana(r1, 10);
        Play(random, PlayToHand(r1, ArcaneMissiles));
        Check(r2.Hero.Damage == 6 && r1.UsedMana == 1,
            "random-target cost-1 Arcane Missiles resolves twice: 6 damage to the only enemy, 1 Mana");
        var raisedMissiles = PlayToHand(r1, ArcaneMissiles);
        CostRules.AddModifier((Playable)raisedMissiles, EffectOperator.ADD, 2);
        random.AuraUpdate();
        Check(raisedMissiles.Cost == 3, "fixture: Arcane Missiles raised to cost 3");
        GiveMana(r1, 10);
        Play(random, raisedMissiles);
        Check(r2.Hero.Damage == 9 && r1.UsedMana == 3,
            "the same random spell raised to cost 3 resolves once: 3 more damage for 3 Mana");

        // Choose One spell: Wrath's chosen damage branch resolves twice against the same target.
        var branchOne = NewLynessaGame(179, out var b1, out var b2, out _);
        var chosenTarget = Summon(b2, Yeti);
        var wrath = PlayToHand(b1, Wrath);
        GiveMana(b1, 10);
        PlayBranch(branchOne, wrath, 1, chosenTarget);
        Check(chosenTarget.Zone == b2.GraveyardZone && b1.UsedMana == 2
            && wrath.Zone == b1.GraveyardZone && b2.BoardZone.IsEmpty,
            "Choose One Wrath (3 damage) repeats on its chosen target: 3 + 3 kills a 4/5 Yeti for 2 Mana");

        // The other Choose One branch repeats too: 1 damage and a card drawn, twice.
        var branchTwo = NewLynessaGame(181, out var d1, out var d2, out _);
        var croc = Summon(d2, Croc);
        var drawWrath = PlayToHand(d1, Wrath);
        GiveMana(d1, 10);
        PlayBranch(branchTwo, drawWrath, 2, croc);
        Check(croc.Zone == d2.BoardZone && croc.Health == 1 && d1.UsedMana == 2,
            "Choose One Wrath (1 damage + draw) repeats: the 2/3 Croc takes 2 total damage");
        Check(d1.HandZone.Count == 2 && d1.DeckZone.Count == 8 && d1.HandZone.All(c => c.Card.Id == Kobold),
            "the repeated draw branch draws two cards from the deck");

        // Secret: a cost-1 Secret installs once and its trigger fires once (no doubled replacement effect).
        var secretGame = NewLynessaGame(183, out var s1, out var s2, out var lynessa);
        var yeti = Summon(s1, Yeti);
        var wisp = Summon(s1, Wisp);
        var secondWisp = Summon(s1, Wisp);
        var avenge = PlayToHand(s1, Avenge);
        GiveMana(s1, 10);
        Play(secretGame, avenge);
        Check(s1.UsedMana == 1 && s1.SecretZone.Count == 1 && s1.SecretZone[0].Card.Id == Avenge
            && s1.SecretZone[0].ActivatedTrigger != null,
            "Avenge is installed once for 1 Mana even with VAC_507 active");
        int totalAttack = lynessa.AttackDamage + yeti.AttackDamage;
        int totalHealth = lynessa.Health + yeti.Health;
        Kill(secretGame, wisp);
        Check(wisp.Zone == s1.GraveyardZone && s1.SecretZone.Count == 1
            && lynessa.AttackDamage + yeti.AttackDamage == totalAttack
            && lynessa.Health + yeti.Health == totalHealth,
            "a friendly death on our own turn does not trigger the Secret (Secrets only trigger on the opponent's turn)");
        EndTurn(secretGame);
        Kill(secretGame, secondWisp);
        Check(secondWisp.Zone == s1.GraveyardZone && s1.SecretZone.IsEmpty
            && s1.GraveyardZone.Any(c => c.Card.Id == Avenge && c[GameTag.REVEALED] == 1),
            "on the opponent's turn the friendly Wisp dies and the single Avenge secret reveals");
        Check(lynessa.AttackDamage + yeti.AttackDamage - totalAttack == 3
            && lynessa.Health + yeti.Health - totalHealth == 2,
            "Avenge triggers once: +3/+2 total across the two remaining friendly minions, not +6/+4");

        // Counterspell: the countered spell is not cast a second time.
        var countered = NewLynessaGame(185, out var c1, out var c2, out _);
        var counterspell = (Spell)Entity.FromCard(c2, Cards.FromId(Counterspell));
        c2.SecretZone.Add(counterspell);
        counterspell.Power.Trigger.Activate(counterspell);
        c1.Hero.Damage = 10;
        var counteredLight = PlayToHand(c1, HolyLight);
        GiveMana(c1, 10);
        Play(countered, counteredLight, c1.Hero);
        Check(c2.SecretZone.IsEmpty
            && c2.GraveyardZone.Any(c => c.Card.Id == Counterspell && c[GameTag.REVEALED] == 1),
            "Counterspell reveals and counters the cost-2 Holy Light");
        Check(c1.Hero.Damage == 10 && c1.UsedMana == 2 && counteredLight.Zone == c1.GraveyardZone,
            "a countered cost-2 spell is never cast twice: no healing, the 2 Mana is paid and the spell retires");

        // Spellbender: both casts of a redirected buff spell hit the Spellbender's new target.
        var bender = NewLynessaGame(187, out var e1, out var e2, out _);
        var friendlyYeti = Summon(e1, Yeti);
        var spellbender = (Spell)Entity.FromCard(e2, Cards.FromId(Spellbender));
        e2.SecretZone.Add(spellbender);
        spellbender.Power.Trigger.Activate(spellbender);
        GiveMana(e1, 10);
        Play(bender, PlayToHand(e1, BlessingOfMight), friendlyYeti);
        Check(e2.SecretZone.IsEmpty && e2.BoardZone.Count == 1, "Spellbender summons its new target minion");
        Minion redirected = e2.BoardZone[0];
        Check(redirected.Card.Id != Yeti && redirected.AttackDamage == 7 && redirected.Health == 3
            && friendlyYeti.AttackDamage == 4 && friendlyYeti.Health == 5 && e1.UsedMana == 1,
            "the repeated Blessing of Might resolves twice on the Spellbender target (1/3 -> 7/3); the original target is unchanged");
    }

    private static void LynessaAndLibramSpells()
    {
        // Libram of Clarity at cost 0 with VAC_507: both casts draw and buff their own two minions.
        var clarityZero = NewLynessaGame(189, out var z1, out var z2, out _, new[] { Yeti, Croc, Wisp, Kobold, HolyLight });
        z1[BtPaladinCards.LibramDiscount] = 3;
        clarityZero.AuraUpdate();
        var clarity = PlayToHand(z1, Clarity);
        Check(clarity.Cost == 0, "fixture: GDB_137 costs 0 with three Libram discounts");
        GiveMana(z1, 10);
        Play(clarityZero, clarity);
        Check(z1.UsedMana == 0 && clarity.Zone == z1.GraveyardZone, "zero-cost GDB_137 is cast for 0 Mana and retires");
        Check(z1.HandZone.Count == 4 && z1.HandZone.All(c => c.Card.Type == CardType.MINION),
            "the doubled zero-cost GDB_137 draws four minions (two per cast)");
        foreach (Minion minion in z1.HandZone.OfType<Minion>())
            CheckClarityBuff(minion, 2, 1, "VAC_507 doubled zero-cost " + minion.Card.Id);
        Check(z1.DeckZone.Count == 1 && z1.DeckZone[0].Card.Id == HolyLight,
            "only the non-minion spell remains in the deck");
        Check(z1.Hero.Health == 30 && z1.GraveyardZone.OfType<Minion>().Count() == 0,
            "the doubled draw takes no fatigue and burns no minion");

        // Fewer minions than both casts can draw: each drawn minion is buffed once; no fatigue.
        var clarityThree = NewLynessaGame(191, out var t1, out _, out _, new[] { Yeti, Croc, Wisp, HolyLight });
        t1[BtPaladinCards.LibramDiscount] = 3;
        clarityThree.AuraUpdate();
        var threeSpell = PlayToHand(t1, Clarity);
        GiveMana(t1, 10);
        Play(clarityThree, threeSpell);
        Check(t1.HandZone.Count == 3 && t1.HandZone.All(c => c.Card.Type == CardType.MINION)
            && t1.DeckZone.Count == 1 && t1.DeckZone[0].Card.Id == HolyLight && t1.Hero.Health == 30,
            "with only three minions the two casts draw all three and no fatigue damage is taken");
        foreach (Minion minion in t1.HandZone.OfType<Minion>())
            CheckClarityBuff(minion, 2, 1, "three-minion doubled zero-cost " + minion.Card.Id);

        var clarityTwo = NewLynessaGame(193, out var u1, out _, out _, new[] { Yeti, Croc, HolyLight });
        u1[BtPaladinCards.LibramDiscount] = 3;
        clarityTwo.AuraUpdate();
        var twoSpell = PlayToHand(u1, Clarity);
        GiveMana(u1, 10);
        Play(clarityTwo, twoSpell);
        Check(u1.HandZone.Count == 2 && u1.DeckZone.Count == 1 && u1.DeckZone[0].Card.Id == HolyLight
            && u1.Hero.Health == 30,
            "with only two minions the second cast draws nothing; the two drawn minions are buffed once each");
        foreach (Minion minion in u1.HandZone.OfType<Minion>())
            CheckClarityBuff(minion, 2, 1, "two-minion doubled zero-cost " + minion.Card.Id);

        // GDB_137 at cost 2 (one discount): VAC_507 doubles the draw, but a non-zero cost gives no buff.
        var clarityTwoCost = NewLynessaGame(195, out var v1, out _, out _, new[] { Yeti, Croc, Wisp, Kobold, HolyLight });
        v1[BtPaladinCards.LibramDiscount] = 1;
        clarityTwoCost.AuraUpdate();
        var costTwoSpell = PlayToHand(v1, Clarity);
        Check(costTwoSpell.Cost == 2, "fixture: GDB_137 costs 2 with one Libram discount");
        GiveMana(v1, 10);
        Play(clarityTwoCost, costTwoSpell);
        Check(v1.UsedMana == 2 && v1.HandZone.Count == 4 && v1.HandZone.All(c => c.Card.Type == CardType.MINION)
            && v1.DeckZone.Count == 1 && v1.DeckZone[0].Card.Id == HolyLight,
            "VAC_507 doubles a cost-2 GDB_137: four minions drawn for 2 Mana");
        foreach (Minion minion in v1.HandZone.OfType<Minion>())
            CheckNoClarityBuff(minion, "doubled cost-2 GDB_137 " + minion.Card.Id);

        // GDB_137 at cost 1 (two discounts): still doubled, still no buff because the cost is not 0.
        var clarityOneCost = NewLynessaGame(196, out var v2, out _, out _, new[] { Yeti, Croc, Wisp, Kobold, HolyLight });
        v2[BtPaladinCards.LibramDiscount] = 2;
        clarityOneCost.AuraUpdate();
        var costOneSpell = PlayToHand(v2, Clarity);
        Check(costOneSpell.Cost == 1, "fixture: GDB_137 costs 1 with two Libram discounts");
        GiveMana(v2, 10);
        Play(clarityOneCost, costOneSpell);
        Check(v2.UsedMana == 1 && v2.HandZone.Count == 4 && v2.HandZone.All(c => c.Card.Type == CardType.MINION)
            && v2.DeckZone.Count == 1 && v2.DeckZone[0].Card.Id == HolyLight,
            "VAC_507 doubles a cost-1 GDB_137: four minions drawn for 1 Mana");
        foreach (Minion minion in v2.HandZone.OfType<Minion>())
            CheckNoClarityBuff(minion, "doubled cost-1 GDB_137 " + minion.Card.Id);

        // GDB_137 at cost 3: above VAC_507's threshold, so one cast draws only two and gives no buff.
        var clarityThreeCost = NewLynessaGame(197, out var w1, out _, out _, new[] { Yeti, Croc, Wisp, Kobold, HolyLight });
        var costThreeSpell = PlayToHand(w1, Clarity);
        Check(costThreeSpell.Cost == 3, "fixture: GDB_137 costs its printed 3");
        GiveMana(w1, 10);
        Play(clarityThreeCost, costThreeSpell);
        Check(w1.UsedMana == 3 && w1.HandZone.Count == 2 && w1.DeckZone.Count == 3
            && w1.DeckZone.Any(c => c.Card.Id == HolyLight),
            "a cost-3 GDB_137 is not doubled by VAC_507: only two minions are drawn and one minion plus the spell remain");
        foreach (Minion minion in w1.HandZone.OfType<Minion>())
            CheckNoClarityBuff(minion, "non-doubled cost-3 GDB_137 " + minion.Card.Id);

        // Libram of Divinity at cost 4 or 3: one cast (+3/+3), no return.
        foreach (int stack in new[] { 0, 1 })
        {
            var one = NewLynessaGame(199 + stack, out var o1, out _, out _);
            o1[BtPaladinCards.LibramDiscount] = stack;
            one.AuraUpdate();
            var oneTarget = Summon(o1, Yeti);
            var oneDivinity = PlayToHand(o1, Divinity);
            int expected = 4 - stack;
            Check(oneDivinity.Cost == expected, "fixture: stack " + stack + " makes GDB_138 cost " + expected);
            GiveMana(o1, 10);
            Play(one, oneDivinity, oneTarget);
            Check(o1.UsedMana == expected && oneTarget.AttackDamage == 7 && oneTarget.Health == 8
                && oneTarget.AppliedEnchantments.Count(e => e.Card.Id == DivinityBuff) == 1,
                "GDB_138 at cost " + expected + " is not doubled by VAC_507: one +3/+3 buff");
            Check(DivinityTimers(o1).Length == 0 && oneDivinity.Zone == o1.GraveyardZone,
                "cost " + expected + " GDB_138 with VAC_507 schedules no return");
            EndTurn(one);
            Check(oneDivinity.Zone == o1.GraveyardZone && o1.HandZone.All(c => c.Card.Id != Divinity)
                && DivinityTimers(o1).Length == 0,
                "cost " + expected + " GDB_138 never returns at end of turn with VAC_507");
        }

        // Libram of Divinity at cost 2 or 1: doubled +6/+6, still no return because the cost is not 0.
        foreach (int stack in new[] { 2, 3 })
        {
            var doubled = NewLynessaGame(203 + stack, out var y1, out _, out _);
            y1[BtPaladinCards.LibramDiscount] = stack;
            doubled.AuraUpdate();
            var target = Summon(y1, Yeti);
            var spell = PlayToHand(y1, Divinity);
            int expected = 4 - stack;
            Check(spell.Cost == expected, "fixture: stack " + stack + " makes GDB_138 cost " + expected);
            GiveMana(y1, 10);
            Play(doubled, spell, target);
            Check(y1.UsedMana == expected && target.AttackDamage == 10 && target.Health == 11,
                "GDB_138 at cost " + expected + " is doubled by VAC_507: +6/+6");
            Check(target.AppliedEnchantments.Count(e => e.Card.Id == DivinityBuff) == 2
                && DivinityTimers(y1).Length == 0 && spell.Zone == y1.GraveyardZone,
                "cost " + expected + " GDB_138 applies two GDB_138e buffs but schedules no return");
            EndTurn(doubled);
            Check(spell.Zone == y1.GraveyardZone && y1.HandZone.All(c => c.Card.Id != Divinity)
                && DivinityTimers(y1).Length == 0,
                "doubled non-zero-cost GDB_138 stays in the graveyard at end of turn");
        }

        // Libram of Divinity at cost 0: doubled +6/+6 and two end-of-turn returns (original + one fresh copy).
        var zeroDivinityGame = NewLynessaGame(207, out var q1, out var q2, out _);
        q1[BtPaladinCards.LibramDiscount] = 4;
        zeroDivinityGame.AuraUpdate();
        var zeroTarget = Summon(q1, Yeti);
        var zeroDivinity = PlayToHand(q1, Divinity);
        Check(zeroDivinity.Cost == 0, "fixture: four discounts make GDB_138 cost 0");
        GiveMana(q1, 10);
        Play(zeroDivinityGame, zeroDivinity, zeroTarget);
        Check(q1.UsedMana == 0 && zeroTarget.AttackDamage == 10 && zeroTarget.Health == 11,
            "VAC_507 doubles zero-cost GDB_138: +6/+6 for 0 Mana");
        Check(zeroTarget.AppliedEnchantments.Count(e => e.Card.Id == DivinityBuff) == 2,
            "both zero-cost resolutions apply a GDB_138e +3/+3 buff");
        Enchantment[] zeroTimers = DivinityTimers(q1);
        Check(zeroTimers.Length == 2 && zeroTimers.Count(t => t.Creator == zeroDivinity) == 2
            && zeroTimers.Count(t => t.CapturedCard == null) == 1
            && zeroTimers.Count(t => t.CapturedCard != null && t.CapturedCard.Id == Divinity) == 1,
            "the two zero-cost resolutions schedule two timers: one for the original, one captured copy for the repeat");
        Check(zeroDivinity.Zone == q1.GraveyardZone && q1.HandZone.IsEmpty,
            "zero-cost GDB_138 is in the graveyard before end of turn");
        EndTurn(zeroDivinityGame);
        IPlayable[] divinities = q1.HandZone.Where(c => c.Card.Id == Divinity).ToArray();
        Check(divinities.Length == 2 && divinities.Any(c => c.Id == zeroDivinity.Id)
            && divinities.Any(c => c.Id != zeroDivinity.Id),
            "at end of turn the doubled zero-cost GDB_138 returns the original plus one fresh copy");
        Check(divinities.All(c => c.Cost == 0 && c[GameTag.COST] == 0 && c.Zone == q1.HandZone),
            "both returned Libram of Divinity cards cost 0 under the four Libram discounts");
        Check(DivinityTimers(q1).Length == 0 && q1.GraveyardZone.All(c => c.Card.Id != Divinity),
            "both timers are spent and no Libram of Divinity remains in the graveyard");
        EndTurn(zeroDivinityGame);
        EndTurn(zeroDivinityGame);
        Check(q1.HandZone.Count(c => c.Card.Id == Divinity) == 2 && DivinityTimers(q1).Length == 0,
            "the two returned copies are not duplicated again on later turns");

        // Double-cast zero-cost GDB_138 with only one free hand slot: the original returns, the copy is lost.
        var partial = NewLynessaGame(209, out var p1, out _, out _);
        p1[BtPaladinCards.LibramDiscount] = 4;
        partial.AuraUpdate();
        var partialTarget = Summon(p1, Yeti);
        var partialDivinity = PlayToHand(p1, Divinity);
        GiveMana(p1, 10);
        Play(partial, partialDivinity, partialTarget);
        Check(partialTarget.AttackDamage == 10 && partialTarget.Health == 11 && DivinityTimers(p1).Length == 2,
            "fixture: doubled zero-cost GDB_138 with two pending returns");
        for (int i = 0; i < 9; i++) PlayToHand(p1, Kobold);
        Check(p1.HandZone.Count == 9, "fixture: nine cards in hand, one slot free");
        EndTurn(partial);
        Check(p1.HandZone.Count == 10 && p1.HandZone.Count(c => c.Card.Id == Divinity) == 1
            && p1.HandZone.Contains(partialDivinity) && p1.HandZone.Count(c => c.Card.Id == Kobold) == 9,
            "with one free slot only the original returns; the repeated copy cannot enter the full hand");
        Check(DivinityTimers(p1).Length == 0 && partialDivinity.Zone == p1.HandZone,
            "both timers are spent; the original entity is in hand");

        // Double-cast zero-cost GDB_138 with a full hand: neither return enters the hand.
        var full = NewLynessaGame(211, out var f1, out _, out _);
        f1[BtPaladinCards.LibramDiscount] = 4;
        full.AuraUpdate();
        var fullTarget = Summon(f1, Yeti);
        var fullDivinity = PlayToHand(f1, Divinity);
        GiveMana(f1, 10);
        Play(full, fullDivinity, fullTarget);
        Check(DivinityTimers(f1).Length == 2 && fullDivinity.Zone == f1.GraveyardZone,
            "fixture: doubled zero-cost GDB_138 with two pending returns");
        for (int i = 0; i < 10; i++) PlayToHand(f1, Kobold);
        EndTurn(full);
        Check(f1.HandZone.Count == 10 && f1.HandZone.All(c => c.Card.Id == Kobold)
            && fullDivinity.Zone == f1.GraveyardZone && DivinityTimers(f1).Length == 0,
            "with a full hand neither return happens; the original stays in the graveyard and both timers are spent");

        // Existing Libram of Wisdom at cost 1 (one discount): VAC_507 doubles +1/+1 and both Deathrattles.
        var wisdomGame = NewLynessaGame(213, out var x1, out _, out _);
        x1[BtPaladinCards.LibramDiscount] = 1;
        wisdomGame.AuraUpdate();
        var wisdomTarget = Summon(x1, Yeti);
        var wisdomSpell = PlayToHand(x1, LibramOfWisdom);
        Check(wisdomSpell.Cost == 1, "fixture: one Libram discount makes BT_025 cost 1");
        GiveMana(x1, 10);
        Play(wisdomGame, wisdomSpell, wisdomTarget);
        Check(x1.UsedMana == 1 && wisdomTarget.AttackDamage == 6 && wisdomTarget.Health == 7
            && wisdomTarget.AppliedEnchantments.Count(e => e.Card.Id == "BT_025e") == 2,
            "VAC_507 doubles BT_025: +1/+1 twice gives the Yeti +2/+2 with two BT_025e Deathrattles");
        Kill(wisdomGame, wisdomTarget);
        IPlayable[] returnedWisdom = x1.HandZone.Where(c => c.Card.Id == LibramOfWisdom).ToArray();
        Check(returnedWisdom.Length == 2 && returnedWisdom.Select(c => c.Id).Distinct().Count() == 2
            && returnedWisdom.All(c => c.Cost == 1 && c[GameTag.COST] == 1),
            "the two BT_025e Deathrattles each add a Libram of Wisdom to hand; both new copies cost 1 from the Libram discount");

        // GDB_728 with VAC_507: its Battlecry is not doubled, and its Spellburst still triggers exactly once
        // even though the triggering cost-1 spell resolves twice.
        var synergy = NewLynessaGame(215, out var n1, out _, out _, new[] { Clarity, Divinity, Yeti });
        var researcher = (Minion)PlayToHand(n1, Researcher);
        GiveMana(n1, 10);
        Play(synergy, researcher);
        Check(n1.UsedMana == 2 && n1.HandZone.Count == 1 && LibramsIn(n1.HandZone) == 1
            && researcher.AttackDamage == 2 && researcher[GameTag.SPELLBURST] == 1,
            "GDB_728 played next to VAC_507 draws one Libram from its Battlecry and keeps Spellburst live");
        GiveMana(n1, 10);
        Play(synergy, PlayToHand(n1, BlessingOfMight), researcher);
        Check(n1.UsedMana == 1 && researcher.AttackDamage == 8,
            "the cost-1 Blessing of Might is doubled on GDB_728: +6 Attack to 8");
        Check(researcher[GameTag.SPELLBURST] == 0 && n1.HandZone.Count == 2 && LibramsIn(n1.HandZone) == 2
            && n1.DeckZone.Count == 1 && n1.DeckZone[0].Card.Id == Yeti,
            "Spellburst fires once after the doubled spell: one more Libram drawn, the non-Libram stays in deck");
    }

    private static void BT025SilenceRegression()
    {
        // Making Libram-of-Wisdom buffs silenceable: Minion.Silence must remove spell-applied enchantments even
        // though the Libram spell carries the hand-only AdaptiveCostEffect discount as its Power.Aura.
        var game = NewGame(seed: 217);
        var p1 = game.Player1;
        ClearHand(p1);
        ClearHand(game.Player2);
        SetDeck(p1, Enumerable.Repeat(Kobold, 5).ToArray());
        var yeti = Summon(p1, Yeti);
        var wisdom = PlayToHand(p1, LibramOfWisdom);
        GiveMana(p1, 10);
        Play(game, wisdom, yeti);
        Check(yeti.AttackDamage == 5 && yeti.Health == 6
            && yeti.AppliedEnchantments.Count(e => e.Card.Id == "BT_025e") == 1,
            "fixture: BT_025 gives +1/+1 and one Deathrattle enchantment");
        yeti.Silence();
        Check(yeti.AttackDamage == 4 && yeti.Health == 5
            && (yeti.AppliedEnchantments?.Count(e => e.Card.Id == "BT_025e") ?? 0) == 0,
            "Silence removes the BT_025e buff from a Libram-of-Wisdom-buffed minion");
        Kill(game, yeti);
        Check(p1.HandZone.All(c => c.Card.Id != LibramOfWisdom),
            "the silenced minion's BT_025 Deathrattle does not add Libram of Wisdom to hand");
    }

    private static void LynessaCloneAndSnapshot()
    {
        var game = NewLynessaGame(219, out var p1, out var p2, out var lynessa);
        Check(p2.Hero.Damage == 0, "fixture: enemy hero undamaged");

        var restored = Game.LoadSnapshot(game.SaveSnapshot());
        var r1 = restored.Player1;
        var r2 = restored.Player2;
        Minion restoredLynessa = r1.BoardZone.Single(m => m.Card.Id == Lynessa);
        Check(restoredLynessa[GameTag.AURA] == 1 && !restoredLynessa.IsSilenced,
            "snapshot restores VAC_507 on the board");
        GiveMana(r1, 10);
        Play(restored, PlayToHand(r1, Moonfire), r2.Hero);
        Check(r2.Hero.Damage == 2 && p2.Hero.Damage == 0 && p1.BoardZone.Count == 1,
            "the restored VAC_507 doubles Moonfire (2 damage) without touching the original game");

        var clone = game.CloneExact();
        var c1 = clone.Player1;
        var c2 = clone.Player2;
        Minion clonedLynessa = c1.BoardZone.Single(m => m.Card.Id == Lynessa);
        Check(clonedLynessa[GameTag.AURA] == 1 && !clonedLynessa.IsSilenced,
            "CloneExact copies VAC_507 on the board");
        GiveMana(c1, 10);
        Play(clone, PlayToHand(c1, Moonfire), c2.Hero);
        Check(c2.Hero.Damage == 2 && p2.Hero.Damage == 0,
            "the clone's VAC_507 doubles Moonfire independently of the original");

        GiveMana(p1, 10);
        Play(game, PlayToHand(p1, Moonfire), p2.Hero);
        Check(p2.Hero.Damage == 2 && r2.Hero.Damage == 2 && c2.Hero.Damage == 2,
            "the original VAC_507 doubles Moonfire after both copies resolved");

        // Silence is part of the copied state: a silenced Lynessa in snapshot and clone does not double.
        lynessa.Silence();
        Check(lynessa.IsSilenced, "fixture: original VAC_507 silenced");
        var silencedSnapshot = Game.LoadSnapshot(game.SaveSnapshot());
        var s1 = silencedSnapshot.Player1;
        var s2 = silencedSnapshot.Player2;
        Minion snapshotSilenced = s1.BoardZone.Single(m => m.Card.Id == Lynessa);
        int snapshotBefore = s2.Hero.Damage;
        Check(snapshotSilenced.IsSilenced, "snapshot preserves VAC_507's silenced state");
        GiveMana(s1, 10);
        Play(silencedSnapshot, PlayToHand(s1, Moonfire), s2.Hero);
        Check(s2.Hero.Damage - snapshotBefore == 1,
            "a silenced VAC_507 restored from snapshot does not double cost-0 spells");

        var silencedClone = game.CloneExact();
        var sc1 = silencedClone.Player1;
        var sc2 = silencedClone.Player2;
        Minion clonedSilenced = sc1.BoardZone.Single(m => m.Card.Id == Lynessa);
        int cloneBefore = sc2.Hero.Damage;
        Check(clonedSilenced.IsSilenced, "CloneExact preserves VAC_507's silenced state");
        GiveMana(sc1, 10);
        Play(silencedClone, PlayToHand(sc1, Moonfire), sc2.Hero);
        Check(sc2.Hero.Damage - cloneBefore == 1,
            "a silenced VAC_507 in a clone does not double cost-0 spells");
        Check(p2.Hero.Damage == 2, "the original game's enemy hero is unchanged by the silenced copies");
    }

    private static void StarslicerFeedsNewLibrams()
    {
        var game = NewGame(seed: 221);
        var p1 = game.Player1;
        var p2 = game.Player2;
        ClearHand(p1);
        ClearHand(p2);
        SetDeck(p1, Yeti, Croc, Wisp, HolyLight);
        SetDeck(p2, Enumerable.Repeat(Croc, 10).ToArray());
        var clarity = PlayToHand(p1, Clarity);
        var divinity = PlayToHand(p1, Divinity);
        var weapon = (Weapon)PlayToHand(p1, Starslicer);
        GiveMana(p1, 10);
        Play(game, weapon);
        Check(p1[BtPaladinCards.LibramDiscount] == 1 && clarity.Cost == 2 && divinity.Cost == 3,
            "GDB_726 Battlecry discounts GDB_137 to 2 and GDB_138 to 3");
        AttackHero(game, p1, p2.Hero);
        EndTurn(game);
        EndTurn(game);
        GiveMana(p1, 10);
        AttackHero(game, p1, p2.Hero);
        Check(p1.Hero.Weapon == null && p1[BtPaladinCards.LibramDiscount] == 2 && clarity.Cost == 1 && divinity.Cost == 2,
            "breaking GDB_726 discounts GDB_137 to 1 and GDB_138 to 2");
        GiveMana(p1, 10);
        Play(game, PlayToHand(p1, AldorAttendant));
        Check(p1[BtPaladinCards.LibramDiscount] == 3 && clarity.Cost == 0 && divinity.Cost == 1,
            "BT_020 plus GDB_726 makes GDB_137 cost 0 and GDB_138 cost 1");

        var target = Summon(p1, Yeti);
        GiveMana(p1, 10);
        Play(game, clarity);
        Check(p1.UsedMana == 0 && clarity.Zone == p1.GraveyardZone, "the real discounts make GDB_137 free");
        Check(p1.HandZone.Count == 4 && p1.HandZone.OfType<Minion>().Count() == 2
            && p1.HandZone.Contains(divinity) && p1.HandZone.Any(c => c.Card.Id == HolyLight),
            "zero-cost GDB_137 from real sources draws two minions; the held GDB_138 and turn-drawn Holy Light stay in hand");
        foreach (Minion minion in p1.HandZone.OfType<Minion>())
            CheckClarityBuff(minion, 2, 1, "GDB_726+BT_020 discounted GDB_137 " + minion.Card.Id);
        Check(p1.DeckZone.Count == 1 && p1.DeckZone[0].Card.Id == Wisp,
            "the undrawn Wisp remains in the deck");

        GiveMana(p1, 10);
        Play(game, divinity, target);
        Check(p1.UsedMana == 1 && target.AttackDamage == 7 && target.Health == 8
            && target.AppliedEnchantments.Count(e => e.Card.Id == DivinityBuff) == 1,
            "GDB_138 at cost 1 gives +3/+3");
        Check(DivinityTimers(p1).Length == 0 && divinity.Zone == p1.GraveyardZone,
            "GDB_138 at cost 1 schedules no return");
        EndTurn(game);
        Check(divinity.Zone == p1.GraveyardZone && p1.HandZone.All(c => c.Card.Id != Divinity)
            && DivinityTimers(p1).Length == 0,
            "GDB_138 at cost 1 stays in the graveyard at end of turn");
    }

    private static void AutomaticCastsUseCurrentCost()
    {
        // Automatic effect casts (HistoryCastKind.Effect) never paid a hand cost. High Abbess Alura's Spellburst
        // casts the only spell in the deck: a 3-cost GDB_137 cast this way is not treated as free even though
        // TAG_LAST_KNOWN_COST_IN_HAND is zero; its current Cost is 3, so it draws two minions without buffing them.
        var game = NewGame(seed: 223);
        var p1 = game.Player1;
        ClearHand(p1);
        ClearHand(game.Player2);
        SetDeck(p1, Enumerable.Repeat(Kobold, 5).ToArray());
        var alura = (Minion)PlayToHand(p1, "SCH_141");
        GiveMana(p1, 10);
        Play(game, alura);
        Check(alura.Zone == p1.BoardZone && alura[GameTag.SPELLBURST] == 1,
            "fixture: High Abbess Alura is on the board with live Spellburst");
        SetDeck(p1, Yeti, Croc, Wisp, Clarity);
        var deckClarity = (Spell)p1.DeckZone.Single(c => c.Card.Id == Clarity);
        Check(deckClarity.Cost == 3 && deckClarity[GameTag.TAG_LAST_KNOWN_COST_IN_HAND] == 0,
            "fixture: GDB_137 in the deck costs 3 and has no paid-cost tag");
        GiveMana(p1, 10);
        Play(game, PlayToHand(p1, Moonfire), p1.Opponent.Hero);
        Check(alura[GameTag.SPELLBURST] == 0 && deckClarity.Zone == p1.GraveyardZone
            && p1.GraveyardZone.Any(c => c.Card.Id == Moonfire),
            "Alura's Spellburst casts the deck's GDB_137, which retires to the graveyard");
        Check(p1.HandZone.Count == 2 && p1.HandZone.All(c => c.Card.Type == CardType.MINION)
            && p1.DeckZone.Count == 1 && p1.DeckZone[0].Card.Type == CardType.MINION
            && new[] { Yeti, Croc, Wisp }.Contains(p1.DeckZone[0].Card.Id),
            "the automatically cast 3-cost GDB_137 draws two minions; one of the three minions stays in the deck");
        foreach (Minion minion in p1.HandZone.OfType<Minion>())
            CheckNoClarityBuff(minion, "automatic 3-cost GDB_137 " + minion.Card.Id);
        Check(p1.Hero.Health == 30 && p1.GraveyardZone.OfType<Minion>().Count() == 0,
            "the automatic cast takes no fatigue and burns no minion");

        // An automatic cast whose current Cost is genuinely 0 buffs the drawn minions.
        var zeroGame = NewGame(seed: 225);
        var z1 = zeroGame.Player1;
        ClearHand(z1);
        ClearHand(zeroGame.Player2);
        SetDeck(z1, Enumerable.Repeat(Kobold, 5).ToArray());
        var zeroAlura = (Minion)PlayToHand(z1, "SCH_141");
        GiveMana(z1, 10);
        Play(zeroGame, zeroAlura);
        SetDeck(z1, Yeti, Croc, Clarity);
        var zeroDeckClarity = (Spell)z1.DeckZone.Single(c => c.Card.Id == Clarity);
        zeroDeckClarity.Cost = 0;
        Check(zeroDeckClarity.Cost == 0, "fixture: GDB_137 in the deck has current Cost 0");
        GiveMana(z1, 10);
        Play(zeroGame, PlayToHand(z1, Moonfire), z1.Opponent.Hero);
        Check(zeroDeckClarity.Zone == z1.GraveyardZone && z1.HandZone.Count == 2 && z1.DeckZone.Count == 0,
            "the automatically cast zero-cost GDB_137 draws both minions from the deck");
        foreach (Minion minion in z1.HandZone.OfType<Minion>())
            CheckClarityBuff(minion, 2, 1, "automatic zero-cost GDB_137 " + minion.Card.Id);

        // A 4-cost automatic GDB_138 cast on Alura buffs +3/+3 but schedules no end-of-turn return.
        var divinityGame = NewGame(seed: 227);
        var d1 = divinityGame.Player1;
        ClearHand(d1);
        ClearHand(divinityGame.Player2);
        SetDeck(d1, Enumerable.Repeat(Kobold, 5).ToArray());
        var divineAlura = (Minion)PlayToHand(d1, "SCH_141");
        GiveMana(d1, 10);
        Play(divinityGame, divineAlura);
        int aluraAttack = divineAlura.AttackDamage;
        int aluraHealth = divineAlura.Health;
        SetDeck(d1, Yeti, Divinity);
        var deckDivinity = (Spell)d1.DeckZone.Single(c => c.Card.Id == Divinity);
        Check(deckDivinity.Cost == 4 && deckDivinity[GameTag.TAG_LAST_KNOWN_COST_IN_HAND] == 0,
            "fixture: GDB_138 in the deck costs 4 and has no paid-cost tag");
        GiveMana(d1, 10);
        Play(divinityGame, PlayToHand(d1, Moonfire), d1.Opponent.Hero);
        Check(deckDivinity.Zone == d1.GraveyardZone
            && divineAlura.AttackDamage == aluraAttack + 3 && divineAlura.Health == aluraHealth + 3
            && divineAlura.AppliedEnchantments.Count(e => e.Card.Id == DivinityBuff) == 1,
            "Alura's Spellburst casts GDB_138 on itself: +3/+3 automatically applied");
        Check(DivinityTimers(d1).Length == 0 && d1.HandZone.All(c => c.Card.Id != Divinity)
            && d1.DeckZone.Count == 1 && d1.DeckZone[0].Card.Id == Yeti,
            "the automatic non-zero-cost GDB_138 schedules no return and leaves the non-spell card in the deck");
        EndTurn(divinityGame);
        Check(deckDivinity.Zone == d1.GraveyardZone && d1.HandZone.All(c => c.Card.Id != Divinity)
            && DivinityTimers(d1).Length == 0,
            "the automatic GDB_138 stays in the graveyard at end of turn");
    }

    private static void WorksWithoutPowerHistory()
    {
        // HistoryFacts (the cast-kind/cost source) must work when PowerHistory is disabled as well.
        var game = NewGame(seed: 229, history: false);
        var p1 = game.Player1;
        ClearHand(p1);
        ClearHand(game.Player2);
        SetDeck(p1, Yeti, Croc, HolyLight);
        var target = Summon(p1, Yeti);
        var clarity = PlayToHand(p1, Clarity);
        var divinity = PlayToHand(p1, Divinity);
        p1[BtPaladinCards.LibramDiscount] = 4;
        game.AuraUpdate();
        Check(clarity.Cost == 0 && divinity.Cost == 0, "fixture: both Librams cost 0 without power history");
        GiveMana(p1, 10);
        Play(game, clarity);
        Check(clarity.Zone == p1.GraveyardZone && p1.HandZone.OfType<Minion>().Count() == 2
            && p1.HandZone.All(c => c.Card.Id == Divinity || c.Card.Type == CardType.MINION),
            "zero-cost GDB_137 resolves without power history");
        // With PowerHistory off the engine does not create tracked Enchantment objects for a simple stat buff; the
        // stat gain itself must still land on the two drawn minions.
        foreach (Minion minion in p1.HandZone.OfType<Minion>())
            Check(minion.AttackDamage == minion.Card.ATK + 2 && minion.Health == minion.Card.Health + 1,
                "no-history zero-cost " + minion.Card.Id + " gains +2/+1 stats: " + minion.AttackDamage + "/" + minion.Health);
        GiveMana(p1, 10);
        Play(game, divinity, target);
        Check(target.AttackDamage == 7 && target.Health == 8 && DivinityTimers(p1).Length == 1
            && divinity.Zone == p1.GraveyardZone,
            "zero-cost GDB_138 resolves and schedules a return without power history");
        EndTurn(game);
        Check(divinity.Zone == p1.HandZone && p1.HandZone.Contains(divinity) && DivinityTimers(p1).Length == 0,
            "GDB_138 returns at end of turn without power history");

        // Automatic cast with power history off still distinguishes its current non-zero cost from a paid 0.
        var auto = NewGame(seed: 231, history: false);
        var a1 = auto.Player1;
        ClearHand(a1);
        ClearHand(auto.Player2);
        SetDeck(a1, Enumerable.Repeat(Kobold, 5).ToArray());
        var alura = (Minion)PlayToHand(a1, "SCH_141");
        GiveMana(a1, 10);
        Play(auto, alura);
        SetDeck(a1, Yeti, Croc, Wisp, Clarity);
        GiveMana(a1, 10);
        Play(auto, PlayToHand(a1, Moonfire), a1.Opponent.Hero);
        Check(a1.GraveyardZone.Any(c => c.Card.Id == Clarity) && a1.HandZone.OfType<Minion>().Count() == 2
            && a1.DeckZone.Count == 1,
            "the automatic 3-cost GDB_137 resolves without power history");
        foreach (Minion minion in a1.HandZone.OfType<Minion>())
            Check(minion.AttackDamage == minion.Card.ATK && minion.Health == minion.Card.Health,
                "no-history automatic 3-cost GDB_137 " + minion.Card.Id + " stays at printed stats: "
                + minion.AttackDamage + "/" + minion.Health);
    }
}
