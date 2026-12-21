namespace CardAudit;

public enum State { Sent, Phone, Listed }

public sealed record Order(string Asset, string Card, int Ask, int Peak, int Pay, int Net, State Status, string Strategy = "auto")
{
    public PriceRule Rule => PriceRule.FromTag(Strategy);
    public int Target => Rule.Target(Ask, Peak);
    public int Adjustment => Pay - Target;
    public int Fee => Pay - Net;
}

public sealed record Finding(int Item, string Status, int TargetFen, int PayFen, int AdjustmentFen);

public sealed record AuditReport(int Count, int Sent, int Phone, int Listed,
    long PayFen, long NetFen, long FeeFen, int Adjusted, int OutOfRange, Finding[] Findings)
{
    public int ExitCode => Sent > 0 || OutOfRange > 0 ? 2 : 0;

    public void Write(TextWriter output)
    {
        output.WriteLine($"独立物品 {Count}，仅有提交记录 {Sent}，待手机确认 {Phone}，记录为已挂单 {Listed}");
        output.WriteLine($"已返回结果的报价合计 ¥{PayFen/100m:F2}，预计实收 ¥{NetFen/100m:F2}，差额 ¥{FeeFen/100m:F2}");
        output.WriteLine($"上调 1 至 3 分 {Adjusted}，超出定价范围 {OutOfRange}");
        foreach (var f in Findings)
            output.WriteLine($"第 {f.Item} 件  {f.Status}  目标 {f.TargetFen} 分  挂价 {f.PayFen} 分  差 {f.AdjustmentFen:+0;-0;0} 分");
    }
}

public sealed class Ledger
{
    private readonly Dictionary<string, Order> entries = new(StringComparer.Ordinal);
    private readonly List<string> order = [];
    public IEnumerable<Order> Orders => order.Select(key => entries[key]);
    public int Count => entries.Count;

    public void Add(Order row)
    {
        if (string.IsNullOrWhiteSpace(row.Asset) || string.IsNullOrWhiteSpace(row.Card))
            throw new InvalidDataException("缺少库存编号或卡名");
        if (!Enum.IsDefined(row.Status))
            throw new InvalidDataException("未知状态");
        if (row.Ask <= 0 || row.Pay <= 0 || row.Net <= 0 || row.Net > row.Pay)
            throw new InvalidDataException("金额必须为正，且实收不能超过买方支付");
        if (row.Rule.Market ? row.Peak != 0 : row.Peak <= 0)
            throw new InvalidDataException("定价方式和历史高点不匹配");
        if (entries.TryGetValue(row.Asset, out var previous))
        {
            if ((previous with { Status = row.Status }) != row)
                throw new InvalidDataException("同一库存编号出现不同的卡名、金额或定价方式");
            if (row.Status < previous.Status)
                throw new InvalidDataException("同一库存编号的状态倒退，请核实是否跨批次");
        }
        else order.Add(row.Asset);
        entries[row.Asset] = row;
    }

    public AuditReport Audit()
    {
        var known = Orders.Where(o => o.Status != State.Sent).ToArray();
        var findings = Orders.Select((o, i) =>
                new Finding(i + 1, o.Status.ToString(), o.Target, o.Pay, o.Adjustment))
            .Where(f => f.Status == nameof(State.Sent) || f.AdjustmentFen != 0).ToArray();
        return new(Count, Count - known.Length, known.Count(o => o.Status == State.Phone),
            known.Count(o => o.Status == State.Listed), known.Sum(o => (long)o.Pay),
            known.Sum(o => (long)o.Net), known.Sum(o => (long)o.Fee),
            Orders.Count(o => o.Adjustment > 0 && o.Adjustment <= o.Rule.Tolerance),
            Orders.Count(o => o.Adjustment < 0 || o.Adjustment > o.Rule.Tolerance), findings);
    }

    public int Report(TextWriter output)
    {
        var result = Audit();
        result.Write(output);
        return result.ExitCode;
    }
}
