using System;
using System.Windows;
using System.Windows.Media;

namespace FiveStack.wpf.Theme;

// Drawn state symbols, so every abnormal state has a shape as well as a colour
// (REQ-USE-002). Normal draws nothing: the screen stays quiet until something is wrong.
//   Unacked  filled triangle with a mark   active alarm, not acknowledged
//   Acked    outlined triangle             active alarm, acknowledged
//   Recovered      amber diamond           condition gone, not acknowledged
//   AwaitingReset  dim diamond             condition gone and acknowledged
//   Offline  circle struck through         no signal from the device
//   Fault    cross in a square             device reports a fault
//   Accepted check mark                    command accepted
//   Rejected cross                         command rejected or not sent
public sealed class StateIcon : FrameworkElement
{
    public static readonly DependencyProperty KindProperty = DependencyProperty.Register(
        nameof(Kind), typeof(string), typeof(StateIcon),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.AffectsMeasure));

    public static readonly DependencyProperty SizeProperty = DependencyProperty.Register(
        nameof(Size), typeof(double), typeof(StateIcon),
        new FrameworkPropertyMetadata(12.0, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.AffectsMeasure));

    public static readonly DependencyProperty ForegroundProperty = DependencyProperty.Register(
        nameof(Foreground), typeof(Brush), typeof(StateIcon),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    // Space after the icon, reserved only when an icon is drawn, so text stays aligned when it is not.
    public static readonly DependencyProperty GapProperty = DependencyProperty.Register(
        nameof(Gap), typeof(double), typeof(StateIcon),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public double Gap { get => (double)GetValue(GapProperty); set => SetValue(GapProperty, value); }

    // Capital letters sit above the middle of a text line. Lifting the symbol by the same
    // amount puts it on the text's optical centre wherever an icon sits beside a label.
    public static readonly DependencyProperty LiftProperty = DependencyProperty.Register(
        nameof(Lift), typeof(double), typeof(StateIcon),
        new FrameworkPropertyMetadata(1.5, FrameworkPropertyMetadataOptions.AffectsRender));

    public double Lift { get => (double)GetValue(LiftProperty); set => SetValue(LiftProperty, value); }

    public string Kind { get => (string)GetValue(KindProperty); set => SetValue(KindProperty, value); }
    public double Size { get => (double)GetValue(SizeProperty); set => SetValue(SizeProperty, value); }

    // Optional override; otherwise the colour follows the kind.
    public Brush? Foreground { get => (Brush?)GetValue(ForegroundProperty); set => SetValue(ForegroundProperty, value); }

    private bool Draws => Kind is "Unacked" or "Acked" or "Recovered" or "AwaitingReset" or "Offline" or "Fault" or "Accepted" or "Rejected";

    protected override Size MeasureOverride(Size availableSize) =>
        Draws ? new Size(Size + Gap, Size) : new Size(0, 0);

    protected override void OnRender(DrawingContext dc)
    {
        if (!Draws)
            return;

        double s = Size;
        dc.PushTransform(new TranslateTransform(0, -Lift));
        Brush brush = Foreground ?? Resource(Kind switch
        {
            "Unacked" or "Acked" or "Rejected" => "AlarmTextBrush",
            "Recovered" => "ClearedBrush",
            "AwaitingReset" => "ClearedDimBrush",
            "Accepted" => "TextBrush",
            _ => "DimBrush"
        });
        var pen = new Pen(brush, 1.5) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        pen.Freeze();

        switch (Kind)
        {
            case "Unacked":
            {
                var tri = Triangle(s, 0);
                dc.DrawGeometry(brush, null, tri);
                var mark = Resource("PanelBrush");
                dc.DrawRectangle(mark, null, new Rect(s / 2 - 0.9, s * 0.38, 1.8, s * 0.28));
                dc.DrawRectangle(mark, null, new Rect(s / 2 - 0.9, s * 0.74, 1.8, 1.8));
                break;
            }
            case "Acked":
                dc.DrawGeometry(null, pen, Triangle(s, 0.75));
                break;
            case "Recovered":
            case "AwaitingReset":
            {
                var g = new StreamGeometry();
                using (var c = g.Open())
                {
                    c.BeginFigure(new Point(s / 2, 0.75), false, true);
                    c.LineTo(new Point(s - 0.75, s / 2), true, true);
                    c.LineTo(new Point(s / 2, s - 0.75), true, true);
                    c.LineTo(new Point(0.75, s / 2), true, true);
                }
                g.Freeze();
                dc.DrawGeometry(null, pen, g);
                break;
            }
            case "Offline":
                dc.DrawEllipse(null, pen, new Point(s / 2, s / 2), s / 2 - 0.75, s / 2 - 0.75);
                dc.DrawLine(pen, new Point(s * 0.2, s * 0.8), new Point(s * 0.8, s * 0.2));
                break;
            case "Fault":
                dc.DrawRectangle(null, pen, new Rect(0.75, 0.75, s - 1.5, s - 1.5));
                dc.DrawLine(pen, new Point(s * 0.3, s * 0.3), new Point(s * 0.7, s * 0.7));
                dc.DrawLine(pen, new Point(s * 0.7, s * 0.3), new Point(s * 0.3, s * 0.7));
                break;
            case "Rejected":
                dc.DrawLine(pen, new Point(s * 0.2, s * 0.2), new Point(s * 0.8, s * 0.8));
                dc.DrawLine(pen, new Point(s * 0.8, s * 0.2), new Point(s * 0.2, s * 0.8));
                break;
            case "Accepted":
            {
                var g = new StreamGeometry();
                using (var c = g.Open())
                {
                    c.BeginFigure(new Point(s * 0.12, s * 0.55), false, false);
                    c.LineTo(new Point(s * 0.4, s * 0.82), true, true);
                    c.LineTo(new Point(s * 0.9, s * 0.2), true, true);
                }
                g.Freeze();
                dc.DrawGeometry(null, pen, g);
                break;
            }
        }
    }

    private static StreamGeometry Triangle(double s, double inset)
    {
        var g = new StreamGeometry();
        using (var c = g.Open())
        {
            c.BeginFigure(new Point(s / 2, inset), true, true);
            c.LineTo(new Point(s - inset, s - inset), true, true);
            c.LineTo(new Point(inset, s - inset), true, true);
        }
        g.Freeze();
        return g;
    }

    private static Brush Resource(string key) =>
        Application.Current?.TryFindResource(key) as Brush ?? Brushes.Gray;
}
