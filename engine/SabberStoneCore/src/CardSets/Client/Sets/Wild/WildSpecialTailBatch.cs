using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Identity;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.RandomPools;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// Special tail batch of the pinned 37.2 catalog: the cards that had been left as honest gaps because they needed
    /// new shared hooks or a missing dependency graph.
    ///
    /// BE_EVENT_104 最初的被腐蚀者 (The First Corrupted, dbf 132666) - 3-mana Paladin Epic 2/4 minion:
    /// "Battlecry: If you've played a higher Cost card while holding this, Discover any Corrupted card from the past."
    ///   * Holding watcher: WildDarkmoonBatch.OnCardPlayedWithCost (the shared committed-play hook that already runs
    ///     after the played card left hand with the pre-payment cost) forwards to OnCardPlayedWithCost here. Every
    ///     BE_EVENT_104 still in its controller's hand is stamped (private entity tag HigherCostPlayedTag) when the
    ///     played card's cost is strictly greater than its own current cost - the exact Corrupt cost comparison. The
    ///     stamp is cleared by OnHandEntered, so each hand residence has its own window; a play while the card sits in
    ///     the deck, on the board or in the graveyard never stamps it.
    ///   * Discover pool: official "Corrupted cards from the past" = the 33 printed CORRUPTED (tag 1551) cards of the
    ///     pinned facts. Every member must be implemented before the batch loads: DMF_105t (Ring Toss (Corrupted)) and
    ///     SCH_199t26t (Transfer Student (Corrupted)) are supplied by this batch; the other 31 are registered by
    ///     WildDarkmoonBatch / WildWondersBatch. The pool is pinned by DBF id in official facts order and asserted
    ///     against Cards.All, so a missing member fails the load instead of silently shrinking the Discover.
    ///   * Discover: the shared three-offer sampler (DiscoverTask.GetChoices) over the entire pool, any class, with
    ///     DiscoverRealRules.PrepareDiscover marking the offers as a real Discover and the chosen card delivered to
    ///     hand by Generic.AddHandPhase (WildSunkenBatch Spellcoiler pattern).
    ///
    /// DMF_105t 套圈圈 (Ring Toss (Corrupted), dbf 61292) - 4-mana Mage Rare spell: "Corrupted. Discover two Secrets and
    /// cast them." Two sequential Discovers over the controller's class Secrets (the match's Wild-legal, implemented,
    /// unquested Secrets not already active); each chosen Secret is cast for free through Generic.CastSpell so
    /// CastSpell owns the Secret-zone placement, triggering and the failed-Secret fizzle.
    ///
    /// SCH_199t26t 转校生 (Transfer Student (Corrupted), dbf 64307) - 2-mana Neutral Epic 4/4 minion with only the
    /// printed Corrupted marker: a vanilla 4/4 token, registered implemented so it is a real Discover outcome.
    ///
    /// BG31_BOB 调酒师鲍勃 (Bob the Bartender, dbf 117723) - 6-mana Neutral Legendary 4/5 minion:
    /// "Battlecry: Choose an action from the Battlegrounds!" The four official choice tokens are EVENT-set 0-cost
    /// Neutral spells BG31_BOBt 冻结商店 (Freeze the Shop), BG31_BOBt2 招募随从 (Recruit a Minion), BG31_BOBt3
    /// 刷新酒馆 (Refresh the Tavern) and BG31_BOBt4 寻找三连 (Find a Triple). They are absent from the pinned facts
    /// export (they are not collectible printings); their rows are supplied by EventDefinitions from the official
    /// 37.2.0.258741 data (DBF ids 117724..117727).
    ///   * BG31_BOBt Freeze all enemy minions.
    ///   * BG31_BOBt2 Add a copy of the targeted enemy minion to your hand; your opponent gets 3 Coins (GAME_005).
    ///     Official data gives BG31_BOB a targetingArrowText ("Choose an enemy minion to add a copy of it to your
    ///     hand"), so the Battlecry carries the optional enemy-minion target (REQ_TARGET_IF_AVAILABLE); a Bob played
    ///     with no enemy minion simply resolves Recruit with no target.
    ///   * BG31_BOBt3 Discover a 3-Cost minion (class + neutral, three distinct offers) and refresh 3 Mana Crystals.
    ///   * BG31_BOBt4 Draw a minion and get 2 copies of it (Generic.Copy to hand, one per copy).
    /// Each token carries its own real script (castable if it ever reaches hand) and Bob routes the chosen token to
    /// the same helper; the chosen technique is remembered on Bob with a private entity tag for the follow-up steps.
    /// </summary>
    internal static partial class WildSpecialTailBatch
    {
        private const int EventSet = 1941;
        private const int DarkmoonFaire = 1466;
        private const int Scholomance = 1443;
        private const int Legacy = 1635;

        private const GameTag CorruptedTag = (GameTag)1551;
        // Private per-entity tags (above the published range). 34870/34871 are unused by the Darkmoon trackers.
        private const GameTag HigherCostPlayedTag = (GameTag)34870;
        private const GameTag BobTechniqueTag = (GameTag)34871;

        private const string FirstCorrupted = "BE_EVENT_104";
        private const string RingTossCorrupted = "DMF_105t";
        private const string TransferStudentCorrupted = "SCH_199t26t";
        private const string BobTheBartender = "BG31_BOB";
        private const string FreezeShop = "BG31_BOBt";
        private const string RecruitMinion = "BG31_BOBt2";
        private const string RefreshTavern = "BG31_BOBt3";
        private const string FindTriple = "BG31_BOBt4";
        private const int FreezeShopDbf = 117724;
        private const int RecruitMinionDbf = 117725;
        private const int RefreshTavernDbf = 117726;
        private const int FindTripleDbf = 117727;

        // Official 33-card "Corrupted cards from the past" pool (facts/violet-hold-2026-09.json: every card carrying the
        // printed CORRUPTED tag 1551). Sorted by DBF id; DMF_105t / SCH_199t26t are registered by this batch.
        private static readonly int[] CorruptedPoolDbfs =
        {
            61219, 61270, 61272, 61277, 61290, 61292, 61427, 61466, 61608, 61623, 61624, 61630, 61638, 61655,
            61666, 61667, 61668, 61671, 61675, 61678, 61688, 61848, 61976, 61981, 62001, 62039, 62074, 62076,
            62151, 63080, 63268, 64307, 102599
        };
        private static Card[] _corruptedPool = Array.Empty<Card>();
        private static Card _firstCorrupted;

        private static readonly OfflinePoolFilter SecretFilter = OfflinePoolFilter.Discover(type: CardType.SPELL, keyword: GameTag.SECRET);

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            _corruptedPool = Array.Empty<Card>();
            _firstCorrupted = Cards.FromAssetId(132666);
            void Add(int dbf, string id, Action<Card> configure = null)
            {
                register(dbf, id, card =>
                {
                    if (card.Id != id || card.AssetId != dbf)
                        throw new InvalidOperationException("Unexpected printed identity: " + id);
                    card.Implemented = true;
                    card.ExcludeFromLegacyRandomPools = true;
                    configure?.Invoke(card);
                });
            }

            // ============================================================ Corrupted pool members (official 33)

            // DMF_105t Ring Toss (Corrupted): 4-mana Mage Rare spell token, Corrupted, Discover two Secrets and cast them.
            Add(61292, RingTossCorrupted, card =>
            {
                if (card.Name != "Ring Toss" || card.Type != CardType.SPELL || card.Cost != 4
                    || card.Class != CardClass.MAGE || card.Rarity != Rarity.RARE || card.Collectible
                    || (int)card.Set != DarkmoonFaire || card[CorruptedTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: " + RingTossCorrupted);
                card.Power = new Power { PowerTask = RingTossSpellTask(2) };
            });

            // SCH_199t26t Transfer Student (Corrupted): 2-mana Neutral Epic 4/4 minion with only "<b>Corrupted</b>".
            Add(64307, TransferStudentCorrupted, card =>
            {
                if (card.Name != "Transfer Student" || card.Type != CardType.MINION || card.Cost != 2
                    || card.ATK != 4 || card.Health != 4 || card.Class != CardClass.NEUTRAL || card.Rarity != Rarity.EPIC
                    || card.Collectible || (int)card.Set != Scholomance || card[CorruptedTag] != 1)
                    throw new InvalidOperationException("Unexpected printed card: " + TransferStudentCorrupted);
                // Vanilla 4/4 body: no PowerTask.
            });

            // Build and pin the full official corrupted-card pool now that both missing members are registered.
            Card[] pool = Cards.All.Where(c => c != null && c[CorruptedTag] == 1).OrderBy(c => c.AssetId).ToArray();
            int[] actual = pool.Select(c => c.AssetId).ToArray();
            if (actual.Length != CorruptedPoolDbfs.Length || !actual.SequenceEqual(CorruptedPoolDbfs))
                throw new InvalidOperationException("Unexpected Corrupted pool in the pinned catalog: " + actual.Length
                    + " cards [" + string.Join(",", actual) + "]");
            foreach (Card member in pool)
                if (!member.Implemented)
                    throw new InvalidOperationException("Corrupted pool member has no executable script: " + member.Id);
            _corruptedPool = pool;

            // ============================================================ BE_EVENT_104 The First Corrupted

            Add(132666, FirstCorrupted, card =>
            {
                if (card.Type != CardType.MINION || card.Cost != 3 || card.ATK != 2 || card.Health != 4
                    || card.Class != CardClass.PALADIN || card.Rarity != Rarity.EPIC || (int)card.Set != EventSet
                    || !card.Collectible || card[GameTag.BATTLECRY] != 1)
                    throw new InvalidOperationException("Unexpected printed card: " + FirstCorrupted);
                card.Power = new Power
                {
                    PowerTask = StateTaskList.Suspendable("event/132666/v1",
                        new DiscoverThenContinueTask(CorruptedOffers, DiscoverRealRules.PrepareDiscover),
                        new CustomTask(PutDiscoveredCardInHand))
                };
            });

            // ============================================================ BG31_BOB Bob the Bartender

            Add(117723, BobTheBartender, card =>
            {
                if (card.Name != "Bob the Bartender" || card.Type != CardType.MINION || card.Cost != 6
                    || card.ATK != 4 || card.Health != 5 || card.Class != CardClass.NEUTRAL
                    || card.Rarity != Rarity.LEGENDARY || (int)card.Set != Legacy || !card.Collectible
                    || card[GameTag.BATTLECRY] != 1)
                    throw new InvalidOperationException("Unexpected printed card: " + BobTheBartender);
                // Official targetingArrowText ("Choose an enemy minion to add a copy of it to your hand"): the Recruit a
                // Minion technique uses the Battlecry target; when no enemy minion exists Bob is playable without one.
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 },
                    { PlayReq.REQ_MINION_TARGET, 0 },
                    { PlayReq.REQ_ENEMY_TARGET, 0 }
                });
                card.Power = new Power
                {
                    PowerTask = StateTaskList.Suspendable("client/BG31_BOB/v1",
                        new DiscoverThenContinueTask(FreezeShop, RecruitMinion, RefreshTavern, FindTriple),
                        new CustomTask(ApplyBobTechnique),
                        new DiscoverThenContinueTask(BobRefreshOffers, DiscoverRealRules.PrepareDiscover),
                        new CustomTask(CompleteBobRefresh))
                };
            });

            // BG31_BOBt 冻结商店 (Freeze the Shop): Freeze all enemy minions.
            Add(FreezeShopDbf, FreezeShop, card =>
            {
                RequireBobToken(card, FreezeShop);
                card.Power = new Power { PowerTask = new CustomTask(FreezeTheShop) };
            });

            // BG31_BOBt2 招募随从 (Recruit a Minion): Add a copy of an enemy minion to your hand. Your opponent gets 3 Coins.
            Add(RecruitMinionDbf, RecruitMinion, card =>
            {
                RequireBobToken(card, RecruitMinion);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 },
                    { PlayReq.REQ_MINION_TARGET, 0 },
                    { PlayReq.REQ_ENEMY_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(RecruitEnemyMinion) };
            });

            // BG31_BOBt3 刷新酒馆 (Refresh the Tavern): Discover a 3-Cost minion. Refresh 3 Mana Crystals.
            Add(RefreshTavernDbf, RefreshTavern, card =>
            {
                RequireBobToken(card, RefreshTavern);
                if (card[GameTag.DISCOVER] != 1)
                    throw new InvalidOperationException("Unexpected printed card: " + RefreshTavern);
                card.Power = new Power
                {
                    PowerTask = new DecisionSpellTask("client/BG31_BOBt3/v1",
                        new DiscoverThenContinueTask(ThreeCostMinionOffers, DiscoverRealRules.PrepareDiscover),
                        new CustomTask(AddChosenAndRefreshMana))
                };
            });

            // BG31_BOBt4 寻找三连 (Find a Triple): Draw a minion. Get 2 copies of it.
            Add(FindTripleDbf, FindTriple, card =>
            {
                RequireBobToken(card, FindTriple);
                card.Power = new Power { PowerTask = new CustomTask(DrawMinionAndGetTwoCopies) };
            });

            // Yogg-Saron's Wheel of Fate: DMF_004 (10 spells this game), BE_EVENT_105 (played an Old God this game)
            // and the six official outcome tokens DMF_004t1..t6.
            ApplyWheel(Add);
        }

        private static void RequireBobToken(Card card, string id)
        {
            if (card.Type != CardType.SPELL || card.Cost != 0 || card.Class != CardClass.NEUTRAL
                || card.Collectible || (int)card.Set != EventSet)
                throw new InvalidOperationException("Unexpected printed card: " + id);
        }

        // ---------------------------------------------------------------- BE_EVENT_104

        /// <summary>
        /// WildDarkmoonBatch.OnCardPlayedWithCost forwards every committed play here (after the source left hand and
        /// with the cost captured before payment). Stamp each BE_EVENT_104 still held when the played card costs
        /// strictly more than its own current cost; this mirrors the official Corrupt cost comparison.
        /// </summary>
        internal static void OnCardPlayedWithCost(Controller controller, IPlayable played, int cost)
        {
            if (controller == null || played == null) return;
            foreach (IPlayable held in controller.HandZone.GetAll().ToArray())
            {
                if (_firstCorrupted == null || !held.Card.IsSameCardAs(_firstCorrupted)) continue;
                if (cost > held.Cost) held[HigherCostPlayedTag] = 1;
            }
        }

        /// <summary>
        /// WildEffectHooks.HandEntered: each new hand residence starts a fresh "while holding this" window.
        /// </summary>
        internal static void OnHandEntered(IPlayable card)
        {
            if (card?.Card != null && _firstCorrupted != null && card.Card.IsSameCardAs(_firstCorrupted))
                card[HigherCostPlayedTag] = 0;
        }

        // Three distinct corrupted cards from the pinned 33-card pool, any class; empty offers when the holding
        // condition was never met, which resolves the Battlecry with no Discover and no card added.
        private static Card[] CorruptedOffers(Game game, Controller controller, IEntity source, TaskStack stack)
        {
            if (source?.Card == null || _firstCorrupted == null || !source.Card.IsSameCardAs(_firstCorrupted)
                || source[HigherCostPlayedTag] == 0) return Array.Empty<Card>();
            if (_corruptedPool.Length == 0) return Array.Empty<Card>();
            return DiscoverTask.GetChoices(new[] { _corruptedPool }, 3, game.Random);
        }

        // Chosen Discover offer: move it from the set-aside zone into the controller's hand (Spellcoiler pattern).
        private static void PutDiscoveredCardInHand(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var chosen = stack?.Playables?.LastOrDefault();
            if (chosen == null || chosen.Zone != controller.SetasideZone) return;
            Generic.AddHandPhase(controller, controller.SetasideZone.Remove(chosen));
            stack.Playables.Clear();
        }

        // ---------------------------------------------------------------- DMF_105t Ring Toss (Corrupted)

        // Two Discover-and-cast steps: each opens a three-offer Discover over the class Secrets and casts the chosen
        // Secret immediately. A hand of rejected offers stays set aside (engine choice cleanup) like other recipes.
        private static ISimpleTask RingTossSpellTask(int secrets)
        {
            var steps = new List<ISimpleTask>();
            for (int i = 0; i < secrets; i++)
            {
                steps.Add(new DiscoverThenContinueTask(RingTossSecretOffers, DiscoverRealRules.PrepareDiscover));
                steps.Add(new CustomTask(CastChosenSecret));
            }
            return new DecisionSpellTask("client/DMF_105t/v1", steps.ToArray());
        }

        // Official "Discover a Secret": the controller's class Secrets in the pinned Wild pool - implemented, not a
        // Quest, and not already active for the controller. Three distinct identities, uniform order via the shared
        // Discover sampler.
        private static Card[] RingTossSecretOffers(Game game, Controller controller, IEntity source, TaskStack stack)
        {
            Card[] candidates = OfflineCardPools.Candidates(game, controller.HeroClass, SecretFilter, source.Card.AssetId,
                    PoolDestination.Hand, sourceClassMask: OfflineCardPools.PrintedClassMask(source.Card), controller: controller)
                .Where(card => card.Type == CardType.SPELL && card.IsSecret && !card.IsQuest
                    && !controller.SecretZone.HasSameCard(card))
                .ToArray();
            candidates = CardIdentity.Distinct(candidates);
            if (candidates.Length == 0) return Array.Empty<Card>();
            return DiscoverTask.GetChoices(new[] { candidates }, 3, game.Random);
        }

        // Cast the chosen Secret offer for free: leave SETASIDE, then Generic.CastSpell owns Secret-zone placement,
        // trigger activation and a full-zone fizzle (WildForgeBlockedBatch CastChosenSecret pattern).
        private static void CastChosenSecret(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var chosen = stack?.Playables?.LastOrDefault();
            if (!(chosen is Spell secret) || !secret.IsSecret) return;
            if (secret.Zone != null) Generic.RemoveFromZone(controller, secret);
            Generic.CastSpell.Invoke(controller, game, secret, null, 0);
        }

        // ---------------------------------------------------------------- BG31_BOB

        // Route the chosen technique token (the fixed-choice offers are the real cards). BG31_BOBt3 is completed by
        // the following Discover + refresh steps, which read the stored token DBF id; the other three resolve now.
        private static void ApplyBobTechnique(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (game.State != State.RUNNING) return;
            var chosen = stack?.Playables?.LastOrDefault();
            if (chosen == null) return;
            int dbf = chosen.Card.AssetId;
            source[BobTechniqueTag] = dbf;
            switch (dbf)
            {
                case FreezeShopDbf:
                    FreezeTheShop(game, controller, source, target, stack);
                    break;
                case RecruitMinionDbf:
                    RecruitEnemyMinion(game, controller, source, target, stack);
                    break;
                case FindTripleDbf:
                    DrawMinionAndGetTwoCopies(game, controller, source, target, stack);
                    break;
                // RefreshTavernDbf: Discover a 3-Cost minion and refresh 3 Mana Crystals in the next two steps.
            }
        }

        // Follow-up Discover offers: only when the chosen technique was BG31_BOBt3, otherwise empty and the recipe
        // continues straight to CompleteBobRefresh (a no-op).
        private static Card[] BobRefreshOffers(Game game, Controller controller, IEntity source, TaskStack stack)
        {
            if (source[BobTechniqueTag] != RefreshTavernDbf) return Array.Empty<Card>();
            return ThreeCostMinionOffers(game, controller, source, stack);
        }

        private static void CompleteBobRefresh(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (source[BobTechniqueTag] != RefreshTavernDbf) return;
            AddChosenAndRefreshMana(game, controller, source, target, stack);
        }

        private static void FreezeTheShop(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (game.State != State.RUNNING) return;
            foreach (Minion enemy in controller.Opponent.BoardZone.Interactable
                .Where(m => !m.IsDead && !m.ToBeDestroyed).ToArray())
                ComplexTask.Freeze(EntityType.TARGET).Process(game, controller, source, enemy, stack);
        }

        // Add a copy of the targeted enemy minion to hand, then the opponent gets 3 Coins. The target comes from
        // BG31_BOB's Battlecry target (or the token's own target when the token is cast directly).
        private static void RecruitEnemyMinion(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (game.State != State.RUNNING) return;
            if (!(target is Minion enemy) || enemy.Controller != controller.Opponent
                || enemy.Zone != controller.Opponent.BoardZone || enemy.IsDead || enemy.ToBeDestroyed) return;
            Generic.Copy(controller, (IPlayable)source, enemy, Zone.HAND);
            new AddCardTo("GAME_005", EntityType.OP_HAND, 3).Process(game, controller, source, null, stack);
        }

        // Draw a minion (first minion in deck order, DrawFromDeck tutor) and get 2 copies of it into hand.
        private static void DrawMinionAndGetTwoCopies(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (game.State != State.RUNNING) return;
            var drawn = new TaskStack();
            ComplexTask.DrawFromDeck(1, SelfCondition.IsMinion).Process(game, controller, source, null, drawn);
            if (drawn.Playables == null) return;
            foreach (IPlayable card in drawn.Playables.ToArray())
                if (card.Zone == controller.HandZone)
                    for (int i = 0; i < 2 && game.State == State.RUNNING; i++)
                        Generic.Copy(controller, (IPlayable)source, card, Zone.HAND);
        }

        // "Discover a 3-Cost minion": implemented class + neutral 3-Cost minions from the match's generation pool.
        private static Card[] ThreeCostMinionOffers(Game game, Controller controller, IEntity source, TaskStack stack)
        {
            var pool = Cards.RandomPool(game, PoolDestination.Hand, source, controller);
            Card[] candidates = pool.WithoutSource(pool.ClassAndNeutral(controller.HeroClass), source)
                .Where(card => card.Implemented && card.Type == CardType.MINION && card.Cost == 3).ToArray();
            return candidates.Length == 0 ? Array.Empty<Card>() : DiscoverTask.GetChoices(new[] { candidates }, 3, game.Random);
        }

        // Chosen 3-Cost minion enters hand, then refresh 3 Mana Crystals (EffectContext.RefreshMana clamps at zero).
        private static void AddChosenAndRefreshMana(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (game.State != State.RUNNING) return;
            var chosen = stack?.Playables?.LastOrDefault();
            if (chosen != null && chosen.Zone == controller.SetasideZone)
                Generic.AddHandPhase(controller, controller.SetasideZone.Remove(chosen));
            new EffectContext(game, controller.Id, source.Id, target?.Id, stack: stack).RefreshMana(3);
        }
    }
}
