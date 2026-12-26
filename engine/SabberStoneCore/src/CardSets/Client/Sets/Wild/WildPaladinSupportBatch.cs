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
    /// Paladin support batch from the libram-paladin and mech-paladin sample decks:
    /// 棱彩光束 (WW_336), 决战！ (WW_051, token 歹徒 WW_051t), 圣礼骑士 (BAR_873),
    /// 纳迦侍从 (TID_098) and 光鳐 (TID_077). Registered by <see cref="WildModules"/> as Wild effect modules.
    ///
    /// 棱彩光束 deals the printed 3 (plus Spell Damage) to the enemy hero and every interactable enemy minion,
    /// and costs (1) less for each enemy minion on the board. 决战！ summons three 3/3 歹徒 for each player
    /// (up to each board's free space) and gives only the caster's 歹徒 Rush. 圣礼骑士 draws a Holy spell from the
    /// actual deck through the shared Holy-spell predicate. 纳迦侍从 draws after its controller casts a spell whose
    /// resolved target is this minion. 光鳐 has Taunt and costs (1) less for each Paladin card its controller has
    /// played this game; the per-controller count rides the engine's committed-card-play hooks.
    /// </summary>
    internal static class WildPaladinSupportBatch
    {
        internal const string PrismaticBeamId = "WW_336";
        internal const string ShowdownId = "WW_051";
        internal const string OutlawId = "WW_051t";
        internal const string KnightOfAnointmentId = "BAR_873";
        internal const string MyrmidonId = "TID_098";
        internal const string LightrayId = "TID_077";

        // Engine-private controller counter for 光鳐 (TID_077). Controller tags above 1000 are never published to
        // PowerHistory; Controller._data is cloned and snapshotted, so the count survives SaveSnapshot/LoadSnapshot and
        // rewind. HsSim.Canonical excludes it like the GDB_142 counters: its only observable effect is the card's COST.
        internal const GameTag PaladinCardsPlayedThisGame = (GameTag)34840;

        // "Draw a Holy spell" uses VeteranWarmedic's shared printed-school predicate, including the legacy spell
        // identities whose engine definitions predate spell schools.
        private static readonly SelfCondition HolySpell = new SelfCondition(p => VeteranWarmedic.IsHoly(p));

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            // [WW_336] 棱彩光束 (Prismatic Beam) — 7-mana Paladin Common spell, Wild West (1892):
            // "Deal $3 damage to all enemies. Costs (1) less for each enemy minion."
            register(100121, PrismaticBeamId, ConfigurePrismaticBeam);

            // [WW_051] 决战！ (Showdown!) — 2-mana Paladin Epic spell, Wild West (1892):
            // "Both players summon three 3/3 Outlaws. Give yours Rush." Token 歹徒 is WW_051t.
            register(101109, ShowdownId, ConfigureShowdown);
            register(101431, OutlawId, ConfigureOutlaw);

            // [BAR_873] 圣礼骑士 (Knight of Anointment) — 1-mana 1/1 Paladin Common minion, The Barrens (1525):
            // "Battlecry: Draw a Holy spell."
            register(62924, KnightOfAnointmentId, ConfigureKnightOfAnointment);

            // [TID_098] 纳迦侍从 (Myrmidon) — 3-mana 3/4 Paladin Common Naga minion, The Sunken City (1658):
            // "After you cast a spell on this minion, draw a card."
            register(73427, MyrmidonId, ConfigureMyrmidon);

            // [TID_077] 光鳐 (Lightray) — 9-mana 5/5 Paladin Common Elemental/Beast minion, The Sunken City (1658):
            // "Taunt. Costs (1) less for each Paladin card you've played this game."
            register(76258, LightrayId, ConfigureLightray);
        }

        private static void Require(bool condition, string id, string what)
        {
            if (!condition)
                throw new InvalidOperationException("Unexpected printed " + what + ": " + id);
        }

        // ---------------------------------------------------------------- 棱彩光束 (WW_336)

        private static void ConfigurePrismaticBeam(Card card)
        {
            Require(card.AssetId == 100121 && card.Id == PrismaticBeamId && card.Name == "Prismatic Beam"
                && card.Type == CardType.SPELL && card.Cost == 7 && card.Class == CardClass.PALADIN
                && card.Rarity == Rarity.COMMON && (int)card.Set == 1892 && card.Collectible
                && card[GameTag.SPELL_SCHOOL] == 0 && card[GameTag.MULTIPLE_CLASSES] == 0
                && card.Text == "[x]Deal $3 damage to all \nenemies. Costs (1) less\nfor each enemy minion.",
                PrismaticBeamId, "spell data");
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power
            {
                // $3 scales with Spell Damage for the enemy hero and every enemy minion hit by this single AoE wave.
                // ENEMIES is the shared enemy set: the enemy hero plus every interactable enemy minion.
                PowerTask = new DamageTask(3, EntityType.ENEMIES, spellDmg: true),
                // Every enemy minion on the board discounts (1); CostManager floors the result at zero. CountInteractable
                // follows the shared board-visibility rule, so Dormant minions and untouchable permanents do not discount.
                Aura = new AdaptiveCostEffect(p => p.Controller.Opponent.BoardZone.CountInteractable())
            };
        }

        // ---------------------------------------------------------------- 决战！ (WW_051) + 歹徒 (WW_051t)

        private static void ConfigureShowdown(Card card)
        {
            Require(card.AssetId == 101109 && card.Id == ShowdownId && card.Name == "Showdown!"
                && card.Type == CardType.SPELL && card.Cost == 2 && card.Class == CardClass.PALADIN
                && card.Rarity == Rarity.EPIC && (int)card.Set == 1892 && card.Collectible
                && card[GameTag.SPELL_SCHOOL] == 0 && card[GameTag.MULTIPLE_CLASSES] == 0
                && card.Text == "Both players summon three 3/3 Outlaws.\nGive yours <b>Rush</b>.",
                ShowdownId, "spell data");
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new CustomTask(Showdown) };
        }

        private static void ConfigureOutlaw(Card card)
        {
            Require(card.AssetId == 101431 && card.Id == OutlawId && card.Name == "Outlaw"
                && card.Type == CardType.MINION && card.Cost == 3 && card.ATK == 3 && card.Health == 3
                && card.Class == CardClass.PALADIN && card.Rarity == Rarity.INVALID && (int)card.Set == 1892
                && !card.Collectible && card.Races.Count == 0 && !card.Taunt && !card.Rush
                && card[GameTag.BATTLECRY] == 0 && card[GameTag.TRIGGER_VISUAL] == 0
                && card[GameTag.SPELL_SCHOOL] == 0 && string.IsNullOrEmpty(card.Text),
                OutlawId, "token data");
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
        }

        private static void Showdown(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            Card outlaw = Cards.FromId(OutlawId);
            // The caster's three 歹徒 enter first and are granted Rush before entering play, so the shared board-entry
            // rules mark them able to attack minions this turn. A board without room summons only as many as fit.
            SummonOutlaws(game, controller, source, outlaw, rush: true);
            // The opponent's three 歹徒 are plain 3/3 minions; a full enemy board simply skips that side's summons.
            SummonOutlaws(game, controller.Opponent, source, outlaw, rush: false);
        }

        private static void SummonOutlaws(Game game, Controller owner, IEntity source, Card outlaw, bool rush)
        {
            for (int i = 0; i < 3 && !owner.BoardZone.IsFull; i++)
            {
                var token = (Minion)Entity.FromCard(owner, outlaw,
                    new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
                if (rush) token.IsRush = true;
                Generic.SummonBlock(game, token, -1, source);
            }
        }

        // ---------------------------------------------------------------- 圣礼骑士 (BAR_873)

        private static void ConfigureKnightOfAnointment(Card card)
        {
            Require(card.AssetId == 62924 && card.Id == KnightOfAnointmentId && card.Name == "Knight of Anointment"
                && card.Type == CardType.MINION && card.Cost == 1 && card.ATK == 1 && card.Health == 1
                && card.Class == CardClass.PALADIN && card.Rarity == Rarity.COMMON && (int)card.Set == 1525
                && card.Collectible && card.Races.Count == 0 && card[GameTag.BATTLECRY] == 1
                && card[GameTag.SPELL_SCHOOL] == 0 && card[GameTag.MULTIPLE_CLASSES] == 0
                && card.Text == "<b>Battlecry:</b> Draw a\nHoly spell.",
                KnightOfAnointmentId, "minion data");
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            // DrawFromDeck picks a random matching card from the actual deck; non-Holy cards stay in place and an
            // eligible-less or empty deck draws nothing (so no fatigue). Normal draw rules handle a full hand.
            card.Power = new Power { PowerTask = ComplexTask.DrawFromDeck(1, HolySpell) };
        }

        // ---------------------------------------------------------------- 纳迦侍从 (TID_098)

        private static void ConfigureMyrmidon(Card card)
        {
            Require(card.AssetId == 73427 && card.Id == MyrmidonId && card.Name == "Myrmidon"
                && card.Type == CardType.MINION && card.Cost == 3 && card.ATK == 3 && card.Health == 4
                && card.Class == CardClass.PALADIN && card.Rarity == Rarity.COMMON && (int)card.Set == 1658
                && card.Collectible && card.IsRace(Race.NAGA) && card.Races.Count == 1
                && card[GameTag.TRIGGER_VISUAL] == 1 && card[GameTag.BATTLECRY] == 0
                && card.Text == "After you cast a spell on this minion, draw a card.",
                MyrmidonId, "minion data");
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_CAST)
                {
                    // Shared "friendly spell cast on the owner" source: a friendly spell whose play target is this exact
                    // minion. Untargeted spells (AoE included) and spells on other minions never validate.
                    TriggerSource = TriggerSource.FRIENDLY_SPELL_CASTED_ON_THE_OWNER,
                    // A spell redirected by Spellbender resolved on the new target: CardTarget names that final target,
                    // while the original event target can still be this minion. A cast that stored no target id (0)
                    // relies on the shared event-target check above.
                    OwnerCondition = new SelfCondition(owner => owner.Game.CurrentEventData?.EventSource is Spell spell
                        && (spell.CardTarget == 0 || spell.CardTarget == owner.Id)),
                    // AFTER_CAST resolves after the spell body, death processing and target settlement; a 纳迦侍从 that
                    // died to or was removed by the spell lost this trigger and does not draw.
                    SingleTask = new DrawTask(1)
                }
            };
        }

        // ---------------------------------------------------------------- 光鳐 (TID_077)

        private static void ConfigureLightray(Card card)
        {
            Require(card.AssetId == 76258 && card.Id == LightrayId && card.Name == "Lightray"
                && card.Type == CardType.MINION && card.Cost == 9 && card.ATK == 5 && card.Health == 5
                && card.Class == CardClass.PALADIN && card.Rarity == Rarity.COMMON && (int)card.Set == 1658
                && card.Collectible && card.Taunt && card[GameTag.TAUNT] == 1 && card[GameTag.BATTLECRY] == 0
                && card.IsRace(Race.ELEMENTAL) && card.IsRace(Race.BEAST) && card.Races.Count == 2
                && card[GameTag.SPELL_SCHOOL] == 0 && card[GameTag.MULTIPLE_CLASSES] == 0
                && card.Text == "<b>Taunt</b>\nCosts (1) less for each Paladin card you've played this game.",
                LightrayId, "minion data");
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power
            {
                // Re-evaluated whenever the cost is read; CostManager clamps at zero. The handle counts Paladin cards
                // played by this controller from the whole game, so earlier turns and cards played before it was drawn
                // are included; the Taunt keyword itself comes from the printed card data.
                Aura = new AdaptiveCostEffect(p => PaladinCardsPlayed(p.Controller))
            };
        }

        // ---------------------------------------------------------------- 光鳐 (TID_077) counters

        /// <summary>
        /// A committed card play for <paramref name="controller"/> was counted by the engine's play hook. Count it
        /// for 光鳐 when it is a Paladin card: a Paladin-only card, a modern multi-class card whose class mask includes
        /// Paladin, or a historical tri-class card in the Grimy Goons group. Neutral cards and other classes never count.
        /// </summary>
        internal static void OnCardPlayed(Controller controller)
        {
            if (controller?.Game == null) return;
            Card played = PlayedCard(controller);
            if (played == null || !CardClassRules.IsClassCard(played, CardClass.PALADIN)) return;
            controller[PaladinCardsPlayedThisGame] = controller[PaladinCardsPlayedThisGame] + 1;
            RefreshLightrayCosts(controller.Game);
        }

        /// <summary>A committed play the rules treat as never played (a Counterspelled spell), mirroring GDB_142.</summary>
        internal static void OnCardPlayVoided(Controller controller)
        {
            if (controller?.Game == null) return;
            Card played = PlayedCard(controller);
            if (played == null || !CardClassRules.IsClassCard(played, CardClass.PALADIN)) return;
            int count = controller[PaladinCardsPlayedThisGame];
            if (count > 0) controller[PaladinCardsPlayedThisGame] = count - 1;
            RefreshLightrayCosts(controller.Game);
        }

        private static Card PlayedCard(Controller controller)
        {
            Game game = controller.Game;
            IPlayable source = game.CurrentEventData?.EventSource;
            if (source == null && game.IdEntityDic.TryGetValue(controller.LastCardPlayed, out IPlayable last))
                source = last;
            return source?.Card;
        }

        /// <summary>Paladin cards <paramref name="controller"/> has played this game (the 光鳐 discount).</summary>
        internal static int PaladinCardsPlayed(Controller controller) =>
            controller == null ? 0 : controller[PaladinCardsPlayedThisGame];

        /// <summary>
        /// Invalidates the cached adaptive cost of every 光鳐 in either hand. A read then re-evaluates the controller's
        /// counter immediately, without waiting for the next AuraUpdate (which still publishes the COST tag change).
        /// </summary>
        private static void RefreshLightrayCosts(Game game)
        {
            if (game == null) return;
            Invalidate(game.Player1);
            Invalidate(game.Player2);

            static void Invalidate(Controller owner)
            {
                if (owner?.HandZone == null) return;
                var hand = owner.HandZone;
                for (int i = 0; i < hand.Count; i++)
                {
                    IPlayable card = hand[i];
                    if (card.Card.Id == LightrayId && card is Playable playable)
                        playable._costManager?.UpdateAdaptiveEffect();
                }
            }
        }
    }
}
