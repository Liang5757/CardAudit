using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

internal static partial class Sales
{
    static void AppendRecord(string status, string id, string name, int low, int high, int pay, int net)
    {
        string row = string.Join("\t", new[] { id, status, name, low.ToString(), high.ToString(),
            pay.ToString(), net.ToString() });
        byte[] bytes = Encoding.UTF8.GetBytes(row + "\n");
        using (var stream = new FileStream(file, FileMode.Append, FileAccess.Write, FileShare.Read))
        {
            stream.Write(bytes, 0, bytes.Length);
            stream.Flush(true);
        }
        Console.WriteLine("状态 {0}，买家支付 {1} 分，预计实收 {2} 分", status, pay, net);
    }

    static HashSet<string> SeenIds()
    {
        var seen = new HashSet<string>();
        string[] rows;
        try { rows = File.ReadAllLines(file, new UTF8Encoding(false, true)); }
        catch (FileNotFoundException) { return seen; }
        foreach (string row in rows)
        {
            string[] fields = row.Split('\t');
            Require(fields.Length == 7 && Regex.IsMatch(fields[0], @"\A[0-9]+\z") &&
                (fields[1] == "sent" || fields[1] == "phone" || fields[1] == "listed"),
                "本地挂单日志格式错误");
            seen.Add(fields[0]);
        }
        return seen;
    }

    // Record intent durably before clicking. A missing response must never trigger an automatic retry.
    static void Dispatch(string id, string name, int low, int high, int pay, int net, Action click)
    {
        long delta = (long)pay - Math.Max(low, high);
        Require(live && low > 0 && high > 0 && delta >= 0 && delta <= 3 &&
            net > 0 && net < pay && !SeenIds().Contains(id), "拒绝重复提交或异常报价");
        AppendRecord("sent", id, name, low, high, pay, net);
        click();
        submitted++;
    }
}
