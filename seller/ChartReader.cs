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

    static int EstimateMonthlyPeak()
    {
        Thread.Sleep(370);
        RefreshSnapshot();
        var ticks = snapshot.Where(e => e.Name.StartsWith("¥ ") && e.Bounds.X < Find("售价中位数").Bounds.X + 165).OrderByDescending(e => e.Bounds.Y).ToList();
        Require(ticks.Count >= 3 && Cents(ticks[0].Name) == 0 && Find("月") != null && Find("价格") != null && Find("数量") != null, "no monthly scale");
        int top = Cents(ticks.Last().Name);
        var rect = root.Current.BoundingRectangle;
        int x0 = (int)Find("售价中位数").Bounds.X + 129, y0 = (int)Math.Round(ticks[0].Bounds.Y + ticks[0].Bounds.Height / 2 + 0.5);
        int w = (int)(Find("数量").Bounds.X - x0 - 28);
        Require(w >= 700 && w <= 790 && Math.Abs(ticks.Last().Bounds.Y - ticks[0].Bounds.Y + 302) < 4, "scale");
        int bx = (int)(x0 - rect.X), by = (int)(y0 - rect.Y);
        int peakY = 0;
        using (var bmp = Capture())
        {
            var mo = Find("月").Bounds;
            var color = bmp.GetPixel((int)(mo.X - rect.X - 10), (int)(mo.Y - rect.Y + 12));
            Require(color.R >= 90 && color.G >= 98 && color.B > color.G, "not month");
            for (int y = 315; y > 0 && peakY == 0; y--)
                for (int x = 0; x < w; x++)
                {
                    var c = bmp.GetPixel(bx + x, by - y);
                    if (c.R > 145 && c.G > 160 && c.G > c.B * 2 && c.R > c.B * 1.8 && c.G >= c.R)
                    {
                        peakY = y;
                        break;
                    }
                }
        }

        return PeakFromHeight(top, peakY, ReadLowestAsk());
    }

    // This calibration is specific to the observed Chrome layout.
    static int PeakFromHeight(int top, int peakY, int ask)
    {
        Require(top > 0 && peakY > 0 && peakY <= 315, "无法识别月线");
        double cents = top * (peakY - 1.0) / 315;
        int estimate = (int)Math.Round(cents, MidpointRounding.AwayFromZero);
        Require(estimate > 0 && (top <= 300 || ask > cents + top * 0.01), "图表精度不足，请人工检查高价卡");
        return estimate;
    }
}
