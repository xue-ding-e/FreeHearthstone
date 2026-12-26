using System.Net;
using System.Security.Cryptography;
using SoloStone.Server.Host;
using SoloStone.Server.Protocol;
using static SoloStone.Server.Protocol.ProtocolMessageTypes;
using static TestChecks;

internal static class DirectChecks
{
    public static async Task Run()
    {
        using var key=ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var credentials=new PeerAdmission(key.ExportSubjectPublicKeyInfo());
        using var stop=new CancellationTokenSource(TimeSpan.FromSeconds(45));
        using var server=new GameServer(new(IPAddress.Loopback,0),direct:credentials);
        var endpoint=server.Start();
        var loop=server.RunAsync(stop.Token);
        var guest=DirectInvite.Parse(credentials.Guest.Share());
        Check(guest.BoardKey.SequenceEqual(key.ExportSubjectPublicKeyInfo()),"out-of-band board key");
        Check(!guest.ToString().Contains(guest.Share()),"redacted invite");
        async Task<MatchClient> Dial(DirectInvite invite)=>await invite.Connect(endpoint,server.Rulesets,stop.Token,"direct-test");
        async Task Reject(DirectInvite invite)
        {
            try {await using var rejected=await Dial(invite); throw new Exception("credential rejection expected");}
            catch(Exception e) when(e is InvalidDataException or IOException){}
        }
        try
        {
            string invite=guest.Share();
            static string Tamper(string row,int i)=>row[..i]+(row[i]=='a'?'b':'a')+row[(i+1)..];
            await Reject(DirectInvite.Parse(Tamper(invite,7)));
            await Reject(DirectInvite.Parse(Tamper(invite,58)));
            using var other=new PeerAdmission(key.ExportSubjectPublicKeyInfo());
            await Reject(other.Guest);
            await using var a=await Dial(credentials.Local);
            await using (var b=await Dial(guest))
            {
                await Reject(guest);
                await Reject(credentials.Local);
                foreach(var connection in new[]{a,b})
                {
                    await connection.SendAsync(Decks,new DeckListRequestDto("wild_ranked"),stop.Token);
                    Check((await Expect(connection,Decks,stop.Token)).Read<DeckListDto>().Decks.Count>0,"independent decrypted replies");
                }
            }
            for(int i=0;i<100 && server.ConnectionCount!=1;i++) await Task.Delay(20,stop.Token);
            await using var resumed=await Dial(guest);
            Check(server.ConnectionCount==2,"returning guest");
        }
        finally { stop.Cancel(); await loop; }
        Check(server.ConnectionCount==0,"all sockets released");
        using var bind=new System.Net.Sockets.TcpListener(endpoint);
        bind.Start();bind.Stop();
        Console.WriteLine("PASS direct TLS two seats, pin, capability, duplicate denial, guest reconnect, released port");
        await InviteRevisionChecks.Run();
    }
}
