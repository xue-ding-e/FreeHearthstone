using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// Private per-match state for the last SPACE (THE_GREAT_DARK_BEYOND) batch: GDB_234 Spore Empress Moldara's
    /// stored 5-Cost minions, GDB_133 Pocket Dimension's per-cast offer history and GDB_120 The Exodar's launched
    /// Starship reference. All state lives in native entity/controller tags in a dedicated block (39000-39499) so
    /// CloneExact / SaveSnapshot / LoadSnapshot keep it without new fields or discovered snapshot types; the block is
    /// filtered out of history snapshots (PowerHistoryBuilder.SnapshotTags) like the other private rules blocks.
    /// </summary>
    public static class SpaceFinalRules
    {
        internal const GameTag MoldaraCount = (GameTag)39000;    // Controller: number of stored Replicating Spore minions
        internal const int MoldaraBase = 39010;                  // Controller: (base + i) = asset id of stored minion i
        internal const int MoldaraMax = 60;

        internal const GameTag PocketCount = (GameTag)39001;     // Spell (GDB_133): number of offered spell identities seen
        internal const GameTag PocketStoppedTag = (GameTag)39002; // Spell (GDB_133): 1 once a repeated offer ended the loop
        internal const int PocketBase = 39100;                   // Spell: (base + i) = offered card identity i
        internal const int PocketMaxSeen = 180;

        internal const GameTag ProtocolShip = (GameTag)39003;    // Controller: launched Starship id while a Protocol is chosen

        public static bool IsInternalTag(GameTag tag) => (int)tag >= 39000 && (int)tag < 39500;

        /// <summary>Printed cards stored by Moldara's Replicating Spores in cast order (one new card per Spore cast).</summary>
        public static Card[] MoldaraStored(Controller owner)
        {
            if (owner == null) return Array.Empty<Card>();
            int count = Math.Max(0, Math.Min(MoldaraMax, owner[MoldaraCount]));
            var cards = new Card[count];
            for (int i = 0; i < count; i++)
                cards[i] = Cards.FromAssetId(owner[(GameTag)(MoldaraBase + i)]);
            return cards;
        }

        internal static void AddMoldaraStored(Controller owner, Card minion)
        {
            if (owner == null || minion == null) return;
            int count = Math.Max(0, Math.Min(MoldaraMax, owner[MoldaraCount]));
            if (count >= MoldaraMax) return;
            owner[(GameTag)(MoldaraBase + count)] = minion.AssetId;
            owner[MoldaraCount] = count + 1;
        }

        /// <summary>Card identities of every spell offered so far by one Pocket Dimension cast.</summary>
        public static int[] PocketSeen(IPlayable source)
        {
            if (source == null) return Array.Empty<int>();
            int count = Math.Max(0, Math.Min(PocketMaxSeen, source[PocketCount]));
            var ids = new int[count];
            for (int i = 0; i < count; i++) ids[i] = source[(GameTag)(PocketBase + i)];
            return ids;
        }

        public static bool PocketStopped(IPlayable source) => source != null && source[PocketStoppedTag] != 0;

        internal static void AddPocketSeen(IPlayable source, Card[] offers)
        {
            if (source == null || offers == null) return;
            int count = Math.Max(0, Math.Min(PocketMaxSeen, source[PocketCount]));
            foreach (Card offer in offers)
            {
                if (count >= PocketMaxSeen) break;
                source[(GameTag)(PocketBase + count)] = offer.Identity;
                count++;
            }
            source[PocketCount] = count;
        }

        internal static void StopPocket(IPlayable source)
        {
            if (source != null) source[PocketStoppedTag] = 1;
        }
    }
}
