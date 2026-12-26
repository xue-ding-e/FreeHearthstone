using System.Security.Cryptography;
using System.Text;
using SoloStone.ClientSetup;

static class DistributionTests
{
    private static void Check(bool value)
    {
        if (!value) throw new InvalidOperationException("distribution test failed");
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
            Check(settings.Selected.Address=="example.org" && settings.AutomaticUpdates && !settings.Automation);
            Reject(()=>settings.Choice("gateway","https://other.example",""));
            foreach(var bad in new[]{"http://a.org","https://@invalid.org","a.b:99999","a.org/-","wss://a.org?x","abc.example:0","127.0.0.1","a..net"})
                Reject(()=>ConnectionChoice.Site(bad));
            Check(settings.Choice("gateway","WSS://examPle.org:443/hs/play","").Pin==pin);
            Check(settings.Choice("gateway","https://test.example:18443",pin).Address=="test.example:18443");
            foreach(var bad in new[]{"1:2","0.0.0.0:4567","192.0.2.1:0","192.0.2.1:65536","224.0.0.1:83","169.254.2.1:53"})
                Reject(()=>settings.Choice("join",bad,""));
            settings.Save(settings.Choice("join","203.0.113.1:17890",""),false,true);
            var next=ConnectionProfiles.Load(home,app);
            Check(next.Selected.Address=="203.0.113.1:17890" && !next.AutomaticUpdates && next.Automation && next.Selected.Pin=="");
            next.Save(next.Choice("offline","",""),true,false);
            Check(ConnectionProfiles.Load(root,app).Selected.Mode=="offline");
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
        }
        finally { Directory.Delete(home,true); }
    }
}
