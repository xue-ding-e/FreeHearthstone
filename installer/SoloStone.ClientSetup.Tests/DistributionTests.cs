using System.Security.Cryptography;
using System.Text;
using SoloStone.ClientSetup;

static class DistributionTests
{
    private static void Check(bool value)
    {
        if (!value) throw new InvalidOperationException("distribution test failed");
    }
    private static void Check(bool value, string problem)
    {
        if (!value) throw new InvalidOperationException("distribution test failed: " + problem);
    }
    private static void Reject(Action action)
    {
        try { action(); }
        catch(Exception ex) when(ex is IOException or InvalidDataException or FormatException or CryptographicException){return;}
        throw new InvalidOperationException("accepted untrusted input");
    }
    internal static void Run()
    {
        PortableChecks.Run();
        var home=Directory.CreateTempSubdirectory("free-dist-").FullName;
        try
        {
            string root=Path.Combine(home,"解压目录"), app=Path.Combine(home,"用户");
            Directory.CreateDirectory(root);
            Check(ConnectionProfiles.Load(root,app).Selected.Mode=="offline");
            using var ec=ECDsa.Create(ECCurve.NamedCurves.nistP256);
            string pin=Convert.ToBase64String(ec.ExportSubjectPublicKeyInfo());
            File.WriteAllText(Path.Combine(root,"FreeHearthstone.servers.json"),
                $$"""[{"mode":"gateway","address":"https://Example.org/","boardPublicKey":"{{pin}}"}]""");
            var settings=ConnectionProfiles.Load(root,app);
            Check(settings.Selected.Mode=="offline" && settings.Selected.Address=="" && settings.Selected.Pin=="" &&
                settings.Presets.Single().Address=="example.org" && settings.AutomaticUpdates && !settings.Automation,
                "a fresh install must offer the gateway without requiring a ticket for first play");
            Reject(()=>settings.Choice("gateway","https://other.example",""));
            foreach(var bad in new[]{"http://a.org","https://@invalid.org","a.b:99999","a.org/-","wss://a.org?x","abc.example:0","127.0.0.1","a..net"})
                Reject(()=>ConnectionChoice.Site(bad));
            Check(settings.Choice("gateway","WSS://examPle.org:443/hs/play","").Pin==pin);
            Check(settings.Choice("gateway","https://test.example:18443",pin).Address=="test.example:18443");
            GatewayMemoryChecks.Run(home, settings, pin);
            foreach(var bad in new[]{"1:2","0.0.0.0:4567","192.0.2.1:0","192.0.2.1:65536","224.0.0.1:83","169.254.2.1:53"})
                Reject(()=>settings.Choice("join",bad,""));
            settings.Save(settings.Choice("join","203.0.113.1:17890",""),false,true);
            var next=ConnectionProfiles.Load(home,app);
            Check(next.Selected.Address=="203.0.113.1:17890" && !next.AutomaticUpdates && next.Automation && next.Selected.Pin=="");
            next.Save(next.Choice("offline","",""),true,false);
            Check(ConnectionProfiles.Load(root,app).Selected.Mode=="offline");
            // Data-driven preset sites: layered over packaged defaults, deletable (including defaults),
            // editable public keys, additions and removals persisted, selected choice kept safe.
            string defaultsRoot=Path.Combine(home,"defaults-root"), defaultsHome=Path.Combine(home,"defaults-home");
            Directory.CreateDirectory(defaultsRoot);
            using var ec2=ECDsa.Create(ECCurve.NamedCurves.nistP256);
            string pin2=Convert.ToBase64String(ec2.ExportSubjectPublicKeyInfo());
            File.WriteAllText(Path.Combine(defaultsRoot,"FreeHearthstone.servers.json"),
                $$"""[{"mode":"gateway","address":"hub.example","boardPublicKey":"{{pin}}"},{"mode":"gateway","address":"alt.example:18443","boardPublicKey":"{{pin2}}"}]""");
            var presets=ConnectionProfiles.Load(defaultsRoot,defaultsHome);
            Check(presets.Presets.Length==2 && presets.Builtin.Length==2 && presets.IsBuiltin("hub.example") &&
                !presets.IsBuiltin("custom.example") && presets.Selected.Mode=="offline" && presets.InstallMode=="portable");
            presets.Save(presets.Choice("gateway","hub.example",""),true,false);
            presets.RemovePreset("hub.example");
            Check(presets.Presets.Length==1 && presets.Presets[0].Address=="alt.example:18443" &&
                !presets.IsBuiltin("hub.example") && presets.IsBuiltin("alt.example:18443"));
            var afterRemove=ConnectionProfiles.Load(defaultsRoot,defaultsHome);
            Check(afterRemove.Presets.Length==1 && afterRemove.Presets[0].Address=="alt.example:18443" &&
                afterRemove.Selected.Address=="hub.example" && afterRemove.Selected.Mode=="gateway",
                "a deleted packaged preset returned on reload or broke the selected connection");
            Reject(()=>afterRemove.RemovePreset("hub.example"));
            Reject(()=>afterRemove.AddPreset("other.example",""));
            Reject(()=>afterRemove.AddPreset("other.example","not-a-pin"));
            Reject(()=>afterRemove.AddPreset("https://@bad.example",pin2));
            afterRemove.AddPreset("https://NEW.example/hs/play",pin2);
            Check(afterRemove.Presets.Length==2 && afterRemove.Presets[1].Address=="new.example" &&
                afterRemove.Presets[1].Pin==pin2 && !afterRemove.IsBuiltin("new.example"));
            afterRemove.AddPreset("alt.example:18443",pin);
            Check(afterRemove.Presets.Single(x=>x.Address=="alt.example:18443").Pin==pin && afterRemove.IsBuiltin("alt.example:18443"));
            afterRemove.AddPreset("new.example","");
            Check(afterRemove.Presets.Single(x=>x.Address=="new.example").Pin==pin2,"empty pin must keep the known key");
            var reloaded=ConnectionProfiles.Load(defaultsRoot,defaultsHome);
            Check(reloaded.Presets.Select(x=>x.Address).SequenceEqual(new[]{"alt.example:18443","new.example"}) &&
                reloaded.Presets[0].Pin==pin && reloaded.Presets[1].Pin==pin2,"preset additions or key override not persisted");
            reloaded.RestoreBuiltinPresets();
            Check(reloaded.Presets.Select(x=>x.Address).SequenceEqual(new[]{"hub.example","alt.example:18443","new.example"}) &&
                reloaded.Presets[0].Pin==pin && reloaded.Presets[1].Pin==pin2 && reloaded.Builtin.Length==2,
                "restoring builtins must restore packaged pins and keep user-added sites");
            reloaded.RemovePreset("new.example");
            Check(reloaded.Presets.Length==2 && reloaded.Notice=="");
            reloaded.SetInstallMode("installed");
            Check(ConnectionProfiles.Load(defaultsRoot,defaultsHome).InstallMode=="installed");
            reloaded.SetInstallMode("bogus");
            Check(reloaded.InstallMode=="portable" && ConnectionProfiles.Load(defaultsRoot,defaultsHome).InstallMode=="portable");
            // Old preference files (no preset lists, no install mode) still load with the packaged defaults.
            string legacy=Path.Combine(home,"legacy-home"); Directory.CreateDirectory(legacy);
            File.WriteAllText(Path.Combine(legacy,"preferences.v1.json"),
                "{\"automaticUpdates\":true,\"automation\":false,\"selected\":{\"mode\":\"gateway\",\"address\":\"alt.example:18443\",\"boardPublicKey\":\""+pin2+"\"}}");
            var old=ConnectionProfiles.Load(defaultsRoot,legacy);
            Check(old.Presets.Length==2 && old.InstallMode=="portable" && old.AutomaticUpdates &&
                old.Selected.Address=="alt.example:18443" && old.Notice=="","legacy preferences must keep working");
            // Invalid user entries are dropped with a notice; the saved selection is never discarded for them.
            File.WriteAllText(Path.Combine(legacy,"preferences.v1.json"),
                "{\"automaticUpdates\":true,\"automation\":false,\"installMode\":\"installed\",\"presets\":[{\"mode\":\"gateway\",\"address\":\"bad address\",\"boardPublicKey\":\""+pin+"\"},{\"mode\":\"gateway\",\"address\":\"good.example\",\"boardPublicKey\":\""+pin2+"\"}],\"removedPresets\":[\"alt.example:18443\",\"not a site\"],\"selected\":{\"mode\":\"gateway\",\"address\":\"alt.example:18443\",\"boardPublicKey\":\""+pin2+"\"}}");
            var tolerant=ConnectionProfiles.Load(defaultsRoot,legacy);
            Check(tolerant.Presets.Select(x=>x.Address).SequenceEqual(new[]{"hub.example","good.example"}) &&
                tolerant.InstallMode=="installed" && tolerant.Selected.Address=="alt.example:18443" &&
                tolerant.Selected.Pin==pin2 && tolerant.Notice.Length>0,"invalid custom presets must not reset the profile");
            var bytes=Encoding.ASCII.GetBytes("verified zip fixture");
            using var rsa=RSA.Create(3072);
            var body=$"FreeHearthstone/windows-x64/1\nplatform-v1.0.0-preview.10\n{bytes.Length}\n{Convert.ToHexStringLower(SHA256.HashData(bytes))}\n";
            string row=body+Convert.ToBase64String(rsa.SignData(Encoding.ASCII.GetBytes(body),HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1))+"\n";
            SignedUpdates Verify(string s)=>SignedUpdates.Verify(Encoding.ASCII.GetBytes(s),rsa.ExportParameters(false));
            var release=Verify(row);
            Check(release.NewerThan("platform-v1.0.0-preview.9") && !release.NewerThan("platform-v1.0.0-preview.10") &&
                !release.NewerThan("platform-v0.9.0"));
            Reject(()=>SignedUpdates.Verify(Encoding.ASCII.GetBytes(row)));
            Reject(()=>Verify(row.Replace("v1.","v2.")));
            Reject(()=>Verify(row+"\n"));
            Reject(()=>Verify(row.Replace("\n","\r\n")));
            Reject(()=>release.Address("malicious"));
            foreach(var site in new[]{"cnb","github"})
                Check(SignedUpdates.AllowedAsset(site,new Uri(release.Address(site))));
            foreach(var bad in new[]{"https://cnb.cool.test.org/file","http://cnb.cool/file","https://user@cnb.cool/","https://127.0.0.1/","https://cnb.cool:1234/"})
                Check(!SignedUpdates.AllowedAsset("cnb",new Uri(bad)));
            string output=Path.Combine(home,"file.zip");
            void Receive(byte[] data,CancellationToken ct=default)=>release.Receive(new MemoryStream(data),output,new Progress<int>(),ct).GetAwaiter().GetResult();
            Reject(()=>Receive(bytes[..^1]));
            Reject(()=>Receive([..bytes,0]));
            Reject(()=>Receive(bytes.Reverse().ToArray()));
            try { Receive(bytes,new CancellationToken(true)); throw new Exception("ignored cancellation"); }
            catch(OperationCanceledException) {}
            Check(!File.Exists(output) && !Directory.GetFiles(home,"*.part").Any());
            Receive(bytes);
            Reject(()=>Receive(bytes));
            Check(File.ReadAllBytes(output).SequenceEqual(bytes) && !Directory.GetFiles(home,"*.part").Any());
            Console.WriteLine("PASS signed releases, cancellation, exact hash, mirror boundaries, offline and remembered server settings");
            Console.WriteLine("PASS data-driven presets: packaged defaults, persistent delete/add/key override, legacy preferences and install mode");
        }
        finally { Directory.Delete(home,true); }
    }
}
