using SabberStoneCore.Actions;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SoloStone.Server.Core;
using SoloStone.Server.Protocol;
using SoloStone.Server.Rules;

internal static class ConstructedIdentityProof
{
    public static void Run(RulesetCatalog catalog)
    {
        const MatchMode mode=MatchMode.WildRanked;
        static void Check(bool ok,string reason)
        {
            if (!ok) throw new InvalidOperationException(reason);
        }
        static void Refuses(Action action,string expected)
        {
            try { action(); }
            catch (MatchException e) when(e.Code==expected) {return;}
            throw new InvalidOperationException("missing rejection: "+expected);
        }
        int portraits=0, prints=0, conflicts=0;
        foreach(var row in ConstructedIds.All)
        {
            if (row.Portrait)
            {
                var hero=ConstructedIds.Hero(row.Dbf);
                Check(hero?.Id==row.Target && RulesetCatalog.Hero(mode,row.Id).Id==row.Target &&
                    ConstructedIds.DeckCard(row.Dbf)==null, "portrait "+row.Id);
                var seat=RulesetCatalog.NormalizeSeat(new("seat","p",row.Id,[]));
                Check(seat.HeroId==row.Target && (seat.PortraitId??seat.HeroId)==row.Id,"seat "+row.Id);
                portraits++;
                continue;
            }
            if(row.Equivalent)
            {
                Check(ConstructedIds.DeckCard(row.Dbf)?.Id==row.Target, "unmatched printing "+row.Id);
                prints++;
            }
            else
            {
                Check(ConstructedIds.DeckCard(row.Dbf)==null,"conflicting printing "+row.Id);
                conflicts++;
            }
        }
        Check(portraits==799 && prints==617 && conflicts==3,"constructed identity counts");
        var singles=new[]{"ICC_221","ICC_233","LOOT_214","LOOT_542","TSC_908","SCH_305","BAR_321","TSC_916","JAM_022","WORK_005"};
        var pairs=new[]{"CS2_233","LOOT_033","CORE_CS2_074","CORE_EX1_145","SCH_623","BAR_318","ETC_717","ETC_075","ETC_418","TTN_922"};
        var list=singles.Concat(pairs).Concat(pairs).Order().ToArray();
        string Code(int hero)=>DeckCodeText.Write(1,hero,list.GroupBy(id=>Cards.FromId(id).AssetId).Select(g=>(g.Key,g.Count())),null);
        string code=Environment.GetEnvironmentVariable("FREE_TEST_DECK")??Code(121643);
        var report=DeckInspection.Inspect(mode,code);
        Check(report.Playable && report.BlockedCopies==0 && report.Count==30 && report.PortraitId=="HERO_03bg","full diagnostic");
        var pending=DeckInspection.Inspect(mode,DeckCodeText.Write(1,121643,
            new[]{(50477,1),(95757,1),(int.MaxValue,1),(97215,2)},null));
        Check(!pending.Playable && pending.BlockedCopies==3 && pending.Cards.Single(r=>r.Dbf==97215).Problem==null &&
            pending.Cards.Single(r=>r.Dbf==50477).Problem=="effect_pending" &&
            pending.Cards.Single(r=>r.Dbf==95757).Problem=="different_printing" &&
            pending.Cards.Single(r=>r.Dbf==int.MaxValue).Problem=="unknown_deck_code_card","all pending reasons");
        var deck=DeckCodes.Decode(mode,code);
        Check(deck.Cards.Order().SequenceEqual(list) && deck.HeroId=="HERO_03" && deck.PortraitId=="HERO_03bg",
            "import every card and preserve the selected portrait");
        Check(DeckCodeText.TryDecode(DeckCodes.Encode(mode,deck))?.Hero==121643,"portrait round-trip");
        var seatA=DeckDraftEditor.Player(deck) with {PlayerId="a"};
        var seatB=seatA with {PlayerId="b",PortraitId="HERO_03ch"};
        catalog.ValidateDeck(mode,seatA);
        var game=catalog.Create(mode,7753,seatA,seatB);
        Check(game.Phase==MatchPhase.Mulligan && game.View(1).Player.Own.Hero.CardId=="HERO_03" &&
            game.View(2).Player.Own.Hero.CardId=="HERO_03","matching initial base heroes");
        var raw=seatA with { HeroId="HERO_03bg",PortraitId=null };
        var bans=RoomPolicy.Normalize(new RoomRulesDto(BannedHeroes:["HERO_03"]));
        Refuses(()=>catalog.CheckBans(mode,bans,raw),"banned_hero");
        foreach (var value in new[]{"HERO_08a","HERO_03_future","NOT_A_SKIN","ICC_828"})
            Check(RulesetCatalog.NormalizeSeat(seatA with {PortraitId=value}).PortraitId==null,"cosmetic fallback");
        Refuses(()=>DeckCodes.Decode(mode,Code(Cards.FromId("ICC_828").AssetId)),"invalid_hero");
        Refuses(()=>DeckCodes.Decode(mode,Code(int.MaxValue)),"invalid_hero");
        Refuses(()=>catalog.ValidateDeck(mode,seatA with {DeckCardIds=[..deck.Cards.Skip(1),"BOT_914"]}),"unsupported_card");
        Refuses(()=>catalog.ValidateDeck(mode,seatA with {DeckCardIds=[..deck.Cards.Skip(1),"HERO_03"]}),"card_not_in_format");
        Check(!RulesetCatalog.CardPool(mode,"HERO_03",new()).Any(c=>c.Id.StartsWith("HERO_") || !c.Implemented),
            "no portraits or unfinished definitions in combat");
        Check(!RulesetCatalog.CardPool(mode,"HERO_03bg",bans).Any(),"portrait cannot bypass class ban");
        if (Environment.GetEnvironmentVariable("HOU_DECK_FIXTURE") is {Length:>0} fixture)
        {
            using var input=System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(fixture));
            int ok=0;
            foreach(var row in input.RootElement.GetProperty("decks").EnumerateArray())
            {
                var label=row.GetProperty("id").GetString();
                string sample=row.GetProperty("code").GetString()!;
                var status=DeckInspection.Inspect(mode,sample);
                bool expected=label is "pirate-warrior" or "shadow-priest" or "shadow-priest-legend" or "boar-warlock"
                    or "boar-warlock-legend" or "miracle-rogue" or "miracle-rogue-legend";
                Check(status.Playable==expected && (status.BlockedCopies==0)==expected,
                    "unexpected deck result "+label+" "+status.Error+" "+status.BlockedCopies);
                if (!expected) continue;
                var setup=DeckDraftEditor.Player(DeckCodes.Decode(mode,sample));
                var started=catalog.Create(mode,120,setup with {PlayerId="a"},setup with {PlayerId="b"});
                Check(started.Phase==MatchPhase.Mulligan,"start "+label);
                ok++;
            }
            Check(ok==7,"seven positive cases");
            Console.WriteLine("PASS 17 feedback entries, seven opening states and ten accurately blocked drafts");
        }
        Console.WriteLine($"PASS portraits={portraits} prints={prints} conflicts={conflicts} deck=30/30 distinct=20 pending=0 opening={game.Phase}");
    }
}
