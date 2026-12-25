using System.Security;
using System.Text.Json;
using SabberStoneCore.Model;
using SoloStone.Server.Core;
using SoloStone.Server.Protocol;
using SoloStone.Server.Rules;

namespace SoloStone.MatchLab;

// Local host rules are additions on top of the platform policy for one machine's "房规" tab.
// They are never a replacement for RoomPolicy.Normalize: when a room is created or challenged,
// SeatForm still sends RoomEditor.Read() through the existing server validation.
//
// The persisted file contains only the six rule fields below. It never stores a key, a nickname,
// deck contents, a room token or any player identity.
internal static class HostRules
{
    internal const int SchemaVersion = 1;
    internal const int MaxBans = 256;
    internal const int MaxBytes = 64 * 1024;

    private static readonly Lazy<HashSet<string>> PlayableHeroes = new(() =>
        RulesetCatalog.Heroes(MatchMode.StandardRanked).ToHashSet(StringComparer.Ordinal));

    internal static RoomRulesDto Empty() => new([], [], [], false, false);

    // A local host owns its additions: normal standalone host, or a direct peer host driven by
    // Arena. A joining seat and a server/invited gateway never read or write this file.
    internal static bool IsLocalHostSeat(bool joining, bool offline, bool hasGateway, bool directGateway) =>
        !joining && !offline && (!hasGateway || directGateway);

    internal static bool KnownCard(string? id) =>
        id != null && GameSession.ValidId(id) && Cards.TryFromId(id, out _);

    private static bool KnownHero(string? id) => id != null && PlayableHeroes.Value.Contains(id);

    // Preset ids depend on the mode and are checked against the live eligible list on restore.
    // The store itself can only check the same wire format the server accepts for ban ids.
    private static bool KnownDeckId(string? id) => GameSession.ValidId(id);

    // Validates one complete rule set and returns canonical (unique, bounded, known) lists.
    // dedupe=true is only for RoomEditor.Read(), where repeated text tokens are harmless and are
    // collapsed before saving. The stored file itself must be canonical: duplicate items make a
    // file invalid, and TrySave rejects a non-canonical DTO rather than rewriting it silently.
    internal static bool TryCanonicalize(RoomRulesDto? rules, bool dedupe, out RoomRulesDto canonical)
    {
        canonical = Empty();
        if (rules == null || rules.BanPick && rules.HeroBanPick) return false;
        if (!TryList(rules.BannedCards, KnownCard, dedupe, out var cards) ||
            !TryList(rules.BannedHeroes, KnownHero, dedupe, out var heroes) ||
            !TryList(rules.BannedDecks, KnownDeckId, dedupe, out var decks)) return false;
        canonical = new RoomRulesDto(cards, heroes, decks, rules.BanPick, rules.HeroBanPick);
        return true;

        static bool TryList(IReadOnlyList<string>? source, Func<string?, bool> valid, bool dedupe, out string[] result)
        {
            result = [];
            if (source == null) return true;
            // RoomPolicy.Normalize checks the raw local count before de-duplicating, so a list
            // with more than 256 tokens would be rejected even if it had fewer distinct ids.
            if (source.Count > MaxBans) return false;
            var list = new List<string>(source.Count);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string? id in source)
            {
                if (!valid(id)) return false;
                if (!seen.Add(id!))
                {
                    if (!dedupe) return false;
                    continue;
                }
                list.Add(id!);
            }
            result = list.ToArray();
            return true;
        }
    }

    // Returns the local additions to put back into the editor for the current candidate list and
    // platform policy. Everything platform already enforces is left to the platform, and only
    // options that still exist in eligible are restored. Saved draft flags are restored only when
    // the platform forces neither draft and enough options remain for the server's minimum of
    // four. The result is therefore always a rule set the existing server policy accepts (a
    // draft flag is not restored when the saved bans would leave fewer than four choices).
    internal static RoomRulesDto Restore(RoomRulesDto? saved, IEnumerable<PresetDto>? eligible, RoomRulesDto? platform)
    {
        saved ??= new RoomRulesDto();
        platform ??= new RoomRulesDto();

        var platformCards = IdSet(platform.BannedCards);
        var platformHeroes = IdSet(platform.BannedHeroes);
        var platformDecks = IdSet(platform.BannedDecks);
        var supplied = (eligible ?? []).Where(d => d != null).ToArray();

        var platformIdentities = new HashSet<int>();
        foreach (string id in platformCards)
            if (KnownCard(id) && Cards.TryFromId(id, out var card)) platformIdentities.Add(card.Identity);
        var platformDeckSignatures = supplied
            .Where(d => platformDecks.Contains(d.Id) && DeckSignature(d) is not null)
            .Select(d => DeckSignature(d)!.Value).ToArray();

        // A candidate deck survives the platform only when neither it nor any equivalent preset
        // is banned by id, and it contains no card or hero the platform forbids. This mirrors the
        // filtering RulesetCatalog.Eligible applies before the list reaches the editor.
        bool PlatformAllows(PresetDto deck)
        {
            if (!KnownDeckId(deck.Id) || !KnownHero(deck.HeroId)) return false;
            if (platformDecks.Contains(deck.Id) || platformHeroes.Contains(deck.HeroId)) return false;
            if (platformIdentities.Count != 0 &&
                (deck.Cards.Any(id => BannedIdentity(id, platformIdentities)) ||
                 deck.Sideboards?.Values.Any(side => side.Any(id => BannedIdentity(id, platformIdentities))) == true))
                return false;
            if (platformDeckSignatures.Length != 0 && DeckSignature(deck) is { } signature &&
                platformDeckSignatures.Any(banned => SameSignature(banned, signature)))
                return false;
            return true;
        }

        var deckChoices = supplied.Where(PlatformAllows).DistinctBy(d => d.Id, StringComparer.Ordinal).ToArray();
        var heroChoices = deckChoices.Select(d => d.HeroId).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();

        var savedHeroes = IdSet(saved.BannedHeroes);
        var savedDecks = IdSet(saved.BannedDecks);
        var bannedCards = new List<string>();
        var seenCards = new HashSet<string>(StringComparer.Ordinal);
        foreach (string? id in saved.BannedCards ?? [])
        {
            if (bannedCards.Count >= MaxBans) break;
            if (!KnownCard(id) || platformCards.Contains(id!) || !seenCards.Add(id!)) continue;
            bannedCards.Add(id!);
        }
        var bannedHeroes = heroChoices.Where(savedHeroes.Contains).ToArray();
        var bannedDecks = deckChoices.Where(d => savedDecks.Contains(d.Id)).Select(d => d.Id).ToArray();

        // A saved draft flag is only restored when the local bans leave at least four choices.
        // RulesetCatalog.ValidateBans counts eligible decks after BOTH platform and local bans,
        // and heroes after both ban lists, so mirror that instead of only checking candidate count.
        var bannedHeroSet = bannedHeroes.ToHashSet(StringComparer.Ordinal);
        var bannedDeckSet = bannedDecks.ToHashSet(StringComparer.Ordinal);
        var localIdentities = new HashSet<int>();
        foreach (string id in bannedCards)
            if (Cards.TryFromId(id, out var card)) localIdentities.Add(card.Identity);
        var localDeckSignatures = deckChoices.Where(d => bannedDeckSet.Contains(d.Id))
            .Select(DeckSignature).Where(s => s != null).Select(s => s!.Value).ToArray();
        int remainingDecks = 0;
        foreach (var deck in deckChoices)
        {
            if (bannedHeroSet.Contains(deck.HeroId) || bannedDeckSet.Contains(deck.Id)) continue;
            if (localIdentities.Count != 0 &&
                (deck.Cards.Any(id => BannedIdentity(id, localIdentities)) ||
                 deck.Sideboards?.Values.Any(side => side.Any(id => BannedIdentity(id, localIdentities))) == true))
                continue;
            if (DeckSignature(deck) is { } signature &&
                localDeckSignatures.Any(banned => SameSignature(banned, signature))) continue;
            remainingDecks++;
        }
        int remainingHeroes = heroChoices.Length - bannedHeroes.Length;

        bool banPick = platform.BanPick, heroBanPick = platform.HeroBanPick;
        if (!platform.NeedsDraft() && !(saved.BanPick && saved.HeroBanPick))
        {
            if (saved.HeroBanPick && remainingHeroes >= 4) heroBanPick = true;
            else if (saved.BanPick && remainingDecks >= 4) banPick = true;
        }
        return new RoomRulesDto(bannedCards.ToArray(), bannedHeroes, bannedDecks, banPick, heroBanPick);
    }

    // The on-disk schema is written explicitly so its property names, order and types cannot
    // drift with serializer naming policies. Input has already passed TryCanonicalize.
    internal static byte[] Encode(RoomRulesDto rules)
    {
        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = false }))
        {
            writer.WriteStartObject();
            writer.WriteNumber("schema", SchemaVersion);
            writer.WriteStartArray("bannedCards");
            foreach (string id in rules.BannedCards ?? []) writer.WriteStringValue(id);
            writer.WriteEndArray();
            writer.WriteStartArray("bannedHeroes");
            foreach (string id in rules.BannedHeroes ?? []) writer.WriteStringValue(id);
            writer.WriteEndArray();
            writer.WriteStartArray("bannedDecks");
            foreach (string id in rules.BannedDecks ?? []) writer.WriteStringValue(id);
            writer.WriteEndArray();
            writer.WriteBoolean("banPick", rules.BanPick);
            writer.WriteBoolean("heroBanPick", rules.HeroBanPick);
            writer.WriteEndObject();
        }
        return buffer.ToArray();
    }

    // Strict decoder: exact schema 1 object with exactly the six known fields, each once, well
    // typed, unique known ids within the limits and no conflicting draft flags. Any deviation
    // returns false so the caller falls back to the default empty rules (never a partial file).
    internal static bool TryDecode(ReadOnlySpan<byte> bytes, out RoomRulesDto rules)
    {
        rules = Empty();
        if (bytes.Length > MaxBytes) return false;
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF) bytes = bytes[3..];
        if (bytes.IsEmpty) return false;
        try
        {
            using var document = JsonDocument.Parse(bytes.ToArray(), new JsonDocumentOptions
            {
                AllowTrailingCommas = false,
                CommentHandling = JsonCommentHandling.Disallow,
                MaxDepth = 8
            });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return false;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            string[]? cards = null, heroes = null, decks = null;
            bool? banPick = null, heroBanPick = null;
            foreach (var property in root.EnumerateObject())
            {
                if (!seen.Add(property.Name)) return false; // duplicate JSON member
                switch (property.Name)
                {
                    case "schema":
                        if (property.Value.ValueKind != JsonValueKind.Number ||
                            !property.Value.TryGetInt32(out int schema) || schema != SchemaVersion) return false;
                        break;
                    case "bannedCards":
                        if (!TryReadStrings(property.Value, out cards)) return false;
                        break;
                    case "bannedHeroes":
                        if (!TryReadStrings(property.Value, out heroes)) return false;
                        break;
                    case "bannedDecks":
                        if (!TryReadStrings(property.Value, out decks)) return false;
                        break;
                    case "banPick":
                        if (property.Value.ValueKind is not (JsonValueKind.True or JsonValueKind.False)) return false;
                        banPick = property.Value.GetBoolean();
                        break;
                    case "heroBanPick":
                        if (property.Value.ValueKind is not (JsonValueKind.True or JsonValueKind.False)) return false;
                        heroBanPick = property.Value.GetBoolean();
                        break;
                    default:
                        return false; // unknown member, never ignored
                }
            }
            if (seen.Count != 6 || cards == null || heroes == null || decks == null || banPick == null || heroBanPick == null)
                return false;
            var candidate = new RoomRulesDto(cards, heroes, decks, banPick.Value, heroBanPick.Value);
            if (!TryCanonicalize(candidate, dedupe: false, out var canonical)) return false;
            rules = canonical;
            return true;
        }
        catch (Exception e) when (e is JsonException or ArgumentException or InvalidOperationException or FormatException)
        {
            return false;
        }

        static bool TryReadStrings(JsonElement value, out string[] ids)
        {
            ids = [];
            if (value.ValueKind != JsonValueKind.Array) return false;
            int count = value.GetArrayLength();
            if (count > MaxBans) return false;
            var list = new string[count];
            int index = 0;
            foreach (var item in value.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.String) return false;
                string? text = item.GetString();
                if (text == null) return false;
                list[index++] = text;
            }
            ids = list;
            return true;
        }
    }

    private static HashSet<string> IdSet(IReadOnlyList<string>? ids)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        if (ids != null)
            foreach (string? id in ids)
                if (!string.IsNullOrEmpty(id)) set.Add(id);
        return set;
    }

    private static bool BannedIdentity(string id, HashSet<int> identities) =>
        KnownCard(id) && Cards.TryFromId(id, out var card) && identities.Contains(card.Identity);

    // The server compares banned decks by hero and exact card-identity multiset, not only by
    // preset id (RulesetCatalog.Restriction). Mirror that so equivalent presets are counted.
    private static (string Hero, int[] Cards)? DeckSignature(PresetDto deck)
    {
        if (!KnownHero(deck.HeroId)) return null;
        var cards = new int[deck.Cards.Count];
        for (int i = 0; i < cards.Length; i++)
        {
            if (!KnownCard(deck.Cards[i]) || !Cards.TryFromId(deck.Cards[i], out var card)) return null;
            cards[i] = card.Identity;
        }
        Array.Sort(cards);
        return (deck.HeroId, cards);
    }

    private static bool SameSignature((string Hero, int[] Cards) left, (string Hero, int[] Cards) right) =>
        left.Hero == right.Hero && left.Cards.AsSpan().SequenceEqual(right.Cards);
}

// Single local preference file: %LOCALAPPDATA%\SoloStoneMatchLab\host-rules.json (Root is
// DisplaySettings.Root). Load never throws to the UI: a missing, corrupt, linked or oversized
// file yields the default empty rules. TrySave validates first, writes a uniquely named temp file
// in the same directory and atomically replaces the destination with File.Move(overwrite: true);
// the temp file is always removed on failure. Linked directories/files are refused for both
// operations, matching FriendIdentity's preference-file policy.
internal sealed class HostRulesStore
{
    internal const string FileName = "host-rules.json";
    private readonly string? explicitPath;

    // path is an explicit file path for tests and callers that already resolved one. With no
    // argument the file is fixed at Path.Combine(DisplaySettings.Root, "host-rules.json"), read
    // at each call so a test or launcher can move the settings root.
    internal HostRulesStore(string? path = null) => explicitPath = string.IsNullOrWhiteSpace(path) ? null : path;

    internal string FilePath => explicitPath ?? Path.Combine(DisplaySettings.Root, FileName);

    internal RoomRulesDto Load()
    {
        try
        {
            if (!TryPaths(out var full, out var root)) return HostRules.Empty();
            if (IsLinked(root) || IsLinked(full) || Directory.Exists(full)) return HostRules.Empty();
            var info = new FileInfo(full);
            if (!info.Exists || info.LinkTarget != null || (info.Attributes & FileAttributes.ReparsePoint) != 0)
                return HostRules.Empty();
            if (info.Length > HostRules.MaxBytes) return HostRules.Empty();
            using var stream = new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.SequentialScan);
            if (stream.Length > HostRules.MaxBytes) return HostRules.Empty();
            // Read through a bounded buffer as well, so a file that grows after FileInfo.Length
            // cannot make this read unbounded.
            var buffer = new byte[HostRules.MaxBytes + 1];
            int total = 0;
            while (total < buffer.Length)
            {
                int read = stream.Read(buffer, total, buffer.Length - total);
                if (read == 0) break;
                total += read;
            }
            if (total > HostRules.MaxBytes) return HostRules.Empty();
            return HostRules.TryDecode(buffer.AsSpan(0, total), out var rules) ? rules : HostRules.Empty();
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            return HostRules.Empty();
        }
    }

    // Returns false without changing the destination when the rules are invalid/over limit, the
    // directory or file is a link/reparse point, the payload exceeds 64 KiB or any I/O fails.
    internal bool TrySave(RoomRulesDto rules)
    {
        string? temp = null;
        try
        {
            if (!HostRules.TryCanonicalize(rules, dedupe: false, out var canonical)) return false;
            var payload = HostRules.Encode(canonical);
            if (payload.Length > HostRules.MaxBytes) return false;
            if (!TryPaths(out var full, out var root)) return false;
            if (IsLinked(root) || IsLinked(full) || Directory.Exists(full)) return false;
            if (!Directory.Exists(root)) Directory.CreateDirectory(root);
            if (!Directory.Exists(root) || IsLinked(root)) return false;
            if (File.Exists(full))
            {
                var existing = new FileInfo(full);
                if (existing.LinkTarget != null || (existing.Attributes & (FileAttributes.ReparsePoint | FileAttributes.Directory)) != 0)
                    return false;
            }
            temp = Path.Combine(root, "." + Path.GetFileName(full) + "." + Guid.NewGuid().ToString("N") + ".tmp");
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
            {
                stream.Write(payload);
                stream.Flush(flushToDisk: true);
            }
            // Recheck immediately before replacing; a link planted at the destination is never
            // followed by File.Move(overwrite: true) on the same directory.
            if (IsLinked(full) || Directory.Exists(full)) return false;
            File.Move(temp, full, overwrite: true);
            temp = null;
            return true;
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            return false;
        }
        finally
        {
            if (temp != null)
            {
                try { if (File.Exists(temp)) File.Delete(temp); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or SecurityException) { }
            }
        }
    }

    private bool TryPaths(out string full, out string root)
    {
        full = root = "";
        try
        {
            full = Path.GetFullPath(FilePath);
            root = Path.GetDirectoryName(full) ?? "";
            return root.Length != 0 && Path.GetFileName(full).Length != 0;
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or PathTooLongException or SecurityException or IOException)
        {
            return false;
        }
    }

    // True for a symbolic link, directory junction or any other reparse point. Missing paths are
    // not links; a dangling link is still reported through LinkTarget where the OS exposes it.
    private static bool IsLinked(string path)
    {
        try
        {
            var attributes = File.GetAttributes(path);
            if ((attributes & FileAttributes.ReparsePoint) != 0) return true;
            return (attributes & FileAttributes.Directory) != 0
                ? new DirectoryInfo(path).LinkTarget != null
                : new FileInfo(path).LinkTarget != null;
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException or IOException or UnauthorizedAccessException or SecurityException)
        {
        }
        try { return new FileInfo(path).LinkTarget != null || new DirectoryInfo(path).LinkTarget != null; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or SecurityException) { return false; }
    }
}
