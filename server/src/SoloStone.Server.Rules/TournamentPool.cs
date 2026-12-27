using System.Security.Cryptography;
using System.Text;
using SabberStoneCore.Model;
using SoloStone.Server.Core;
using SoloStone.Server.Core.Competition;
using SoloStone.Server.Protocol;

namespace SoloStone.Server.Rules;

// All tournament keys are resolved from the host's version of the card pool. A
// submitted deck's name, advertised contents and owner are never used as keys.
public sealed class TournamentPool
{
    private readonly RulesetCatalog rules;
    private readonly MatchMode mode;
    private readonly RoomRulesDto policy;
    private readonly Dictionary<int,string> canonical;
    private readonly Dictionary<string, PresetDto> presets = new(StringComparer.Ordinal);
    private readonly Dictionary<string,string> deckKeys = new(StringComparer.Ordinal);
    public IReadOnlyDictionary<Subject,string[]> Keys { get; }
    public IReadOnlyDictionary<string,PresetDto> Presets => presets;

    public TournamentPool(RulesetCatalog rules, MatchMode mode, RoomRulesDto policy)
    {
        this.rules = rules;
        this.mode = mode;
        this.policy = policy;
        var heroes = RulesetCatalog.Heroes(mode).Except(policy.BannedHeroes!).ToArray();
        var pool = heroes.SelectMany(h => RulesetCatalog.CardPool(mode,h,policy))
            .Where(c => c.Implemented).OrderBy(c => c.Id, StringComparer.Ordinal).DistinctBy(c => c.Identity).ToArray();
        canonical = pool.ToDictionary(c => c.Identity,c => c.Id);
        foreach (var item in rules.Eligible(mode,policy))
        {
            var key = Fingerprint(item);
            if (deckKeys.TryAdd(key,item.Id)) presets.Add(item.Id,item);
        }
        Keys = new Dictionary<Subject,string[]> {
            [Subject.Hero] = heroes, [Subject.Deck] = presets.Keys.ToArray(),
            [Subject.Card] = pool.Select(c => c.Id).ToArray(),
            [Subject.Pack] = pool.Select(c => c.Set.ToString()).Distinct().Order(StringComparer.Ordinal).ToArray()
        };
    }

    public IReadOnlyDictionary<Subject,string[]> Candidates(TournamentFormat format) =>
        format.Draft.Select(x=>x.Subject).Distinct().ToDictionary(k=>k,k=>Keys[k]);

    static string Fingerprint(PresetDto item)
    {
        string List(IEnumerable<string> ids) => string.Join(",",ids.Select(id=>Cards.FromId(id).Identity).Order());
        var side = item.Sideboards?.Select(kv => Cards.FromId(kv.Key).Identity+"="+List(kv.Value)).Order(StringComparer.Ordinal);
        var data = RulesetCatalog.BaseHeroId(item.HeroId)+"|"+List(item.Cards)+"|"+string.Join(";",side ?? Enumerable.Empty<string>());
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(data)));
    }

    public LineupDeck Inspect(PresetDto item,int side)
    {
        if(item.Cards is not {Count: >1 and <=40} || item.Cards.Any(id=>!GameSession.ValidId(id)) ||
            !GameSession.ValidId(item.HeroId) || item.Sideboards?.Count>4 ||
            item.Sideboards?.Any(x=>!GameSession.ValidId(x.Key)||x.Value is not {Length: >0 and <=3} ||
                x.Value.Any(id=>!GameSession.ValidId(id)))==true) throw new MatchException("invalid_deck");
        var player=RulesetCatalog.NormalizeSeat(DeckDraftEditor.Player(item));
        rules.ValidateDeck(mode,player);
        rules.CheckBans(mode,policy,player);
        var all=item.Cards.Concat(item.Sideboards?.Values.SelectMany(x=>x) ?? []).Select(id=>Cards.FromId(id)).ToArray();
        string fingerprint=Fingerprint(item);
        string key=deckKeys.GetValueOrDefault(fingerprint) ?? "build-"+fingerprint;
        return new(new(key,side.ToString(),fingerprint,true),player.HeroId,
            all.Select(c=>canonical.GetValueOrDefault(c.Identity)??c.Id).Distinct().ToArray(),
            all.Select(c=>c.Set.ToString()).Distinct().ToArray());
    }

    public static DraftChoice DeckLabel(string key,PresetDto deck)
    {
        var portrait=deck.PortraitId??deck.HeroId;
        return new(key,HeroNames.Chinese(deck.HeroId)+" · "+deck.Name,portrait,DisplayDbf(portrait));
    }
    public DraftChoice Deck(string key) => DeckLabel(key,presets[key]);
    public static int DisplayDbf(string id) => SabberStoneCore.Loader.ConstructedIds.Lookup(id)?.Dbf ??
        (Cards.TryFromId(id,out var card)?card.AssetId:0);
    private DraftChoice Choice(Subject kind, string key) => kind switch {
        Subject.Hero => new(key,HeroNames.Chinese(key),key,DisplayDbf(key)),
        Subject.Deck => Deck(key),
        Subject.Card => new(key,OfficialCatalog.Name(key)),
        _ => new(key,key)
    };

    public DraftPanel Panel(DraftView view, PhaseRule? current, bool actor)
    {
        var kind=current?.Subject;
        string[] Labels(Subject subject,string[] keys)=>keys.Select(k=>Choice(subject,k).Label).ToArray();
        var results=view.Resolved.Select(x=>new DraftResult(x.Number,x.Rule.Subject.ToString(),x.Rule.Intent.ToString(),
            Labels(x.Rule.Subject,x.One), Labels(x.Rule.Subject,x.Two), Labels(x.Rule.Subject,x.Supplements),
            x.OneAutomatic,x.TwoAutomatic)).ToArray();
        return new(view.Step,kind?.ToString()??"",current?.Intent.ToString()??"",current?.Count??0,
            actor&&view.MaySubmit,view.Submitted,
            actor&&kind!=null&&kind!=Subject.Card?view.Choices.Select(k=>Choice(kind.Value,k)).ToArray():[],
            results,current?.Actors.ToString()??"",current?.Collision.ToString()??"",current?.Timeout.ToString()??"",
            actor&&kind==Subject.Card?view.Choices:null);
    }

    // Only compact ids cross the network. Search and pagination use the same
    // local index on the referee console and both player entry points.
    private static readonly Lazy<Dictionary<SabberStoneCore.Enums.CardClass,string>> Classes=new(() =>
        RulesetCatalog.Heroes(MatchMode.WildCasual).ToDictionary(h=>Cards.FromId(h).Class,HeroNames.Chinese));
    public static DraftPanel Page(DraftPanel panel,string query,int page,int pageSize=24)
    {
        var words=query.Split(' ',StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        bool Match(DraftChoice c) => words.All(q=>q switch {
            "7+"=>c.Cost>=7,
            _ when q.StartsWith("费") && int.TryParse(q.AsSpan(1),out int cost) => c.Cost==cost,
            _=>new[]{c.Label,c.Key,c.Dbf.ToString(),c.Class,c.Set,c.Text}.Any(x=>x?.Contains(q,StringComparison.OrdinalIgnoreCase)==true)
        });
        DraftChoice Local(string key)
        {
            if(!Cards.TryFromId(key,out var c))return new(key,key);
            return new(key,OfficialCatalog.Name(key),key,c.AssetId,c.Cost,
                Classes.Value.GetValueOrDefault(c.Class)??"中立",c.Set.ToString(),c.Text);
        }
        var rows=(panel.Candidates==null ? panel.Choices.AsEnumerable() : panel.Candidates.Select(Local))
            .Where(Match).OrderBy(x=>x.Cost).ThenBy(x=>x.Label,StringComparer.Ordinal).ToArray();
        int at=Math.Clamp(page,0,Math.Max(0,(rows.Length-1)/pageSize));
        return panel with {Candidates=null,Choices=rows.Skip(at*pageSize).Take(pageSize).ToArray(),Total=rows.Length,Page=at};
    }
}

public static class TournamentFormats
{
    public static TournamentFormat Standard(bool teams, bool overtime = true) =>
        new(1,1,teams?"twin":"duel",teams?"双桌交换 · 2v2":"双局交换 · 1v1",
            new(teams?8:2,overtime?TiePolicy.PairedOvertime:TiePolicy.Draw,teams?8:2,180,60,
                SharedSelection:2,MirrorTeams:teams),[
                new(Subject.Hero,Intent.Ban,Actors.Alternating,2,30),
                new(Subject.Card,Intent.Ban,Actors.Simultaneous,1,40,Collision:Collision.Replace)
            ],1,BuildTimeout.Forfeit);

    private static string Time(int seconds) => seconds==0?"不限时":seconds+" 秒";
    public static string[] Describe(TournamentFormat f)
    {
        string Step(PhaseRule r)
        {
            string item=r.Subject switch {Subject.Card=>"卡牌",Subject.Hero=>"职业",Subject.Deck=>"套牌",_=>"扩展包"};
            string actors=r.Actors switch {Actors.Alternating=>r.First==1?"主队先手交替":"客队先手交替",
                Actors.One=>"主队",Actors.Two=>"客队",_=>"双方同时"};
            string collision=r.Actors==Actors.Simultaneous?r.Collision switch {Collision.Replace=>" · 冲突补足",
                Collision.Shared=>" · 可共享",_=>" · 重复合并"}:"";
            string timeout=r.Seconds==0?"":r.Timeout switch {TimeoutRule.Forfeit=>" · 超时判负",
                TimeoutRule.Pass=>" · 超时跳过",_=>" · 超时自动"};
            string control=r.Control==Control.Random?"系统随机":Time(r.Seconds)+timeout;
            return $"{actors}{(r.Intent==Intent.Ban?"禁用":"选用")}{item} ×{r.Count} · {control}{collision}";
        }
        return [..f.Draft.Select(Step),$"构筑 {f.DecksPerTeam} 套 · {Time(f.Series.BuildSeconds)}",
            $"逐人确认 · {Time(f.Series.ConfirmSeconds)}"];
    }
}
