using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

internal static partial class Sales
{
    static bool live;
    static int submitted;
    static string file;

    static PriceRule rule = PriceRule.Parse();
    const string Usage = "SteamCardAutoSeller.exe [--preview | --sell 数量] [--price auto | --price market | --price peak --days N]\n" +
        "market 当前最低挂价。peak 近 N 天售价中位数高点（1 至 365，含今天）。auto 沿用原策略。\n" +
        "仅指定 --days N 等同于 --price peak --days N。默认预览。--self-test 离线自检。";

    static int Limit(string[] args)
    {
        int count = 0, offset = 0;
        if (args.FirstOrDefault() == "--preview") offset = 1;
        if (args.FirstOrDefault() == "--sell")
        {
            if (args.Length < 2 || !int.TryParse(args[1], NumberStyles.None,
                CultureInfo.InvariantCulture, out count) || count < 1) throw new ArgumentException(Usage);
            offset = 2;
        }
        rule = PriceRule.Parse(args.Skip(offset).ToArray());
        return count;
    }

    static bool Confirm(int count)
    {
        Console.WriteLine("本批最多提交 {0} 张。定价方式为{1}。", count, rule.Description);
        Console.WriteLine("请核对以上账号。Steam 订户协议第 4 节禁止脚本交互，账号可能被限制或终止。");
        Console.WriteLine("请先阅读 https://store.steampowered.com/subscriber_agreement/#4");
        Console.WriteLine("仅当你已阅读并同意协议，且授权程序勾选同意并提交本批挂单时，输入 SELL {0}。其他输入取消。", count);
        return !Console.IsInputRedirected && Console.ReadLine() == "SELL " + count;
    }

    [STAThread]
    static int Main(string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
        try
        {
            if (args.Length == 1 && args[0] == "--self-test") return SelfTest();
            if (args.Length == 1 && args[0] == "--help")
            {
                Console.WriteLine(Usage);
                return 0;
            }
            int count = Limit(args);
            Console.WriteLine("定价方式为{0}。", rule.Description);
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "CardAudit", "Seller");
            file = Path.Combine(dir, "orders.tsv");
            Directory.CreateDirectory(dir);
            using (File.Open(Path.Combine(dir, "seller.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
            {
                Console.WriteLine("Steam 禁止脚本自动交互，存在账号风险。按 Ctrl+C 可停止后续操作。");
                Start();
                RefreshSnapshot();
                VerifyFilters();
                Require(Find("确认售价") == null && Find("物品挂单出售") == null, "请先关闭已有的出售弹窗");
                if (count > 0)
                {
                    if (!Confirm(count)) { Console.WriteLine("已取消"); return 2; }
                    live = true;
                }
                Run(Math.Max(1, count));
                Console.WriteLine("本次提交 {0} 张。待确认的挂单需在 Steam 手机应用中处理。", submitted);
            }
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("已停止。{0}", ex.Message);
            if (live) Console.Error.WriteLine("请核实市场记录、手机确认与本地 orders.tsv 后再运行。");
            return 1;
        }
    }
}
