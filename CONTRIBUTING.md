# 参与开发

需要 .NET 8 SDK。核心项目和检查程序仅使用框架内置库。欢迎为新格式、定价边界或复核规则提交小型 PR。

Windows 出售工具单独使用 .NET Framework 构建。在 PowerShell 中执行 `.\seller\build.ps1` 可编译并以临时文件进行模拟自检。请勿在 CI 中调用预览或真实出售模式。

```sh
dotnet build tests -c Release
dotnet run --project tests -c Release --no-build
dotnet run --project src -c Release --no-build -- plan 2026-03-31 examples/history.csv --json
dotnet run --project src -c Release --no-build -- audit examples/orders.csv --json
```

测试入口是可执行程序，失败会返回非零状态。每次改动请增加至少一个能区分新旧行为的用例，并检查示例和文档是否需要同步。

- `src/Import.cs` 负责表格解析与整数金额校验。
- `shared/PriceRule.cs` 由两个程序共同编译，保持兼容 .NET Framework 4.x 的 C# 语法。`src/Pricing.cs` 实现离线窗口聚合。
- `src/Orders.cs` 合并事件并生成报告。
- `src/Program.cs` 处理参数、编码、JSON 和退出码。

本地构建 Windows 单文件版可执行以下命令。分发时请一并附上项目许可证及相应 .NET 运行时的 LICENSE 和 THIRD-PARTY-NOTICES 文件。

```sh
dotnet publish src -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:DebugType=None -o artifacts/win-x64
```

请只提交人工构造的最小样本。提交前检查 `git diff --cached`，确保没有真实订单、浏览器数据、个人路径或访问凭证。示例文件由 Git 跟踪，切勿直接填入真实数据。
