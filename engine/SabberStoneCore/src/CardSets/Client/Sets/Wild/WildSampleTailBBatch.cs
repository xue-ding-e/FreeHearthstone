using System;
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
    /// Sample-deck tail batch:
    ///   死亡甲虫 (NX2_010; enchantment NX2_010e 致命死亡),
    ///   盛夏花童 (ETC_376, Summer Flowerchild; enchantment ETC_376e 阳光),
    ///   音箱践踏者 (JAM_034, Speaker Stomper; enchantment JAM_034e 太吵了) and
    ///   锋鳞 (TTN_924, Razorscale).
    /// Each registration asserts the official 37.2.0.258741 DBF/name/cost/type/class/rarity/stats/tags/keywords before
    /// attaching its script. 十字军光环 (LEG_TTN_908) is already registered with its CORE_HIDDEN twin TTN_908 by
    /// <see cref="WildLegacyBatch"/>; it is not duplicated here.
    ///
    /// Manathirst uses the shared ManathirstRules check on permanent mana crystals (BaseMana, tag 2498 = 11).
    /// Finale is checked as RemainingMana == 0 when the Battlecry resolves, after the card's cost has been paid.
    /// TTN_924's global cost floor is applied by CostRules.AdjustCost after every other modification; it is a pure
    /// board check, so no private state enters snapshots or canonical state.
    /// </summary>
    internal static class WildSampleTailBBatch
    {
        internal const string DeathBeetleId = "NX2_010";
        internal const string DeathBeetleEnchantId = "NX2_010e";
        internal const string SummerFlowerchildId = "ETC_376";
        internal const string SummerFlowerchildEnchantId = "ETC_376e";
        internal const string SpeakerStomperId = "JAM_034";
        internal const string SpeakerStomperTaxId = "JAM_034e";
        internal const string RazorscaleId = "TTN_924";

        // Printed Finale tag on ETC_376 in the pinned export.
        internal const GameTag FinaleTag = (GameTag)2820;
        // Printed Manathirst threshold tag on NX2_010 in the pinned export (read by ManathirstRules).
        internal const GameTag ManathirstThresholdTag = (GameTag)2498;

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Add(int dbf, string id, Action<Card> configure)
            {
                register(dbf, id, card =>
                {
                    configure(card);
                    card.ExcludeFromLegacyRandomPools = true;
                    card.Implemented = true;
                });
            }

            // ============================================================ DRUID

            // [NX2_010] 死亡甲虫 (DBF 86507) — 6-mana 6/6 Druid Common minion, RETURN_OF_THE_LICH_KING (1776):
            // Taunt. Manathirst (11): Gain +4/+4 and Charge.
            // Manathirst is a standalone effect (it does not say "instead"), so it is not a Battlecry modifier and
            // Brann does not repeat it: ManathirstRules.Enqueue runs the declared task once after all Battlecry grants
            // only when the minion was played from hand and the controller has at least 11 permanent mana crystals.
            // The official NX2_010e "+4/+4." enchantment is permanent; Charge is the shared Charge task (tag + readiness
            // for this turn). Both are resolved after the 6/6 Taunt body has entered play.
            Add(86507, DeathBeetleId, card =>
            {
                Require(card.AssetId == 86507 && card.Id == DeathBeetleId && card.Name == "Death Beetle"
                    && card.Type == CardType.MINION && card.Cost == 6 && card.ATK == 6 && card.Health == 6
                    && card.Class == CardClass.DRUID && card.Rarity == Rarity.COMMON && (int)card.Set == 1776
                    && card.Collectible && card.IsRace(Race.UNDEAD) && card.IsRace(Race.BEAST)
                    && card[GameTag.TAUNT] == 1 && card[GameTag.BATTLECRY] == 0 && card[FinaleTag] == 0
                    && card[ManathirstThresholdTag] == 11 && card[(GameTag)2542] == 1
                    && card.Text == "<b>Taunt</b>\n<b>Manathirst (@):</b> Gain +4/+4 and <b>Charge</b>.",
                    DeathBeetleId, "minion data");
                card.PoweredUpWhen(ManathirstRules.Active);
                ManathirstRules.Declare(card, ComplexTask.Create(
                    new AddEnchantmentTask(DeathBeetleEnchantId, EntityType.SOURCE),
                    ComplexTask.Charge(EntityType.SOURCE)));
            });
            // [NX2_010e] 致命死亡 (DBF 93126) — official Deathly enchantment: +4/+4.
            Add(93126, DeathBeetleEnchantId, card =>
            {
                Require(card.AssetId == 93126 && card.Id == DeathBeetleEnchantId && card.Name == "Deathly"
                    && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.DRUID
                    && card.Rarity == Rarity.INVALID && (int)card.Set == 1776 && !card.Collectible
                    && card.Text == "+4/+4." && card[GameTag.COST] == 0,
                    DeathBeetleEnchantId, "enchantment data");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(4)) };
            });

            // [ETC_376] 盛夏花童 (DBF 94205) — 5-mana 4/5 Druid Rare minion, BATTLE_OF_THE_BANDS (1809):
            // Battlecry: Draw two cards that cost (6) or more. Finale: They cost (1) less.
            // The Battlecry draws up to two random physical cards whose current Cost is at least (6) (the same
            // SelfCondition.IsCost check used by the existing cost-based tutors FaeTrickster and RotheartDryad);
            // fewer matches draw fewer cards and no match never causes fatigue. Finale is checked when the Battlecry
            // resolves: the cost has already been paid, so RemainingMana == 0 means this card spent all remaining Mana
            // (current cost, temporary Mana included; a 0-cost play at 0 Mana also qualifies), the same check ETC_075
            // uses in WildWeaponPackage. Each drawn card that is
            // still in hand then receives the official ETC_376e "Costs (1) less." enchantment; a burned or later-moved
            // card gets nothing.
            Add(94205, SummerFlowerchildId, card =>
            {
                Require(card.AssetId == 94205 && card.Id == SummerFlowerchildId && card.Name == "Summer Flowerchild"
                    && card.Type == CardType.MINION && card.Cost == 5 && card.ATK == 4 && card.Health == 5
                    && card.Class == CardClass.DRUID && card.Rarity == Rarity.RARE && (int)card.Set == 1809
                    && card.Collectible && card.Races.Count == 0 && card[GameTag.BATTLECRY] == 1
                    && card[FinaleTag] == 1 && card[ManathirstThresholdTag] == 0
                    && card.Text == "[x]__<b>Battlecry:</b> Draw two cards__\nthat cost (6) or more.\n<b>Finale:</b> They cost (1) less.",
                    SummerFlowerchildId, "minion data");
                card.Power = new Power { PowerTask = new CustomTask(DrawTwoExpensive) };
            });
            // [ETC_376e] 阳光 (DBF 98433) — official Sunny enchantment: Costs (1) less.
            Add(98433, SummerFlowerchildEnchantId, card =>
            {
                Require(card.AssetId == 98433 && card.Id == SummerFlowerchildEnchantId && card.Name == "Sunny"
                    && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.DRUID
                    && card.Rarity == Rarity.INVALID && (int)card.Set == 1809 && !card.Collectible
                    && card.Text == "Costs (1) less." && card[GameTag.COST] == 0,
                    SummerFlowerchildEnchantId, "enchantment data");
                card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(1)) };
            });

            // ============================================================ NEUTRAL

            // [JAM_034] 音箱践踏者 (DBF 95405) — 4-mana 4/4 Neutral Rare minion, BATTLE_OF_THE_BANDS (1809):
            // Tradeable. Battlecry: Enemy spells cost (2) more next turn.
            // Tradeable is the shared printed keyword (TRADEABLE=1, DECK_ACTION_COST=1): trading costs 1 Mana, never
            // triggers the Battlecry, shuffles this card into the deck and draws the top card.
            Add(95405, SpeakerStomperId, card =>
            {
                Require(card.AssetId == 95405 && card.Id == SpeakerStomperId && card.Name == "Speaker Stomper"
                    && card.Type == CardType.MINION && card.Cost == 4 && card.ATK == 4 && card.Health == 4
                    && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.RARE && (int)card.Set == 1809
                    && card.Collectible && card.Races.Count == 0
                    && card[GameTag.BATTLECRY] == 1 && card[GameTag.TRADEABLE] == 1
                    && card[GameTag.DECK_ACTION_COST] == 1
                    && card.Text == "[x]<b>Tradeable</b>\n<b>Battlecry:</b> Enemy spells\ncost (2) more next turn.",
                    SpeakerStomperId, "minion data");
                card.Power = new Power { PowerTask = new AddEnchantmentTask(SpeakerStomperTaxId, EntityType.OP_CONTROLLER) };
            });
            // [JAM_034e] 太吵了 (DBF 95406) — official Too Loud enchantment: Your spells cost (2) more this turn.
            // Attached to the opponent, but controlled by the caster. OP_HAND applies +2 to spell cards in the
            // opponent's hand; IsOpTurn at TURN_END removes it at the end of the opponent's next turn (not the
            // caster's). This mirrors Loatheb's FP1_030e exactly. The pinned 37.0 export marks JAM_034e as AURA
            // but not TAG_ONE_TURN_EFFECT, so Enchantment.GetInstance does not schedule it for the caster's turn end.
            Add(95406, SpeakerStomperTaxId, card =>
            {
                Require(card.AssetId == 95406 && card.Id == SpeakerStomperTaxId && card.Name == "Too Loud"
                    && card.Type == CardType.ENCHANTMENT && card.Class == CardClass.NEUTRAL
                    && card.Rarity == Rarity.INVALID && (int)card.Set == 1809 && !card.Collectible
                    && card[GameTag.AURA] == 1 && card[GameTag.TAG_ONE_TURN_EFFECT] == 0
                    && card.Text == "Your spells cost (2) more this turn.",
                    SpeakerStomperTaxId, "enchantment data");
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.OP_HAND, Effects.AddCost(2))
                    {
                        Condition = SelfCondition.IsSpell,
                        RemoveTrigger = (TriggerType.TURN_END, SelfCondition.IsOpTurn)
                    }
                };
            });

            // [TTN_924] 锋鳞 (DBF 97352) — 3-mana 2/4 Neutral Epic Dragon minion, TITANS (1858):
            // Cards can't cost less than (2).
            // The floor is applied at the end of CostRules.AdjustCost, after every reduction, aura, rule and the
            // Echo floor, while this minion is alive, unsilenced and non-Dormant on either player's board. It affects
            // all cards of both players (including naturally 0/1-cost cards) and leaves Hero Powers and Trade costs
            // alone. Being a pure board check, it needs no persistent tags or counters and ends immediately on death,
            // Silence, transform or leaving play.
            Add(97352, RazorscaleId, card =>
            {
                Require(card.AssetId == 97352 && card.Id == RazorscaleId && card.Name == "Razorscale"
                    && card.Type == CardType.MINION && card.Cost == 3 && card.ATK == 2 && card.Health == 4
                    && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.EPIC && (int)card.Set == 1858
                    && card.Collectible && card.IsRace(Race.DRAGON) && card.Races.Count == 1
                    && card[GameTag.AURA] == 1 && card[GameTag.BATTLECRY] == 0
                    && card.Text == "Cards can't cost\nless than (2).",
                    RazorscaleId, "minion data");
                card.Power = new Power();
            });
        }

        private static void Require(bool condition, string id, string what)
        {
            if (!condition)
                throw new InvalidOperationException("Unexpected printed " + what + ": " + id);
        }

        // ---------------------------------------------------------------- ETC_376 盛夏花童

        // "Battlecry: Draw two cards that cost (6) or more. Finale: They cost (1) less."
        // ComplexTask.DrawFromDeck samples up to two matching physical deck cards (RandomTask uses ChooseNElements,
        // with the normal OnRandomHappened notification) and draws them through Generic.DrawBlock, so the ordinary
        // draw pipeline handles hand burn, casts-when-drawn and draw triggers. RemainingMana is read after payment.
        private static void DrawTwoExpensive(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var drawn = new TaskStack();
            ComplexTask.DrawFromDeck(2, SelfCondition.IsCost(6, RelaSign.GEQ)).Process(game, controller, source, null, drawn);
            if (controller.RemainingMana != 0 || drawn.Playables == null) return;
            Card sunny = Cards.FromId(SummerFlowerchildEnchantId);
            foreach (IPlayable card in drawn.Playables)
                if (card.Zone == controller.HandZone)
                    Generic.AddEnchantmentBlock(game, sunny, (IPlayable)source, card);
        }
    }
}
