# FreeHearthstone

FreeHearthstone 是一个非官方、非商业的 Windows 社区项目。它提供本机练习、好友对战、加密主机直连、个人牌库和可分享的谜题。需要游戏内画面时，使用你自己安装的受支持游戏版本。发行包不含游戏本体。

## 下载与启动

| 下载站 | 适合谁 |
| --- | --- |
| [CNB 国内下载](https://cnb.cool/xue-ding-e/freehearthstone/-/releases) | 国内用户建议先选这里 |
| [GitHub 海外下载](https://github.com/xue-ding-e/FreeHearthstone/releases) | 在海外或使用 GitHub 更方便的玩家 |

在对应版本的 **Release 附件** 中下载 `FreeHearthstone-Windows-x64.zip`，完整解压，双击 `FreeHearthstone.exe`。请保留同目录的服务器配置与辅助文件。普通玩家不需要安装编程工具。平台会在启动时检查签名版本清单，可在「工具 → 版本与更新」关闭自动检查。它会等你选择站点，再下载和验证新版。程序不会自动替换正在运行的文件。

### 想玩哪一种

- **好友约战**。左下角选择对战服。受邀服需要单独的玩家码，下载不需要。双方进入游戏后按 F6 选模式、选自己的套牌和好友，收到邀请的一方确认，双方按 F10 打开棋盘。
- **直接连接好友**。两边都选「连接方式」。主机填本机网卡地址和端口，进入游戏后开启主机并复制本次邀请。朋友选「加入主机」，填对方的可达地址和端口，再输入邀请。双方使用相同版本。外网需要已有端口映射或可达的虚拟局域网。直连不自动穿透 NAT。
- **离线**。选择「离线」后进入本机副本。需要完全离线时一并关闭版本检查。可在游戏内确认是否接受本机 AI 提出的补卡请求。
- **谜题工坊**。直接打开桌面的「谜题」，无需启动游戏或连接服务器。可以编辑题目、撤销操作、导出及粘贴分享码，题目在平台的规则界面运行。

## 指引

[玩家完整指引](docs/free/PLAY.md) · [给本机 AI 的使用说明](docs/free/AGENT.md) · [可安装 Skill](community/skills/freehearthstone/SKILL.md) · [谜题格式和可运行模板](docs/free/PUZZLES.md) · [开发、构建和发布](docs/free/BUILD.md) · [训练代码调研](docs/handbook/AI-TRAINING.md)

## 版本边界

当前 Windows 参考构建为 37.2.0.258741。游戏主页按 F7 查看全卡与外观设置。预览版 0.9.0-preview.15 的狂野收藏有 6,541 个普通构筑编号，4,184 个进入对战候选池。可用随包的 `deck_diagnose` 逐张检查暂缺的规则。支持范围按具体卡牌和规则版本核验。已能保存一段代码不保证其中的卡全部能进入对战。所有公开安装包必须保留牌表及用户数据的完整性检查。若出现问题，请先在「工具」页导出脱敏排障包。不要公开上传游戏文件、玩家码、个人存档或未脱敏日志。

## 代码与来源

此版本基于 [SoloStone](https://github.com/KeyStarr/SoloStone) 和 SabberStone 开源组件扩展。界面采用原创插画。使用的历史程序集名和存档名保留兼容性。请阅读 [LICENSE](LICENSE)、[附加许可](LICENSE-ADDITIONAL-PERMISSION.md)、[NOTICE](NOTICE) 和 [Rune 许可说明](arena/NOTICES.md)。旧版技术文档描述对应的原始组件，当前发行入口以本页与 `docs/free/` 为准。

本项目与暴雪娱乐无隶属、赞助或认可关系。请勿向任何社区项目提供战网密码、登录会话或支付信息。
