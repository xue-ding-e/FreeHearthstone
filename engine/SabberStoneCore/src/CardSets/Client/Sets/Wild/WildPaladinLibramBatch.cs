using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.CardSets.Client.Sets.Wild.BlackTemple;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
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
    /// Libram Paladin completion batch, official zhCN names from the pinned 37.2.0.258741 catalog:
    /// 阳光汲取者莱妮莎 (VAC_507, Sunsapper Lynessa) — Rogue Tourist; your spells that cost (2) or less cast twice.
    /// 斩星巨刃 (GDB_726, Interstellar Starslicer) — Battlecry and Deathrattle: reduce the Cost of your Librams by (1)
    ///   this game. It feeds the shared <see cref="BtPaladinCards.LibramDiscount"/> counter used by BT_020/BT_026.
    /// 星际研究员 (GDB_728, Interstellar Researcher) — Battlecry and Spellburst: draw a Libram.
    /// 明澈圣契 (GDB_137, Libram of Clarity) — draw 2 minions; if this costs (0), give them +2/+1.
    /// 神性圣契 (GDB_138, Libram of Divinity) — give a minion +3/+3; if this costs (0), return this to your hand at
    ///   the end of your turn.
    /// The printed Libram tokens (GDB_137e1 明澈, GDB_138e 神圣学识, GDB_138e2 神性圣契, GDB_726e 星际圣契附加效果) are
    /// registered with their official definitions as well. Registered by <see cref="WildModules"/> as Wild effect modules.
    ///
    /// 莱妮莎 rides the shared repeat-cast rules (<see cref="RepeatRules"/>): a living, non-silenced, non-Dormant
    /// Lynessa declares the "cost (2) or less" source kind, so a hand-played spell whose current Cost (after all
    /// discounts) is 0, 1 or 2 gets one repeat cast through the same path Niriof the Crater and Sinestra use. The
    /// declaration is binary: two copies of the same source do not stack. Libram of Clarity/Divinity carry the
    /// existing LibramDiscount adaptive cost aura and read their own paid cost for the "costs (0)" clause, so a
    /// Lynessa repeat sees the same zero-cost test as the first cast.
    /// </summary>
    internal static class WildPaladinLibramBatch
    {
        internal const string SunsapperLynessaId = "VAC_507";
        internal const string InterstellarStarslicerId = "GDB_726";
        internal const string InterstellarResearcherId = "GDB_728";
        internal const string LibramOfClarityId = "GDB_137";
        internal const string LibramOfDivinityId = "GDB_138";
        internal const string ClarityBuffId = "GDB_137e1";
        internal const string DivinityBuffId = "GDB_138e";
        internal const string DivinityTimerId = "GDB_138e2";
        internal const string StarslicerEnchantmentId = "GDB_726e";

        private const int Space = 1935;
        private const int IslandVacation = 1905;

        // Official card-data tag 1546 marks the Libram spell family (BT_011, BT_024, BT_025, GDB_137, GDB_138, GDB_139,
        // YOP_011 and YOP_011t). It is not a named GameTag in this engine, so the filter reads the raw tag value.
        internal static readonly GameTag LibramTag = (GameTag)1546;

        // "Draw a Libram" matches every official Libram card in the actual deck, implemented or not; non-Libram cards
        // stay in the deck and an empty eligible pool draws nothing (no fatigue), exactly like Knight of Anointment.
        private static readonly SelfCondition IsLibram = new SelfCondition(p => p.Card[LibramTag] == 1);

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Add(int dbfId, string id, Action<Card> configure)
            {
                register(dbfId, id, card =>
                {
                    configure(card);
                    card.Implemented = true;
                    card.ExcludeFromLegacyRandomPools = true;
                });
            }

            // [VAC_507] 阳光汲取者莱妮莎 (Sunsapper Lynessa) — 5-mana 2/6 Paladin Legendary minion, Island Vacation (1905).
            // Rogue Tourist. Your spells that cost (2) or less cast twice.
            Add(105682, SunsapperLynessaId, ConfigureSunsapperLynessa);

            // [GDB_726] 斩星巨刃 (Interstellar Starslicer) — 3-mana 3/2 Paladin Rare weapon, Space (1935).
            // Battlecry and Deathrattle: Reduce the Cost of your Librams by (1) this game.
            Add(110573, InterstellarStarslicerId, ConfigureInterstellarStarslicer);
            // GDB_726e 星际圣契附加效果 — the printed visual/effect token; the discount lives on the shared controller counter.
            Add(110574, StarslicerEnchantmentId, card =>
            {
                Require(card.AssetId == 110574 && card.Id == StarslicerEnchantmentId
                    && card.Name == "Interstellar Libram Enchantment" && card.Type == CardType.ENCHANTMENT
                    && (int)card.Set == Space && card.Class == CardClass.PALADIN && !card.Collectible
                    && card.Text == "Your Librams cost (1) less this game.",
                    StarslicerEnchantmentId, "enchantment data");
                card.Power = new Power();
            });

            // [GDB_728] 星际研究员 (Interstellar Researcher) — 2-mana 2/2 Paladin Common Draenei minion, Space (1935).
            // Battlecry and Spellburst: Draw a Libram.
            Add(110610, InterstellarResearcherId, ConfigureInterstellarResearcher);

            // [GDB_137] 明澈圣契 (Libram of Clarity) — 3-mana Paladin Common Holy spell, Space (1935).
            // Draw 2 minions. If this costs (0), give them +2/+1.
            Add(111644, LibramOfClarityId, ConfigureLibramOfClarity);
            // GDB_137e1 明澈 — +2/+1 hand enchantment for the two minions drawn by a zero-cost Libram of Clarity.
            Add(111887, ClarityBuffId, card =>
            {
                Require(card.AssetId == 111887 && card.Id == ClarityBuffId && card.Name == "Clarity"
                    && card.Type == CardType.ENCHANTMENT && (int)card.Set == Space && card.Class == CardClass.PALADIN
                    && !card.Collectible && card.Text == "+2/+1.",
                    ClarityBuffId, "enchantment data");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(1)) };
            });

            // [GDB_138] 神性圣契 (Libram of Divinity) — 4-mana Paladin Epic Holy spell, Space (1935).
            // Give a minion +3/+3. If this costs (0), return this to your hand at the end of your turn.
            Add(111647, LibramOfDivinityId, ConfigureLibramOfDivinity);
            // GDB_138e 神圣学识 — +3/+3 enchantment applied to the chosen minion.
            Add(111649, DivinityBuffId, card =>
            {
                Require(card.AssetId == 111649 && card.Id == DivinityBuffId && card.Name == "Divine Learnings"
                    && card.Type == CardType.ENCHANTMENT && (int)card.Set == Space && card.Class == CardClass.PALADIN
                    && !card.Collectible && card.Text == "+3/+3.",
                    DivinityBuffId, "enchantment data");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(3), Effects.Health_N(3)) };
            });
            // GDB_138e2 神性圣契 — the printed "At the end of your turn, get a Libram of Divinity" timer. It is attached
            // to the caster when a zero-cost Libram of Divinity resolves; the first timer returns the cast spell entity
            // from the graveyard and any further zero-cost resolution of the same entity returns a fresh copy, mirroring
            // the pinned Eternal Firebolt delayed-return rule. A full hand simply loses the return when the timer fires.
            Add(115363, DivinityTimerId, card =>
            {
                Require(card.AssetId == 115363 && card.Id == DivinityTimerId && card.Name == "Libram of Divinity"
                    && card.Type == CardType.ENCHANTMENT && (int)card.Set == Space && card.Class == CardClass.PALADIN
                    && !card.Collectible && card.Text == "At the end of your turn, get a Libram of Divinity.",
                    DivinityTimerId, "enchantment data");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        SingleTask = new CustomTask(ReturnLibramOfDivinity)
                    }
                };
            });
        }

        private static void Require(bool condition, string id, string what)
        {
            if (!condition)
                throw new InvalidOperationException("Unexpected printed " + what + ": " + id);
        }

        // ---------------------------------------------------------------- 阳光汲取者莱妮莎 (VAC_507)

        private static void ConfigureSunsapperLynessa(Card card)
        {
            // [x]<b>Rogue Tourist</b>\nYour spells that cost (2)\nor less cast twice.
            Require(card.AssetId == 105682 && card.Id == SunsapperLynessaId && card.Name == "Sunsapper Lynessa"
                && card.Type == CardType.MINION && card.Cost == 5 && card.ATK == 2 && card.Health == 6
                && card.Class == CardClass.PALADIN && card.Rarity == Rarity.LEGENDARY && (int)card.Set == IslandVacation
                && card.Collectible && card.Races.Count == 0
                && card[GameTag.ELITE] == 1 && card[GameTag.AURA] == 1
                && card[GameTag.BATTLECRY] == 0 && card[GameTag.DEATHRATTLE] == 0
                && card[GameTag.TRIGGER_VISUAL] == 0 && card[GameTag.TAUNT] == 0
                && card[(GameTag)1724] == 1 && card[(GameTag)2589] == 1 && card[(GameTag)2936] == 1
                && card[(GameTag)3228] == 7 && card[(GameTag)3597] == 1 && card[(GameTag)4357] == 1
                && card.Text == "[x]<b>Rogue Tourist</b>\nYour spells that cost (2)\nor less cast twice.",
                SunsapperLynessaId, "minion data");
            // The repeat rule is definition metadata like ColossalRules: a living copy on the board is read by
            // RepeatRules.QualifiedSource. Existing repeat infrastructure owns the second cast (same spell entity, same
            // resolved target), Counterspell cancellation, target/Kill validation, Choose One branches and history.
            RepeatRules.Declare(card, RepeatRules.TwoOrLess);
            card.Power = new Power();
        }

        // ---------------------------------------------------------------- 斩星巨刃 (GDB_726)

        private static void ConfigureInterstellarStarslicer(Card card)
        {
            // <b>Battlecry and Deathrattle:</b> Reduce the Cost of your Librams by (1)\nthis game.
            Require(card.AssetId == 110573 && card.Id == InterstellarStarslicerId && card.Name == "Interstellar Starslicer"
                && card.Type == CardType.WEAPON && card.Cost == 3 && card.ATK == 3 && card.Health == 2
                && card[GameTag.HEALTH] == 2 && card[GameTag.DURABILITY] == 2 && card[GameTag.DAMAGE] == 0
                && card.Class == CardClass.PALADIN && card.Rarity == Rarity.RARE && (int)card.Set == Space
                && card.Collectible && card[GameTag.BATTLECRY] == 1 && card[GameTag.DEATHRATTLE] == 1
                && card[GameTag.TRIGGER_VISUAL] == 0 && card[GameTag.SPELLBURST] == 0
                && card.Text == "<b>Battlecry and Deathrattle:</b> Reduce the Cost of your Librams by (1)\nthis game.",
                InterstellarStarslicerId, "weapon data");
            // Both triggers feed the same per-controller counter as Aldor Attendant and Aldor Truthseeker. The counter
            // lives on the controller, so it survives the weapon leaving play and every later Libram drawn or returned.
            card.Power = new Power
            {
                PowerTask = new CustomTask(GrantLibramDiscount),
                DeathrattleTask = new CustomTask(GrantLibramDiscount)
            };
        }

        private static void GrantLibramDiscount(Game game, Controller controller, IEntity source, IPlayable target,
            TaskStack stack)
        {
            controller[BtPaladinCards.LibramDiscount] += 1;
        }

        // ---------------------------------------------------------------- 星际研究员 (GDB_728)

        private static void ConfigureInterstellarResearcher(Card card)
        {
            // <b>Battlecry and <b>Spellburst</b>:</b> Draw a Libram.
            Require(card.AssetId == 110610 && card.Id == InterstellarResearcherId && card.Name == "Interstellar Researcher"
                && card.Type == CardType.MINION && card.Cost == 2 && card.ATK == 2 && card.Health == 2
                && card.Class == CardClass.PALADIN && card.Rarity == Rarity.COMMON && (int)card.Set == Space
                && card.Collectible && card.IsRace(Race.DRAENEI) && card.Races.Count == 1
                && card[GameTag.BATTLECRY] == 1 && card[GameTag.SPELLBURST] == 1
                && card[GameTag.TRIGGER_VISUAL] == 0 && card[GameTag.SPELL_SCHOOL] == 0
                && card.Text == "<b>Battlecry and <b>Spellburst</b>:</b> Draw a Libram.",
                InterstellarResearcherId, "minion data");
            card.Power = new Power
            {
                // Battlecry and Spellburst each draw one actual Libram card from the deck through the normal draw
                // pipeline (random among eligible Librams, overdraw burns, no eligible card draws nothing and does not
                // fatigue). SpellburstRules.AfterSpell spends the keyword once and removes the listener; the Battlecry
                // outcome never affects whether the fresh Spellburst remains live.
                PowerTask = DrawLibram(),
                Trigger = SpellburstRules.AfterSpell(DrawLibram())
            };
        }

        private static ISimpleTask DrawLibram() => ComplexTask.DrawFromDeck(1, IsLibram);

        // ---------------------------------------------------------------- 明澈圣契 (GDB_137)

        private static void ConfigureLibramOfClarity(Card card)
        {
            // Draw 2 minions. If this costs (0), give them +2/+1.
            Require(card.AssetId == 111644 && card.Id == LibramOfClarityId && card.Name == "Libram of Clarity"
                && card.Type == CardType.SPELL && card.Cost == 3 && card.Class == CardClass.PALADIN
                && card.Rarity == Rarity.COMMON && (int)card.Set == Space && card.Collectible
                && card[GameTag.SPELL_SCHOOL] == 5 && card[LibramTag] == 1
                && card[GameTag.MULTIPLE_CLASSES] == 0 && card.PlayRequirements.Count == 0
                && card[GameTag.TRIGGER_VISUAL] == 0
                && card.Text == "Draw 2 minions.\nIf this costs (0), give them +2/+1.",
                LibramOfClarityId, "spell data");
            // The Libram family's shared adaptive discount (Aldor Attendant/Truthseeker, Interstellar Starslicer); the
            // CostManager floors at zero. ConsumesHistory lets the effect pin its own cast kind and paid cost so a
            // Lynessa repeat still reads the original zero-cost payment.
            card.ConsumesHistory = true;
            card.Power = new Power
            {
                PowerTask = new CustomTask(LibramOfClarity),
                Aura = new AdaptiveCostEffect(p => p.Controller[BtPaladinCards.LibramDiscount])
            };
        }

        private static void LibramOfClarity(Game game, Controller controller, IEntity source, IPlayable target,
            TaskStack stack)
        {
            var spell = (IPlayable)source;
            bool zeroCost = WasCastAtZeroCost(spell);
            // Draw exactly two random minion cards from the actual deck (fewer when the deck holds fewer minions; an
            // empty eligible pool draws nothing and does not fatigue). DrawStackTask routes every selected card
            // through Generic.DrawBlock, so draw triggers and full-hand overdraw burn behave like any other draw.
            var drawStack = new TaskStack();
            ComplexTask.DrawFromDeck(2, SelfCondition.IsMinion).Process(game, controller, source, null, drawStack);
            if (!zeroCost || drawStack.Playables == null) return;
            Card buff = Cards.FromId(ClarityBuffId);
            // Only the minions physically in hand after the draw are buffed: a card burned by a full hand (or moved
            // out of hand by a draw reaction) never receives the +2/+1 enchantment.
            foreach (IPlayable drawn in drawStack.Playables.Where(p => p.Zone == controller.HandZone).ToArray())
                Generic.AddEnchantmentBlock(game, buff, spell, drawn);
        }

        // ---------------------------------------------------------------- 神性圣契 (GDB_138)

        private static void ConfigureLibramOfDivinity(Card card)
        {
            // Give a minion +3/+3. If this costs (0), return this to your hand\nat the end of your turn.
            Require(card.AssetId == 111647 && card.Id == LibramOfDivinityId && card.Name == "Libram of Divinity"
                && card.Type == CardType.SPELL && card.Cost == 4 && card.Class == CardClass.PALADIN
                && card.Rarity == Rarity.EPIC && (int)card.Set == Space && card.Collectible
                && card[GameTag.SPELL_SCHOOL] == 5 && card[LibramTag] == 1
                && card[GameTag.MULTIPLE_CLASSES] == 0 && card[GameTag.TRIGGER_VISUAL] == 0
                && card.Text == "Give a minion +3/+3. If this costs (0), return this to your hand\nat the end of your turn.",
                LibramOfDivinityId, "spell data");
            // "Give a minion +3/+3": any minion, friendly or enemy, matching the other Libram buffs (BT_025).
            card.SetPlayRequirements(new Dictionary<PlayReq, int>
            {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
            });
            card.ConsumesHistory = true;
            card.Power = new Power
            {
                PowerTask = new CustomTask(LibramOfDivinity),
                Aura = new AdaptiveCostEffect(p => p.Controller[BtPaladinCards.LibramDiscount])
            };
        }

        private static void LibramOfDivinity(Game game, Controller controller, IEntity source, IPlayable target,
            TaskStack stack)
        {
            var spell = (IPlayable)source;
            bool zeroCost = WasCastAtZeroCost(spell);
            new AddEnchantmentTask(DivinityBuffId, EntityType.TARGET).Process(game, controller, source, target, stack);
            if (!zeroCost) return;
            // Every zero-cost resolution schedules one end-of-turn return. The first timer for this spell entity owns
            // the original card; a further zero-cost resolution of the same entity (e.g. Lynessa's repeat) schedules a
            // fresh copy, the pinned Eternal Firebolt rule for "return this ... at the end of your turn" casts.
            bool extra = controller.AppliedEnchantments?.Any(e =>
                e.Card.Id == DivinityTimerId && e.Creator == spell) == true;
            Generic.AddEnchantmentBlock(game, Cards.FromId(DivinityTimerId), spell, controller,
                capturedCard: extra ? spell.Card : null);
        }

        private static void ReturnLibramOfDivinity(Game game, Controller controller, IEntity source, IPlayable target,
            TaskStack stack)
        {
            var timer = (Enchantment)source;
            var spell = timer.Creator;
            if (timer.CapturedCard != null)
            {
                // Additional zero-cost resolution: a fresh Libram of Divinity enters the hand if there is room.
                if (!controller.HandZone.IsFull)
                    Generic.AddHandPhase(controller, Entity.FromCard(controller, timer.CapturedCard, creator: spell));
            }
            else if (spell != null && spell.Zone == controller.GraveyardZone && !controller.HandZone.IsFull)
            {
                // The original cast spell returns with its own entity id. Leaving the hand reset its printed cost, and
                // HandZone.Add re-activates the Libram adaptive cost aura, so no stale zero cost lingers on the card.
                controller.GraveyardZone.Remove(spell);
                Generic.AddHandPhase(controller, spell);
            }
            // The timer is one-shot. A full hand (or a spell that already left the graveyard) simply loses this
            // return: the timer is still removed and nothing is burned or added to hand.
            timer.Remove();
        }

        // ---------------------------------------------------------------- shared cost predicate

        /// <summary>
        /// True when <paramref name="spell"/> was cast for (0). A hand play — including a repeat cast of the same
        /// entity by Lynessa/Niriof/Sinestra — uses the committed payment stored in TAG_LAST_KNOWN_COST_IN_HAND;
        /// an automatic Effect/Drawn cast never paid a hand cost, so its current Cost is the one checked. This keeps
        /// "if this costs (0)" true for Lynessa's second cast of a Libram discounted to zero, false for a 2/3-cost
        /// Libram, and false for a 3/4-cost spell cast from the deck for free.
        /// </summary>
        internal static bool WasCastAtZeroCost(IPlayable spell)
        {
            var cast = new EffectContext(spell.Game, spell.Controller.Id, spell.Id).History.Casts()
                .LastOrDefault(f => f.EntityId == spell.Id && f.Outcome == HistoryCastOutcome.Started);
            if (cast == null || cast.CasterKind == HistoryCastKind.Player || cast.CasterKind == HistoryCastKind.Repeat)
                return spell[GameTag.TAG_LAST_KNOWN_COST_IN_HAND] == 0;
            return spell.Cost == 0;
        }
    }
}
