# 开发者复现与发布

## 构建范围

FreeHearthstone 的源代码保留了历史项目中的命名空间和文件布局。外部入口为 FreeHearthstone.exe，控制台适配器为 fh.exe。保留兼容的程序集名、协议和存档目录，避免操作系统把现有玩家当成全新账号。

| 目录 | 内容 |
| --- | --- |
| `arena/` | Rust + Rune 桌面、键鼠交互、窗口与离线场景预览 |
| `installer/SoloStone.ClientSetup/` | Windows 启动器、版本验证、进程归属、个人资料、授权管道 |
| `installer/FreeHearthstone.Cli/` | 不依赖外部 SDK 的控制台入口 |
| `server/src/SoloStone.LocalPlay/Automation/` | MCP、JSON Lines、谜题面板和桌面控制协议适配器 |
| `server/src/SoloStone.Server.Rules/Community/` | 题目文档、回放、可见视图、初始条件、目标与注册 |
| `engine/` | 卡牌、规则状态、随机选择与动作结算 |
| `plugin/` | 用户持有的游戏副本中使用的本地组件 |
| `server/src/` | 规则服务、管理平台、客户端、站点网关、消息协议 |
| `server/native/FreeHearthstone.PeerBoard/` | 主机模式下只在本机启动的独立棋盘适配器 |
| `community/` | 可编辑模板和可供玩家侧 AI 使用的 Skill |

## 开发要求

.NET SDK 版本查看 `global.json`，本版为 10.0.402。Windows 发行构建使用 PowerShell 7.4 或以上、Python 3.10 或以上、Git、Rust MSVC 和 Visual Studio C++ 构建工具。Rust 工具链及 Rune 修订分别在 `arena/rust-toolchain.toml`、`arena/Cargo.lock`。为了隔离发布，构建脚本只使用本地 Cargo 缓存。首次准备可在开发机从可信源运行 `cargo fetch --locked`，随后离线构建。

普通规则和谜题测试不需要官方客户端。不能将游戏 DLL、战网凭据或本地存档传给构建机。

```powershell
$env:ArenaCardPool = 'black-empire'
dotnet run --project server/tests/FreeHearthstone.Community.Tests -c Release
dotnet run --project server/tests/SoloStone.Server.Integration.Tests -c Release -- --puzzles
dotnet run --project server/tests/SoloStone.Server.Integration.Tests -c Release -- --direct
dotnet run --project server/tests/SoloStone.PlayerGateway.Tests -c Release
dotnet run --project installer/SoloStone.ClientSetup.Tests -c Release -- --distribution
dotnet run --project tests/engine-proof -c Release -- --constructed-repeat-only
foreach ($group in 'weapon-lifetime','wild-rogue','wild-constructed','wild-event','wild-shadow','wild-hand','wild-discard') {
    dotnet run --project tests/engine-proof -c Release -- "--$group-only"
    if ($LASTEXITCODE) { throw "failed $group" }
}
dotnet run --project server/tests/SoloStone.Server.Rules.Tests -c Release -- --tuning
dotnet run --project server/tests/SoloStone.MatchLab.Tests -c Release -- --board-only
dotnet run --project tests/recipe-picker -c Release
dotnet run --project server/tests/SoloStone.Server.Rules.Tests -c Release -- --constructed-identities
python -B tools/constructed_ids.py $env:FH_NAMES --check
# Run after building the index in the staging area
python -B tools/wild_coverage.py "$env:FH_STAGE/catalog.tsv" $env:FH_NAMES "$env:FH_STAGE/coverage"
dotnet run --project tests/shop -c Release -- --crafting-only
Push-Location arena
cargo test --locked --offline --features qa -- --test-threads=1
Pop-Location
```

完整套件入口为 `python -X utf8 tests/run.py --artifacts <独立目录> -j 2`。带本体的套件使用有权限的专属测试机。测试环境中历史版本导出、参考动画资料或 Mono 不齐时，准确记录跳过的名称。既有金标、严禁泄露真实对手手牌和分阶段校验均需保留。

## Windows 程序包

1. 从源码版本标签检出独立工作树。保留 `references/game`、`references/bepinex` 为本机不纳入版本控制的目录。按 [基础构建说明](../BUILDING.md) 准备本机拥有且经核验的参考库。不要从聊天附件加载不明 DLL。
2. 准备 `.ci/offline-runtime.json` 锁定的程序基线，按 SHA-256 校验。它仅作为加载器和许可基线使用。请使用[已公开的历史构建基线](https://github.com/xue-ding-e/Hearthstone-Offline-Unlocked/releases/download/platform-v0.9.0-preview.7/HOU-OfflineRuntime-0.9.0-preview.7.zip)或持有的同摘要副本。不要给构建工具提供已经安装的玩家目录。缺少此文件仍可运行独立规则和谜题。
3. 本地化输入使用 [HearthstoneJSON 258741 简体资料](https://api.hearthstonejson.com/v1/258741/zhCN/cards.json)，检查 `installer/ArenaCardIndex/Program.cs` 固定的 SHA-256。不能用 latest 替代。公开源码不内置本机客户端采集的词表。发行中只以官方打印名称展示，无法精确核对的 ID 原样显示。
4. 如需发布站点预设，准备一份 `FreeHearthstone.servers.json`。文件只能含公开的地址及 P-256 棋盘验签公钥。不要写玩家码、私钥或内网管理参数。不带此参数时，初次启动使用离线模式。
5. 在全新临时目录中构建。下列环境变量表示维护者在当前终端提供的绝对路径，未配置时不可直接照抄运行。

```powershell
$revision = git rev-parse HEAD
& ./installer/Build-FreeHearthstone.ps1 -Stage $env:FH_STAGE -Baseline $env:FH_BASELINE -Names $env:FH_NAMES -Version '0.9.0-preview.17' -Revision $revision -ServerList $env:FH_PRESETS
python -X utf8 tools/verify_free_client.py "$env:FH_STAGE/windows-x64"
```

该脚本重新构建规则、插件、监护程序、桌面、CLI、Unicode 兼容加载器、卡名索引、主机桥接和本机工具。所有中间文件必须留在隔离环境。应用包只取 `windows-x64` 的明确发行文件，再加玩家说明、Skill、原创题目和许可。在打包节点验证源码、基线、组件版本与 SHA-256。对 ZIP 做成员白名单和二次解压验证。不要分发工作目录、管理后台、玩家凭证或含参考库的中间输出。

## 重现单文件免安装版

`platform-v0.9.0-preview.17` 的原 ZIP 和签名清单保持不变。构建入口的源码见本分支 `installer/FreeHearthstone.Portable`。使用本次 Release 原始的 `FreeHearthstone-Windows-x64.zip`、`BUILD.json` 和 `windows-x64.txt`，将 `FH_RELEASE` 指向存放三者的目录，`FH_STAGE` 指向源码目录以外的新目录。请先核对发布来源和清单摘要。

```powershell
$receipt = Get-Content "$env:FH_RELEASE/BUILD.json" -Raw | ConvertFrom-Json
& ./installer/Build-FreePortable.ps1 -Archive "$env:FH_RELEASE/FreeHearthstone-Windows-x64.zip" -Version '0.9.0-preview.17' -ExpectedSha256 $receipt.sha256 -SignedFeed "$env:FH_RELEASE/windows-x64.txt" -Output $env:FH_STAGE
dotnet run --project installer/SoloStone.ClientSetup.Tests -c Release -- --distribution
```

脚本单独运行 `FreeHearthstone-Portable.exe --self-test`，校验原签名清单、内嵌 ZIP、程序版本、解压结果以及原启动器的组件自检。实际入口在 `%LOCALAPPDATA%\FreeHearthstone\Portable` 下按 ZIP 摘要隔离缓存，复用前检查内容，异常缓存另存后再恢复。它不创建快捷方式、不修改用户的安装偏好。站点配置、工具和许可来自同一 ZIP。切勿把私有中间产物或开发目录当作附件。

发行时将单文件 EXE 添加到对应版本的 Release。保留已发布的 ZIP、签名清单、`SHA256SUMS.txt` 和 `BUILD.json`。在发行说明开头明确推荐单文件 EXE，附其独立 SHA-256 和对应的入口源码。签名覆盖 ZIP 更新清单，外层 EXE 没有 Windows 代码签名。

## 验签与镜像

版本清单为仓库主线的 `updates/windows-x64.txt`。五行 ASCII，均以 LF 结束。前三项分别是平台标识 `FreeHearthstone/windows-x64/1`、发布标签、ZIP 字节数。第四行为小写 SHA-256，第五行是对前四行含换行字节的 RSA-3072 SHA-256 PKCS#1 签名，使用 Base64。应用程序内只有验签公钥。发行密钥单独保存，不打包、不上传。

程序只从两个固定发布仓获取清单，不接受房间、玩家或任意服务器下发的更新 URL。数字版本比较排除降级，稳定版不追预览版，两个站同版本摘要冲突时拒绝。下载由玩家主动选择，写入新文件并核对长度与摘要后再提交，不会自动执行。若运营自己的分支，必须先根据自有发行身份替换两个仓库、验签公钥及站点跳转白名单，切勿冒用原发行身份。

## 服务器和主机

普通部署使用 `SoloStone.Server.Host` 及 `SoloStone.Platform`，参见 [运维说明](../SERVER-OPERATIONS.md)。启用游戏内投影的运营者在自己的可信环境内构建 `server/native/SoloStone.NativePlatform`，并自行提供合法的本地参考程序集。加密主机模式只在玩家显式选择时临时启动，两个席位用不同的会话能力，临时 TLS 证书和棋盘验签身份由本次邀请绑定，主机退出即失效。

公共站点采用 `release_tag` 与 `release_digest` 指定已发布版本。下载路由只重定向，`/hs/play` 单独鉴权。更新顺序是双站上传、匿名回读、签署清单、发布清单、切换网关、分别检查 301 和受邀 WSS。若资源不可用，保持旧版本并回退路由。旧版的本地文件模式保留作兼容。

## 开发接口

```mermaid
flowchart TD
    A[Rune 桌面] --> B[Windows 启动器]
    C[fh CLI] --> D[工具注册表]
    E[MCP stdio] --> D
    D --> F[本机授权管道]
    F --> B
    B --> G[所选游戏进程]
    G --> H[联机助手]
    H --> I[WSS 对战服]
    H --> J[TLS 玩家主机]
    D --> K[谜题引擎]
    A --> L[本机工坊进程]
    L --> K
    I --> M[同一规则核心]
    J --> M
    K --> M
    M --> N[当前席位可见投影]
```

玩家的真实手牌、卡组历史和账号信息不写入更新器。个人库属于本机。客户端操作、适配器或规则变化分别维护测试，避免把图形层耦合到线上协议。全量验收不代表已在两台外网电脑上完成实际游玩。
