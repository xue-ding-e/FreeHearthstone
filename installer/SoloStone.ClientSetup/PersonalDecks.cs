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
    // order.txt holds at most Limit deck ids (64 hex chars + newline each); 128 KiB leaves
    // generous room for a BOM/CRLF while still rejecting an oversized or unrelated file outright.
    private const int MaxOrder = 128 * 1024;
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
    private static bool IsDeckId(string value)
    {
        if(value.Length!=64)return false;
        foreach(char c in value)
            if(c is not (>= '0' and <= '9' or >= 'a' and <= 'f' or >= 'A' and <= 'F'))return false;
        return true;
    }
    // Accept one atomic selection of up to Limit IDs without raising any other UI limit.
    // This check runs before dispatch, including on the WinForms shell's redirected stdout.
    internal static bool AcceptUiLine(string line)
    {
        const string prefix = "@ui\t";
        if (string.IsNullOrEmpty(line) || !line.StartsWith(prefix, StringComparison.Ordinal) ||
            line.Length > prefix.Length + "book-export-selected".Length + Limit * 65 || line.IndexOfAny(new[] { '\r', '\n' }) >= 0)
            return false;
        if (line.StartsWith(prefix+"event\t",StringComparison.Ordinal) || line.StartsWith(prefix+"referee\t",StringComparison.Ordinal))
            return line.Length<=8196;
        if (!line.StartsWith(prefix + "book-delete\t", StringComparison.Ordinal) &&
            !line.StartsWith(prefix + "book-export-selected\t", StringComparison.Ordinal))
            return line.Length <= 768 && line != prefix + "book-delete" && line != prefix + "book-export-selected";
        string[] fields = line.Split('\t');
        return fields.Length is >= 3 and <= Limit + 2 && fields.Skip(2).All(IsDeckId);
    }
    private static List<Saved> Ordered(IEnumerable<Saved> rows,IReadOnlyList<string> order)
    {
        var remaining=rows.ToDictionary(x=>x.Id,StringComparer.Ordinal);
        var result=new List<Saved>(remaining.Count);
        foreach(string id in order)
        {
            if(!remaining.TryGetValue(id,out var listed))continue;
            result.Add(listed);
            remaining.Remove(id);
        }
        // Default order for everything not listed: existing users keep name/id ordering and new
        // imports land at the end once an order exists.
        result.AddRange(remaining.Values.OrderBy(x=>x.Name,StringComparer.OrdinalIgnoreCase).ThenBy(x=>x.Id,StringComparer.Ordinal));
        return result;
    }
    // order.txt is advisory: it only orders decks that are still active. Missing, stale,
    // duplicate or malformed lines are ignored one by one, and an unreadable, oversized, linked
    // or non-file manifest is ignored as a whole. Ordering state can never hide or delete a deck.
    private List<string> ReadOrder()
    {
        var ids=new List<string>();
        try
        {
            BundleInstall.RequireOrdinaryPath(home);
            var info=new FileInfo(Path.Combine(home,"order.txt"));
            if(!info.Exists || info.Length>MaxOrder || (info.Attributes & FileAttributes.ReparsePoint)!=0)return ids;
            // Lenient UTF-8 decoding so one damaged line is skipped instead of losing the whole order.
            using var stream=new FileStream(info.FullName,FileMode.Open,FileAccess.Read,FileShare.Read);
            if(stream.Length>MaxOrder)return ids;
            using var reader=new StreamReader(stream,new UTF8Encoding(false,false),true);
            var seen=new HashSet<string>(StringComparer.Ordinal);
            while(ids.Count<Limit && reader.ReadLine() is string line)
            {
                string value=line.Trim();
                if(!IsDeckId(value))continue;
                value=value.ToLowerInvariant();
                if(seen.Add(value))ids.Add(value);
            }
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException or NotSupportedException)
        { ids.Clear(); }
        return ids;
    }
    // Rewrites the complete persisted order: listed active decks first, then any unlisted deck in
    // the default name/id order. A same-folder temporary file is flushed to disk and then swapped
    // in by rename, so a crash leaves either the previous or the new manifest, never a partial
    // one; the temporary file is removed on every failure path and never matches "*.deck".
    private void WriteOrder(IReadOnlyList<string> ids)
    {
        if(ids.Count>Limit)throw new InvalidDataException("bad_order");
        BundleInstall.RequireOrdinaryPath(home);
        Directory.CreateDirectory(home);
        BundleInstall.RequireOrdinaryPath(home);
        string path=Path.Combine(home,"order.txt");
        if(Directory.Exists(path))throw new InvalidDataException("bad_order");
        var existing=new FileInfo(path);
        // Never follow or overwrite a linked/redirected manifest: only an ordinary file may be replaced.
        if(existing.Exists && (existing.Attributes & FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("bad_order");
        string temp=Path.Combine(home,Guid.NewGuid().ToString("N")+".tmp");
        try
        {
            byte[] data=Utf8.GetBytes(ids.Count==0?"":string.Join("\n",ids)+"\n");
            using(var writer=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            { writer.Write(data,0,data.Length);writer.Flush(true); }
            // File.Move(overwrite) is unavailable on .NET Framework; Replace is atomic on Windows.
            if(File.Exists(path)) File.Replace(temp,path,null);
            else File.Move(temp,path);
        }
        finally{if(File.Exists(temp))File.Delete(temp);}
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
        // Saved user order first; active decks not listed (new imports, or everything while no
        // usable manifest exists) follow in the original name/id order.
        return Ordered(rows,ReadOrder());
    }
    // Moves an existing deck immediately before or after another existing deck in the full
    // persisted order and rewrites order.txt atomically. Stale manifest entries are dropped, decks
    // missing from the manifest first join in the default order, and moving a deck relative to
    // itself is a no-op that writes nothing. Returns the deck's new zero-based position.
    internal int Move(string id,string targetId,bool after)
    {
        if(id==null || targetId==null)throw new InvalidDataException("bad_identifier");
        PathFor(id);
        PathFor(targetId);
        Get(id);
        Get(targetId);
        var order=Read().Select(x=>x.Id).ToList();
        int current=order.IndexOf(id);
        if(current<0 || !order.Contains(targetId))throw new InvalidDataException("bad_target");
        if(id==targetId)return current;
        order.RemoveAt(current);
        int target=order.IndexOf(targetId);
        int position=after?target+1:target;
        order.Insert(position,id);
        WriteOrder(order);
        return position;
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
    // Validates and dedupes a deletion batch before any file is touched: a batch is 1..Limit
    // plain 64-hex ids, and every id must name a currently readable active deck. Unknown,
    // malformed, linked or unreadable entries reject the whole batch before anything moves.
    private List<string> PrepareDelete(IEnumerable<string> ids)
    {
        if(ids==null)throw new InvalidDataException("bad_ids");
        var requested=ids.ToList();
        if(requested.Count==0 || requested.Count>Limit)throw new InvalidDataException("bad_batch");
        var unique=new List<string>();
        var seen=new HashSet<string>(StringComparer.Ordinal);
        foreach(string? id in requested)
        {
            if(id==null)throw new InvalidDataException("bad_identifier");
            PathFor(id);
            if(seen.Add(id))unique.Add(id);
        }
        if(unique.Count==0 || unique.Count>Limit)throw new InvalidDataException("bad_batch");
        BundleInstall.RequireOrdinaryPath(home);
        foreach(string id in unique)Get(id);
        return unique;
    }
    // Deletion is a recoverable move of each validated .deck file into archive/ (bytes untouched,
    // so archive copies can be re-imported). Filesystem failures roll back every file already
    // moved by this call; order.txt is cleaned only after all moves succeed, and a failed cleanup
    // restores the moved decks as well. Existing archive files are never deleted or overwritten.
    private List<string> ArchiveValidated(IReadOnlyList<string> unique)
    {
        string folder=Path.Combine(home,"archive");
        BundleInstall.RequireOrdinaryPath(folder);
        Directory.CreateDirectory(folder);
        BundleInstall.RequireOrdinaryPath(folder);
        var moved=new List<(string Source,string Target)>();
        var archives=new List<string>();
        try
        {
            foreach(string id in unique)
            {
                string source=PathFor(id),target=ArchivePath(id);
                File.Move(source,target);
                moved.Add((source,target));
                archives.Add(target);
            }
            RemoveFromOrder(unique);
            return archives;
        }
        catch(Exception ex) when(ex is not OutOfMemoryException)
        {
            var restoreErrors=new List<Exception>();
            for(int i=moved.Count-1;i>=0;i--)
            {
                try{File.Move(moved[i].Target,moved[i].Source);}
                catch(Exception restore) when(restore is not OutOfMemoryException){restoreErrors.Add(restore);}
            }
            if(restoreErrors.Count==0)throw;
            throw new IOException("archive_rollback_incomplete",new AggregateException(new[]{ex}.Concat(restoreErrors)));
        }
    }
    // Deletion removes its ids from an existing ordinary order.txt without creating a manifest
    // for a library that never had one. A corrupt or oversized ordinary manifest is replaced
    // with the clean remaining order; a linked/directory manifest is left alone (and ignored).
    private void RemoveFromOrder(IReadOnlyCollection<string> removed)
    {
        string path=Path.Combine(home,"order.txt");
        var info=new FileInfo(path);
        if(!info.Exists)return;
        if(Directory.Exists(path) || (info.Attributes & FileAttributes.ReparsePoint)!=0)return;
        var remaining=Read().Where(x=>!removed.Contains(x.Id)).Select(x=>x.Id).ToList();
        WriteOrder(remaining);
    }
    internal int DeleteMany(IEnumerable<string> ids)
    {
        var unique=PrepareDelete(ids);
        return ArchiveValidated(unique).Count;
    }
    internal string Archive(string id)
    {
        if(id==null)throw new InvalidDataException("bad_identifier");
        var unique=PrepareDelete(new[]{id});
        return ArchiveValidated(unique)[0];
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
    // Exports the selected active decks in exactly the provided order (first occurrence wins).
    // Every id is validated before anything is returned so a stale selection never yields a
    // partial backup; unlisted decks are not included.
    internal string ExportText(IEnumerable<string> ids)
    {
        if(ids==null)throw new InvalidDataException("bad_ids");
        var requested=ids.ToList();
        if(requested.Count==0 || requested.Count>Limit)throw new InvalidDataException("bad_batch");
        var seen=new HashSet<string>(StringComparer.Ordinal);
        var selected=new List<Saved>();
        foreach(string? id in requested)
        {
            if(id==null)throw new InvalidDataException("bad_identifier");
            if(seen.Add(id))selected.Add(Get(id));
        }
        if(selected.Count==0)throw new InvalidDataException("empty_collection");
        return string.Join("\r\n",selected.Select(Text));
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

internal sealed partial class CardLookup
{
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
