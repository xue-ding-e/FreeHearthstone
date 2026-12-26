# FreeHearthstone

FreeHearthstone 是一个非官方、非商业的 Windows 社区项目。它提供本机练习、好友对战、加密主机直连、个人牌库和可分享的谜题。需要游戏内画面时，使用你自己安装的受支持游戏版本。发行包不含游戏本体。

## 下载与启动

**普通玩家只下载 `FreeHearthstone-Portable.exe`，双击就能打开平台。** Windows x64 预览版 0.9.0-preview.17，两个站点任选一个。

**[CNB 国内下载单文件版](https://cnb.cool/xue-ding-e/FreeHearthstone/-/releases/download/platform-v0.9.0-preview.17/FreeHearthstone-Portable.exe)** · **[GitHub 海外下载单文件版](https://github.com/xue-ding-e/FreeHearthstone/releases/download/platform-v0.9.0-preview.17/FreeHearthstone-Portable.exe)**

单文件版自带预设站点和完整组件。首次打开会自动准备本机缓存，无需选择安装目录或手动解压。已有旧平台时，请先正常退出。

想自行管理文件、使用命令行或查看示例，可从 [CNB 发行页](https://cnb.cool/xue-ding-e/freehearthstone/-/releases) 或 [GitHub 发行页](https://github.com/xue-ding-e/FreeHearthstone/releases) 选择 `FreeHearthstone-Windows-x64.zip`，完整解压后双击 `FreeHearthstone.exe`。两种包选一个即可。Source code 是开发用源码。

自动检查只查询签名版本清单。可在「工具 → 版本与更新」关闭检查。玩家选择下载后，预览版 .17 的更新器仍获取原有 ZIP。

### 想玩哪一种

- **好友约战**。左下角选择对战服。受邀服需要单独的玩家码，下载不需要。双方进入游戏后按 F6 选模式、选自己的套牌和好友，收到邀请的一方确认，双方按 F10 打开棋盘。
- **直接连接好友**。两边都选「连接方式」。主机填本机网卡地址和端口，进入游戏后开启主机并复制本次邀请。朋友选「加入主机」，填对方的可达地址和端口，再输入邀请。双方使用相同版本。外网需要已有端口映射或可达的虚拟局域网。直连不自动穿透 NAT。
- **离线**。选择「离线」后进入本机副本。需要完全离线时一并关闭版本检查。可在游戏内确认是否接受本机 AI 提出的补卡请求。
- **谜题工坊**。直接打开桌面的「谜题」，无需启动游戏或连接服务器。可以编辑题目、撤销操作、导出及粘贴分享码，题目在平台的规则界面运行。
- **本地配置与备份**。在「工具 → 本机诊断 → 本地配置与备份」按项勾选导出平台配置、游戏存档与整体进度、个人牌库、本地主机房规和本机对战数据为 `.fhb`；导入先校验预览，只恢复所选项目并自动备份当前数据。游戏运行时只能查看；玩家码、邀请、设备私钥、日志和游戏程序不在备份内。详见玩家指引。

## 指引

[玩家完整指引](docs/free/PLAY.md) · [给本机 AI 的使用说明](docs/free/AGENT.md) · [可安装 Skill](community/skills/freehearthstone/SKILL.md) · [谜题格式和可运行模板](docs/free/PUZZLES.md) · [开发、构建和发布](docs/free/BUILD.md) · [训练代码调研](docs/handbook/AI-TRAINING.md)

## 版本边界

当前 Windows 参考构建为 37.2.0.258741。游戏主页按 F7 查看全卡与外观设置。预览版 0.9.0-preview.17 的狂野收藏有 6,541 个普通构筑编号，4,184 个进入对战候选池。可用随包的 `deck_diagnose` 逐张检查暂缺的规则。支持范围按具体卡牌和规则版本核验。已能保存一段代码不保证其中的卡全部能进入对战。所有公开安装包必须保留牌表及用户数据的完整性检查。若出现问题，请先在「工具」页导出脱敏排障包。不要公开上传游戏文件、玩家码、个人存档或未脱敏日志。

本版中「吸血药膏」保留 1 费，默认使当前武器获得持续吸血。普通换武器不会继承，「弑君」按保留附魔的规则处理。详见[玩家指引](docs/free/PLAY.md)。

## 代码与来源

此版本基于 [SoloStone](https://github.com/KeyStarr/SoloStone) 和 SabberStone 开源组件扩展。界面采用原创插画。使用的历史程序集名和存档名保留兼容性。请阅读 [LICENSE](LICENSE)、[附加许可](LICENSE-ADDITIONAL-PERMISSION.md)、[NOTICE](NOTICE) 和 [Rune 许可说明](arena/NOTICES.md)。旧版技术文档描述对应的原始组件，当前发行入口以本页与 `docs/free/` 为准。

本项目与暴雪娱乐无隶属、赞助或认可关系。请勿向任何社区项目提供战网密码、登录会话或支付信息。
