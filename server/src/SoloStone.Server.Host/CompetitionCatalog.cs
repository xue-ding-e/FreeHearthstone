using System.Text.Json;
using SoloStone.Server.Core;
using SoloStone.Server.Protocol;
using SoloStone.Server.Rules;

namespace SoloStone.Server.Host;

public sealed record CompetitionPreset(string Id,string Title,string[] Modes,EffectSelection[] Effects,ActionClock Clock,
    bool CountsForRank=false,string[]? AdditionalBans=null,string[]? BannedHeroes=null);
public sealed record CompetitionDocument(int Schema,int Revision,bool AllowRoomProfiles,CompetitionPreset[] Presets);

// Only this server-owned catalog can create a MatchTuning. Network input selects a key;
// it cannot upload handlers or the outcome. Reload at the admission boundary, not in a running game.
public sealed class CompetitionCatalog
{
    public const string FileName="competition.v1.json";
    private readonly string? file;
    private readonly object gate=new();
    private CompetitionDocument current=new(1,0,false,[]);
    private byte[] last=[];
    private long checkAt;
    private bool invalid;
    public int Revision { get { lock(gate)return current.Revision; } }
    public bool RejectedUpdate { get {lock(gate)return invalid;} }
    public CompetitionCatalog(string? directory)
    {
        if(directory!=null) file=Path.Combine(Path.GetFullPath(directory),FileName);
        Refresh(true);
    }
    public static CompetitionDocument Parse(ReadOnlySpan<byte> input)
    {
        if(input.Length is <2 or >65536)throw new InvalidDataException("invalid_policy_file");
        var candidate=JsonSerializer.Deserialize<CompetitionDocument>(input,ProtocolJson.Options)
            ??throw new JsonException("missing_policy");
        Validate(candidate);
        return candidate;
    }
    public static void Validate(CompetitionDocument doc)
    {
        if(doc==null||doc.Schema!=1||doc.Revision<1||doc.Presets is not {Length:<=16}||
            doc.Presets.Any(r=>r==null)||doc.Presets.Select(r=>r.Id).Distinct(StringComparer.Ordinal).Count()!=doc.Presets.Length)
            throw new MatchException("invalid_competition_document");
        foreach(var p in doc.Presets)
        {
            if(!GameSession.ValidId(p.Id)||p.Id.Length>40||p.Id=="default"||string.IsNullOrWhiteSpace(p.Title)||
                p.Title.Length>36||p.Title.Any(char.IsControl)||p.Modes is not {Length:>=1 and <=4}||
                p.Modes.Distinct().Count()!=p.Modes.Length||p.Effects is not {Length:<=32}||p.Clock==null)
                throw new MatchException("invalid_rule_profile");
            foreach(int n in new[]{p.Clock.MulliganSeconds,p.Clock.TurnSeconds,p.Clock.ChoiceSeconds})
                if(n!=0&&(n<5||n>3600)) throw new MatchException("invalid_action_clock");
            foreach(var id in p.Modes)
            {
                if(id is not ("standard_casual" or "standard_ranked" or "wild_ranked" or "wild_casual"))throw new MatchException("unsupported_mode");
                var mode=MatchModeCodec.Parse(id);
                var rule=RoomPolicy.Normalize(new RoomRulesDto(p.AdditionalBans,p.BannedHeroes,Profile:p.Id,
                    Tuning:new(p.Id,doc.Revision,p.Title,p.Effects,p.Clock,p.CountsForRank)));
                _=RulesetCatalog.Configured(mode,rule);
                new RulesetCatalog().ValidateBans(mode,rule);
            }
        }
    }
    public bool Refresh(bool force=false)
    {
        if(file==null)return false;
        lock(gate)
        {
            long now=Environment.TickCount64;
            if(!force&&now<checkAt)return false;
            checkAt=now+1250;
            try
            {
                var info=new FileInfo(file);
                if(!info.Exists)
                {
                    // No selection if the administrator removed the capability file.
                    if(current.Revision>0&&!invalid) { invalid=true;return true; }
                    return false;
                }
                if((info.Attributes & FileAttributes.ReparsePoint)!=0||info.Length is <2 or >65536)
                    throw new InvalidDataException("invalid_policy_file");
                using var input=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);
                if(input.Length is <2 or >65536)throw new InvalidDataException();
                byte[] bytes=new byte[checked((int)input.Length)];
                input.ReadExactly(bytes);
                if(last.AsSpan().SequenceEqual(bytes)){bool changed=invalid;invalid=false;return changed;}
                var candidate=Parse(bytes);
                if(candidate.Revision<=current.Revision) throw new MatchException("stale_competition_revision");
                current=candidate;
                last=bytes;
                invalid=false;
                return true;
            }
            catch(Exception e) when(e is MatchException or IOException or InvalidDataException or UnauthorizedAccessException or JsonException or ArgumentException)
            {
                if(!invalid)Console.Error.WriteLine("Competition policy update rejected. New custom rooms are suspended. Existing matches keep their snapshot.");
                bool changed=!invalid;
                invalid=true;
                return changed;
            }
        }
    }
    public RuleOption[] Options()
    {
        Refresh();
        lock(gate) return invalid||!current.AllowRoomProfiles?[]:current.Presets.Select(p=>
            new RuleOption(p.Id,p.Title,p.Modes.ToArray(),current.Revision,p.CountsForRank)).ToArray();
    }
    public RoomRulesDto? Resolve(string mode,RoomRulesDto? requested)
    {
        if(requested?.Tuning!=null)throw new MatchException("server_owned_tuning");
        if(requested?.Profile==null && requested?.RequestedRevision!=null)throw new MatchException("invalid_rule_profile");
        if(requested?.Profile==null)return requested;
        Refresh();
        lock(gate)
        {
            if(invalid || !current.AllowRoomProfiles)throw new MatchException("profiles_disabled");
            // Never let a cached button select different rules under the same name.
            if(requested.RequestedRevision!=current.Revision)throw new MatchException("policy_changed");
            var preset=current.Presets.FirstOrDefault(p=>p.Id==requested.Profile && p.Modes.Contains(mode))
                ??throw new MatchException("unsupported_rule_profile");
            if(requested.NeedsDraft())throw new MatchException("conflicting_draft");
            var frozen=new MatchTuning(preset.Id,current.Revision,preset.Title,preset.Effects.ToArray(),preset.Clock,preset.CountsForRank);
            return RoomPolicy.Normalize(requested with {Tuning=frozen},new(preset.AdditionalBans,preset.BannedHeroes));
        }
    }
    public bool Allows(RoomRulesDto rules)
    {
        if(rules.Tuning==null)return rules.Profile==null;
        Refresh();
        lock(gate)return !invalid && current.AllowRoomProfiles && rules.Tuning.Revision==current.Revision &&
            current.Presets.Any(p=>p.Id==rules.Tuning.Id);
    }
}
