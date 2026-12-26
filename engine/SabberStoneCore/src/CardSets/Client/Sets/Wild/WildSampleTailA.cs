using System;
using System.Linq;
using SabberStoneCore.Actions;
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
    /// mech-paladin / player-feedback sample tail batch, official zhCN names taken from the pinned 37.2.0.258741
    /// catalog: 石炉守备官 (AV_343, Stonehearth Vindicator), 忙碌机器人 (WORK_002, Busy-Bot),
    /// 安保自动机 (TSC_928, Security Automaton), 雷达探测 (TSC_079, Radar Detector) and
    /// 频率振荡机 (ETC_106, Frequency Oscillator), together with their official enchantments
    /// 石炉之韧 / 忙啊忙 / 上紧发条 / 振荡 (AV_343e, WORK_002e, TSC_928e, ETC_106e).
    /// Every registration asserts the official facts row (DBF, name, cost, type, class, rarity, set, collectible,
    /// stats, races, keywords and text) before attaching its script. Registered by <see cref="WildModules"/> as
    /// Wild effect modules: they stay out of the frozen legacy random pools and out of the 37.2 Standard meta.
    /// Runtime proofs: tests/engine-proof/SampleTailAProof.cs.
    /// </summary>
    internal static class WildSampleTailA
    {
        internal const int StonehearthVindicatorDbf = 70265;
        internal const string StonehearthVindicatorId = "AV_343";
        internal const int StoneFortitudeDbf = 71152;
        internal const string StoneFortitudeId = "AV_343e";
        internal const int BusyBotDbf = 110751;
        internal const string BusyBotId = "WORK_002";
        internal const int BusyBusyBusyDbf = 110752;
        internal const string BusyBusyBusyId = "WORK_002e";
        internal const int SecurityAutomatonDbf = 72338;
        internal const string SecurityAutomatonId = "TSC_928";
        internal const int OverclockedDbf = 72887;
        internal const string OverclockedId = "TSC_928e";
        internal const int RadarDetectorDbf = 76250;
        internal const string RadarDetectorId = "TSC_079";
        internal const int FrequencyOscillatorDbf = 92249;
        internal const string FrequencyOscillatorId = "ETC_106";
        internal const int OscillatingDbf = 95141;
        internal const string OscillatingId = "ETC_106e";

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Add(int dbf, string id, Action<Card> configure)
            {
                register(dbf, id, card =>
                {
                    configure(card);
                    card.Implemented = true;
                    card.ExcludeFromLegacyRandomPools = true;
                });
            }

            // [AV_343] 石炉守备官 (Stonehearth Vindicator) — 3-mana 3/1 Paladin Epic Draenei minion,
            // Fractured in Alterac Valley (1626): "Battlecry: Draw a spell that costs (3) or less.
            // It costs (0) this turn."
            Add(StonehearthVindicatorDbf, StonehearthVindicatorId, card =>
            {
                Require(card.AssetId == StonehearthVindicatorDbf && card.Id == StonehearthVindicatorId
                    && card.Name == "Stonehearth Vindicator"
                    && card.Type == CardType.MINION && card.Cost == 3 && card.Class == CardClass.PALADIN
                    && card.Rarity == Rarity.EPIC && (int)card.Set == 1626 && card.Collectible
                    && card.ATK == 3 && card.Health == 1 && card.IsRace(Race.DRAENEI) && card.Races.Count == 1
                    && card[GameTag.BATTLECRY] == 1 && card[GameTag.TRIGGER_VISUAL] == 0
                    && card[GameTag.TAUNT] == 0 && card[GameTag.DIVINE_SHIELD] == 0
                    && card[GameTag.SPELL_SCHOOL] == 0 && card[GameTag.MULTIPLE_CLASSES] == 0
                    && card.Text == "[x]<b>Battlecry:</b> Draw a spell\nthat costs (3) or less.\nIt costs (0) this turn.",
                    StonehearthVindicatorId, "minion data");
                // The tutor is the engine's standard filtered draw chain: snapshot the actual deck, keep spells only
                // (SelfCondition.IsSpell is the live Spell entity check) whose current Cost is <= 3
                // (SelfCondition.IsCost reads me.Cost, so deck-hand modifiers and prior cost changes count, matching
                // the Fae Trickster / Rotheart Dryad cost-filtered draws), pick one uniformly with the game RNG, and
                // draw through DrawStackTask -> Generic.Draw: a full hand burns the card and no eligible card means
                // RandomTask STOP, so nothing is drawn and no fatigue is taken. The tail task sees the same selected
                // entity in stack.Playables and, only if it actually reached the hand, attaches the official
                // one-turn AV_343e enchantment to that drawn card alone.
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new IncludeTask(EntityType.DECK),
                        new FilterStackTask(SelfCondition.IsSpell, SelfCondition.IsCost(3, RelaSign.LEQ)),
                        new RandomTask(1, EntityType.STACK),
                        new DrawStackTask(),
                        new CustomTask(GrantStoneFortitude))
                };
            });

            // [AV_343e] 石炉之韧 (Stone Fortitude) — official one-turn Paladin enchantment (DBF 71152):
            // "Costs (0)  this turn." The facts row carries TAG_ONE_TURN_EFFECT (338) = 1.
            Add(StoneFortitudeDbf, StoneFortitudeId, card =>
            {
                Require(card.AssetId == StoneFortitudeDbf && card.Id == StoneFortitudeId
                    && card.Name == "Stone Fortitude" && card.Type == CardType.ENCHANTMENT
                    && card.Cost == 0 && card.Class == CardClass.PALADIN && card.Rarity == Rarity.INVALID
                    && (int)card.Set == 1626 && !card.Collectible && card.Races.Count == 0
                    && card[GameTag.TAG_ONE_TURN_EFFECT] == 1 && card[GameTag.BATTLECRY] == 0
                    && card[GameTag.TRIGGER_VISUAL] == 0 && card.Text == "Costs (0)  this turn.",
                    StoneFortitudeId, "enchantment data");
                // The printed TAG_ONE_TURN_EFFECT both schedules the enchantment actor for Game.MainCleanUp and makes
                // Enchant.ActivateBoundTo install the printed COST SET (0) as a one-turn CostRules overlay on its
                // target (expiry = this turn). The cost change lives on the drawn card entity only, stacks nothing
                // on other cards, and expires at the end of the turn even if the spell is still in hand.
                card.Power = new Power { Enchant = new Enchant(Effects.SetCost(0)) { IsOneTurnEffect = true } };
            });

            // [WORK_002] 忙碌机器人 (Busy-Bot) — 2-mana 3/2 Paladin Common Mech minion, Island Vacation (1905):
            // "Battlecry: Give your 1-Attack minions +1/+1."
            Add(BusyBotDbf, BusyBotId, card =>
            {
                Require(card.AssetId == BusyBotDbf && card.Id == BusyBotId && card.Name == "Busy-Bot"
                    && card.Type == CardType.MINION && card.Cost == 2 && card.Class == CardClass.PALADIN
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1905 && card.Collectible
                    && card.ATK == 3 && card.Health == 2 && card.IsRace(Race.MECHANICAL) && card.Races.Count == 1
                    && card[GameTag.BATTLECRY] == 1 && card[GameTag.TRIGGER_VISUAL] == 0
                    && card[GameTag.TAUNT] == 0 && card[GameTag.DIVINE_SHIELD] == 0
                    && card[GameTag.SPELL_SCHOOL] == 0 && card[GameTag.MULTIPLE_CLASSES] == 0
                    && card[(GameTag)1824] == 1
                    && card.Text == "<b>Battlecry:</b> Give your\n1-Attack minions +1/+1.",
                    BusyBotId, "minion data");
                // EntityType.MINIONS is the shared friendly interactable board snapshot (BoardZone.Interactable).
                // SelfCondition.IsTagValue(GameTag.ATK, 1) reads live Character.AttackDamage (auras and earlier
                // buffs/debuffs included) and FilterStackTask filters the whole snapshot before AddEnchantmentTask
                // applies the official +1/+1 enchantment, so each 1-Attack minion is selected and buffed once and
                // the resulting 2-Attack minions are not picked up again. Busy-Bot is among "your minions", so it is
                // buffed too when its Attack is exactly 1 at resolution. No Spell Damage and no targeting.
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new IncludeTask(EntityType.MINIONS),
                        new FilterStackTask(SelfCondition.IsTagValue(GameTag.ATK, 1)),
                        new AddEnchantmentTask(BusyBusyBusyId, EntityType.STACK))
                };
            });

            // [WORK_002e] 忙啊忙 (Busy Busy Busy) — official +1/+1 enchantment (DBF 110752), with the printed
            // enchantment birth/idle visuals (330/331).
            Add(BusyBusyBusyDbf, BusyBusyBusyId, card =>
            {
                Require(card.AssetId == BusyBusyBusyDbf && card.Id == BusyBusyBusyId
                    && card.Name == "Busy Busy Busy" && card.Type == CardType.ENCHANTMENT
                    && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.INVALID
                    && (int)card.Set == 1905 && !card.Collectible && card.Races.Count == 0
                    && card[GameTag.ENCHANTMENT_BIRTH_VISUAL] == 1 && card[GameTag.ENCHANTMENT_IDLE_VISUAL] == 1
                    && card.Text == "+1/+1.",
                    BusyBusyBusyId, "enchantment data");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) };
            });

            // [TSC_928] 安保自动机 (Security Automaton) — 2-mana 1/3 Neutral Common Mech minion,
            // The Sunken City (1658): "After you summon a Mech, gain +1/+1."
            Add(SecurityAutomatonDbf, SecurityAutomatonId, card =>
            {
                Require(card.AssetId == SecurityAutomatonDbf && card.Id == SecurityAutomatonId
                    && card.Name == "Security Automaton"
                    && card.Type == CardType.MINION && card.Cost == 2 && card.Class == CardClass.NEUTRAL
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1658 && card.Collectible
                    && card.ATK == 1 && card.Health == 3 && card.IsRace(Race.MECHANICAL) && card.Races.Count == 1
                    && card[GameTag.TRIGGER_VISUAL] == 1 && card[GameTag.BATTLECRY] == 0
                    && card[GameTag.TAUNT] == 0 && card[GameTag.DIVINE_SHIELD] == 0 && card[GameTag.RUSH] == 0
                    && card[GameTag.SPELL_SCHOOL] == 0 && card[GameTag.MULTIPLE_CLASSES] == 0
                    && card.Text == "After you summon a Mech, gain +1/+1.",
                    SecurityAutomatonId, "minion data");
                // TriggerType.AFTER_SUMMON fires for every friendly minion that enters play through any summon path:
                // played from hand, Battlecry, Deathrattle, spell or hero effect. MINIONS_EXCEPT_SELF is the engine's
                // established "after you summon" shape (OG_113 Darkshire Councilman, TOY_518): the summon trigger is
                // not live for the owner's own entry, and Trigger.Validate also rejects AFTER_SUMMON for the owner
                // itself, so playing or summoning a Security Automaton never buffs that same body. Every other
                // friendly Mech already on board triggers each Automaton independently; the Condition checks the
                // summoned entity's printed Mechanical race (magnetising is a play, not a summon, so it never fires).
                // The Task enriches the Automaton itself (EntityType.SOURCE) with official TSC_928e +1/+1.
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_SUMMON)
                    {
                        TriggerSource = TriggerSource.MINIONS_EXCEPT_SELF,
                        Condition = new SelfCondition(p => p is Minion minion && minion.IsRace(Race.MECHANICAL)),
                        SingleTask = new AddEnchantmentTask(OverclockedId, EntityType.SOURCE)
                    }
                };
            });

            // [TSC_928e] 上紧发条 (Overclocked) — official +1/+1 enchantment (DBF 72887). The official facts row
            // pins class 5 (Paladin) even though Security Automaton itself is Neutral; assert the row as printed.
            Add(OverclockedDbf, OverclockedId, card =>
            {
                Require(card.AssetId == OverclockedDbf && card.Id == OverclockedId
                    && card.Name == "Overclocked" && card.Type == CardType.ENCHANTMENT
                    && card.Class == CardClass.PALADIN && card.Rarity == Rarity.INVALID
                    && (int)card.Set == 1658 && !card.Collectible && card.Races.Count == 0
                    && card[GameTag.TAG_ONE_TURN_EFFECT] == 0 && card[GameTag.BATTLECRY] == 0
                    && card[GameTag.TRIGGER_VISUAL] == 0 && card.Text == "+1/+1.",
                    OverclockedId, "enchantment data");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) };
            });

            // [TSC_079] 雷达探测 (Radar Detector) — 2-mana Paladin Epic spell, The Sunken City (1658):
            // "Scan the bottom 5 cards of your deck. Draw any Mechs found this way, then shuffle your deck."
            Add(RadarDetectorDbf, RadarDetectorId, card =>
            {
                Require(card.AssetId == RadarDetectorDbf && card.Id == RadarDetectorId
                    && card.Name == "Radar Detector"
                    && card.Type == CardType.SPELL && card.Cost == 2 && card.Class == CardClass.PALADIN
                    && card.Rarity == Rarity.EPIC && (int)card.Set == 1658 && card.Collectible
                    && card.ATK == 0 && card.Health == 0 && card.Races.Count == 0 && !card.ChooseOne
                    && card[GameTag.SPELL_SCHOOL] == 0 && card[GameTag.MULTIPLE_CLASSES] == 0
                    && card[GameTag.BATTLECRY] == 0 && card[GameTag.TRIGGER_VISUAL] == 0
                    && card.Text == "[x]Scan the bottom 5 cards\nof your deck. Draw any\nMechs found this way,\nthen shuffle your deck.",
                    RadarDetectorId, "spell data");
                card.Power = new Power { PowerTask = new CustomTask(ScanBottomFive) };
            });

            // [ETC_106] 频率振荡机 (Frequency Oscillator) — 1-mana 2/1 Neutral Common Mech minion,
            // Battle of the Bands (1809): "Battlecry: The next Mech you play costs (1) less."
            Add(FrequencyOscillatorDbf, FrequencyOscillatorId, card =>
            {
                Require(card.AssetId == FrequencyOscillatorDbf && card.Id == FrequencyOscillatorId
                    && card.Name == "Frequency Oscillator"
                    && card.Type == CardType.MINION && card.Cost == 1 && card.Class == CardClass.NEUTRAL
                    && card.Rarity == Rarity.COMMON && (int)card.Set == 1809 && card.Collectible
                    && card.ATK == 2 && card.Health == 1 && card.IsRace(Race.MECHANICAL) && card.Races.Count == 1
                    && card[GameTag.BATTLECRY] == 1 && card[GameTag.TRIGGER_VISUAL] == 0
                    && card[GameTag.TAUNT] == 0 && card[GameTag.DIVINE_SHIELD] == 0
                    && card[GameTag.SPELL_SCHOOL] == 0 && card[GameTag.MULTIPLE_CLASSES] == 0
                    && card.Text == "<b>Battlecry:</b> The next Mech you play costs (1) less.",
                    FrequencyOscillatorId, "minion data");
                // One official ETC_106e controller attachment anchors one controller-scoped one-use CostRules rule
                // filtered by Race.MECHANICAL. There is deliberately no expiryTurn: the wording has no "this turn",
                // so the rule waits across turns for the next Mech. CostRules.Matches applies it only to cards in
                // the controller's hand whose current card race is Mechanical; non-Mech plays, Hero Powers, attacks,
                // trading, summons and deck cards never match and do not consume it. CommitPayment consumes every
                // matching rule when the next Mech is played from hand, even a 0-Cost Mech, and RetireActors removes
                // the ETC_106e actor. Each Battlecry adds its own rule, so multiple copies stack their (1) reductions.
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        Enchantment actor = Enchantment.GetInstance(c, (IPlayable)s, c, Cards.FromId(OscillatingId));
                        CostRules.AddNextCardRule(c, race: Race.MECHANICAL, enchantmentId: actor.Id, reduction: 1);
                    })
                };
            });

            // [ETC_106e] 振荡 (Oscillating) — official controller attachment for the next-Mech discount (DBF 95141).
            // No printed TAG_ONE_TURN_EFFECT: the attachment and its cost rule wait for the next Mech across turns
            // until the rule is consumed at payment.
            Add(OscillatingDbf, OscillatingId, card =>
            {
                Require(card.AssetId == OscillatingDbf && card.Id == OscillatingId
                    && card.Name == "Oscillating" && card.Type == CardType.ENCHANTMENT
                    && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.INVALID
                    && (int)card.Set == 1809 && !card.Collectible && card.Races.Count == 0
                    && card[GameTag.TAG_ONE_TURN_EFFECT] == 0 && card[GameTag.BATTLECRY] == 0
                    && card[GameTag.TRIGGER_VISUAL] == 0 && card.Text == "Your next Mech costs (1) less. ",
                    OscillatingId, "enchantment data");
                // The actor only anchors the one-use cost rule; the discount is consumed at payment time.
                card.Power = new Power();
            });
        }

        private static void Require(bool condition, string id, string what)
        {
            if (!condition) throw new InvalidOperationException("Unexpected printed " + what + ": " + id);
        }

        // Runs after DrawStackTask(1): stack.Playables[0] is the tutored spell. Only a card that actually reached
        // the hand gets AV_343e: an overdraw (full hand) was burned to the graveyard, and a spell whose draw effect
        // moved it elsewhere is not in hand either, so neither keeps or gains a cost change. The official enchantment
        // is attached to the drawn card entity only (creator = the Battlecry minion); its printed TAG_ONE_TURN_EFFECT
        // gives the COST SET (0) overlay expiry = this turn and schedules actor removal in Game.MainCleanUp.
        private static void GrantStoneFortitude(Game game, Controller controller, IEntity source, IPlayable target,
            TaskStack stack)
        {
            IPlayable drawn = stack?.Playables?.FirstOrDefault();
            if (drawn == null || drawn.Zone != controller.HandZone) return;
            Generic.AddEnchantmentBlock(game, Cards.FromId(StoneFortitudeId), (IPlayable)source, drawn);
        }

        // Radar Detector: DeckZone index 0 is the bottom of the deck (NextDrawIndex is Count - 1, the top), so
        // Take(5) returns exactly the bottom five cards, bottom-most first (the order DredgeRules offers the bottom
        // three). The window is snapshotted before drawing, so cards above the original bottom five are never
        // considered even after a Mech leaves. Mech minions found in the window are drawn from the top of the scan
        // window downwards (closest to the deck's draw end first); each draw goes through Generic.Draw so a full
        // hand burns the card and normal draw triggers fire. Then the remaining deck is shuffled in place with the
        // game RNG even when no Mech was found; an empty or one-card deck consumes no random numbers.
        private static void ScanBottomFive(Game game, Controller controller, IEntity source, IPlayable target,
            TaskStack stack)
        {
            IPlayable[] scanned = controller.DeckZone.Take(5).ToArray();
            for (int i = scanned.Length - 1; i >= 0; i--)
            {
                IPlayable card = scanned[i];
                if (card.Zone != controller.DeckZone) continue;
                if (card.Card.Type != CardType.MINION || !card.Card.IsRace(Race.MECHANICAL)) continue;
                Generic.Draw(controller, card);
            }
            controller.DeckZone.Shuffle();
        }
    }
}
