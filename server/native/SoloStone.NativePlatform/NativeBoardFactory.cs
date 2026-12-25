using System.Security.Cryptography;
using SoloStone.Server.Core;
using SoloStone.Server.Protocol;
using SoloStone.Server.Rules;

namespace SoloStone.NativePlatform;

// A new process key by default. A Windows operator can opt into a per-user signing key for a
// particular test build. The private part stays in the Windows key store across service restarts.
internal sealed class NativeBoardFactory : IBoardFactory, IDisposable
{
    private readonly ECDsa signing = CreateSigner();
    private readonly object gate = new();
    internal byte[] PublicKey => signing.ExportSubjectPublicKeyInfo();

    private static ECDsa CreateSigner()
    {
#if PEER_BOARD
        return ECDsa.Create(ECCurve.NamedCurves.nistP256);
#else
        var profile = Environment.GetEnvironmentVariable("HOU_BOARD_SIGNER_PROFILE");
        if (string.IsNullOrEmpty(profile)) return ECDsa.Create(ECCurve.NamedCurves.nistP256);
        if (!OperatingSystem.IsWindows() || profile.Length > 48 ||
            profile.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-'))
            throw new InvalidOperationException("Unexpected Windows board signing profile.");
        var name = "SoloStone-Board-" + profile;
        var provider = CngProvider.MicrosoftSoftwareKeyStorageProvider;
        using var key = CngKey.Exists(name, provider) ? CngKey.Open(name, provider) :
            CngKey.Create(CngAlgorithm.ECDsaP256, name, new CngKeyCreationParameters
            {
                Provider = provider,
                KeyUsage = CngKeyUsages.Signing,
                ExportPolicy = CngExportPolicies.None
            });
        if (key.Algorithm != CngAlgorithm.ECDsaP256 || key.ExportPolicy != CngExportPolicies.None ||
            key.KeyUsage != CngKeyUsages.Signing)
            throw new CryptographicException("Unexpected board signer properties.");
        return new ECDsaCng(key);
#endif
    }

    public IBoardProjection Create(MatchMode mode, long seed, PlayerSeatSetup one, PlayerSeatSetup two, int local)
        => CreateWithRules(mode,seed,one,two,local,new RoomRulesDto());
    public IBoardProjection CreateWithRules(MatchMode mode, long seed, PlayerSeatSetup one, PlayerSeatSetup two, int local, RoomRulesDto rules)
    {
        if (local is not (1 or 2)) throw new MatchException("invalid_seat");
        one = RulesetCatalog.NormalizeSeat(one);
        two = RulesetCatalog.NormalizeSeat(two);
        var game = SabberStoneRuleEngine.Start(RulesetCatalog.Configured(mode, rules), seed, one, two).Game;
        return new NativeMatch.PlatformView(game, local, one.PortraitId, two.PortraitId);
    }

    public SignedBoardDto Sign(BoardFrameDto frame)
    {
        if (!BoardContract.Valid(frame)) throw new InvalidDataException("invalid_board_frame");
        lock (gate) return new(frame, signing.SignData(BoardContract.Encode(frame), HashAlgorithmName.SHA256));
    }

    public void Dispose() => signing.Dispose();
}
