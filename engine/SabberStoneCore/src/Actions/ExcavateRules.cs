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
    /// Excavate (Showdown in the Badlands, patch 28.0.0.189017; the Delve into Deepholm mini-set added five more
    /// treasures in patch 28.4.0.192412). Official rule, hearthstone.wiki.gg/wiki/Excavate and the in-game keyword
    /// tooltip "Dig for increasingly rarer treasures. Resets after the highest Rarity.":
    ///
    ///   Excavate does NOT open a Discover. Each Excavate adds one RANDOM treasure to the controller's hand. The
    ///   first Excavate of a cycle yields a Common treasure, the second a Rare and the third an Epic. On the fourth,
    ///   Death Knights, Mages, Paladins, Rogues, Shamans, Warlocks and Warriors receive their class's unique
    ///   Legendary treasure; the other classes restart at Common right after the Epic. After the highest rarity the
    ///   cycle restarts at Common and repeats. Treasures cost 1/2/3/4 by rarity.
    ///
    /// The 37.2.0.258741 catalog marks every treasure with tag 2823 (=1) and carries 25 non-collectible treasure
    /// definitions for the pools below: six Common, six Rare, six Epic and seven class Legendary treasures. The
    /// mini-set update added DEEP_999t1 (Heartblossom, Common), DEEP_999t2 (Deepholm Geode, Rare), DEEP_999t3
    /// (World Pillar Fragment, Epic), DEEP_999t4 (The Azerite Dragon, Paladin) and DEEP_999t5 (The Azerite Murloc,
    /// Shaman) to the original WW_001t* pool.
    ///
    /// State: a cumulative per-controller count of Excavates this game, stored as an engine-private controller tag.
    /// The rarity tier is derived from the count modulo the class's cycle length (4 with a class Legendary, 3
    /// without), so the cumulative count also answers "If you've Excavated twice" (at least two Excavates this game)
    /// and The Azerite Scorpion's "for each time you've Excavated this game". The counter is real observable state:
    /// it is stored on the controller entity (copied by Game cloning and present in canonical state once non-zero;
    /// games that never Excavate keep zero and therefore unchanged canonical bytes). It is never published to the
    /// client or to tag-change history (<see cref="IsInternalTag"/>).
    /// </summary>
    public static class ExcavateRules
    {
        /// <summary>Official GameTag EXCAVATE (3114). Cards that Excavate (and a few related printings) carry it.</summary>
        public const int ExcavateTagId = 3114;

        /// <summary>Official GameTag carried by every Excavation Treasure definition (2823 = 1).</summary>
        public const int TreasureTagId = 2823;

        public const int CommonTier = 0;
        public const int RareTier = 1;
        public const int EpicTier = 2;
        public const int LegendaryTier = 3;

        /// <summary>Engine-private, persistent per-controller count of Excavates this game (see the class summary).</summary>
        public const GameTag ExcavatedThisGame = (GameTag)34870;

        /// <summary>Engine-private, persistent per-controller count of Pile of Bones deaths waiting for the next
        /// Excavate (WW_324e "after you Excavate, summon a Pile of Bones again"). Consumed by the next Excavate. </summary>
        public const GameTag PendingPileOfBones = (GameTag)34871;

        /// <summary>Engine-private tags excluded from native publication (plugin/NativeMatch and transport invariants).</summary>
        public static bool IsInternalTag(GameTag tag) => tag == ExcavatedThisGame || tag == PendingPileOfBones;

        /// <summary>Number of Pile of Bones deaths waiting to respawn at <paramref name="controller"/>'s next Excavate.</summary>
        public static int PendingPileOfBonesCount(Controller controller) => controller == null ? 0 : controller[PendingPileOfBones];

        // Treasure card-id tables live under CardSets/Client/ExcavatePools.cs; these forwards keep the shared rule
        // API while CoreCouplingSourceCheck keeps card-ID literals inside CardSets.
        internal static readonly string[] CommonPool = ExcavatePools.CommonPool;
        internal static readonly string[] RarePool = ExcavatePools.RarePool;
        internal static readonly string[] EpicPool = ExcavatePools.EpicPool;
        internal static readonly IReadOnlyDictionary<CardClass, string> LegendaryPool = ExcavatePools.LegendaryPool;

        /// <summary>Excavates completed by <paramref name="controller"/> this game (the cumulative counter).</summary>
        public static int Count(Controller controller) => controller == null ? 0 : controller[ExcavatedThisGame];

        /// <summary>"If you've Excavated twice": at least two Excavates this game. The rarity cycle resetting at the
        /// highest rarity does not erase the Excavates already performed this game.</summary>
        public static bool HasExcavatedTwice(Controller controller) => Count(controller) >= 2;

        /// <summary>Cycle length: 4 for the seven classes with a Legendary treasure, 3 for the others.</summary>
        public static int CycleLength(Controller controller) =>
            controller != null && LegendaryPool.ContainsKey(controller.HeroClass) ? 4 : 3;

        /// <summary>Rarity tier of the next Excavate for <paramref name="controller"/> (0 Common .. 3 Legendary).</summary>
        public static int NextTier(Controller controller) => Count(controller) % CycleLength(controller);

        /// <summary>Rarity granted by a tier (0 Common, 1 Rare, 2 Epic, 3 Legendary).</summary>
        public static Rarity RarityOfTier(int tier) => tier switch
        {
            CommonTier => Rarity.COMMON,
            RareTier => Rarity.RARE,
            EpicTier => Rarity.EPIC,
            LegendaryTier => Rarity.LEGENDARY,
            _ => throw new ArgumentOutOfRangeException(nameof(tier))
        };

        /// <summary>Treasure ids in the pool for <paramref name="tier"/> and <paramref name="controller"/>'s class.
        /// The Legendary pool is the class's single unique treasure (empty for classes without one).</summary>
        public static string[] PoolFor(Controller controller, int tier)
        {
            switch (tier)
            {
                case CommonTier: return (string[])CommonPool.Clone();
                case RareTier: return (string[])RarePool.Clone();
                case EpicTier: return (string[])EpicPool.Clone();
                case LegendaryTier:
                    return controller != null && LegendaryPool.TryGetValue(controller.HeroClass, out string id)
                        ? new[] { id } : Array.Empty<string>();
                default: throw new ArgumentOutOfRangeException(nameof(tier));
            }
        }

        /// <summary>
        /// Perform one Excavate for <paramref name="controller"/>: choose the treasure for the controller's current
        /// tier, advance the cumulative counter, add the treasure to hand (a full hand burns it, as for any generated
        /// card) and notify the Wild listeners hooked through <see cref="WildEffectHooks.Excavated"/>.
        /// <paramref name="costsZero"/> is Skeleton Crew's "Excavate a treasure. It costs (0)": the treasure enters
        /// hand with its persistent Cost set to 0. Returns the generated treasure entity (it may be in the graveyard
        /// when the hand was full). </summary>
        public static IPlayable Excavate(Game game, Controller controller, IEntity source, bool costsZero = false)
        {
            if (game == null) throw new ArgumentNullException(nameof(game));
            if (controller == null) throw new ArgumentNullException(nameof(controller));
            if (game.State != State.RUNNING || controller.Game != game) return null;

            int tier = NextTier(controller);
            string[] pool = PoolFor(controller, tier);
            if (pool.Length == 0) throw new InvalidOperationException("Excavate pool is empty for tier " + tier);
            string id;
            if (pool.Length == 1)
                id = pool[0];
            else
            {
                game.OnRandomHappened(true);
                id = pool[game.Random.Next(pool.Length)];
            }
            Card definition = Cards.FromId(id);
            if (definition == null) throw new InvalidOperationException("Excavate treasure definition is not loaded: " + id);

            controller[ExcavatedThisGame] = checked(Count(controller) + 1);

            var creator = source as IPlayable;
            EntityData data = creator != null
                ? new EntityData { [GameTag.CREATOR] = creator.Id, [GameTag.DISPLAYED_CREATOR] = creator.Id }
                : new EntityData();
            var treasure = Entity.FromCard(controller, definition, data);
            Generic.AddHandPhase.Invoke(controller, treasure);
            if (costsZero && treasure.Zone == controller.HandZone)
                treasure.Cost = 0;

            WildEffectHooks.Excavated?.Invoke(game, controller, source, tier, treasure);
            return treasure;
        }
    }
}
