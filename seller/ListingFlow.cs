using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Automation;
using A = System.Windows.Automation.AutomationElement;
using T = System.Windows.Automation.ControlType;

internal static partial class Sales
{
    static string selectedMarketLink;

    static void CheckSelection(string name)
    {
        var market = Market();
        Require(Find(name) != null && (market == null || market.TextValue == selectedMarketLink),
            "卡片详情发生变化");
    }

    static void SelectCard(UiNode item)
    {
        item.Click();
        Thread.Sleep(375);
        Wait(() => snapshot.Count(e => e.Name == "出售" && e.Kind == T.Button && e.Enabled) == 1 && snapshot.Count(e => e.Name == "在社区市场中查看") == 1 && Market() != null, 4000);
        Require(Market() != null && snapshot.Any(e => e.Name.Contains("集换式卡牌, 可交易, 可出售")), "wrong type");
        string link = Market().TextValue;
        Thread.Sleep(250);
        RefreshSnapshot();
        Require(Market() != null && Market().TextValue == link &&
            Cards().Count(e => Id(e) == Id(item)) == 1, "卡片详情未稳定");
        selectedMarketLink = link;
    }

    static void Open()
    {
        Button("出售").Click();
        Wait(() => Find("物品挂单出售") != null && (rule.Market || Find("售价中位数") != null) && Find("当前市场低价：") != null && snapshot.Count(e => e.Kind == T.Edit && e.TextValue.Length > 0) == 2);
    }

    static void SetPrice(int cents)
    {
        Require(live, "预览模式禁止改价");
        CheckInventory();
        ((ValuePattern)PriceField(0).Element.GetCurrentPattern(ValuePattern.Pattern)).SetValue((cents / 100m).ToString("F2"));
        Thread.Sleep(170);
        RefreshSnapshot();
    }

    static void OpenConfirmation()
    {
        Require(live, "预览模式禁止提交");
        CheckInventory();
        var tog = (TogglePattern)Agree().Element.GetCurrentPattern(TogglePattern.Pattern);
        if (tog.Current.ToggleState == ToggleState.Off)
        {
            tog.Toggle();
            Thread.Sleep(100);
        }

        Require(tog.Current.ToggleState == ToggleState.On, "agreement");
        Button("继续").Click();
        Wait(() => Find("确认售价") != null && Find("挂单出售") != null);
        Thread.Sleep(180);
        RefreshSnapshot();
    }

    static void Submit(string id, string name, int low, int high, int pay, int net)
    {
        RefreshSnapshot();
        CheckSelection(name);
        Require(live && Find("确认售价") != null &&
            snapshot.Any(e => e.Name.EndsWith("集换式卡牌")) &&
            low == ReadLowestAsk() && Cents(PriceField(0).TextValue) == pay &&
            Cents(PriceField(1).TextValue) == net, "确认页内容变化");
        var go = Button("挂单出售");
        Dispatch(id, name, low, high, pay, net, go.Click);
        Wait(() => snapshot.Any(e => e.Name.Contains("您必须在 Steam 手机应用中验证")) || snapshot.Any(e => e.Name.Contains("挂单") && e.Name.Contains("成功")) || snapshot.Any(e => e.Name.Contains("出错") || e.Name.Contains("错误")), 13000);
        if (snapshot.Any(e => e.Name.Contains("您必须在 Steam 手机应用中验证")))
        {
            AppendRecord("phone", id, name, low, high, pay, net);
        }
        else if (snapshot.Any(e => e.Name.Contains("挂单") && e.Name.Contains("成功")))
        {
            AppendRecord("listed", id, name, low, high, pay, net);
        }
        else
        {
            throw new Exception("Steam 返回错误，请核实挂单状态");
        }

        Button("关闭").Click();
        Wait(() => Cards().Count > 0 && Find("确认售价") == null && Find("挂单出售") == null);
    }

    static void Sell(string id, string name)
    {
        Require(Find("物品挂单出售") != null && Find(name) != null && snapshot.Any(e => e.Name.EndsWith("集换式卡牌")), "title");
        DateTime today = DateTime.Today;
        int low = ReadLowestAsk(), hi = 0;
        if (!rule.Market)
        {
            hi = EstimatePeak(today);
            Require(hi == EstimatePeak(today), "图表读数未稳定");
        }
        int pay = rule.Target(low, hi);
        CheckSelection(name);
        Require(ReadLowestAsk() == low, "当前最低挂价已变化");
        Console.WriteLine("{0}  最低挂价 {1} 分，买家目标价 {2} 分", name, low, pay);
        if (!rule.Market) Console.WriteLine("图表高点估算 {0} 分", hi);
        if (!live)
        {
            Console.WriteLine("预览完成，未改价或提交。请手动关闭出售窗口。");
            return;
        }
        Require(Cents(PriceField(0).TextValue) > 0, "initial amount");
        if (pay != Cents(PriceField(0).TextValue))
            SetPrice(pay);
        int net = Cents(PriceField(1).TextValue);
        Require(net > 0 && net < pay && Cents(PriceField(0).TextValue) == pay && ReadLowestAsk() == low && Find(name) != null, "amounts");
        Console.WriteLine("预计实收 {0} 分", net);
        OpenConfirmation();
        for (int tick = 1; Cents(PriceField(0).TextValue) < pay && tick <= 3; tick++)
        {
            Console.WriteLine("Steam adjusted {0} to {1}", pay, PriceField(0).TextValue);
            Require(Find(name) != null && ReadLowestAsk() == low && pay - Cents(PriceField(0).TextValue) <= 2, "unexpected rounding");
            Button("返回").Click();
            Wait(() => Find("物品挂单出售") != null && Find("当前市场低价：") != null && Find(name) != null);
            SetPrice(pay + tick);
            Require(Cents(PriceField(0).TextValue) == pay + tick, "next tick");
            net = Cents(PriceField(1).TextValue);
            OpenConfirmation();
        }

        int shown = Cents(PriceField(0).TextValue);
        Require(shown >= pay && shown - pay <= rule.Tolerance, "Steam 价格档位无法匹配所选目标价，未提交");
        Require(!rule.Peak || today == DateTime.Today, "日期已改变，请重新定价");
        Submit(id, name, low, hi, shown, net);
    }

    static void VerifyFilters()
    {
        foreach (var key in new[]
        {
            "misc_marketable",
            "cardborder_cardborder_0",
            "cardborder_cardborder_1"
        })
        {
            var box = snapshot.Single(e => e.AutomationId == "tag_filter_753_0_" + key);
            Require(((TogglePattern)box.Element.GetCurrentPattern(TogglePattern.Pattern)).Current.ToggleState == ToggleState.On, "filter changed");
        }
    }

    static void Run(int limit)
    {
        var visited = new HashSet<string>();
        for (int i = 0; i < limit;)
        {
            RefreshSnapshot();
            VerifyFilters();
            var done = SeenIds();
            var cards = Cards();
            Require(cards.Count > 0 && cards.Count <= 25, "当前页没有可识别的 Steam 卡牌");
            var item = cards.FirstOrDefault(e => !done.Contains(Id(e)));
            if (item == null)
            {
                var next = snapshot.FirstOrDefault(e => e.AutomationId == "pagebtn_next" && e.Enabled);
                if (next == null || cards.Count < 25)
                    break;
                string prev = Id(cards[0]);
                Require(visited.Add(prev), "分页重复");
                next.Click();
                Thread.Sleep(500);
                Wait(() => Cards().Count > 0 && Id(Cards()[0]) != prev);
                continue;
            }

            string id = Id(item);
            SelectCard(item);
            // Identify the title by its image and relation to the inventory grid,
            // without relying on a fixed desktop X or Y position.
            var titles = snapshot.Where(e => e.Kind == T.Text && e.Bounds.Width > 490 &&
                    e.Bounds.Height >= 44 && e.Bounds.X > item.Bounds.X &&
                    e.Name.Length > 0 && snapshot.Any(img => img.Kind == T.Image && img.Name == e.Name))
                .Select(e => e.Name).Distinct().ToList();
            Require(titles.Count == 1, "无法唯一识别卡名");
            string name = titles[0];
            Require(name.IndexOfAny(new[] { '\t', '\r', '\n' }) == -1, "卡名含特殊字符");
            Open();
            Sell(id, name);
            i++;
            if (!live) return;
            Console.WriteLine("已处理 {0}/{1}", i, limit);
        }
    }
}
