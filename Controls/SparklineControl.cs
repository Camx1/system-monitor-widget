using System.Windows;
using System.Windows.Media;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using Pen = System.Windows.Media.Pen;
using Point = System.Windows.Point;

namespace SystemWidget.Controls;

public sealed class SparklineControl : FrameworkElement
{
    public static readonly DependencyProperty ValuesProperty =
        DependencyProperty.Register(
            nameof(Values),
            typeof(IReadOnlyList<double>),
            typeof(SparklineControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty StrokeBrushProperty =
        DependencyProperty.Register(
            nameof(StrokeBrush),
            typeof(Brush),
            typeof(SparklineControl),
            new FrameworkPropertyMetadata(Brushes.Cyan, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty FillColorProperty =
        DependencyProperty.Register(
            nameof(FillColor),
            typeof(Color),
            typeof(SparklineControl),
            new FrameworkPropertyMetadata(Color.FromArgb(64, 0, 212, 255), FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty MaxValueProperty =
        DependencyProperty.Register(
            nameof(MaxValue),
            typeof(double),
            typeof(SparklineControl),
            new FrameworkPropertyMetadata(100.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public IReadOnlyList<double>? Values
    {
        get => (IReadOnlyList<double>?)GetValue(ValuesProperty);
        set => SetValue(ValuesProperty, value);
    }

    public Brush StrokeBrush
    {
        get => (Brush)GetValue(StrokeBrushProperty);
        set => SetValue(StrokeBrushProperty, value);
    }

    public Color FillColor
    {
        get => (Color)GetValue(FillColorProperty);
        set => SetValue(FillColorProperty, value);
    }

    public double MaxValue
    {
        get => (double)GetValue(MaxValueProperty);
        set => SetValue(MaxValueProperty, value);
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);

        var width = ActualWidth;
        var height = ActualHeight;
        if (width <= 2 || height <= 2) return;

        // Subtle baseline
        var gridPen = new Pen(new SolidColorBrush(Color.FromArgb(24, 255, 255, 255)), 1);
        gridPen.Freeze();
        dc.DrawLine(gridPen, new Point(0, height * 0.5), new Point(width, height * 0.5));

        var values = Values;
        if (values == null || values.Count < 2) return;

        var maxVal = MaxValue > 0 ? MaxValue : 100.0;
        var count = values.Count;
        var stepX = width / Math.Max(1, count - 1);

        var points = new Point[count];
        for (int i = 0; i < count; i++)
        {
            var clamped = Math.Clamp(values[i], 0, maxVal);
            var x = i * stepX;
            var y = height - (clamped / maxVal) * (height - 4) - 2;
            points[i] = new Point(x, y);
        }

        // Fill geometry
        var fillGeometry = new StreamGeometry();
        using (var ctx = fillGeometry.Open())
        {
            ctx.BeginFigure(new Point(points[0].X, height), true, true);
            for (int i = 0; i < points.Length; i++)
            {
                ctx.LineTo(points[i], false, false);
            }
            ctx.LineTo(new Point(points[^1].X, height), false, false);
        }
        fillGeometry.Freeze();

        var fillBrush = new LinearGradientBrush(
            FillColor,
            Color.FromArgb(0, FillColor.R, FillColor.G, FillColor.B),
            90);
        fillBrush.Freeze();
        dc.DrawGeometry(fillBrush, null, fillGeometry);

        // Stroke geometry
        var lineGeometry = new StreamGeometry();
        using (var ctx = lineGeometry.Open())
        {
            ctx.BeginFigure(points[0], false, false);
            for (int i = 1; i < points.Length; i++)
            {
                ctx.LineTo(points[i], true, true);
            }
        }
        lineGeometry.Freeze();

        var pen = new Pen(StrokeBrush, 1.8)
        {
            LineJoin = PenLineJoin.Round,
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round
        };
        pen.Freeze();
        dc.DrawGeometry(null, pen, lineGeometry);
    }
}
