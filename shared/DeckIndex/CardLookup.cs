#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace SoloStone.ClientSetup;

internal sealed partial class CardLookup
{
    internal const int Module = 512, Art = 1024;
    private const int Component = Module | Art;
    private const string CompositionError = "副牌需要两个不同的模块和一个外观";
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
            if(fields.Length!=6 || !int.TryParse(fields[0],out int dbf)||dbf<=0||!int.TryParse(fields[4],out int flags)
                || (flags & ~2047) != 0 || (flags & Component) == Component
                || (flags & Component) != 0 && (flags & ~Component) != 8)throw new InvalidDataException();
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
    internal static string PrintingReason(int flags, int format, bool sideboard = false)
    {
        if ((flags&64)!=0)return "英雄外观不能作为套牌卡牌";
        if ((flags&256)!=0)return "此印刷版本效果有差异";
        if ((flags&Component)!=0)return "只能用于对应主牌的模块或外观";
        int allowed = format==1?2:format==2?1:0;
        if (allowed==0) return "模式未支持";
        if ((flags&(allowed|(sideboard?0:4)))!=0)return "";
        return (flags&8)==0 ? ((flags&32)!=0 ? "可收藏，卡效待补" : "尚未实现") : "池外";
    }
    private bool IsModularOwner(int dbf) => rows.TryGetValue(dbf, out var row) && row[1] == "TOY_330";
    private bool CompleteComponents(DeckCodeData data, int owner)
    {
        if (data.Format != 1 || (Bits(owner) & (16|8|2)) != (16|8|2)
            || !data.Cards.Any(r => r.dbId == owner)) return false;
        var picks = data.Sideboards.Where(p => p.owner == owner).ToArray();
        return picks.Length == 3 && picks.All(p => p.qty == 1) && picks.Select(p => p.dbId).Distinct().Count() == 3 &&
            picks.Count(p => (Bits(p.dbId) & Component) == Module) == 2 &&
            picks.Count(p => (Bits(p.dbId) & Component) == Art) == 1;
    }
    private string Reason(DeckCodeData data, int card, int owner=0)
    {
        if (!rows.ContainsKey(card))return "未知编号";
        if (owner != 0)
        {
            if ((Bits(owner)&16)==0 || !data.Cards.Any(c => c.dbId == owner)) return "副牌归属无效";
            if (IsModularOwner(owner)) return CompleteComponents(data, owner) ? "" : CompositionError;
        }
        string reason = PrintingReason(Bits(card), data.Format, owner != 0);
        if (reason.Length != 0 || owner != 0 || (Bits(card)&16) == 0) return reason;
        if (IsModularOwner(card)) return CompleteComponents(data, card) ? "" : CompositionError;
        int slots = rows[card][1] == "JAIL_397" ? 1 : 3;
        return data.Sideboards.Where(r => r.owner == card).Sum(r => (long)r.qty) == slots ? "" : "副牌数量不符";
    }
    internal int Pending(DeckCodeData data)
    {
        return ((Bits(data.Hero)&64)==0?1:0)
            +data.Cards.Where(r=>Reason(data,r.dbId).Length!=0).Sum(r=>r.qty)
            +data.Sideboards.Where(b=>Reason(data,b.dbId,b.owner).Length!=0).Sum(b=>b.qty);
    }
    internal IEnumerable<string> Entries(DeckCodeData data)
    {
        string Line(int card,int count,int owner=0)
        {
            string reason=Reason(data,card,owner);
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
}
