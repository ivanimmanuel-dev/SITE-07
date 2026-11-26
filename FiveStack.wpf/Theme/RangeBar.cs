using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace FiveStack.wpf.Theme;

// Where a reading sits against its alarm limits (REQ-FUN-016): the normal band,
// a tick and value for each limit, and a marker for the reading. A reading past
// the scale is pinned to the edge with an arrow.
public sealed class RangeBar : FrameworkElement
{
    public static readonly DependencyProperty MinimumProperty = Register(nameof(Minimum), 0.0);
    public static readonly DependencyProperty MaximumProperty = Register(nameof(Maximum), 100.0);
    public static readonly DependencyProperty LowProperty = Register(nameof(Low), double.NaN);
    public static readonly DependencyProperty HighProperty = Register(nameof(High), double.NaN);
    public static readonly DependencyProperty ValueProperty = Register(nameof(Value), double.NaN);

    public static readonly DependencyProperty ForegroundProperty = DependencyProperty.Register(
        nameof(Foreground), typeof(Brush), typeof(RangeBar),
        new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));

    private static DependencyProperty Register(string name, double fallback) =>
        DependencyProperty.Register(name, typeof(double), typeof(RangeBar),
            new FrameworkPropertyMetadata(fallback, FrameworkPropertyMetadataOptions.AffectsRender));

    public double Minimum { get => (double)GetValue(MinimumProperty); set => SetValue(MinimumProperty, value); }
    public double Maximum { get => (double)GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }
    public double Low { get => (double)GetValue(LowProperty); set => SetValue(LowProperty, value); }
    public double High { get => (double)GetValue(HighProperty); set => SetValue(HighProperty, value); }
    public double Value { get => (double)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public Brush Foreground { get => (Brush)GetValue(ForegroundProperty); set => SetValue(ForegroundProperty, value); }

    private const double BarTop = 4, BarHeight = 6;

    protected override Size MeasureOverride(Size availableSize) =>
        new(double.IsInfinity(availableSize.Width) ? 100 : availableSize.Width, 26);

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth;
        if (w < 20 || Maximum <= Minimum)
            return;

        // Keep a margin so pinned markers and centred labels stay inside.
        const double pad = 6;
        double X(double v) => pad + Math.Clamp((v - Minimum) / (Maximum - Minimum), 0, 1) * (w - 2 * pad);

        var track = Resource("TrackBrush");
        var band = Resource("BandBrush");
        var tick = Resource("DimBrush");

        dc.DrawRectangle(track, null, new Rect(pad, BarTop, w - 2 * pad, BarHeight));

        double low = double.IsNaN(Low) ? Minimum : Low;
        double high = double.IsNaN(High) ? Maximum : High;
        dc.DrawRectangle(band, null, new Rect(X(low), BarTop, Math.Max(0, X(high) - X(low)), BarHeight));

        var tickPen = new Pen(tick, 1);
        tickPen.Freeze();
        double dip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        foreach (double limit in new[] { Low, High })
        {
            if (double.IsNaN(limit))
                continue;
            double x = Math.Round(X(limit)) + 0.5;
            dc.DrawLine(tickPen, new Point(x, BarTop - 2), new Point(x, BarTop + BarHeight + 2));

            var label = new FormattedText(
                limit.ToString("0.#", CultureInfo.InvariantCulture),
                CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Bahnschrift"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal),
                9.5, tick, dip);
            double lx = Math.Clamp(x - label.Width / 2, 0, w - label.Width);
            dc.DrawText(label, new Point(lx, BarTop + BarHeight + 3));
        }

        if (double.IsNaN(Value))
            return;

        double vx = X(Value);
        dc.DrawRectangle(Foreground, null, new Rect(vx - 1.5, BarTop - 3, 3, BarHeight + 6));
        if (Value < Minimum || Value > Maximum)
        {
            double dir = Value < Minimum ? -1 : 1;
            var tri = new StreamGeometry();
            using (var g = tri.Open())
            {
                g.BeginFigure(new Point(vx + dir * 5, BarTop + BarHeight / 2), true, true);
                g.LineTo(new Point(vx + dir * 1.5, BarTop - 1), true, false);
                g.LineTo(new Point(vx + dir * 1.5, BarTop + BarHeight + 1), true, false);
            }
            tri.Freeze();
            dc.DrawGeometry(Foreground, null, tri);
        }
    }

    private static Brush Resource(string key) =>
        Application.Current?.TryFindResource(key) as Brush ?? Brushes.Gray;
}
