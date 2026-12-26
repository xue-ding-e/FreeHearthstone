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
    /// Mid-set batch from the 37.2 sample decks:
    /// 首席管理官奥丁 (TTN_811, Odyn, Prime Designate), 怒缚蛮兵 (SW_037, Irebound Brute),
    /// 时间咒符 (YOG_401, Sigil of Time) and 公诉人梅尔特拉尼克斯 (MAW_014, Prosecutor Mel'tranix).
    /// Registered by <see cref="WildModules"/> as Wild effect modules.
    /// </summary>
    internal static class WildWarriorMidBatch
    {
        internal const string OdynId = "TTN_811";
        internal const string OdynAuraId = "TTN_811e";
        internal const string OdynAttackId = "TTN_811e1";
        internal const string IreboundBruteId = "SW_037";
        internal const string SigilOfTimeId = "YOG_401";
        internal const string MeltranixId = "MAW_014";
        internal const string MeltranixAuraId = "MAW_014e2";

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            // [TTN_811] 首席管理官奥丁 (Odyn, Prime Designate) — 8-mana 8/8 Warrior Legendary minion, TITANS.
            // Battlecry: For the rest of the game, after your hero gains Armor, they gain that much Attack for that turn.
            register(97061, OdynId, ConfigureOdyn);
            register(100872, OdynAuraId, ConfigureOdynAura);
            register(103828, OdynAttackId, ConfigureOdynAttack);

            // [SW_037] 怒缚蛮兵 (Irebound Brute) — 7-mana 6/7 Demon Hunter Common Demon minion with Taunt, STORMWIND.
            // Costs (1) less for each card drawn this turn.
            register(64373, IreboundBruteId, ConfigureIreboundBrute);

            // [YOG_401] 时间咒符 (Sigil of Time) — 3-mana Demon Hunter Common Fel Sigil spell, TITANS.
            // At the start of your next turn, draw 3 additional cards.
            register(101660, SigilOfTimeId, ConfigureSigilOfTime);

            // [MAW_014] 公诉人梅尔特拉尼克斯 (Prosecutor Mel'tranix) — 4-mana 2/6 Demon Hunter Legendary Demon
            // minion, REVENDRETH. Battlecry: Your opponent can only play their left- and right-most cards on their next turn.
            register(79598, MeltranixId, ConfigureMeltranix);
            register(86230, MeltranixAuraId, ConfigureMeltranixAura);
        }

        // ---------------------------------------------------------------- TTN_811 首席管理官奥丁

        private static void ConfigureOdyn(Card card)
        {
            if (card.AssetId != 97061 || card.Id != OdynId || card.Name != "Odyn, Prime Designate"
                || card.Type != CardType.MINION || card.Class != CardClass.WARRIOR || card.Rarity != Rarity.LEGENDARY
                || card.Cost != 8 || card.ATK != 8 || card.Health != 8 || (int)card.Set != 1858
                || !card.Collectible || card[GameTag.ELITE] != 1 || card[GameTag.BATTLECRY] != 1
                || card.Races.Count != 0
                || card.Text != "[x]<b>Battlecry:</b> For the rest of the\ngame, after your hero gains\nArmor, they gain that much\nAttack for that turn.")
                throw new InvalidOperationException("Unexpected printed data for " + OdynId + " (DBF 97061).");
            Ready(card);
            card.Power = new Power
            {
                // 牢不可破 (TTN_811e) is a player-scoped enchantment on the controller: it survives 奥丁 leaving play or
                // being silenced, and is not tied to the hero entity (hero replacement keeps it).
                PowerTask = new CustomTask(InstallOdynAura)
            };
        }

        private static void ConfigureOdynAura(Card card)
        {
            if (card.AssetId != 100872 || card.Id != OdynAuraId || card.Name != "Impenetrable"
                || card.Type != CardType.ENCHANTMENT || card.Class != CardClass.WARRIOR || (int)card.Set != 1858
                || card.Collectible || card.Rarity != Rarity.INVALID || card.Races.Count != 0
                || card.Text != "" || card[GameTag.TAG_ONE_TURN_EFFECT] != 0)
                throw new InvalidOperationException("Unexpected printed data for " + OdynAuraId + " (DBF 100872).");
            Ready(card);
            card.Power = new Power
            {
                // "After your hero gains Armor": ARMOR events are raised by Character.GainArmor for the hero that gained
                // the Armor. FastExecution keeps CurrentEventData (the Armor amount) live for the task, as the
                // Spellstone armor listeners do; the 最好的进攻…… (TTN_811e1) one-turn Attack enchantment is applied
                // immediately, so the hero's Attack already includes the Armor gained before later reactions resolve.
                Trigger = new Trigger(TriggerType.ARMOR)
                {
                    TriggerSource = TriggerSource.HERO,
                    FastExecution = true,
                    Condition = new SelfCondition(p => p.Game.CurrentEventData?.EventNumber > 0),
                    SingleTask = new CustomTask(GrantOdynAttack)
                }
            };
        }

        private static void ConfigureOdynAttack(Card card)
        {
            if (card.AssetId != 103828 || card.Id != OdynAttackId || card.Name != "The Best Offense..."
                || card.Type != CardType.ENCHANTMENT || card.Class != CardClass.WARRIOR || (int)card.Set != 1858
                || card.Collectible || card.Rarity != Rarity.INVALID || card.Races.Count != 0
                || card.Text != "Increased Attack this turn."
                || card[GameTag.TAG_ONE_TURN_EFFECT] != 1 || card[GameTag.ENCHANTMENT_BIRTH_VISUAL] != 1)
                throw new InvalidOperationException("Unexpected printed data for " + OdynAttackId + " (DBF 103828).");
            Ready(card);
            card.Power = new Power
            {
                // The Armor gained is passed as TAG_SCRIPT_DATA_NUM_1; the Character-aware Attack effect adds that much
                // Attack to the hero and is reverted with the other one-turn effects at the end of the current turn.
                Enchant = new Enchant(Effects.Attack_N(0)) { UseScriptTag = true, IsOneTurnEffect = true }
            };
        }

        private static void InstallOdynAura(Game game, Controller controller, IEntity source, IPlayable target,
            TaskStack stack)
        {
            // Patch 28.2.0.190416: 奥丁's Battlecry effect no longer stacks when played multiple times (including a
            // repeated Battlecry such as Brann Bronzebeard): one 牢不可破 on the player is enough.
            if (controller.AppliedEnchantments?.Any(e => e.Card.Id == OdynAuraId) == true) return;
            Generic.AddEnchantmentBlock(game, Cards.FromId(OdynAuraId), (IPlayable)source, controller);
        }

        private static void GrantOdynAttack(Game game, Controller controller, IEntity source, IPlayable target,
            TaskStack stack)
        {
            int armor = game.CurrentEventData?.EventNumber ?? 0;
            if (armor <= 0) return;
            // The Armor event's source is the hero who gained the Armor; the trigger already limited it to our hero.
            Hero hero = (target as Hero ?? controller.Hero);
            if (hero == null || hero.Controller != controller) return;
            // Each Armor gain gets its own 最好的进攻…… (TTN_811e1) actor, exactly like separate "this turn" buffs.
            Generic.AddEnchantmentBlock(game, Cards.FromId(OdynAttackId), (IPlayable)source, hero, armor);
        }

        // ---------------------------------------------------------------- SW_037 怒缚蛮兵

        private static void ConfigureIreboundBrute(Card card)
        {
            if (card.AssetId != 64373 || card.Id != IreboundBruteId || card.Name != "Irebound Brute"
                || card.Type != CardType.MINION || card.Class != CardClass.DEMONHUNTER || card.Rarity != Rarity.COMMON
                || card.Cost != 7 || card.ATK != 6 || card.Health != 7 || (int)card.Set != 1578 || !card.Collectible
                || card.Text != "[x]<b>Taunt</b>\nCosts (1) less for each\ncard drawn this turn."
                || card[GameTag.TAUNT] != 1 || !card.Taunt || card[GameTag.BATTLECRY] != 0
                || card.Races.Count != 1 || !card.IsRace(Race.DEMON))
                throw new InvalidOperationException("Unexpected printed data for " + IreboundBruteId + " (DBF 64373).");
            Ready(card);
            // The draw ledger is the only source of "cards drawn this turn": an overdraw never enters the hand and
            // records no HandEnteredFact (Card draw: overdraw is not card draw), while opening hands/mulligans are dealt
            // before the current turn's TurnStartedFact and are excluded by the window in DrawsThisTurn. Enrolling as a
            // history consumer keeps the ledger in canonical state only for games that contain this card.
            card.ConsumesHistory = true;
            card.Power = new Power
            {
                Aura = new AdaptiveCostEffect(DrawsThisTurn)
            };
        }

        /// <summary>Cards actually drawn into <paramref name="source"/>'s controller's hand during the current turn.</summary>
        internal static int DrawsThisTurn(IPlayable source)
        {
            HistoryQuery query = source.Game.HistoryFacts.Query;
            int controllerId = source.Controller.Id;
            // The opening hands are dealt through Generic.Draw before the first turn starts, so their hand-entry facts
            // carry turn 1 and would fall into ThisTurn once the first TurnStartedFact is appended. Starting the window
            // at the current turn's TurnStartedFact excludes them (and anything else before the turn began).
            long turnStart = 0;
            foreach (TurnStartedFact started in query.Events<TurnStartedFact>(query.ThisTurn))
                if (started.Sequence > turnStart) turnStart = started.Sequence;
            return query.HandEntries(query.ThisTurn).Count(f =>
                f.Sequence > turnStart && f.ControllerId == controllerId
                && (f.EntryKind == HistoryHandEntryKind.Draw || f.EntryKind == HistoryHandEntryKind.TurnStartDraw));
        }

        /// <summary>
        /// 怒缚蛮兵's cost follows every successful draw immediately. AdaptiveCostEffect caches its last result until
        /// the next AuraUpdate; invalidating the hand copies here makes a plain read of Cost after a draw exact.
        /// </summary>
        internal static void OnCardDrawn(Controller controller)
        {
            if (controller?.HandZone == null) return;
            var hand = controller.HandZone;
            for (int i = 0; i < hand.Count; i++)
            {
                IPlayable card = hand[i];
                if (card.Card.Id == IreboundBruteId && card is Playable playable)
                    playable._costManager?.UpdateAdaptiveEffect();
            }
        }

        // ---------------------------------------------------------------- YOG_401 时间咒符

        private static void ConfigureSigilOfTime(Card card)
        {
            if (card.AssetId != 101660 || card.Id != SigilOfTimeId || card.Name != "Sigil of Time"
                || card.Type != CardType.SPELL || card.Class != CardClass.DEMONHUNTER || card.Rarity != Rarity.COMMON
                || card.Cost != 3 || (int)card.Set != 1858 || !card.Collectible
                || card[GameTag.SPELL_SCHOOL] != 7 || card[SigilRules.Sigil] != 1 || card.Races.Count != 0
                || card.Text != "At the start of your\nnext turn, draw 3 additional cards.")
                throw new InvalidOperationException("Unexpected printed data for " + SigilOfTimeId + " (DBF 101660).");
            Ready(card);
            // A Sigil waits in its controller's SECRET zone (SigilRules.Install) and fires at the start of its
            // controller's next turn: a one-shot TURN_START trigger, retired from the zone by SigilRules.FireThenRetire.
            // Start-of-turn effects resolve before the natural draw, so the controller draws these 3 cards and then the
            // normal turn draw; every copy carries its own trigger and schedules its own 3 draws.
            card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_START)
                {
                    RemoveAfterTriggered = true,
                    SingleTask = new DrawTask(3)
                }
            };
        }

        // ---------------------------------------------------------------- MAW_014 公诉人梅尔特拉尼克斯

        private static void ConfigureMeltranix(Card card)
        {
            if (card.AssetId != 79598 || card.Id != MeltranixId || card.Name != "Prosecutor Mel'tranix"
                || card.Type != CardType.MINION || card.Class != CardClass.DEMONHUNTER || card.Rarity != Rarity.LEGENDARY
                || card.Cost != 4 || card.ATK != 2 || card.Health != 6 || (int)card.Set != 1691 || !card.Collectible
                || card[GameTag.ELITE] != 1 || card[GameTag.BATTLECRY] != 1
                || card.Races.Count != 1 || !card.IsRace(Race.DEMON)
                || card.Text != "[x]<b>Battlecry:</b> Your opponent\ncan only play their left- \nand right-most cards on \ntheir next turn.")
                throw new InvalidOperationException("Unexpected printed data for " + MeltranixId + " (DBF 79598).");
            Ready(card);
            card.Power = new Power
            {
                // 真·无法使用 (MAW_014e2) is an aura on the opponent: while attached, PlayLockRules.BlocksPlay rejects every
                // hand card that is neither the left-most nor the right-most card. The aura expires at the end of the
                // opponent's next turn (PlayLockRules.Expiry): applied during our turn that is the upcoming opponent turn;
                // if it is ever applied while the opponent is already taking a turn, the following opponent turn is theirs.
                PowerTask = new CustomTask((game, controller, source, target, stack) =>
                {
                    Controller opponent = controller.Opponent;
                    PlayLockRules.EdgeLockHand(opponent, (IPlayable)source, MeltranixAuraId,
                        game.CurrentPlayer == opponent ? 2 : 1);
                })
            };
        }

        private static void ConfigureMeltranixAura(Card card)
        {
            if (card.AssetId != 86230 || card.Id != MeltranixAuraId || card.Name != "Literally Unplayable"
                || card.Type != CardType.ENCHANTMENT || card.Class != CardClass.DEMONHUNTER || (int)card.Set != 1691
                || card.Collectible || card.Rarity != Rarity.INVALID || card.Races.Count != 0
                || card.Text != "You can only play the left and right-most cards in your hand."
                || card[GameTag.AURA] != 1)
                throw new InvalidOperationException("Unexpected printed data for " + MeltranixAuraId + " (DBF 86230).");
            Ready(card);
            card.Power = new Power { Trigger = PlayLockRules.Expiry() };
        }

        private static void Ready(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
        }
    }
}
