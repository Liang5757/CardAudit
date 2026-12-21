using CardAudit;
using System.Globalization;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
int checks = 0;
void Assert(bool result, string label)
{
    if (!result) throw new Exception(label);
    checks++;
}
Ledger Read(string data, bool csv = false) => Import.Read(new StringReader(data), csv);
void Reject(string data, bool csv = false)
{
    try { Read(data, csv); }
    catch (InvalidDataException) { checks++; return; }
    throw new Exception("无效记录未被拒绝");
}

const string sent = "01\tsent\tA\t30\t40\t41\t20\n";
const string phone = "01\tphone\tA\t30\t40\t41\t20\n";
const string listed = "02\tlisted\tA\t55\t35\t55\t41\n";
var mixed = Read(sent + phone + phone + listed);
Assert(mixed.Count == 2, "重复事件合并，同名异号保留");
Assert(mixed.Orders.Single(o => o.Asset == "01").Target == 40, "月峰较高");
Assert(mixed.Orders.Single(o => o.Asset == "02").Target == 55, "低价较高");
var report = new StringWriter();
Assert(mixed.Report(report) == 0 && report.ToString().Contains("¥0.96"), "去重合计");
report = new StringWriter();
Assert(Read(sent).Report(report) == 2 && report.ToString().Contains("预计实收 ¥0.00"), "孤立 sent");
Assert(Read(phone.Replace("41", "39")).Report(TextWriter.Null) == 2, "低于底价");
Assert(Read(phone.Replace("41", "44")).Report(TextWriter.Null) == 2, "上调过大");
Reject(phone + sent);
Reject(sent + phone.Replace("41", "42"));
Reject(sent.Replace("20", "65"));
Reject(sent.Replace("sent", "other"));
Reject("");
Reject("a\tb");
Reject("foo,bar\n", true);
const string head = "库存编号,卡牌,提交时最低挂价（元）,月线中位数最高点估算（元）,买家支付（元）,预计实收（元）,提交时状态\n";
const string row = "42,\"A,B\",0.50,0.45,0.50,0.31,待 Steam 手机确认\n";
var parsed = Read(head + row, true).Orders.Single();
Assert(parsed.Card == "A,B" && parsed.Fee == 19, "带逗号卡名及费用");
Reject(head + row.Replace("0.31", "0.311"), true);
Reject(head + row.Replace("0.31", "0.310"), true);
Reject(head + row.Replace("0.31", "1e-1"), true);
Reject(head + row.Replace("0.31", "21474836.48"), true);
Reject(head + row.Replace("0.31", "-0.01"), true);
Reject(head + row.Replace("0.31", "0.00"), true);
Reject(head + row.Replace("0.31", "0.3."), true);
Reject(head.Replace("卡牌", "库存编号") + row, true);
Reject("\"unfinished\n", true);
Reject(head + "\"unfinished\n", true);
Reject(head, true);
Assert(Read(head + row.Replace("0.31", "0.3"), true).Orders.Single().Net == 30, "一位小数");
Assert(Read(phone.Replace("41", "43")).Audit().Adjusted == 1, "上调边界");
var big = Read("a\tlisted\tX\t1\t1\t2147483647\t1\nb\tlisted\tX\t1\t1\t2147483647\t1");
Assert(big.Audit().PayFen == 4294967294L, "合计使用长整数");
var result = mixed.Audit();
Assert(result is { Count: 2, Sent: 0, Phone: 1, Listed: 1, FeeFen: 35, NetFen: 61 }, "分类与费用");
Assert(result.Findings.Single().Item == 1, "异常项序号");

const string history = "date,key,ask_cny,median_cny\n";
Plan Calculate(string data) => Pricing.Read(new StringReader(history + data), new DateOnly(2024, 3, 29));
void RejectPlan(string data)
{
    try { Calculate(data); }
    catch (InvalidDataException) { checks++; return; }
    throw new Exception("无效行情未被拒绝");
}
var batch = Calculate("2024-02-28,A,1,9\n2024-02-29,A,1,2\n2024-03-29,A,1,0.4\n" +
    "2024-03-29,A,1,0.5\n2024-03-01,B,2,1\n2024-02-28,C,1,2\n");
Assert(batch.Quotes[0] is { Days: 2, PeakFen: 200, TargetFen: 200 }, "含闰日与截止日，排除第 31 天");
Assert(batch.Quotes[1] is { Days: 1, TargetFen: 200 }, "最低挂价优先");
Assert(batch.Quotes[2] is { Days: 0, TargetFen: null } && batch.ExitCode == 2, "无有效样本跳过");
Assert(Calculate("2024-03-29,A,2,3\n2024-03-29,A,2,4").Quotes.Single().PeakFen == 400, "日内多点");
RejectPlan("2024-03-30,A,1,2");
RejectPlan("2024-02-30,A,1,2");
RejectPlan("2024-03-01,A,1,2\n2024-03-02,A,2,3");
RejectPlan("2024-02-29,,1,2");
RejectPlan("");

const string market = "03\tphone\tB\t45\t-\t45\t34\tmarket\n";
const string peak = "04\tlisted\tC\t65\t32\t32\t23\tpeak:7\n";
var combined = Read(listed + market + peak);
Assert(combined.Audit() is { Count: 3, OutOfRange: 0, PayFen: 132 }, "新旧策略混合日志");
Assert(combined.Orders.Last().Target == 32, "历史高点可以低于最低挂价");
Assert(Read(peak.Replace("32\t23", "33\t23")).Audit().ExitCode == 2, "严格高点");
Assert(Read(market.Replace("45\t34", "46\t34")).Audit().ExitCode == 2, "严格市价");
Reject(market.Replace("-", "45"));
Reject(peak.Replace("peak:7", "peak:0"));
Reject(peak.Replace("peak:7", "unknown"));
Reject(peak + peak.Replace("peak:7", "peak:3"));
const string samples = "2024-03-20,A,2,6\n2024-03-23,A,2,1.2\n2024-03-29,A,2,1";
Plan PlanFor(params string[] options) => Pricing.Read(new StringReader(history + samples),
    new DateOnly(2024, 3, 29), PriceRule.Parse(options));
Assert(PlanFor("--days", "7").Quotes.Single() is { TargetFen: 120, Days: 2 }, "含第七天");
Assert(PlanFor("--price", "peak", "--days", "1").Quotes.Single().TargetFen == 100, "仅今天");
Assert(PlanFor("--price", "market").Quotes.Single() is { TargetFen: 200, PeakFen: null }, "仅当前价");
Assert(PlanFor().Quotes.Single().TargetFen == 600, "旧策略不变");

var temp = Directory.CreateTempSubdirectory("cardaudit-");
string file = Path.Combine(temp.FullName, "private-example.csv");
try
{
    File.WriteAllText(file, head + row.Replace("42,", "secret-id,").Replace("A,B", "secret-name"),
        new System.Text.UTF8Encoding(true));
    var json = new StringWriter();
    Assert(Cli.Run(["audit", file, "--json"], json, TextWriter.Null) == 0, "JSON 与 UTF-8 BOM");
    using var doc = System.Text.Json.JsonDocument.Parse(json.ToString());
    Assert(doc.RootElement.GetProperty("NetFen").GetInt32() == 31, "JSON 金额单位");
    Assert(!json.ToString().Contains("secret"), "报告隐藏标识和卡名");
    File.WriteAllText(file, history + "2024-03-29,secret-key,1,3");
    var text = new StringWriter();
    Assert(Cli.Run(["plan", "2024-03-29", file], text, TextWriter.Null) == 0 &&
        !text.ToString().Contains("secret") && text.ToString().Contains("300 分"), "定价输出隐藏代号");
    File.WriteAllBytes(file, [0xff, 0x41]);
    Assert(Cli.Run([file], TextWriter.Null, TextWriter.Null) == 1, "拒绝无效 UTF-8");
    File.Delete(file);
    var error = new StringWriter();
    Assert(Cli.Run([file], TextWriter.Null, error) == 1 && !error.ToString().Contains("private-example"),
        "错误不输出私人路径");
}
finally
{
    File.Delete(file);
    temp.Delete();
}
Assert(Cli.Run([], TextWriter.Null, TextWriter.Null) == 1, "参数缺失");
Assert(Cli.Run(["--help"], TextWriter.Null, TextWriter.Null) == 0, "帮助");
Console.WriteLine($"{checks} checks passed.");
