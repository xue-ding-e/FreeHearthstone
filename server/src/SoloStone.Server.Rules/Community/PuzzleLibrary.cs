using System.Text;
using System.Text.RegularExpressions;
using SoloStone.Server.Core;

namespace FreeHearthstone.Community;

public sealed record PuzzleQuery(string? Key=null,string? Id=null,int[]? Path=null);
public sealed record PuzzleListing(string Key,string Title,string Goal);
public sealed record PuzzleReply(PuzzleListing[]? Items=null,PuzzleView? State=null);

public sealed class PuzzleLibrary
{
    private const string Prefix="FreeHearthstone.Puzzle.";
    private static readonly Regex ValidKey=new(@"\A[a-z0-9][a-z0-9-]{0,47}\z",RegexOptions.CultureInvariant);
    private readonly string? folder;
    private static readonly Lazy<Dictionary<string,string>> Stock=new(()=>{
        var asm=typeof(PuzzleLibrary).Assembly;
        return asm.GetManifestResourceNames().Where(k=>k.StartsWith(Prefix,StringComparison.Ordinal))
            .ToDictionary(k=>k[Prefix.Length..],k=>{
                using var input=asm.GetManifestResourceStream(k)!;
                using var reader=new StreamReader(input,Encoding.UTF8);
                return reader.ReadToEnd();
            },StringComparer.Ordinal);
    });
    public PuzzleLibrary(string? home=null)
    {
        folder=string.IsNullOrEmpty(home)?null:Path.Combine(Path.GetFullPath(home),"community-v1");
    }
    // The host explicitly opts into extra puzzles by placing data files in its own library.
    // Never use a client path, load custom code or touch the ranked game state.
    private IEnumerable<KeyValuePair<string,string>> Other()
    {
        if(folder==null || !Directory.Exists(folder) || new DirectoryInfo(folder).LinkTarget!=null)yield break;
        foreach(var file in new DirectoryInfo(folder).EnumerateFiles("*.json").Take(128))
        {
            string key=Path.GetFileNameWithoutExtension(file.Name);
            if(!ValidKey.IsMatch(key) || Stock.Value.ContainsKey(key) || file.LinkTarget!=null ||
                file.Length is <2 or >PuzzleDocument.MaxBytes)continue;
            string text;
            try
            {
                using var stream=file.OpenRead();
                if(stream.Length>PuzzleDocument.MaxBytes)continue;
                byte[] data=new byte[stream.Length];stream.ReadExactly(data);
                text=new UTF8Encoding(false,true).GetString(data).TrimStart('\uFEFF');
            }
            catch(Exception e) when(e is IOException or UnauthorizedAccessException or DecoderFallbackException) {continue;}
            yield return new(key,text);
        }
    }
    public PuzzleListing[] List()
    {
        var list=new List<PuzzleListing>();
        foreach(var (key,value) in Stock.Value.Concat(Other()))
        {
            try
            {
                var spec=PuzzleDocument.Read(value);
                if(spec.Goal.Type is "lethal" or "survive" or "position" or "mirror" or "clear")
                    list.Add(new(key,spec.Title,spec.Goal.Type));
            }
            catch(MatchException){/* an incomplete publication is never selectable */}
        }
        return list.OrderBy(r=>r.Key,StringComparer.Ordinal).ToArray();
    }
    public PuzzleSpec Open(string key)
    {
        if(key==null || !ValidKey.IsMatch(key)) throw new MatchException("invalid_puzzle_key");
        if(!Stock.Value.TryGetValue(key,out string? raw))
            raw=Other().FirstOrDefault(p=>p.Key==key).Value;
        return raw==null ? throw new MatchException("unknown_puzzle"):PuzzleDocument.Read(raw);
    }
    public PuzzleReply Answer(PuzzleQuery query)
    {
        if(query.Key==null && query.Id==null && query.Path==null)return new(Items:List());
        if(query.Key==null)throw new MatchException("invalid_puzzle_query");
        return new(State:PuzzleRun.Replay(Open(query.Key),query.Id,query.Path).View());
    }
}
