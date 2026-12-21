# SteamCardAutoSeller · Steam 卡牌自动出售工具

**使用前请注意**　[Steam 订户协议第 4 节](https://store.steampowered.com/subscriber_agreement/#4)禁止使用脚本自动与服务交互，Valve 可限制或终止账号。预览也会点击库存页面。只需核价时可以使用独立的 CardAudit 离线工具。实际提交的挂单可能立即成交，无法保证撤回或按期卖出。

这个命令行程序通过 Windows UI Automation 操作已登录的 Chrome 窗口，不需要 CUA、浏览器扩展、密码或 Cookie。仅适用于 Windows x64、简体中文 Steam 社区、人民币钱包及特定图表布局。自检不连接 Steam。

## 获取程序

从 [Releases](https://github.com/Liang5757/SteamCardAutoSeller/releases) 下载包含 **SteamCardAutoSeller** 的 ZIP，解压后打开该文件夹，在地址栏输入 `powershell` 并按回车。也可以在源码的 `seller` 目录运行 `.\build.ps1`，再进入 `bin` 目录。构建使用 Windows 自带的 .NET Framework 4.x 编译器与 WPF 组件。

```powershell
.\SteamCardAutoSeller.exe --self-test
```

旧版命令 `CardSeller.exe` 仍可使用，与新入口共用挂单日志和运行锁。

## 操作顺序

1. 用 Chrome 打开自己的 Steam 社区库存，选择 Steam 分类并回到第一页，地址以 `#753` 结尾。只保留一个窗口显示该库存，最大化窗口，保持库存标签活动，关闭其余弹窗。不要在程序工作时操作该页面。
2. 展开高级筛选，勾选可出售、普通卡牌和闪亮卡牌。两种卡都会被处理。程序从当前页开始按页面顺序选择，之后自动翻页。不要在筛选结果中保留不想出售的卡。
3. 执行预览，检查第一张卡的名称、最低挂价及月线高点。首次使用时如未选择月线，在出售窗中手动切换到“月”后关闭弹窗，再运行预览。预览打开第一张卡的出售窗后停止，**手动关闭弹窗**再开始下一步。

```powershell
.\SteamCardAutoSeller.exe --preview
```

4. 以下示例最多提交一张。在终端核对账号、风险和订户协议。只有输入匹配数量的确认文字后，程序才会修改价格、勾选同意协议并提交。改成 `--sell 10` 表示本次最多十张，对应的确认文字为 `SELL 10`。不传参数只预览。

```powershell
.\SteamCardAutoSeller.exe --sell 1
```

5. 如 Steam 要求手机确认，在手机上逐项核对并处理。按 Ctrl+C 可以停止后续操作，已经发出的请求仍可能生效。请到社区市场核对实际挂单与成交。

## 定价与中止条件

买家参考价取当前最低挂价与月线售价中位数估算高点中的较高值。程序在内存中截取 Chrome 窗口，按坐标轴和图线颜色读图两次，无法还原逐笔历史成交最高价。Steam 向下调整价格时最多尝试上调 3 分。提交前再次检查界面、卡名、金额与日志。

页面语言、DPI、缩放或网站改版可能导致识别错误。实现沿用原型实测的 315 像素绘图区标定，依赖页面可访问性树。高价图表精度不足、月线读数不一致、价格改变、筛选不符合要求或回执超时都会停止。页面异步刷新仍可能使选择与详情不一致。不要无人值守运行。

## 本地日志

日志位于 `%LOCALAPPDATA%\CardAudit\Seller\orders.tsv`，仅首次提交时创建。程序按库存编号跳过本机日志已有记录，多个账号共用同一份日志。不会自动读取旧工具的日志，也不会同步其他设备。不要公开日志或包含个人信息的终端截图。

| 状态 | 含义 |
| --- | --- |
| sent | 已在点击前保存提交意图。没有后续记录时，先去市场和手机核实，不会自动重试 |
| phone | 界面提示需要手机确认 |
| listed | 界面报告挂单成功，成交情况需另行核对 |

可用 CardAudit 复核本地日志。

```powershell
.\CardAudit.exe audit "$env:LOCALAPPDATA\CardAudit\Seller\orders.tsv"
```

## 验证范围

本版编译和自检覆盖参数、链接、读图换算、价格边界、模拟点击及中断防重。自检使用临时文件，不点击 Chrome，不测试真实交易。
