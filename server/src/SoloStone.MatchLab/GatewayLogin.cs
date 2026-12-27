using SoloStone.Server.Protocol;
using System.Reflection;
using System.Security.Cryptography;
using static SoloStone.MatchLab.LabStyle;

namespace SoloStone.MatchLab;

// The launcher owns opt-in persistence. This helper accepts only a three-field private pipe message.
internal sealed class GatewayLogin
{
    private readonly string host;
    private DirectInvite? peer;
    private readonly bool guest;
    private bool hasConnected;
    private readonly System.Net.IPEndPoint? address;
    internal bool Direct => peer!=null;
    internal GatewayLogin(DirectInvite direct, System.Net.IPEndPoint endpoint, string nickname, bool guest)
    {
        this.guest=guest;
        peer=direct;
        address=endpoint;
        host=endpoint.ToString();
        BoardPin=direct.BoardKey;
        PlayerName=nickname;
        InitialMode="standard_casual";
    }
    private string ticket = "";
    private bool awaitingConfirmation;

    // The parent has a pending opt-in only for this invocation of the login form.
    // Do not repeat its confirmation on refresh, on later matches or after a disconnect.
    internal void ConfirmIdentity()
    {
        if (!awaitingConfirmation || !ArenaWire.Attached || Direct || Rejected) return;
        awaitingConfirmation = false;
        ArenaWire.Send("gateway-confirmed", new { });
    }
    internal string Host => host;
    internal string ResumeScope => LinkedResumeStore.Scope(host, Direct ? (guest ? "guest" : "host") : "gateway", BoardPin);
    internal bool Rejected { get; private set; }

    internal byte[]? BoardPin { get; private set; }
    internal string? PlayerName { get; private set; }
    internal string? InitialMode { get; private set; }

    public GatewayLogin(string host, bool linked = false)
    {
        this.host = WebSocketMatchTransport.Site(host).Authority;
        if (!linked) return;
        var runtimeSite = Environment.GetEnvironmentVariable("FH_BOARD_SITE");
        var runtimePin = Environment.GetEnvironmentVariable("FH_BOARD_PUBLIC");
        if (runtimeSite!=null || runtimePin!=null)
        {
            BoardPin=ValidatePin(this.host,runtimeSite,runtimePin);
            return;
        }
        // This key is provisioned with the application, never from the game or network.
        var meta = typeof(GatewayLogin).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().ToArray();
        var key = meta.SingleOrDefault(m => m.Key == "BoardTestKey");
        if (key == null) return;
        var site = meta.SingleOrDefault(m => m.Key == "BoardTestHost")?.Value;
        BoardPin = ValidatePin(this.host, site, key.Value);
    }

    internal static byte[] ValidatePin(string host, string? site, string? publicKey)
    {
        if (!string.Equals(host, site, StringComparison.OrdinalIgnoreCase) || publicKey is not { Length: 124 })
            throw new InvalidDataException("棋盘测试包与当前站点不匹配。");
        try
        {
            var bytes = Convert.FromBase64String(publicKey);
            using var verifier = ECDsa.Create();
            verifier.ImportSubjectPublicKeyInfo(bytes, out var read);
            if (read == bytes.Length && verifier.ExportParameters(false).Curve.Oid.Value ==
                ECCurve.NamedCurves.nistP256.Oid.Value) return bytes;
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException or ArgumentException) { }
        throw new InvalidDataException("无法核对棋盘验证公钥，请检查测试包。");
    }

    public bool Prompt(IWin32Window? owner = null)
    {
        if (Direct)
        {
            if (!guest || !Rejected || !ArenaWire.Attached) return true;
            while (!GamePresence.Ending.IsCancellationRequested)
            {
                ArenaWire.Send("login",new { rejected=true });
                var peerInput=ArenaWire.Read(GamePresence.Ending).GetAwaiter().GetResult();
                if (peerInput==null || peerInput is ["cancel"]) return false;
                if (peerInput is not ["connect",var nick,var invite] || string.IsNullOrWhiteSpace(nick) ||
                    nick.Length>24 || nick.Any(c=>char.IsControl(c) || char.GetUnicodeCategory(c)==System.Globalization.UnicodeCategory.Format)) continue;
                try
                {
                    peer=DirectInvite.Parse(invite);
                    BoardPin=peer.BoardKey;
                    PlayerName=nick.Trim();
                    Rejected=false;
                    return true;
                }
                catch(Exception ex) when(ex is InvalidDataException or FormatException or CryptographicException){}
            }
            return false;
        }
        BoardLog.Current?.Record(BoardEvent.LoginPrompt);
        if (BoardPin != null && ArenaWire.Attached)
        {
            while (!GamePresence.Ending.IsCancellationRequested)
            {
                ArenaWire.Send("login",new { rejected = Rejected });
                var fields = ArenaWire.Read(GamePresence.Ending).GetAwaiter().GetResult();
                if (fields == null || fields is ["cancel"]) return false;
                if (fields is not ["connect", var nick, var secret] || string.IsNullOrWhiteSpace(nick) ||
                    nick.Length > 24 || nick.Any(c => char.IsControl(c) || char.GetUnicodeCategory(c) ==
                        System.Globalization.UnicodeCategory.Format) || !WebSocketMatchTransport.ValidTicket(secret)) continue;
                PlayerName = nick.Trim();
                InitialMode = "standard_casual";
                ticket = secret;
                awaitingConfirmation = true;
                Rejected = false;
                BoardLog.Current?.Record(BoardEvent.LoginSubmitted);
                return true;
            }
            return false;
        }
        using var window = new Form
        {
            Text = BoardPin != null ? "FreeHearthstone · 登录" : "加入联机测试", BackColor = Paper, Font = new Font("Microsoft YaHei UI", 10),
            StartPosition = owner == null ? FormStartPosition.CenterScreen : FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false,
            AutoScaleMode = AutoScaleMode.Dpi, ClientSize = new Size(460, BoardPin == null ? 245 : 360)
        };
        var input = new TextBox { Width = 395, UseSystemPasswordChar = true, MaxLength = 64 };
        var help = Label(Rejected ? "测试码未通过，请重新粘贴。" : "粘贴测试码，无需输入战网账号或密码。");
        var join = Button("连接测试服", true);
        var name = new TextBox { Width = 160, MaxLength = 24, PlaceholderText = "让朋友能认出你", Text = PlayerName ?? "" };
        GamePresence.Follow(window);
        name.Width = 325;
        var cancel = Button("取消");
        cancel.DialogResult = DialogResult.Cancel;
        join.Click += (_, _) =>
        {
            if (BoardPin != null)
            {
                if (string.IsNullOrWhiteSpace(name.Text) || name.Text.Any(c => char.IsControl(c) ||
                    char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format))
                {
                    help.Text = "请先填一个朋友能识别的昵称。";
                    name.Focus();
                    return;
                }
                PlayerName = name.Text.Trim();
                InitialMode = "standard_casual";
            }
            string code = input.Text.Trim();
            if (!WebSocketMatchTransport.ValidTicket(code))
            {
                help.Text = "请输入完整的 24 位测试码。";
                input.SelectAll();
                input.Focus();
                return;
            }
            ticket = code;
            Rejected = false;
            window.DialogResult = DialogResult.OK;
        };
        var lines = new List<Control> { Label("测试服   " + host, true) };
        if (BoardPin != null)
        {
            lines.Add(Row(Label("昵称"), name));
            lines.Add(Label("连接后同区玩家能看到你的昵称和玩家编号。"));
            lines.Add(Label("回到游戏按 F6 选模式、套牌和好友。"));
        }
        lines.AddRange([help, Row(input), Row(join, cancel)]);
        window.Controls.Add(Column(lines.ToArray()));
        window.AcceptButton = join;
        window.CancelButton = cancel;
        window.Shown += (_, _) => (BoardPin != null && name.Text.Length == 0 ? name : input).Focus();
        bool accepted = window.ShowDialog(owner) == DialogResult.OK;
        BoardLog.Current?.Record(accepted ? BoardEvent.LoginSubmitted : BoardEvent.LoginCancelled);
        return accepted;
    }

    internal async Task<MatchClient> ConnectAsync(IReadOnlyList<string> rulesets, CancellationToken token)
    {
        if (peer!=null)
        {
            try
            {
                var connection=await peer.Connect(address!,rulesets,token,PlayerIdentity.AssignmentClient);
                hasConnected=true;
                return connection;
            }
            catch(IOException ex) when (guest && !hasConnected && (ex is EndOfStreamException || ex.Message=="peer_authentication_failed"))
            {
                Rejected=true;
                throw new InvalidDataException("peer_invite_rejected",ex);
            }
        }
        try { return await WebSocketMatchTransport.ConnectAsync(host, ticket, rulesets, token, PlayerIdentity.AssignmentClient); }
        catch (GatewayAccessDeniedException error)
        {
            BoardLog.Current?.Record(BoardEvent.ConnectDenied, error: error);
            Rejected = true;
            ticket = "";
            awaitingConfirmation = false;
            throw new InvalidDataException("测试码未通过，请重新输入。", error);
        }
    }
}
