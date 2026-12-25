using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SoloStone.Server.Core;

namespace FreeHearthstone.Community;

// Community documents are data, never expressions, paths or extension code. A document is an
// openly shared training position. It must never be used as a ranked or secret multiplayer save.
public sealed record PuzzleSpec
{
    public required string Schema { get; init; }
    public required string Title { get; init; }
    public required PuzzleGoal Goal { get; init; }
    public required PuzzleSide One { get; init; }
    public required PuzzleSide Two { get; init; }
    public int First { get; init; } = 1;
    public int Solver { get; init; } = 1;
    public int Seed { get; init; } = 1;
    public int Limit { get; init; } = 24;
    public PuzzleRoll[] Rolls { get; init; }=[];
    public string[] Effects { get; init; }=[];
    public string? Engine { get; init; }
}
public sealed record PuzzleGoal
{
    public required string Type { get; init; }
    public int MinHealth { get; init; }=1;
    public int Turns { get; init; }=1;
    public int? EnemyHealthAtMost { get; init; }
    public int? FriendlyMinions { get; init; }
    public int? EnemyMinions { get; init; }
    public int? HandCount { get; init; }
    public bool IncludeArmor { get; init; }
}
public sealed record PuzzleSide
{
    public required string Hero { get; init; }
    public int Health { get; init; }=30;
    public int MaxHealth { get; init; }=30;
    public int Armor { get; init; }
    public int Mana { get; init; }=10;
    public int? MaxMana { get; init; }
    public string[] Hand { get; init; }=[];
    public string[] Deck { get; init; }=[];
    public PuzzleUnit[] Board { get; init; }=[];
    public string? Weapon { get; init; }
    public string[] Secrets { get; init; }=[];
    public PuzzleQuest? Quest { get; init; }
    public bool Frozen { get; init; }
}
public sealed record PuzzleUnit
{
    public required string Card { get; init; }
    public int Damage { get; init; }
    public bool Ready { get; init; } = true;
    public bool Frozen { get; init; }
    public bool? Taunt { get; init; }
    public bool? Shield { get; init; }
}
public sealed record PuzzleQuest
{
    public required string Card { get; init; }
    public int Progress { get; init; }
}
public sealed record PuzzleRoll
{
    public required int Bound { get; init; }
    public required int Index { get; init; }
}

public static class PuzzleDocument
{
    public const string Version="fh.puzzle/1";
    public const int MaxBytes=32768;
    public static readonly JsonSerializerOptions Json=new()
    {
        PropertyNamingPolicy=JsonNamingPolicy.SnakeCaseLower,
        UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties=false,
        MaxDepth=16,
        DefaultIgnoreCondition=JsonIgnoreCondition.WhenWritingNull,
        Converters={new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower,allowIntegerValues:false)}
    };
    public static PuzzleSpec Read(string text)
    {
        if(string.IsNullOrWhiteSpace(text) || Encoding.UTF8.GetByteCount(text)>MaxBytes)
            throw new MatchException("puzzle_size");
        if(text.StartsWith("FHP1.",StringComparison.Ordinal))
        {
            var value=text[5..].Trim();
            if(value.Length>MaxBytes || value.Any(c=>!char.IsAsciiLetterOrDigit(c) && c is not '-' and not '_'))
                throw new MatchException("invalid_share");
            byte[] raw;
            try {raw=Convert.FromBase64String(value.Replace('-','+').Replace('_','/').PadRight((value.Length+3)/4*4,'='));}
            catch(FormatException) {throw new MatchException("invalid_share");}
            if(raw.Length<33 || !SHA256.HashData(raw.AsSpan(32)).AsSpan().SequenceEqual(raw.AsSpan(0,32)))
                throw new MatchException("damaged_share");
            text=new UTF8Encoding(false,true).GetString(raw,32,raw.Length-32);
        }
        try
        {
            var spec=JsonSerializer.Deserialize<PuzzleSpec>(text,Json) ?? throw new MatchException("puzzle_required");
            if(spec.Schema!=Version || spec.One==null || spec.Two==null || spec.Goal==null ||
                spec.Title is not {Length:>0 and <=64} || string.IsNullOrWhiteSpace(spec.Title) ||
                spec.Title.Any(c=>char.IsControl(c)||char.GetUnicodeCategory(c)==System.Globalization.UnicodeCategory.Format))
                throw new MatchException("invalid_puzzle_header");
            return spec;
        }
        catch(JsonException){throw new MatchException("invalid_puzzle_json");}
    }
    public static byte[] Bytes(PuzzleSpec spec)
    {
        byte[] data=JsonSerializer.SerializeToUtf8Bytes(spec,Json);
        if(data.Length>24000) throw new MatchException("puzzle_size");
        return data;
    }
    public static string Export(PuzzleSpec spec)
    {
        byte[] data=Bytes(spec);
        return "FHP1."+Convert.ToBase64String([..SHA256.HashData(data),..data]).TrimEnd('=').Replace('+','-').Replace('/','_');
    }
}
