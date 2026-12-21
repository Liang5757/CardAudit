using System;
using System.IO;
using System.Collections.Generic;
using System.Drawing;

internal static partial class Sales
{
    static int checks;
    static void Test(bool ok)
    {
        Require(ok, "self-test failed at " + (checks + 1));
        checks++;
    }

    static void Reject(Action action)
    {
        try { action(); }
        catch (Exception) { checks++; return; }
        throw new Exception("expected rejection at " + (checks + 1));
    }

    // No Chrome, UI Automation, account, real ledger or marketplace access.
    static int SelfTest()
    {
        file = Path.GetTempFileName();
        try
        {
            Test(Limit(new string[0]) == 0);
            Test(Limit(new[] { "--preview" }) == 0);
            Test(Limit(new[] { "--sell", "7" }) == 7);
            Reject(() => Limit(new[] { "--sell", "0" }));
            Reject(() => Limit(new[] { "--sell", "-1" }));
            Reject(() => Limit(new[] { "--sell" }));
            string url = "https://steamcommunity.com/" + "id/example/inventory#753";
            Test(InventoryUrl.IsMatch(url));
            Test(!InventoryUrl.IsMatch(url.Replace(".com/", ".com.example/")));
            Test(IsAssetLink(url, url + "_6_123"));
            Test(!IsAssetLink(url, url + "_6_123?other"));
            Test(!IsAssetLink(url, url.Replace("example", "other") + "_6_123"));
            Test(Cents("¥ 1.23") == 123);
            Reject(() => Cents("$ 1.23"));
            Reject(() => Cents("1.123"));
            Test(PeakFromHeight(100, 127, 25) == 40);
            Reject(() => PeakFromHeight(100, 0, 25));
            Reject(() => PeakFromHeight(500, 300, 25));
            Test(Limit(new[] { "--preview", "--price", "market" }) == 0 && rule.Market);
            Test(rule.Target(35, 0) == 35);
            Test(Limit(new[] { "--sell", "4", "--price", "peak", "--days", "7" }) == 4);
            Test(rule.Tag == "peak:7" && rule.Target(50, 30) == 30 && rule.Target(30, 50) == 50);
            Test(Limit(new[] { "--days", "1" }) == 0 && rule.Days == 1);
            Test(PriceRule.FromTag("peak:365").Days == 365);
            Reject(() => PriceRule.Parse("--price", "market", "--days", "2"));
            Reject(() => PriceRule.Parse("--price", "unknown"));
            Reject(() => PriceRule.Parse("--days", "0"));
            Reject(() => PriceRule.Parse("--days", "366"));
            Reject(() => PriceRule.Parse("--days", "2.5"));
            Reject(() => PriceRule.Parse("--price", "peak"));
            Reject(() => PriceRule.Parse("--days", "7", "--days", "8"));
            DateTime today = new DateTime(2024, 3, 1);
            DateTime date;
            Test(AxisTime("2024/2/29 6时", out date) && date == today.AddHours(-18));
            Test(AxisTime("2024/03/01", out date) && date == today);
            Test(!AxisTime("2024/2/30", out date));
            var ticks = new List<Tuple<double, DateTime>> {
                Tuple.Create(0.0, today.AddDays(-6)), Tuple.Create(300.0, today.AddDays(-3)),
                Tuple.Create(600.0, today)
            };
            Test(WindowStart(ticks, 650, today, 1) == 600);
            Test(WindowStart(ticks, 650, today, 2) == 500);
            Test(WindowStart(ticks, 650, today, 7) == 0);
            var edge = new List<Tuple<double, DateTime>> {
                Tuple.Create(50.0, today.AddHours(-60)), Tuple.Create(250.0, today.AddHours(-36)),
                Tuple.Create(450.0, today.AddHours(-12)), Tuple.Create(625.0, today.AddHours(12))
            };
            Test(WindowStart(edge, 650, today, 1) == 550);
            Reject(() => WindowStart(ticks, 650, today, 8));
            Reject(() => WindowStart(ticks, 650, today.AddDays(1), 2));
            ticks[1] = Tuple.Create(310.0, today.AddDays(-3));
            Reject(() => WindowStart(ticks, 650, today, 2));
            using (var bmp = new Bitmap(650, 340))
            {
                foreach (int x in new[] { 450, 500, 605 })
                {
                    bmp.SetPixel(x, 318, Color.SteelBlue);
                    bmp.SetPixel(x, 317, Color.SteelBlue);
                }
                bmp.SetPixel(450, 20, Color.GreenYellow);
                bmp.SetPixel(500, 100, Color.GreenYellow);
                bmp.SetPixel(570, 40, Color.GreenYellow); // no volume
                bmp.SetPixel(605, 160, Color.GreenYellow);
                Test(PeakHeight(bmp, 0, 320, 650, 0, false) == 300);
                Test(PeakHeight(bmp, 0, 320, 650, 500, true) == 220);
                Test(PeakHeight(bmp, 0, 320, 650, 501, true) == 160);
                Reject(() => PeakHeight(bmp, 0, 320, 650, 606, true));
            }
            rule = PriceRule.Parse();
            int clicks = 0;
            Action click = () => clicks++;
            Reject(() => Dispatch("1", "Sample", 30, 40, 40, 30, click));
            live = true;
            Reject(() => Dispatch("1", "Sample", 30, 40, 39, 30, click));
            Reject(() => Dispatch("1", "Sample", 40, 30, 44, 30, click));
            Reject(() => Dispatch("1", "Sample", 40, 30, 40, 40, click));
            Test(clicks == 0 && SeenIds().Count == 0);
            Dispatch("1", "Sample", 30, 40, 40, 30, click);
            AppendRecord("phone", "1", "Sample", 30, 40, 40, 30);
            Reject(() => Dispatch("1", "Sample", 30, 40, 40, 30, click));
            Test(clicks == 1 && submitted == 1);
            Reject(() => Dispatch("2", "Sample", 40, 30, 43, 31, () => { throw new TimeoutException(); }));
            Test(SeenIds().Contains("2"));
            Reject(() => Dispatch("2", "Sample", 40, 30, 43, 31, click));
            Test(clicks == 1);
            rule = PriceRule.Parse("--price", "market");
            Reject(() => Dispatch("3", "Sample", 40, 0, 41, 31, click));
            Dispatch("3", "Sample", 40, 0, 40, 31, click);
            Test(File.ReadAllText(file).Contains("\t40\t-\t40\t31\tmarket\n"));
            rule = PriceRule.Parse("--days", "7");
            Reject(() => Dispatch("4", "Sample", 40, 30, 40, 31, click));
            Dispatch("4", "Sample", 40, 30, 30, 21, click);
            Test(clicks == 3 && SeenIds().Count == 4 && File.ReadAllText(file).Contains("\tpeak:7\n"));
            File.AppendAllText(file, "bad row\n");
            Reject(() => SeenIds());
            Console.WriteLine("{0} seller checks passed.", checks);
            return 0;
        }
        finally { File.Delete(file); }
    }
}
