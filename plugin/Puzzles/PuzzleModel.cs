using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

// FreeHearthstone community puzzle documents (fh.puzzle/1), read by the in-game puzzle mode. This file is pure: no
// client, Unity or engine types, so the same parser and shape checks run inside the plugin and in the no-client tests.
// The rules and goals mirror server/src/SoloStone.Server.Rules/Community/{PuzzleSpec,PuzzleRun}.cs. A document is data,
// never an expression, path or extension code.

internal sealed class PuzzleException : Exception
{
    internal readonly string Code;
    internal PuzzleException(string code) : base(code) { Code = code; }
    internal PuzzleException(string code, string detail) : base(code + ": " + detail) { Code = code; }
}

internal sealed class PuzzleSpec
{
    internal string Schema = "fh.puzzle/1";
    internal string Title = "";
    internal int Seed = 1;
    internal int First = 1;
    internal int Solver = 1;
    internal int Limit = 24;
    internal PuzzleGoal Goal = new PuzzleGoal();
    internal PuzzleSide One = new PuzzleSide();
    internal PuzzleSide Two = new PuzzleSide();
    internal PuzzleRoll[] Rolls = new PuzzleRoll[0];
    internal string[] Effects = new string[0];
    internal string Engine;

    // The native match always puts the human on engine Player 1. Reseat a puzzle whose solver is seat 2 so the solver
    // is Player 1 and "first" says whether that seat starts. The position is unchanged up to swapping the two sides.
    internal PuzzleSpec ForLocalSolver()
    {
        if (Solver == 1) return this;
        return new PuzzleSpec {
            Schema = Schema, Title = Title, Seed = Seed, First = First == Solver ? 1 : 2, Solver = 1, Limit = Limit,
            Goal = Goal, One = Two, Two = One, Rolls = Rolls, Effects = Effects, Engine = Engine,
        };
    }
}

internal sealed class PuzzleGoal
{
    internal string Type = "";
    internal int MinHealth = 1;
    internal int Turns = 1;
    internal int? EnemyHealthAtMost;
    internal int? FriendlyMinions;
    internal int? EnemyMinions;
    internal int? HandCount;
    internal bool IncludeArmor;
}

internal sealed class PuzzleSide
{
    internal string Hero = "";
    internal int Health = 30;
    internal int MaxHealth = 30;
    internal int Armor;
    internal int Mana = 10;
    internal int? MaxMana;
    internal string[] Hand = new string[0];
    internal string[] Deck = new string[0];
    internal PuzzleUnit[] Board = new PuzzleUnit[0];
    internal string Weapon;
    internal string[] Secrets = new string[0];
    internal PuzzleQuest Quest;
    internal bool Frozen;
}

internal sealed class PuzzleUnit
{
    internal string Card = "";
    internal int Damage;
    internal bool Ready = true;
    internal bool Frozen;
    internal bool? Taunt;
    internal bool? Shield;
}

internal sealed class PuzzleQuest
{
    internal string Card = "";
    internal int Progress;
}

internal sealed class PuzzleRoll
{
    internal int Bound;
    internal int Index;
}

// Strict JSON for puzzle documents: unknown fields, duplicate keys, non-integer numbers, trailing text and nesting
// beyond 16 levels are rejected. The client's MiniJSON is deliberately permissive and cannot enforce these.
internal static class PuzzleDocument
{
    internal const string Version = "fh.puzzle/1";
    internal const int MaxBytes = 32768;
    internal const int MaxDepth = 16;

    private static readonly string[] TopKeys = { "schema", "title", "seed", "first", "solver", "limit", "goal", "one", "two", "rolls", "effects", "engine" };
    private static readonly string[] GoalKeys = { "type", "min_health", "turns", "enemy_health_at_most", "friendly_minions", "enemy_minions", "hand_count", "include_armor" };
    private static readonly string[] SideKeys = { "hero", "health", "max_health", "armor", "mana", "max_mana", "hand", "deck", "board", "weapon", "secrets", "quest", "frozen" };
    private static readonly string[] UnitKeys = { "card", "damage", "ready", "frozen", "taunt", "shield" };
    private static readonly string[] QuestKeys = { "card", "progress" };
    private static readonly string[] RollKeys = { "bound", "index" };

    internal static PuzzleSpec Read(byte[] utf8)
    {
        if (utf8 == null) throw new PuzzleException("puzzle_size");
        if (utf8.Length > MaxBytes) throw new PuzzleException("puzzle_size");
        try { return Read(new UTF8Encoding(false, true).GetString(utf8).TrimStart('\uFEFF')); }
        catch (DecoderFallbackException) { throw new PuzzleException("invalid_puzzle_json"); }
    }

    internal static PuzzleSpec Read(Stream stream)
    {
        if (stream == null) throw new PuzzleException("puzzle_size");
        using (var memory = new MemoryStream()) {
            var buffer = new byte[4096];
            int read;
            while ((read = stream.Read(buffer, 0, buffer.Length)) > 0) {
                if (memory.Length + read > MaxBytes) throw new PuzzleException("puzzle_size");
                memory.Write(buffer, 0, read);
            }
            return Read(memory.ToArray());
        }
    }

    internal static PuzzleSpec Read(string text)
    {
        if (string.IsNullOrWhiteSpace(text) || Encoding.UTF8.GetByteCount(text) > MaxBytes) throw new PuzzleException("puzzle_size");
        object root;
        try { root = PuzzleJson.Parse(text); }
        catch (PuzzleJsonError) { throw new PuzzleException("invalid_puzzle_json"); }
        if (!(root is Dictionary<string, object> top)) throw new PuzzleException("invalid_puzzle_json");
        CheckKeys(top, TopKeys, "invalid_puzzle_header");
        var spec = new PuzzleSpec();
        spec.Schema = RequiredString(top, "schema", "invalid_puzzle_header");
        spec.Title = RequiredString(top, "title", "invalid_puzzle_header");
        spec.Seed = Int(top, "seed", 1);
        spec.First = Int(top, "first", 1);
        spec.Solver = Int(top, "solver", 1);
        spec.Limit = Int(top, "limit", 24);
        spec.Engine = NullableString(top, "engine");
        spec.Effects = StringArray(top, "effects");
        spec.Goal = ReadGoal(RequiredObject(top, "goal", "invalid_goal"));
        spec.One = ReadSide(RequiredObject(top, "one", "invalid_zones"));
        spec.Two = ReadSide(RequiredObject(top, "two", "invalid_zones"));
        spec.Rolls = ReadRolls(top);
        ValidateShape(spec);
        return spec;
    }

    private static PuzzleGoal ReadGoal(Dictionary<string, object> row)
    {
        CheckKeys(row, GoalKeys, "invalid_goal");
        var goal = new PuzzleGoal();
        goal.Type = RequiredString(row, "type", "unsupported_goal");
        goal.MinHealth = Int(row, "min_health", 1);
        goal.Turns = Int(row, "turns", 1);
        goal.EnemyHealthAtMost = NullableInt(row, "enemy_health_at_most");
        goal.FriendlyMinions = NullableInt(row, "friendly_minions");
        goal.EnemyMinions = NullableInt(row, "enemy_minions");
        goal.HandCount = NullableInt(row, "hand_count");
        goal.IncludeArmor = Bool(row, "include_armor", false);
        return goal;
    }

    private static PuzzleSide ReadSide(Dictionary<string, object> row)
    {
        CheckKeys(row, SideKeys, "invalid_zones");
        var side = new PuzzleSide();
        side.Hero = RequiredString(row, "hero", "invalid_resources");
        side.Health = Int(row, "health", 30);
        side.MaxHealth = Int(row, "max_health", 30);
        side.Armor = Int(row, "armor", 0);
        side.Mana = Int(row, "mana", 10);
        side.MaxMana = NullableInt(row, "max_mana");
        side.Hand = RequiredStringArray(row, "hand", "invalid_zones");
        side.Deck = RequiredStringArray(row, "deck", "invalid_zones");
        side.Secrets = RequiredStringArray(row, "secrets", "invalid_zones");
        side.Weapon = NullableString(row, "weapon");
        side.Frozen = Bool(row, "frozen", false);
        side.Board = ReadUnits(row);
        side.Quest = ReadQuest(row);
        return side;
    }

    private static PuzzleUnit[] ReadUnits(Dictionary<string, object> side)
    {
        var list = new List<PuzzleUnit>();
        if (!side.TryGetValue("board", out object raw) || raw == null) return list.ToArray();
        if (!(raw is List<object> array)) throw new PuzzleException("invalid_zones");
        foreach (object item in array) {
            if (!(item is Dictionary<string, object> row)) throw new PuzzleException("invalid_zones");
            CheckKeys(row, UnitKeys, "invalid_zones");
            var unit = new PuzzleUnit();
            unit.Card = RequiredString(row, "card", "invalid_zones");
            unit.Damage = Int(row, "damage", 0);
            unit.Ready = Bool(row, "ready", true);
            unit.Frozen = Bool(row, "frozen", false);
            unit.Taunt = NullableBool(row, "taunt");
            unit.Shield = NullableBool(row, "shield");
            list.Add(unit);
        }
        return list.ToArray();
    }

    private static PuzzleQuest ReadQuest(Dictionary<string, object> side)
    {
        if (!side.TryGetValue("quest", out object raw) || raw == null) return null;
        if (!(raw is Dictionary<string, object> row)) throw new PuzzleException("invalid_zones");
        CheckKeys(row, QuestKeys, "invalid_zones");
        return new PuzzleQuest { Card = RequiredString(row, "card", "invalid_zones"), Progress = Int(row, "progress", 0) };
    }

    private static PuzzleRoll[] ReadRolls(Dictionary<string, object> top)
    {
        var list = new List<PuzzleRoll>();
        if (!top.TryGetValue("rolls", out object raw) || raw == null) return list.ToArray();
        if (!(raw is List<object> array) || array.Count > 256) throw new PuzzleException("invalid_roll");
        foreach (object item in array) {
            if (!(item is Dictionary<string, object> row)) throw new PuzzleException("invalid_roll");
            CheckKeys(row, RollKeys, "invalid_roll");
            if (!row.ContainsKey("bound") || !row.ContainsKey("index")) throw new PuzzleException("invalid_roll");
            list.Add(new PuzzleRoll { Bound = Int(row, "bound", 0), Index = Int(row, "index", 0) });
        }
        return list.ToArray();
    }

    // Shape checks shared by JSON input and programmatic callers, mirroring PuzzleRun's constructor checks that do not
    // need the card catalog. Card, hero, secret, quest and weapon admission lives in PuzzleRules.ValidateCards.
    internal static void ValidateShape(PuzzleSpec spec)
    {
        if (spec == null) throw new PuzzleException("puzzle_required");
        if (spec.Schema != Version || spec.Goal == null || spec.One == null || spec.Two == null
            || spec.Title == null || spec.Title.Length == 0 || spec.Title.Length > 64 || string.IsNullOrWhiteSpace(spec.Title))
            throw new PuzzleException("invalid_puzzle_header");
        foreach (char c in spec.Title)
            if (char.IsControl(c) || char.GetUnicodeCategory(c) == UnicodeCategory.Format)
                throw new PuzzleException("invalid_puzzle_header");
        if ((spec.First != 1 && spec.First != 2) || (spec.Solver != 1 && spec.Solver != 2) || spec.Limit < 1 || spec.Limit > 96)
            throw new PuzzleException("invalid_turn");
        if (spec.Effects == null || spec.Effects.Length > 1 || (spec.Effects.Length == 1 && spec.Effects[0] != "lasting-poison"))
            throw new PuzzleException("unsupported_effect");
        if (spec.Rolls == null || spec.Rolls.Length > 256)
            throw new PuzzleException("invalid_roll");
        foreach (PuzzleRoll roll in spec.Rolls)
            if (roll == null || roll.Bound < 2 || roll.Bound > 65536 || roll.Index < 0 || roll.Index >= roll.Bound)
                throw new PuzzleException("invalid_roll");

        PuzzleGoal goal = spec.Goal;
        if (goal.Type == null || (goal.Type != "lethal" && goal.Type != "clear" && goal.Type != "mirror" && goal.Type != "survive" && goal.Type != "position"))
            throw new PuzzleException("unsupported_goal");
        if (goal.Turns < 1 || goal.Turns > 16 || goal.MinHealth < 1 || goal.MinHealth > 1000
            || (goal.FriendlyMinions.HasValue && (goal.FriendlyMinions.Value < 0 || goal.FriendlyMinions.Value > 7))
            || (goal.EnemyMinions.HasValue && (goal.EnemyMinions.Value < 0 || goal.EnemyMinions.Value > 7))
            || (goal.HandCount.HasValue && (goal.HandCount.Value < 0 || goal.HandCount.Value > 10))
            || (goal.EnemyHealthAtMost.HasValue && (goal.EnemyHealthAtMost.Value < 0 || goal.EnemyHealthAtMost.Value > 2000)))
            throw new PuzzleException("invalid_goal");
        if (goal.Type != "position" && (goal.FriendlyMinions.HasValue || goal.EnemyMinions.HasValue || goal.HandCount.HasValue || goal.EnemyHealthAtMost.HasValue))
            throw new PuzzleException("incompatible_goal_fields");
        if (goal.Type != "position" && goal.Type != "survive" && (goal.IncludeArmor || goal.MinHealth != 1))
            throw new PuzzleException("incompatible_goal_fields");
        if (goal.Type == "position" && !goal.FriendlyMinions.HasValue && !goal.EnemyMinions.HasValue && !goal.HandCount.HasValue
            && !goal.EnemyHealthAtMost.HasValue && goal.MinHealth <= 1)
            throw new PuzzleException("empty_goal");

        ValidateSide(spec.One);
        ValidateSide(spec.Two);
    }

    private static void ValidateSide(PuzzleSide side)
    {
        int maxMana = side.MaxMana ?? side.Mana;
        if (side.Health <= 0 || side.Health > side.MaxHealth || side.MaxHealth < 1 || side.MaxHealth > 1000
            || side.Armor < 0 || side.Armor > 1000 || side.Mana < 0 || side.Mana > 10 || maxMana < 0 || maxMana > 10 || maxMana < side.Mana)
            throw new PuzzleException("invalid_resources");
        if (side.Board == null || side.Board.Length > 7 || side.Hand == null || side.Hand.Length > 10
            || side.Deck == null || side.Deck.Length > 60 || side.Secrets == null || side.Secrets.Length > 5
            || side.Secrets.Length + (side.Quest == null ? 0 : 1) > 5)
            throw new PuzzleException("invalid_zones");
        var distinct = new HashSet<string>(StringComparer.Ordinal);
        foreach (string secret in side.Secrets) if (!distinct.Add(secret)) throw new PuzzleException("invalid_zones");
        foreach (PuzzleUnit unit in side.Board) {
            if (unit == null || unit.Card == null || unit.Damage < 0 || unit.Damage > 1000) throw new PuzzleException("invalid_zones");
        }
        if (side.Hand == null || side.Deck == null) throw new PuzzleException("invalid_zones");
    }

    // ---- typed reader helpers --------------------------------------------------------------------------------------

    private static void CheckKeys(Dictionary<string, object> row, string[] allowed, string code)
    {
        foreach (string key in row.Keys) {
            bool known = false;
            foreach (string candidate in allowed) if (candidate == key) { known = true; break; }
            if (!known) throw new PuzzleException(code);
        }
    }

    private static object Required(Dictionary<string, object> row, string key, string code)
    {
        if (!row.TryGetValue(key, out object value) || value == null) throw new PuzzleException(code);
        return value;
    }

    private static string RequiredString(Dictionary<string, object> row, string key, string code)
    {
        object value = Required(row, key, code);
        if (!(value is string text)) throw new PuzzleException(code);
        return text;
    }

    private static string NullableString(Dictionary<string, object> row, string key)
    {
        if (!row.TryGetValue(key, out object value) || value == null) return null;
        if (!(value is string text)) throw new PuzzleException("invalid_puzzle_json");
        return text;
    }

    private static Dictionary<string, object> RequiredObject(Dictionary<string, object> row, string key, string code)
    {
        object value = Required(row, key, code);
        if (!(value is Dictionary<string, object> obj)) throw new PuzzleException(code);
        return obj;
    }

    private static string[] StringArray(Dictionary<string, object> row, string key)
    {
        if (!row.TryGetValue(key, out object value) || value == null) return new string[0];
        if (!(value is List<object> list)) throw new PuzzleException("invalid_puzzle_json");
        var result = new string[list.Count];
        for (int i = 0; i < list.Count; i++) {
            if (!(list[i] is string text)) throw new PuzzleException("invalid_puzzle_json");
            result[i] = text;
        }
        return result;
    }

    private static string[] RequiredStringArray(Dictionary<string, object> row, string key, string code)
    {
        if (!row.ContainsKey(key)) return new string[0];
        object value = row[key];
        if (value == null) return new string[0];
        if (!(value is List<object> list)) throw new PuzzleException(code);
        var result = new string[list.Count];
        for (int i = 0; i < list.Count; i++) {
            if (!(list[i] is string text)) throw new PuzzleException(code);
            result[i] = text;
        }
        return result;
    }

    private static int Int(Dictionary<string, object> row, string key, int fallback)
    {
        if (!row.TryGetValue(key, out object value)) return fallback;
        if (!(value is long number)) throw new PuzzleException("invalid_puzzle_json");
        if (number < int.MinValue || number > int.MaxValue) throw new PuzzleException("invalid_puzzle_json");
        return (int)number;
    }

    private static int? NullableInt(Dictionary<string, object> row, string key)
    {
        if (!row.TryGetValue(key, out object value) || value == null) return null;
        if (!(value is long number)) throw new PuzzleException("invalid_puzzle_json");
        if (number < int.MinValue || number > int.MaxValue) throw new PuzzleException("invalid_puzzle_json");
        return (int)number;
    }

    private static bool Bool(Dictionary<string, object> row, string key, bool fallback)
    {
        if (!row.TryGetValue(key, out object value)) return fallback;
        if (!(value is bool flag)) throw new PuzzleException("invalid_puzzle_json");
        return flag;
    }

    private static bool? NullableBool(Dictionary<string, object> row, string key)
    {
        if (!row.TryGetValue(key, out object value) || value == null) return null;
        if (!(value is bool flag)) throw new PuzzleException("invalid_puzzle_json");
        return flag;
    }
}

internal sealed class PuzzleJsonError : Exception { }

// Recursive-descent JSON reader. Objects are Dictionary<string, object>, arrays List<object>, integers long, and
// literals string/bool/null. Only the JSON subset puzzle documents use is accepted.
internal static class PuzzleJson
{
    internal static object Parse(string text)
    {
        var reader = new Reader(text);
        reader.SkipSpace();
        object value = reader.Value(0);
        reader.SkipSpace();
        if (reader.Position != text.Length) throw new PuzzleJsonError();
        return value;
    }

    private sealed class Reader
    {
        private readonly string text;
        internal int Position;
        internal Reader(string text) { this.text = text; }

        internal void SkipSpace()
        {
            while (Position < text.Length) {
                char c = text[Position];
                if (c == ' ' || c == '\t' || c == '\r' || c == '\n') Position++;
                else break;
            }
        }

        internal object Value(int depth)
        {
            if (depth > PuzzleDocument.MaxDepth) throw new PuzzleJsonError();
            SkipSpace();
            if (Position >= text.Length) throw new PuzzleJsonError();
            char c = text[Position];
            if (c == '{') return Object(depth + 1);
            if (c == '[') return Array(depth + 1);
            if (c == '"') return String();
            if (c == 't') { Literal("true"); return true; }
            if (c == 'f') { Literal("false"); return false; }
            if (c == 'n') { Literal("null"); return null; }
            if (c == '-' || (c >= '0' && c <= '9')) return Integer();
            throw new PuzzleJsonError();
        }

        private void Literal(string word)
        {
            if (Position + word.Length > text.Length || string.CompareOrdinal(text, Position, word, 0, word.Length) != 0)
                throw new PuzzleJsonError();
            Position += word.Length;
        }

        private Dictionary<string, object> Object(int depth)
        {
            if (depth > PuzzleDocument.MaxDepth) throw new PuzzleJsonError();
            Position++; // {
            var result = new Dictionary<string, object>(StringComparer.Ordinal);
            SkipSpace();
            if (Position < text.Length && text[Position] == '}') { Position++; return result; }
            while (true) {
                SkipSpace();
                if (Position >= text.Length || text[Position] != '"') throw new PuzzleJsonError();
                string key = String();
                if (result.ContainsKey(key)) throw new PuzzleJsonError();
                SkipSpace();
                if (Position >= text.Length || text[Position] != ':') throw new PuzzleJsonError();
                Position++;
                result[key] = Value(depth);
                SkipSpace();
                if (Position >= text.Length) throw new PuzzleJsonError();
                char c = text[Position++];
                if (c == '}') return result;
                if (c != ',') throw new PuzzleJsonError();
            }
        }

        private List<object> Array(int depth)
        {
            if (depth > PuzzleDocument.MaxDepth) throw new PuzzleJsonError();
            Position++; // [
            var result = new List<object>();
            SkipSpace();
            if (Position < text.Length && text[Position] == ']') { Position++; return result; }
            while (true) {
                result.Add(Value(depth));
                SkipSpace();
                if (Position >= text.Length) throw new PuzzleJsonError();
                char c = text[Position++];
                if (c == ']') return result;
                if (c != ',') throw new PuzzleJsonError();
            }
        }

        private string String()
        {
            Position++; // opening quote
            var builder = new StringBuilder();
            while (Position < text.Length) {
                char c = text[Position++];
                if (c == '"') return builder.ToString();
                if (c < 0x20) throw new PuzzleJsonError();
                if (c != '\\') { builder.Append(c); continue; }
                if (Position >= text.Length) throw new PuzzleJsonError();
                char escape = text[Position++];
                switch (escape) {
                    case '"': builder.Append('"'); break;
                    case '\\': builder.Append('\\'); break;
                    case '/': builder.Append('/'); break;
                    case 'b': builder.Append('\b'); break;
                    case 'f': builder.Append('\f'); break;
                    case 'n': builder.Append('\n'); break;
                    case 'r': builder.Append('\r'); break;
                    case 't': builder.Append('\t'); break;
                    case 'u':
                        if (Position + 4 > text.Length) throw new PuzzleJsonError();
                        int code;
                        if (!int.TryParse(text.Substring(Position, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code))
                            throw new PuzzleJsonError();
                        builder.Append((char)code);
                        Position += 4;
                        break;
                    default: throw new PuzzleJsonError();
                }
            }
            throw new PuzzleJsonError();
        }

        private long Integer()
        {
            int start = Position;
            if (text[Position] == '-') Position++;
            int digits = Position;
            while (Position < text.Length && text[Position] >= '0' && text[Position] <= '9') Position++;
            if (Position == digits) throw new PuzzleJsonError();
            if (Position - digits > 1 && text[digits] == '0') throw new PuzzleJsonError();
            if (Position < text.Length && (text[Position] == '.' || text[Position] == 'e' || text[Position] == 'E')) throw new PuzzleJsonError();
            long value;
            if (!long.TryParse(text.Substring(start, Position - start), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value))
                throw new PuzzleJsonError();
            return value;
        }
    }
}
