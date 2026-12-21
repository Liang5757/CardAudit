using System.Globalization;

namespace CardAudit;

public sealed record Quote(int Item, int AskFen, int? PeakFen, int? TargetFen, int Days);

public sealed record Plan(DateOnly AsOf, Quote[] Quotes, string Strategy, int WindowDays)
{
    public int ExitCode => Quotes.Any(q => q.TargetFen == null) ? 2 : 0;

    public void Write(TextWriter output)
    {
        output.WriteLine($"截至 {AsOf:yyyy-MM-dd}，策略 {Strategy}，共 {Quotes.Length} 种卡");
        foreach (var q in Quotes)
            if (Strategy == "market")
                output.WriteLine($"第 {q.Item} 种  当前最低挂价 {q.AskFen} 分  参考价 {q.TargetFen} 分");
            else output.WriteLine(q.TargetFen is int target
                ? $"第 {q.Item} 种  最低挂价 {q.AskFen} 分  窗口高点 {q.PeakFen} 分  参考价 {target} 分  有数据 {q.Days} 天"
                : $"第 {q.Item} 种  近 {WindowDays} 天无数据，跳过");
    }
}

public static class Pricing
{
    public static int Target(int ask, int peak) => PriceRule.Parse().Target(ask, peak);

    internal static DateOnly Date(string input) =>
        DateOnly.TryParseExact(input, "yyyy-MM-dd", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var date) ? date : throw new InvalidDataException("日期须为 yyyy-MM-dd");

    private sealed class Series(int ask)
    {
        public int Ask { get; } = ask;
        public HashSet<DateOnly> Days { get; } = [];
        public int? Peak { get; set; }
    }

    public static Plan Read(TextReader input, DateOnly asOf, PriceRule? pricing = null)
    {
        var rule = pricing ?? PriceRule.Parse();
        int window = rule.Peak ? rule.Days : rule.Market ? 0 : 30;
        var byKey = new Dictionary<string, Series>(StringComparer.Ordinal);
        var ordered = new List<Series>();
        Import.Rows(input, ["key", "date", "median_cny", "ask_cny"], row =>
        {
            if (string.IsNullOrWhiteSpace(row[0])) throw new InvalidDataException("缺少卡牌代号");
            var date = Date(row[1]);
            var median = Import.Fen(row[2], true);
            var ask = Import.Fen(row[3], true);
            if (date > asOf) throw new InvalidDataException("样本日期晚于截止日");
            if (!byKey.TryGetValue(row[0], out var series))
            {
                byKey.Add(row[0], series = new Series(ask));
                ordered.Add(series);
            }
            if (series.Ask != ask) throw new InvalidDataException("同一种卡的当前最低挂价不一致");
            if (asOf.DayNumber - date.DayNumber >= window) return;
            series.Days.Add(date);
            series.Peak = Math.Max(series.Peak ?? 0, median);
        });
        return new(asOf, ordered.Select((s, i) => new Quote(i + 1, s.Ask, s.Peak,
            rule.Market ? s.Ask : s.Peak.HasValue ? rule.Target(s.Ask, s.Peak.Value) : null,
            s.Days.Count)).ToArray(), rule.Tag, window);
    }
}
