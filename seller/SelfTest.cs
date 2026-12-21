using System;
using System.IO;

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
            File.AppendAllText(file, "bad row\n");
            Reject(() => SeenIds());
            Console.WriteLine("{0} seller checks passed.", checks);
            return 0;
        }
        finally { File.Delete(file); }
    }
}
