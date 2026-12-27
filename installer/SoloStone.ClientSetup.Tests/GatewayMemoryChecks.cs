using System.Security.Cryptography;
using System.Text;
using SoloStone.ClientSetup;

internal static class GatewayMemoryChecks
{
    private static void Check(bool ok, string reason)
    {
        if (!ok) throw new InvalidOperationException("login memory: " + reason);
    }

    internal static async Task VerifyPipe(string helper)
    {
        if (!OperatingSystem.IsWindows() || !Path.IsPathFullyQualified(helper) || !File.Exists(helper) ||
            Path.GetFileName(helper) != "SoloStone.MatchLab.Tests.dll") throw new ArgumentException("Select the built Windows helper test");
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var site = new ConnectionChoice { Mode="gateway", Address="login.example", Pin=Convert.ToBase64String(key.ExportSubjectPublicKeyInfo()) };
        var temp = Directory.CreateTempSubdirectory("fh-login-");
        string code = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(12));
        try
        {
            for (int attempt=0;attempt<3;attempt++)
            {
                var memory = new GatewayLoginMemory(temp.FullName);
                var start = new System.Diagnostics.ProcessStartInfo("dotnet")
                {
                    UseShellExecute=false, CreateNoWindow=true, RedirectStandardInput=true, RedirectStandardOutput=true,
                    RedirectStandardError=true, StandardInputEncoding=new UTF8Encoding(false), StandardOutputEncoding=Encoding.UTF8
                };
                start.ArgumentList.Add(helper);
                start.ArgumentList.Add("--test-gateway-login");
                start.Environment["FH_BOARD_SITE"]=site.Address;
                start.Environment["FH_BOARD_PUBLIC"]=site.Pin;
                using var process = System.Diagnostics.Process.Start(start)!;
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(25));
                try
                {
                    var stderr=process.StandardError.ReadToEndAsync(timeout.Token);
                    var prompt=await process.StandardOutput.ReadLineAsync(timeout.Token);
                    Check(prompt=="@arena\tlogin\t{\"rejected\":false}", "unexpected helper prompt");
                    string? line=memory.Offer(site,false,out string warning);
                    Check((line!=null)==(attempt==1) && warning=="","only second login should be automatic");
                    line ??= memory.Submit(site,["connect","联调玩家",code,attempt==0?"1":"0"],out warning);
                    Check(warning=="" && line!=null,"manual submission failed");
                    await process.StandardInput.WriteLineAsync(line);
                    process.StandardInput.Close();
                    var confirmed=await process.StandardOutput.ReadLineAsync(timeout.Token);
                    Check(confirmed=="@arena\tgateway-confirmed\t{}","helper did not accept three-field input");
                    memory.Confirm(site);
                    Check(memory.Exists(site)==(attempt<2), "unexpected persistence");
                    if (attempt==1) Check(memory.Forget(site),"forget failed");
                    await process.WaitForExitAsync(timeout.Token);
                    Check(process.ExitCode==0 && (await stderr).Length==0 &&
                        (await process.StandardOutput.ReadToEndAsync(timeout.Token)).Length==0, "unexpected helper output");
                }
                finally { if (!process.HasExited) process.Kill(); }
            }
            Console.WriteLine("PASS launcher to Windows helper login pipe, cold restart, remember, clear and one-time login");
        }
        finally { temp.Delete(true); }
    }

    internal static void Run(string scratch, ConnectionProfiles profiles, string pin)
    {
        string home = Path.Combine(scratch,"登录测试");
        var first = profiles.Choice("gateway","example.org",pin);
        var same = profiles.Choice("gateway","WSS://EXAMPLE.org:443/hs/play",pin);
        var second = profiles.Choice("gateway","example.org:444",pin);
        var other = profiles.Choice("gateway","other.example",pin);
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var rotated = profiles.Choice("gateway","example.org",Convert.ToBase64String(key.ExportSubjectPublicKeyInfo()));
        string code = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(12));
        string next = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(12));
        string name = "测试玩家🐈";
        string[] Fields(string value, string remember = "1") => ["connect",name,value,remember];
        string line = "connect\t" + name + "\t" + code;
        var store = new GatewayLoginMemory(home);
        Check(store.Offer(first,false,out _) == null && !Directory.Exists(home), "startup wrote a record");
        foreach (var bad in new[] { Fields(new string('g',24)),Fields(code,"yes"),["connect"," ",code],
            ["connect","a\tb",code], ["connect","a\u202eb",code], ["connect",new string('a',25),code] })
            Check(store.Submit(first,bad,out _) == null,"invalid input");
        foreach (var mode in new[] { "host", "join", "offline" })
        {
            var direct = new ConnectionChoice { Mode = mode };
            Check(store.Offer(direct,false,out _) == null && store.Submit(direct,Fields(code),out _) == null &&
                !store.Forget(direct), "non-gateway login");
        }
        Check(store.Submit(first,Fields(code,"0"),out _) == line && store.Confirm(first)=="" && !store.Exists(first),
            "one-time use or helper field count");
        Check(store.Submit(first,["connect",name,code],out _) == line && store.Confirm(first)=="" &&
            !store.Exists(first), "old desktop consent");
        Check(store.Submit(first,Fields(code),out var issue)==line && !store.Exists(first),"saved before confirmation");
        if (!OperatingSystem.IsWindows())
        {
            Check(issue.Length>0 && store.Confirm(first)=="" && !Directory.Exists(home), "plaintext fallback");
            Console.WriteLine("PASS gateway IPC, consent, invalid inputs and no non-Windows plaintext fallback");
            return;
        }
        Check(issue=="" && store.Denied(first)=="" && store.Confirm(first)=="" && !store.Exists(first),"rejected input saved");
        store.Submit(first,Fields(code),out _);
        store.Reset();
        Check(store.Confirm(first)=="" && !store.Exists(first),"exited helper saved");
        store.Submit(first,Fields(code),out _);
        Check(store.Confirm(second)=="" && !store.Exists(first) && !store.Exists(second),"stale acceptance after switch");
        store.Submit(first,Fields(code),out _);
        Check(store.Confirm(first).StartsWith("已记住") && store.Confirm(first)=="" && store.Exists(same),"commit on acceptance");
        var file = Directory.GetFiles(Path.Combine(home,"GatewayAccess")).Single();
        byte[] contents = File.ReadAllBytes(file);
        Check(contents.AsSpan().IndexOf(Encoding.UTF8.GetBytes(name)) < 0 &&
            contents.AsSpan().IndexOf(Encoding.ASCII.GetBytes(code)) < 0,"plaintext credential");
        var reload = new GatewayLoginMemory(home);
        foreach (var different in new[] { second, other, rotated })
        {
            reload.Reset();
            Check(reload.Offer(different,false,out _) == null && !reload.Exists(different),"wrong origin or key");
        }
        reload.Reset();
        Check(reload.Offer(same,false,out _) == line && reload.Offer(first,false,out _) == null,"one attempt per launch");
        reload.Reset();
        Check(reload.Offer(first,true,out _) == null && reload.Exists(first),"retry loop or network failure erased access");
        reload.Submit(second,Fields(next),out _);
        reload.Confirm(second);
        string secondPath = Directory.GetFiles(Path.GetDirectoryName(file)!).Single(f=>f!=file);
        byte[] secondBytes = File.ReadAllBytes(secondPath);
        File.WriteAllBytes(secondPath,contents);
        reload.Reset();
        Check(reload.Offer(second,false,out var badSite)==null && badSite.Length>0,"transplanted credential");
        File.WriteAllBytes(secondPath,secondBytes);
        reload.Reset();
        Check(reload.Offer(first,false,out _)==line && reload.Denied(first).Length>0 && !reload.Exists(first) &&
            reload.Exists(second) && reload.Offer(first,false,out _)==null,"rejection must invalidate one site only");
        reload.Reset();
        Check(reload.Offer(second,false,out _) == line.Replace(code,next),"other site lost");
        reload.Submit(second,Fields(code),out _);
        Check(reload.Forget(second) && reload.Confirm(second)=="" && !reload.Exists(second),"forgotten login returned");
        reload.Submit(first,Fields(code),out _);
        reload.Confirm(first);
        reload.Submit(first,Fields(next),out _);
        reload.Confirm(first);
        reload.Reset();
        Check(reload.Offer(first,false,out _)==line.Replace(code,next),"update failed");
        File.WriteAllBytes(file, new byte[4097]);
        reload.Reset();
        Check(reload.Offer(first,false,out _)==null && reload.Forget(first) && !reload.Exists(first),"oversized data");
        Check(!Directory.GetFiles(home,"*.tmp",SearchOption.AllDirectories).Any(),"leftover staging file");
        Console.WriteLine("PASS Windows current-user DPAPI, nickname and code, pin and port scope, explicit forget and stale rejection");
    }
}
