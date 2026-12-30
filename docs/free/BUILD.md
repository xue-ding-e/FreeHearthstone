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

维护者通过隔离 CI 出包。三个玩家入口使用同一份 ZIP，公开构建、封装与签名均拒绝非空站点列表。下列命令说明原生构建输入，普通玩家可直接从 [CNB](https://cnb.cool/xue-ding-e/FreeHearthstone/-/releases) 或 [GitHub](https://github.com/xue-ding-e/FreeHearthstone/releases) 下载。

1. 从源码版本标签检出独立工作树。保留 `references/game`、`references/bepinex` 为本机不纳入版本控制的目录。按 [基础构建说明](../BUILDING.md) 准备本机拥有且经核验的参考库。不要从聊天附件加载不明 DLL。
2. 准备 `.ci/offline-runtime.json` 锁定的程序基线，按 SHA-256 校验。它仅作为加载器和许可基线使用。请使用[已公开的历史构建基线](https://github.com/xue-ding-e/Hearthstone-Offline-Unlocked/releases/download/platform-v0.9.0-preview.7/HOU-OfflineRuntime-0.9.0-preview.7.zip)或持有的同摘要副本。不要给构建工具提供已经安装的玩家目录。缺少此文件仍可运行独立规则和谜题。
3. 本地化输入使用 [HearthstoneJSON 258741 简体资料](https://api.hearthstonejson.com/v1/258741/zhCN/cards.json)，检查 `installer/ArenaCardIndex/Program.cs` 固定的 SHA-256。不能用 latest 替代。公开源码不内置本机客户端采集的词表。发行中只以官方打印名称展示，无法精确核对的 ID 原样显示。
4. 公开发行的 `FreeHearthstone.servers.json` 固定为 `[]`，不内置任何站点地址。自建研究包可以在仓库外准备站点清单，清单只能含部署者自己控制的地址和 P-256 棋盘验签公钥，不能写入公开 Release、玩家包、玩家码、私钥或真实运营配置。
5. 在全新临时目录中构建。下列环境变量表示维护者在当前终端提供的绝对路径，未配置时不可直接照抄运行。

```powershell
$revision = git rev-parse HEAD
& ./installer/Build-FreeHearthstone.ps1 -Stage $env:FH_STAGE -Baseline $env:FH_BASELINE -Names $env:FH_NAMES -Version '0.9.0-preview.21' -Revision $revision -Distribution
```

该脚本重新构建规则、插件、监护程序、桌面、CLI、Unicode 兼容加载器、卡名索引、主机桥接和本机工具。所有中间文件必须留在隔离环境。应用包只取 `windows-x64` 的明确发行文件，再加玩家说明、Skill、原创题目和许可。在打包节点验证源码、基线、组件版本与 SHA-256。对 ZIP 做成员白名单和二次解压验证。不要分发工作目录、管理后台、玩家凭证或含参考库的中间输出。

`-Distribution` 将本次打包索引和服务端准入逐行核对，用固定版本官方资料检查独立印刷和等效印刷的卡面属性，然后执行程序包自检、助手接口、17 条反馈套牌和谜题回归。文档、示例和许可直接取自指定提交。随后 `Build-FreeLaunchers.ps1` 用同一份 ZIP 生成两个入口，逐一完成实际解压和自检。`delivery` 中包含以下文件。

| 文件 | 发布用途 |
| --- | --- |
| `FreeHearthstone-Portable.exe` | 普通玩家首选。单文件直接启动，保留随包的站点配置、工具和许可 |
| `FreeHearthstone-Setup.exe` | 选择安装方式、创建快捷方式或指定解压位置 |
| `FreeHearthstone-Windows-x64.zip` | 完整目录，也是原签名更新通道唯一使用的程序包 |
| `BUILD.json` 和 `SHA256SUMS.txt` | 前者记录 ZIP 成员，后者记录 ZIP 和两个 EXE 的摘要 |

发行时两站都上传三个程序包，在 Release 顶部先列出单文件入口，标明三者任选其一。匿名回读并逐一核对字节数和 SHA-256。任何一个程序未完成校验都不能作为本版完整交付。构建过程不签发更新清单、不推送、不部署。

### 签发和发布

在已获授权、持有原发布身份的 Windows 电脑上，从刚才构建的同一干净公开提交执行下列命令。`FH_PUBLISH` 指向新的工作目录，`FH_SIGNING_KEY` 只用于选择本机已有的不可导出签名身份。不要向他人发送密钥或把签名身份写进项目。

```powershell
& ./installer/Complete-FreeRelease.ps1 -InputDelivery "$env:FH_STAGE/delivery" -Output $env:FH_PUBLISH -SigningKeyName $env:FH_SIGNING_KEY
```

脚本逐项回读 ZIP 和清单，校验发布身份，生成签名版本清单，再以同一 ZIP 和凭据重建两个入口。只发布 `FH_PUBLISH/delivery` 中核验过的两个 EXE、ZIP、BUILD.json、SHA256SUMS.txt 和 windows-x64.txt。两站使用同一内容，公开仓保留开发阶段的线性提交。签名覆盖 ZIP 更新清单，外层 Windows 代码签名另行核对。

站点配置中用 `release_tag`、`release_digest`、`portable_digest` 和 `setup_digest` 记录标签及三项 SHA-256。主按钮默认下载单文件版，页面另有完整 ZIP 和安装向导。没有后两项时，保留旧版 ZIP 页面。

### 全量单卡功能回归

发行构建的 `-Distribution` 会在私有构建目录单独编译 `NativeMatchTests.dll`，再用 `python -X utf8 -B tools/verify_native_printings.py <本次测试程序集> <固定版本简体卡表> <新报告目录> --jobs 4` 按 DBF 排序分组。每个印刷使用独立功能夹具，验证原生选项、实际出牌记录、选择续接和读档。以每组预期的完整 ID 顺序检查缺失、错序和重复。任一失败、跳过或空报告都会中止出包。覆盖表记录汇总，测试程序集、原始卡表和分组日志留在本机。此测试不操作玩家游戏，不比较胜率。组合效果、真实鼠标预测和动画仍需专项验收。

在持有本机经典目录的 Windows 验收机上，可同时指定 `-ClassicCache <经典卡表文件>`。程序在独立进程读取该表，以固定版本 ID、DBF 和卡牌类型逐项核对已收藏范围的出牌结果。包内只放汇总数字。本机经典目录及测试报告明细不进入发行包，未提供该参数时不计入经典验收。

## 默认发行与阻断

每次产品更新都由受信维护环境运行完整发布流程。CI 只在隔离容器里编译和测试，不持有仓库写入权限、签名密钥或服务端管理凭据。测试失败、跳过或回执与源提交不一致都会阻断发布。修复并重跑后继续原版本。公开源码包含这两个离线核验命令。

```powershell
python -B tools/release_gate.py ci --repo . --revision $revision --job $env:FH_JOB
python -B tools/release_gate.py delivery --revision $revision --tag $env:FH_TAG --directory $env:FH_SEALED
```

发布控制端在隔离 CI、Windows 构建、签名与回读通过后提交发布。线上同一版附件必须一致。先完成 CNB 与 GitHub 两站的附件核对，再发布签名更新清单。发行流程不切换对战服务。失败时保留已完成的凭据和回退点，同名标签、已公开附件和不同摘要的草稿不得覆盖。

## 验签与镜像

版本清单为仓库主线的 `updates/windows-x64.txt`。五行 ASCII，均以 LF 结束。前三项分别是平台标识 `FreeHearthstone/windows-x64/1`、发布标签、ZIP 字节数。第四行为小写 SHA-256，第五行是对前四行含换行字节的 RSA-3072 SHA-256 PKCS#1 签名，使用 Base64。应用程序内只有验签公钥。发行密钥单独保存，不打包、不上传。

程序只从两个固定发布仓获取清单，不接受房间、玩家或任意服务器下发的更新 URL。数字版本比较排除降级，稳定版不追预览版，两个站同版本摘要冲突时拒绝。自动检查只查询版本。玩家主动选择下载并更新后，程序校验、解压并按已选方式切换，详见[更新与回退](../UPDATES.md)。若运营自己的分支，必须先根据自有发行身份替换两个仓库、验签公钥及站点跳转白名单，切勿冒用原发行身份。

## 服务器和主机

普通部署使用 `SoloStone.Server.Host` 及 `SoloStone.Platform`，参见 [运维说明](../SERVER-OPERATIONS.md)。启用游戏内投影的运营者在自己的可信环境内构建 `server/native/SoloStone.NativePlatform`，并自行提供合法的本地参考程序集。加密主机模式只在玩家显式选择时临时启动，两个席位用不同的会话能力，临时 TLS 证书和棋盘验签身份由本次邀请绑定，主机退出即失效。

双站发布后核对六个附件。签名清单写入公开仓 `updates/windows-x64.txt` 前，确认两个站点的 ZIP 均与清单一致。切换网关和规则服务之前备份配置、程序指针与服务端状态，核验无活动对局。新版本页面用不缓存的 302 跳转至固定发布站。旧版入口继续支持下载 ZIP，受邀游戏连接单独鉴权。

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

## 自建站点的登录方式

现有网关保留测试码准入。可选账号认证是独立的网关扩展，默认关闭。[账号文件、准入策略和联调](GATEWAY-ACCESS.md)说明了自建站点的可选方案。Windows 平台的本机记忆只用于已获准进入的测试服。玩家操作见[登录指引](PLAY.md#在本机记住同一台对战服的登录信息)。
