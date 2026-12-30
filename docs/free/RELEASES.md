# FreeHearthstone 公开发行记录

> 历史公开附件、发行标签和下载入口已撤下。下面的记录只用于审计历史，不是当前下载地址，也不代表当前提供在线服务。新的离线包必须从经过核验的源码重新构建。

## FreeHearthstone 0.9.0-preview.20 · Windows x64

普通玩家请下载 [CNB 单文件版](https://cnb.cool/xue-ding-e/FreeHearthstone/-/releases/download/platform-v0.9.0-preview.20/FreeHearthstone-Portable.exe) 或 [GitHub 单文件版](https://github.com/xue-ding-e/FreeHearthstone/releases/download/platform-v0.9.0-preview.20/FreeHearthstone-Portable.exe)，退出旧平台后双击启动。

需要安装向导可选 [CNB](https://cnb.cool/xue-ding-e/FreeHearthstone/-/releases/download/platform-v0.9.0-preview.20/FreeHearthstone-Setup.exe) 或 [GitHub](https://github.com/xue-ding-e/FreeHearthstone/releases/download/platform-v0.9.0-preview.20/FreeHearthstone-Setup.exe)。完整目录和命令行工具可选 [CNB ZIP](https://cnb.cool/xue-ding-e/FreeHearthstone/-/releases/download/platform-v0.9.0-preview.20/FreeHearthstone-Windows-x64.zip) 或 [GitHub ZIP](https://github.com/xue-ding-e/FreeHearthstone/releases/download/platform-v0.9.0-preview.20/FreeHearthstone-Windows-x64.zip)。

程序不含游戏本体，首次启动默认离线。公开发行不提供在线服务器、网关地址、玩家码或远程下载入口。服务端代码仅供本地学习和交流。

### 记住受邀服登录信息

- 在受邀服登录窗口勾选「在本机记住此服昵称和测试码」。玩家身份确认通过后，Windows 会按当前用户加密保存这两项信息。下次主动进入同一服务器，游戏就绪后自动尝试一次。
- 打开「连接方式 → 对战服 → 清除登录记录」即可忘记当前服务器。测试码被拒绝后重新输入。断网、超时和服务器繁忙时保留记录。
- 记录按服务器地址、端口和棋盘公钥隔离。离线模式、好友主机临时邀请和本地备份不包含这些登录信息。在共用电脑上请勿勾选。
- 新增自建网关的可选账号认证接口与账号文件生成工具，默认关闭。现有受邀服继续验证原玩家码，无需注册或输入战网密码。

[玩家登录说明](https://github.com/xue-ding-e/FreeHearthstone/blob/platform-v0.9.0-preview.20/docs/free/PLAY.md) · [自建服务器开发说明](https://github.com/xue-ding-e/FreeHearthstone/blob/platform-v0.9.0-preview.20/docs/free/GATEWAY-ACCESS.md)

| 文件 | 字节 | SHA-256 |
|---|---:|---|
| FreeHearthstone-Portable.exe | 111446016 | 31010114476ed4a8b46ed8222a7c86dcd16f01fa24bf343683599ad8a0f936bf |
| FreeHearthstone-Setup.exe | 111467008 | be8648c9873288cf9f0599c4f5934107f94d1e3d2456dec67bb95b103a6d4b6c |
| FreeHearthstone-Windows-x64.zip | 111357468 | 8cbf0d4b7d85490ef49742e717e8ec1dca8a4905e90e84f010ae8211c5671236 |
| SHA256SUMS.txt | 285 | b6edcfef2d3fff8f63a5b4a096d7e96fa09d97b68d685b8761343c763e07c2aa |
| BUILD.json | 5169 | 9ebff5fd119096f26a12bf18a8e4f725e58d2f0f6f66fcd057a91d9902db6bae |
| windows-x64.txt | 645 | f9a3190c6d1c49a0075e14a7ac517d1c3423fb27d264bcc7bfdf19f0592223b7 |

## FreeHearthstone 0.9.0-preview.19 · Windows x64

**第一次使用，只下 FreeHearthstone-Portable.exe。** 选一个站点，下载后双击即可打开平台，不用手动解压。

**[CNB 国内下载单文件版](https://cnb.cool/xue-ding-e/FreeHearthstone/-/releases/download/platform-v0.9.0-preview.19/FreeHearthstone-Portable.exe)** · **[GitHub 海外下载单文件版](https://github.com/xue-ding-e/FreeHearthstone/releases/download/platform-v0.9.0-preview.19/FreeHearthstone-Portable.exe)**

| 其他选择 | CNB 国内 | GitHub 海外 |
| --- | --- | --- |
| 安装向导，适合想要桌面快捷方式的玩家 | [下载安装版](https://cnb.cool/xue-ding-e/FreeHearthstone/-/releases/download/platform-v0.9.0-preview.19/FreeHearthstone-Setup.exe) | [下载安装版](https://github.com/xue-ding-e/FreeHearthstone/releases/download/platform-v0.9.0-preview.19/FreeHearthstone-Setup.exe) |
| 完整 ZIP，适合自行管理目录、命令行和示例 | [下载 ZIP](https://cnb.cool/xue-ding-e/FreeHearthstone/-/releases/download/platform-v0.9.0-preview.19/FreeHearthstone-Windows-x64.zip) | [下载 ZIP](https://github.com/xue-ding-e/FreeHearthstone/releases/download/platform-v0.9.0-preview.19/FreeHearthstone-Windows-x64.zip) |

以上三种包选一种即可。使用 ZIP 时完整解压并打开 FreeHearthstone.exe。Source code 是开发用源码。

### 本次更新

- 在「赛事」页或游戏内 F6 组队。支持职业、卡牌、扩展包和套牌禁选。新增独立线下裁判模式，支持暂停、撤销、重做和保存现场。
- 2v2 采用同牌序、同随机种子的双桌交换赛。四轮八局同分后继续完整加时。1v1 支持双局交换，服务端负责禁选时限、构筑和确认。
- 先结束的选手可以观战队友。公共赛事画面延时 60 秒，OB 由主办方单独授权。回放支持步进、跳转回合与倍速。赛中不要公开自己的牌序和私有日志。
- 游戏内展示使用本机英雄、外观、卡面和原生收藏搜索。新增狂野普通模式和 14 道内置谜题，保留原有单人玩法。
- 通过完整隔离 CI、四个 Windows 助手联调和六个临时身份的加密双桌测试。尚未组织四名真人在不同设备完成全程比赛。未结束的系列无法在服务进程重启后自动恢复。

### 第一次使用与升级

下载单文件版，正常退出旧平台后打开。首次默认离线。进入游戏需要自行安装受支持的 Windows 客户端，已验证版本 37.2.0.258741。程序使用独立副本，建议在 NTFS 盘上预留 15 GiB。请按提示先备份再更新。

平台可直接使用谜题和线下裁判台。四人约赛可选择「赛事主机」，仅向可信人员私发当次邀请。受邀服务器仍需单独授权。更多配置见 [赛事说明](https://github.com/xue-ding-e/FreeHearthstone/blob/platform-v0.9.0-preview.19/docs/free/TOURNAMENT.md)。

附件 SHA256SUMS.txt 用于核对下载文件。windows-x64.txt 是更新器校验 ZIP 使用的签名清单，签名范围不含 Windows 可执行文件的 Authenticode 证书。

| 文件 | 字节 | SHA-256 |
|---|---:|---|
| FreeHearthstone-Portable.exe | 111379968 | 4bc387a371983667c1ae2e5d56c5bc5d4c11913587dae3b5425e520f177741d2 |
| FreeHearthstone-Setup.exe | 111401472 | 0e70a59228e4bac7640de5ba07b7a59f931f065bba8924c5e70ed87ab2882567 |
| FreeHearthstone-Windows-x64.zip | 111291715 | cb615857b8cadd6be3497b3c8b92c1b015c05101810fc4ebeabd19eed1bfd410 |
| SHA256SUMS.txt | 285 | 81293a75249f124f670f49369c48554e0b07bfeb30239d2fa262ba470bc22e2c |
| BUILD.json | 5169 | d5a67d254a0672ccb800e82b5e0d5363c5b0c2c77265f5e21829e9fc89d1bcb4 |
| windows-x64.txt | 645 | 7be234ffd0c0104a0d1b0875355e50bbaf5f7ffc3c16c8455356064ac460fa94 |

## 0.9.0-preview.18 · Windows x64

2026 年 12 月 26 日公开发布。两个站点提供同一版本，普通玩家只下载 **FreeHearthstone-Portable.exe**。详见[从零开始](PLAY.md)和[更新与回退](../UPDATES.md)。

[CNB 发行页](https://cnb.cool/xue-ding-e/FreeHearthstone/-/releases/tag/platform-v0.9.0-preview.18) · [GitHub 发行页](https://github.com/xue-ding-e/FreeHearthstone/releases/tag/platform-v0.9.0-preview.18)

| 文件 | 字节 | SHA-256 |
| --- | ---: | --- |
| `FreeHearthstone-Portable.exe` | 111,163,392 | `dd3da0356afa50e2fda48f8886ede944c190d3e244edbd177923fc68cf919da4` |
| `FreeHearthstone-Setup.exe` | 111,184,896 | `6270f4872f9201cd86b7ffc2ccc92542396e3e94348bb93991bd3735f6c21c2c` |
| `FreeHearthstone-Windows-x64.zip` | 111,075,000 | `f6cf059d7a9b88cd0bfb6f5bcc68de29c7e93416e535d47f71d672c4d510c2a4` |

这里的预览版本号表示开发阶段。所有玩家都能下载同一套功能，受邀服的玩家码单独发放。无需玩家码即可使用平台谜题、离线游玩与好友直连。需要游戏内画面时使用自己的匹配游戏本体，验证版本为 37.2.0.258741。

### 公开开发过程

| 公开提交 | 内容 |
| --- | --- |
| `876a0d8` | 卡牌规则、构筑和印刷校验、双席协议及回放测试 |
| `b31d37f` | 桌面交互、天梯、断线恢复、游戏内谜题、存档和安装更新 |
| `309b861` | 默认离线、静态链接桌面运行库、首次安装回退凭据 |
| `8a11f1c` | 下载站提供两站单文件、安装向导与 ZIP 入口 |
| `e66ae8e` | 玩家指引与构建说明，公开标签 `platform-v0.9.0-preview.18` 的源码 |
| `68bc26c` | 对应本版 ZIP 的签名更新清单 |

两个 EXE 都携带上表的完整 ZIP 和同一份签名清单。清单签名用于更新校验，外层 EXE 尚无 Windows Authenticode 代码签名。校验文件和构建说明随版本保留。

### 验证范围

公开提交的隔离 CI 12 组通过，零跳过，另通过 100 项历史卡池检查。客户端绑定核对 4,730 项。7,161 个构筑印刷和 382 个经典编号分别通过逐牌功能验证。签名更新测试覆盖两种安装方式的接收、校验、解压和离线回退。测试不覆盖全部组合、每台新电脑的实际安装或两名玩家之间的真实画面。
