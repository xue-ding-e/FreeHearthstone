using System;
using System.Collections.Generic;
using System.Linq;
using HsSim;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;

// Token Demon Hunter batch:
//   SW_041   敏捷咒符              — Sigil: at the start of your next turn, draw a card and reduce its Cost by (1).
//   REV_507  处理证据              — Give your hero +3 Attack this turn. Pick from 3 cards in your hand to shuffle into your deck.
//   VAC_933  飞行员帕奇斯          — Battlecry: shuffle six Parachutes into your deck; drawn ones summon a 1/1 Pirate with Charge.
//   SC_000   孵化池                — Location: get a 1/1 Zergling; Deathrattle: your Zerg minions have Rush this turn.
//   SC_010   跳虫                  — Battlecry: summon a 1/1 Zergling.
internal static class DhTokenBatchProof
{
    private const string Sigil = "SW_041";
    private const string LightAsAFeather = "SW_041e2";
    private const string Dispose = "REV_507";
    private const string DisposeAttack = "REV_507e";
    private const string Patches = "VAC_933";
    private const string Parachute = "VAC_933t";
    private const string FallingIllidari = "VAC_926t";
    private const string Pool = "SC_000";
    private const string ZergRush = "SC_000te";
    private const string ZergRushGranted = "SC_000te2";
    private const string Zergling = "SC_010";
    private const string Crocolisk = "CS2_120";   // 2-mana 2/3 neutral Beast
    private const string Yeti = "CS2_182";        // 4-mana 4/5 neutral
    private const string Boar = "CS2_171";        // 1-mana 1/1 neutral Beast with Charge
    private const string Ogre = "CS2_200";        // 6-mana 6/7 neutral
    private const string Marrowslicer = "SCH_252"; // 4-mana 4/2 Demon Hunter weapon
    private const string TestBuff = "VAC_938e";   // +1/+1 enchantment
    private const string Aranna = "VAC_501";
    private const string Fireball = "CS2_029";    // 4-mana Mage spell: Deal $6 damage
    private const string FinalShowdown = "SW_039";
    private const string GainMomentum = "SW_039t";
    private const string CloseThePortal = "SW_039t3";
    private const string DemonslayerKurtrus = "SW_039t3_t";
    private const string FastMoves = "SW_039te";
    private const string FasterMoves = "SW_039t2e";
    private const string LudicrousSpeed = "SW_039t3_te";
    private static readonly GameTag ZergTag = (GameTag)3457;

    private static void Check(bool condition, string message) => Core2026Proof.Check(condition, "dh-batch: " + message);

    private static Game NewGame(string[] p1Deck = null, string[] p2Deck = null, string[] p1Hand = null,
        string[] p2Hand = null, string[] p1Board = null, string[] p2Board = null,
        CardClass p1Class = CardClass.DEMONHUNTER, CardClass p2Class = CardClass.MAGE, int seed = 41,
        bool history = true)
    {
        // With Shuffle=false the engine reverses configured lists, so the first configured card is drawn first.
        // Reverse both lists here to keep the proof's convention: deck arrays are listed bottom -> top (last = top).
        var deck1 = p1Deck ?? Enumerable.Repeat(Crocolisk, 20).ToArray();
        var deck2 = p2Deck ?? Enumerable.Repeat(Crocolisk, 20).ToArray();
        var config = new GameConfig
        {
            StartPlayer = 1,
            Player1HeroClass = p1Class,
            Player2HeroClass = p2Class,
            Player1Deck = deck1.Reverse().Select(Cards.FromId).ToList(),
            Player2Deck = deck2.Reverse().Select(Cards.FromId).ToList(),
            Shuffle = false,
            SkipMulligan = true,
            SkipCoin = true,
            Player1SkipOpeningDraws = true,
            Player2SkipOpeningDraws = true,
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

    private static string[] Repeat(string id, int count) => Enumerable.Repeat(id, count).ToArray();

    private static IPlayable InHand(Controller c, string id) => c.HandZone.First(x => x.Card.Id == id);

    private static IPlayable PlayToHand(Controller c, string id)
    {
        var entity = Entity.FromCard(c, Cards.FromId(id));
        c.HandZone.Add(entity);
        return entity;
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
            t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == card.Id
            && (target == null || t.Target?.Id == target.Id));
        Check(task != null && game.Process(task), "play card accepted: " + card.Card.Id);
    }

    private static void EndTurn(Game game, Controller c) =>
        Check(game.Process(EndTurnTask.Any(c)), "end turn accepted: " + c.Name);

    private static void Attack(Game game, Controller c, Minion attacker, ICharacter target) =>
        Check(game.Process(MinionAttackTask.Any(c, attacker, target)), "attack accepted: " + attacker.Card.Id);

    private static bool HasPlayOption(Controller c, IPlayable card) =>
        c.Options().Any(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == card.Id);

    private static bool HasAttackOption(Controller c, Minion attacker, ICharacter target) =>
        c.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == attacker.Id
            && t.Target?.Id == target.Id);

    private static bool HasAnyAttackOption(Controller c, Minion attacker) =>
        c.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == attacker.Id);

    private static bool HasActivateOption(Controller c, BoardObject location) =>
        c.Options().OfType<ActivateLocationTask>().Any(t => t.Source?.Id == location.Id);

    private static void ActivateLocation(Game game, Controller c, BoardObject location)
    {
        var task = c.Options().OfType<ActivateLocationTask>().SingleOrDefault(t => t.Source?.Id == location.Id);
        Check(task != null && game.Process(task), "location activation accepted: " + location.Card.Id);
    }

    private static PendingDecision Pending(Game game)
    {
        var pending = game.GetPendingDecisions();
        Check(pending.Count == 1, "exactly one pending decision: " + pending.Count);
        return pending[0];
    }

    private static IPlayable[] OfferedCards(Game game, PendingDecision decision) => decision.Options
        .Select(o => game.IdEntityDic[game.IdEntityDic[o.OptionId][DiscoverRealRules.BoundEntity]]).ToArray();

    private static void AnswerOption(Game game, PendingDecision decision, int index)
    {
        Check(index >= 0 && index < decision.Options.Count, "decision option in range");
        Check(game.TryAnswer(new DecisionAnswer(decision.Id, decision.ControllerId,
            new[] { decision.Options[index].OptionId }), out _), "decision answer accepted");
    }

    private static int CountAura(Controller c, string auraId) =>
        c.AppliedEnchantments?.Count(e => e.Card.Id == auraId) ?? 0;

    private static bool HasEnchant(IPlayable card, string id) =>
        card.AppliedEnchantments?.Any(e => e.Card.Id == id) == true;

    private static int EnchantCount(IPlayable card, string id) =>
        card.AppliedEnchantments?.Count(e => e.Card.Id == id) ?? 0;

    [GroupProof("dh-batch")]
    internal static void Run()
    {
        RunCase(Registration, "registration and Wild admission");
        RunCase(SigilDrawsAndDiscounts, "SW_041 extra draw, discount of the drawn card only, cost floor and expiry");
        RunCase(SigilStackingOverflowFatigue, "SW_041 stacking, overdraw, fatigue and opponent-turn cast");
        RunCase(SigilCloneAndSnapshot, "SW_041 snapshot and clone");
        RunCase(DisposeHeroAttack, "REV_507 hero Attack, weapon stacking and expiry");
        RunCase(DisposeHandChoice, "REV_507 choose one of three hand cards and shuffle it into the deck");
        RunCase(DisposeCloneAndSnapshot, "REV_507 snapshot and clone while the choice is pending");
        RunCase(PatchesBattlecry, "VAC_933 Battlecry shuffles six Parachutes and they are drawn and cast");
        RunCase(PatchesDrawEdges, "VAC_933t overdraw, full board, full hand and cast-when-drawn rules");
        RunCase(PatchesCloneAndSnapshot, "VAC_933 Parachute draw, snapshot and clone");
        RunCase(ZerglingBattlecry, "SC_010 Battlecry summons a fresh base 1/1 Zergling");
        RunCase(SpawningPoolActivationAndDeathrattle, "SC_000 activation, final-charge Deathrattle, Rush and expiry");
        RunCase(SpawningPoolDestroyedAndOverflow, "SC_000 destroyed early, hand overflow and Zerg-only scope");
        RunCase(SpawningPoolCloneAndSnapshot, "SC_000 aura, death and clone/snapshot");
        RunCase(ArannaSpellFatigueAndArmor, "VAC_501 own-turn spell and fatigue redirection, Armor ordering");
        RunCase(ArannaTurnScopeAndSilence, "VAC_501 opponent-turn scope, silenced and dead Aranna");
        RunCase(ArannaRandomEnemyAndCombat, "VAC_501 random enemy selection and combat retaliation");
        RunCase(ArannaCloneAndSnapshot, "VAC_501 snapshot and clone");
        RunCase(QuestlineStageOne, "SW_039 stage 1 progress, Fast Moves reward and draw-only scope");
        RunCase(QuestlineFasterMovesAndKurtrus, "SW_039 stage 2 upgrade, stage 3, pending Kurtrus and -4 draws");
        RunCase(QuestlineTurnResetAndOpponentTurn, "SW_039 turn reset, opponent-turn progress and turn-start draw");
        RunCase(QuestlineOverachievedCastsAndOverdraw, "SW_039 multi-draw overflow, Casts-When-Drawn and overdraw");
        RunCase(QuestlinePrePlayAndSnapshot, "SW_039 pre-play draws, stage 2 snapshot and clone");
        Console.WriteLine("PASS dh-batch: SW_041 REV_507 VAC_933 VAC_933t VAC_926t SC_000 SC_010 VAC_501 SW_039 registered and verified");
    }

    private static void RunCase(Action proof, string name)
    {
        try { proof(); }
        catch (Exception error) { throw new Exception("dh-batch/" + name + ": " + error.Message, error); }
    }

    // ------------------------------------------------------------------ registration

    private static void Registration()
    {
        Card sigil = Cards.FromId(Sigil);
        Check(sigil != null && sigil.AssetId == 64394 && sigil.Id == Sigil && sigil.Name == "Sigil of Alacrity",
            "SW_041 dbf 64394 and official name");
        Check(sigil.Type == CardType.SPELL && sigil.Class == CardClass.DEMONHUNTER && sigil.Rarity == Rarity.RARE
            && sigil.Cost == 1 && (int)sigil.Set == 1578 && sigil.Collectible && sigil[GameTag.SPELL_SCHOOL] == 6
            && sigil[SigilRules.Sigil] == 1 && sigil[GameTag.ELITE] == 0 && sigil[GameTag.MULTIPLE_CLASSES] == 0
            && sigil.Races.Count == 0
            && sigil.Text == "[x]At the start of your next\nturn, draw a card and\n_reduce its Cost by (1).",
            "SW_041 is the Demon Hunter rare 1-mana Shadow Sigil spell, STORMWIND");
        Check(sigil.Implemented && sigil.ExcludeFromLegacyRandomPools && sigil.Power?.PowerTask == null
            && sigil.Power?.Trigger is { Type: TriggerType.TURN_START, RemoveAfterTriggered: true }
            && sigil.Power.Trigger.SingleTask != null,
            "SW_041 implemented as a one-shot start-of-next-own-turn trigger");
        Check(WildCatalog.IsConstructed(Sigil) && !OfflinePoolPolicy.Load().IsStandard(sigil)
            && Cards.IsFormatLegal(sigil, FormatType.FT_WILD) && CardClassRules.IsAllowedInDeck(sigil, CardClass.DEMONHUNTER)
            && !CardClassRules.IsAllowedInDeck(sigil, CardClass.MAGE),
            "SW_041 Wild-constructed and legal for Demon Hunter only");

        Card feather = Cards.FromId(LightAsAFeather);
        Check(feather != null && feather.AssetId == 71167 && feather.Name == "Light as a Feather"
            && feather.Type == CardType.ENCHANTMENT && feather.Class == CardClass.DEMONHUNTER
            && feather.Rarity == Rarity.INVALID && (int)feather.Set == 1578 && !feather.Collectible
            && feather[GameTag.TAG_ONE_TURN_EFFECT] == 0 && feather.Races.Count == 0
            && feather.Text == "Costs (1) less.", "SW_041e2 轻盈如羽 is the permanent hand/deck cost enchantment");
        Check(feather.Implemented && feather.Power?.Enchant != null && !WildCatalog.IsConstructed(LightAsAFeather),
            "SW_041e2 implemented with a cost-reduction enchantment, not collectible");

        Card dispose = Cards.FromId(Dispose);
        Check(dispose != null && dispose.AssetId == 78117 && dispose.Name == "Dispose of Evidence",
            "REV_507 dbf 78117 and official name");
        Check(dispose.Type == CardType.SPELL && dispose.Class == CardClass.DEMONHUNTER && dispose.Rarity == Rarity.RARE
            && dispose.Cost == 0 && (int)dispose.Set == 1691 && dispose.Collectible && dispose[GameTag.SPELL_SCHOOL] == 0
            && dispose[GameTag.ELITE] == 0 && dispose[GameTag.MULTIPLE_CLASSES] == 0 && dispose.Races.Count == 0
            && dispose.Text == "Give your hero +3 Attack this turn. Pick from 3 cards in your hand to shuffle into your deck.",
            "REV_507 is the Demon Hunter rare 0-mana spell, REVENDRETH");
        Check(dispose.Implemented && dispose.ExcludeFromLegacyRandomPools && dispose.Power?.PowerTask != null,
            "REV_507 implemented with its suspendable hand choice");
        Check(WildCatalog.IsConstructed(Dispose) && !OfflinePoolPolicy.Load().IsStandard(dispose)
            && Cards.IsFormatLegal(dispose, FormatType.FT_WILD) && CardClassRules.IsAllowedInDeck(dispose, CardClass.DEMONHUNTER)
            && !CardClassRules.IsAllowedInDeck(dispose, CardClass.MAGE),
            "REV_507 Wild-constructed and legal for Demon Hunter only");

        Card disposeAttack = Cards.FromId(DisposeAttack);
        Check(disposeAttack != null && disposeAttack.AssetId == 78187 && disposeAttack.Name == "Dispose of Evidence"
            && disposeAttack.Type == CardType.ENCHANTMENT && disposeAttack.Class == CardClass.DEMONHUNTER
            && disposeAttack.Rarity == Rarity.INVALID && (int)disposeAttack.Set == 1691 && !disposeAttack.Collectible
            && disposeAttack.Text == "+3 Attack this turn." && disposeAttack[GameTag.TAG_ONE_TURN_EFFECT] == 1
            && disposeAttack.Races.Count == 0, "REV_507e is the one-turn +3 Attack enchantment");
        Check(disposeAttack.Implemented && disposeAttack.Power?.Enchant is { IsOneTurnEffect: true }
            && !WildCatalog.IsConstructed(DisposeAttack), "REV_507e implemented as a one-turn Attack buff");

        Card patches = Cards.FromId(Patches);
        Check(patches != null && patches.AssetId == 106620 && patches.Name == "Patches the Pilot",
            "VAC_933 dbf 106620 and official name");
        Check(patches.Type == CardType.MINION && patches.Class == CardClass.DEMONHUNTER
            && patches.Rarity == Rarity.LEGENDARY && patches.Cost == 1 && patches.ATK == 1 && patches.Health == 1
            && (int)patches.Set == 1905 && patches.Collectible && patches[GameTag.ELITE] == 1
            && patches[GameTag.BATTLECRY] == 1 && patches.Races.Count == 2
            && patches.IsRace(Race.DEMON) && patches.IsRace(Race.PIRATE)
            && patches.Text == "[x]<b>Battlecry:</b> Shuffle six\nParachutes into your deck\nthat summon a 1/1 Pirate\n_____with <b>Charge</b> when drawn.___",
            "VAC_933 is the Demon Hunter legendary 1-mana 1/1 Demon/Pirate with Battlecry, ISLAND_VACATION");
        Check(patches.Implemented && patches.ExcludeFromLegacyRandomPools && patches.Power?.PowerTask != null
            && WildCatalog.IsConstructed(Patches) && !OfflinePoolPolicy.Load().IsStandard(patches)
            && Cards.IsFormatLegal(patches, FormatType.FT_WILD) && CardClassRules.IsAllowedInDeck(patches, CardClass.DEMONHUNTER),
            "VAC_933 implemented, Wild-constructed, legal for Demon Hunter, not Standard");

        Card parachute = Cards.FromId(Parachute);
        Check(parachute != null && parachute.AssetId == 106621 && parachute.Name == "Parachute"
            && parachute.Type == CardType.SPELL && parachute.Class == CardClass.DEMONHUNTER
            && parachute.Rarity == Rarity.INVALID && parachute.Cost == 1 && parachute.ATK == 1 && parachute.Health == 1
            && (int)parachute.Set == 1905 && !parachute.Collectible && parachute[GameTag.ELITE] == 1
            && parachute[GameTag.CASTSWHENDRAWN] == 1 && parachute.Races.Count == 0
            && parachute.Text == "<b>Casts When Drawn</b>\nSummon a 1/1 Pirate with <b>Charge</b>.",
            "VAC_933t 降落伞 is the uncollectible Casts-When-Drawn Parachute spell");
        Check(parachute.Implemented && parachute.ExcludeFromLegacyRandomPools && parachute.Power?.TopdeckTask != null
            && parachute.Power?.PowerTask != null && !WildCatalog.IsConstructed(Parachute),
            "VAC_933t implemented as a when-drawn cast, excluded from constructed pools");

        Card pirate = Cards.FromId(FallingIllidari);
        Check(pirate != null && pirate.AssetId == 107830 && pirate.Name == "Falling Illidari"
            && pirate.Type == CardType.MINION && pirate.Class == CardClass.DEMONHUNTER
            && pirate.Rarity == Rarity.INVALID && pirate.Cost == 1 && pirate.ATK == 1 && pirate.Health == 1
            && (int)pirate.Set == 1905 && !pirate.Collectible && pirate[GameTag.ELITE] == 0
            && pirate[GameTag.CHARGE] == 1 && pirate.Races.Count == 1 && pirate.IsRace(Race.PIRATE)
            && pirate.Text == "<b>Charge</b>", "VAC_926t 坠落的伊利达雷 is the 1/1 Pirate with Charge token");
        Check(pirate.Implemented && pirate.ExcludeFromLegacyRandomPools && pirate.Power != null
            && !WildCatalog.IsConstructed(FallingIllidari), "VAC_926t implemented as a non-collectible token");

        Card pool = Cards.FromId(Pool);
        Check(pool != null && pool.AssetId == 112799 && pool.Name == "Spawning Pool"
            && pool.Type == CardType.LOCATION && pool.Class == CardClass.INVALID && pool.Rarity == Rarity.COMMON
            && pool.Cost == 1 && pool.Health == 2 && (int)pool.Set == 1935 && pool.Collectible
            && pool[GameTag.DEATHRATTLE] == 1 && pool[GameTag.MULTIPLE_CLASSES] == 8453 && pool[ZergTag] == 1
            && pool[GameTag.ELITE] == 0 && pool.Races.Count == 0
            && pool.Text == "[x]Get a 1/1 Zergling.\n<b>Deathrattle:</b> Your Zerg\nminions have <b>Rush</b>\nthis turn.",
            "SC_000 is the multi-class DK/Hunter/Warlock/DH common 1-mana 2-durability Zerg Location, SPACE");
        Check(pool.Implemented && pool.ExcludeFromLegacyRandomPools && pool.Power?.LocationActivation != null
            && pool.Power?.DeathrattleTask != null, "SC_000 implemented with its activation and Deathrattle");
        Check(CardClassRules.IsAllowedInDeck(pool, CardClass.DEMONHUNTER) && CardClassRules.IsAllowedInDeck(pool, CardClass.DEATHKNIGHT)
            && CardClassRules.IsAllowedInDeck(pool, CardClass.HUNTER) && CardClassRules.IsAllowedInDeck(pool, CardClass.WARLOCK)
            && !CardClassRules.IsAllowedInDeck(pool, CardClass.MAGE) && !CardClassRules.IsAllowedInDeck(pool, CardClass.PRIEST),
            "SC_000 class mask 8453 admits DK/Hunter/Warlock/Demon Hunter only");
        Check(WildCatalog.IsConstructed(Pool) && !OfflinePoolPolicy.Load().IsStandard(pool)
            && Cards.IsFormatLegal(pool, FormatType.FT_WILD), "SC_000 Wild-constructed, legal, not Standard");

        Card zergling = Cards.FromId(Zergling);
        Check(zergling != null && zergling.AssetId == 112867 && zergling.Name == "Zergling"
            && zergling.Type == CardType.MINION && zergling.Class == CardClass.INVALID && zergling.Rarity == Rarity.RARE
            && zergling.Cost == 1 && zergling.ATK == 1 && zergling.Health == 1 && (int)zergling.Set == 1935
            && zergling.Collectible && zergling[GameTag.BATTLECRY] == 1 && zergling[GameTag.MULTIPLE_CLASSES] == 8453
            && zergling[ZergTag] == 1 && zergling[GameTag.ELITE] == 0 && zergling.Races.Count == 0
            && zergling.Text == "<b>Battlecry:</b> Summon a\n1/1 Zergling.",
            "SC_010 is the multi-class DK/Hunter/Warlock/DH rare 1-mana 1/1 Zerg minion, SPACE");
        Check(zergling.Implemented && zergling.ExcludeFromLegacyRandomPools && zergling.Power?.PowerTask != null,
            "SC_010 implemented with its Battlecry");
        Check(CardClassRules.IsAllowedInDeck(zergling, CardClass.DEMONHUNTER) && CardClassRules.IsAllowedInDeck(zergling, CardClass.DEATHKNIGHT)
            && CardClassRules.IsAllowedInDeck(zergling, CardClass.HUNTER) && CardClassRules.IsAllowedInDeck(zergling, CardClass.WARLOCK)
            && !CardClassRules.IsAllowedInDeck(zergling, CardClass.MAGE) && !CardClassRules.IsAllowedInDeck(zergling, CardClass.PALADIN),
            "SC_010 class mask 8453 admits DK/Hunter/Warlock/Demon Hunter only");
        Check(WildCatalog.IsConstructed(Zergling) && !OfflinePoolPolicy.Load().IsStandard(zergling)
            && Cards.IsFormatLegal(zergling, FormatType.FT_WILD), "SC_010 Wild-constructed, legal, not Standard");

        Card rush = Cards.FromId(ZergRush);
        Check(rush != null && rush.AssetId == 112803 && rush.Name == "Zerg Rush" && rush.Type == CardType.ENCHANTMENT
            && rush.Class == CardClass.NEUTRAL && rush.Rarity == Rarity.INVALID && (int)rush.Set == 1935
            && !rush.Collectible && rush[GameTag.AURA] == 1 && rush[GameTag.TAG_ONE_TURN_EFFECT] == 1
            && rush.Races.Count == 0 && rush.Text == "Your Zerg minions have <b>Rush</b> this turn.",
            "SC_000te 虫族速推 is the one-turn player aura");
        Check(rush.Implemented && rush.Power?.Aura != null && !WildCatalog.IsConstructed(ZergRush),
            "SC_000te implemented as a player aura, not collectible");
        Card rushGranted = Cards.FromId(ZergRushGranted);
        Check(rushGranted != null && rushGranted.AssetId == 113656 && rushGranted.Name == "Zerg Rush!"
            && rushGranted.Type == CardType.ENCHANTMENT && rushGranted.Class == CardClass.NEUTRAL
            && rushGranted.Rarity == Rarity.INVALID && (int)rushGranted.Set == 1935 && !rushGranted.Collectible
            && rushGranted[GameTag.TAG_ONE_TURN_EFFECT] == 0 && rushGranted.Races.Count == 0
            && rushGranted.Text == "Granted <b>Rush</b> this turn from Spawning Pool.",
            "SC_000te2 虫族速推！ is the per-minion Rush enchantment");
        Check(rushGranted.Implemented && rushGranted.Power?.Enchant != null && !WildCatalog.IsConstructed(ZergRushGranted),
            "SC_000te2 implemented as a Rush enchantment, not collectible");

        Card aranna = Cards.FromId(Aranna);
        Check(aranna != null && aranna.AssetId == 105540 && aranna.Name == "Aranna, Thrill Seeker",
            "VAC_501 dbf 105540 and official name");
        Check(aranna.Type == CardType.MINION && aranna.Class == CardClass.DEMONHUNTER && aranna.Rarity == Rarity.LEGENDARY
            && aranna.Cost == 5 && aranna.ATK == 5 && aranna.Health == 6 && (int)aranna.Set == 1905 && aranna.Collectible
            && aranna[GameTag.ELITE] == 1 && aranna[GameTag.TRIGGER_VISUAL] == 1 && aranna[GameTag.MULTIPLE_CLASSES] == 0
            && aranna.Races.Count == 0
            && aranna.Text == "[x]<b>Priest Tourist</b>\nDamage your hero takes\non your turn is redirected\nto a random enemy.",
            "VAC_501 is the Demon Hunter legendary 5-mana 5/6 minion with a triggered visual, ISLAND_VACATION");
        Check(aranna.Implemented && aranna.ExcludeFromLegacyRandomPools
            && aranna.Power?.Trigger is { Type: TriggerType.PREDAMAGE, TriggerSource: TriggerSource.HERO }
            && aranna.Power.Trigger.SingleTask is FuncNumberTask,
            "VAC_501 implemented as a hero pre-damage redirection trigger");
        Check(WildCatalog.IsConstructed(Aranna) && !OfflinePoolPolicy.Load().IsStandard(aranna)
            && Cards.IsFormatLegal(aranna, FormatType.FT_WILD) && CardClassRules.IsAllowedInDeck(aranna, CardClass.DEMONHUNTER)
            && !CardClassRules.IsAllowedInDeck(aranna, CardClass.MAGE),
            "VAC_501 Wild-constructed, legal for Demon Hunter only, not Standard");

        // SW_039 一决胜负 / 汲取动力 / 关闭传送门 / 屠魔者库尔特鲁斯 and the three draw-cost enchantments.
        // Engine facts (violet-hold-2026-09, build 37.0) still print Draw 4/5/5 and carry progress-total 4/5/5;
        // official 37.2.0.258741 prints Draw 5/6/6 and the QuestDefinitions below require 5/6/6.
        Card finalShowdown = Cards.FromId(FinalShowdown);
        Check(finalShowdown != null && finalShowdown.AssetId == 64375 && finalShowdown.Name == "Final Showdown"
            && finalShowdown.Type == CardType.SPELL && finalShowdown.Class == CardClass.DEMONHUNTER
            && finalShowdown.Rarity == Rarity.LEGENDARY && finalShowdown.Cost == 1 && (int)finalShowdown.Set == 1578
            && finalShowdown.Collectible && finalShowdown[GameTag.ELITE] == 1
            && finalShowdown[QuestRules.QuestlineTag] == 1 && finalShowdown[GameTag.QUEST] == 0
            && finalShowdown.IsQuest && finalShowdown[GameTag.QUEST_PROGRESS_TOTAL] == 4
            && finalShowdown[GameTag.QUEST_REWARD_DATABASE_ID] == 64376 && finalShowdown[(GameTag)1993] == 1
            && finalShowdown.Text == "<b>Questline:</b> Draw 4 cards in one turn. <b>Reward:</b> Reduce the Cost of the cards drawn by (1).",
            "SW_039 is the Demon Hunter legendary 1-mana Questline stage 1, STORMWIND (frozen 37.0 facts print Draw 4)");
        Check(finalShowdown.Implemented && finalShowdown.ExcludeFromLegacyRandomPools
            && finalShowdown.Power?.Trigger is { Type: TriggerType.TURN_END, EitherTurn: true }
            && QuestDefinition.TryGet(64375, out var finalDefinition) && finalDefinition.RequiredProgress == 5,
            "SW_039 implemented with official 37.2 requirement 5 and an every-turn progress reset");
        Check(WildCatalog.IsConstructed(FinalShowdown) && !OfflinePoolPolicy.Load().IsStandard(finalShowdown)
            && Cards.IsFormatLegal(finalShowdown, FormatType.FT_WILD)
            && CardClassRules.IsAllowedInDeck(finalShowdown, CardClass.DEMONHUNTER)
            && !CardClassRules.IsAllowedInDeck(finalShowdown, CardClass.MAGE),
            "SW_039 Wild-constructed and legal for Demon Hunter only");

        Card gainMomentum = Cards.FromId(GainMomentum);
        Check(gainMomentum != null && gainMomentum.AssetId == 64376 && gainMomentum.Name == "Gain Momentum"
            && gainMomentum.Type == CardType.SPELL && gainMomentum.Class == CardClass.DEMONHUNTER
            && gainMomentum.Rarity == Rarity.LEGENDARY && gainMomentum.Cost == 1 && (int)gainMomentum.Set == 1578
            && !gainMomentum.Collectible && gainMomentum[GameTag.ELITE] == 1
            && gainMomentum[QuestRules.QuestlineTag] == 1 && gainMomentum.IsQuest
            && gainMomentum[GameTag.HIDE_COST] == 1 && gainMomentum[GameTag.QUEST_PROGRESS_TOTAL] == 5
            && gainMomentum[GameTag.QUEST_REWARD_DATABASE_ID] == 65243 && gainMomentum[(GameTag)1993] == 2
            && gainMomentum.Text == "<b>Questline:</b> Draw 5 cards in one turn. <b>Reward:</b> Reduce the Cost of the cards drawn by (1).",
            "SW_039t Gain Momentum is Questline stage 2 (frozen facts print Draw 5)");
        Check(gainMomentum.Implemented && gainMomentum.ExcludeFromLegacyRandomPools
            && gainMomentum.Power?.Trigger is { Type: TriggerType.TURN_END, EitherTurn: true }
            && QuestDefinition.TryGet(64376, out var momentumDefinition) && momentumDefinition.RequiredProgress == 6
            && !WildCatalog.IsConstructed(GainMomentum),
            "SW_039t implemented with official 37.2 requirement 6, not collectible");

        Card closePortal = Cards.FromId(CloseThePortal);
        Check(closePortal != null && closePortal.AssetId == 65243 && closePortal.Name == "Close the Portal"
            && closePortal.Type == CardType.SPELL && closePortal.Class == CardClass.DEMONHUNTER
            && closePortal.Rarity == Rarity.LEGENDARY && closePortal.Cost == 1 && (int)closePortal.Set == 1578
            && !closePortal.Collectible && closePortal[GameTag.ELITE] == 1
            && closePortal[QuestRules.QuestlineTag] == 1 && closePortal.IsQuest
            && closePortal[GameTag.HIDE_COST] == 1 && closePortal[GameTag.QUEST_PROGRESS_TOTAL] == 5
            && closePortal[GameTag.QUEST_REWARD_DATABASE_ID] == 67541 && closePortal[(GameTag)1993] == 3
            && closePortal[(GameTag)4297] == 1
            && closePortal.Text == "<b>Questline:</b> Draw 5 cards in one turn.\n<b>Reward:</b> Demonslayer Kurtrus.",
            "SW_039t3 Close the Portal is Questline stage 3 (frozen facts print Draw 5)");
        Check(closePortal.Implemented && closePortal.ExcludeFromLegacyRandomPools
            && closePortal.Power?.Trigger is { Type: TriggerType.TURN_END, EitherTurn: true }
            && QuestDefinition.TryGet(65243, out var portalDefinition) && portalDefinition.RequiredProgress == 6
            && portalDefinition.RewardKind == QuestRewardKind.CardToHand
            && portalDefinition.RewardCardId == DemonslayerKurtrus && !WildCatalog.IsConstructed(CloseThePortal),
            "SW_039t3 implemented with official 37.2 requirement 6 and Kurtrus as its card reward");

        Card kurtrus = Cards.FromId(DemonslayerKurtrus);
        Check(kurtrus != null && kurtrus.AssetId == 67541 && kurtrus.Name == "Demonslayer Kurtrus"
            && kurtrus.Type == CardType.MINION && kurtrus.Class == CardClass.DEMONHUNTER
            && kurtrus.Rarity == Rarity.INVALID && kurtrus.Cost == 5 && kurtrus.ATK == 7 && kurtrus.Health == 7
            && (int)kurtrus.Set == 1578 && !kurtrus.Collectible && kurtrus[GameTag.ELITE] == 1
            && kurtrus[GameTag.BATTLECRY] == 1 && kurtrus.Races.Count == 0
            && kurtrus.Text == "<b>Battlecry:</b> For the rest of the game, cards you draw cost (2) less.",
            "Demonslayer Kurtrus is the 5-mana 7/7 Battlecry reward minion");
        Check(kurtrus.Implemented && kurtrus.ExcludeFromLegacyRandomPools && kurtrus.Power?.PowerTask != null
            && !WildCatalog.IsConstructed(DemonslayerKurtrus), "Kurtrus implemented, not collectible");

        Card fastMoves = Cards.FromId(FastMoves);
        Check(fastMoves != null && fastMoves.AssetId == 65244 && fastMoves.Name == "Fast Moves"
            && fastMoves.Type == CardType.ENCHANTMENT && fastMoves.Class == CardClass.NEUTRAL
            && fastMoves.Rarity == Rarity.INVALID && (int)fastMoves.Set == 1578 && !fastMoves.Collectible
            && fastMoves[GameTag.TAG_ONE_TURN_EFFECT] == 0 && fastMoves.Races.Count == 0
            && fastMoves.Text == "Costs (1) less.", "SW_039te Fast Moves is the permanent cost (1) less enchantment");
        Check(fastMoves.Implemented && fastMoves.Power?.Enchant != null && !WildCatalog.IsConstructed(FastMoves),
            "SW_039te implemented with a cost enchantment");
        Card fasterMoves = Cards.FromId(FasterMoves);
        Check(fasterMoves != null && fasterMoves.AssetId == 64796 && fasterMoves.Name == "Faster Moves"
            && fasterMoves.Type == CardType.ENCHANTMENT && fasterMoves.Class == CardClass.DEMONHUNTER
            && fasterMoves.Rarity == Rarity.INVALID && (int)fasterMoves.Set == 1578 && !fasterMoves.Collectible
            && fasterMoves[GameTag.ENCHANTMENT_INVISIBLE] == 1 && fasterMoves.Races.Count == 0
            && fasterMoves.Text == "Costs (2) less.", "SW_039t2e Faster Moves is the permanent cost (2) less enchantment");
        Check(fasterMoves.Implemented && fasterMoves.Power?.Enchant != null && !WildCatalog.IsConstructed(FasterMoves),
            "SW_039t2e implemented with a cost enchantment");
        Card ludicrousSpeed = Cards.FromId(LudicrousSpeed);
        Check(ludicrousSpeed != null && ludicrousSpeed.AssetId == 67557 && ludicrousSpeed.Name == "Ludicrous Speed"
            && ludicrousSpeed.Type == CardType.ENCHANTMENT && ludicrousSpeed.Class == CardClass.NEUTRAL
            && ludicrousSpeed.Rarity == Rarity.INVALID && (int)ludicrousSpeed.Set == 1578 && !ludicrousSpeed.Collectible
            && ludicrousSpeed[GameTag.TRIGGER_VISUAL] == 1 && ludicrousSpeed.Races.Count == 0
            && ludicrousSpeed.Text == "Costs (2) less.", "SW_039t3_te Ludicrous Speed is the permanent cost (2) less enchantment");
        Check(ludicrousSpeed.Implemented && ludicrousSpeed.Power?.Enchant != null && !WildCatalog.IsConstructed(LudicrousSpeed),
            "SW_039t3_te implemented with a cost enchantment");

        // The whole token-demon-hunter-legend sample deck must be executable, not only this batch's cards.
        string[] sampleDeck =
        {
            "ULD_003", FinalShowdown, Sigil, Dispose, "MAW_014", "DEEP_014", Aranna, Patches, "GDB_142",
            "TIME_020", "TIME_020t1", "TIME_020t2", "BT_427", "BT_753", "SCH_702", "SW_037", "YOG_401",
            Pool, Zergling, "CATA_526", "JAIL_206"
        };
        string[] unimplemented = sampleDeck.Where(id => Cards.FromId(id)?.Implemented != true).ToArray();
        Check(unimplemented.Length == 0, "every token-demon-hunter-legend sample-deck card is implemented: missing="
            + string.Join(",", unimplemented));
    }

    // ------------------------------------------------------------------ SW_041 敏捷咒符

    private static void SigilDrawsAndDiscounts()
    {
        // Deck is listed bottom -> top. The opening turn draw takes the top CS2_120; the next cards are Yeti (4),
        // Crocolisk (2), Boar (1). SkipMulligan/opening draws are off, so only the normal turn draw was dealt.
        var game = NewGame(p1Hand: new[] { Sigil, Crocolisk },
            p1Deck: new[] { Crocolisk, Boar, Crocolisk, Yeti, Crocolisk },
            p2Hand: new[] { Crocolisk }, p2Deck: Repeat(Crocolisk, 10));
        var p1 = game.Player1;
        var p2 = game.Player2;
        Check(p1.HandZone.Count == 3 && p1.DeckZone.Count == 4, "fixture: opening hand, turn draw and four deck cards");
        var sigil = InHand(p1, Sigil);
        var held = InHand(p1, Crocolisk);
        Check(held.Cost == 2, "fixture: held Crocolisk costs 2");
        PlayCard(game, p1, sigil, mana: 1);
        Check(p1.UsedMana == 1 && sigil.Zone == p1.SecretZone && p1.SecretZone.OccupiedSecretSlots == 1
            && sigil.ActivatedTrigger?.IsActive == true && sigil.ActivatedTrigger.Type == TriggerType.TURN_START
            && p1.HandZone.Count == 2 && p1.DeckZone.Count == 4 && !p1.GraveyardZone.Contains(sigil),
            "the sigil waits armed in the SECRET zone without drawing immediately");

        // The opponent's turn does not trigger our sigil.
        EndTurn(game, p1);
        Check(p1.HandZone.Count == 2 && p1.DeckZone.Count == 4 && sigil.Zone == p1.SecretZone,
            "the opponent's turn does not trigger the sigil");

        // Our next turn: the sigil draws Yeti first and discounts it 4 -> 3, then the normal turn draw is Crocolisk at 2.
        EndTurn(game, p2);
        var discounted = p1.HandZone.Single(c => c.Card.Id == Yeti);
        var normalDrawn = p1.HandZone.Where(c => c.Card.Id == Crocolisk).ToArray();
        Check(p1.HandZone.Count == 4 && p1.DeckZone.Count == 2 && p1.SecretZone.OccupiedSecretSlots == 0
            && sigil.Zone == p1.GraveyardZone && p1.GraveyardZone.Contains(sigil),
            "next own turn draws one extra card plus the normal card and retires the sigil: hand=" + p1.HandZone.Count
            + " deck=" + p1.DeckZone.Count);
        Check(discounted.Cost == 3 && discounted[GameTag.COST] == 3 && HasEnchant(discounted, LightAsAFeather)
            && EnchantCount(discounted, LightAsAFeather) == 1,
            "the card drawn by the sigil costs (1) less and carries Light as a Feather: " + discounted.Cost);
        Check(normalDrawn.Length == 3 && normalDrawn.All(c => c.Cost == 2 && !HasEnchant(c, LightAsAFeather))
            && normalDrawn.Any(c => c.Id == held.Id),
            "the normal turn draw and cards already in hand are not discounted: "
            + string.Join(",", normalDrawn.Select(c => c.Card.Id + ":" + c.Cost + ":" + HasEnchant(c, LightAsAFeather)))
            + " held=" + held.Id + ":" + held.Cost + ":" + held.Zone);
        Check(p1.HandZone.Count(c => c.Card.Id == Boar) == 0, "the Boar below the top is still in the deck");

        // The discount persists in hand through later turns; the following turn's normal draw is not discounted.
        EndTurn(game, p1);
        Check(discounted.Zone == p1.HandZone && discounted.Cost == 3 && HasEnchant(discounted, LightAsAFeather),
            "the discount persists after the turn ends: " + discounted.Cost);
        EndTurn(game, p2);
        var boar = InHand(p1, Boar);
        Check(boar.Cost == 1 && !HasEnchant(boar, LightAsAFeather) && discounted.Cost == 3,
            "a later normal draw is not discounted and the earlier discount stays: boar=" + boar.Cost + " yeti=" + discounted.Cost);

        // A 1-cost card drawn by the sigil floors at 0 and can be played for 0 mana.
        var floorGame = NewGame(p1Hand: new[] { Sigil }, p1Deck: new[] { Crocolisk, Crocolisk, Boar, Crocolisk },
            p2Hand: new[] { Crocolisk }, p2Deck: Repeat(Crocolisk, 10));
        var f1 = floorGame.Player1;
        PlayCard(floorGame, f1, InHand(f1, Sigil), mana: 1);
        EndTurn(floorGame, f1);
        EndTurn(floorGame, floorGame.Player2);
        var free = InHand(f1, Boar);
        Check(free.Cost == 0 && free[GameTag.COST] == 0 && HasEnchant(free, LightAsAFeather),
            "a 1-cost drawn card is reduced to 0, never below: " + free.Cost);
        GiveMana(f1, 10);
        f1.UsedMana = 0;
        var playFree = f1.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == free.Id);
        Check(playFree != null && floorGame.Process(playFree) && f1.UsedMana == 0 && free.Zone == f1.BoardZone,
            "the discounted 0-cost card is played without spending mana");
    }

    private static void SigilStackingOverflowFatigue()
    {
        // Two copies each schedule their own extra draw; each sigil discounts the card it drew.
        var stacked = NewGame(p1Hand: new[] { Sigil, Sigil, Crocolisk },
            p1Deck: new[] { Crocolisk, Crocolisk, Crocolisk, Crocolisk, Yeti, Yeti, Crocolisk },
            p2Deck: Repeat(Crocolisk, 10));
        var s1 = stacked.Player1;
        Check(s1.HandZone.Count == 4 && s1.DeckZone.Count == 6, "fixture: two sigils, two held Crocolisks and six deck cards");
        PlayCard(stacked, s1, s1.HandZone.First(c => c.Card.Id == Sigil));
        PlayCard(stacked, s1, s1.HandZone.First(c => c.Card.Id == Sigil));
        Check(s1.SecretZone.OccupiedSecretSlots == 2 && s1.HandZone.Count == 2 && s1.DeckZone.Count == 6,
            "two sigils wait independently: secret=" + s1.SecretZone.OccupiedSecretSlots);
        EndTurn(stacked, s1);
        EndTurn(stacked, stacked.Player2);
        var yetis = s1.HandZone.Where(c => c.Card.Id == Yeti).ToArray();
        var drawn = s1.HandZone.Where(c => c.Card.Id == Crocolisk).ToArray();
        Check(s1.HandZone.Count == 5 && s1.DeckZone.Count == 3 && s1.SecretZone.OccupiedSecretSlots == 0
            && s1.GraveyardZone.Count(c => c.Card.Id == Sigil) == 2,
            "two sigils draw 2 extra cards plus the normal card: hand=" + s1.HandZone.Count + " deck=" + s1.DeckZone.Count);
        Check(yetis.Length == 2 && yetis.All(c => c.Cost == 3 && HasEnchant(c, LightAsAFeather))
            && drawn.Length == 3 && drawn.All(c => c.Cost == 2 && !HasEnchant(c, LightAsAFeather)),
            "each sigil discounted its own Yeti; the three Crocolisks stay at 2");
        EndTurn(stacked, s1);
        EndTurn(stacked, stacked.Player2);
        Check(s1.HandZone.Count == 6 && s1.HandZone.Count(c => c.Card.Id == Crocolisk) == 4 && s1.DeckZone.Count == 2
            && s1.HandZone.Where(c => c.Card.Id == Crocolisk).All(c => c.Cost == 2),
            "after both sigils fire only the normal draw remains and is undiscounted");

        // Hand overflow at the sigil draw: the extra draw is burned without a discount, the normal draw is burned too.
        var overflow = NewGame(p1Hand: new[] { Sigil }.Concat(Enumerable.Repeat(Crocolisk, 8)).ToArray(),
            p1Deck: Repeat(Yeti, 6), p2Deck: Repeat(Crocolisk, 10));
        var o1 = overflow.Player1;
        Check(o1.HandZone.Count == 10 && o1.DeckZone.Count == 5, "fixture: full hand and five deck cards");
        PlayCard(overflow, o1, InHand(o1, Sigil), mana: 1);
        Check(o1.HandZone.Count == 9 && o1.DeckZone.Count == 5, "fixture: sigil cast, nine cards in hand");
        PlayToHand(o1, Crocolisk); // refill to ten after the cast
        Check(o1.HandZone.Count == 10, "fixture: hand refilled to ten");
        EndTurn(overflow, o1);
        EndTurn(overflow, overflow.Player2);
        Check(o1.HandZone.Count == 10 && o1.DeckZone.Count == 3 && o1.SecretZone.OccupiedSecretSlots == 0
            && o1.GraveyardZone.Count(c => c.Card.Id == Yeti) == 2 && o1.GraveyardZone.Count(c => c.Card.Id == Sigil) == 1,
            "both draws are burned, the sigil retires and nothing was discounted: hand=" + o1.HandZone.Count
            + " deck=" + o1.DeckZone.Count + " burned=" + o1.GraveyardZone.Count(c => c.Card.Id == Yeti));
        Check(o1.HandZone.All(c => !HasEnchant(c, LightAsAFeather)) && o1.GraveyardZone.All(c => !HasEnchant(c, LightAsAFeather)),
            "an overdrawn card cannot be discounted");

        // Nine cards in hand at the sigil draw: the sigil's card enters as the tenth and is discounted; the normal draw burns.
        var tenth = NewGame(p1Hand: new[] { Sigil }.Concat(Enumerable.Repeat(Crocolisk, 8)).ToArray(),
            p1Deck: new[] { Crocolisk, Crocolisk, Yeti, Crocolisk }, p2Deck: Repeat(Crocolisk, 10));
        var t1 = tenth.Player1;
        Check(t1.HandZone.Count == 10 && t1.DeckZone.Count == 3, "fixture: full hand, top card Yeti under the opening draw");
        PlayCard(tenth, t1, InHand(t1, Sigil), mana: 1);
        EndTurn(tenth, t1);
        EndTurn(tenth, tenth.Player2);
        var tenthYeti = InHand(t1, Yeti);
        Check(t1.HandZone.Count == 10 && t1.DeckZone.Count == 1 && tenthYeti.Cost == 3
            && HasEnchant(tenthYeti, LightAsAFeather) && t1.GraveyardZone.Count(c => c.Card.Id == Crocolisk) == 1,
            "the sigil draw fills the tenth slot with a discounted card and the normal draw is burned: yeti=" + tenthYeti.Cost
            + " hand=" + t1.HandZone.Count + " deck=" + t1.DeckZone.Count);

        // Fatigue: an empty deck takes fatigue for the sigil draw and again for the normal draw; no card is discounted.
        var fatigue = NewGame(p1Hand: new[] { Sigil }, p1Deck: new[] { Crocolisk },
            p2Deck: Repeat(Crocolisk, 10));
        var f1 = fatigue.Player1;
        Check(f1.HandZone.Count == 2 && f1.DeckZone.Count == 0, "fixture: the opening draw exhausted the deck");
        PlayCard(fatigue, f1, InHand(f1, Sigil), mana: 1);
        EndTurn(fatigue, f1);
        EndTurn(fatigue, fatigue.Player2);
        Check(f1.HandZone.Count == 1 && f1.DeckZone.Count == 0 && f1.Hero.Health == 27
            && f1.SecretZone.OccupiedSecretSlots == 0 && f1.GraveyardZone.Count(c => c.Card.Id == Sigil) == 1,
            "empty deck: fatigue 1 + 2, the sigil retires: health=" + f1.Hero.Health);
        Check(f1.HandZone.All(c => !HasEnchant(c, LightAsAFeather)), "fatigue creates no discounted card");

        // Auto-cast during the opponent's turn: arms in our SECRET zone and fires at our next turn start, not theirs.
        var opp = NewGame(p1Hand: new[] { Sigil, Crocolisk },
            p1Deck: new[] { Crocolisk, Crocolisk, Crocolisk, Crocolisk, Yeti, Crocolisk },
            p2Hand: new[] { Crocolisk }, p2Deck: Repeat(Crocolisk, 10));
        var op1 = opp.Player1;
        var op2 = opp.Player2;
        EndTurn(opp, op1);
        var oppSigil = InHand(op1, Sigil);
        int handBefore = op1.HandZone.Count;
        Generic.CastSpell(op1, opp, (Spell)oppSigil, null, 0);
        Check(oppSigil.Zone == op1.SecretZone && op1.SecretZone.OccupiedSecretSlots == 1
            && op1.HandZone.Count == handBefore - 1 && op1.DeckZone.Count == 5,
            "the sigil armed during the opponent's turn waits for our next turn");
        EndTurn(opp, op2);
        var oppYeti = InHand(op1, Yeti);
        Check(oppYeti.Cost == 3 && HasEnchant(oppYeti, LightAsAFeather) && op1.HandZone.Count == handBefore - 1 + 2
            && op1.DeckZone.Count == 3 && op1.SecretZone.OccupiedSecretSlots == 0 && oppSigil.Zone == op1.GraveyardZone,
            "our next turn draws the discounted card and the normal card: yeti=" + oppYeti.Cost
            + " hand=" + op1.HandZone.Count + " deck=" + op1.DeckZone.Count);
        EndTurn(opp, op1);
        EndTurn(opp, op2);
        Check(op1.HandZone.Count == handBefore - 1 + 3 && op1.DeckZone.Count == 2 && op1.HandZone.Count(c => c.Card.Id == Crocolisk) >= 1,
            "no later turn draws extra cards");
    }

    private static void SigilCloneAndSnapshot()
    {
        var game = NewGame(p1Hand: new[] { Sigil }, p1Deck: new[] { Crocolisk, Boar, Yeti, Crocolisk },
            p2Deck: Repeat(Crocolisk, 10));
        var p1 = game.Player1;
        PlayCard(game, p1, InHand(p1, Sigil), mana: 1);
        Check(p1.SecretZone.OccupiedSecretSlots == 1 && p1.DeckZone.Count == 3 && p1.HandZone.Count == 1,
            "fixture: waiting sigil, three deck cards (Yeti on top)");

        byte[] snapshot = game.SaveSnapshot();
        var restored = Game.LoadSnapshot(snapshot);
        var r1 = restored.Player1;
        Check(r1.SecretZone.OccupiedSecretSlots == 1 && r1.SecretZone.Single().Card.Id == Sigil
            && r1.DeckZone.Count == 3 && r1.HandZone.Count == 1 && r1.SecretZone.Single().ActivatedTrigger?.IsActive == true,
            "snapshot restores the waiting sigil and its armed trigger");
        EndTurn(restored, r1);
        EndTurn(restored, restored.Player2);
        var rYeti = InHand(r1, Yeti);
        Check(rYeti.Cost == 3 && HasEnchant(rYeti, LightAsAFeather) && r1.HandZone.Count == 3 && r1.DeckZone.Count == 1
            && r1.SecretZone.OccupiedSecretSlots == 0 && r1.GraveyardZone.Any(c => c.Card.Id == Sigil),
            "the restored sigil draws and discounts on the next own turn: yeti=" + rYeti.Cost);
        Check(p1.SecretZone.OccupiedSecretSlots == 1 && p1.DeckZone.Count == 3 && p1.HandZone.Count == 1,
            "the original game keeps its waiting sigil untouched");

        var clone = game.CloneExact();
        var c1 = clone.Player1;
        Check(c1.SecretZone.OccupiedSecretSlots == 1 && c1.SecretZone.Single().ActivatedTrigger?.IsActive == true,
            "CloneExact copies the armed sigil");
        EndTurn(clone, c1);
        EndTurn(clone, clone.Player2);
        var cYeti = InHand(c1, Yeti);
        Check(cYeti.Cost == 3 && HasEnchant(cYeti, LightAsAFeather) && c1.HandZone.Count == 3 && c1.DeckZone.Count == 1,
            "the cloned sigil fires in the clone; the original still waits: yeti=" + cYeti.Cost);
        Check(p1.SecretZone.OccupiedSecretSlots == 1 && p1.DeckZone.Count == 3 && p1.HandZone.Count == 1,
            "the original sigil is unaffected by the clone");

        // A discounted card in hand survives snapshot and clone with its enchantment and cost.
        var handGame = NewGame(p1Hand: new[] { Sigil }, p1Deck: new[] { Crocolisk, Yeti, Crocolisk },
            p2Deck: Repeat(Crocolisk, 10));
        var h1 = handGame.Player1;
        PlayCard(handGame, h1, InHand(h1, Sigil), mana: 1);
        EndTurn(handGame, h1);
        EndTurn(handGame, handGame.Player2);
        var hYeti = InHand(h1, Yeti);
        Check(hYeti.Cost == 3 && HasEnchant(hYeti, LightAsAFeather), "fixture: discounted Yeti in hand");
        var restoredHand = Game.LoadSnapshot(handGame.SaveSnapshot());
        var rhYeti = restoredHand.Player1.HandZone.Single(c => c.Card.Id == Yeti);
        Check(rhYeti.Cost == 3 && HasEnchant(rhYeti, LightAsAFeather),
            "snapshot preserves the discounted cost and Light as a Feather: " + rhYeti.Cost);
        var clonedHand = handGame.CloneExact();
        var chYeti = clonedHand.Player1.HandZone.Single(c => c.Card.Id == Yeti);
        Check(chYeti.Cost == 3 && HasEnchant(chYeti, LightAsAFeather),
            "clone preserves the discounted cost and Light as a Feather: " + chYeti.Cost);
        Check(hYeti.Cost == 3, "original discounted card is untouched");
    }

    // ------------------------------------------------------------------ REV_507 处理证据

    private static void DisposeHeroAttack()
    {
        // 0 mana; with no hand cards after the cast there is no choice. +3 Attack this turn, expires at turn end.
        var empty = NewGame(p1Hand: new[] { Dispose }, p1Deck: new string[0],
            p2Hand: new[] { Crocolisk }, p2Deck: Repeat(Crocolisk, 10));
        var e1 = empty.Player1;
        PlayCard(empty, e1, InHand(e1, Dispose), mana: 0);
        Check(e1.UsedMana == 0 && e1.HandZone.Count == 0 && e1.Choice == null
            && e1.GraveyardZone.Count == 1 && e1.GraveyardZone.Single().Card.Id == Dispose,
            "0-mana spell with an empty hand gives no hand choice and finishes in the graveyard: mana=" + e1.UsedMana
            + " hand=" + e1.HandZone.Count + " grave=" + e1.GraveyardZone.Count + " atk=" + e1.Hero.AttackDamage);
        Check(e1.Hero.AttackDamage == 3 && e1.Hero[GameTag.ATK] == 3
            && e1.Hero.AppliedEnchantments?.Count(x => x.Card.Id == DisposeAttack) == 1,
            "the hero has +3 Attack and one Dispose of Evidence enchantment: " + e1.Hero.AttackDamage);
        EndTurn(empty, e1);
        Check(e1.Hero.AttackDamage == 0 && e1.Hero[GameTag.ATK] == 0
            && (e1.Hero.AppliedEnchantments?.Any(x => x.Card.Id == DisposeAttack) ?? false) == false,
            "the +3 Attack expires at the end of the turn: " + e1.Hero.AttackDamage);

        // Weapon + spell stack: Marrowslicer gives 4 Attack; REV_507 adds 3 for the turn; the weapon's 4 remains after.
        var weapon = NewGame(p1Hand: new[] { Marrowslicer, Dispose, Boar }, p1Deck: Repeat(Crocolisk, 10),
            p2Hand: new[] { Crocolisk }, p2Deck: Repeat(Crocolisk, 10));
        var w1 = weapon.Player1;
        PlayCard(weapon, w1, InHand(w1, Marrowslicer), mana: 10);
        Check(w1.Hero.Weapon?.Card.Id == Marrowslicer && w1.Hero.AttackDamage == 4,
            "fixture: Marrowslicer equips a 4-Attack weapon: " + w1.Hero.AttackDamage);
        PlayCard(weapon, w1, InHand(w1, Dispose), mana: 10);
        var wDecision = Pending(weapon);
        Check(w1.Hero.AttackDamage == 7 && wDecision.ControllerId == w1.Id,
            "weapon 4 + spell 3 = 7 Attack while the hand choice is pending: " + w1.Hero.AttackDamage);
        AnswerOption(weapon, wDecision, 0);
        Check(w1.Hero.AttackDamage == 7 && w1.Hero.Weapon.Card.Id == Marrowslicer,
            "the Attack bonus stays after the choice resolves: " + w1.Hero.AttackDamage);
        EndTurn(weapon, w1);
        Check(w1.Hero.AttackDamage == 0 && w1.Hero.Weapon.Card.Id == Marrowslicer
            && w1.Hero.AppliedEnchantments.Count(x => x.Card.Id == DisposeAttack) == 0,
            "at the end of our turn the one-turn +3 expires and only the weapon stays equipped: " + w1.Hero.AttackDamage);
        EndTurn(weapon, weapon.Player2);
        Check(w1.Hero.AttackDamage == 4 && w1.Hero.Weapon.Card.Id == Marrowslicer
            && w1.Hero.AppliedEnchantments.Count(x => x.Card.Id == DisposeAttack) == 0,
            "on the next own turn only the weapon's 4 Attack returns; the spell's +3 is gone: " + w1.Hero.AttackDamage);

        // Two copies stack to +6 and both expire together.
        var stack = NewGame(p1Hand: new[] { Dispose, Dispose, Crocolisk, Boar }, p1Deck: Repeat(Crocolisk, 10),
            p2Hand: new[] { Crocolisk }, p2Deck: Repeat(Crocolisk, 10));
        var s1 = stack.Player1;
        PlayCard(stack, s1, InHand(s1, Dispose), mana: 0);
        AnswerOption(stack, Pending(stack), 0);
        Check(s1.Hero.AttackDamage == 3, "first copy grants 3 Attack: " + s1.Hero.AttackDamage);
        PlayCard(stack, s1, InHand(s1, Dispose), mana: 0);
        if (s1.Choice != null) AnswerOption(stack, Pending(stack), 0);
        Check(s1.Hero.AttackDamage == 6 && s1.Hero.AppliedEnchantments.Count(x => x.Card.Id == DisposeAttack) == 2,
            "second copy stacks to 6 Attack with two enchantments: " + s1.Hero.AttackDamage);
        EndTurn(stack, s1);
        Check(s1.Hero.AttackDamage == 0 && s1.Hero.AppliedEnchantments.Count(x => x.Card.Id == DisposeAttack) == 0,
            "both one-turn Attack enchantments expire together: " + s1.Hero.AttackDamage);

        // The Attack can be used immediately on the same turn, including against the enemy hero.
        var attack = NewGame(p1Hand: new[] { Dispose, Crocolisk }, p1Deck: new string[0],
            p2Hand: new[] { Crocolisk }, p2Deck: Repeat(Crocolisk, 10));
        var a1 = attack.Player1;
        var a2 = attack.Player2;
        PlayCard(attack, a1, InHand(a1, Dispose), mana: 0);
        AnswerOption(attack, Pending(attack), 0);
        Check(attack.Process(HeroAttackTask.Any(a1, a2.Hero)), "the hero can attack for 3 this turn");
        Check(a2.Hero.Health == 27 && a1.Hero.AttackDamage == 3, "the hero hits the enemy hero for 3: health=" + a2.Hero.Health);
        EndTurn(attack, a1);
        Check(a1.Hero.AttackDamage == 0, "the bonus expires after the attack turn");
    }

    private static void DisposeHandChoice()
    {
        // Empty hand after the cast: no decision, no shuffle, hero still gets +3.
        var empty = NewGame(p1Hand: new[] { Dispose }, p1Deck: new string[0],
            p2Hand: new[] { Crocolisk }, p2Deck: Repeat(Crocolisk, 10));
        var e1 = empty.Player1;
        PlayCard(empty, e1, InHand(e1, Dispose), mana: 0);
        Check(e1.Choice == null && e1.HandZone.Count == 0
            && e1.DeckZone.Count == 0 && e1.Hero.AttackDamage == 3, "an empty hand gives no choice, no shuffle and still +3 Attack");

        // 1, 2 and 3 cards after the cast: every card is offered, the chosen one moves from hand to deck.
        foreach (int count in new[] { 1, 2, 3 })
        {
            string[] fillers = count == 1 ? new[] { Boar }
                : count == 2 ? new[] { Boar, Crocolisk }
                : new[] { Boar, Crocolisk, Yeti };
            var game = NewGame(p1Hand: new[] { Dispose }.Concat(fillers).ToArray(), p1Deck: new string[0],
                p2Hand: new[] { Crocolisk }, p2Deck: Repeat(Crocolisk, 10));
            var p1 = game.Player1;
            var before = p1.HandZone.Where(c => c.Card.Id != Dispose).ToArray();
            PlayCard(game, p1, InHand(p1, Dispose), mana: 0);
            Check(p1.HandZone.Count == count && p1.Hero.AttackDamage == 3,
                "after the cast " + count + " hand cards remain and the hero has 3 Attack");
            var decision = Pending(game);
            Check(decision.ControllerId == p1.Id && decision.Options.Count == count,
                "the controller is offered all " + count + " hand cards");
            var offered = OfferedCards(game, decision);
            Check(offered.Length == count && offered.Distinct().Count() == count && offered.All(c => c.Zone == p1.HandZone)
                && offered.All(c => before.Contains(c)), "each offer binds a distinct real card in the caster's hand");
            var chosen = offered[count - 1];
            AnswerOption(game, decision, count - 1);
            Check(p1.Choice == null && p1.HandZone.Count == count - 1 && p1.DeckZone.Count == 1
                && p1.DeckZone.Single().Id == chosen.Id && chosen.Zone == p1.DeckZone && chosen.Controller == p1,
                "the selected card is the same entity moved into the deck: hand=" + p1.HandZone.Count
                + " deck=" + p1.DeckZone.Count);
            Check(before.Where(c => c.Id != chosen.Id).All(c => c.Zone == p1.HandZone),
                "every unchosen hand card stays in hand");
            Check(p1.Hero.AttackDamage == 3, "the hero keeps +3 Attack after choosing");
        }

        // Five cards after the cast: exactly three random cards are offered; choosing each option in turn shuffles
        // only that card and leaves the other two offered cards and the two unoffered cards in hand.
        for (int pick = 0; pick < 3; pick++)
        {
            var game = NewGame(p1Hand: new[] { Dispose, Boar, Crocolisk, Yeti, Ogre, Marrowslicer }, p1Deck: new string[0],
                p2Hand: new[] { Crocolisk }, p2Deck: Repeat(Crocolisk, 10));
            var p1 = game.Player1;
            var before = p1.HandZone.Where(c => c.Card.Id != Dispose).ToArray();
            PlayCard(game, p1, InHand(p1, Dispose), mana: 0);
            Check(p1.HandZone.Count == 5 && p1.Hero.AttackDamage == 3, "fixture: five cards in hand after the cast");
            var decision = Pending(game);
            Check(decision.ControllerId == p1.Id && decision.Options.Count == 3,
                "five hand cards expose exactly three offers: " + decision.Options.Count);
            var offered = OfferedCards(game, decision);
            Check(offered.Length == 3 && offered.Distinct().Count() == 3 && offered.All(c => c.Zone == p1.HandZone)
                && offered.All(c => before.Contains(c)), "three distinct real cards are offered from the five-card hand");
            var chosen = offered[pick];
            AnswerOption(game, decision, pick);
            Check(chosen.Zone == p1.DeckZone && p1.DeckZone.Count == 1 && p1.DeckZone.Single().Id == chosen.Id
                && p1.HandZone.Count == 4 && p1.Choice == null,
                "pick " + pick + ": only the chosen card is shuffled into the deck");
            Check(before.Where(c => c.Id != chosen.Id).All(c => c.Zone == p1.HandZone),
                "pick " + pick + ": the other four cards remain in hand");
            Check(chosen.AppliedEnchantments == null || chosen.AppliedEnchantments.Count == 0,
                "pick " + pick + ": the shuffled card is a fresh entry");
        }

        // Hand buffs wash off on the hand-to-deck move; the card keeps its printed stats.
        var buffed = NewGame(p1Hand: new[] { Dispose, Crocolisk }, p1Deck: new string[0],
            p2Hand: new[] { Crocolisk }, p2Deck: Repeat(Crocolisk, 10));
        var b1 = buffed.Player1;
        var buffedCard = InHand(b1, Crocolisk);
        Generic.AddEnchantmentBlock(buffed, Cards.FromId(TestBuff), b1.Hero, buffedCard);
        Check(((Minion)buffedCard).AttackDamage == 3 && ((Minion)buffedCard).Health == 4, "fixture: Crocolisk buffed to 3/4 in hand");
        PlayCard(buffed, b1, InHand(b1, Dispose), mana: 0);
        var buffDecision = Pending(buffed);
        var buffOffered = OfferedCards(buffed, buffDecision);
        int buffIndex = Array.FindIndex(buffOffered, c => c.Id == buffedCard.Id);
        Check(buffIndex >= 0, "the buffed hand card is offered");
        AnswerOption(buffed, buffDecision, buffIndex);
        Check(buffedCard.Zone == b1.DeckZone && ((Minion)buffedCard).AttackDamage == 2 && ((Minion)buffedCard).Health == 3
            && (buffedCard.AppliedEnchantments == null || buffedCard.AppliedEnchantments.Count == 0),
            "the hand buff washes off when the card is shuffled into the deck: " + ((Minion)buffedCard).AttackDamage + "/" + ((Minion)buffedCard).Health);

        // A full deck cannot take the card: it goes to the graveyard instead and the hand still loses it.
        var full = NewGame(p1Hand: new[] { Dispose, Crocolisk }, p1Deck: Repeat(Crocolisk, 3),
            p2Hand: new[] { Crocolisk }, p2Deck: Repeat(Crocolisk, 10));
        var fu1 = full.Player1;
        foreach (var card in fu1.DeckZone.ToArray()) fu1.DeckZone.Remove(card);
        while (!fu1.DeckZone.IsFull) fu1.DeckZone.Add(Entity.FromCard(fu1, Cards.FromId(Crocolisk)));
        int fullCount = fu1.DeckZone.Count;
        PlayCard(full, fu1, InHand(fu1, Dispose), mana: 0);
        var fullDecision = Pending(full);
        var fullOffered = OfferedCards(full, fullDecision);
        var fullChosen = fullOffered[0];
        AnswerOption(full, fullDecision, 0);
        Check(fu1.DeckZone.Count == fullCount && fu1.HandZone.Count == 1
            && fullChosen.Zone == fu1.GraveyardZone && fu1.GraveyardZone.Contains(fullChosen),
            "a full deck sends the chosen card to the graveyard instead: deck=" + fu1.DeckZone.Count
            + " hand=" + fu1.HandZone.Count);
    }

    private static void DisposeCloneAndSnapshot()
    {
        // Snapshot and clone while the hand choice is still pending.
        var game = NewGame(p1Hand: new[] { Dispose, Boar, Crocolisk, Yeti, Ogre }, p1Deck: new string[0],
            p2Hand: new[] { Crocolisk }, p2Deck: Repeat(Crocolisk, 10));
        var p1 = game.Player1;
        var before = p1.HandZone.ToArray();
        PlayCard(game, p1, InHand(p1, Dispose), mana: 0);
        var decision = Pending(game);
        var offered = OfferedCards(game, decision);
        Check(decision.Options.Count == 3 && p1.Hero.AttackDamage == 3, "fixture: pending three-card hand choice with +3 Attack");

        byte[] snapshot = game.SaveSnapshot();
        var restored = Game.LoadSnapshot(snapshot);
        var r1 = restored.Player1;
        Check(r1.Choice != null && r1.Hero.AttackDamage == 3 && r1.HandZone.Count == 4,
            "snapshot keeps the pending hand choice and the hero Attack bonus");
        var rDecision = Pending(restored);
        Check(rDecision.ControllerId == r1.Id && rDecision.Options.Count == 3, "the restored game re-offers three hand cards");
        var rOffered = OfferedCards(restored, rDecision);
        Check(rOffered.All(c => r1.HandZone.Contains(c)) && rOffered.Distinct().Count() == 3,
            "the restored offers bind real hand entities of the restored game");
        var rChosen = rOffered[0];
        AnswerOption(restored, rDecision, 0);
        Check(r1.Choice == null && rChosen.Zone == r1.DeckZone && r1.DeckZone.Count == 1 && r1.HandZone.Count == 3
            && r1.Hero.AttackDamage == 3, "the restored game resolves its choice and shuffles the chosen card");
        Check(p1.Choice != null && p1.Hero.AttackDamage == 3 && p1.HandZone.Count == 4
            && offered.All(c => c.Zone == p1.HandZone), "the original game is still waiting with its hand intact");

        var clone = game.CloneExact();
        var c1 = clone.Player1;
        var cDecision = Pending(clone);
        var cOffered = OfferedCards(clone, cDecision);
        Check(c1.Choice != null && c1.Hero.AttackDamage == 3 && cOffered.All(c => c1.HandZone.Contains(c))
            && cOffered.Distinct().Count() == 3, "CloneExact keeps the pending hand choice and real offers");
        var cChosen = cOffered[2];
        AnswerOption(clone, cDecision, 2);
        Check(cChosen.Zone == c1.DeckZone && c1.DeckZone.Count == 1 && c1.HandZone.Count == 3,
            "the clone resolves its own choice");
        Check(p1.Choice != null && p1.DeckZone.Count == 0 && p1.HandZone.Count == 4
            && before.Where(c => c.Zone == p1.HandZone).Count() == 4, "the original game still has no shuffled card");

        // Finish the original and confirm the one-turn Attack enchantment expires there as well.
        AnswerOption(game, decision, 1);
        Check(p1.Choice == null && p1.DeckZone.Count == 1 && p1.HandZone.Count == 3 && p1.Hero.AttackDamage == 3,
            "the original resolves after the snapshot and clone were taken");
        EndTurn(game, p1);
        Check(p1.Hero.AttackDamage == 0 && p1.HandZone.All(c => !HasEnchant(c, DisposeAttack))
            && p1.DeckZone.All(c => !HasEnchant(c, DisposeAttack)),
            "the hero's +3 Attack expires at end of turn and leaves no enchantment on cards");
    }

    // ------------------------------------------------------------------ VAC_933 飞行员帕奇斯 / VAC_933t 降落伞

    private static void PatchesBattlecry()
    {
        var game = NewGame(p1Hand: new[] { Patches }, p1Deck: new[] { Yeti, Crocolisk, Crocolisk, Crocolisk, Crocolisk, Crocolisk, Crocolisk, Crocolisk, Crocolisk, Crocolisk },
            p2Hand: new[] { Crocolisk }, p2Deck: Repeat(Crocolisk, 10));
        var p1 = game.Player1;
        var p2 = game.Player2;
        int handBefore = p1.HandZone.Count;
        int deckBefore = p1.DeckZone.Count;
        PlayCard(game, p1, InHand(p1, Patches), mana: 1);
        Check(p1.UsedMana == 1 && p1.BoardZone.Count == 1 && p1.BoardZone.Single().Card.Id == Patches
            && ((Minion)p1.BoardZone.Single()).AttackDamage == 1 && p1.BoardZone.Single().Health == 1,
            "Patches enters as a 1/1 for 1 mana");
        var parachutes = p1.DeckZone.Where(c => c.Card.Id == Parachute).ToArray();
        Check(parachutes.Length == 6 && parachutes.Distinct().Count() == 6 && parachutes.All(c => c.Zone == p1.DeckZone)
            && p1.DeckZone.Count == deckBefore + 6 && p1.HandZone.Count == handBefore - 1,
            "Battlecry shuffles six separate Parachute entities into the deck: deck=" + p1.DeckZone.Count
            + " parachutes=" + parachutes.Length);
        Check(p1.DeckZone.Count(c => c.Card.Id != Parachute) == deckBefore && p1.BoardZone.Any(m => m.Card.Id == Patches),
            "the original deck cards remain and Patches is on the board");
        Check(parachutes.All(c => c[GameTag.CASTSWHENDRAWN] == 1 && c.Power?.TopdeckTask != null
            && c[GameTag.DISPLAYED_CREATOR] == p1.BoardZone.Single().Id),
            "each Parachute is Casts-When-Drawn with a TopdeckTask and records Patches as its creator");
        Check(p2.DeckZone.All(c => c.Card.Id != Parachute) && p2.HandZone.All(c => c.Card.Id != Parachute),
            "the Parachutes go only into the caster's deck");

        // Twice the Battlecry: twelve Parachutes (six per play), independent of deck order.
        var twice = NewGame(p1Hand: new[] { Patches, Patches }, p1Deck: Repeat(Crocolisk, 12),
            p2Hand: new[] { Crocolisk }, p2Deck: Repeat(Crocolisk, 10));
        var t1 = twice.Player1;
        PlayCard(twice, t1, InHand(t1, Patches), mana: 10);
        PlayCard(twice, t1, InHand(t1, Patches), mana: 10);
        Check(t1.BoardZone.Count(m => m.Card.Id == Patches) == 2 && t1.DeckZone.Count(c => c.Card.Id == Parachute) == 12
            && t1.DeckZone.Count(c => c.Card.Id == Parachute).Equals(12)
            && t1.DeckZone.Where(c => c.Card.Id == Parachute).Select(c => c.Id).Distinct().Count() == 12,
            "playing Patches twice shuffles twelve distinct Parachutes: "
            + t1.DeckZone.Count(c => c.Card.Id == Parachute));

        // Draw a Parachute directly from the top of the deck (deterministic fixture: Parachute above a Crocolisk).
        var draw = NewGame(p1Hand: new[] { Patches }, p1Deck: new[] { Crocolisk, Crocolisk, Crocolisk, Crocolisk, Crocolisk, Crocolisk, Crocolisk, Crocolisk, Crocolisk, Crocolisk },
            p2Hand: new[] { Crocolisk }, p2Deck: Repeat(Crocolisk, 10));
        var d1 = draw.Player1;
        var d2 = draw.Player2;
        PlayCard(draw, d1, InHand(d1, Patches), mana: 1);
        SetDeck(d1, Crocolisk, Parachute);
        // Deck order is bottom -> top, so the Parachute is the top card and the Crocolisk is below it.
        var topParachute = d1.DeckZone.Last();
        var below = d1.DeckZone.First();
        Check(topParachute.Card.Id == Parachute && below.Card.Id == Crocolisk && d1.HandZone.Count == 1,
            "fixture: deck is [Crocolisk, Parachute] with Parachute on top, one card in hand");
        var drawnBack = Generic.Draw(d1);
        var pirate = d1.BoardZone.SingleOrDefault(m => m.Card.Id == FallingIllidari);
        Check(drawnBack != null && drawnBack.Card.Id == Parachute && pirate != null,
            "drawing a Parachute automatically summons a 1/1 Pirate with Charge");
        Check(d1.HandZone.Count == 2 && d1.HandZone.Any(c => c.Id == below.Id) && d1.HandZone.All(c => c.Card.Id != Parachute)
            && topParachute.Zone != d1.HandZone && d1.DeckZone.Count == 0,
            "the Parachute is not kept in hand and the replacement card is drawn: hand=" + d1.HandZone.Count);
        Check(pirate.AttackDamage == 1 && pirate.Health == 1 && pirate.IsRace(Race.PIRATE) && pirate[GameTag.CHARGE] == 1
            && pirate.IsRush == false && pirate.Zone == d1.BoardZone,
            "the summoned Falling Illidari is a base 1/1 Pirate with Charge");
        Check(HasAttackOption(d1, pirate, d2.Hero),
            "the new Pirate has a Charge attack option against the enemy hero");
        int deckBeforeAttack = d1.DeckZone.Count;
        Check(draw.Process(MinionAttackTask.Any(d1, pirate, d2.Hero)), "the 1/1 Pirate attacks the enemy hero immediately");
        Check(d2.Hero.Health == 29 && d1.HandZone.Count == 2 && d1.DeckZone.Count == deckBeforeAttack,
            "the Charge attack deals 1 damage: enemy health=" + d2.Hero.Health);

        // A chain: two Parachutes on top; each casts, summons a Pirate and draws the next card.
        var chain = NewGame(p1Hand: new[] { Patches }, p1Deck: Repeat(Crocolisk, 10),
            p2Hand: new[] { Crocolisk }, p2Deck: Repeat(Crocolisk, 10));
        var c1 = chain.Player1;
        PlayCard(chain, c1, InHand(c1, Patches), mana: 1);
        SetDeck(c1, Crocolisk, Parachute, Parachute);
        var chainResult = Generic.Draw(c1);
        Check(chainResult != null && c1.BoardZone.Count(m => m.Card.Id == FallingIllidari) == 2
            && c1.HandZone.Count(c => c.Card.Id == Crocolisk) == 2 && c1.DeckZone.Count == 0
            && c1.HandZone.All(c => c.Card.Id != Parachute),
            "two Parachutes chain: each summons a Pirate and the replacement draw reaches the Crocolisk: board pirates="
            + c1.BoardZone.Count(m => m.Card.Id == FallingIllidari) + " hand=" + c1.HandZone.Count);

        // Directly putting a Parachute into hand does not cast it; only a successful draw does.
        var handOnly = NewGame(p1Hand: new[] { Patches }, p1Deck: Repeat(Crocolisk, 10),
            p2Hand: new[] { Crocolisk }, p2Deck: Repeat(Crocolisk, 10));
        var h1 = handOnly.Player1;
        PlayCard(handOnly, h1, InHand(h1, Patches), mana: 1);
        var added = PlayToHand(h1, Parachute);
        Check(added.Zone == h1.HandZone && h1.BoardZone.Count(m => m.Card.Id == FallingIllidari) == 0
            && added.Card.Id == Parachute, "a Parachute put directly into hand is not cast and summons nothing");
    }

    private static void PatchesDrawEdges()
    {
        // Overdraw: a full hand burns the Parachute, so it is not cast, summons nothing and draws no replacement.
        var over = NewGame(p1Hand: new[] { Patches }.Concat(Enumerable.Repeat(Crocolisk, 8)).ToArray(),
            p1Deck: Repeat(Crocolisk, 10), p2Hand: new[] { Crocolisk }, p2Deck: Repeat(Crocolisk, 10));
        var o1 = over.Player1;
        Check(o1.HandZone.Count == 10, "fixture: full hand");
        PlayCard(over, o1, InHand(o1, Patches), mana: 1);
        Check(o1.HandZone.Count == 9 && o1.BoardZone.Single().Card.Id == Patches, "fixture: Patches played, nine cards in hand");
        PlayToHand(o1, Crocolisk);
        Check(o1.HandZone.Count == 10, "fixture: hand refilled to ten");
        SetDeck(o1, Crocolisk, Parachute);
        int overBoard = o1.BoardZone.Count;
        var burned = Generic.Draw(o1);
        Check(burned != null && burned.Card.Id == Parachute && burned.Zone == o1.GraveyardZone
            && o1.HandZone.Count == 10 && o1.DeckZone.Count == 1
            && o1.BoardZone.Count == overBoard && o1.BoardZone.All(m => m.Card.Id != FallingIllidari)
            && o1.HandZone.All(c => c.Card.Id != Parachute),
            "overdrawing a Parachute burns it without summoning or replacing the draw: hand=" + o1.HandZone.Count
            + " deck=" + o1.DeckZone.Count + " pirates=" + o1.BoardZone.Count(m => m.Card.Id == FallingIllidari));

        // Full board: the Parachute still leaves hand, its summon fails, and the replacement card is still drawn.
        var full = NewGame(p1Hand: new[] { Patches }, p1Deck: Repeat(Crocolisk, 10),
            p2Hand: new[] { Crocolisk }, p2Deck: Repeat(Crocolisk, 10));
        var f1 = full.Player1;
        PlayCard(full, f1, InHand(f1, Patches), mana: 1);
        while (f1.BoardZone.CountInteractable() < 7)
            f1.BoardZone.Add((Minion)Entity.FromCard(f1, Cards.FromId(Crocolisk), new EntityData { [GameTag.ZONE] = (int)Zone.PLAY }), -1);
        full.DeathProcessingAndAuraUpdate();
        Check(f1.BoardZone.CountInteractable() == 7, "fixture: full board of seven minions");
        SetDeck(f1, Crocolisk, Parachute);
        int fullHand = f1.HandZone.Count;
        var fullDrawn = Generic.Draw(f1);
        Check(fullDrawn != null && fullDrawn.Card.Id == Parachute && f1.BoardZone.CountInteractable() == 7
            && f1.BoardZone.All(m => m.Card.Id != FallingIllidari) && f1.HandZone.Count == fullHand + 1
            && f1.HandZone.Count(c => c.Card.Id == Crocolisk) == 2
            && f1.DeckZone.Count == 0 && fullDrawn.Zone != f1.HandZone,
            "a full board blocks the Pirate but still draws the replacement card: hand=" + f1.HandZone.Count
            + " board=" + f1.BoardZone.CountInteractable());

        // Hand at nine: the Parachute enters as the tenth card, leaves for the cast, and the replacement fills the slot.
        var nine = NewGame(p1Hand: new[] { Patches }, p1Deck: Repeat(Crocolisk, 10),
            p2Hand: new[] { Crocolisk }, p2Deck: Repeat(Crocolisk, 10));
        var n1 = nine.Player1;
        PlayCard(nine, n1, InHand(n1, Patches), mana: 1);
        while (n1.HandZone.Count < 9) PlayToHand(n1, Crocolisk);
        SetDeck(n1, Crocolisk, Parachute);
        int nineHand = n1.HandZone.Count;
        var nineDrawn = Generic.Draw(n1);
        Check(nineDrawn != null && nineDrawn.Card.Id == Parachute && n1.BoardZone.Count(m => m.Card.Id == FallingIllidari) == 1
            && n1.HandZone.Count == nineHand + 1 && n1.HandZone.Count(c => c.Card.Id == Crocolisk) == 10
            && n1.HandZone.All(c => c.Card.Id != Parachute) && n1.DeckZone.Count == 0,
            "with nine cards in hand the Parachute casts and the replacement draw fills the tenth slot: hand=" + n1.HandZone.Count
            + " pirates=" + n1.BoardZone.Count(m => m.Card.Id == FallingIllidari));
    }

    private static void PatchesCloneAndSnapshot()
    {
        var game = NewGame(p1Hand: new[] { Patches }, p1Deck: Repeat(Crocolisk, 10),
            p2Hand: new[] { Crocolisk }, p2Deck: Repeat(Crocolisk, 10));
        var p1 = game.Player1;
        PlayCard(game, p1, InHand(p1, Patches), mana: 1);
        Check(p1.DeckZone.Count(c => c.Card.Id == Parachute) == 6, "fixture: six Parachutes shuffled");

        byte[] snapshot = game.SaveSnapshot();
        var restored = Game.LoadSnapshot(snapshot);
        var r1 = restored.Player1;
        Check(r1.DeckZone.Count(c => c.Card.Id == Parachute) == 6 && r1.BoardZone.Any(m => m.Card.Id == Patches),
            "snapshot restores Patches and its six Parachutes");
        SetDeck(r1, Crocolisk, Parachute);
        var rDrawn = Generic.Draw(r1);
        Check(rDrawn != null && rDrawn.Card.Id == Parachute && r1.BoardZone.Count(m => m.Card.Id == FallingIllidari) == 1
            && r1.HandZone.Count(c => c.Card.Id == Crocolisk) == 2 && r1.DeckZone.Count == 0,
            "snapshot restores Parachute definitions and their when-drawn cast: hand=" + r1.HandZone.Count);
        Check(p1.DeckZone.Count(c => c.Card.Id == Parachute) == 6 && p1.BoardZone.All(m => m.Card.Id != FallingIllidari),
            "the original still has its six untouched Parachutes");

        var clone = game.CloneExact();
        var c1 = clone.Player1;
        Check(c1.DeckZone.Count(c => c.Card.Id == Parachute) == 6 && c1.BoardZone.Any(m => m.Card.Id == Patches),
            "CloneExact copies Patches and all six Parachutes");
        SetDeck(c1, Crocolisk, Parachute);
        var cDrawn = Generic.Draw(c1);
        Check(cDrawn != null && cDrawn.Card.Id == Parachute && c1.BoardZone.Count(m => m.Card.Id == FallingIllidari) == 1
            && c1.HandZone.Count(c => c.Card.Id == Crocolisk) == 2 && c1.DeckZone.Count == 0,
            "the clone's Parachute casts and draws its replacement");
        Check(p1.DeckZone.Count(c => c.Card.Id == Parachute) == 6 && p1.BoardZone.All(m => m.Card.Id != FallingIllidari),
            "the original Patches game is untouched by the clone's draw");
    }

    // ------------------------------------------------------------------ SC_010 跳虫

    private static void ZerglingBattlecry()
    {
        var game = NewGame(p1Hand: new[] { Zergling }, p1Deck: Repeat(Crocolisk, 10),
            p2Hand: new[] { Crocolisk }, p2Deck: Repeat(Crocolisk, 10));
        var p1 = game.Player1;
        var played = InHand(p1, Zergling);
        PlayCard(game, p1, played, mana: 1);
        var zerglings = p1.BoardZone.Where(m => m.Card.Id == Zergling).ToArray();
        Check(p1.UsedMana == 1 && zerglings.Length == 2 && p1.BoardZone.Count == 2,
            "playing Zergling summons a second 1/1 Zergling: board=" + p1.BoardZone.Count);
        Check(zerglings.Contains(played) && zerglings.All(z => z.AttackDamage == 1 && z.Health == 1 && z.Damage == 0
            && z.Card[ZergTag] == 1 && z.Controller == p1 && z.Zone == p1.BoardZone),
            "both are 1/1 Zerg minions on the controller's board");
        Check(zerglings.Count(z => z.Id != played.Id) == 1 && zerglings.Single(z => z.Id != played.Id).Card[GameTag.BATTLECRY] == 1,
            "the summoned copy is a fresh base Zergling; its Battlecry does not trigger again");

        // A buffed played Zergling still summons a fresh 1/1, not a copy of its buffed stats.
        var buffed = NewGame(p1Hand: new[] { Zergling }, p1Deck: Repeat(Crocolisk, 10),
            p2Hand: new[] { Crocolisk }, p2Deck: Repeat(Crocolisk, 10));
        var b1 = buffed.Player1;
        var handZerg = InHand(b1, Zergling);
        Generic.AddEnchantmentBlock(buffed, Cards.FromId(TestBuff), b1.Hero, handZerg);
        Check(((Minion)handZerg).AttackDamage == 2 && ((Minion)handZerg).Health == 2, "fixture: hand Zergling buffed to 2/2");
        PlayCard(buffed, b1, handZerg, mana: 1);
        var bZergs = b1.BoardZone.Where(m => m.Card.Id == Zergling).OrderBy(m => m.OrderOfPlay).ToArray();
        var summoned = bZergs.Single(m => m.Id != handZerg.Id);
        Check(bZergs.Length == 2 && ((Minion)handZerg).AttackDamage == 2 && ((Minion)handZerg).Health == 2
            && summoned.AttackDamage == 1 && summoned.Health == 1 && summoned.AppliedEnchantments == null,
            "the summoned 1/1 is a base Zergling, not a copy of the buffed 2/2: " + summoned.AttackDamage + "/" + summoned.Health);

        // Board room: five other minions leave room for both the played Zergling and its summoned token.
        var room = NewGame(p1Hand: new[] { Zergling }, p1Deck: Repeat(Crocolisk, 10),
            p2Hand: new[] { Crocolisk }, p2Deck: Repeat(Crocolisk, 10),
            p1Board: Repeat(Crocolisk, 5));
        var r1 = room.Player1;
        PlayCard(room, r1, InHand(r1, Zergling), mana: 1);
        Check(r1.BoardZone.Count == 7 && r1.BoardZone.Count(m => m.Card.Id == Zergling) == 2
            && r1.BoardZone.Count(m => m.Card.Id == Crocolisk) == 5,
            "with five other minions on board, both Zerglings enter: board=" + r1.BoardZone.Count);
        // With six other minions the played Zergling fills the seventh slot and the Battlecry summon is skipped.
        var tight = NewGame(p1Hand: new[] { Zergling }, p1Deck: Repeat(Crocolisk, 10),
            p2Hand: new[] { Crocolisk }, p2Deck: Repeat(Crocolisk, 10),
            p1Board: Repeat(Crocolisk, 6));
        var t1 = tight.Player1;
        PlayCard(tight, t1, InHand(t1, Zergling), mana: 1);
        Check(t1.BoardZone.Count == 7 && t1.BoardZone.Count(m => m.Card.Id == Zergling) == 1
            && t1.BoardZone.Count(m => m.Card.Id == Crocolisk) == 6,
            "with six other minions on board, only the played Zergling enters: board=" + t1.BoardZone.Count);
    }

    // ------------------------------------------------------------------ SC_000 孵化池

    private static void SpawningPoolActivationAndDeathrattle()
    {
        var game = NewGame(
            p1Hand: new[] { Pool, Zergling, Crocolisk, Zergling, Crocolisk },
            p1Deck: Repeat(Crocolisk, 10),
            p2Hand: new[] { Crocolisk }, p2Deck: Repeat(Crocolisk, 10),
            p1Board: new[] { Crocolisk },
            p2Board: new[] { Ogre, Zergling });
        var p1 = game.Player1;
        var p2 = game.Player2;
        Check(p1.HandZone.Count == 6 && p1.DeckZone.Count == 9 && p2.BoardZone.Count == 2,
            "fixture: opening hand and turn draw, enemy Ogre and enemy Zergling");

        // Play the Location; it can be activated immediately.
        var poolCard = InHand(p1, Pool);
        PlayCard(game, p1, poolCard, mana: 1);
        var location = p1.BoardZone.GetLocations().SingleOrDefault();
        Check(location != null && location.Card.Id == Pool && location.Durability == 2 && location.Zone == p1.BoardZone
            && p1.UsedMana == 1 && HasActivateOption(p1, location),
            "Spawning Pool enters as a 1-mana Location with 2 Durability and can be activated this turn: "
            + (location == null ? "null" : location.Card.Id + " dur=" + location.Durability + " zone=" + (location.Zone == p1.BoardZone)
                + " cd=" + location[GameTag.LOCATION_ACTION_COOLDOWN] + " exh=" + location.IsExhausted
                + " act=" + HasActivateOption(p1, location) + " options=" + string.Join(",", p1.Options().Select(o => o.PlayerTaskType)))
            + " mana=" + p1.UsedMana + " hand=" + string.Join(",", p1.HandZone.Select(c => c.Card.Id)));
        Check(p1.HandZone.Count == 5 && p1.HandZone.Count(c => c.Card.Id == Zergling) == 2,
            "fixture: after playing the Location two Zerglings remain in hand");

        // First activation (not the final charge): adds one base Zergling, spends one Durability, goes on cooldown.
        ActivateLocation(game, p1, location);
        Check(p1.HandZone.Count == 6 && p1.HandZone.Count(c => c.Card.Id == Zergling) == 3,
            "the first activation adds one Zergling to hand: hand=" + p1.HandZone.Count);
        var added = p1.HandZone.Last();
        Check(added.Card.Id == Zergling && added.Cost == 1 && added.Zone == p1.HandZone && added[ZergTag] == 1,
            "the added card is a base 1-mana 1/1 Zergling");
        Check(location.Durability == 1 && location.Zone == p1.BoardZone && location[GameTag.LOCATION_ACTION_COOLDOWN] == 1
            && location.IsExhausted && !HasActivateOption(p1, location) && location.HasDeathrattle
            && CountAura(p1, ZergRush) == 0,
            "after the first use the Location has 1 Durability, is on cooldown and no Rush is active yet");
        Check(p1.BoardZone.Count(m => m.Card.Id == Zergling) == 0, "activation does not summon the Zergling");

        // A non-final use skips the owner's next turn (pinned location cooldown #193): the cooldown tag clears at the
        // owner's next turn start, but the Location stays exhausted and is usable again on the turn after next.
        EndTurn(game, p1);
        EndTurn(game, p2);
        Check(game.CurrentPlayer == p1 && location.Durability == 1 && location[GameTag.LOCATION_ACTION_COOLDOWN] == 0
            && location.IsExhausted && !HasActivateOption(p1, location),
            "the owner's next turn clears the cooldown tag but the Location is still closed (ajar): cooldown="
            + location[GameTag.LOCATION_ACTION_COOLDOWN] + " exhausted=" + location.IsExhausted);
        EndTurn(game, p1);
        EndTurn(game, p2);
        Check(game.CurrentPlayer == p1 && location.Durability == 1 && location[GameTag.LOCATION_ACTION_COOLDOWN] == 0
            && !location.IsExhausted && HasActivateOption(p1, location),
            "the owner's turn after next reopens the Location: cooldown=" + location[GameTag.LOCATION_ACTION_COOLDOWN]);
        Check(p1.HandZone.Count(c => c.Card.Id == Zergling) == 3,
            "three Zerglings are in hand before the final turn's plays");

        // Play a Zergling and a non-Zerg this turn: both are newly summoned and cannot attack yet.
        var playedZerg = InHand(p1, Zergling);
        PlayCard(game, p1, playedZerg, mana: 10);
        var fresh = p1.BoardZone.Where(m => m.Card.Id == Zergling).OrderBy(m => m.OrderOfPlay).ToArray();
        Check(fresh.Length == 2 && fresh.Contains(playedZerg) && fresh.Any(z => z.Id != playedZerg.Id),
            "playing a Zergling this turn creates two freshly summoned Zerg minions: " + fresh.Length);
        var playedCroco = InHand(p1, Crocolisk);
        PlayCard(game, p1, playedCroco, mana: 10);
        var newCroco = p1.BoardZone.Single(m => m.Id == playedCroco.Id);
        Check(p1.BoardZone.Count(m => m.Card.Id == Zergling) == 2
            && p1.BoardZone.Count(m => m.Card.Id == Crocolisk) == 2
            && p1.BoardZone.GetLocations().Length == 1,
            "fixture: two new Zerglings, the new Crocolisk, the starting Crocolisk and the Location");
        Check(fresh.All(z => z[GameTag.RUSH] == 0 && !z.IsRush) && newCroco[GameTag.RUSH] == 0
            && fresh.All(z => !HasAnyAttackOption(p1, z)) && !HasAnyAttackOption(p1, newCroco),
            "before the Deathrattle the newly summoned Zerglings and Crocolisk have no Rush and cannot attack");
        Check(p1.BoardZone.Where(m => m.Card.Id == Crocolisk).All(m => m[GameTag.RUSH] == 0),
            "both friendly Crocolisks have no Rush");
        Check(p2.BoardZone.Single(m => m.Card.Id == Zergling)[GameTag.RUSH] == 0, "the enemy Zergling has no Rush");

        // Final charge: the Location retires before the effect, adds another Zergling, then its Deathrattle gives our
        // Zerg minions Rush for this turn.
        int handBeforeFinal = p1.HandZone.Count;
        ActivateLocation(game, p1, location);
        Check(location.Zone == p1.GraveyardZone && p1.BoardZone.GetLocations().Length == 0
            && p1.BoardZone.GetLocations().All(l => l.Card.Id != Pool) && p1.HandZone.Count == handBeforeFinal + 1
            && p1.HandZone.Count(c => c.Card.Id == Zergling) == 3,
            "the final activation adds a Zergling and retires the Location: hand=" + p1.HandZone.Count);
        Check(CountAura(p1, ZergRush) == 1 && CountAura(p2, ZergRush) == 0
            && p1.AppliedEnchantments.Single(e => e.Card.Id == ZergRush).Controller == p1,
            "the Deathrattle installs one Zerg Rush one-turn aura on the controller only");
        Check(fresh.All(z => z[GameTag.RUSH] == 1 && z.IsRush && EnchantCount(z, ZergRushGranted) == 1)
            && newCroco[GameTag.RUSH] == 0 && !newCroco.IsRush && EnchantCount(newCroco, ZergRushGranted) == 0,
            "existing friendly Zerg minions have Rush and Zerg Rush!; the non-Zerg Crocolisk does not");
        Check(p1.BoardZone.Where(m => m.Card.Id == Crocolisk).All(m => m[GameTag.RUSH] == 0),
            "both friendly Crocolisks stay without Rush");
        Check(p2.BoardZone.Single(m => m.Card.Id == Zergling)[GameTag.RUSH] == 0
            && p2.BoardZone.Single(m => m.Card.Id == Ogre)[GameTag.RUSH] == 0,
            "the enemy Zergling and Ogre are unaffected");
        var enemyOgre = p2.BoardZone.Single(m => m.Card.Id == Ogre);
        var enemyZerg = p2.BoardZone.Single(m => m.Card.Id == Zergling);
        Check(fresh.All(z => HasAttackOption(p1, z, enemyOgre) && HasAttackOption(p1, z, enemyZerg)
            && !HasAttackOption(p1, z, p2.Hero)),
            "Rush lets the newly summoned Zerglings attack enemy minions, but not the enemy hero");
        Check(!HasAnyAttackOption(p1, newCroco), "the newly played non-Zerg Crocolisk still cannot attack");

        // One attack actually resolves: the Zergling dies to the 6/7 Ogre but deals 1.
        var attacker = fresh[0];
        Attack(game, p1, attacker, enemyOgre);
        Check(enemyOgre.Damage == 1 && attacker.Zone == p1.GraveyardZone && fresh[1].Zone == p1.BoardZone
            && fresh[1][GameTag.RUSH] == 1, "the Rush attack resolves and leaves the other Zergling with Rush");

        // A Zerg minion summoned after the Deathrattle this turn also gets Rush.
        var remainingZerg = fresh[1];
        int handBeforeLate = p1.HandZone.Count;
        var late = (Minion)InHand(p1, Zergling);
        PlayCard(game, p1, late, mana: 10);
        var lateToken = p1.BoardZone.Single(m => m.Card.Id == Zergling && m.Id != remainingZerg.Id && m.Id != late.Id);
        Check(p1.HandZone.Count == handBeforeLate - 1 && p1.BoardZone.Count(m => m.Card.Id == Zergling) == 3
            && late[GameTag.RUSH] == 1 && late.IsRush && lateToken[GameTag.RUSH] == 1 && lateToken.IsRush
            && EnchantCount(late, ZergRushGranted) == 1 && EnchantCount(lateToken, ZergRushGranted) == 1,
            "a Zergling played after the Deathrattle, and the Zergling it summons, both gain Rush: "
            + late[GameTag.RUSH] + "/" + lateToken[GameTag.RUSH]);
        Check(HasAttackOption(p1, lateToken, enemyOgre) && !HasAttackOption(p1, lateToken, p2.Hero)
            && HasAttackOption(p1, late, enemyOgre) && !HasAttackOption(p1, late, p2.Hero),
            "the late Zerglings can attack enemy minions immediately and cannot attack the hero");
        Check(CountAura(p1, ZergRush) == 1, "the player aura remains one after later summons");

        // End of our turn: the one-turn aura and every granted Rush enchantment disappear.
        EndTurn(game, p1);
        Check(CountAura(p1, ZergRush) == 0 && p1.BoardZone.Where(m => m.Card.Id == Zergling)
            .All(z => z[GameTag.RUSH] == 0 && !z.IsRush && EnchantCount(z, ZergRushGranted) == 0),
            "Rush expires at the end of the turn on all Zerg minions: "
            + string.Join(",", p1.BoardZone.Where(m => m.Card.Id == Zergling).Select(z => z[GameTag.RUSH])));
        Check(p1.BoardZone.All(m => EnchantCount(m, ZergRushGranted) == 0) && newCroco[GameTag.RUSH] == 0,
            "every Zerg Rush! grant is removed at end of turn");
        Check(p2.BoardZone.Single(m => m.Card.Id == Zergling)[GameTag.RUSH] == 0
            && p2.BoardZone.Single(m => m.Card.Id == Ogre)[GameTag.RUSH] == 0,
            "the opponent's minions never had Rush");

        // On the following own turn a newly played Zergling has no lingering Rush.
        EndTurn(game, p2);
        Check(game.CurrentPlayer == p1 && CountAura(p1, ZergRush) == 0, "the following own turn has no lingering aura");
        Check(p1.BoardZone.Where(m => m.Card.Id == Zergling).All(z => z[GameTag.RUSH] == 0 && !z.IsRush),
            "Zerg minions keep no Rush on the following turn");
        Check(p1.HandZone.Count(c => c.Card.Id == Zergling) == 2,
            "two generated Zerglings remain in hand: " + p1.HandZone.Count(c => c.Card.Id == Zergling));
    }

    private static void SpawningPoolDestroyedAndOverflow()
    {
        // Destroyed before its charges are spent: the Deathrattle still fires once and grants Rush.
        var destroyed = NewGame(p1Hand: new[] { Pool, Zergling }, p1Deck: Repeat(Crocolisk, 10),
            p2Hand: new[] { Crocolisk }, p2Deck: Repeat(Crocolisk, 10),
            p1Board: new[] { Zergling }, p2Board: new[] { Ogre });
        var d1 = destroyed.Player1;
        var d2 = destroyed.Player2;
        PlayCard(destroyed, d1, InHand(d1, Pool), mana: 10);
        var location = d1.BoardZone.GetLocations().Single();
        Check(location.Durability == 2 && CountAura(d1, ZergRush) == 0, "fixture: untouched 2-Durability Location");
        location.Destroy();
        destroyed.DeathProcessingAndAuraUpdate();
        Check(location.Zone == d1.GraveyardZone && d1.BoardZone.GetLocations().Length == 0
            && CountAura(d1, ZergRush) == 1 && d1.AppliedEnchantments.Count(e => e.Card.Id == ZergRush) == 1,
            "destroying the Location early triggers its Deathrattle exactly once: aura=" + CountAura(d1, ZergRush));
        Check(d1.BoardZone.Single(m => m.Card.Id == Zergling)[GameTag.RUSH] == 1
            && EnchantCount(d1.BoardZone.Single(m => m.Card.Id == Zergling), ZergRushGranted) == 1
            && d2.BoardZone.Single(m => m.Card.Id == Ogre)[GameTag.RUSH] == 0,
            "the early destruction grants Rush to our Zerg minion only");
        destroyed.DeathProcessingAndAuraUpdate();
        Check(CountAura(d1, ZergRush) == 1 && d1.GraveyardZone.Contains(location),
            "further death processing does not trigger the Deathrattle a second time");
        EndTurn(destroyed, d1);
        Check(CountAura(d1, ZergRush) == 0 && d1.BoardZone.Single(m => m.Card.Id == Zergling)[GameTag.RUSH] == 0,
            "the early-destruction Rush still expires at end of turn");

        // Hand full on activation: the added Zergling is burned, hand size stays 10, and durability still drops.
        var overflow = NewGame(p1Hand: new[] { Pool }.Concat(Enumerable.Repeat(Crocolisk, 8)).ToArray(),
            p1Deck: Repeat(Crocolisk, 10), p2Hand: new[] { Crocolisk }, p2Deck: Repeat(Crocolisk, 10),
            p1Board: new[] { Zergling });
        var o1 = overflow.Player1;
        Check(o1.HandZone.Count == 10, "fixture: full hand with Spawning Pool");
        PlayCard(overflow, o1, InHand(o1, Pool), mana: 10);
        while (o1.HandZone.Count < 10) PlayToHand(o1, Crocolisk);
        var oLocation = o1.BoardZone.GetLocations().Single();
        int burnedBefore = o1.GraveyardZone.Count(c => c.Card.Id == Zergling);
        ActivateLocation(overflow, o1, oLocation);
        Check(o1.HandZone.Count == 10 && o1.GraveyardZone.Count(c => c.Card.Id == Zergling) == burnedBefore + 1
            && oLocation.Durability == 1 && oLocation.Zone == o1.BoardZone,
            "a Zergling added to a full hand is burned; the Location still spends a Durability: hand=" + o1.HandZone.Count);

        // History-free games: the Zerg Rush aura still grants and removes Rush without enchantment actors.
        var noHistory = NewGame(p1Hand: new[] { Pool, Zergling }, p1Deck: Repeat(Crocolisk, 10),
            p2Hand: new[] { Crocolisk }, p2Deck: Repeat(Crocolisk, 10),
            p1Board: new[] { Zergling }, p2Board: new[] { Ogre }, history: false);
        var n1 = noHistory.Player1;
        PlayCard(noHistory, n1, InHand(n1, Pool), mana: 10);
        var nLocation = n1.BoardZone.GetLocations().Single();
        ActivateLocation(noHistory, n1, nLocation);
        EndTurn(noHistory, n1);
        EndTurn(noHistory, noHistory.Player2);
        EndTurn(noHistory, n1);
        EndTurn(noHistory, noHistory.Player2);
        Check(HasActivateOption(n1, nLocation), "history-free fixture: the Location reopened on the turn after next");
        ActivateLocation(noHistory, n1, nLocation);
        Check(CountAura(n1, ZergRush) == 1
            && n1.BoardZone.Where(m => m.Card.Id == Zergling).All(z => z[GameTag.RUSH] == 1 && z.IsRush),
            "history-free: the Zerg Rush aura grants Rush without history actors");
        EndTurn(noHistory, n1);
        Check(CountAura(n1, ZergRush) == 0
            && n1.BoardZone.Where(m => m.Card.Id == Zergling).All(z => z[GameTag.RUSH] == 0 && !z.IsRush),
            "history-free: the Zerg Rush aura expires at end of turn");
    }

    private static void SpawningPoolCloneAndSnapshot()
    {
        var game = NewGame(p1Hand: new[] { Pool, Zergling, Zergling }, p1Deck: Repeat(Crocolisk, 10),
            p2Hand: new[] { Crocolisk }, p2Deck: Repeat(Crocolisk, 10),
            p1Board: new[] { Zergling }, p2Board: new[] { Ogre });
        var p1 = game.Player1;
        PlayCard(game, p1, InHand(p1, Pool), mana: 10);
        var location = p1.BoardZone.GetLocations().Single();
        ActivateLocation(game, p1, location);
        Check(location.Durability == 1 && location[GameTag.LOCATION_ACTION_COOLDOWN] == 1
            && p1.HandZone.Count(c => c.Card.Id == Zergling) == 3 && CountAura(p1, ZergRush) == 0,
            "fixture: Location at 1 Durability on cooldown after one activation");

        // Snapshot the waiting final charge; the restored game refreshes, activates and triggers the Deathrattle.
        byte[] snapshot = game.SaveSnapshot();
        var restored = Game.LoadSnapshot(snapshot);
        var r1 = restored.Player1;
        var rLocation = r1.BoardZone.GetLocations().Single();
        Check(rLocation.Card.Id == Pool && rLocation.Durability == 1 && rLocation[GameTag.LOCATION_ACTION_COOLDOWN] == 1
            && r1.HandZone.Count(c => c.Card.Id == Zergling) == 3,
            "snapshot restores the Location, its spent charge, cooldown and the generated Zerglings");
        EndTurn(restored, r1);
        EndTurn(restored, r1.Opponent);
        Check(!HasActivateOption(r1, rLocation), "the restored Location is still closed on the next own turn");
        EndTurn(restored, r1);
        EndTurn(restored, r1.Opponent);
        Check(HasActivateOption(r1, rLocation), "the restored Location reopens on the turn after next");
        ActivateLocation(restored, r1, rLocation);
        var rExisting = r1.BoardZone.Single(m => m.Card.Id == Zergling);
        Check(rLocation.Zone == r1.GraveyardZone && CountAura(r1, ZergRush) == 1
            && rExisting[GameTag.RUSH] == 1 && EnchantCount(rExisting, ZergRushGranted) == 1,
            "the restored final charge triggers the Deathrattle and grants Rush to Zerg minions");
        var rLate = InHand(r1, Zergling);
        PlayCard(restored, r1, rLate, mana: 10);
        var rLateToken = r1.BoardZone.Single(m => m.Card.Id == Zergling && m.Id != rExisting.Id && m.Id != rLate.Id);
        Check(rLate[GameTag.RUSH] == 1 && rLateToken[GameTag.RUSH] == 1,
            "the restored aura also grants Rush to Zerg minions summoned later in the turn");
        EndTurn(restored, r1);
        Check(CountAura(r1, ZergRush) == 0 && r1.BoardZone.Where(m => m.Card.Id == Zergling).All(z => z[GameTag.RUSH] == 0),
            "the restored aura expires at end of turn");

        // The original game still has its waiting Location; clone it and process the clone independently.
        Check(location.Zone == p1.BoardZone && p1.BoardZone.GetLocations().Length == 1
            && CountAura(p1, ZergRush) == 0 && p1.HandZone.Count(c => c.Card.Id == Zergling) == 3,
            "the original game keeps its waiting Location untouched by the restored copy");
        var clone = game.CloneExact();
        var c1 = clone.Player1;
        var cLocation = c1.BoardZone.GetLocations().Single();
        Check(cLocation.Card.Id == Pool && cLocation.Durability == 1 && cLocation[GameTag.LOCATION_ACTION_COOLDOWN] == 1,
            "CloneExact copies the Location state");
        EndTurn(clone, c1);
        EndTurn(clone, c1.Opponent);
        Check(!HasActivateOption(c1, cLocation), "the cloned Location is still closed on the next own turn");
        EndTurn(clone, c1);
        EndTurn(clone, c1.Opponent);
        Check(HasActivateOption(c1, cLocation), "the cloned Location reopens on the turn after next");
        ActivateLocation(clone, c1, cLocation);
        Check(cLocation.Zone == c1.GraveyardZone && CountAura(c1, ZergRush) == 1
            && c1.BoardZone.Where(m => m.Card.Id == Zergling).All(z => z[GameTag.RUSH] == 1),
            "the clone's final activation triggers its own Deathrattle and Rush");
        Check(location.Zone == p1.BoardZone && CountAura(p1, ZergRush) == 0
            && p1.BoardZone.Single(m => m.Card.Id == Zergling)[GameTag.RUSH] == 0
            && p1.HandZone.Count(c => c.Card.Id == Zergling) == 3,
            "the original Location and Zerglings are unaffected by the clone's activation");
        EndTurn(clone, c1);
        Check(CountAura(c1, ZergRush) == 0 && c1.BoardZone.Where(m => m.Card.Id == Zergling).All(z => z[GameTag.RUSH] == 0),
            "the clone's Rush expires at its own end of turn");
        Check(location.Zone == p1.BoardZone && p1.HandZone.Count(c => c.Card.Id == Zergling) == 3,
            "the original still holds its Location for its own final activation");
    }

    // ------------------------------------------------------------------ VAC_501 极限追逐者阿兰娜

    private static void ArannaSpellFatigueAndArmor()
    {
        var game = NewGame(p1Hand: new[] { Aranna, Fireball }, p1Deck: new[] { Crocolisk },
            p2Hand: new[] { Crocolisk }, p2Deck: Repeat(Crocolisk, 10));
        var p1 = game.Player1;
        var p2 = game.Player2;
        Check(p1.HandZone.Count == 3 && p1.DeckZone.Count == 0 && p1.Hero.Health == 30,
            "fixture: Aranna, Fireball, the opening draw consumed the one deck card");
        PlayCard(game, p1, InHand(p1, Aranna), mana: 5);
        var aranna = p1.BoardZone.Single(m => m.Card.Id == Aranna);
        Check(p1.UsedMana == 5 && aranna.AttackDamage == 5 && aranna.Health == 6 && aranna.Damage == 0,
            "Aranna enters as a 5/6 for 5 mana");

        // Our own Fireball at our hero: with the enemy hero as the only enemy, all 6 damage goes there.
        PlayCard(game, p1, InHand(p1, Fireball), target: p1.Hero, mana: 10);
        Check(p1.Hero.Health == 30 && p1.Hero.Damage == 0 && p1.Hero.Armor == 0
            && p2.Hero.Health == 24 && p2.Hero.Damage == 6 && aranna.Damage == 0
            && p1.GraveyardZone.Any(c => c.Card.Id == Fireball),
            "our own Fireball at our hero is redirected to the enemy hero: ours=" + p1.Hero.Health
            + " theirs=" + p2.Hero.Health + " aranna=" + aranna.Damage);

        // Fatigue drawn on our turn is redirected too, keeping its fatigue flag and increasing counter.
        Generic.Draw(p1);
        Check(p1.Hero.Health == 30 && p1.Hero.Damage == 0 && p1.Hero.Fatigue == 1
            && p2.Hero.Health == 23 && p2.Hero.Damage == 7,
            "fatigue 1 on our turn is redirected to the enemy hero: ours=" + p1.Hero.Health + " theirs=" + p2.Hero.Health);
        Generic.Draw(p1);
        Check(p1.Hero.Health == 30 && p1.Hero.Damage == 0 && p1.Hero.Fatigue == 2
            && p2.Hero.Health == 21 && p2.Hero.Damage == 9,
            "fatigue 2 on our turn is redirected as well: ours=" + p1.Hero.Health + " theirs=" + p2.Hero.Health);

        // The natural turn-start draw on our next turn is fatigue and is redirected the same way.
        var start = NewGame(p1Hand: new[] { Aranna }, p1Deck: new[] { Crocolisk },
            p2Hand: new[] { Crocolisk }, p2Deck: Repeat(Crocolisk, 10));
        var s1 = start.Player1;
        var s2 = start.Player2;
        Check(s1.DeckZone.Count == 0 && s1.Hero.Health == 30, "fixture: opening draw consumed the deck");
        PlayCard(start, s1, InHand(s1, Aranna), mana: 10);
        EndTurn(start, s1);
        EndTurn(start, s2);
        Check(start.CurrentPlayer == s1 && s1.Hero.Health == 30 && s1.Hero.Fatigue == 1
            && s2.Hero.Health == 29 && s2.Hero.Damage == 1 && s1.DeckZone.Count == 0,
            "the turn-start fatigue draw on our turn is redirected to the enemy hero: ours=" + s1.Hero.Health
            + " theirs=" + s2.Hero.Health);

        // Bolf-consistent Armor ordering: Armor absorbs its share of the hit first; only the remaining amount that
        // would reach Health is redirected. A 6-damage Fireball through 2 Armor redirects 4 and consumes the Armor.
        var armor = NewGame(p1Hand: new[] { Aranna, Fireball }, p1Deck: new[] { Crocolisk },
            p2Hand: new[] { Crocolisk }, p2Deck: Repeat(Crocolisk, 10));
        var a1 = armor.Player1;
        var a2 = armor.Player2;
        PlayCard(armor, a1, InHand(a1, Aranna), mana: 10);
        a1.Hero.GainArmor(a1.Hero.HeroPower, 2);
        Check(a1.Hero.Armor == 2, "fixture: 2 Armor on our hero");
        PlayCard(armor, a1, InHand(a1, Fireball), target: a1.Hero, mana: 10);
        Check(a1.Hero.Health == 30 && a1.Hero.Damage == 0 && a1.Hero.Armor == 0
            && a2.Hero.Health == 26 && a2.Hero.Damage == 4,
            "Armor absorbs 2 first and the remaining 4 is redirected to the enemy hero: armor=" + a1.Hero.Armor
            + " ours=" + a1.Hero.Health + " theirs=" + a2.Hero.Health);
    }

    private static void ArannaTurnScopeAndSilence()
    {
        var game = NewGame(p1Hand: new[] { Aranna, Fireball }, p1Deck: new[] { Crocolisk },
            p2Hand: new[] { Fireball }, p2Deck: Repeat(Crocolisk, 10), p2Board: new[] { Crocolisk });
        var p1 = game.Player1;
        var p2 = game.Player2;
        PlayCard(game, p1, InHand(p1, Aranna), mana: 10);
        EndTurn(game, p1);
        Check(game.CurrentPlayer == p2, "fixture: opponent's turn");
        PlayCard(game, p2, InHand(p2, Fireball), target: p1.Hero, mana: 10);
        Check(p2.Hero.Health == 30 && p2.Hero.Damage == 0, "after the opponent's Fireball their hero is still at 30: "
            + p2.Hero.Health + "/" + p2.Hero.Damage + " our board=" + string.Join(",", p1.BoardZone.Select(m => m.Card.Id + ":" + m.Damage))
            + " their board=" + string.Join(",", p2.BoardZone.Select(m => m.Card.Id + ":" + m.Damage)));
        Check(p1.Hero.Health == 24 && p1.Hero.Damage == 6 && p2.Hero.Health == 30
            && p1.BoardZone.Single().Damage == 0,
            "on the opponent's turn a Fireball at our hero is not redirected: ours=" + p1.Hero.Health
            + " theirs=" + p2.Hero.Health);
        var attacker = p2.BoardZone.Single(m => m.Card.Id == Crocolisk);
        attacker.IsExhausted = false;
        Attack(game, p2, attacker, p1.Hero);
        Check(p1.Hero.Health == 22 && p1.Hero.Damage == 8 && p2.Hero.Health == 30,
            "enemy combat damage on the opponent's turn is not redirected either: ours=" + p1.Hero.Health
            + " theirs=" + p2.Hero.Health + "/" + p2.Hero.Damage);
        attacker.Destroy();
        game.DeathProcessingAndAuraUpdate();
        Check(attacker.Zone == p2.GraveyardZone, "fixture: the attacker leaves play so only the enemy hero remains");
        Check(p2.Hero.Health == 30, "after the attacker dies the enemy hero is still at 30: " + p2.Hero.Health + "/" + p2.Hero.Damage);
        EndTurn(game, p2);
        Check(game.CurrentPlayer == p1, "fixture: our turn again");
        Check(p2.Hero.Health == 29 && p2.Hero.Damage == 1 && p2.BoardZone.Count == 0 && p1.DeckZone.Count == 0,
            "fixture before our Fireball: our empty deck's turn-start fatigue 1 was redirected to the enemy hero: "
            + p2.Hero.Health + "/" + p2.Hero.Damage + " board=" + p2.BoardZone.Count);
        PlayCard(game, p1, InHand(p1, Fireball), target: p1.Hero, mana: 10);
        Check(p1.Hero.Health == 22 && p1.Hero.Damage == 8 && p2.Hero.Health == 23 && p2.Hero.Damage == 7,
            "the same self-Fireball on our turn is redirected to the enemy hero: ours=" + p1.Hero.Health
            + " theirs=" + p2.Hero.Health + "/" + p2.Hero.Damage + " aranna=" + p1.BoardZone.Single().Damage);

        // Silenced Aranna: the trigger is gone and our own-tick damage hits our hero normally.
        var silence = NewGame(p1Hand: new[] { Aranna, Fireball }, p1Deck: new[] { Crocolisk },
            p2Hand: new[] { Crocolisk }, p2Deck: Repeat(Crocolisk, 10));
        var q1 = silence.Player1;
        var q2 = silence.Player2;
        PlayCard(silence, q1, InHand(q1, Aranna), mana: 10);
        var aranna = q1.BoardZone.Single(m => m.Card.Id == Aranna);
        aranna.Silence();
        PlayCard(silence, q1, InHand(q1, Fireball), target: q1.Hero, mana: 10);
        Check(aranna[GameTag.SILENCED] == 1 && q1.Hero.Health == 24 && q1.Hero.Damage == 6
            && q2.Hero.Health == 30 && q2.Hero.Damage == 0,
            "a silenced Aranna no longer redirects: ours=" + q1.Hero.Health + " theirs=" + q2.Hero.Health);

        // Destroyed Aranna: no lingering trigger after death processing.
        var dead = NewGame(p1Hand: new[] { Aranna, Fireball }, p1Deck: new[] { Crocolisk },
            p2Hand: new[] { Crocolisk }, p2Deck: Repeat(Crocolisk, 10));
        var d1 = dead.Player1;
        var d2 = dead.Player2;
        PlayCard(dead, d1, InHand(d1, Aranna), mana: 10);
        var deadAranna = d1.BoardZone.Single(m => m.Card.Id == Aranna);
        deadAranna.Destroy();
        dead.DeathProcessingAndAuraUpdate();
        Check(deadAranna.Zone == d1.GraveyardZone, "fixture: Aranna destroyed");
        PlayCard(dead, d1, InHand(d1, Fireball), target: d1.Hero, mana: 10);
        Check(d1.Hero.Health == 24 && d1.Hero.Damage == 6 && d2.Hero.Health == 30 && d2.Hero.Damage == 0,
            "a dead Aranna no longer redirects: ours=" + d1.Hero.Health + " theirs=" + d2.Hero.Health);
    }

    private static void ArannaRandomEnemyAndCombat()
    {
        // With the enemy hero and three 6/7 Ogres, a self-Fireball sends all 6 damage to exactly one random enemy.
        var targets = new HashSet<string>();
        for (int seed = 1; seed <= 24; seed++)
        {
            var game = NewGame(p1Hand: new[] { Aranna, Fireball }, p1Deck: new[] { Crocolisk },
                p2Hand: new[] { Crocolisk }, p2Deck: Repeat(Crocolisk, 10),
                p2Board: new[] { Ogre, Ogre, Ogre }, seed: seed);
            var p1 = game.Player1;
            var p2 = game.Player2;
            PlayCard(game, p1, InHand(p1, Aranna), mana: 10);
            PlayCard(game, p1, InHand(p1, Fireball), target: p1.Hero, mana: 10);
            var ogres = p2.BoardZone.Where(m => m.Card.Id == Ogre).OrderBy(m => m.Id).ToArray();
            var damaged = ogres.Where(m => m.Damage > 0).ToArray();
            int total = p2.Hero.Damage + ogres.Sum(m => m.Damage);
            int hitCount = (p2.Hero.Damage > 0 ? 1 : 0) + damaged.Length;
            Check(p1.Hero.Health == 30 && p1.Hero.Damage == 0 && p1.BoardZone.Single().Damage == 0,
                "seed " + seed + ": the hero takes no damage while Aranna redirects");
            Check(ogres.Length == 3 && ogres.All(m => m.Zone == p2.BoardZone) && total == 6 && hitCount == 1,
                "seed " + seed + ": exactly one random enemy takes the 6 redirected damage: hero=" + p2.Hero.Damage
                + " ogres=" + string.Join(",", ogres.Select(m => m.Damage)));
            targets.Add(p2.Hero.Damage > 0 ? "hero" : "ogre" + p2.BoardZone.ToList().IndexOf(damaged[0]));
        }
        Check(targets.Count >= 2, "redirected damage reaches different random enemies across seeds: "
            + string.Join(",", targets.OrderBy(t => t)));

        // Combat: the hero attacks an 11-Health Ogre and the 6 retaliation damage is redirected to a random enemy.
        // Every enemy survives, so the 4 attack damage plus the 6 redirected damage add up to exactly 10.
        for (int seed = 1; seed <= 4; seed++)
        {
            var game = NewGame(p1Hand: new[] { Aranna, Marrowslicer }, p1Deck: new[] { Crocolisk },
                p2Hand: new[] { Crocolisk }, p2Deck: Repeat(Crocolisk, 10),
                p2Board: new[] { Ogre, Ogre }, seed: seed);
            var p1 = game.Player1;
            var p2 = game.Player2;
            PlayCard(game, p1, InHand(p1, Aranna), mana: 10);
            PlayCard(game, p1, InHand(p1, Marrowslicer), mana: 10);
            var aranna = p1.BoardZone.Single(m => m.Card.Id == Aranna);
            var defender = p2.BoardZone.First(m => m.Card.Id == Ogre);
            Generic.AddEnchantmentBlock(game, Cards.FromId("RLK_051e"), p2.Hero, defender);
            Generic.AddEnchantmentBlock(game, Cards.FromId("RLK_051e"), p2.Hero, defender);
            Check(p1.Hero.AttackDamage == 4 && defender.AttackDamage == 6 && defender.Health == 17,
                "fixture: 4-Attack hero and a 6/17 Ogre (Health only): " + p1.Hero.AttackDamage + " vs "
                + defender.AttackDamage + "/" + defender.Health);
            Check(game.Process(HeroAttackTask.Any(p1, defender)), "the hero attacks the Ogre");
            var ogres = p2.BoardZone.Where(m => m.Card.Id == Ogre).ToArray();
            Check(p1.Hero.Health == 30 && p1.Hero.Damage == 0 && aranna.Damage == 0,
                "seed " + seed + ": the 6 combat retaliation does not reach our hero: " + p1.Hero.Health);
            Check(ogres.Length == 2 && ogres.All(m => m.Zone == p2.BoardZone) && defender.Damage >= 4
                && p2.Hero.Damage + ogres.Sum(m => m.Damage) == 10 && p1.Hero.Weapon.Durability == 1,
                "seed " + seed + ": 4 attack + 6 redirected = 10 enemy damage: hero=" + p2.Hero.Damage
                + " ogres=" + string.Join(",", ogres.Select(m => m.Damage)) + " weapon=" + p1.Hero.Weapon.Durability);
        }
    }

    private static void ArannaCloneAndSnapshot()
    {
        var game = NewGame(p1Hand: new[] { Aranna, Fireball }, p1Deck: new[] { Crocolisk },
            p2Hand: new[] { Crocolisk }, p2Deck: Repeat(Crocolisk, 10));
        var p1 = game.Player1;
        var p2 = game.Player2;
        PlayCard(game, p1, InHand(p1, Aranna), mana: 10);
        Check(p1.BoardZone.Any(m => m.Card.Id == Aranna) && p1.HandZone.Count == 2 && p2.Hero.Health == 30,
            "fixture: Aranna in play, Fireball in hand");

        byte[] snapshot = game.SaveSnapshot();
        var restored = Game.LoadSnapshot(snapshot);
        var r1 = restored.Player1;
        var r2 = restored.Player2;
        Check(r1.BoardZone.Any(m => m.Card.Id == Aranna),
            "snapshot restores Aranna and her trigger");
        PlayCard(restored, r1, InHand(r1, Fireball), target: r1.Hero, mana: 10);
        Check(r1.Hero.Health == 30 && r1.Hero.Damage == 0 && r2.Hero.Health == 24 && r2.Hero.Damage == 6,
            "the restored Aranna redirects a self-Fireball: ours=" + r1.Hero.Health + " theirs=" + r2.Hero.Health);
        Check(p1.Hero.Health == 30 && p2.Hero.Health == 30 && p1.HandZone.Count == 2,
            "the original game is untouched by the restored copy");

        var clone = game.CloneExact();
        var c1 = clone.Player1;
        var c2 = clone.Player2;
        Check(c1.BoardZone.Any(m => m.Card.Id == Aranna) && c1.HandZone.Count == 2,
            "CloneExact copies Aranna and the hand");
        PlayCard(clone, c1, InHand(c1, Fireball), target: c1.Hero, mana: 10);
        Check(c1.Hero.Health == 30 && c1.Hero.Damage == 0 && c2.Hero.Health == 24 && c2.Hero.Damage == 6,
            "the cloned Aranna redirects a self-Fireball: ours=" + c1.Hero.Health + " theirs=" + c2.Hero.Health);
        Check(p1.Hero.Health == 30 && p2.Hero.Health == 30 && p1.HandZone.Count == 2,
            "the original Aranna game is untouched by the clone");
    }

    // ------------------------------------------------------------------ SW_039 一决胜负 (Questline)

    private static void QuestlineStageOne()
    {
        var game = NewGame(p1Hand: new[] { FinalShowdown }, p1Deck: Repeat(Yeti, 20),
            p2Hand: new[] { Crocolisk }, p2Deck: Repeat(Crocolisk, 10));
        var p1 = game.Player1;
        var opening = InHand(p1, Yeti);
        Check(p1.HandZone.Count == 2 && p1.DeckZone.Count == 19, "fixture: Final Showdown and the opening-draw Yeti");
        PlayCard(game, p1, InHand(p1, FinalShowdown), mana: 10);
        var stage1 = p1.SecretZone.ModernQuests.SingleOrDefault();
        Check(stage1 != null && stage1.Card.Id == FinalShowdown && stage1.Zone == p1.SecretZone
            && p1.SecretZone.Quest == null && stage1.QuestProgress == 0 && stage1.QuestTotalProgress == 5
            && stage1.IsQuest && !p1.GraveyardZone.Contains(stage1) && p1.HandZone.Count == 1,
            "playing Final Showdown installs the Questline at 0/5; the opening draw earlier this turn is not counted: "
            + (stage1 == null ? "null" : stage1.QuestProgress + "/" + stage1.QuestTotalProgress));
        Check(opening.Cost == 4 && !HasEnchant(opening, FastMoves),
            "the card drawn before the Questline was played is undiscounted");

        for (int i = 1; i <= 4; i++)
        {
            var drawn = Generic.Draw(p1);
            Check(drawn != null && drawn.Card.Id == Yeti && drawn.Cost == 4 && !HasEnchant(drawn, FastMoves)
                && !HasEnchant(drawn, FasterMoves), "draw " + i + " before any reward is undiscounted: " + drawn.Cost);
            Check(stage1.QuestProgress == i && stage1.QuestTotalProgress == 5 && stage1.Zone == p1.SecretZone,
                "draw " + i + " advances Final Showdown to " + stage1.QuestProgress + "/5");
        }
        Check(p1.HandZone.Count == 5 && p1.DeckZone.Count == 15, "fixture: five cards in hand after four draws");

        var completing = Generic.Draw(p1);
        Check(completing != null && completing.Cost == 4 && !HasEnchant(completing, FastMoves)
            && !HasEnchant(completing, FasterMoves),
            "the drawing card itself does not receive the reward it completes: " + completing.Cost);
        var stage2 = p1.SecretZone.ModernQuests.SingleOrDefault();
        Check(stage2 != null && stage2.Card.Id == GainMomentum && stage2.Zone == p1.SecretZone
            && stage2.QuestProgress == 0 && stage2.QuestTotalProgress == 6
            && p1.GraveyardZone.Contains(stage1) && !p1.GraveyardZone.Contains(stage2) && p1.HandZone.Count == 6,
            "the fifth draw completes Final Showdown, retires it and installs Gain Momentum at 0/6: "
            + (stage2 == null ? "null" : stage2.QuestProgress + "/" + stage2.QuestTotalProgress));

        var sixth = Generic.Draw(p1);
        Check(sixth != null && sixth.Card.Id == Yeti && sixth.Cost == 3 && HasEnchant(sixth, FastMoves)
            && EnchantCount(sixth, FastMoves) == 1 && !HasEnchant(sixth, FasterMoves),
            "the first card drawn after the reward gets Fast Moves (-1): " + sixth.Cost);
        Check(stage2.QuestProgress == 1 && p1.HandZone.Count == 7
            && p1.HandZone.Count(c => c.Cost == 4) == 6 && p1.HandZone.Count(c => HasEnchant(c, FastMoves)) == 1,
            "Gain Momentum advances to 1/6; only the sixth draw is discounted: hand=" + p1.HandZone.Count
            + " cost4=" + p1.HandZone.Count(c => c.Cost == 4) + " fast=" + p1.HandZone.Count(c => HasEnchant(c, FastMoves)));
        Check(p1.DeckZone.All(c => c.Cost == 4 && !HasEnchant(c, FastMoves) && !HasEnchant(c, FasterMoves)),
            "cards still in the deck keep their printed cost and carry no draw-reward enchantment");

        EndTurn(game, p1);
        Check(sixth.Zone == p1.HandZone && sixth.Cost == 3 && HasEnchant(sixth, FastMoves)
            && stage2.QuestProgress == 0,
            "Fast Moves persists in hand after the turn ends and progress resets: cost=" + sixth.Cost
            + " progress=" + stage2.QuestProgress);
        EndTurn(game, game.Player2);
        var turnDraw = p1.HandZone.Last();
        Check(p1.HandZone.Count == 8 && turnDraw.Card.Id == Yeti && turnDraw.Cost == 3 && HasEnchant(turnDraw, FastMoves)
            && stage2.QuestProgress == 1,
            "the next turn's natural draw gets Fast Moves and advances Gain Momentum to 1/6: cost=" + turnDraw.Cost
            + " progress=" + stage2.QuestProgress);
    }

    private static void QuestlineFasterMovesAndKurtrus()
    {
        var game = NewGame(p1Hand: new[] { FinalShowdown }, p1Deck: Repeat(Yeti, 40),
            p2Hand: new[] { Crocolisk }, p2Deck: Repeat(Crocolisk, 10));
        var p1 = game.Player1;
        var opening = InHand(p1, Yeti);
        PlayCard(game, p1, InHand(p1, FinalShowdown), mana: 10);

        // Draws 1..5 complete Final Showdown; the fast Moves card itself is not discounted. Park these cards so the
        // eleven draws of this turn fit comfortably in a ten-card hand.
        for (int i = 1; i <= 5; i++)
        {
            var drawn = Generic.Draw(p1);
            Check(drawn != null && drawn.Card.Id == Yeti && drawn.Cost == 4 && !HasEnchant(drawn, FastMoves)
                && !HasEnchant(drawn, FasterMoves), "draw " + i + " before the reward is undiscounted");
            p1.GraveyardZone.Add(p1.HandZone.Remove(drawn));
        }
        var stage2 = p1.SecretZone.ModernQuests.Single();
        Check(stage2.Card.Id == GainMomentum && stage2.QuestProgress == 0 && stage2.QuestTotalProgress == 6
            && p1.GraveyardZone.Any(c => c.Card.Id == FinalShowdown), "Final Showdown completes and Gain Momentum starts at 0/6");

        // Draws 6..10 get Fast Moves (-1) and advance Gain Momentum to 5/6.
        for (int i = 1; i <= 5; i++)
        {
            var drawn = Generic.Draw(p1);
            Check(drawn != null && drawn.Card.Id == Yeti && drawn.Cost == 3 && HasEnchant(drawn, FastMoves)
                && EnchantCount(drawn, FastMoves) == 1 && !HasEnchant(drawn, FasterMoves),
                "draw " + (5 + i) + " gets Fast Moves (-1): " + drawn.Cost);
            Check(stage2.QuestProgress == i && stage2.QuestTotalProgress == 6 && p1.SecretZone.ModernQuests.Contains(stage2),
                "Gain Momentum progress " + stage2.QuestProgress + "/6");
        }
        Check(p1.HandZone.Count == 6, "fixture: opening Yeti and five Fast Moves Yetis in hand");

        // The sixth draw of Gain Momentum completes it; its reward upgrades every card drawn during Final Showdown's
        // phase this turn from Fast Moves (-1) to Faster Moves (-2).
        var completing = Generic.Draw(p1);
        Check(completing != null && completing.Card.Id == Yeti && completing.Cost == 2
            && HasEnchant(completing, FasterMoves) && EnchantCount(completing, FasterMoves) == 1
            && !HasEnchant(completing, FastMoves) && EnchantCount(completing, FastMoves) == 0,
            "the completing card ends at Faster Moves (-2): " + completing.Cost);
        var stage3 = p1.SecretZone.ModernQuests.Single();
        Check(stage3.Card.Id == CloseThePortal && stage3.QuestProgress == 0 && stage3.QuestTotalProgress == 6
            && p1.GraveyardZone.Contains(stage2) && !p1.GraveyardZone.Contains(stage3),
            "Gain Momentum completes, retires and installs Close the Portal at 0/6 without carrying extra draws");
        var upgraded = p1.HandZone.Where(c => c.Card.Id == Yeti && c.Id != opening.Id).ToArray();
        Check(upgraded.Length == 6 && upgraded.All(c => c.Cost == 2 && HasEnchant(c, FasterMoves)
            && EnchantCount(c, FasterMoves) == 1 && !HasEnchant(c, FastMoves) && EnchantCount(c, FastMoves) == 0),
            "all six cards drawn during Final Showdown's phase are upgraded to Faster Moves (-2): "
            + string.Join(",", upgraded.Select(c => c.Cost)));
        Check(opening.Cost == 4 && !HasEnchant(opening, FastMoves) && !HasEnchant(opening, FasterMoves)
            && p1.DeckZone.All(c => c.Cost == 4 && !HasEnchant(c, FastMoves) && !HasEnchant(c, FasterMoves)),
            "the opening draw and cards still in the deck keep their printed cost");

        // Make room, then draw six for Close the Portal: each gets Faster Moves (-2).
        p1.GraveyardZone.Add(p1.HandZone.Remove(opening));
        foreach (var parked in upgraded.Take(2).ToArray()) p1.GraveyardZone.Add(p1.HandZone.Remove(parked));
        Check(p1.HandZone.Count == 4, "fixture: four cards in hand before Close the Portal's draws");
        for (int i = 1; i <= 5; i++)
        {
            var drawn = Generic.Draw(p1);
            Check(drawn != null && drawn.Card.Id == Yeti && drawn.Cost == 2 && HasEnchant(drawn, FasterMoves)
                && EnchantCount(drawn, FasterMoves) == 1 && !HasEnchant(drawn, FastMoves),
                "Close the Portal draw " + i + " gets Faster Moves only: " + drawn.Cost);
            Check(stage3.QuestProgress == i, "Close the Portal progress " + stage3.QuestProgress + "/6");
        }
        Check(p1.HandZone.Count == 9, "fixture: nine cards in hand before the final draw");
        var finalDraw = Generic.Draw(p1);
        Check(finalDraw != null && finalDraw.Card.Id == Yeti && finalDraw.Cost == 2 && HasEnchant(finalDraw, FasterMoves)
            && p1.HandZone.Count == 10,
            "the final draw enters as the tenth card with Faster Moves: hand=" + p1.HandZone.Count);
        Check(p1.SecretZone.ModernQuests.Count == 0 && p1.GraveyardZone.Contains(stage3)
            && p1.GraveyardZone.Any(c => c.Card.Id == CloseThePortal),
            "six draws complete Close the Portal and retire it");
        Check(p1.PendingQuestRewards.Count == 1 && p1.HandZone.All(c => c.Card.Id != DemonslayerKurtrus),
            "with a full hand Kurtrus waits in PendingQuestRewards: pending=" + p1.PendingQuestRewards.Count);
        var freed = p1.HandZone[0];
        p1.GraveyardZone.Add(p1.HandZone.Remove(freed));
        Check(p1.PendingQuestRewards.Count == 0 && p1.HandZone.Count == 10
            && p1.HandZone.Any(c => c.Card.Id == DemonslayerKurtrus),
            "Kurtrus enters the freed hand slot: hand=" + p1.HandZone.Count);
        var kurtrus = InHand(p1, DemonslayerKurtrus);
        Check(kurtrus.Cost == 5 && !HasEnchant(kurtrus, FasterMoves) && !HasEnchant(kurtrus, LudicrousSpeed),
            "Kurtrus itself is not discounted by the draw rewards: " + kurtrus.Cost);

        // Play Kurtrus: 5-mana 7/7, Battlecry makes future draws cost another (2) less.
        PlayCard(game, p1, kurtrus, mana: 10);
        var kurtrusMinion = p1.BoardZone.SingleOrDefault(m => m.Card.Id == DemonslayerKurtrus);
        Check(kurtrusMinion != null && ((Minion)kurtrusMinion).AttackDamage == 7 && kurtrusMinion.Health == 7
            && p1.HandZone.Count == 9, "Kurtrus enters as a 7/7 and leaves the hand: hand=" + p1.HandZone.Count);
        Check(p1.DeckZone.All(c => c.Cost == 4 && !HasEnchant(c, FasterMoves) && !HasEnchant(c, LudicrousSpeed)),
            "Kurtrus's effect does not touch cards still in the deck");

        var beforeSpeed = p1.HandZone.ToArray();
        foreach (var parked in beforeSpeed.Take(4).ToArray()) p1.GraveyardZone.Add(p1.HandZone.Remove(parked));
        Check(p1.HandZone.Count == 5, "fixture: five cards in hand before the post-Kurtrus draws");
        var fastDrawn = new IPlayable[2];
        for (int i = 0; i < 2; i++)
        {
            var drawn = Generic.Draw(p1);
            fastDrawn[i] = drawn;
            Check(drawn != null && drawn.Card.Id == Yeti && drawn.Cost == 0 && drawn[GameTag.COST] == 0
                && HasEnchant(drawn, FasterMoves) && EnchantCount(drawn, FasterMoves) == 1
                && HasEnchant(drawn, LudicrousSpeed) && EnchantCount(drawn, LudicrousSpeed) == 1
                && !HasEnchant(drawn, FastMoves),
                "a card drawn after Kurtrus costs 4 less (Faster Moves -2 and Ludicrous Speed -2): " + drawn.Cost);
            Check(p1.DeckZone.All(c => c.Cost == 4 && !HasEnchant(c, LudicrousSpeed)),
                "cards remaining in the deck are still printed at 4 after Kurtrus");
        }
        Check(p1.HandZone.Count == 7 && p1.HandZone.Except(fastDrawn).All(c => c.Cost == 2 && HasEnchant(c, FasterMoves)),
            "cards drawn before Kurtrus remain at Faster Moves (-2); the two new cards are the only 0-cost ones: "
            + string.Join(",", p1.HandZone.Select(c => c.Cost)));
    }

    private static void QuestlineTurnResetAndOpponentTurn()
    {
        var game = NewGame(p1Hand: new[] { FinalShowdown }, p1Deck: Repeat(Yeti, 25),
            p2Hand: new[] { Crocolisk }, p2Deck: Repeat(Crocolisk, 10));
        var p1 = game.Player1;
        var p2 = game.Player2;
        PlayCard(game, p1, InHand(p1, FinalShowdown), mana: 10);
        var stage1 = p1.SecretZone.ModernQuests.Single();
        for (int i = 1; i <= 4; i++)
        {
            var drawn = Generic.Draw(p1);
            Check(drawn.Card.Id == Yeti && drawn.Cost == 4 && !HasEnchant(drawn, FastMoves)
                && stage1.QuestProgress == i, "own-turn draw " + i + " advances Final Showdown to " + stage1.QuestProgress + "/5");
            p1.GraveyardZone.Add(p1.HandZone.Remove(drawn));
        }
        Check(stage1.QuestProgress == 4 && p1.SecretZone.ModernQuests.Single().Card.Id == FinalShowdown,
            "fixture: Final Showdown at 4/5 on our turn");

        // End of our turn resets the in-one-turn progress even without a draw.
        EndTurn(game, p1);
        Check(game.CurrentPlayer == p2 && stage1.QuestProgress == 0 && stage1.Zone == p1.SecretZone,
            "progress resets to 0 at the end of our turn: " + stage1.QuestProgress);

        // Our draws during the opponent's turn count again from zero and can complete the stage there.
        for (int i = 1; i <= 4; i++)
        {
            var drawn = Generic.Draw(p1);
            Check(drawn.Card.Id == Yeti && drawn.Cost == 4 && !HasEnchant(drawn, FastMoves)
                && stage1.QuestProgress == i, "opponent-turn draw " + i + " advances Final Showdown to " + stage1.QuestProgress + "/5");
        }
        Check(p1.HandZone.Count == 5 && p2.HandZone.Count >= 1, "fixture: opening Yeti plus four draws in hand on the opponent's turn");
        var completing = Generic.Draw(p1);
        Check(completing.Card.Id == Yeti && completing.Cost == 4 && !HasEnchant(completing, FastMoves),
            "the fifth draw on the opponent's turn completes the stage without discounting itself");
        var stage2 = p1.SecretZone.ModernQuests.Single();
        Check(stage2.Card.Id == GainMomentum && stage2.QuestProgress == 0 && stage2.QuestTotalProgress == 6
            && p1.GraveyardZone.Contains(stage1) && stage2.Zone == p1.SecretZone,
            "Final Showdown completes during the opponent's turn and installs Gain Momentum at 0/6");
        var sixth = Generic.Draw(p1);
        Check(sixth.Card.Id == Yeti && sixth.Cost == 3 && HasEnchant(sixth, FastMoves) && stage2.QuestProgress == 1,
            "the sixth draw on the opponent's turn already benefits from Fast Moves: cost=" + sixth.Cost
            + " progress=" + stage2.QuestProgress);
        Check(p1.HandZone.Count == 7 && game.CurrentPlayer == p2, "fixture: seven cards in hand at the end of the opponent's turn");

        // End of the opponent's turn resets again; our turn-start draw is discounted and starts the new turn at 1/6.
        EndTurn(game, p2);
        var turnDraw = p1.HandZone.Last();
        Check(game.CurrentPlayer == p1 && p1.HandZone.Count == 8 && turnDraw.Card.Id == Yeti
            && turnDraw.Cost == 3 && HasEnchant(turnDraw, FastMoves) && stage2.QuestProgress == 1
            && stage2.QuestTotalProgress == 6,
            "the turn-start draw resets progress to 1/6 instead of carrying the opponent-turn progress, and gets Fast Moves: "
            + stage2.QuestProgress + "/6 cost=" + turnDraw.Cost);
    }

    private static void QuestlineOverachievedCastsAndOverdraw()
    {
        // One six-card draw effect: the fifth card completes Final Showdown; the sixth, exceeding the requirement,
        // already receives the new Fast Moves reward. Gain Momentum starts at 1/6 (no carried progress).
        var multi = NewGame(p1Hand: new[] { FinalShowdown }, p1Deck: Repeat(Yeti, 15),
            p2Hand: new[] { Crocolisk }, p2Deck: Repeat(Crocolisk, 10));
        var m1 = multi.Player1;
        PlayCard(multi, m1, InHand(m1, FinalShowdown), mana: 10);
        int handBeforeMulti = m1.HandZone.Count;
        new DrawTask(6).Process(multi, m1, m1.Hero, null, new TaskStack());
        var multiStage2 = m1.SecretZone.ModernQuests.Single();
        var multiDrawn = m1.HandZone.Skip(handBeforeMulti).ToArray();
        Check(multiDrawn.Length == 6 && m1.HandZone.Count == handBeforeMulti + 6
            && multiStage2.Card.Id == GainMomentum && multiStage2.QuestProgress == 1,
            "a six-card draw completes Final Showdown on the fifth card and Gain Momentum sits at 1/6: "
            + (multiStage2 == null ? "null" : multiStage2.Card.Id + " " + multiStage2.QuestProgress + "/6"));
        Check(multiDrawn.Take(5).All(c => c.Cost == 4 && !HasEnchant(c, FastMoves) && !HasEnchant(c, FasterMoves)),
            "the first five cards of the six-card draw are undiscounted");
        Check(multiDrawn[5].Cost == 3 && HasEnchant(multiDrawn[5], FastMoves) && EnchantCount(multiDrawn[5], FastMoves) == 1
            && !HasEnchant(multiDrawn[5], FasterMoves),
            "the sixth card, exceeding the five-card requirement, gets Fast Moves (-1): " + multiDrawn[5].Cost);

        // A Casts-When-Drawn Parachute counts as a draw, completes Final Showdown, summons its Pirate, and the
        // replacement draw gets Fast Moves and advances Gain Momentum.
        var casts = NewGame(p1Hand: new[] { FinalShowdown }, p1Deck: Repeat(Yeti, 12),
            p2Hand: new[] { Crocolisk }, p2Deck: Repeat(Crocolisk, 10));
        var c1 = casts.Player1;
        PlayCard(casts, c1, InHand(c1, FinalShowdown), mana: 10);
        for (int i = 1; i <= 4; i++)
        {
            var pre = Generic.Draw(c1);
            Check(pre.Card.Id == Yeti && pre.Cost == 4 && !HasEnchant(pre, FastMoves)
                && c1.SecretZone.ModernQuests.Single().QuestProgress == i,
                "pre-completion draw " + i + " is undiscounted and advances Final Showdown");
        }
        var castsStage1 = c1.SecretZone.ModernQuests.Single();
        Check(castsStage1.Card.Id == FinalShowdown && castsStage1.QuestProgress == 4 && c1.HandZone.Count == 5,
            "fixture: Final Showdown at 4/5 with five Yetis in hand");
        SetDeck(c1, Yeti, Parachute);
        Check(c1.DeckZone.Count == 2 && c1.DeckZone.Last().Card.Id == Parachute && c1.DeckZone.First().Card.Id == Yeti,
            "fixture: Parachute on top of a Yeti");
        int boardBefore = c1.BoardZone.Count;
        var castDrawn = Generic.Draw(c1);
        var castsStage2 = c1.SecretZone.ModernQuests.Single();
        var replacement = c1.HandZone.Last();
        Check(castDrawn != null && castDrawn.Card.Id == Parachute && c1.BoardZone.Count == boardBefore + 1
            && c1.BoardZone.Any(m => m.Card.Id == FallingIllidari),
            "drawing the Parachute counts for the Questline and casts its summon");
        Check(castsStage2.Card.Id == GainMomentum && castsStage2.QuestProgress == 1
            && c1.GraveyardZone.Contains(castsStage1) && castsStage2.Zone == c1.SecretZone,
            "the Parachute draw completes Final Showdown and installs Gain Momentum at 0/6; the replacement draw advances it to 1/6");
        Check(replacement.Card.Id == Yeti && replacement.Cost == 3 && HasEnchant(replacement, FastMoves)
            && EnchantCount(replacement, FastMoves) == 1 && c1.HandZone.Count == 6 && c1.DeckZone.Count == 0
            && c1.HandZone.All(c => c.Card.Id != Parachute),
            "the replacement draw gets Fast Moves (-1) and enters the hand; the Parachute is not kept: cost="
            + replacement.Cost + " hand=" + c1.HandZone.Count);

        // Overdraw does not count as a draw and never gets discounted.
        var over = NewGame(p1Hand: new[] { FinalShowdown }.Concat(Enumerable.Repeat(Crocolisk, 8)).ToArray(),
            p1Deck: Repeat(Yeti, 10), p2Hand: new[] { Crocolisk }, p2Deck: Repeat(Crocolisk, 10));
        var o1 = over.Player1;
        Check(o1.HandZone.Count == 10, "fixture: nine opening cards plus the opening draw");
        PlayCard(over, o1, InHand(o1, FinalShowdown), mana: 10);
        var overQuest = o1.SecretZone.ModernQuests.Single();
        PlayToHand(o1, Crocolisk);
        Check(o1.HandZone.Count == 10 && overQuest.QuestProgress == 0, "fixture: full hand after playing the Questline");
        int overDeck = o1.DeckZone.Count;
        var burned = Generic.Draw(o1);
        Check(burned != null && burned.Zone == o1.GraveyardZone && o1.HandZone.Count == 10
            && o1.DeckZone.Count == overDeck - 1 && overQuest.QuestProgress == 0
            && overQuest.Zone == o1.SecretZone && overQuest.Card.Id == FinalShowdown,
            "an overdrawn card does not advance Final Showdown: progress=" + overQuest.QuestProgress);
        Check(o1.GraveyardZone.All(c => !HasEnchant(c, FastMoves) && !HasEnchant(c, FasterMoves))
            && o1.HandZone.All(c => !HasEnchant(c, FastMoves)),
            "the burned card receives no draw-reward discount");
        var removed = o1.HandZone[0];
        o1.GraveyardZone.Add(o1.HandZone.Remove(removed));
        var real = Generic.Draw(o1);
        Check(real != null && real.Zone == o1.HandZone && real.Card.Id == Yeti && real.Cost == 4
            && overQuest.QuestProgress == 1 && o1.HandZone.Count == 10,
            "freeing a hand slot lets the next real draw advance Final Showdown to 1/5: " + overQuest.QuestProgress);
    }

    private static void QuestlinePrePlayAndSnapshot()
    {
        // Draws earlier in the turn before playing the Questline do not count.
        var pre = NewGame(p1Hand: new[] { FinalShowdown }, p1Deck: Repeat(Yeti, 12),
            p2Hand: new[] { Crocolisk }, p2Deck: Repeat(Crocolisk, 10));
        var p1 = pre.Player1;
        var opening = InHand(p1, Yeti);
        Generic.Draw(p1);
        Generic.Draw(p1);
        Generic.Draw(p1);
        Check(p1.HandZone.Count == 5 && p1.HandZone.All(c => c.Card.Id == Yeti || c.Card.Id == FinalShowdown),
            "fixture: the opening draw plus three more draws before playing the Questline");
        PlayCard(pre, p1, InHand(p1, FinalShowdown), mana: 10);
        var quest = p1.SecretZone.ModernQuests.Single();
        Check(quest.QuestProgress == 0 && quest.QuestTotalProgress == 5 && p1.HandZone.Count == 4,
            "the four Yetis drawn earlier this turn are not counted: " + quest.QuestProgress + "/5");
        for (int i = 1; i <= 4; i++)
        {
            var drawn = Generic.Draw(p1);
            Check(drawn.Card.Id == Yeti && drawn.Cost == 4 && !HasEnchant(drawn, FastMoves) && quest.QuestProgress == i,
                "post-play draw " + i + " advances to " + quest.QuestProgress + "/5");
        }
        Check(p1.SecretZone.ModernQuests.Single().Card.Id == FinalShowdown && p1.HandZone.Count == 8
            && p1.SecretZone.ModernQuests.Single().QuestProgress == 4,
            "four post-play draws are not enough: stage 1 is still active at 4/5");
        var fifth = Generic.Draw(p1);
        Check(fifth.Card.Id == Yeti && fifth.Cost == 4 && !HasEnchant(fifth, FastMoves) && p1.HandZone.Count == 9
            && p1.SecretZone.ModernQuests.Single().Card.Id == GainMomentum
            && p1.SecretZone.ModernQuests.Single().QuestProgress == 0,
            "the fifth post-play draw completes Final Showdown and installs Gain Momentum at 0/6");

        // Snapshot/clone halfway through Gain Momentum: one Fast Moves card in hand, 1/6 progress.
        var snap = NewGame(p1Hand: new[] { FinalShowdown }, p1Deck: Repeat(Yeti, 20),
            p2Hand: new[] { Crocolisk }, p2Deck: Repeat(Crocolisk, 10));
        var s1 = snap.Player1;
        var snapOpening = InHand(s1, Yeti);
        PlayCard(snap, s1, InHand(s1, FinalShowdown), mana: 10);
        for (int i = 1; i <= 5; i++)
        {
            var drawn = Generic.Draw(s1);
            Check(drawn.Cost == 4 && !HasEnchant(drawn, FastMoves), "phase 1 draw " + i + " is undiscounted");
            s1.GraveyardZone.Add(s1.HandZone.Remove(drawn));
        }
        var sixth = Generic.Draw(s1);
        var snapStage = s1.SecretZone.ModernQuests.Single();
        Check(sixth.Cost == 3 && HasEnchant(sixth, FastMoves) && snapStage.Card.Id == GainMomentum
            && snapStage.QuestProgress == 1 && snapStage.QuestTotalProgress == 6,
            "fixture: Gain Momentum at 1/6 with one Fast Moves Yeti in hand");
        Check(s1.HandZone.Count == 2 && s1.DeckZone.Count == 13 && snapOpening.Cost == 4 && !HasEnchant(snapOpening, FastMoves),
            "fixture: opening Yeti and Fast Moves Yeti in hand, 13 cards in deck");

        byte[] snapshot = snap.SaveSnapshot();
        var restored = Game.LoadSnapshot(snapshot);
        var r1 = restored.Player1;
        var rStage = r1.SecretZone.ModernQuests.Single();
        var rSixth = r1.HandZone.Single(c => c.Cost == 3);
        Check(rStage.Card.Id == GainMomentum && rStage.QuestProgress == 1 && rStage.QuestTotalProgress == 6
            && r1.HandZone.Count == 2 && r1.HandZone.Any(c => c.Cost == 4 && !HasEnchant(c, FastMoves))
            && HasEnchant(rSixth, FastMoves) && EnchantCount(rSixth, FastMoves) == 1,
            "snapshot restores the Questline stage, progress, Fast Moves card and its discount");
        for (int i = 1; i <= 4; i++)
        {
            var drawn = Generic.Draw(r1);
            Check(drawn != null && drawn.Card.Id == Yeti && drawn.Cost == 3 && HasEnchant(drawn, FastMoves)
                && !HasEnchant(drawn, FasterMoves) && rStage.QuestProgress == 1 + i,
                "restored Gain Momentum draw " + i + " gets Fast Moves and advances to " + rStage.QuestProgress + "/6");
        }
        var rFinal = Generic.Draw(r1);
        Check(rFinal != null && rFinal.Card.Id == Yeti && rFinal.Cost == 2 && HasEnchant(rFinal, FasterMoves)
            && EnchantCount(rFinal, FasterMoves) == 1 && !HasEnchant(rFinal, FastMoves),
            "the restored completing draw ends at Faster Moves (-2): " + rFinal.Cost);
        var rStage3 = r1.SecretZone.ModernQuests.Single();
        Check(rStage3.Card.Id == CloseThePortal && rStage3.QuestProgress == 0 && r1.HandZone.Count == 7
            && r1.GraveyardZone.Any(c => c.Card.Id == GainMomentum),
            "the restored game completes Gain Momentum and installs Close the Portal at 0/6");
        Check(rSixth.Cost == 2 && HasEnchant(rSixth, FasterMoves) && EnchantCount(rSixth, FasterMoves) == 1
            && !HasEnchant(rSixth, FastMoves)
            && r1.HandZone.Count(c => c.Cost == 2 && HasEnchant(c, FasterMoves) && !HasEnchant(c, FastMoves)) == 6
            && r1.HandZone.Count(c => c.Cost == 4 && !HasEnchant(c, FastMoves) && !HasEnchant(c, FasterMoves)) == 1,
            "the restored Gain Momentum reward upgrades all six Fast Moves cards to Faster Moves (-2), leaving the opening draw at 4: "
            + string.Join(",", r1.HandZone.Select(c => c.Cost)));
        Check(s1.SecretZone.ModernQuests.Single().Card.Id == GainMomentum
            && s1.SecretZone.ModernQuests.Single().QuestProgress == 1
            && s1.HandZone.Count == 2 && sixth.Cost == 3 && HasEnchant(sixth, FastMoves) && !HasEnchant(sixth, FasterMoves),
            "the original game keeps its 1/6 progress, hand and Fast Moves discount");

        var clone = snap.CloneExact();
        var c1 = clone.Player1;
        var cStage = c1.SecretZone.ModernQuests.Single();
        var cSixth = c1.HandZone.Single(c => c.Cost == 3);
        Check(cStage.Card.Id == GainMomentum && cStage.QuestProgress == 1 && c1.HandZone.Count == 2
            && HasEnchant(cSixth, FastMoves),
            "CloneExact copies the Questline stage, progress and Fast Moves card");
        for (int i = 1; i <= 5; i++) Generic.Draw(c1);
        Check(c1.SecretZone.ModernQuests.Single().Card.Id == CloseThePortal
            && c1.SecretZone.ModernQuests.Single().QuestProgress == 0
            && c1.HandZone.Count == 7
            && c1.HandZone.Count(c => c.Cost == 2 && HasEnchant(c, FasterMoves) && !HasEnchant(c, FastMoves)) == 6
            && c1.HandZone.Count(c => c.Cost == 4 && !HasEnchant(c, FastMoves) && !HasEnchant(c, FasterMoves)) == 1
            && c1.HandZone.All(c => !HasEnchant(c, FastMoves)),
            "the clone completes Gain Momentum and upgrades its six Fast Moves cards to Faster Moves: "
            + string.Join(",", c1.HandZone.Select(c => c.Cost)));
        Check(s1.SecretZone.ModernQuests.Single().QuestProgress == 1 && s1.HandZone.Count == 2
            && sixth.Cost == 3 && HasEnchant(sixth, FastMoves) && !HasEnchant(sixth, FasterMoves),
            "the original is untouched by the clone's draws and upgrade");

        // History-free games keep the cost enchantment actors too, so the Gain Momentum upgrade still works
        // (-1 Fast Moves becomes -2 Faster Moves) without relying on history-only actor creation.
        var noHistory = NewGame(p1Hand: new[] { FinalShowdown }, p1Deck: Repeat(Yeti, 15),
            p2Hand: new[] { Crocolisk }, p2Deck: Repeat(Crocolisk, 10), history: false);
        var n1 = noHistory.Player1;
        PlayCard(noHistory, n1, InHand(n1, FinalShowdown), mana: 10);
        for (int i = 1; i <= 5; i++)
            n1.GraveyardZone.Add(n1.HandZone.Remove(Generic.Draw(n1)));
        var nSixth = Generic.Draw(n1);
        Check(nSixth.Cost == 3 && HasEnchant(nSixth, FastMoves) && EnchantCount(nSixth, FastMoves) == 1,
            "history-free: Fast Moves applies and keeps its actor: " + nSixth.Cost);
        for (int i = 1; i <= 5; i++) Generic.Draw(n1);
        Check(n1.SecretZone.ModernQuests.Single().Card.Id == CloseThePortal
            && n1.SecretZone.ModernQuests.Single().QuestProgress == 0 && n1.HandZone.Count == 7
            && nSixth.Cost == 2 && HasEnchant(nSixth, FasterMoves) && !HasEnchant(nSixth, FastMoves)
            && n1.HandZone.Count(c => c.Cost == 2 && HasEnchant(c, FasterMoves)) == 6
            && n1.HandZone.Count(c => c.Cost == 4 && !HasEnchant(c, FastMoves)) == 1,
            "history-free: Gain Momentum upgrades all six Fast Moves cards to Faster Moves (-2): "
            + string.Join(",", n1.HandZone.Select(c => c.Cost)));
    }
}
