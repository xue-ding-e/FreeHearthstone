using System.Text;
using System.Text.Json;
using SoloStone.ClientSetup;

internal static class PersonalDeckChecks
{
    private static void Check(bool ok, string why) { if(!ok)throw new Exception(why); }
    internal static void Run(string root)
    {
        string home=Path.Combine(root,"中文用户名","玩家牌库");
        string code=DeckCodeText.Write(1,637,new[]{(467,2),(90749,1)},new[]{(99,1,90749)});
        string content="### 练习牌组\n# 描述\n"+code+"\n\n### 重复项\n"+code;
        var first=new PersonalDecks(home);
        Check(first.Read().Count==0 && !Directory.Exists(home),"first view must not insert presets");
        var saved=first.Import(content);
        Check(saved.Added==1 && saved.Repeated==1 && saved.Invalid==0,"dedup");
        var file=first.Read().Single();
        Check(file.Name=="练习牌组" && file.Data.CardCount==3 && file.Data.Sideboards.Count==1,"lossless sideboard");
        var other=new PersonalDecks(home);
        Check(other.Read().Single().Code==code,"new launcher or server cannot change personal data root");
        var state=other.Import("### broken\nAAE%%%=\ninvalid\n");
        Check(state.Added==0 && state.Invalid>=1 && other.Read().Single().Code==code,"bad input changed an existing card list");
        var export=other.ExportText();
        var restored=new PersonalDecks(Path.Combine(root,"restore"));
        Check(restored.Import(export).Added==1 && restored.Read().Single().Code==code,"export/reimport");
        var renamed=first.Rename(file.Id,"旧档新名字");
        Check(renamed.Code==file.Code && other.Read().Single().Name=="旧档新名字","rename preserved identity");
        Check(first.Import(export).Repeated==1 && first.Read().Single().Name=="旧档新名字","old backup overwrote a rename");
        string rotated=DeckCodeText.Write(2,637,new[]{(467,2)},null);
        Check(first.Import("### 另一个模式\n"+rotated).Added==1,"format identity collision");
        Check(first.Read().Count==2,"unrelated mode not kept");
        Check(Directory.GetFiles(home,"*.tmp").Length==0,"temporary files left behind");
        var archived=first.Archive(file.Id);
        Check(first.Read().Count==1 && File.Exists(archived) && File.ReadAllText(archived).Contains(code),"archive destroyed originals");
        var unknown=DeckCodeText.Write(1,637,new[]{(987654321,1)},null);
        Check(first.Import(unknown).Added==1 && first.Read().Any(d=>d.Code==unknown),"unknown dbf should still be backed up");
        Check(first.Import("AAEBAAAA\n"+Convert.ToBase64String(Convert.FromBase64String(code).Concat(new byte[]{1,2,3}).ToArray())).Added==0,
            "unconsumed trailing bytes must not pass a batch check");
        var importedFixture=Environment.GetEnvironmentVariable("HOU_DECK_FIXTURE");
        if(!string.IsNullOrWhiteSpace(importedFixture)){
            using var input=JsonDocument.Parse(File.ReadAllText(importedFixture));
            string lines=string.Join("\n",input.RootElement.GetProperty("decks").EnumerateArray().Select(row=>
                "### "+row.GetProperty("key").GetString()+"\n"+row.GetProperty("code").GetString()));
            var full=new PersonalDecks(Path.Combine(root,"full"));
            var many=full.Import(lines);
            Check(many.Added==16 && many.Repeated==1 && many.Invalid==0,"17 fixtures, 16 distinct codes");
            var before=full.Read().ToDictionary(d=>d.Id);
            var index=Environment.GetEnvironmentVariable("HOU_INDEX_TEST");
            if(!string.IsNullOrWhiteSpace(index)){
                using var lookup=File.OpenRead(index);
                var catalog=new CardLookup(lookup);
                if (Environment.GetEnvironmentVariable("HOU_WEAPON_DECK_FIXTURE") is { Length:>0 } testFile)
                {
                    var isolated=new PersonalDecks(Path.Combine(root,"weapon-contrast"));
                    var receipt=isolated.Import(PersonalDecks.ReadText(testFile));
                    Check(receipt.Added==2 && receipt.Invalid==0 && isolated.Read().All(d=>
                        d.Data.CardCount==30 && d.Data.Format==1 && catalog.Pending(d.Data)==0),
                        "two optional control decks must pass the packaged Wild index");
                    Console.WriteLine("PASS opt-in controls: desktop bulk import, 2 legal Wild catalogs, 0 pending entries");
                }
                Check(before.Count==16 && before.Values.All(d=>catalog.Pending(d.Data)==0),
                    "all 17 original entries, including the 40+6 deck, pass the desktop card index");
                Check(catalog.Available("TTN_922") && catalog.Available("BOT_914") && !catalog.Available("HERO_03bg") &&
                    catalog.Available("CORE_ICC_910") && !catalog.Available("CORE_ICC_221") && !catalog.Available("TOY_330t97"),
                    "independent printings allow collection requests, aliases and components do not");
                foreach (var codeToCheck in new[] { KingsbaneFixture.Code, KingsbaneFixture.HistoricalCode })
                {
                    var entire = DeckCodeText.TryDecode(codeToCheck, true)!;
                    Check(entire.CardCount == 40 && entire.Sideboards.Count == 3 && catalog.Pending(entire) == 0 &&
                        !catalog.Entries(entire).Any(text => text.StartsWith("[")), "40+3 printings pass the desktop index");
                }
                if(Environment.GetEnvironmentVariable("FREE_TEST_DECK") is { Length: >0 } testCode)
                {
                    var user=DeckCodeText.TryDecode(testCode,true)!;
                    Check(user.Hero==121643 && catalog.ClassName(user.Hero)=="潜行者" && user.CardCount==30 && catalog.Pending(user)==0 &&
                        catalog.Entries(user).Any(line=>line.Contains("换挡漂移")),"reported portrait and 30 cards");
                }
                foreach(var deck in before.Values)
                {
                    Check(catalog.ClassName(deck.Data.Hero)!="未知职业","hero mapping");
                    Check(!catalog.Entries(deck.Data).Any(p=>p.Contains("未知 DBF")),"card/sides mapping");
                    Check(catalog.Pending(deck.Data)==0 && !catalog.Entries(deck.Data).Any(line=>line.StartsWith("[")),
                        "complete deck still shows pending cards");
                }
                const int modular = 102983, firstModule = 104949, secondModule = 104951, art = 110446;
                string Modular(params int[] picks) => DeckCodeText.Write(1, 637, new[] { (modular, 1) },
                    picks.Select(pick => (pick, 1, modular)));
                Check(catalog.Pending(DeckCodeText.TryDecode(Modular(firstModule, art, secondModule), true)!) == 0,
                    "two distinct modules and one art in any order");
                foreach (string bad in new[] { Modular(), Modular(firstModule, secondModule),
                    Modular(firstModule, firstModule, art), Modular(firstModule, art, art), Modular(firstModule, secondModule, 315),
                    DeckCodeText.Write(1, 637, new[] { (firstModule, 1) }),
                    DeckCodeText.Write(1, 637, new[] { (315, 1) }, new[] { (firstModule, 1, modular) }),
                    DeckCodeText.Write(1, 637, new[] { (90749, 1) }, new[] { (firstModule, 1, 90749), (315, 2, 90749) }),
                    DeckCodeText.Write(2, 637, new[] { (modular, 1) }, new[] { (firstModule, 1, modular), (secondModule, 1, modular), (art, 1, modular) }),
                    unknown })
                {
                    var invalid = DeckCodeText.TryDecode(bad, true)!;
                    var reasons = catalog.Entries(invalid).Where(line => line.StartsWith("[")).ToArray();
                    Check(catalog.Pending(invalid) > 0 && reasons.Length > 0 &&
                        reasons.Sum(line => int.Parse(line.Split("] ")[1].Split(' ')[0])) == catalog.Pending(invalid),
                        "each invalid copy has a reason, including unbound, duplicated or misplaced components");
                }
                Console.WriteLine("PASS desktop card gate: 16 distinct decks, 40+3 originals/reprints, 40+6, module ownership and invalid picks");
                string linked=Path.Combine(root,"profiles");
                string slot=Path.Combine(linked,Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(slot);
                string game=Path.Combine(slot,"profile.xml");
                File.WriteAllText(game,"<LocalProfileData><CustomDecks><D><Name>自建</Name><Hero>HERO_08</Hero><Format>Wild</Format><Cards><Card><Id>CS2_008</Id></Card></Cards></D><D><PlayTemplate>prefilled</PlayTemplate></D></CustomDecks></LocalProfileData>");
                string initial=File.ReadAllText(game);
                var scan=catalog.ExtractProfiles(linked);
                Check(scan.Text.Contains("自建") && scan.Skipped==1 && initial==File.ReadAllText(game),"local-only scan leaves profile unchanged");
                var mixed=initial.Replace("<Cards>","<Cards><string>CS2_013</string>");
                File.WriteAllText(game,mixed);
                var converted=new PersonalDecks(Path.Combine(root,"mixed-generation"));
                Check(converted.Import(catalog.ExtractProfiles(linked).Text).Added==1 &&
                    converted.Read().Single().Data.CardCount==2,"legacy and current XML rows must survive together");
                File.WriteAllText(game,mixed.Replace("<string>CS2_013</string>","<unknown/>"));
                Check(catalog.ExtractProfiles(linked) is { Text.Length:0, Skipped:2 },"malformed card cannot silently shorten a deck");
                File.WriteAllText(game,"<!DOCTYPE ex [<!ENTITY test 'bad'>]><ex>&test;</ex>");
                Check(catalog.ExtractProfiles(linked).Skipped==1,"refuse DTD");
                Console.WriteLine("PASS known card IDs and hero classes, profile read only, skip generated decks, XML boundaries");
            }
            Check(before.Values.Count(d=>d.Data.CardCount==40 && d.Data.Sideboards.Sum(x=>x.qty)==6)==1,
                "40+6 must survive import");
            var same=new PersonalDecks(Path.Combine(root,"roundtrip"));
            Check(same.Import(full.ExportText()).Added==16 && same.Read().All(d=>before[d.Id].Code==d.Code),
                "every raw code survives export without conversion");
            Console.WriteLine("PASS 17 owned records, 16 distinct codes, exact deckstring round trip, 40+6 preserved");
        }
        Console.WriteLine("PASS personal library: empty, separate from test catalog, safe merge, backup, rename, archive and unknown DBFs");
    }
}
