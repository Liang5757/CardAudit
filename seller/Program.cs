using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

internal static partial class Sales
{
    static bool live;
    static int submitted;
    static string file;

    static int Limit(string[] args)
    {
        if (args.Length == 0 || (args.Length == 1 && args[0] == "--preview")) return 0;
        int n;
        if (args.Length == 2 && args[0] == "--sell" &&
            int.TryParse(args[1], NumberStyles.None, CultureInfo.InvariantCulture, out n) && n > 0)
            return n;
        throw new ArgumentException("用法：SteamCardAutoSeller.exe --preview | --sell 数量 | --self-test");
    }

    static bool Confirm(int count)
    {
        Console.WriteLine("将按最低挂价和月线估算高点的较高者，批量提交最多 {0} 张。价格可能向上调档 1 至 3 分。", count);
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
                Console.WriteLine("SteamCardAutoSeller.exe --preview | --sell 数量 | --self-test");
                return 0;
            }
            int count = Limit(args);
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
