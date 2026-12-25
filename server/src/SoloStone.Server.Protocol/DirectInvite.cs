using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;

namespace SoloStone.Server.Protocol;

// The invitation is delivered by the human host, out-of-band. It binds a guest capability,
// an ephemeral TLS certificate and the signing identity for the seat-specific board stream.
// No credential or network address is discovered from a remote server.
public sealed class DirectInvite
{
    public const int SecretBytes=24;
    private const int CertBytes=32,BoardBytes=91;
    private const string Prefix="FH1.";
    private readonly byte[] digest,secret,board;
    public byte[] BoardKey=>board.ToArray();
    public DirectInvite(byte[] fingerprint, byte[] capability, byte[] boardKey)
    {
        if (fingerprint.Length!=CertBytes || capability.Length!=SecretBytes || boardKey.Length!=BoardBytes)
            throw new InvalidDataException("invalid_peer_invite");
        using var verifier=ECDsa.Create();
        verifier.ImportSubjectPublicKeyInfo(boardKey,out int read);
        if (read!=BoardBytes || verifier.ExportParameters(false).Curve.Oid.Value!=ECCurve.NamedCurves.nistP256.Oid.Value)
            throw new InvalidDataException("invalid_peer_board");
        digest=fingerprint.ToArray();
        secret=capability.ToArray();
        board=boardKey.ToArray();
    }
    public override string ToString() => "FreeHearthstone invitation (private)";
    public string Share() => Prefix+Convert.ToBase64String([..digest,..secret,..board]).TrimEnd('=').Replace('+','-').Replace('/','_');
    public static DirectInvite Parse(string value)
    {
        if (value==null || value.Length!=200 || !value.StartsWith(Prefix,StringComparison.Ordinal) ||
            value[Prefix.Length..].Any(c=>!char.IsAsciiLetterOrDigit(c)&&c is not '-' and not '_'))
            throw new InvalidDataException("invalid_peer_invite");
        byte[] data=Convert.FromBase64String(value[Prefix.Length..].Replace('-','+').Replace('_','/'));
        return new DirectInvite(data[..CertBytes],data[CertBytes..(CertBytes+SecretBytes)],data[(CertBytes+SecretBytes)..]);
    }
    public async Task<MatchClient> Connect(IPEndPoint endpoint,IReadOnlyList<string> rulesets,
        CancellationToken ct,string clientBuild)
    {
        if (!Valid(endpoint)) throw new InvalidDataException("invalid_peer_endpoint");
        using var timed=CancellationTokenSource.CreateLinkedTokenSource(ct);
        timed.CancelAfter(TimeSpan.FromSeconds(12));
        var tcp=new TcpClient(AddressFamily.InterNetwork){NoDelay=true};
        SslStream? tls=null;
        try
        {
            await tcp.ConnectAsync(endpoint,timed.Token).ConfigureAwait(false);
            tls=new SslStream(tcp.GetStream(),false,(_,cert,_,_)=>cert!=null &&
                CryptographicOperations.FixedTimeEquals(cert.GetCertHash(HashAlgorithmName.SHA256),digest));
            await tls.AuthenticateAsClientAsync(new SslClientAuthenticationOptions {
                TargetHost="freehearthstone.peer",EnabledSslProtocols=SslProtocols.Tls12|SslProtocols.Tls13,
                AllowRenegotiation=false
            },timed.Token).ConfigureAwait(false);
            await tls.WriteAsync(secret,timed.Token).ConfigureAwait(false);
            byte[] accepted=new byte[1];
            await tls.ReadExactlyAsync(accepted,timed.Token).ConfigureAwait(false);
            if (accepted[0]!=1) throw new InvalidDataException("peer_denied");
            return await MatchClient.NegotiateAsync(new JsonLineConnection(tls),clientBuild,rulesets,timed.Token)
                .ConfigureAwait(false);
        }
        catch (Exception e)
        {
            tls?.Dispose(); tcp.Dispose();
            if(e is AuthenticationException or CryptographicException) throw new IOException("peer_authentication_failed");
            throw;
        }
    }
    public static bool Valid(IPEndPoint endpoint)
    {
        var octets=endpoint.Address.GetAddressBytes();
        return endpoint.Port>0 && octets.Length==4 && octets[0] is >0 and <224 &&
            !(octets[0]==169 && octets[1]==254);
    }
}
