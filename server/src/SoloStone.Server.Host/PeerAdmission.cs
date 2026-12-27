using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using SoloStone.Server.Protocol;

namespace SoloStone.Server.Host;

// The default is one local seat and one invited seat. An explicitly opened team room
// permits three other players and two viewers. All use the same encrypted
// transport. A fresh invitation exists for this process only. No discovery or router changes.
public sealed class PeerAdmission : IDisposable
{
    private readonly X509Certificate2 certificate;
    private readonly byte[] host=RandomNumberGenerator.GetBytes(DirectInvite.SecretBytes);
    private readonly byte[] guest=RandomNumberGenerator.GetBytes(DirectInvite.SecretBytes);
    private readonly SemaphoreSlim hostSeat=new(1,1),guestSeat;
    private readonly SemaphoreSlim handshake=new(6,6);
    public DirectInvite Local { get; }
    public DirectInvite Guest { get; }
    public PeerAdmission(byte[] boardKey, bool teamRoom=false)
    {
        int visitors=teamRoom?5:1;
        guestSeat=new(visitors,visitors);
        using var key=RSA.Create(2048);
        var req=new CertificateRequest("CN=freehearthstone.peer",key,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
        req.CertificateExtensions.Add(new X509BasicConstraintsExtension(false,false,0,true));
        req.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature|X509KeyUsageFlags.KeyEncipherment,true));
        var names=new SubjectAlternativeNameBuilder();
        names.AddDnsName("freehearthstone.peer");
        req.CertificateExtensions.Add(names.Build());
        using var created=req.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-5), DateTimeOffset.UtcNow.AddDays(2));
        // Windows Schannel requires a key container. Import into a temporary, automatically
        // removed user keyset. No PFX is written to disk and PersistKeySet is never requested.
        var transport=created.Export(X509ContentType.Pkcs12);
        try { certificate=X509CertificateLoader.LoadPkcs12(transport,null,
            OperatingSystem.IsWindows()?X509KeyStorageFlags.UserKeySet:X509KeyStorageFlags.EphemeralKeySet); }
        finally { CryptographicOperations.ZeroMemory(transport); }
        byte[] digest=certificate.GetCertHash(HashAlgorithmName.SHA256);
        Local=new DirectInvite(digest,host,boardKey);
        Guest=new DirectInvite(digest,guest,boardKey);
    }
    internal async Task Serve(TcpClient socket, Func<JsonLineConnection,Task> run,CancellationToken ct)
    {
        using var connection=socket;
        if (!handshake.Wait(0)) return;
        SemaphoreSlim? held=null;
        try
        {
            socket.NoDelay=true;
            using var tls=new SslStream(socket.GetStream(),false);
            try
            {
                using var deadline=CancellationTokenSource.CreateLinkedTokenSource(ct);
                deadline.CancelAfter(TimeSpan.FromSeconds(8));
                await tls.AuthenticateAsServerAsync(new SslServerAuthenticationOptions {
                    ServerCertificate=certificate, ClientCertificateRequired=false, AllowRenegotiation=false,
                    EnabledSslProtocols=SslProtocols.Tls12|SslProtocols.Tls13
                },deadline.Token);
                byte[] secret=new byte[DirectInvite.SecretBytes];
                await tls.ReadExactlyAsync(secret,deadline.Token);
                var target=CryptographicOperations.FixedTimeEquals(secret,host)?hostSeat:
                    CryptographicOperations.FixedTimeEquals(secret,guest)?guestSeat:null;
                CryptographicOperations.ZeroMemory(secret);
                if (target==null || !target.Wait(0)) return;
                held=target;
                await tls.WriteAsync(new byte[]{1},deadline.Token);
            }
            finally { handshake.Release(); }
            await run(new JsonLineConnection(tls));
        }
        catch(Exception ex) when(ex is AuthenticationException or IOException or OperationCanceledException or ObjectDisposedException or SocketException)
        {
            if(!ct.IsCancellationRequested && ex is AuthenticationException)
                Console.Error.WriteLine($"Direct TLS rejected ({ex.GetBaseException().HResult:X8})");
        }
        finally { held?.Release(); }
    }
    public void Dispose()
    {
        certificate.Dispose();
        CryptographicOperations.ZeroMemory(guest);
        CryptographicOperations.ZeroMemory(host);
        hostSeat.Dispose(); guestSeat.Dispose(); handshake.Dispose();
    }
}
