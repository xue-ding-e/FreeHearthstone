using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// Priest control batch for the 37.2 "quest-big-priest" deck. Official zhCN names from the pinned
    /// 37.2.0.258741 catalog; every registration pins the English facts row (name/text/DBF/cost/class/type/
    /// rarity/set/tags) before attaching its script.
    ///   ETC_335 真爱永恒 (Love Everlasting) — 3-mana Priest Legendary Holy Objective spell; ETC_335e 永恒真爱
    ///     (Everlasting Love) is its player enchantment: the controller's first spell each turn costs (2) less,
    ///     and the Objective ends at the end of the first controller turn in which no spell was played.
    ///   TSC_210 金光闪耀 (Illuminate) — 0-mana Priest Common Holy spell, Dredge. If the chosen card is a spell,
    ///     its Cost is reduced by (3).
    ///   VAC_457 安息 (Rest in Peace) — 3-mana Priest Rare Shadow spell. Each player summons their highest-Cost
    ///     minion that died this game (printed Cost of the form that died; random among ties).
    ///   LEG_CS3_028 暗中生长 (Thrive in the Shadows) — 2-mana Priest Rare Shadow Legacy spell. Discover a spell
    ///     from your deck; the chosen physical spell is drawn through the normal draw path.
    ///   SW_433 寻求指引 (Seek Guidance) — 1-mana Priest Legendary Questline spell, plus its stages
    ///     SW_433t 发现虚空碎片 (Discover the Void Shard), SW_433t2 照亮虚空 (Illuminate the Void), the final
    ///     reward SW_433t3 圣徒泽瑞拉 (Xyrella, the Sanctified) and the Purified Shard SW_433t3a 净化的碎片.
    ///     Stage 1: play a 2, 3 and 4-Cost card in order, then Discover a card from your deck.
    ///     Stage 2: play a 5 and 6-Cost card, then Discover a card from your deck.
    ///     Stage 3: play a 7 and 8-Cost card, then add Xyrella to your hand (waiting for hand space if full).
    /// </summary>
    internal static class WildPriestControlBatch
    {
        internal const int LoveEverlastingDbf = 90959;
        internal const string LoveEverlastingId = "ETC_335";
        internal const int EverlastingLoveDbf = 90960;
        internal const string EverlastingLoveId = "ETC_335e";
        internal const int IlluminateDbf = 72482;
        internal const string IlluminateId = "TSC_210";
        internal const int RestInPeaceDbf = 109260;
        internal const string RestInPeaceId = "VAC_457";
        internal const int ThriveInTheShadowsDbf = 130585;
        internal const string ThriveInTheShadowsId = "LEG_CS3_028";
        internal const int SeekGuidanceDbf = 64349;
        internal const string SeekGuidanceId = "SW_433";
        internal const int DiscoverTheVoidShardDbf = 64350;
        internal const string DiscoverTheVoidShardId = "SW_433t";
        internal const int IlluminateTheVoidDbf = 64352;
        internal const string IlluminateTheVoidId = "SW_433t2";
        internal const int XyrellaDbf = 65723;
        internal const string XyrellaId = "SW_433t3";
        internal const int PurifiedShardDbf = 70897;
        internal const string PurifiedShardId = "SW_433t3a";

        private const int BattleOfTheBands = 1809;
        private const int TheSunkenCity = 1658;
        private const int IslandVacation = 1905;
        private const int LegacySet = 1635;
        private const int Stormwind = 1578;

        // Raw exported tags absent from the legacy GameTag enum.
        private const GameTag ObjectiveTag = (GameTag)2311;
        private const GameTag ObjectiveAuraTag = (GameTag)2329;
        private const GameTag DredgeTag = (GameTag)2332;
        private const GameTag QuestCountAsCopyTag = (GameTag)858;

        private const string LoveEverlastingText =
            "Your first spell each turn costs (2) less. Lasts until you don't play a spell on your turn.";
        private const string EverlastingLoveText = "Your first spell each turn costs (2) less.";
        private const string IlluminateText = "<b>Dredge</b>. If it's a spell,\nreduce its Cost by (3).";
        private const string RestInPeaceText = "[x]Each player summons\ntheir highest Cost minion\nthat died this game.";
        private const string ThriveInTheShadowsText = "<b>Discover</b> a spell from your deck.";
        private const string SeekGuidanceText =
            "[x]<b>Questline:</b> Play a 2, 3,\nand 4-Cost card.\n<b>Reward:</b> <b>Discover</b> a card\nfrom your deck.";
        private const string DiscoverTheVoidShardText =
            "[x]<b>Questline:</b> Play a 5\nand 6-Cost card.\n<b>Reward:</b> <b>Discover</b> a card\nfrom your deck.";
        private const string IlluminateTheVoidText =
            "[x]<b>Questline:</b> Play a 7\nand 8-Cost card.\n<b>Reward:</b> Xyrella,\nthe Sanctified.";
        private const string XyrellaText = "[x]<b>Taunt</b>\n<b>Battlecry:</b> Shuffle the\nPurified Shard into\nyour deck.";
        private const string PurifiedShardText = "[x]Destroy the enemy hero.";

        // TSC_210 金光闪耀: Dredge first; the tail discounts the physical chosen spell on top of the deck.
        private static readonly SuspendableTask IlluminateRecipe = StateTaskList.Suspendable("wild/TSC_210/v1",
            DredgeRules.Choose(), DredgeRules.PutOnTop(), new CustomTask(DiscountDredgedSpell));

        // LEG_CS3_028 暗中生长: "Discover a spell from your deck" draws the chosen physical spell (Discover rule
        // and Master's Call / Pendant of Earth precedent). Distinct spell identities are sampled from the actual
        // deck; an empty or spell-less deck opens no choice and draws nothing. Normal draw handles overdraw/burn.
        private static readonly SuspendableTask ThriveInTheShadowsRecipe = StateTaskList.Suspendable(
            "wild/LEG_CS3_028/v1",
            new DiscoverThenContinueTask(DiscoverEntitySource.DeckSpells, DiscoverEntityAction.Draw));

        // SW_433 寻求指引: each stage's trigger runs its own resumable recipe so the Discover reward can suspend
        // the effect between progressing the stage and installing the next one. The first CustomTask returns STOP
        // when the played card does not match the stage's next required Cost (or the stage is only partially
        // progressed), which ends the recipe without running the reward steps.
        private static readonly SuspendableTask SeekGuidanceStage1Recipe = StateTaskList.Suspendable(
            "wild/SW_433/stage1/v1",
            new TaskStateTask((g, c, s, t, k) => AdvanceStage(g, c, s, t, 2)),
            new DiscoverThenContinueTask(DiscoverEntitySource.Deck, DiscoverEntityAction.Draw),
            new TaskStateTask((g, c, s, t, k) => InstallNextStage(c, s, DiscoverTheVoidShardId)));

        private static readonly SuspendableTask SeekGuidanceStage2Recipe = StateTaskList.Suspendable(
            "wild/SW_433/stage2/v1",
            new TaskStateTask((g, c, s, t, k) => AdvanceStage(g, c, s, t, 5)),
            new DiscoverThenContinueTask(DiscoverEntitySource.Deck, DiscoverEntityAction.Draw),
            new TaskStateTask((g, c, s, t, k) => InstallNextStage(c, s, IlluminateTheVoidId)));

        // CustomTask discards its delegate's result and always reports COMPLETE. A suspendable recipe needs a task
        // that can return STOP so a non-qualifying played card ends the recipe before the Discover/install steps.
        private sealed class TaskStateTask : SimpleTask
        {
            private readonly Func<Game, Controller, IEntity, IPlayable, TaskStack, TaskState> _func;
            internal TaskStateTask(Func<Game, Controller, IEntity, IPlayable, TaskStack, TaskState> func) => _func = func;
            public override TaskState Process(in Game game, in Controller controller, in IEntity source,
                in IPlayable target, in TaskStack stack = null) => _func(game, controller, source, target, stack);
        }

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            register(LoveEverlastingDbf, LoveEverlastingId, ConfigureLoveEverlasting);
            register(EverlastingLoveDbf, EverlastingLoveId, ConfigureEverlastingLove);
            register(IlluminateDbf, IlluminateId, ConfigureIlluminate);
            register(RestInPeaceDbf, RestInPeaceId, ConfigureRestInPeace);
            register(ThriveInTheShadowsDbf, ThriveInTheShadowsId, ConfigureThriveInTheShadows);
            register(SeekGuidanceDbf, SeekGuidanceId, ConfigureSeekGuidance);
            register(DiscoverTheVoidShardDbf, DiscoverTheVoidShardId, ConfigureDiscoverTheVoidShard);
            register(IlluminateTheVoidDbf, IlluminateTheVoidId, ConfigureIlluminateTheVoid);
            register(XyrellaDbf, XyrellaId, ConfigureXyrella);
            register(PurifiedShardDbf, PurifiedShardId, ConfigurePurifiedShard);
        }

        // ---------------------------------------------------------------- registration

        private static void ConfigureLoveEverlasting(Card card)
        {
            if (card.Id != LoveEverlastingId || card.AssetId != LoveEverlastingDbf || card.Name != "Love Everlasting"
                || card.Text != LoveEverlastingText
                || card.Type != CardType.SPELL || card.Cost != 3 || card.Class != CardClass.PRIEST
                || card.Rarity != Rarity.LEGENDARY || (int)card.Set != BattleOfTheBands || !card.Collectible
                || card[GameTag.ELITE] != 1 || card[GameTag.MULTIPLE_CLASSES] != 0
                || card[GameTag.SPELL_SCHOOL] != 5 || card[ObjectiveTag] != 1 || card[ObjectiveAuraTag] != 1
                || card[GameTag.QUEST_PROGRESS_TOTAL] != 1 || card[GameTag.QUEST] != 0
                || card.Races.Count != 0 || card.RefTags.Count != 0)
                throw new InvalidOperationException("Unexpected printed data for ETC_335 (DBF 90959).");
            // Official ETC_335 is a hero-zone Objective (tag 2311, OBJECTIVE_AURA 2329) with no printed turn count.
            // It stays until the end of the first controller turn without a spell, then leaves play like any other
            // Objective. Its persistent player enchantment ETC_335e carries the first-spell cost aura.
            ObjectiveRules.DeclareLasting(card, LoveLasts, AttachEverlastingLove, RetireEverlastingLove);
        }

        private static void ConfigureEverlastingLove(Card card)
        {
            if (card.Id != EverlastingLoveId || card.AssetId != EverlastingLoveDbf || card.Name != "Everlasting Love"
                || card.Text != EverlastingLoveText
                || card.Type != CardType.ENCHANTMENT || card.Cost != 0 || card.Class != CardClass.PRIEST
                || (int)card.Set != BattleOfTheBands || card.Collectible
                || card[GameTag.ELITE] != 0 || card[GameTag.SPELL_SCHOOL] != 0 || card.Races.Count != 0
                || card.RefTags.Count != 0)
                throw new InvalidOperationException("Unexpected printed data for ETC_335e (DBF 90960).");
            // "Your first spell each turn costs (2) less." A Restless hand aura applies the -2 to every spell in
            // the controller's hand while no spell has been played this turn; the first spell's payment consumes the
            // window because PlayCard records it in CardsPlayedThisTurn before the cast resolves, and the next
            // AuraUpdate turns the aura off for the rest of the turn (even if that spell was Countered). It turns
            // back on at the next turn start because CardsPlayedThisTurn was cleared at MainEnd.
            card.Power = new Power
            {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2))
                {
                    Condition = new SelfCondition(IsFirstSpellWindow),
                    Restless = true
                }
            };
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
        }

        private static void ConfigureIlluminate(Card card)
        {
            if (card.Id != IlluminateId || card.AssetId != IlluminateDbf || card.Name != "Illuminate"
                || card.Text != IlluminateText
                || card.Type != CardType.SPELL || card.Cost != 0 || card.Class != CardClass.PRIEST
                || card.Rarity != Rarity.COMMON || (int)card.Set != TheSunkenCity || !card.Collectible
                || card[GameTag.ELITE] != 0 || card[GameTag.MULTIPLE_CLASSES] != 0
                || card[GameTag.SPELL_SCHOOL] != 5 || card[DredgeTag] != 1 || card.Races.Count != 0
                || card.RefTags.Count != 0)
                throw new InvalidOperationException("Unexpected printed data for TSC_210 (DBF 72482).");
            card.ExcludeFromLegacyRandomPools = true;
            card.Implemented = true;
            card.Power = new Power { PowerTask = IlluminateRecipe };
        }

        private static void ConfigureRestInPeace(Card card)
        {
            if (card.Id != RestInPeaceId || card.AssetId != RestInPeaceDbf || card.Name != "Rest in Peace"
                || card.Text != RestInPeaceText
                || card.Type != CardType.SPELL || card.Cost != 3 || card.Class != CardClass.PRIEST
                || card.Rarity != Rarity.RARE || (int)card.Set != IslandVacation || !card.Collectible
                || card[GameTag.ELITE] != 0 || card[GameTag.MULTIPLE_CLASSES] != 0
                || card[GameTag.SPELL_SCHOOL] != 6 || card.Races.Count != 0 || card.RefTags.Count != 0)
                throw new InvalidOperationException("Unexpected printed data for VAC_457 (DBF 109260).");
            // The card reads the match's death ledger, so it must be enrolled as a history consumer from the
            // moment its entity is created (the CORE_CATA_002 precedent).
            card.ConsumesHistory = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask(RestInPeace) };
        }

        private static void ConfigureThriveInTheShadows(Card card)
        {
            if (card.Id != ThriveInTheShadowsId || card.AssetId != ThriveInTheShadowsDbf
                || card.Name != "Thrive in the Shadows" || card.Text != ThriveInTheShadowsText
                || card.Type != CardType.SPELL || card.Cost != 2 || card.Class != CardClass.PRIEST
                || card.Rarity != Rarity.RARE || (int)card.Set != LegacySet || !card.Collectible
                || card[GameTag.ELITE] != 0 || card[GameTag.MULTIPLE_CLASSES] != 0
                || card[GameTag.DISCOVER] != 1 || card[GameTag.USE_DISCOVER_VISUALS] != 1
                || card[GameTag.SPELL_SCHOOL] != 6 || card[QuestCountAsCopyTag] != 66861
                || card[GameTag.DECK_RULE_COUNT_AS_COPY_OF_CARD_ID] != 66861
                || card.Races.Count != 0 || card.RefTags.Count != 0)
                throw new InvalidOperationException("Unexpected printed data for LEG_CS3_028 (DBF 130585).");
            card.ExcludeFromLegacyRandomPools = true;
            card.Implemented = true;
            card.Power = new Power { PowerTask = ThriveInTheShadowsRecipe };
        }

        private static void ConfigureSeekGuidance(Card card)
        {
            if (card.Id != SeekGuidanceId || card.AssetId != SeekGuidanceDbf || card.Name != "Seek Guidance"
                || card.Text != SeekGuidanceText
                || card.Type != CardType.SPELL || card.Cost != 1 || card.Class != CardClass.PRIEST
                || card.Rarity != Rarity.LEGENDARY || (int)card.Set != Stormwind || !card.Collectible
                || card[GameTag.ELITE] != 1 || card[GameTag.MULTIPLE_CLASSES] != 0
                || card[GameTag.SPELL_SCHOOL] != 0 || card[GameTag.QUEST] != 0
                || card[GameTag.QUEST_PROGRESS_TOTAL] != 3 || card[QuestRules.QuestlineTag] != 1
                || card[GameTag.QUEST_REWARD_DATABASE_ID] != DiscoverTheVoidShardDbf
                || card[(GameTag)1993] != 1 || card[GameTag.USE_DISCOVER_VISUALS] != 1
                || card.Races.Count != 0 || card.RefTags.Count != 1
                || !card.RefTags.TryGetValue(GameTag.DISCOVER, out int discoverTag) || discoverTag != 1)
                throw new InvalidOperationException("Unexpected printed data for SW_433 (DBF 64349).");
            // Stage 1: a 2, then a 3, then a 4-Cost card (paid/current Cost when played). Its Discover reward is
            // run by the stage recipe after QuestRules completes the stage; the custom reward below is a no-op.
            QuestDefinition.Register(new QuestDefinition(SeekGuidanceDbf, 3, QuestRewardKind.CardToHand, XyrellaId));
            QuestRules.RegisterCustomReward(SeekGuidanceDbf, CompletedStageRewardHandledByRecipe);
            card.ConsumesHistory = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Implemented = true;
            card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = SeekGuidanceStage1Recipe
                }
            };
        }

        private static void ConfigureDiscoverTheVoidShard(Card card)
        {
            if (card.Id != DiscoverTheVoidShardId || card.AssetId != DiscoverTheVoidShardDbf
                || card.Name != "Discover the Void Shard" || card.Text != DiscoverTheVoidShardText
                || card.Type != CardType.SPELL || card.Cost != 1 || card.Class != CardClass.PRIEST
                || card.Rarity != Rarity.LEGENDARY || (int)card.Set != Stormwind || card.Collectible
                || card[GameTag.ELITE] != 1 || card[GameTag.MULTIPLE_CLASSES] != 0
                || card[GameTag.SPELL_SCHOOL] != 0 || card[GameTag.QUEST] != 0
                || card[GameTag.QUEST_PROGRESS_TOTAL] != 2 || card[QuestRules.QuestlineTag] != 1
                || card[GameTag.HIDE_COST] != 1 || card[GameTag.DISCOVER] != 1
                || card[GameTag.USE_DISCOVER_VISUALS] != 1
                || card[GameTag.QUEST_REWARD_DATABASE_ID] != IlluminateTheVoidDbf
                || card[(GameTag)1993] != 2 || card.Races.Count != 0 || card.RefTags.Count != 0)
                throw new InvalidOperationException("Unexpected printed data for SW_433t (DBF 64350).");
            // Stage 2: a 5, then a 6-Cost card; then Discover a card from your deck and install stage 3.
            QuestDefinition.Register(new QuestDefinition(DiscoverTheVoidShardDbf, 2, QuestRewardKind.CardToHand, XyrellaId));
            QuestRules.RegisterCustomReward(DiscoverTheVoidShardDbf, CompletedStageRewardHandledByRecipe);
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = SeekGuidanceStage2Recipe
                }
            };
        }

        private static void ConfigureIlluminateTheVoid(Card card)
        {
            if (card.Id != IlluminateTheVoidId || card.AssetId != IlluminateTheVoidDbf
                || card.Name != "Illuminate the Void" || card.Text != IlluminateTheVoidText
                || card.Type != CardType.SPELL || card.Cost != 1 || card.Class != CardClass.PRIEST
                || card.Rarity != Rarity.LEGENDARY || (int)card.Set != Stormwind || card.Collectible
                || card[GameTag.ELITE] != 1 || card[GameTag.MULTIPLE_CLASSES] != 0
                || card[GameTag.SPELL_SCHOOL] != 0 || card[GameTag.QUEST] != 0
                || card[GameTag.QUEST_PROGRESS_TOTAL] != 2 || card[QuestRules.QuestlineTag] != 1
                || card[GameTag.HIDE_COST] != 1 || card[GameTag.QUEST_REWARD_DATABASE_ID] != XyrellaDbf
                || card[(GameTag)1993] != 3 || card.Races.Count != 0 || card.RefTags.Count != 0)
                throw new InvalidOperationException("Unexpected printed data for SW_433t2 (DBF 64352).");
            // Stage 3: a 7, then an 8-Cost card; the default QuestRules CardToHand reward adds Xyrella, waiting for
            // hand space through PendingQuestRewards when the hand is full.
            QuestDefinition.Register(new QuestDefinition(IlluminateTheVoidDbf, 2, QuestRewardKind.CardToHand, XyrellaId));
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    // No follow-up steps: CustomTask's always-COMPLETE result keeps a non-qualifying card silent
                    // (TaskStateTask is only needed where STOP must end a resumable recipe before its reward steps).
                    SingleTask = new CustomTask((g, c, s, t, k) => AdvanceStage(g, c, s, t, 7))
                }
            };
        }

        private static void ConfigureXyrella(Card card)
        {
            if (card.Id != XyrellaId || card.AssetId != XyrellaDbf || card.Name != "Xyrella, the Sanctified"
                || card.Text != XyrellaText
                || card.Type != CardType.MINION || card.Cost != 5 || card.Class != CardClass.PRIEST
                || (int)card.Set != Stormwind || card.Collectible
                || card[GameTag.ELITE] != 1 || card[GameTag.MULTIPLE_CLASSES] != 0
                || card.ATK != 7 || card.Health != 7 || !card.Taunt || card[GameTag.BATTLECRY] != 1
                || card.Races.Count != 1 || !card.IsRace(Race.DRAENEI)
                || card.RefTags.Count != 0)
                throw new InvalidOperationException("Unexpected printed data for SW_433t3 (DBF 65723).");
            card.ExcludeFromLegacyRandomPools = true;
            card.Implemented = true;
            // Battlecry: Shuffle the Purified Shard into your deck. AddCardTo(DECK) builds the token and shuffles
            // it with the shared shuffle facts/history.
            card.Power = new Power { PowerTask = new AddCardTo(PurifiedShardId, EntityType.DECK, 1) };
        }

        private static void ConfigurePurifiedShard(Card card)
        {
            if (card.Id != PurifiedShardId || card.AssetId != PurifiedShardDbf || card.Name != "Purified Shard"
                || card.Text != PurifiedShardText
                || card.Type != CardType.SPELL || card.Cost != 10 || card.Class != CardClass.PRIEST
                || (int)card.Set != Stormwind || card.Collectible
                || card[GameTag.ELITE] != 1 || card[GameTag.MULTIPLE_CLASSES] != 0
                || card[GameTag.SPELL_SCHOOL] != 5 || card.Races.Count != 0 || card.RefTags.Count != 0)
                throw new InvalidOperationException("Unexpected printed data for SW_433t3a (DBF 70897).");
            card.ExcludeFromLegacyRandomPools = true;
            card.Implemented = true;
            // "Destroy the enemy hero." The same OP_HERO destruction task as the Four Horsemen instant win (ICC_829p).
            card.Power = new Power { PowerTask = new DestroyTask(EntityType.OP_HERO) };
        }

        // ---------------------------------------------------------------- ETC_335 真爱永恒

        // The controller's first spell window: a hand spell qualifies while no spell has been played this turn.
        // CardsPlayedThisTurn is cleared in Game.MainEnd and populated before a played spell resolves, so the first
        // spell is discounted at payment and every later spell that turn, including any the first one generates,
        // pays full Cost. A Countered first spell still sits in CardsPlayedThisTurn, consuming the discount.
        private static bool IsFirstSpellWindow(IPlayable entity) =>
            entity.Card.Type == CardType.SPELL
            && entity.Controller.CardsPlayedThisTurn.All(card => card.Type != CardType.SPELL);

        // At the controller's turn end, CardsPlayedThisTurn still holds everything they played this turn (MainEnd
        // clears it after the end-of-turn triggers). ETC_335 itself was played as a spell, so its own turn always
        // passes; a later turn with no spell ends the effect at that turn's end.
        private static bool LoveLasts(Spell actor) =>
            actor.Controller.CardsPlayedThisTurn.Any(card => card.Type == CardType.SPELL);

        // Official ETC_335e is a player ("hero zone") enchantment attached to the controller. Generic.AddEnchantmentBlock
        // creates that actor and activates its Restless hand aura; the Objective actor is its Creator so several
        // Love Everlasting copies can each retire only their own enchantment.
        private static void AttachEverlastingLove(Spell actor) =>
            Generic.AddEnchantmentBlock(actor.Game, Cards.FromId(EverlastingLoveId), actor, actor.Controller);

        private static void RetireEverlastingLove(Spell actor)
        {
            var controller = actor.Controller;
            if (controller.AppliedEnchantments == null) return;
            foreach (var effect in controller.AppliedEnchantments.ToArray())
                if (effect.Card.Id == EverlastingLoveId && effect.Creator.Id == actor.Id) effect.Remove();
        }

        // ---------------------------------------------------------------- TSC_210 金光闪耀

        // Runs after DredgeRules.PutOnTop: stack.Playables.Last() is the chosen offer proxy; BoundEntity is the
        // physical bottom-deck card now on top. Only a chosen spell is discounted, by a permanent -3 Cost modifier
        // floored at 0 by the cost engine; non-spells, unchosen cards and the rest of the deck stay untouched.
        private static void DiscountDredgedSpell(Game game, Controller controller, IEntity source, IPlayable target,
            TaskStack stack)
        {
            var offer = stack?.Playables?.LastOrDefault();
            if (offer == null) return;
            if (!game.IdEntityDic.TryGetValue(offer[DiscoverRealRules.BoundEntity], out var chosen)) return;
            if (chosen.Zone != controller.DeckZone || !(chosen is Spell spell)) return;
            CostRules.AddModifier(spell, EffectOperator.SUB, 3);
        }

        // ---------------------------------------------------------------- VAC_457 安息

        // "Each player summons their highest Cost minion that died this game." The controller's summon resolves
        // first, then the opponent's (Showdown! convention; the caster is the active player when played normally).
        // Dead minions rank by the printed Cost of the form that died, not the discounted live Cost it carried
        // (CORE_CATA_002 retail precedent); ties are broken uniformly at random. A player with no dead minions or
        // a full board summons nothing. The summoned minion is a fresh base-stat copy of the dead card; Herald
        // soldiers keep their died-at tier, and Generic.SummonBlock applies normal summon rules/triggers.
        private static void RestInPeace(Game game, Controller controller, IEntity source, IPlayable target,
            TaskStack stack)
        {
            SummonHighestCostDeadMinion(game, controller, source);
            SummonHighestCostDeadMinion(game, controller.Opponent, source);
        }

        private static void SummonHighestCostDeadMinion(Game game, Controller owner, IEntity source)
        {
            if (owner.BoardZone.IsFull) return;
            var deaths = game.HistoryFacts.Query.Deaths()
                .Where(death => death.ControllerId == owner.Id && death.DefinitionKnown).ToArray();
            if (deaths.Length == 0) return;
            int highest = deaths.Max(death => death.Definition.ReadDefinition().Cost);
            var tied = deaths.Where(death => death.Definition.ReadDefinition().Cost == highest).ToArray();
            MinionDiedFact chosen = tied.Length == 1 ? tied[0] : tied[game.Random.Next(tied.Length)];
            if (tied.Length > 1) game.OnRandomHappened(true);
            var definition = chosen.Definition.Materialize();
            var minion = (Minion)Entity.FromCard(owner, definition);
            HeraldRules.PreserveTier(chosen, minion);
            Generic.SummonBlock(game, minion, -1, source);
        }

        // ---------------------------------------------------------------- SW_433 寻求指引

        private static void CompletedStageRewardHandledByRecipe(Spell stage)
        {
            // Stages 1 and 2 run their Discover reward as the next step of their own resumable recipe. The default
            // CardToHand reward is suppressed so QuestRules.Advance only completes/removes the stage here.
        }

        // The AFTER_PLAY_CARD trigger target is the card that was played, after its battlecry/spell body resolved
        // (so a Discover reward sees the hand/deck after that body, including a full hand refilled by its draw).
        // Modeled scope: the engine's Counterspell invalidates all play/cast triggers before they run, so a
        // Countered spell does not advance the Questline, though its paid mana still consumes ETC_335's window.
        // A stage only advances when the Cost actually paid for that card (its current Cost when played; patch
        // 21.0.3) equals the stage's next required Cost: stage 1 expects
        // 2 + progress (2, 3, 4), stage 2 5 + progress (5, 6), stage 3 7 + progress (7, 8). Playing another Cost -
        // or a card that would over-achieve an already completed stage - does not advance or carry progress over.
        private static TaskState AdvanceStage(Game game, Controller controller, IEntity source, IPlayable target,
            int baseCost)
        {
            if (!(source is Spell quest) || target == null) return TaskState.STOP;
            if (quest.Zone != controller.SecretZone || !controller.SecretZone.ModernQuests.Contains(quest))
                return TaskState.STOP;
            if (target.Controller != controller) return TaskState.STOP;
            int expected = baseCost + quest.QuestProgress;
            int paid = PaidCost(game, target);
            if (paid != expected) return TaskState.STOP;
            if (!QuestRules.Advance(quest)) return TaskState.STOP;
            bool completed = quest.QuestState != null && quest.QuestState.Completing;
            return completed ? TaskState.COMPLETE : TaskState.STOP;
        }

        private static int PaidCost(Game game, IPlayable played)
        {
            // The play fact retains the committed payment (TAG_LAST_KNOWN_COST_IN_HAND); fall back to the tag when
            // no play fact exists for a synthetic entity.
            var play = game.HistoryFacts.Query.LatestPlay(played.Id);
            return play != null ? play.PaidCost : played[GameTag.TAG_LAST_KNOWN_COST_IN_HAND];
        }

        // Stage 1 -> SW_433t, stage 2 -> SW_433t2. The completed stage was already removed from the hero zone by
        // QuestRules.Advance; the next stage installs through the ordinary modern-quest path (which reveals it,
        // activates its trigger and gives it its own QuestState at 0 progress).
        private static TaskState InstallNextStage(Controller controller, IEntity source, string nextCardId)
        {
            if (!(source is Spell completedStage)) return TaskState.COMPLETE;
            var next = (Spell)Entity.FromCard(controller, Cards.FromId(nextCardId), new EntityData
            {
                [GameTag.DISPLAYED_CREATOR] = completedStage.Id
            });
            if (!QuestRules.Install(next))
                throw new InvalidOperationException("Questline stage could not be installed: " + nextCardId);
            return TaskState.COMPLETE;
        }
    }
}
