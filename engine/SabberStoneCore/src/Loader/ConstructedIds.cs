using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

namespace SabberStoneCore.Loader
{
    // Deckstring identities and game rules have different lifetimes. A portrait identifies
    // a class and a presentation, never an actual hero card that can enter a player's hand.
    public static class ConstructedIds
    {
        public sealed class Entry
        {
            public int Dbf { get; }
            public string Id { get; }
            public int TargetDbf { get; }
            public string Target { get; }
            public bool Portrait { get; }
            public bool Equivalent { get; }
            public string Power { get; }
            internal Rarity? PrintingRarity { get; }
            internal Entry(string[] fields)
            {
                int Positive(string value) => int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture,
                    out var n) && n > 0 ? n : throw new InvalidDataException("Invalid constructed dbf.");
                Portrait = fields[0] == "hero";
                Equivalent = fields[0] == "print";
                Dbf = Positive(fields[1]);
                Id = fields[2];
                TargetDbf = Positive(fields[3]);
                Target = fields[4];
                Power = Portrait ? fields[5] : null;
                if (Equivalent && fields[5] != "-")
                {
                    if (!Enum.TryParse(fields[5], out Rarity rarity) ||
                        rarity is not (Rarity.FREE or Rarity.COMMON or Rarity.RARE or Rarity.EPIC) ||
                        fields[5] != rarity.ToString()) throw new InvalidDataException("Invalid reprint rarity " + Id);
                    PrintingRarity = rarity;
                }
                if ((!Portrait && !Equivalent && fields[0] != "different") || Id == "" || Target == "" ||
                    (Portrait && (!Id.StartsWith(Target, StringComparison.Ordinal) || Target.Length != 7 ||
                        !Target.StartsWith("HERO_", StringComparison.Ordinal) || Power == "-" || Power == "")) ||
                    (!Portrait && !Id.StartsWith("CORE_", StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidDataException("Invalid constructed identity: " + Id);
            }

            // Always cross-check the ID as well as the integer. An old/alternate engine must
            // never resolve a row by name, prefix, a numeric collision or a changed printing.
            public Card TargetCard()
            {
                var target = Cards.FromAssetId(TargetDbf);
                return target?.Id == Target ? target : null;
            }
        }

        private static readonly Dictionary<int,Entry> ByDbf = new Dictionary<int,Entry>();
        private static readonly Dictionary<string,Entry> ById = new Dictionary<string,Entry>(StringComparer.Ordinal);
        static ConstructedIds()
        {
            using (var stream = typeof(ConstructedIds).Assembly.GetManifestResourceStream("SabberStoneCore.Resources.ConstructedIds.tsv")
                ?? throw new InvalidDataException("Missing constructed identity table."))
            using (var input = new StreamReader(stream))
            {
                if (input.ReadLine() != "constructed-ids-v1\t258741")
                    throw new InvalidDataException("Wrong constructed identity version.");
                while (input.ReadLine() is string line)
                {
                    var parts = line.Split('\t');
                    if (parts.Length != 6) throw new InvalidDataException("Malformed constructed identity.");
                    var entry = new Entry(parts);
                    ByDbf.Add(entry.Dbf, entry);
                    ById.Add(entry.Id, entry);
                }
            }
            if (ByDbf.Values.Count(e => e.Portrait) != 799 || ByDbf.Count != 1416)
                throw new InvalidDataException("Incomplete constructed identity table.");
        }
        public static IEnumerable<Entry> All => ByDbf.Values;
        public static Entry Lookup(int dbf) => ByDbf.TryGetValue(dbf, out var row) ? row : null;
        public static Entry Lookup(string id) => id != null && ById.TryGetValue(id, out var row) ? row : null;

        // Definition-keyed callbacks follow only the verified 258741 print pairs.
        // Identity also groups cards with different effects. Never use this lookup
        // for a physical entity, its history, or a saved definition.
        internal static int EffectDbf(int dbf) => Lookup(dbf) is { Equivalent: true } row ? row.TargetDbf : dbf;
        internal static string EffectId(string id) => Lookup(id) is { Equivalent: true } row ? row.Target : id;

        public static Card Hero(int dbf)
        {
            var row = Lookup(dbf);
            if (row == null || !row.Portrait) return null;
            var known = Cards.FromAssetId(dbf);
            if (known != null && (known.Id != row.Id || known.Type != CardType.HERO)) return null;
            var hero = row.TargetCard();
            return hero != null && hero.Type == CardType.HERO && (known == null || hero.Class == known.Class)
                && Cards.HeroCard(hero.Class)?.Id == row.Target ? hero : null;
        }
        // The rule body is useful for eligibility and diagnostics. For a Wild
        // deck, use DeckPrinting so its original ID also survives an export.
        public static Card DeckCard(int dbf)
        {
            var row = Lookup(dbf);
            if (row == null) return Cards.FromAssetId(dbf);
            if (!row.Equivalent) return null;
            var direct = Cards.FromAssetId(dbf);
            if (direct == null || direct.Id != row.Id) return null;
            var other = row.TargetCard();
            return WildCatalog.IsPrinting(other) && direct.IsSameCardAs(other) ? other : null;
        }

        public static Card DeckPrinting(int dbf)
        {
            if (DeckCard(dbf) == null) return null;
            return Cards.FromAssetId(dbf);
        }
    }
}
