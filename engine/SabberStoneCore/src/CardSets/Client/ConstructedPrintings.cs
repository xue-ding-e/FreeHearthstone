using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client
{
    /// <summary>Definition differences for new constructed games. Classic, historical
    /// replays and adventures continue to resolve their own frozen definitions.</summary>
    public static partial class ConstructedPrintings
    {
        public const int Build = 258741;
        public const int FrozenFactsBuild = 254477;
        internal const GameTag MatchBuild = (GameTag)45002;
        private static readonly Dictionary<string, Card> Versions = new Dictionary<string, Card>(StringComparer.Ordinal);
        internal static IEnumerable<Card> Definitions => Versions.Values;
        private static readonly ConditionalWeakTable<OfflinePoolPolicy.Member, OfflinePoolPolicy.Member> CurrentMembers = new();
        private static readonly ConditionalWeakTable<OfflinePoolPolicy.Member, OfflinePoolPolicy.Member> ArchivedMembers = new();

        internal static Card Resolve(Card card, int build) => build switch
        {
            Build => Current(card),
            FrozenFactsBuild when card != null => WildBattlecryUpdates.ForReplay(card),
            _ => card
        };

        // Reuse the same immutable membership and apply the selected printing
        // before filtering by cost, type, stats or tribe.
        internal static OfflinePoolPolicy.Member Member(OfflinePoolPolicy.Member row, int build)
        {
            if (build == 0) return row;
            var cache = build == Build ? CurrentMembers : ArchivedMembers;
            return cache.GetValue(row, original =>
            {
                var card = Cards.FromId(original.CardId);
                var definition = Resolve(card, build);
                return ReferenceEquals(card, definition) ? original : new OfflinePoolPolicy.Member(definition, original.Scope);
            });
        }

        public static Card Current(Card card)
        {
            if (card != null && Versions.TryGetValue(card.Id, out var current) &&
                ReferenceEquals(card, Cards.FromId(card.Id))) return current;
            return card;
        }

        internal static bool IsCurrentDefinition(Card card) =>
            Versions.TryGetValue(card.Id, out var current) && ReferenceEquals(card, current);

        private static Card Read(string pair)
        {
            var fields = pair.Split(':');
            if (fields.Length != 2 || !Cards.TryFromId(fields[0], out var card) ||
                !int.TryParse(fields[1], NumberStyles.None, CultureInfo.InvariantCulture, out var id) ||
                card.AssetId != id || !card.Implemented)
                throw new InvalidDataException("Invalid constructed printing " + pair);
            return card;
        }

        private static void Edit(int dbf, string id, Action<Card> change)
        {
            if (!Versions.TryGetValue(id, out var card))
            {
                card = Cards.FromId(id).Clone();
                card.Power = card.Power?.CopyDefinition() ?? new Power();
                Versions.Add(id, card);
            }
            if (card.AssetId != dbf) throw new InvalidDataException("Constructed effect mismatch " + id);
            change(card);
        }

        private static void Delta(Card card, string field)
        {
            var pair = field.Split('=');
            int Number() => int.Parse(pair[1], NumberStyles.None, CultureInfo.InvariantCulture);
            switch (pair[0])
            {
                case "cost": card.SetPrintedCost(Number()); break;
                case "body":
                    var stats = pair[1].Split('/');
                    card.SetPrintedStats(int.Parse(stats[0], CultureInfo.InvariantCulture),
                        int.Parse(stats[1], CultureInfo.InvariantCulture));
                    break;
                case "races":
                    var races = pair[1].Split(',').Select(Enum.Parse<Race>).ToArray();
                    card.SetPrintedRaces(races.First(), races.Skip(1).ToArray());
                    break;
                case "overload":
                    card.Overload = Number();
                    card.HasOverload = card.Overload > 0;
                    card.Tags[GameTag.OVERLOAD] = card.Overload;
                    break;
                case "charge": card.SetPrintedCharge(true); break;
                case "taunt": card.SetPrintedTaunt(); break;
                default: throw new InvalidDataException("Unknown printing change " + field);
            }
        }

        internal static void Bind()
        {
            using var input = new StreamReader(typeof(ConstructedPrintings).Assembly.GetManifestResourceStream(
                "SabberStoneCore.Resources.ConstructedPrintings.tsv") ?? throw new InvalidDataException("Missing printing updates."));
            if (input.ReadLine() != "constructed-printings-v1\t258741")
                throw new InvalidDataException("Wrong constructed printing version.");
            while (input.ReadLine() is string line)
            {
                if (line.StartsWith("#", StringComparison.Ordinal)) continue;
                var row = line.Split('\t');
                if (row.Length != 3) throw new InvalidDataException("Malformed printing.");
                var original = Read(row[0]);
                var body = row[1] == "-" ? original : Read(row[1]);
                if (original.Name != body.Name || original.Class != body.Class)
                    throw new InvalidDataException("Incompatible ability binding " + original.Id);
                var card = body.AsPrinting(original.Id, original.AssetId, original.Set);
                card.Power = body.Power?.CopyDefinition();
                // The physical identity belongs to the source, including any
                // original deck-copy rule, regardless of the shared script.
                foreach (var tag in new[] { (GameTag)1413, (GameTag)858, GameTag.RARITY })
                    if (original.Tags.TryGetValue(tag, out int value)) card.Tags[tag] = value;
                    else card.Tags.Remove(tag);
                if (row[2] != "-")
                    foreach (var field in row[2].Split(' ')) Delta(card, field);
                Versions.Add(card.Id, card);
            }
            LegacyEffects();
            EarlyEffects();
            MammothEffects();
            RavenEffects();
            ModernEffects();
            StandardEffects();
            foreach (var row in ConstructedIds.All.Where(row => row.Equivalent))
            {
                if (!Versions.TryGetValue(row.Target, out var body) && !row.PrintingRarity.HasValue) continue;
                body ??= row.TargetCard();
                var printing = body.AsPrinting(row.Id, row.Dbf, (CardSet)1810);
                if (row.PrintingRarity is Rarity rarity) printing.Tags[GameTag.RARITY] = (int)rarity;
                if (printing.MaxAllowedInDeck != body.MaxAllowedInDeck)
                    throw new InvalidDataException("Different copy limit on equivalent reprint " + row.Id);
                Versions.Add(row.Id, printing);
            }
        }

        static partial void LegacyEffects();
        static partial void EarlyEffects();
        static partial void MammothEffects();
        static partial void RavenEffects();
        static partial void ModernEffects();
        static partial void StandardEffects();
    }
}
