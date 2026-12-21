# 文件与报告约定

输入使用 UTF-8，可带 BOM。CSV 使用英文逗号，可使用双引号包住带逗号的卡名。必需列可换序，额外列会被忽略，标题不得重复。TSV 不解析引号。空行跳过，字段首尾空白会被去除。

金额统一使用人民币。CSV 金额为元，接受 `2`、`2.1`、`2.10`。TSV 与 JSON 金额为分。单项输入范围为 1 至 2147483647 分，不接受千分位、货币符号、科学计数、负数或多余精度。

## plan

`CardAudit plan yyyy-MM-dd history.csv [--price auto|market|peak] [--days N] [--json]`

| [示例](../examples/history.csv)中的列 | 含义 |
| --- | --- |
| key | 同一种卡共用的代号，区分大小写。不同游戏、不同版本请分配不同代号 |
| date | 样本日期，格式 yyyy-MM-dd。各行采用同一时区 |
| median_cny | 样本时段的成交价中位数，可在同一天提供多行 |
| ask_cny | 截止日的最低挂价，同一代号在整个文件中填写同一个值 |

默认 auto 策略使用截止日及其前 29 个自然日，取最低挂价与窗口高点中较高者。指定 `--days N` 或 `--price peak --days N` 时只取含截止日的 N 天最高中位价，N 为 1 至 365。指定 `--price market` 时仍校验输入表格，直接使用 ask_cny，不依赖历史窗口，Days 和 WindowDays 均为 0，PeakFen 为空。更早的行会校验字段但不参与取峰，未来日期报错。一天内多条样本均参与取峰，覆盖天数按日期去重。需要历史数据时，只有过期样本的卡返回空值并触发退出码 2。完全没有出现在文件中的卡无法检测。

JSON 根对象含 AsOf、Strategy、WindowDays、Quotes 和 ExitCode。每个报价含 Item、AskFen、PeakFen、TargetFen 和 Days。Item 从 1 开始按 key 首次出现的顺序编号。仅有一天数据也会给出参考价。

## audit

`CardAudit [audit] orders.csv|events.tsv [--json]`

[CSV](../examples/orders.csv) 需保留模板的中文列名。下表按[无表头 TSV](../examples/demo.tsv) 的列序排列。

| TSV 列号 | CSV 标题 | 含义 |
| --- | --- | --- |
| 1 | 库存编号 | 每张实物卡的独立代号，保留前导零 |
| 2 | 提交时状态 | sent、phone、listed，也接受“待 Steam 手机确认”和“已挂单” |
| 3 | 卡牌 | 非空名称，允许多张同名卡 |
| 4 | 提交时最低挂价（元） | 该次提交时的最低挂价 |
| 5 | 月线中位数最高点估算（元） | 使用者提供的近月高点 |
| 6 | 买家支付（元） | 挂单报价 |
| 7 | 预计实收（元） | 扣费后估算，不得高于报价 |

TSV 允许在第八列指定策略。省略时按旧版 auto 处理。标记 `market` 时第五列必须为 `-`，使用第四列作为目标价。标记 `peak:7` 时第五列表示近 7 天高点，直接作为目标价。两种新策略都要求报价与目标价完全相等，任何偏差都计入 OutOfRange。CSV 保持默认策略。

一份文件对应一个批次，按事件发生顺序记录。可跳过中间状态，可重复相同状态。改价或重新挂单应另存一份。相同编号的卡名或金额发生变化、状态倒退时，整份输入报错。

JSON 中 Count 为独立物品数。Sent、Phone、Listed 按最终状态计数。PayFen、NetFen 仅汇总 Phone 和 Listed，FeeFen 为两者金额的差额。工具不拟合平台费率。

Findings 列出仅有提交事件或价格有偏差的物品，含序号 Item、状态 Status、目标 TargetFen、报价 PayFen 和有符号差额 AdjustmentFen。默认策略下，上调 1 至 3 分计入 Adjusted，低于目标或上调超过 3 分计入 OutOfRange。仅有提交事件或超出容差会令 ExitCode 为 2。待手机确认本身不触发异常。

## 接入脚本

程序只写标准输出和标准错误。退出码 2 仍会给出完整报告。退出码 1 时只将错误写入标准错误，调用方应停止处理。报告序号只在当前文件中有效，两个命令的序号不可直接关联。
