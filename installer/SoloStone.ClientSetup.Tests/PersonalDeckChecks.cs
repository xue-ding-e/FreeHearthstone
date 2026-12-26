using System.Text;
using System.Text.Json;
using SoloStone.ClientSetup;

internal static class PersonalDeckChecks
{
    private static void Check(bool ok, string why) { if(!ok)throw new Exception(why); }
    internal static void Run(string root)
    {
        string[] selection = Enumerable.Range(0, 1001).Select(i => i.ToString("x64")).ToArray();
        foreach (var command in new[] { "book-delete", "book-export-selected" })
        {
            string Prefix(int n) => "@ui\t" + command + "\t" + string.Join("\t", selection.Take(n));
            foreach (int count in new[] { 1, 11, 12, 1000 })
                Check(PersonalDecks.AcceptUiLine(Prefix(count)), command + " full selection transport " + count);
            Check(!PersonalDecks.AcceptUiLine(Prefix(1001)) && !PersonalDecks.AcceptUiLine(Prefix(0)) &&
                !PersonalDecks.AcceptUiLine(Prefix(12) + "\tbad") && !PersonalDecks.AcceptUiLine(Prefix(10) + "\n"),
                "reject the entire invalid batch before dispatch");
        }
        Check(!PersonalDecks.AcceptUiLine("@ui\tconnect\t" + new string('a', 780)), "other UI limits unchanged");
        Console.WriteLine("PASS desktop selection protocol: 1, 11, 12 and 1000 decks, invalid and oversized batches refused");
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
        BulkAndOrderChecks(root);
        Console.WriteLine("PASS personal library: empty, separate from test catalog, safe merge, backup, rename, archive and unknown DBFs");
    }

    private static string BatchCode(int variant) => DeckCodeText.Write(1,637,new[]{(467,variant)},null);
    private static void Reject(Action action, string why)
    {
        try { action(); }
        catch (InvalidDataException) { return; }
        throw new Exception(why);
    }
    private static void NoTemps(string home, string why)
    {
        Check(Directory.GetFiles(home,"*.tmp",SearchOption.AllDirectories).Length==0,why);
    }
    private static void ImportNamed(PersonalDecks library, params string[] names)
    {
        var builder=new StringBuilder();
        for(int index=0;index<names.Length;index++)
            builder.Append("### ").Append(names[index]).Append('\n').Append(BatchCode(index+1)).Append('\n');
        var receipt=library.Import(builder.ToString());
        Check(receipt.Added==names.Length && receipt.Invalid==0 && receipt.Repeated==0,"fixture import: "+string.Join(",",names));
    }
    private static string[] OrderOf(PersonalDecks library) => library.Read().Select(row=>row.Name).ToArray();
    private static string ManifestPath(string home) => Path.Combine(home,"order.txt");
    private static string[] ManifestLines(string home) =>
        File.ReadAllLines(ManifestPath(home),Encoding.UTF8).Where(line=>line.Length>0).ToArray();
    private static void ExpectOrder(PersonalDecks library, string home, string[] names, string why)
    {
        Check(OrderOf(library).SequenceEqual(names),why+" (existing instance)");
        Check(OrderOf(new PersonalDecks(home)).SequenceEqual(names),why+" (new instance)");
        NoTemps(home,why+": temporary files left behind");
    }
    private static void BulkAndOrderChecks(string root)
    {
        // --- Bulk delete: recoverable archive moves, full validation before mutation, dedupe, re-import. ---
        string bulkHome=Path.Combine(root,"bulk-delete");
        var bulk=new PersonalDecks(bulkHome);
        ImportNamed(bulk,"Bulk Zero","Bulk One","Bulk Two","Bulk Three","Bulk Four");
        var loaded=bulk.Read();
        Check(loaded.Count==5 && !File.Exists(ManifestPath(bulkHome)),"bulk fixture changed the initial state");
        // Selected export: provided order, duplicates collapsed, unselected decks omitted, stale ids rejected.
        var picked=new[]{loaded[3].Id,loaded[1].Id,loaded[3].Id,loaded[4].Id};
        string selectedText=bulk.ExportText(picked);
        string expectedSelected=string.Join("\r\n",new[]{loaded[3],loaded[1],loaded[4]}.Select(row=>"### "+row.Name+"\r\n"+row.Code+"\r\n"));
        Check(selectedText==expectedSelected,"selected export must keep provided order once and omit unselected decks");
        var pickedBackup=new PersonalDecks(Path.Combine(root,"selected-export"));
        Check(pickedBackup.Import(selectedText).Added==3 &&
            pickedBackup.Read().Select(row=>row.Code).SequenceEqual(new[]{loaded[1].Code,loaded[3].Code,loaded[4].Code}),
            "selected export must round-trip through import");
        Reject(()=>bulk.ExportText(Array.Empty<string>()),"empty selected export accepted");
        Reject(()=>bulk.ExportText(new[]{loaded[1].Id,"not-an-id"}),"malformed id in selected export accepted");
        Reject(()=>bulk.ExportText(new[]{loaded[1].Id,new string('a',64)}),"unknown id in selected export accepted");
        var removing=loaded.Take(3).ToArray();
        int removed=bulk.DeleteMany(removing.Select(row=>row.Id).ToArray());
        Check(removed==3,"DeleteMany must return the number of decks removed");
        var left=bulk.Read();
        Check(left.Select(row=>row.Id).SequenceEqual(loaded.Skip(3).Select(row=>row.Id)),"batch delete removed the wrong decks");
        string archiveFolder=Path.Combine(bulkHome,"archive");
        foreach(var row in removing)
        {
            Check(!File.Exists(Path.Combine(bulkHome,row.Id+".deck")),"deleted deck file still active");
            string? copy=Directory.GetFiles(archiveFolder,"*.txt").FirstOrDefault(file=>File.ReadAllText(file).Contains(row.Code));
            Check(copy!=null,"archive copy missing original code");
            Check(File.ReadAllText(copy!).StartsWith("### "+row.Name+"\r\n",StringComparison.Ordinal),"archive copy lost the original title");
        }
        Check(Directory.GetFiles(archiveFolder,"*.txt").Length==3,"batch delete must archive exactly once per deck");
        Check(!File.Exists(ManifestPath(bulkHome)),"delete must not create a manifest for a library that never had one");
        NoTemps(bulkHome,"temporary files left after batch delete");
        // A deleted deck is re-imported from its untouched archive copy, not from test state.
        string restoreFrom=Directory.GetFiles(archiveFolder,"*.txt").Single(file=>File.ReadAllText(file).Contains("### "+removing[0].Name+"\r\n"));
        var reimported=bulk.Import(File.ReadAllText(restoreFrom));
        Check(reimported.Added==1 && reimported.Repeated==0,"deleted deck could not be re-imported from archive");
        var back=bulk.Read().Single(row=>row.Id==removing[0].Id);
        Check(back.Code==removing[0].Code && back.Name==removing[0].Name && bulk.Read().Count==3,"re-imported deck differs from its archive copy");
        // Moving a deck relative to itself is a no-op and must not create order.txt on a fresh library.
        string[] beforeSelf=bulk.Read().Select(row=>row.Id).ToArray();
        Check(bulk.Move(back.Id,back.Id,false)==beforeSelf.ToList().IndexOf(back.Id) &&
            bulk.Move(back.Id,back.Id,true)==beforeSelf.ToList().IndexOf(back.Id),"same-deck move returned the wrong position");
        Check(!File.Exists(ManifestPath(bulkHome)) && bulk.Read().Select(row=>row.Id).SequenceEqual(beforeSelf),"same-deck move must not write or create a manifest");
        NoTemps(bulkHome,"temporary files left after same-deck move");
        // Single Archive still works and leaves every earlier archive copy intact.
        string singleArchive=bulk.Archive(back.Id);
        Check(File.Exists(singleArchive) && File.ReadAllText(singleArchive).Contains(removing[0].Code),"single Archive lost the original code");
        Check(!bulk.Read().Any(row=>row.Id==back.Id) && bulk.Read().Count==2,"single Archive did not remove the active deck");
        Check(new[]{restoreFrom}.Concat(removing.Skip(1).Select(row=>Directory.GetFiles(archiveFolder,"*.txt").Single(file=>File.ReadAllText(file).StartsWith("### "+row.Name+"\r\n",StringComparison.Ordinal)))).All(File.Exists) &&
            Directory.GetFiles(archiveFolder,"*.txt").Length==4,"single Archive deleted or overwrote earlier archive copies");
        Console.WriteLine("PASS personal library batch delete: validate/dedupe first, archive keeps original code, re-import, selected export order");

        // --- Duplicate ids in one batch are removed and archived exactly once. ---
        string duplicateHome=Path.Combine(root,"bulk-duplicates");
        var duplicates=new PersonalDecks(duplicateHome);
        ImportNamed(duplicates,"Dup A","Dup B","Dup C");
        var dupRows=duplicates.Read();
        int duplicateRemoved=duplicates.DeleteMany(new[]{dupRows[0].Id,dupRows[0].Id,dupRows[2].Id,dupRows[0].Id});
        Check(duplicateRemoved==2 && duplicates.Read().Single().Id==dupRows[1].Id,"duplicate ids must be removed exactly once");
        Check(Directory.GetFiles(Path.Combine(duplicateHome,"archive"),"*.txt").Length==2,"duplicate ids archived more than once");
        NoTemps(duplicateHome,"temporary files left after duplicate batch");
        Console.WriteLine("PASS personal library batch delete: duplicate ids collapse to one archive move each");

        // --- Persistent order: moves, manifest tolerance, and rename/import/archive/delete interaction. ---
        string orderHome=Path.Combine(root,"order");
        var order=new PersonalDecks(orderHome);
        ImportNamed(order,"Alpha","Bravo","Charlie","Delta");
        var seed=order.Read().ToDictionary(row=>row.Name);
        string manifest=ManifestPath(orderHome);
        string ReadManifest() => File.ReadAllText(manifest,Encoding.UTF8);
        ExpectOrder(order,orderHome,new[]{"Alpha","Bravo","Charlie","Delta"},"default order must remain name then id");
        Check(!File.Exists(manifest),"no manifest may be written before a move");
        Check(order.Move(seed["Delta"].Id,seed["Alpha"].Id,false)==0,"move Delta before Alpha position");
        ExpectOrder(order,orderHome,new[]{"Delta","Alpha","Bravo","Charlie"},"move Delta before Alpha");
        Check(ManifestLines(orderHome).SequenceEqual(new[]{"Delta","Alpha","Bravo","Charlie"}.Select(name=>seed[name].Id)),"manifest after first move");
        var fresh=new PersonalDecks(orderHome);
        Check(fresh.Move(seed["Delta"].Id,seed["Charlie"].Id,true)==3,"move Delta after Charlie position");
        ExpectOrder(fresh,orderHome,new[]{"Alpha","Bravo","Charlie","Delta"},"move Delta after Charlie");
        Check(order.Move(seed["Charlie"].Id,seed["Bravo"].Id,false)==1,"move Charlie before Bravo position");
        ExpectOrder(order,orderHome,new[]{"Alpha","Charlie","Bravo","Delta"},"move Charlie before Bravo");
        Check(order.Move(seed["Alpha"].Id,seed["Bravo"].Id,true)==2,"move Alpha after Bravo position");
        ExpectOrder(order,orderHome,new[]{"Charlie","Bravo","Alpha","Delta"},"move Alpha after Bravo");
        var lines=ManifestLines(orderHome);
        Check(lines.Length==4 && lines.All(line=>line.Length==64 && line.All(c=>c is (>= 'a' and <= 'f' or >= '0' and <= '9'))),"manifest lines must be plain 64-hex ids");
        string exportedInOrder=order.ExportText();
        Check(exportedInOrder.StartsWith("### Charlie\r\n",StringComparison.Ordinal) &&
            exportedInOrder.IndexOf("### Bravo\r\n",StringComparison.Ordinal)>exportedInOrder.IndexOf("### Charlie\r\n",StringComparison.Ordinal) &&
            exportedInOrder.IndexOf("### Alpha\r\n",StringComparison.Ordinal)>exportedInOrder.IndexOf("### Bravo\r\n",StringComparison.Ordinal),
            "export-all must follow the saved order");
        // Same-deck move is a no-op: position, bytes and temporary files stay as they were.
        string savedManifest=ReadManifest();
        Check(order.Move(seed["Bravo"].Id,seed["Bravo"].Id,false)==1 && order.Move(seed["Bravo"].Id,seed["Bravo"].Id,true)==1,"same-deck move position");
        Check(ReadManifest()==savedManifest,"same-deck move rewrote the manifest");
        ExpectOrder(order,orderHome,new[]{"Charlie","Bravo","Alpha","Delta"},"same-deck move changed order");
        // Rename keeps identity and position and does not touch the manifest.
        var renamed=order.Rename(seed["Alpha"].Id,"Zulu");
        Check(renamed.Id==seed["Alpha"].Id && renamed.Code==seed["Alpha"].Code,"rename changed identity");
        ExpectOrder(order,orderHome,new[]{"Charlie","Bravo","Zulu","Delta"},"rename must preserve position");
        Check(ReadManifest()==savedManifest,"rename must not rewrite the manifest");
        // A new import lands at the end once a manifest exists, regardless of its alphabetical place.
        Check(order.Import("### Echo\n"+BatchCode(5)).Added==1,"append fixture import");
        ExpectOrder(order,orderHome,new[]{"Charlie","Bravo","Zulu","Delta","Echo"},"new import must land at the end when a manifest exists");
        Check(ReadManifest()==savedManifest,"import must not rewrite the manifest");
        var current=order.Read().ToDictionary(row=>row.Name);
        string stale=string.Concat(Enumerable.Repeat("0123456789abcdef",4));
        // Stale, malformed, blank, over/under-length and duplicate lines are dropped; a valid line is
        // still honoured amid junk, and every active deck remains visible.
        File.WriteAllText(manifest,
            stale+"\nnot-a-deck-id\n\n"+current["Delta"].Id.ToUpperInvariant()+"\r\n"+current["Bravo"].Id+"\n"+
            current["Delta"].Id+"\n"+new string('f',63)+"\n"+new string('f',65)+"\n",new UTF8Encoding(false));
        ExpectOrder(order,orderHome,new[]{"Delta","Bravo","Charlie","Echo","Zulu"},"stale, corrupt and duplicate manifest lines must be ignored");
        byte[] torn=Encoding.UTF8.GetBytes(current["Delta"].Id+"\n").Concat(new byte[]{0xC3,0x28,0x0A})
            .Concat(Encoding.UTF8.GetBytes(current["Bravo"].Id+"\n")).ToArray();
        File.WriteAllBytes(manifest,torn);
        ExpectOrder(order,orderHome,new[]{"Delta","Bravo","Charlie","Echo","Zulu"},"one invalid UTF-8 line must not discard the rest of the manifest");
        // Stale ids are tolerated on move and pruned by the rewritten full order.
        File.WriteAllText(manifest,stale+"\n"+current["Delta"].Id+"\n"+current["Bravo"].Id+"\n",new UTF8Encoding(false));
        Check(order.Move(current["Charlie"].Id,current["Delta"].Id,false)==0,"move Charlie before Delta with stale manifest ids");
        ExpectOrder(order,orderHome,new[]{"Charlie","Delta","Bravo","Echo","Zulu"},"move must tolerate and prune stale manifest ids");
        Check(ManifestLines(orderHome).SequenceEqual(new[]{"Charlie","Delta","Bravo","Echo","Zulu"}.Select(name=>current[name].Id)),"rewritten manifest must contain the full active order without stale ids");
        // More than Limit valid lines: only the first Limit ids participate; later ids are ignored, not fatal.
        var overlong=new StringBuilder();
        for(int index=0;index<PersonalDecks.Limit;index++) overlong.Append(index.ToString("x64")).Append('\n');
        overlong.Append(current["Delta"].Id).Append('\n');
        File.WriteAllText(manifest,overlong.ToString(),new UTF8Encoding(false));
        ExpectOrder(order,orderHome,new[]{"Bravo","Charlie","Delta","Echo","Zulu"},"manifest lines beyond the deck limit must be ignored");
        // An oversized manifest is ignored as a whole; the next move replaces it with a clean order.
        string oversize=string.Concat(Enumerable.Repeat(current["Delta"].Id+"\n",PersonalDecks.Limit*3));
        Check(Encoding.UTF8.GetByteCount(oversize)>128*1024,"oversize fixture too small");
        File.WriteAllText(manifest,oversize,new UTF8Encoding(false));
        ExpectOrder(order,orderHome,new[]{"Bravo","Charlie","Delta","Echo","Zulu"},"oversized manifest must be ignored without hiding decks");
        Check(order.Move(current["Echo"].Id,current["Bravo"].Id,false)==0,"move Echo before Bravo must replace an oversize manifest");
        ExpectOrder(order,orderHome,new[]{"Echo","Bravo","Charlie","Delta","Zulu"},"move must rewrite an oversize manifest with the full active order");
        Check(ManifestLines(orderHome).SequenceEqual(new[]{"Echo","Bravo","Charlie","Delta","Zulu"}.Select(name=>current[name].Id)),"clean manifest after oversize rewrite");
        // A UTF-8 BOM (for example from an external editor) is accepted like any other manifest.
        File.WriteAllText(manifest,string.Join("\n",new[]{"Echo","Bravo","Charlie","Delta","Zulu"}.Select(name=>current[name].Id))+"\n",new UTF8Encoding(true));
        ExpectOrder(order,orderHome,new[]{"Echo","Bravo","Charlie","Delta","Zulu"},"manifest with a UTF-8 BOM must keep the saved order");
        // Invalid batches and moves are rejected before touching decks, archives or the manifest.
        string manifestBeforeInvalid=ReadManifest();
        string[] filesBeforeInvalid=Directory.GetFiles(orderHome,"*.deck").OrderBy(path=>path,StringComparer.Ordinal)
            .Select(path=>Path.GetFileName(path)+"="+File.ReadAllText(path)).ToArray();
        string[] archivesBeforeInvalid=Directory.GetFiles(Path.Combine(orderHome,"archive")).OrderBy(path=>path,StringComparer.Ordinal).ToArray();
        string unknown=string.Concat(Enumerable.Repeat("deadbeef",8));
        Check(!File.Exists(Path.Combine(orderHome,unknown+".deck")),"unknown fixture id collides with an active deck");
        Reject(()=>order.DeleteMany(Array.Empty<string>()),"empty delete batch accepted");
        Reject(()=>order.DeleteMany(new[]{current["Bravo"].Id,"not-an-id"}),"malformed id accepted in batch");
        Reject(()=>order.DeleteMany(new[]{current["Bravo"].Id,unknown}),"unknown id accepted in batch");
        Reject(()=>order.DeleteMany(new[]{current["Bravo"].Id,"../escape"}),"path-like id accepted in batch");
        Reject(()=>order.DeleteMany(new[]{current["Bravo"].Id,null!}),"null id accepted in batch");
        Reject(()=>order.DeleteMany(Enumerable.Repeat(current["Bravo"].Id,PersonalDecks.Limit+1)),"over-limit duplicate batch accepted");
        Reject(()=>order.DeleteMany(Enumerable.Range(0,PersonalDecks.Limit+1).Select(index=>index.ToString("x64"))),"over-limit unknown batch accepted");
        Reject(()=>order.Archive("not-an-id"),"single archive accepted a malformed id");
        Reject(()=>order.Archive(unknown),"single archive accepted an unknown id");
        Reject(()=>order.Move("not-an-id",current["Delta"].Id,false),"move accepted a malformed id");
        Reject(()=>order.Move(current["Echo"].Id,"not-an-id",false),"move accepted a malformed target");
        Reject(()=>order.Move(current["Echo"].Id,unknown,true),"move accepted an unknown target");
        Reject(()=>order.Move(unknown,current["Delta"].Id,true),"move accepted an unknown id");
        Reject(()=>order.Move("../escape",current["Delta"].Id,true),"move accepted a path-like id");
        Check(ReadManifest()==manifestBeforeInvalid,"rejected batch or move changed the manifest");
        Check(Directory.GetFiles(orderHome,"*.deck").OrderBy(path=>path,StringComparer.Ordinal)
            .Select(path=>Path.GetFileName(path)+"="+File.ReadAllText(path)).SequenceEqual(filesBeforeInvalid),"rejected batch or move changed active decks");
        Check(Directory.GetFiles(Path.Combine(orderHome,"archive")).OrderBy(path=>path,StringComparer.Ordinal).SequenceEqual(archivesBeforeInvalid),"rejected batch or move added archive copies");
        ExpectOrder(order,orderHome,new[]{"Echo","Bravo","Charlie","Delta","Zulu"},"rejected operations changed the order");
        // Single Archive removes its id from the saved order and keeps the remaining positions.
        string zuluArchive=order.Archive(current["Zulu"].Id);
        Check(File.Exists(zuluArchive) && File.ReadAllText(zuluArchive).Contains(seed["Alpha"].Code),"single Archive must keep the original code");
        ExpectOrder(order,orderHome,new[]{"Echo","Bravo","Charlie","Delta"},"single Archive must remove the id from the manifest");
        Check(ManifestLines(orderHome).SequenceEqual(new[]{"Echo","Bravo","Charlie","Delta"}.Select(name=>current[name].Id)) &&
            !ReadManifest().Contains(current["Zulu"].Id),"archived id still present in the manifest");
        // Batch delete removes every id from the manifest and keeps the relative order of the rest.
        Check(order.DeleteMany(new[]{current["Bravo"].Id,current["Charlie"].Id,current["Bravo"].Id})==2,"manifest-aware batch delete count");
        ExpectOrder(order,orderHome,new[]{"Echo","Delta"},"batch delete must keep the relative order of remaining decks");
        Check(ManifestLines(orderHome).SequenceEqual(new[]{current["Echo"].Id,current["Delta"].Id}) &&
            !ReadManifest().Contains(current["Bravo"].Id) && !ReadManifest().Contains(current["Charlie"].Id),"batch delete must remove deleted ids from the manifest");
        Check(Directory.GetFiles(Path.Combine(orderHome,"archive"),"*.txt").Any(file=>File.ReadAllText(file).Contains("### Bravo\r\n")) &&
            Directory.GetFiles(Path.Combine(orderHome,"archive"),"*.txt").Any(file=>File.ReadAllText(file).Contains(current["Charlie"].Code)),"batch delete lost archive copies in an ordered library");
        // Deleting with a corrupt manifest still removes the id and repairs the manifest without reordering.
        File.WriteAllText(manifest,stale+"\n"+current["Echo"].Id+"\nnot-valid\n",new UTF8Encoding(false));
        Check(order.DeleteMany(new[]{current["Delta"].Id})==1,"delete with a corrupt manifest");
        ExpectOrder(order,orderHome,new[]{"Echo"},"delete repairs a corrupt manifest without reordering remaining decks");
        Check(ManifestLines(orderHome).SequenceEqual(new[]{current["Echo"].Id}),"corrupt manifest was not cleaned to the remaining order");
        // Deleting the last deck leaves an empty manifest; later imports still list normally.
        Check(order.DeleteMany(new[]{current["Echo"].Id})==1 && order.Read().Count==0,"deleting the last deck");
        Check(File.Exists(manifest) && ReadManifest().Length==0,"deleting every deck must clear the manifest instead of leaving stale ids");
        Check(order.Import("### Foxtrot\n"+BatchCode(6)).Added==1,"import after deleting everything");
        ExpectOrder(order,orderHome,new[]{"Foxtrot"},"empty manifest orders a later import normally");
        Console.WriteLine("PASS personal library order: before/after moves persist, same-deck no-op, stale/corrupt/oversize manifests ignored, rename/import/archive/delete keep order");

        // A non-file manifest (here a directory) is ignored by Read and refused by Move, never clobbered.
        string blockedHome=Path.Combine(root,"order-blocked");
        var blocked=new PersonalDecks(blockedHome);
        ImportNamed(blocked,"Blocked A","Blocked B");
        var blockedRows=blocked.Read().ToDictionary(row=>row.Name);
        Directory.CreateDirectory(ManifestPath(blockedHome));
        ExpectOrder(blocked,blockedHome,new[]{"Blocked A","Blocked B"},"a non-file manifest must be ignored without hiding decks");
        Reject(()=>blocked.Move(blockedRows["Blocked B"].Id,blockedRows["Blocked A"].Id,false),"move over a directory manifest accepted");
        Check(Directory.Exists(ManifestPath(blockedHome)) && blocked.Move(blockedRows["Blocked A"].Id,blockedRows["Blocked A"].Id,true)==0,"non-file manifest was clobbered by a rejected or same-deck move");
        NoTemps(blockedHome,"temporary files left after a non-file manifest was refused");
        Console.WriteLine("PASS personal library order: a non-file manifest is ignored on read and refused on move");

        // --- Mid-batch failures: genuine filesystem failures restore moved decks and leave the manifest. ---
        if(OperatingSystem.IsWindows())
        {
            string rollbackHome=Path.Combine(root,"rollback");
            var rollback=new PersonalDecks(rollbackHome);
            ImportNamed(rollback,"Rollback A","Rollback B","Rollback C");
            var rollbackSeed=rollback.Read().ToDictionary(row=>row.Name);
            string[] orderedIds={rollbackSeed["Rollback C"].Id,rollbackSeed["Rollback A"].Id,rollbackSeed["Rollback B"].Id};
            string rollbackManifest=ManifestPath(rollbackHome);
            rollback.Move(orderedIds[0],orderedIds[1],false);
            ExpectOrder(rollback,rollbackHome,new[]{"Rollback C","Rollback A","Rollback B"},"rollback fixture");
            string manifestText=File.ReadAllText(rollbackManifest);
            string rollbackArchive=Path.Combine(rollbackHome,"archive");
            // Hold the second deck open for reading only: validation can still read it, but the move
            // itself fails with a sharing violation after the first deck has already been moved.
            using(var held=File.Open(Path.Combine(rollbackHome,orderedIds[1]+".deck"),FileMode.Open,FileAccess.Read,FileShare.Read))
            {
                try{rollback.DeleteMany(orderedIds);throw new Exception("locked deck was moved");}
                catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){}
            }
            ExpectOrder(rollback,rollbackHome,new[]{"Rollback C","Rollback A","Rollback B"},"failed batch delete must roll back files already moved");
            Check(File.ReadAllText(rollbackManifest)==manifestText && Directory.GetFiles(rollbackArchive,"*.txt").Length==0,"failed batch delete left the manifest or archive changed");
            NoTemps(rollbackHome,"temporary files left after rolled-back batch delete");
            // A manifest that cannot be replaced fails after the files moved; those moves must roll back too.
            File.SetAttributes(rollbackManifest,FileAttributes.ReadOnly);
            try
            {
                try{rollback.DeleteMany(orderedIds);throw new Exception("read-only manifest was replaced");}
                catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){}
                Check(File.ReadAllText(rollbackManifest)==manifestText && rollback.Read().Count==3 &&
                    Directory.GetFiles(rollbackArchive,"*.txt").Length==0,"failed manifest cleanup did not roll back moved decks");
                NoTemps(rollbackHome,"temporary files left after manifest cleanup failure");
                try{rollback.Move(orderedIds[0],orderedIds[2],true);throw new Exception("move replaced a read-only manifest");}
                catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){}
                ExpectOrder(rollback,rollbackHome,new[]{"Rollback C","Rollback A","Rollback B"},"failed move must leave the order unchanged");
                Check(File.ReadAllText(rollbackManifest)==manifestText,"failed move changed the read-only manifest");
            }
            finally{File.SetAttributes(rollbackManifest,FileAttributes.Normal);}
            Console.WriteLine("PASS personal library rollback: sharing violation and manifest failure restore moved decks and leave no temporary files");
        }
    }
}
