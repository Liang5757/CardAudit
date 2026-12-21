using System;
using System.Linq;
using System.Globalization;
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
    static extern bool PrintWindow(IntPtr h, IntPtr dc, uint flags);
    static Bitmap Capture()
    {
        var r = root.Current.BoundingRectangle;
        var bmp = new Bitmap((int)r.Width, (int)r.Height);
        using (var g = Graphics.FromImage(bmp))
        {
            var dc = g.GetHdc();
            bool ok;
            try { ok = PrintWindow(windowHandle, dc, 2); }
            finally { g.ReleaseHdc(dc); }

            if (!ok) { bmp.Dispose(); throw new InvalidOperationException("capture"); }
        }

        return bmp;
    }

    // X coordinates are relative to the plot's left edge. Use actual time labels:
    // a chart need not span exactly thirty days or end at the latest sale.
    static bool AxisTime(string label, out DateTime time)
    {
        return DateTime.TryParseExact(label, new[] { "yyyy/M/d H'时'", "yyyy/M/d H:mm",
            "yyyy/M/d", "yyyy-M-d", "yyyy年M月d日" }, CultureInfo.InvariantCulture,
            DateTimeStyles.AllowWhiteSpaces, out time);
    }

    static double WindowStart(List<Tuple<double, DateTime>> ticks, int width, DateTime today, int days)
    {
        Require(ticks.Count >= 2, "无法识别图表日期，请选择覆盖目标天数的周、月或年图");
        var first = ticks.First();
        var last = ticks.Last();
        // Steam can shift the final date label left to keep it inside the panel.
        // Only snap to the right edge if the other ticks independently predict it.
        if (ticks.Count >= 4 && last.Item1 > width * 0.93 && last.Item1 < width - 5)
        {
            var previous = ticks[ticks.Count - 2];
            double elapsed = (previous.Item2 - first.Item2).TotalHours;
            Require(elapsed > 0, "图表时间顺序异常");
            double predicted = first.Item1 + (previous.Item1 - first.Item1) *
                (last.Item2 - first.Item2).TotalHours / elapsed;
            if (Math.Abs(predicted - width) <= 5) last = Tuple.Create((double)width, last.Item2);
        }
        double span = last.Item1 - first.Item1;
        double hours = (last.Item2 - first.Item2).TotalHours;
        Require(span >= width * 0.4 && hours > 0, "图表时间轴无效");
        double scale = span / hours;
        foreach (var tick in ticks.Take(ticks.Count - 1))
            Require(Math.Abs(first.Item1 + (tick.Item2 - first.Item2).TotalHours * scale - tick.Item1) <= 5,
                "图表日期与横坐标不一致");
        double start = first.Item1 + (today.Date.AddDays(1 - days) - first.Item2).TotalHours * scale;
        double end = first.Item1 + (today.Date - first.Item2).TotalHours * scale;
        Require(start >= -3 && end <= width + 3 && end + 24 * scale >= width - 5,
            "图表未覆盖日期范围或已过期，请切换合适的周、月或年图");
        Require(24 * scale >= 1 && width - start >= 1, "时间轴精度不足，请缩短图表范围");
        // Avoid rounding noise dropping the first in-window pixel.
        return Math.Max(0, Math.Round(start, 6));
    }

    static double ReadStart(int x0, int y0, int width, DateTime today)
    {
        var ticks = new List<Tuple<double, DateTime>>();
        foreach (var node in snapshot.OrderBy(n => n.Bounds.X))
        {
            double x = node.Bounds.X + node.Bounds.Width / 2 - x0;
            DateTime time;
            if (node.Kind == T.Text && node.Bounds.Y >= y0 - 4 && node.Bounds.Y <= y0 + 50 &&
                x >= -4 && x <= width + 4 && AxisTime(node.Name, out time))
                ticks.Add(Tuple.Create(x, time));
        }
        return WindowStart(ticks, width, today, rule.Days);
    }

    static bool Volume(Color c)
    {
        return c.B - c.G >= 12 && c.G - c.R >= 10;
    }

    static int PeakHeight(Bitmap bmp, int bx, int by, int width, double start, bool dated)
    {
        Require(bx >= 0 && by >= 315 && bx + width <= bmp.Width && by < bmp.Height,
            "图表不完整，请最大化库存窗口");
        int peak = 0;
        int first = (int)Math.Ceiling(start);
        for (int x = first; x < width; x++)
        {
            // Restrict dated peaks to actual volume bars, not the interpolated line
            // connecting two trades on opposite sides of the cutoff.
            if (dated)
            {
                // Anti-aliasing can put the line and its volume bar one pixel apart.
                bool bar = false;
                for (int i = Math.Max(first, x - 1); i <= Math.Min(width - 1, x + 1); i++)
                    if (Volume(bmp.GetPixel(bx + i, by - 2)) && Volume(bmp.GetPixel(bx + i, by - 3)))
                        bar = true;
                if (!bar) continue;
            }
            int height = 0;
            for (int y = 315; y > 0; y--)
            {
                var c = bmp.GetPixel(bx + x, by - y);
                if (c.R > 145 && c.G > 160 && c.G > c.B * 2 && c.R > c.B * 1.8 && c.G >= c.R)
                {
                    height = y;
                    break;
                }
            }
            peak = Math.Max(peak, height);
        }
        Require(peak > 0, "所选范围内没有可辨认的价格样本，未提交");
        return peak;
    }

    static int EstimatePeak(DateTime today)
    {
        Thread.Sleep(370);
        RefreshSnapshot();
        var ticks = snapshot.Where(e => e.Name.StartsWith("¥ ") && e.Bounds.X < Find("售价中位数").Bounds.X + 165).OrderByDescending(e => e.Bounds.Y).ToList();
        Require(ticks.Count >= 3 && Cents(ticks[0].Name) == 0 && (rule.Peak || Find("月") != null) && Find("价格") != null && Find("数量") != null, "无法识别价格坐标轴");
        int top = Cents(ticks.Last().Name);
        var rect = root.Current.BoundingRectangle;
        int x0 = (int)Find("售价中位数").Bounds.X + 129, y0 = (int)Math.Round(ticks[0].Bounds.Y + ticks[0].Bounds.Height / 2 + 0.5);
        int w = (int)(Find("数量").Bounds.X - x0 - 28);
        Require(w >= 700 && w <= 790 && Math.Abs(ticks.Last().Bounds.Y - ticks[0].Bounds.Y + 302) < 4, "scale");
        int bx = (int)(x0 - rect.X), by = (int)(y0 - rect.Y);
        int peakY = 0;
        using (var bmp = Capture())
        {
            if (!rule.Peak)
            {
                var mo = Find("月").Bounds;
                var color = bmp.GetPixel((int)(mo.X - rect.X - 10), (int)(mo.Y - rect.Y + 12));
                Require(color.R >= 90 && color.G >= 98 && color.B > color.G, "请选择月线");
            }
            double start = rule.Peak ? ReadStart(x0, y0, w, today) : 0;
            peakY = PeakHeight(bmp, bx, by, w, start, rule.Peak);
        }

        return PeakFromHeight(top, peakY, rule.Peak ? 0 : ReadLowestAsk());
    }

    // This calibration is specific to the observed Chrome layout.
    static int PeakFromHeight(int top, int peakY, int ask)
    {
        Require(top > 0 && peakY > 0 && peakY <= 315, "无法识别价格线");
        double cents = top * (peakY - 1.0) / 315;
        int estimate = (int)Math.Round(cents, MidpointRounding.AwayFromZero);
        Require(estimate > 0 && (top <= 300 || ask > cents + top * 0.01), "图表精度不足，请人工检查高价卡");
        return estimate;
    }
}
