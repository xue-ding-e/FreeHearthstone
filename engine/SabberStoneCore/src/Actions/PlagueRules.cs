using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// TITANS (set 1858) Plague package shared rules: the three Casts-When-Drawn Plagues (TTN_450t Blood Plague,
    /// TTN_450t2 Unholy Plague, TTN_450t3 Frost Plague), the "shuffle random Plagues into the opponent's deck" family
    /// (TTN_450 Distressed Kvaldir, TTN_454 Down with the Ship, TTN_736 Staff of the Primus, TTN_850 Helya),
    /// TTN_455 Tomb Traitor's plague removal and TTN_459 Chained Guardian's "Plague shuffled into the enemy deck
    /// this game" counter.
    ///
    /// Official 37.2.0.258741 zhCN names: 鲜血疫病 (TTN_450t), 邪恶疫病 (TTN_450t2), 冰霜疫病 (TTN_450t3),
    /// 困苦的克瓦迪尔 (TTN_450), 殉船 (TTN_454), 墓地叛徒 (TTN_455), 链缚守护者 (TTN_459), 兵主之杖 (TTN_736),
    /// 海拉 (TTN_850). English names/texts/DBFs come from facts/violet-hold-2026-09.json.
    ///
    /// Semantics (hearthstone.wiki.gg Plague cycle, Helya, Chained Guardian, Tomb Traitor):
    ///  * "Shuffle two random Plagues" picks each Plague independently from the three with replacement, so duplicates
    ///    are allowed; each Plague is an ordinary shuffled-in card (DeckZone.AddGenerated with shuffle: true), placed at
    ///    a random deck position and firing ShuffleIntoDeck triggers. A full deck rejects the shuffle and earns no credit.
    ///  * Every Plague shuffled into the opponent's deck by a controller's own effects this game adds one to that
    ///    controller's private counter, read by TTN_459 Chained Guardian's AdaptiveCostEffect (base 11 -> 0 at eleven).
    ///  * Helya's Battlecry shuffles one of each Plague and attaches the official playerbound enchantment TTN_850e1
    ///    ("Diseases are unending.") to the opponent. For the rest of the game (Helya need not stay in play), after the
    ///    opponent draws a Plague, a fresh copy is shuffled back into their deck; that copy is itself a Plague shuffled
    ///    into the enemy deck by Helya's controller, so it also credits that controller's TTN_459 counter. Replaying
    ///    Helya while the enchantment is active only shuffles the three Plagues again (the unending rule does not stack).
    ///  * TTN_450t3 Frost Plague's "Your next card costs (1) more (up to 10)" is a controller-scoped one-use surcharge
    ///    (CostRules.AddNextCardSurcharge, the same rule WW_403 Pocket Sand uses for its printed "next card costs (1)
    ///    more" actor). Pending surcharges on that controller are capped at a total of 10; the tax persists across turns
    ///    until the next card is played from hand and is never consumed by Hero Powers, attacks or trades.
    /// </summary>
    internal static class PlagueRules
    {
        internal const int Titans = 1858;

        internal const int BloodPlagueDbf = 101924;
        internal const string BloodPlagueId = WildCardIds.BloodPlagueId;
        internal const int UnholyPlagueDbf = 101927;
        internal const string UnholyPlagueId = WildCardIds.UnholyPlagueId;
        internal const int FrostPlagueDbf = 101928;
        internal const string FrostPlagueId = WildCardIds.FrostPlagueId;

        // Unholy Plague summons the existing Return of the Lich King token RLK_070t (2/2 Neutral Undead Peasant).
        internal const string UndeadPeasantId = WildCardIds.UndeadPeasantId;

        internal const string HelaId = WildCardIds.HelaId;
        internal const string HelaUnendingId = WildCardIds.HelaUnendingId;

        // Engine-private controller counter: Plagues shuffled into this controller's enemy's deck by this controller's
        // effects this game. It is bookkeeping for TTN_459's printed cost only (the observable result is the COST tag
        // of the in-hand Chained Guardian); HsSim.Canonical excludes it like the other private cost counters so stored
        // state fingerprints do not depend on private bookkeeping.
        internal const GameTag PlaguesShuffledIntoEnemyDeck = (GameTag)32455;

        // Frost Plague's "(up to 10)": at most ten pending points of surcharge on the taxed controller.
        internal const int MaxFrostFeverSurcharge = 10;

        private static readonly string[] PlagueIds = { BloodPlagueId, UnholyPlagueId, FrostPlagueId };

        internal static bool IsPlague(Card card) =>
            card != null && (card.IsSameCardAs(Cards.FromId(BloodPlagueId)) || card.IsSameCardAs(Cards.FromId(UnholyPlagueId))
                || card.IsSameCardAs(Cards.FromId(FrostPlagueId)));

        internal static bool IsPlague(IPlayable playable) => playable != null && IsPlague(playable.Card);

        internal static Card[] PlaguePool()
        {
            var pool = new Card[PlagueIds.Length];
            for (int i = 0; i < pool.Length; i++) pool[i] = Cards.FromId(PlagueIds[i]);
            return pool;
        }

        /// <summary>Plagues this controller's effects have shuffled into the enemy deck this game (TTN_459 cost).</summary>
        internal static int ShuffledIntoEnemyDeck(Controller controller) =>
            controller == null ? 0 : Math.Max(0, controller[PlaguesShuffledIntoEnemyDeck]);

        /// <summary>
        /// Shuffle a fresh copy of <paramref name="plague"/> into <paramref name="destination"/>'s deck at a random
        /// position. Only a successful shuffle earns <paramref name="shuffler"/> one point of TTN_459 credit when the
        /// destination is that shuffler's opponent's deck.
        /// </summary>
        internal static bool ShufflePlague(Game game, Controller shuffler, IPlayable creator, Card plague, Controller destination)
        {
            if (game == null || shuffler == null || destination == null || !IsPlague(plague)) return false;
            if (destination.DeckZone.IsFull) return false;
            creator = creator ?? shuffler.Hero;
            var shuffled = destination.DeckZone.AddGenerated(plague, creator, shuffle: true);
            if (shuffled == null) return false;
            if (destination == shuffler.Opponent)
                shuffler[PlaguesShuffledIntoEnemyDeck] = shuffler[PlaguesShuffledIntoEnemyDeck] + 1;
            return true;
        }

        /// <summary>Shuffle a random Plague into the shuffler's opponent's deck (TTN_736 Staff of the Primus trigger).</summary>
        internal static bool ShuffleRandomPlague(Game game, Controller shuffler, IPlayable creator)
        {
            if (game == null || shuffler == null || shuffler.Opponent.DeckZone.IsFull) return false;
            Card[] pool = PlaguePool();
            Card pick = pool.Length == 1 ? pool[0] : pool[game.Random.Next(pool.Length)];
            if (pool.Length > 1) game.OnRandomHappened(true);
            return ShufflePlague(game, shuffler, creator, pick, shuffler.Opponent);
        }

        /// <summary>
        /// "Shuffle two random Plagues into your opponent's deck" (TTN_450 Deathrattle, TTN_454 spell): two independent
        /// random picks from the three Plagues with replacement; a full deck can stop the second shuffle.
        /// </summary>
        internal static int ShuffleTwoRandomPlagues(Game game, Controller shuffler, IPlayable creator)
        {
            int shuffled = 0;
            for (int i = 0; i < 2; i++)
            {
                if (shuffler.Opponent.DeckZone.IsFull) break;
                if (ShuffleRandomPlague(game, shuffler, creator)) shuffled++;
            }
            return shuffled;
        }

        /// <summary>Helya's Battlecry: shuffle one of each of the three Plagues into the opponent's deck.</summary>
        internal static int ShuffleAllThreePlagues(Game game, Controller shuffler, IPlayable creator)
        {
            int shuffled = 0;
            foreach (var plague in PlaguePool())
                if (ShufflePlague(game, shuffler, creator, plague, shuffler.Opponent)) shuffled++;
            return shuffled;
        }

        /// <summary>
        /// Helya's "Plagues they draw this game are unending": mark the opponent with the official playerbound
        /// enchantment TTN_850e1 (idempotent). The enchantment's controller is the Helya player and its target is the
        /// opponent, so its TriggerSource.ENEMY DRAW trigger fires when the marked opponent draws a Plague.
        /// </summary>
        internal static bool MarkUnending(Game game, IPlayable source, Controller caster, Controller victim)
        {
            if (game == null || source == null || victim == null) return false;
            // Exact printed playerbound enchantment identity (TTN_850e1), not a loose card-id comparison.
            var unending = Cards.FromId(WildCardIds.HelaUnendingId);
            if (victim.AppliedEnchantments?.Exists(e => e.Card.IsSameCardAs(unending)) == true) return false;
            Generic.AddEnchantmentBlock(game, Cards.FromId(HelaUnendingId), source, victim);
            return true;
        }

        /// <summary>
        /// TTN_850e1 DRAW trigger body: when the marked opponent actually draws one of the Plague spells, a copy is
        /// immediately shuffled back into their deck. The copy is credited to the Helya player's TTN_459 counter.
        /// </summary>
        internal static bool UnendingOnDraw(Game game, Controller caster, IEntity source, IPlayable drawn)
        {
            if (game == null || caster == null || !(drawn is IPlayable card)) return false;
            if (card.Controller != caster.Opponent || card.Zone != caster.Opponent.HandZone || !IsPlague(card.Card))
                return false;
            return ShufflePlague(game, caster, source as IPlayable ?? card, card.Card, caster.Opponent);
        }

        /// <summary>
        /// TTN_455 Tomb Traitor: destroy one random Plague in the victim's deck (moved to the graveyard; nothing is
        /// drawn or cast). Returns false when the deck holds no Plague.
        /// </summary>
        internal static bool DestroyRandomPlague(Game game, Controller victim)
        {
            if (game == null || victim == null) return false;
            IPlayable[] plagues = victim.DeckZone.Where(p => IsPlague(p.Card)).ToArray();
            if (plagues.Length == 0) return false;
            IPlayable plague = plagues.Length == 1 ? plagues[0] : plagues[game.Random.Next(plagues.Length)];
            if (plagues.Length > 1) game.OnRandomHappened(true);
            if (plague.Zone != victim.DeckZone) return false;
            victim.DeckZone.Remove(plague);
            victim.GraveyardZone.Add(plague);
            return true;
        }

        /// <summary>
        /// TTN_450t3 Frost Plague: "Your next card costs (1) more (up to 10)." Adds one persistent one-use surcharge to
        /// the drawing player's next hand card while that player has fewer than ten pending surcharge points.
        /// </summary>
        internal static bool AddFrostFever(Controller payer)
        {
            if (payer == null) return false;
            int pending = 0;
            foreach (var rule in payer.Game.CostState.Rules)
                if (rule.ControllerId == payer.Id && rule.Surcharge > 0) pending += rule.Surcharge;
            if (pending >= MaxFrostFeverSurcharge) return false;
            CostRules.AddNextCardSurcharge(payer, 1);
            return true;
        }
    }
}
