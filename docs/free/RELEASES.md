# FreeHearthstone 公开发行记录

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
