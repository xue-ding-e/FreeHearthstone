# 历史对局回放

在仓库根目录运行 `python -X utf8 tests/run.py --suite goldens`。五组记录及历史结构自检的范围见[测试说明](../docs/TESTING.md#goldens)。核对单组时可用同一次构建的 `HsSim.dll goldens check tests/goldens/core-reprints.json`。

## Core 重印奥秘的状态兼容

旧版回放由 `Game.HistoricalCardReplay` 识别，涵盖 schema 2 和未记录随机池策略的旧版 schema 3。该规则集没有暗月奥秘计数。当前构筑对局即使手里没有依赖计数的牌，也要从第一次打出和触发奥秘开始记录，以便随后获得的牌正确结算。

| 玩家状态 | 写入时机 | 258741 中的用途 |
|---|---|---|
| `34855` | 玩家打出奥秘 | `DMF_102`（DBF 61178）判断本回合首个奥秘的费用 |
| `34856` | 友方奥秘触发 | `DMF_109`（DBF 61589）计算战吼抽牌数 |

在 `bf73b9ec` 上，`core-reprints` 有 8 局仅终态摘要不符。以双方均使用第二套牌、种子为 0 的记录为例，从 1 开始计数，第 6 次动作打出 `CORE_EX1_611`，第 9 次动作触发该奥秘。与 `18c80c07` 对照，差异分别始于上述两次写入。修复将版本判断放在两个写入点，保留奥秘本身的结算、其他监听器与原始指纹校验。

回归时分别检查原始 `core-reprints` 的 12 局和 `EngineProof.dll --darkmoon-batch-only` 中的 `CurrentReprintSecretHistory`。后者在 258741 对局中先打出重印奥秘，再获得依赖计数的牌，核对同回合费用、下回合折扣和触发后的抽牌数。

## 已记录随机池策略的旧版对局

`offline-standard-pools-v1` 的 12 局使用 schema 3、固定清单和 `match-random/1`。录制时引擎还没有为 `AV_210`（DBF 67207）保存未选分支，也没有上述两个奥秘计数。HsSim 新记录用 `tracksBranchAndSecretHistory` 标明这三处写入。缺少标记的旧记录沿用原行为，保留各自的随机池、卡牌定义、抉择结算和战斗时序。当前对局默认继续记录，克隆和快照保留本局选择。

对照 `0ffe3145` 和 `d3163bdf`，后者有 9 局偏离。按已执行的动作数计数：

- 8 局额外创建了 `AV_210e`（DBF 67208），后续实体编号错位。例如圣骑士对法师、种子 2 的第 9 次动作后，`JAIL_201ae1` 从实体 76 变为 77，首次合法动作摘要差异在零基索引 14。
- 圣骑士对圣骑士、种子 3 的第 50 和 57 次动作后分别多出 `34855` 和 `34856`，只有终态摘要不符。

修复后，12 局共 1,538 个动作前的记录状态、按序合法动作和选择索引均与 `0ffe3145` 一致。用 `--suite goldens` 验证原始记录，用 `EngineProof.dll --offline-replay-history-only` 检查同一清单上的新旧策略、克隆与快照。现行卡效分别由 `--complete-valley-only` 和 `--darkmoon-batch-only` 覆盖。
