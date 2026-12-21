# SteamCardAutoSeller · Steam 卡牌自动出售工具

[English](README.en.md) · [下载 Windows x64 版](https://github.com/Liang5757/SteamCardAutoSeller/releases/latest) · [数据格式](docs/formats.md) · [参与开发](CONTRIBUTING.md) · [MIT](LICENSE)

要自动挂单，请使用 **[SteamCardAutoSeller.exe](seller/README.md)**。要离线估价和对账，请使用 **CardAudit.exe**。旧命令 `CardSeller.exe` 仍可使用，两个入口共用同一份挂单日志。

## Windows 批量出售

**账号风险**　[Steam 订户协议第 4 节](https://store.steampowered.com/subscriber_agreement/#4)禁止脚本自动交互，账号可能被限制或终止。实际提交后可能立即成交。请先阅读[使用说明与限制](seller/README.md)。

SteamCardAutoSeller 通过 Windows UI Automation 操作已登录的简体中文 Chrome 库存页，要求人民币钱包及兼容的月线布局。它会选择卡牌、按选定策略定价、填写价格、核对并提交挂单。需要手机确认时由用户处理。无需 CUA。

| 定价选项 | 买家支付的目标价 |
| --- | --- |
| `--price market` | 读取当前市场最低挂价，不依赖历史图表 |
| `--price peak --days 7` 或 `--days 7` | 最近 7 个自然日内图表售价中位数的最高估值，即使低于当前挂价也使用该值 |
| `--price auto` 或省略 | 沿用当前最低挂价与月线高点取较高值的策略 |

天数可选 1 至 365，按电脑本地日期计算，包含今天。使用高点模式时选择覆盖目标日期的图表，例如 7 天选月图，90 天选年图。历史价格来自图表估算，无法还原逐笔成交最高价。若范围不足或没有可识别的样本，程序将停止。

```powershell
.\SteamCardAutoSeller.exe --self-test
.\SteamCardAutoSeller.exe --preview --price market
# 每次预览后请手动关闭弹窗
.\SteamCardAutoSeller.exe --preview --days 7

# 实际出售时二选一，终端确认后最多提交 10 张
.\SteamCardAutoSeller.exe --sell 10 --price market
.\SteamCardAutoSeller.exe --sell 10 --price peak --days 7
```

## 跨平台离线估价与对账

CardAudit 只需要 UTF-8 表格，运行时无需 Steam 登录、浏览器、CUA 或网络。

| 你手头有什么 | 命令 | 可以得到什么 |
| --- | --- | --- |
| 历史价格中位数和当前最低挂价 | `plan` | 每种卡的窗口高点、覆盖天数、参考价 |
| 挂单明细或事件日志 | `audit` | 按库存编号合并的状态、金额、差价和待复核项 |

### 两分钟跑通

Windows x64 用户可从 [Releases](https://github.com/Liang5757/SteamCardAutoSeller/releases/latest) 下载并解压 ZIP。进入解压目录，在 PowerShell 中运行以下命令。内含 .NET 运行时，程序没有代码签名。

```powershell
.\CardAudit.exe plan 2026-03-31 examples/history.csv
.\CardAudit.exe audit examples/orders.csv
```

在 Linux、macOS 或 Windows 上从源码运行需要 .NET 8 SDK。

```sh
git clone https://github.com/Liang5757/SteamCardAutoSeller.git
cd SteamCardAutoSeller
dotnet run --project src -- plan 2026-03-31 examples/history.csv
dotnet run --project src -- audit examples/demo.tsv --json
dotnet run --project tests -c Release
```

### 怎么读结果

使用默认策略时，示例中的 Amber 在 3 月 1 日有一个 1.20 元的高点。截止日为 3 月 31 日时，30 天窗口从 3 月 2 日开始。窗口内最高中位价为 0.40 元，当前最低挂价为 0.30 元，取较高值 **0.40 元**。只有两天有样本，请结合覆盖天数判断参考价值。

核对示例挂单的输出如下。

```text
独立物品 3，仅有提交记录 0，待手机确认 2，记录为已挂单 1
已返回结果的报价合计 ¥1.90，预计实收 ¥1.40，差额 ¥0.50
上调 1 至 3 分 1，超出定价范围 0
第 1 件  Phone  目标 40 分  挂价 41 分  差 +1 分
```

序号按代号或库存编号首次出现的顺序分配。报告省略原始卡名、编号和路径，仍含金额和状态。示例均为虚构数据。请复制到仓库外再填写自己的数据。

- 默认参考价取当前最低挂价和窗口内最高中位价中的较大值。它无法还原逐笔成交最高价，也不保证售出。
- 仅有提交事件的物品单独列出，不计入金额。待手机确认和已挂单均计入预计金额，成交情况需另行核实。
- 两个命令都支持在末尾加 `--json`。退出码 `0` 表示检查通过，`1` 表示输入错误，`2` 表示有待复核项。[字段和边界条件](docs/formats.md)列出了完整规则。

## 项目范围

CardAudit 读取使用者提供的表格，SteamCardAutoSeller 读取并操作 Chrome 页面。两个程序均不处理手机验证。项目与 Valve 无隶属关系。
