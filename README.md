# FreeHearthstone

FreeHearthstone 是一个非官方、非商业的 Windows 社区项目。它提供本机练习、好友对战、加密主机直连、个人牌库和可分享的谜题。需要游戏内画面时，使用你自己安装的受支持游戏版本。发行包不含游戏本体。

## 下载与启动

**Windows 版 0.9.0-preview.20 已开放下载。普通玩家只需下载 `FreeHearthstone-Portable.exe`，双击即可。** 退出旧平台后再启动。

| 单文件免安装版 | 发行说明和其他格式 |
| --- | --- |
| [**CNB 国内直接下载**](https://cnb.cool/xue-ding-e/FreeHearthstone/-/releases/download/platform-v0.9.0-preview.20/FreeHearthstone-Portable.exe) | [CNB 全部版本](https://cnb.cool/xue-ding-e/FreeHearthstone/-/releases) |
| [**GitHub 海外直接下载**](https://github.com/xue-ding-e/FreeHearthstone/releases/download/platform-v0.9.0-preview.20/FreeHearthstone-Portable.exe) | [GitHub 全部版本](https://github.com/xue-ding-e/FreeHearthstone/releases) |

新电脑第一次使用默认离线。公开包不预置对战服地址，不提供玩家码。可直接打开平台「谜题」练习。要进入游戏，请先在本机准备匹配的《炉石传说》，退出游戏和战网，点击「准备并进入游戏」。确认原版目录和独立副本位置，副本盘建议预留 15 GiB。联机双方请使用同一版本。

也可在 Release 附件中任选一个包。

| 文件 | 用法 |
| --- | --- |
| **FreeHearthstone-Portable.exe** | 推荐。单文件免安装，默认不内置站点预设，自动准备缓存，不弹安装向导 |
| FreeHearthstone-Setup.exe | 想创建快捷方式或指定解压位置时选安装向导 |
| FreeHearthstone-Windows-x64.zip | 想自行管理文件、使用命令行或查看示例时选完整包。解压到新目录，双击 `FreeHearthstone.exe` |

从 .17 及更早版本升级，请先下载一次新版单文件 EXE，正常退出旧平台后双击。旧版的更新器只会下载 ZIP。自 .18 起，点「版本与更新」选择站点后会自动校验、解压并切换。自动检查只查签名清单，下载由玩家选择。Source code 为开发用源码。

### 想玩哪一种

- **好友约战**。左下角选择对战服。自建受邀服需要部署者提供的玩家码，下载不需要。双方进入游戏后按 F6 选模式、选自己的套牌和好友，收到邀请的一方确认，双方按 F10 打开棋盘。
- **直接连接好友**。两边都选「连接方式」。主机填本机网卡地址和端口，进入游戏后开启主机并复制本次邀请。朋友选「加入主机」，填对方的可达地址和端口，再输入邀请。双方使用相同版本。外网需要已有端口映射或可达的虚拟局域网。直连不自动穿透 NAT。
- **离线**。选择「离线」后进入本机副本。需要完全离线时一并关闭版本检查。可在游戏内确认是否接受本机 AI 提出的补卡请求。
- **谜题工坊**。直接打开桌面的「谜题」，无需启动游戏或连接服务器。可以编辑题目、撤销操作、导出及粘贴分享码，题目在平台的规则界面运行。
- **本地配置与备份**。在「工具 → 本机诊断 → 本地配置与备份」按项勾选导出平台配置、游戏存档与整体进度、个人牌库、本地主机房规和本机对战数据为 `.fhb`；导入先校验预览，只恢复所选项目并自动备份当前数据。游戏运行时只能查看；玩家码、邀请、设备私钥、日志和游戏程序不在备份内。详见玩家指引。

## 指引

[玩家完整指引](docs/free/PLAY.md) · [给本机 AI 的使用说明](docs/free/AGENT.md) · [可安装 Skill](community/skills/freehearthstone/SKILL.md) · [谜题格式和可运行模板](docs/free/PUZZLES.md) · [开发、构建和发布](docs/free/BUILD.md) · [训练代码调研](docs/handbook/AI-TRAINING.md)

## 版本边界

本版验证的 Windows 游戏构建为 37.2.0.258741。6,544 个独立构筑印刷、617 个等效历史印刷进入狂野规则候选，具体能否参战还取决于职业、格式、主副牌、开局和房规。逐张测试不能覆盖所有卡牌组合、鼠标操作与显示效果。请用 `deck_diagnose` 检查整套牌。遇到问题可在「工具」页导出脱敏排障包。不要上传原版游戏、玩家码、存档或原始日志。

本版中「吸血药膏」保留 1 费，默认使当前武器获得持续吸血。普通换武器不会继承，「弑君」按保留附魔的规则处理。详见[玩家指引](docs/free/PLAY.md)。

## 本版新增

[0.9.0-preview.20 的文件校验和开发记录](docs/free/RELEASES.md) · [升级与回退](docs/UPDATES.md)

- 牌库支持多选、拖放排序、批量导出和可恢复删除。
- 匹配包含普通模式与标准、狂野两条天梯。约战等待时可修改套牌，对局仍保留时可重新连接。
- 游戏内可用 F7 调整当前存档，F12 打开谜题。桌面练习仍可单独使用。
- 本仓公开开发改动和玩家发行包。每个发行版本只维护一套程序，下载站提供同一份内容。

## 代码与来源

此版本基于 [SoloStone](https://github.com/KeyStarr/SoloStone) 和 SabberStone 开源组件扩展。界面采用原创插画。使用的历史程序集名和存档名保留兼容性。请阅读 [LICENSE](LICENSE)、[附加许可](LICENSE-ADDITIONAL-PERMISSION.md)、[NOTICE](NOTICE) 和 [Rune 许可说明](arena/NOTICES.md)。旧版技术文档描述对应的原始组件，当前发行入口以本页与 `docs/free/` 为准。

本项目与暴雪娱乐无隶属、赞助或认可关系。请勿向任何社区项目提供战网密码、登录会话或支付信息。
