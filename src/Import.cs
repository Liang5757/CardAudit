using System.Globalization;
using Microsoft.VisualBasic.FileIO;

namespace CardAudit;

public static class Import
{
    static readonly string[] Headers =
    [
        "库存编号", "卡牌", "提交时最低挂价（元）", "月线中位数最高点估算（元）",
        "买家支付（元）", "预计实收（元）", "提交时状态"
    ];

    internal static int Fen(string input, bool yuan)
    {
        int point = input.IndexOf('.');
        if (point >= 0)
        {
            if (!yuan || point == 0 || input.Length - point is not (2 or 3))
                throw new InvalidDataException("金额精度错误");
            input = input.Remove(point, 1).PadRight(point + 2, '0');
        }
        else if (yuan) input += "00";

        if (!input.All(char.IsAsciiDigit) ||
            !int.TryParse(input, NumberStyles.None, CultureInfo.InvariantCulture, out int fen) || fen <= 0)
            throw new InvalidDataException("金额须为正数且不超过 2147483647 分");
        return fen;
    }

    static State Status(string text) => text switch
    {
        "sent" => State.Sent,
        "phone" or "待 Steam 手机确认" => State.Phone,
        "listed" or "已挂单" => State.Listed,
        _ => throw new InvalidDataException("未知状态")
    };

    // CSV headers define the mapping. Headerless TSV uses the original event order.
    internal static void Rows(TextReader input, string[]? headers, Action<string[]> accept)
    {
        using var parser = new TextFieldParser(input);
        parser.SetDelimiters(headers == null ? "\t" : ",");
        parser.HasFieldsEnclosedInQuotes = headers != null;
        int[] positions = [0, 2, 3, 4, 5, 6, 1];
        int count = positions.Length;
        long line = 1;
        bool any = false;
        try
        {
            if (headers != null)
            {
                var fields = parser.ReadFields() ?? throw new InvalidDataException("CSV 缺少标题行");
                count = fields.Length;
                positions = headers.Select(h => Array.IndexOf(fields, h)).ToArray();
                if (positions.Contains(-1) || fields.Distinct().Count() != count)
                    throw new InvalidDataException("CSV 标题不匹配或重复");
            }
            while (!parser.EndOfData)
            {
                line = parser.LineNumber;
                var row = parser.ReadFields();
                bool tagged = headers == null && row?.Length == 8;
                if (row == null || (!tagged && row.Length != count))
                    throw new InvalidDataException("列数不正确");
                var mapped = positions.Select(i => row[i]).ToArray();
                accept(tagged ? [.. mapped, row[7]] : mapped);
                any = true;
            }
        }
        catch (MalformedLineException ex)
        {
            throw new InvalidDataException($"第 {ex.LineNumber} 行引号或分隔符有误", ex);
        }
        catch (InvalidDataException ex)
        {
            throw new InvalidDataException($"第 {line} 行无法读取。{ex.Message}", ex);
        }
        if (!any) throw new InvalidDataException("文件中没有记录");
    }

    public static Ledger Read(TextReader input, bool csv)
    {
        var ledger = new Ledger();
        Rows(input, csv ? Headers : null, row =>
        {
            var strategy = row.Length == 8 ? row[7] : "auto";
            try
            {
                var rule = PriceRule.FromTag(strategy);
                int peak = rule.Market && row[3] == "-" ? 0 : Fen(row[3], csv);
                ledger.Add(new Order(row[0], row[1], Fen(row[2], csv), peak,
                    Fen(row[4], csv), Fen(row[5], csv), Status(row[6]), rule.Tag));
            }
            catch (ArgumentException ex) { throw new InvalidDataException("定价标记无效", ex); }
        });
        return ledger;
    }
}
