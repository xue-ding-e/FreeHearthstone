using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client
{
    /// <summary>Frozen 258741 deck recipes. Expansion happens once per seat,
    /// before the server creates heroes, entities or opening commitments.</summary>
    public static class SingleCardDecks
    {
        internal const string Wonderful = "BOT_914", Evil = "DAL_800", Experimental = "TOY_700";
        internal sealed class Recipe
        {
            internal CardClass Class;
            internal string Season;
            internal Card Marker;
            internal Card[] Main;
            internal Dictionary<string, string[]> Sideboards;
        }

        private static readonly Dictionary<string, Recipe[]> Recipes = new Dictionary<string, Recipe[]>(StringComparer.Ordinal);
        internal static IReadOnlyList<Recipe> Options(string id) => Recipes.TryGetValue(id, out var rows)
            ? rows : Array.Empty<Recipe>();

        private static Card ReadCard(string field)
        {
            var parts = field.Split(':');
            if (parts.Length != 2 || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int dbf) ||
                !Cards.TryFromId(parts[0], out var card) || card.AssetId != dbf || !ReferenceEquals(Cards.FromAssetId(dbf), card))
                throw new InvalidDataException("Unknown deck recipe ID or DBF: " + field);
            return card;
        }

        private static IEnumerable<Card> Copies(string field)
        {
            var pair = field.Split('*');
            int count = pair.Length == 1 ? 1 : int.Parse(pair[1], NumberStyles.None, CultureInfo.InvariantCulture);
            if (pair.Length > 2 || count < 1 || count > 40) throw new InvalidDataException("Invalid recipe multiplicity.");
            return Enumerable.Repeat(ReadCard(pair[0]), count);
        }

        // Called after effects, reprints and physical lookup indexes have all been bound.
        // Never shrink a recipe to work around a missing script or token.
        internal static void Bind()
        {
            using var input = new StreamReader(typeof(SingleCardDecks).Assembly.GetManifestResourceStream(
                "SabberStoneCore.Resources.SingleCardDecks.tsv") ?? throw new InvalidDataException("Missing single-card decks."));
            if (input.ReadLine() != "single-card-decks-v1\t258741") throw new InvalidDataException("Wrong recipe version.");
            var families = new Dictionary<string, List<Recipe>>();
            while (input.ReadLine() is string line)
            {
                if (line.StartsWith("#", StringComparison.Ordinal)) continue;
                var fields = line.Split('\t');
                if (fields.Length != 6) throw new InvalidDataException("Malformed single-card recipe.");
                var owner = ReadCard(fields[0]);
                if (owner[GameTag.DECK_RULE_MOD_DECK_SIZE] != 1 || owner.Rarity != Rarity.LEGENDARY)
                    throw new InvalidDataException("Invalid recipe source " + owner.Id);
                var recipe = new Recipe
                {
                    Season = fields[1], Class = (CardClass)Enum.Parse(typeof(CardClass), fields[2]),
                    Marker = fields[3] == "-" ? null : ReadCard(fields[3]),
                    Main = fields[4].Split(' ').SelectMany(Copies).ToArray()
                };
                if (fields[5] != "-")
                {
                    var board = fields[5].Split(' ').Select(ReadCard).ToArray();
                    recipe.Sideboards = new Dictionary<string, string[]>(StringComparer.Ordinal)
                    {
                        [board[0].Id] = board.Skip(1).Select(c => c.Id).ToArray()
                    };
                }
                if (recipe.Main.Any(c => c[GameTag.DECK_RULE_MOD_DECK_SIZE] == 1) ||
                    (owner.Id == Experimental) != (recipe.Marker != null) ||
                    (recipe.Marker != null && recipe.Marker.Class != recipe.Class))
                    throw new InvalidDataException("Invalid recipe membership " + owner.Id + "/" + recipe.Class);
                var ids = recipe.Main.Select(c => c.Id).ToArray();
                if (owner.Id != Experimental && (ids.Length != FabledRules.DeckSize(ids) ||
                    FabledRules.DeckErrors(ids).Any() || recipe.Main.Any(c => !CardClassRules.IsAllowedInDeck(c, recipe.Class)) ||
                    recipe.Main.GroupBy(c => c.Identity).Any(g => g.Count() > g.Min(c => c.MaxAllowedInDeck))))
                    throw new InvalidDataException("Illegal constructed recipe " + fields[1] + "/" + recipe.Class);
                DeckbuildingRules.Validate(ids, recipe.Sideboards, FormatType.FT_WILD, deckClass: recipe.Class);
                if (!families.TryGetValue(owner.Id, out var rows)) families.Add(owner.Id, rows = new List<Recipe>());
                if (rows.Any(r => r.Class == recipe.Class && r.Season == recipe.Season))
                    throw new InvalidDataException("Duplicate recipe for " + fields[1] + "/" + recipe.Class);
                rows.Add(recipe);
            }
            void Enable(string id, int dbf, int expected)
            {
                var card = Cards.FromId(id);
                if (card.AssetId != dbf || !families.TryGetValue(id, out var rows) || rows.Count != expected)
                    throw new InvalidDataException("Incomplete single-card deck family " + id);
                Recipes.Add(id, rows.ToArray());
                card.ExcludeFromLegacyRandomPools = true;
                card.Implemented = rows.All(row => row.Main.All(c => c.Implemented) &&
                    (row.Marker == null || row.Marker.Implemented && ExperimentalDecks.Ready(row)));
            }
            Enable(Wonderful, 50477, 22);
            Enable(Evil, 56047, 5);
            Enable(Experimental, 104819, 11);
        }

        // A restriction on any possible outcome rejects the submitted deck as a
        // whole. Do not reroll, alter its contents or publish the selected deck.
        public static string Restriction(string id, Func<string, IReadOnlyList<string>, string> check)
        {
            foreach (var row in Options(id))
            {
                string hero = Cards.HeroCard(row.Class).Id;
                var error = check(hero, row.Main.Select(c => c.Id).ToArray());
                if (error != null) return error;
                if (row.Marker != null && row.Class == CardClass.ROGUE &&
                    (error = check(hero, ExperimentalDecks.Treasures.Select(c => c.Id).ToArray())) != null)
                    return error;
                if (row.Sideboards != null)
                    foreach (var picks in row.Sideboards.Values)
                        if ((error = check(hero, picks)) != null) return error;
            }
            return null;
        }

        internal static GameConfig Resolve(GameConfig submitted, Util.DeepCloneableRandom rng)
        {
            if (submitted.FormatType != FormatType.FT_WILD || submitted.HasRunSetup || submitted.DraftedDecks ||
                submitted.StartAtDecision || submitted.Coop || submitted.FillDecks) return submitted;
            Recipe Select(List<Card> cards, IReadOnlyDictionary<string, string[]> sideboards)
            {
                if (cards == null || cards.Count != 1 || !Recipes.TryGetValue(cards[0].Id, out var rows)) return null;
                if (!cards[0].Implemented || sideboards?.Count > 0)
                    throw new InvalidOperationException("Invalid single-card deck.");
                return rows[rng.Next(rows.Length)];
            }
            var first = Select(submitted.Player1Deck, submitted.Player1Sideboards);
            var second = Select(submitted.Player2Deck, submitted.Player2Sideboards);
            if (first == null && second == null) return submitted;
            var config = submitted.Clone();
            if (first != null)
            {
                config.Player1HeroCard = Cards.HeroCard(first.Class);
                config.Player1HeroClass = first.Class;
                config.Player1HeroPower = null;
                config.Player1Deck = Materialize(first, rng);
                config.Player1Sideboards = first.Sideboards;
                if (first.Marker != null) config.Player1Loadout = new[] { first.Marker.Id };
            }
            if (second != null)
            {
                config.Player2HeroCard = Cards.HeroCard(second.Class);
                config.Player2HeroClass = second.Class;
                config.Player2HeroPower = null;
                config.Player2Deck = Materialize(second, rng);
                config.Player2Sideboards = second.Sideboards;
                if (second.Marker != null) config.Player2Loadout = new[] { second.Marker.Id };
            }
            else config.Player2Deck = submitted.Player2Deck?.ToList();
            return config;
        }

        private static List<Card> Materialize(Recipe recipe, Util.DeepCloneableRandom rng)
        {
            var deck = recipe.Main.ToList();
            if (recipe.Marker != null && recipe.Class == CardClass.ROGUE)
            {
                var candidates = ExperimentalDecks.Treasures.ToList();
                for (int i = 0; i < 8; i++)
                {
                    int index = rng.Next(candidates.Count);
                    deck.Add(candidates[index]);
                    candidates.RemoveAt(index);
                }
            }
            return deck;
        }
    }
}
