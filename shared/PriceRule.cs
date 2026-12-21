using System;
using System.Globalization;

// Keep compatible with both the .NET Framework seller and .NET 8 audit tool.
public sealed class PriceRule
{
    public readonly string Mode;
    public readonly int Days;
    public bool Market { get { return Mode == "market"; } }
    public bool Peak { get { return Mode == "peak"; } }
    public int Tolerance { get { return Mode == "auto" ? 3 : 0; } }
    public string Tag { get { return Peak ? "peak:" + Days.ToString(CultureInfo.InvariantCulture) : Mode; } }
    public string Description
    {
        get
        {
            if (Market) return "当前市场最低挂价";
            if (Peak) return "近 " + Days + " 个自然日的售价中位数高点（可能低于当前最低挂价）";
            return "当前最低挂价与近月高点取较高值，允许上调 1 至 3 分";
        }
    }

    private PriceRule(string mode, int days) { Mode = mode; Days = days; }

    public static PriceRule Parse(params string[] options)
    {
        string mode = "";
        int days = 0;
        for (int i = 0; i < options.Length; i += 2)
        {
            if (i + 1 >= options.Length) throw new ArgumentException("定价参数缺少值");
            string value = options[i + 1];
            if (options[i] == "--price" && mode == "" &&
                (value == "auto" || value == "market" || value == "peak")) mode = value;
            else if (options[i] == "--days" && days == 0 && int.TryParse(value, NumberStyles.None,
                CultureInfo.InvariantCulture, out days) && days > 0 && days <= 365) continue;
            else throw new ArgumentException("请检查定价参数，天数须为 1 至 365 的整数，选项不能重复");
        }
        if (mode == "") mode = days == 0 ? "auto" : "peak";
        if ((mode == "peak") != (days > 0)) throw new ArgumentException("仅 peak 需要 --days N");
        return new PriceRule(mode, days);
    }

    public static PriceRule FromTag(string tag)
    {
        if (tag.StartsWith("peak:", StringComparison.Ordinal))
            return Parse("--price", "peak", "--days", tag.Substring(5));
        return Parse("--price", tag);
    }

    public int Target(int ask, int high)
    {
        if (ask <= 0 || (Market ? high != 0 : high <= 0))
            throw new ArgumentException("定价数据缺失或与所选策略不符");
        return Market ? ask : Peak ? high : Math.Max(ask, high);
    }
}
