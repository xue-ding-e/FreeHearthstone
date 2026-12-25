# 训练型对战 AI 和改牌后的生态评估

调研截点为 2026 年 12 月 25 日。用户需要能重新训练、接入自己规则的代码。筛选时逐项检查模拟器、观测、合法动作、采样或自博弈、损失与优化、模型保存、对战评估、可获得依赖、许可证和卡池时代。阅读公开文档和 GitHub 固定提交中的源文件。没有把星数、宣传战绩、权重下载量或 README 的主张当作本项目实测结果。本文末尾另列本次在 FreeHearthstone 引擎上实际跑过的训练实验。

> 使用范围。以下是调研记录和一次已结束的实验。除非用户明确要求模型训练或平衡性评估，不运行下列实验，不纳入 CI、功能验收或版本发布。日常修复只做针对性回归。

## 1. 决策

第一优先研究 [HearthPilot 的训练主程序](https://github.com/AmazingAmbudance/HearthPilot/blob/68d106f076c76a85afa10b100650941428260a4a/exp/train_autostone.py)。它在这批项目中与目标最接近，包含标准对战模拟、神经网络搜索、自博弈数据、专家迭代、离线再训练和配对评估。作者的模型版本与本项目的构建、职业卡池及规则并不完全相同。重点迁移观测接口、训练过程和评测方法。胜负判定始终交给本项目锁定版本的规则核心。

第二优先研究 [RosettaRL 的训练与晋级验收](https://github.com/utilForever/RosettaStone/blob/f923778278f5cca97dbebee049bf081f162ffe5c/Documents/RosettaRLMVP.md)。适合为每一个新模型建立从零初始化、完整采集、优化、换边评估和候选晋级门槛。当前示范为固定狂野法师镜像，与全职业、全卡池的真实天梯有很大差距。

第三条研究线为 [Cardsformer](https://github.com/WannianXia/Cardsformer/tree/403e206164691a9b46c0f7b934711f2883db52f8)。它适合研究卡牌语义表示、未见卡牌泛化和合法候选动作打分。代码阅读价值高。本次核验没有找到同等明确的仓库许可标识，不把其中代码直接复制进发行版。

## 2. 横向比较

| 项目与核对版本 | 是否看见训练过程 | 强项 | 需要补足或核对 |
| --- | --- | --- | --- |
| [AmazingAmbudance/HearthPilot](https://github.com/AmazingAmbudance/HearthPilot/tree/68d106f076c76a85afa10b100650941428260a4a) · 2026-12-24 · AGPL-3.0 | 看见。训练、数据、评估等入口均有代码 | 现代标准环境、以实体和行动历史为输入、带搜索的教师策略、训练版本和锚点比较 | 推荐流程有初始检查点、词表和 GPU 服务依赖。需要单独核实能否从公开资料复现最终模型的全部原始训练数据 |
| [xingbofeng/hearthpilot-client](https://github.com/xingbofeng/hearthpilot-client/tree/f3ef31f98cb1385702675691ebcc3b61c861c10b) · 2026-12-24 · AGPL-3.0 | 有训练工作进程，依赖上游主训练器 | 作业管理、恢复、对手池、错误样本和成对评估界面 | 单独克隆工作台并不等于获得上游全套算法。先实现离线管线，暂不接入第三方实盘操作 |
| [utilForever/RosettaStone](https://github.com/utilForever/RosettaStone/tree/f923778278f5cca97dbebee049bf081f162ffe5c) · 2026-12-10 · AGPL-3.0 | 看见原生和 Python 两个训练入口 | C++、LibTorch、固定种子、回放容量和晋级规则，能比较前后端的训练一致性 | 可复现入门环境较窄，训练规模与真实强度需要独立验证 |
| [WannianXia/Cardsformer](https://github.com/WannianXia/Cardsformer/tree/403e206164691a9b46c0f7b934711f2883db52f8) · 2026-11-29 | 有轨迹生成、预测模型和策略学习代码 | Python 调用 .NET，候选动作与卡牌文本联合编码 | 仓库许可、旧版模拟器依赖、预训练嵌入、基准对手和显卡参数需复核 |
| [mlanning-builds/hearthstone-learning-lab](https://github.com/mlanning-builds/hearthstone-learning-lab/tree/59e64ba3a767f8ea092d9be68923323ce7137c36) · 2026-10-23 | 看见按回合采样、学习与评估 | 可解释的小型策略和教学笔记本 | 适合低门槛实验。公开平台没有识别出标准许可标识，不能直接假设可以再发布 |
| [NielsAI/hearthgym](https://github.com/NielsAI/hearthgym/tree/f9f52f3181c13b0497220352db3fa32f25113519) · 2025-05-15 | 核心是 Gymnasium 环境 | 环境重置、观测和 Python 交互思路 | 要另接训练器。依赖 Fireplace 的规则覆盖，未据此认定具备强模型训练闭环 |
| [ADockhorn/HearthstoneAICompetition](https://github.com/ADockhorn/HearthstoneAICompetition/tree/c73d7a732279f78e1c22ce87fd1ec7e79c2f1c41) · 2021-10-08 · AGPL-3.0 | 竞赛框架及对手接口 | 适合建立历史策略基线、能力对比与运行预算 | 单有竞赛环境不保证附有所有参赛队的训练代码 |
| [tehqin/EvoStone](https://github.com/tehqin/EvoStone/tree/b02431be45c8b1eeca797f9625312a7ffc0af673) · 2020-04-26 | 看见基于模拟器的评估和分布式搜索实现 | 搜索风格不同的牌组和策略，适合生态自动发现 | 依赖旧版 SabberStone。演化评估与训练神经决策模型是不同任务 |
| [sirmammingtonham/alphastone](https://github.com/sirmammingtonham/alphastone/tree/06e633b4b750c002d2d488334aa75b292482651d) · 2018-11-01 · Unlicense | 有自博弈、MCTS、训练和新旧模型对擂 | 结构短小，可以从控制流程开始读 | 早期基础卡集和较旧的 Python 依赖。作者实验范围很小 |
| [peter1591/hearthstone-ai](https://github.com/peter1591/hearthstone-ai/tree/c868b2a532c23ec4ff77b4f88f2ae37208416e8a) · 2018-03-01 | 有自博弈、优化器和评价器 | 适合理解 C++ 多线程执行器与模块分工 | 历史工具链、卡池和使用许可均需另核 |

日期是本次读取 GitHub 仓库元数据的最后推送时间，不能一概解读为训练代码最后一次更新。未识别许可证的项目只作为研究资料。上游声明的天梯段位、模型对比及在线能力没有在本项目复现。

## 3. 具体读码顺序

### HearthPilot

1. 先看[项目入口与实验流程](https://github.com/AmazingAmbudance/HearthPilot/tree/68d106f076c76a85afa10b100650941428260a4a)，确认检查点、实验命令、模拟器与 GPU 服务的职责。
2. 读 [`train_bc`](https://github.com/AmazingAmbudance/HearthPilot/blob/68d106f076c76a85afa10b100650941428260a4a/exp/train_autostone.py#L1860) 与 [保存检查点](https://github.com/AmazingAmbudance/HearthPilot/blob/68d106f076c76a85afa10b100650941428260a4a/exp/train_autostone.py#L584)，确定如何从示教轨迹建立初始选择模型，哪些字段随权重保存，哪些由词表和模型结构决定。
3. 读 [`train_exit_offline`](https://github.com/AmazingAmbudance/HearthPilot/blob/68d106f076c76a85afa10b100650941428260a4a/exp/train_autostone.py#L3703) 与 [`train_online`](https://github.com/AmazingAmbudance/HearthPilot/blob/68d106f076c76a85afa10b100650941428260a4a/exp/train_autostone.py#L3845)。注意训练种子与验证种子划分、初始模型与采样模型词表一致性、锚点约束和历史轨迹权重。这里的 online 是迭代采样训练，生产联机服不承担这些计算。
4. 读[对手抽样](https://github.com/AmazingAmbudance/HearthPilot/blob/68d106f076c76a85afa10b100650941428260a4a/exp/train_autostone.py#L2646)与[多世界估值](https://github.com/AmazingAmbudance/HearthPilot/blob/68d106f076c76a85afa10b100650941428260a4a/exp/AutoStoneMultiWorldTrain.cs)。推理时仅根据已公开信息抽样未知世界，不能把真实对手手牌、服务器完整牌序和种子作为特征。训练目标如果使用额外信息，须将教师与部署时输入严格分开。
5. [配套工作台](https://github.com/xingbofeng/hearthpilot-client/blob/f3ef31f98cb1385702675691ebcc3b61c861c10b/packages/hpc-sim-pilot/src/hpc_sim_pilot/training_worker.py) 中可以看到主训练器导入、对手池、轨迹生成和评估任务。独立化时保留采样分片清单、原始作业配置、过程日志、失败采样原因和恢复边界。

### RosettaRL、Cardsformer 与历史基线

- [RosettaRL 迭代](https://github.com/utilForever/RosettaStone/blob/f923778278f5cca97dbebee049bf081f162ffe5c/Extensions/RosettaRL/TrainingIteration.cpp)建立自博弈回放，生成训练批，调原生或 Python 训练入口，再生成候选。对照[晋级代码](https://github.com/utilForever/RosettaStone/blob/f923778278f5cca97dbebee049bf081f162ffe5c/Extensions/RosettaRL/ModelPromotion.cpp)，把数据是否有效、挑战者是否胜出和模型是否发布分开。
- Cardsformer 的策略入口本身很短，具体逻辑位于 [Algo/dmc.py](https://github.com/WannianXia/Cardsformer/blob/403e206164691a9b46c0f7b934711f2883db52f8/Algo/dmc.py)。这里能核到样本队列、候选分数回归、反向传播、梯度裁剪、优化器步进和向采样进程同步参数。另有 [gen_data.py](https://github.com/WannianXia/Cardsformer/blob/403e206164691a9b46c0f7b934711f2883db52f8/gen_data.py) 与 [train_prediction.py](https://github.com/WannianXia/Cardsformer/blob/403e206164691a9b46c0f7b934711f2883db52f8/train_prediction.py)。要验证已改版效果是否反映在模型输入中，不应把官方原牌文字当作当前自定义规则的最终语义。
- [AlphaStone 的 Coach](https://github.com/sirmammingtonham/alphastone/blob/06e633b4b750c002d2d488334aa75b292482651d/alphabot/Coach.py)能看到采样、新模型训练、对擂与回退。[peter1591 的训练说明](https://peter1591.github.io/hearthstone-ai/agents/train/gcc7/reinforcement_learning/)适合理解分工。[Evolving the Hearthstone Meta](https://arxiv.org/abs/1907.01623)可用于讨论传播到其他套牌的环境影响与调整成本。

## 4. 本次做过的本地训练

[BalanceLab 源码](../../tools/balance_lab/Program.cs)提供一个无联网、无本体依赖的诊断实验。它用本项目的 `IRuleEngine.View` 与 `Advance`，从当前玩家的真实合法动作中取候选。12 个特征的线性策略按 softmax 采样，使用回合终局胜负做 REINFORCE 更新。双方共享策略，并按自身胜负使用相反梯度符号。不调用大型训练模型，没有读取真人记录或训练第三方网络。

```powershell
$env:ArenaCardPool = 'black-empire'
dotnet run --project tools/balance_lab -c Release -- docs/handbook/examples/weapon-decks.txt ../balance-run-a 96 128
dotnet run --project tools/balance_lab -c Release -- docs/handbook/examples/weapon-decks.txt ../balance-run-b 96 128
```

输出目录必须全新。`plan.json` 绑定套牌、随机种子、特征和引擎，`checkpoint.json` 保留最终参数，`episodes.jsonl` 记录动作索引和每局结果，`summary.json` 汇总。输出目录放在源树之外以免误发。为复查随机性，两个目录独立运行，四个文件逐字节相同。该断言只覆盖本次硬件、.NET 和代码版本。

| 本机实测项 | 结果 |
| --- | --- |
| 训练 | 每次 96 局，12 个参数中 10 个改变 |
| 留出评估 | 128 个新种子，每个种子在两种先手安排和两种规则下各运行一次，共 512 局、58,335 次动作 |
| 卡效样本 | 256 对同种子同先手比较，其中 196 对至少有一个分支使用了「吸血药膏」。两个分支合计使用 557 次 |
| 后续攻击 | 默认和变体均出现 115 次同一武器跨回合攻击。攻击前后己方生命差之和为 −262 与 −163。89 对出现差异 |
| 结局 | 每个规则 44 胜、212 负、0 平。两种规则的配对胜负变化为 0 |
| 复查 | 记录 SHA-256 前 16 位为 `19b9d9b9c31ef18e`，参数为 `1ddf6f99db59c063`，摘要为 `508b5dbd0adb6f5c` |

**如何解释**。生命差包含攻击时受到的伤害。两个分支的汇总差不能直接归因成每次固定治疗数。实验只使用一组专用于武器的测试牌表，一个较弱的线性策略，默认规则训练后冻结，后续没有适应改牌。0 个胜负变化时重采样会退化为常数，因此程序不报告没有信息量的置信区间。它证明评估能分辨中间机制变化，无法证明环境中没有影响。上述样例不注入任何玩家的收藏。

## 5. 面向平衡团队的实施方案

```mermaid
flowchart TD
    A[冻结规则与卡池版本] --> B[准备配对场景和种子分组]
    B --> C[只提供当前玩家的可见视图]
    C --> D[搜索教师或基线策略]
    D --> E[同一版规则引擎执行]
    E --> F[保存轨迹与非法动作原因]
    F --> G[训练并保留候选模型]
    G --> H[交换先后手和对手复评]
    H --> I{训练与评测完整}
    I -->|否| J[隔离异常局并补充回归]
    I -->|是| K[比较新旧环境和关键分组]
    K --> L[人工评审是否发布房规]
```

### 单一规则来源

每个实验至少固定 engine、card_pool、effect_revision、observation_schema、action_schema、词表、训练参数、推理预算、随机流和套牌快照。禁止由 Python 侧再实现一次游戏伤害或目标合法性。模型只对合法候选排序，动作提交用当时可见候选索引，索引在状态变化后失效。保留术语的官方打印名称，额外效果标记独立显示在房规说明里。

### 实验矩阵

| 实验 | 固定部分 | 变化部分 | 能回答的问题 |
| --- | --- | --- | --- |
| 机制对照 | 牌序、场面、双方动作 | 单一效果 | 是否按预期结算 |
| 冻结策略 | 双方策略、起手、先手、套牌 | 单一规则快照 | 对现有构筑和行为的短期冲击 |
| 适应性训练 | 相同采样预算、历史对手池与未见种子 | 两臂各自重新训练 | 玩家适应后是否仍有优势 |
| 构筑搜索 | 卡池、资源上限与预算 | 允许按新规则调整牌表 | 是否出现意外组合或压制性构筑 |
| 元环境 | 分层抽样及样本权重 | 套牌使用率迭代 | 是否导致克制链断裂、环境单一化或职业消失 |

每个独立种子至少有当前规则与候选规则两臂，再交换先手。额外测交换策略、镜像套牌、不同玩家操作预算。相同起点并不保证双方走出不同动作后继续消耗相同随机数。要记录第一次分叉、分叉前的随机游标、来源、候选集合和索引。分叉后重新估计分布，不强制两个已经不同的游戏世界发生同一事件。

### 评价和准入

1. 将训练、模型挑选和最终留出分成不重叠的种子池。相同原始对局的镜像、截断、配对与复盘不能跨集合。再增加按职业、套牌原型和未见卡池划分的泛化组。
2. 每个对局记录成败、平局、超时、非法动作、引擎异常、对局长度、先手、抽到、进入手牌、可打出、真正打出、生效次数和触发来源。局面级差异和终局级差异分开。统计既报告所有分配对局，也报告触发样本。只筛选成功打出卡牌的样本会带来选择偏差。
3. 主要统计为等权配对差，以独立种子块为单位做置信区间。不同职业、套牌和对局长度分层报告。先通过小规模试验估计成对方差，再按最小有意义胜率差确定样本量。模型与规则切换次数多时预先登记主要指标，保留从未触碰的验证集合。
4. 实验报告同时列出每种构筑的对战矩阵、样本数、使用率熵、异常比例和资源上限。MCTS 节点数、设备、思考时长、估值延迟和每回合模型调用量必须可比。低强度基线无法替代高强度复测。
5. 发布流程由人确认。训练任务可以提出参数建议，不持有服务端运营权限，不直接写房规、线上天梯或任何玩家存档。新规则只影响随后锁定的对局。已开局继续使用原始快照。

## 6. 后续实现顺序

先补全模型输入的当前玩家视图和历史行动编码测试，做“换掉敌方真实手牌而不改变公开历史，观测必须保持一致”的回归。接着将本次简单特征策略替换为单独的模型进程，先验证小批量端到端数值一致性，再接入带搜索的教师采样。之后接对手池、晋级评估、失败重放和牌组搜索。长期环境稳定性需要先完成重点卡效及构筑覆盖，避免把模拟器遗漏误解为平衡信号。
