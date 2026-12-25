#if QUICK_PLAY
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace SoloStone.ClientSetup;

// Content keys are computed from a normalized list. The original deckstring is retained,
// including unknown DBFs, the original hero printing and alternate sideboard ordering.
// No server address, installation version or room identifier participates in the path.
internal sealed class PersonalDecks
{
    public const int Limit = 1000;
    private const int MaxInput = 2097152;
    private static readonly UTF8Encoding Utf8 = new(false,true);
    private readonly string home;
    internal PersonalDecks(string folder) { home = Path.GetFullPath(folder); }
    internal static PersonalDecks Current => new(Path.Combine(Environment.GetFolderPath(
        Environment.SpecialFolder.LocalApplicationData),"SoloStoneMatchLab","PersonalDecks","v1"));
    internal sealed class Saved
    {
        public string Name = "", Code = "", Id = "";
        public DeckCodeData Data = null!;
    }
    internal sealed class Receipt
    {
        public int Added, Repeated, Invalid;
        public string Summary => "已保存 " + Added + " 套，重复 " + Repeated + " 套，未保存 " + Invalid + " 条。";
    }
    private string PathFor(string id)
    {
        if (id.Length != 64 || !id.All(c => c is >= 'a' and <= 'f' or >= '0' and <= '9')) throw new InvalidDataException();
        return Path.Combine(home,id+".deck");
    }
    private static string Title(string? title)
    {
        string value = (title ?? "").Trim();
        if (value.Length > 48) value = value.Substring(0,char.IsHighSurrogate(value[47])?47:48).Trim();
        if(value.Any(char.IsControl)) throw new InvalidDataException("bad_title");
        return value;
    }
    private static Saved Parse(string raw,string? title)
    {
        string code=raw.Trim().Trim('`').Trim();
        var data = DeckCodeText.TryDecode(code,true);
        if (data == null || data.Cards.Sum(row=>(long)row.qty) is <1 or >40 ||
            data.Sideboards.Sum(row=>(long)row.qty)>24 || data.Sideboards.Any(p=>!data.Cards.Any(c=>c.dbId==p.owner)))
            throw new InvalidDataException("bad_deck");
        var main = data.Cards.GroupBy(p=>p.dbId).OrderBy(g=>g.Key).Select(g=>(g.Key,g.Sum(p=>p.qty)));
        var boards = data.Sideboards.GroupBy(p=>(p.owner,p.dbId)).OrderBy(g=>g.Key.owner).ThenBy(g=>g.Key.dbId)
            .Select(g=>(g.Key.dbId,g.Sum(p=>p.qty),g.Key.owner));
        string canonical=DeckCodeText.Write(data.Format,data.Hero,main,boards);
        using var sha = SHA256.Create();
        string key=BitConverter.ToString(sha.ComputeHash(Utf8.GetBytes(canonical))).Replace("-","").ToLowerInvariant();
        string name=Title(title);
        return new Saved { Name=name.Length>0?name:"导入套牌 · "+key.Substring(0,6), Code=code, Id=key, Data=data };
    }
    internal static string ReadText(string file,int maximum=MaxInput)
    {
        var info=new FileInfo(file);
        BundleInstall.RequireOrdinaryPath(info.DirectoryName!);
        if(!info.Exists || info.Length>maximum || (info.Attributes & FileAttributes.ReparsePoint)!=0)throw new InvalidDataException();
        using var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(stream.Length>maximum)throw new InvalidDataException();
        using var reader=new StreamReader(stream,Utf8,true);
        return reader.ReadToEnd();
    }
    internal Saved Get(string id)
    {
        string[] lines=ReadText(PathFor(id),4096).Replace("\r","").TrimEnd('\n').Split('\n');
        if(lines.Length!=2 || !lines[0].StartsWith("### ",StringComparison.Ordinal))throw new InvalidDataException("bad_header");
        var value=Parse(lines[1],lines[0].Substring(4));
        return value.Id==id ? value : throw new InvalidDataException("bad_identifier");
    }
    internal List<Saved> Read(Action? failed=null)
    {
        var rows=new List<Saved>();
        BundleInstall.RequireOrdinaryPath(home);
        if(!Directory.Exists(home))return rows;
        foreach(string file in Directory.EnumerateFiles(home,"*.deck").Take(Limit+1))
        {
            if(rows.Count==Limit){failed?.Invoke();break;}
            try{rows.Add(Get(Path.GetFileNameWithoutExtension(file)));}
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException){failed?.Invoke();}
        }
        return rows.OrderBy(x=>x.Name,StringComparer.OrdinalIgnoreCase).ThenBy(x=>x.Id,StringComparer.Ordinal).ToList();
    }
    private static string Text(Saved item) => "### "+item.Name+"\r\n"+item.Code+"\r\n";
    private void Store(Saved item,bool rename)
    {
        BundleInstall.RequireOrdinaryPath(home);
        Directory.CreateDirectory(home);
        BundleInstall.RequireOrdinaryPath(home);
        string path=PathFor(item.Id);
        string temp=Path.Combine(home,Guid.NewGuid().ToString("N")+".tmp");
        try
        {
            byte[] data=Utf8.GetBytes(Text(item));
            using(var writer=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            { writer.Write(data,0,data.Length);writer.Flush(true); }
            if(!rename) File.Move(temp,path);
            else
            {
                Get(item.Id);
                File.Replace(temp,path,ArchivePath(item.Id));
            }
        }
        finally{if(File.Exists(temp))File.Delete(temp);}
    }
    private string ArchivePath(string id)
    {
        string folder=Path.Combine(home,"archive");
        BundleInstall.RequireOrdinaryPath(folder);
        Directory.CreateDirectory(folder);
        BundleInstall.RequireOrdinaryPath(folder);
        return Path.Combine(folder,DateTime.UtcNow.ToString("yyyyMMdd-HHmmss",CultureInfo.InvariantCulture)+"-"+id.Substring(0,12)+"-"+Guid.NewGuid().ToString("N").Substring(0,9)+".txt");
    }
    internal string Archive(string id)
    {
        Get(id);
        string path=ArchivePath(id);
        File.Move(PathFor(id),path);
        return path;
    }
    internal Saved Rename(string id,string title)
    {
        var deck=Get(id);
        deck.Name=Title(title);
        if(deck.Name.Length==0)throw new InvalidDataException();
        Store(deck,true);
        return deck;
    }
    internal Receipt Import(string text)
    {
        if(string.IsNullOrWhiteSpace(text) || text.Length>MaxInput)throw new InvalidDataException("no_deck_codes");
        var report=new Receipt();
        BundleInstall.RequireOrdinaryPath(home);
        int count=Directory.Exists(home)?Directory.EnumerateFiles(home,"*.deck").Take(Limit).Count():0;
        var staged=new List<Saved>();
        string title="";
        foreach(string line in text.Replace("\r","").Split('\n'))
        {
            string value=line.Trim().TrimStart('\uFEFF');
            if(value.Length==0)continue;
            if(value.StartsWith("###",StringComparison.Ordinal)){title=value.TrimStart('#').Trim();continue;}
            if(value.StartsWith("#",StringComparison.Ordinal) || value.StartsWith("```",StringComparison.Ordinal))continue;
            try
            {
                var item=Parse(value,title);
                if(staged.Count>=Limit) {report.Invalid++;continue;}
                staged.Add(item);
            }
            catch(Exception e) when(e is InvalidDataException or OverflowException or FormatException or ArgumentException)
            { report.Invalid++; }
            finally { title=""; }
        }
        foreach(var item in staged)
        {
            var path=PathFor(item.Id);
            try
            {
                if(File.Exists(path)){Get(item.Id);report.Repeated++;continue;}
                if(count>=Limit){report.Invalid++;continue;}
                Store(item,false);
                count++;report.Added++;
            }
            catch(Exception ex) when(ex is IOException or InvalidDataException or UnauthorizedAccessException) {report.Invalid++;}
        }
        if(staged.Count==0&&report.Invalid==0) report.Invalid++;
        return report;
    }
    internal string ExportText()
    {
        int failed=0;
        var all=Read(()=>failed++);
        if(failed!=0)throw new InvalidDataException("unreadable_entries");
        return string.Join("\r\n",all.Select(Text));
    }
    internal static void SaveText(string file,string contents)
    {
        if(string.IsNullOrEmpty(contents))throw new InvalidDataException("empty_collection");
        BundleInstall.RequireOrdinaryPath(Path.GetDirectoryName(Path.GetFullPath(file))!);
        using var stream=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None);
        using var writer=new StreamWriter(stream,new UTF8Encoding(true));
        writer.Write(contents);
    }
}

internal sealed class CardLookup
{
    private readonly Dictionary<int,string[]> rows=new();
    private readonly Dictionary<string,int> dbfs=new(StringComparer.Ordinal);
    internal string Meta { get; }
    internal CardLookup(Stream source)
    {
        using var input=new StreamReader(source,new UTF8Encoding(false,true));
        var header=input.ReadLine()?.Split('\t');
        if(header==null||header.Length!=2||header[0]!="arena-card-index-v1")throw new InvalidDataException();
        Meta=header[1];
        while(input.ReadLine() is string row)
        {
            var fields=row.Split('\t');
            if(fields.Length!=6 || !int.TryParse(fields[0],out int dbf)||dbf<=0||!int.TryParse(fields[4],out _))throw new InvalidDataException();
            rows.Add(dbf,fields);
            dbfs.Add(fields[1],dbf);
        }
    }
    // The game still checks the local craft ledger and requires confirmation. Combat
    // capability is not a prerequisite for a player to request a collection copy.
    internal bool Available(string id)=>dbfs.TryGetValue(id,out var dbf) && (Bits(dbf)&(32|64|128|256))==32;
    private int Number(string key) => dbfs.TryGetValue(key,out var n)?n:throw new InvalidDataException("unknown_card");
    private int Bits(int db) => rows.TryGetValue(db,out var row)?int.Parse(row[4],CultureInfo.InvariantCulture):0;
    private string Card(int db) => rows.TryGetValue(db,out var r)?r[5]+" · "+r[1]:"未知 DBF "+db;
    internal string ClassName(int db)=>rows.TryGetValue(db,out var r)?r[2] switch
    {
        "DEATHKNIGHT"=>"死亡骑士","DEMONHUNTER"=>"恶魔猎手","DRUID"=>"德鲁伊","HUNTER"=>"猎人",
        "ROGUE"=>"潜行者","MAGE"=>"法师","PALADIN"=>"圣骑士","PRIEST"=>"牧师","SHAMAN"=>"萨满",
        "WARLOCK"=>"术士","WARRIOR"=>"战士",_=>"其他职业"
    }:"未知职业";
    private string Reason(int card,int format,int owner=0)
    {
        if (!rows.ContainsKey(card))return "未知编号";
        if ((Bits(card)&64)!=0)return "英雄外观不能作为套牌卡牌";
        if ((Bits(card)&256)!=0)return "此印刷版本效果有差异";
        if (owner!=0 && (Bits(owner)&16)==0)return "副牌未支持";
        int allowed = format==1?2:format==2?1:0;
        if ((Bits(card)&(allowed|(owner==0?4:0)))!=0)return "";
        if (allowed==0) return "模式未支持";
        return (Bits(card)&8)==0 ? ((Bits(card)&32)!=0 ? "可收藏，卡效待补" : "尚未实现") : "池外";
    }
    internal int Pending(DeckCodeData data)
    {
        return ((Bits(data.Hero)&64)==0?1:0)
            +data.Cards.Where(r=>Reason(r.dbId,data.Format).Length!=0).Sum(r=>r.qty)
            +data.Sideboards.Where(b=>Reason(b.dbId,data.Format,b.owner).Length!=0).Sum(b=>b.qty);
    }
    internal IEnumerable<string> Entries(DeckCodeData data)
    {
        string Line(int card,int count,int owner=0)
        {
            string reason=Reason(card,data.Format,owner);
            return (reason.Length==0?"":"["+reason+"] ")+count+" × "+Card(card);
        }
        if ((Bits(data.Hero)&64)==0)yield return "[英雄编号无法识别] "+Card(data.Hero);
        foreach(var row in data.Cards)yield return Line(row.dbId,row.qty);
        foreach(var group in data.Sideboards.GroupBy(x=>x.owner))
        {
            yield return "备选 · "+Card(group.Key);
            foreach(var part in group)yield return Line(part.dbId,part.qty,group.Key);
        }
    }
    // Current account only. The operator cannot supply a path, request saves through the
    // network or see hidden information. A user must explicitly request this local scan.
    internal (string Text,int Skipped) ExtractProfiles(string folder)
    {
        BundleInstall.RequireOrdinaryPath(folder);
        if(!Directory.Exists(folder))return ("",0);
        var output=new StringBuilder();
        int skipped=0;
        foreach (string sub in Directory.EnumerateDirectories(folder).Take(20))
        {
            string file=Path.Combine(sub,"profile.xml");
            if(!Guid.TryParseExact(Path.GetFileName(sub),"N",out _)||!File.Exists(file))continue;
            try
            {
                BundleInstall.RequireOrdinaryPath(sub);
                string xml=PersonalDecks.ReadText(file,32*1024*1024);
                using var reader=XmlReader.Create(new StringReader(xml),new XmlReaderSettings
                    {DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=33554432});
                var root=XDocument.Load(reader).Root;
                var decks=root?.Element("CustomDecks");
                if(decks==null)continue;
                foreach (var deck in decks.Elements().Take(500))
                {
                    if (!string.IsNullOrEmpty((string?)deck.Element("PlayTemplate")) &&
                        (string?)deck.Element("PickedRecipe")!="true") {skipped++;continue;}
                    try
                    {
                        int format=(string?)deck.Element("Format") switch
                        { "Wild"=>1,"Classic"=>3,"Standard" or null or ""=>2,_=>throw new InvalidDataException("unknown_format") };
                        int hero=Number((string?)deck.Element("Hero")??"");
                        if ((string?)deck.Element("HeroSkin") is string selected &&
                            dbfs.TryGetValue(selected,out int cosmetic) && (Bits(cosmetic)&64)!=0 &&
                            (Bits(hero)&64)!=0 && rows[hero][2]==rows[cosmetic][2]) hero=cosmetic;
                        // LocalDeckCardContainer accepts both legacy <string> and premium
                        // <Card> entries. Reject an unknown row rather than extracting a
                        // shorter but valid-looking deck from the remaining elements.
                        int[] ReadCards(XElement owner)
                        {
                            var cards = owner.Elements("Cards").ToArray();
                            if(cards.Length!=1)throw new InvalidDataException("bad_cards");
                            return cards[0].Elements().Select(r=>Number(r.Name.ToString() switch
                            {
                                "string" when !r.HasElements => r.Value,
                                "Card" when r.Elements("Id").Count()==1 => r.Element("Id")!.Value,
                                _ => throw new InvalidDataException("bad_card")
                            })).ToArray();
                        }
                        var main=ReadCards(deck).Where(id=>(Bits(id)&4)==0).GroupBy(i=>i).Select(g=>(g.Key,g.Count())).ToArray();
                        if(main.Length==0){skipped++;continue;}
                        var side=(deck.Element("Sideboards")?.Elements()??Enumerable.Empty<XElement>()).SelectMany(b=>
                            ReadCards(b).GroupBy(i=>i).Select(g=>(g.Key,g.Count(),Number((string?)b.Element("Source")??""))));
                        string code=DeckCodeText.Write(format,hero,main,side);
                        string title=((string?)deck.Element("Name")??"").Replace('\t',' ').Replace('\r',' ').Replace('\n',' ');
                        output.AppendLine("### "+title).AppendLine(code);
                    }
                    catch(Exception e) when(e is InvalidDataException or FormatException or OverflowException or ArgumentException)
                    { skipped++; }
                }
            }
            catch(Exception e) when(e is IOException or UnauthorizedAccessException or ArgumentException or XmlException or InvalidDataException)
            {skipped++;}
        }
        return (output.ToString(),skipped);
    }
}
#endif
