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
    [DllImport("user32.dll")]
    static extern bool SetProcessDPIAware();
    static IntPtr windowHandle = IntPtr.Zero;
    static A root, doc;
    static Condition Kind(T t)
    {
        return new PropertyCondition(A.ControlTypeProperty, t);
    }

    static A One(A a, Condition c)
    {
        return a.FindFirst(TreeScope.Descendants, c);
    }

    static string Value(A a)
    {
        return a.GetCurrentPropertyValue(ValuePattern.ValueProperty, true) as string ?? "";
    }

    static void Require(bool ok, string why)
    {
        if (!ok)
            throw new Exception(why);
    }

    static string inventory, title;
    static readonly Regex InventoryUrl = new Regex(
        @"\Ahttps://steamcommunity\.com/(?:id/[A-Za-z0-9_-]+|profiles/[0-9]+)/inventory/?#753\z");

    static void CheckInventory()
    {
        Require(root.Current.NativeWindowHandle == windowHandle.ToInt64() &&
            root.Current.Name.StartsWith(title + " - Google Chrome", StringComparison.Ordinal) &&
            Value(doc) == inventory && doc.Current.Name == title, "库存窗口或账号已变化");
    }

    static void Start()
    {
        SetProcessDPIAware();
        const string prefix = "Steam 社区 :: ";
        const string suffix = " :: 物品库存 - Google Chrome";
        var windows = A.RootElement.FindAll(TreeScope.Children,
                new PropertyCondition(A.ClassNameProperty, "Chrome_WidgetWin_1"))
            .Cast<A>().Where(w => w.Current.Name.StartsWith(prefix, StringComparison.Ordinal) &&
                w.Current.Name.Contains(suffix) && w.Current.NativeWindowHandle != 0 &&
                System.Diagnostics.Process.GetProcessById(w.Current.ProcessId).ProcessName == "chrome")
            .Select(w => new IntPtr(w.Current.NativeWindowHandle)).Distinct().ToArray();
        Require(windows.Length == 1, "请只保留一个显示简体中文 Steam 库存的 Chrome 窗口，并将库存标签置于活动状态");
        windowHandle = windows[0];
        root = A.FromHandle(windowHandle);
        doc = One(root, Kind(T.Document));
        Require(doc != null, "Chrome 未提供可访问性树");
        inventory = Value(doc);
        title = doc.Current.Name;
        Require(InventoryUrl.IsMatch(inventory) && title.StartsWith(prefix) && title.EndsWith(" :: 物品库存"),
            "请在自己的 Steam 社区库存选择 Steam 分类，地址末尾应为 #753");
        CheckInventory();
        Console.WriteLine("已连接 {0}", title);
    }

    class UiNode
    {
        public A Element;
        public string Name, TextValue, AutomationId;
        public T Kind;
        public System.Windows.Rect Bounds;
        public bool Enabled;
        public UiNode(A x)
        {
            Element = x;
            var c = Element.Cached;
            Name = c.Name ?? "";
            AutomationId = c.AutomationId;
            TextValue = x.GetCachedPropertyValue(ValuePattern.ValueProperty, true) as string ?? "";
            Bounds = c.BoundingRectangle;
            Kind = c.ControlType;
            Enabled = c.IsEnabled;
        }

        public void Click()
        {
            CheckInventory();
            Require(Element.Current.IsEnabled && Element.Current.Name == Name &&
                (Kind != T.Hyperlink || Value(Element) == TextValue), "目标控件发生变化");
            object p;
            if (Element.TryGetCurrentPattern(InvokePattern.Pattern, out p))
            {
                ((InvokePattern)p).Invoke();
                return;
            }

            throw new Exception("此控件无法点击");
        }
    }

    static List<UiNode> snapshot;
    static void RefreshSnapshot()
    {
        for (int j = 0;; j++)
        {
            try
            {
                CaptureElements();
                return;
            }
            catch (ElementNotAvailableException)
            {
                if (j >= 5)
                    throw;
                Thread.Sleep(80);
            }
            catch (COMException)
            {
                if (j >= 5)
                    throw;
                Thread.Sleep(80);
            }
        }
    }

    static void CaptureElements()
    {
        CheckInventory();
        var cr = new CacheRequest();
        foreach (var p in new[]
        {
            A.NameProperty,
            A.AutomationIdProperty,
            A.ControlTypeProperty,
            A.IsEnabledProperty,
            A.BoundingRectangleProperty,
            ValuePattern.ValueProperty
        })
            cr.Add(p);
        using (cr.Activate())
        {
            snapshot = doc.FindAll(TreeScope.Descendants, new OrCondition(Kind(T.Hyperlink), Kind(T.Button), Kind(T.CheckBox), Kind(T.Edit), Kind(T.Text), Kind(T.Pane), Kind(T.Image))).Cast<A>().Select(a => new UiNode(a)).ToList();
        }
    }

    static UiNode Find(string n)
    {
        return snapshot.FirstOrDefault(e => e.Name == n);
    }

    static UiNode Button(string n)
    {
        return snapshot.Single(e => e.Kind == T.Button && e.Name == n && e.Enabled);
    }

    static List<UiNode> Cards()
    {
        return snapshot.Where(e => e.Kind == T.Hyperlink &&
            IsAssetLink(inventory, e.TextValue)).ToList();
    }

    static string Id(UiNode e)
    {
        return e.TextValue.Split('_').Last();
    }

    static bool IsAssetLink(string url, string value)
    {
        return value.StartsWith(url + "_6_", StringComparison.Ordinal) &&
            Regex.IsMatch(value.Substring(url.Length + 3), @"\A[0-9]+\z");
    }

    static void Wait(Func<bool> ok, int ms = 5000)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        do
        {
            Thread.Sleep(80);
            RefreshSnapshot();
            if (ok())
                return;
        }
        while (watch.ElapsedMilliseconds < ms);
        throw new Exception("timeout");
    }

    static UiNode Market()
    {
        return snapshot.FirstOrDefault(e => e.Name == "在社区市场中查看" && e.TextValue.StartsWith("https://steamcommunity.com/market/listings/753/"));
    }

    static UiNode PriceField(int i)
    {
        var fields = snapshot.Where(e => e.Kind == T.Edit && e.Name == "0.00")
            .OrderBy(e => e.Bounds.X).ToArray();
        Require(fields.Length == 2 && fields[0].Bounds.X < fields[1].Bounds.X, "价格栏布局已变化");
        return fields[i];
    }

    static int Cents(string s)
    {
        string text = s.Trim();
        if (text.StartsWith("¥")) text = text.Substring(1).Trim();
        Require(Regex.IsMatch(text, @"\A[0-9]+(?:\.[0-9]{1,2})?\z"), "无法识别人民币金额");
        return checked((int)(decimal.Parse(text, System.Globalization.CultureInfo.InvariantCulture) * 100));
    }

    static int ReadLowestAsk()
    {
        int label = snapshot.IndexOf(snapshot.Single(e => e.Name == "当前市场低价："));
        return Cents(snapshot[label + 1].Name);
    }

    static UiNode Agree()
    {
        return snapshot.Single(e => e.Kind == T.CheckBox && e.Name.StartsWith("我同意《Steam 订户协议》"));
    }
}
