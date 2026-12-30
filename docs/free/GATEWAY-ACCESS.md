# 自建网关的登录扩展

> 本文只描述本地研究和回环测试接口。项目不提供在线网关、玩家下载页、实际域名、玩家码或公共对战服务。公开 Release 不包含网关配置。文中的域名和路径均为占位示例，不能用于登录。

## 当前发布方式

默认情况下，网关验证受邀玩家的 24 位测试码。账号认证关闭，测试码验证始终保留。玩家下载公开发行包无需登录。桌面端可选择[记住本服务器昵称和测试码](PLAY.md#在本机记住同一台对战服的登录信息)。

| 私有网关配置 | 对战准入 | 私有下载页 | 公开下载页 |
|---|---|---|---|
| 不提供 `auth` 或将 `auth.mode` 设为 `disabled` | 只验证 `ticket_file` 中的测试码 | 测试码表单 | 公开 |
| `auth.mode` 为 `account_password` | 只验证独立平台账号 | 账号和密码表单 | 公开 |
| 未知模式、缺失所需文件、非法字段或不合格的账号库 | 网关拒绝启动，保留上一份有效部署 | 同左 | 同左 |

账号模式只用于自建站点。它决定某个请求能否进入网关。账号名、好友可见昵称、设备签名身份是三个不同的概念。游戏服继续验证设备签名、重连令牌、参赛席位和观战权限。账号名和密码不会进入对局协议、排行榜、牌库或回放。把同一个网关账号带到第二台电脑不会迁移原有玩家编号。

## 在隔离站点准备账号

先建一个仅授权维护人员和网关服务账号可访问的私有目录。目录放在仓库和公开下载目录之外。使用受信的交互式终端，新建一个文件。示例用户名只用于演示。不要使用战网或其他服务的密码。

```sh
python3 -B tools/make_gateway_accounts.py --output /srv/example-private/accounts.v1.json --username player_one --username player_two
```

每个账号在终端隐藏输入并确认密码，拒绝管道输入、覆盖旧库和重复账号。名称按大小写区分，使用 1 到 64 位 ASCII 字母、数字、下划线、点、短横线或 @，首位须为字母或数字。密码保留空格和 Unicode，长度为 15 到 128 个 Unicode 码点，拒绝控制字符。Linux 文件不得授予同组或其他用户权限。Windows 使用受保护目录的访问权限。

文件的 `schema` 为 1，`algorithm` 为 `pbkdf2-sha256`，`accounts` 是 1 至 4096 条账号记录。每行包含 `username`、`enabled`、`salt`、`iterations` 和 `hash`。使用独立随机的 16 字节盐，UTF-8 密码，600,000 次 PBKDF2-HMAC-SHA256，32 字节结果。盐和结果用 Base64 保存。参数参考 [OWASP 口令存储建议](https://cheatsheetseries.owasp.org/cheatsheets/Password_Storage_Cheat_Sheet.html)和 [NIST 身份验证指南](https://pages.nist.gov/800-63-4/sp800-63b.html)。账号文件本身属于敏感资料。

仅在已安排好兼容客户端的独立站点，将以下片段加入私有网关配置。路径需替换为实际绝对路径。

```json
{
  "auth": {
    "mode": "account_password",
    "accounts_file": "/srv/example-private/accounts.v1.json"
  }
}
```

启用时不要求提供 `ticket_file`。即使仍保留旧测试码文件，也不会接受旧码。先用隔离网关验收新配置，确认没有活跃对局后按站点部署流程切换，保留旧配置和回退点。账号库在启动时读取。停用账号需在受保护的副本中将该行 `enabled` 设为 false 并按相同流程部署。停止账号登录时恢复默认配置及有效的测试码文件。

## 客户端和服务端接口

- 测试码模式继续用 `WebSocketMatchTransport.ConnectAsync` 和 `X-Hou-Access`。当前桌面产品只显示昵称和测试码。现服不会显示平台密码输入框。
- 自建客户端可显式调用 `WebSocketMatchTransport.ConnectAccountAsync`。它只连接指定域名的 `wss://…/hs/play`，使用标准 Authorization Basic 和 UTF-8。禁用 Cookie 和重定向。Basic 本身不加密，必须用可信 TLS，反向代理仅对指定路径转发必要的认证字段，禁止在任何层记录认证头、表单内容、Cookie 和私有消息。
- 旧版私有下载页在同源 HTTPS 上提交 `account` 和 `passphrase`。公开发行站不使用这套网页登录。浏览器会话不授予游戏席位。
- `GatewayAuthentication` 统一处理网关模式和登录限流。`IAccountVerifier` 当前由 `FileAccounts` 实现，以后可接入数据库或独立身份服务。账号模式限制并发校验，失败次数按账号累计，使用固定的一分钟窗口。第九次连续失败请求收到 429，成功后重置。错误密码、未知和已停用账号的验证失败均返回 401。
- 当前不提供自助注册、在线改密、找回、跨设备身份绑定、账号积分迁移或密码记忆。引入这些能力前要明确账号和设备的绑定及撤销策略。

## 本机记忆与回归

启动器按规范化域名、端口和棋盘公钥限定记录。只在玩家勾选并且助手确认本人名单或席位后写入。使用 [Windows 当前用户 DPAPI](https://learn.microsoft.com/en-us/windows/win32/api/dpapi/nf-dpapi-cryptprotectdata) 加密昵称和测试码。共用 Windows 登录会话的其他程序可能具有相同的解密权限，因此不要在公共电脑上记住。已保存的码只交给本次游戏关联的助手。游戏退出后清空待确认状态，手动清除不会改动真实牌库、好友或已完成的对局。

```powershell
python -X utf8 -B tools/test_gateway_accounts.py
dotnet run --project server/tests/SoloStone.PlayerGateway.Tests -c Release
dotnet run --project installer/SoloStone.ClientSetup.Tests -c Release -- --distribution
dotnet build server/tests/SoloStone.MatchLab.Tests -c Release
$helper = (Resolve-Path "server/tests/SoloStone.MatchLab.Tests/bin/Release/net10.0-windows/SoloStone.MatchLab.Tests.dll").Path
dotnet run --project installer/SoloStone.ClientSetup.Tests -c Release -- --verify-gateway-login $helper
Push-Location arena
try { cargo test --locked --offline --features qa -- --test-threads=1 } finally { Pop-Location }
```

Windows 跨进程测试使用临时目录和合成的身份确认。独立网关测试在回环接口检查表单、WebSocket 协商和失败路径。两个测试都不会登录真实玩家或变更已部署网关。
