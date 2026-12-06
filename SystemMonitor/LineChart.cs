// =====================================================================
//  LineChart.cs - live line chart drawn by hand,
//  scrolls smoothly every second
// =====================================================================
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace SystemMonitor
{
    internal sealed class LineChart : FrameworkElement
    {
        public static readonly DependencyProperty ProgressProperty =
            DependencyProperty.Register("Progress", typeof(double), typeof(LineChart),
                new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsRender));

        private static readonly Typeface Face = new Typeface("Segoe UI");

        private List<double>[] series = new List<double>[0];
        private Brush[] brushes = new Brush[0];
        private double fixedMax = 100;
        private int ticks = 5;
        private Func<double, string> yFormat = Fmt.Percent;
        private int secondaryFrom = -1;               // series with index >= this use the right axis
        private Func<double, string> yFormat2;

        public LineChart()
        {
            ClipToBounds = true;
            Theme.Changed += delegate { InvalidateVisual(); };
        }

        public double Progress
        {
            get { return (double)GetValue(ProgressProperty); }
            set { SetValue(ProgressProperty, value); }
        }

        // fixedMax = NaN means "choose the maximum automatically"
        public void Configure(List<double>[] data, Brush[] colors, double max, int tickCount, Func<double, string> format)
        {
            Configure(data, colors, max, tickCount, format, -1, null);
        }

        // Series from index secondaryStart on are drawn against a second (right) axis with its own scale
        public void Configure(List<double>[] data, Brush[] colors, double max, int tickCount, Func<double, string> format,
                              int secondaryStart, Func<double, string> format2)
        {
            series = data;
            brushes = colors;
            fixedMax = max;
            ticks = tickCount;
            yFormat = format;
            secondaryFrom = secondaryStart;
            yFormat2 = format2;
            Settle();
        }

        public void Advance()
        {
            DoubleAnimation animation = new DoubleAnimation(0.0, 1.0, Anim.Ms(1000));
            Timeline.SetDesiredFrameRate(animation, 40);
            BeginAnimation(ProgressProperty, animation);
        }

        public void Settle()
        {
            BeginAnimation(ProgressProperty, null);
            SetValue(ProgressProperty, 1.0);
            InvalidateVisual();
        }

        private static FormattedText Txt(string text, double size, Brush brush)
        {
            return new FormattedText(text, Fmt.Inv, FlowDirection.LeftToRight, Face, size, brush);
        }

        private static double NiceCeil(double value)
        {
            if (value <= 0) return 1;
            double magnitude = Math.Pow(10, Math.Floor(Math.Log10(value)));
            double normalized = value / magnitude;
            double niceFactor = normalized <= 1 ? 1 : (normalized <= 2 ? 2 : (normalized <= 5 ? 5 : 10));
            return niceFactor * magnitude;
        }

        // Nice axis maximum for speeds: round in KB below 1 MB/s, in MB above it
        private static double NiceSpeedMax(double speed)
        {
            if (speed >= 1048576.0) return NiceCeil(speed / 1048576.0) * 1048576.0;
            return NiceCeil(speed / 1024.0) * 1024.0;
        }

        // secondary = false: left axis, true: right axis
        private double ComputeMax(bool secondary)
        {
            if (!secondary && !double.IsNaN(fixedMax)) return fixedMax;
            double dataMax = 0;
            for (int i = 0; i < series.Length; i++)
            {
                bool isSecondary = secondaryFrom >= 0 && i >= secondaryFrom;
                if (isSecondary != secondary) continue;
                foreach (double sample in series[i])
                {
                    if (sample > dataMax) dataMax = sample;
                }
            }
            return NiceSpeedMax(Math.Max(dataMax * 1.15, 100.0 * 1024.0));
        }

        protected override void OnRender(DrawingContext drawingContext)
        {
            double width = ActualWidth;
            double height = ActualHeight;
            if (width < 120 || height < 90) return;

            bool hasSecondary = secondaryFrom >= 0 && secondaryFrom < series.Length && yFormat2 != null;
            double rightMargin = hasSecondary ? 92 : 18;
            Rect plot = new Rect(70, 14, width - 70 - rightMargin, height - 14 - 36);
            double primaryMax = ComputeMax(false);
            if (primaryMax <= 0) primaryMax = 1;
            double secondaryMax = hasSecondary ? ComputeMax(true) : 1;
            if (secondaryMax <= 0) secondaryMax = 1;

            // grid + y labels
            Pen gridPen = new Pen(Theme.Divider, 1);
            for (int i = 0; i <= ticks; i++)
            {
                double fraction = (double)i / ticks;
                double y = plot.Bottom - fraction * plot.Height;
                drawingContext.DrawLine(gridPen, new Point(plot.Left, y), new Point(plot.Right, y));
                FormattedText label = Txt(yFormat(primaryMax * fraction), 12, Theme.SubText);
                drawingContext.DrawText(label, new Point(plot.Left - 10 - label.Width, y - label.Height / 2));
                if (hasSecondary)
                {
                    FormattedText secondaryLabel = Txt(yFormat2(secondaryMax * fraction), 12, Theme.SubText);
                    drawingContext.DrawText(secondaryLabel, new Point(plot.Right + 10, y - secondaryLabel.Height / 2));
                }
            }

            // x labels
            double labelY = plot.Bottom + 10;
            FormattedText startLabel = Txt("-60s", 12, Theme.SubText);
            FormattedText middleLabel = Txt("-30s", 12, Theme.SubText);
            FormattedText endLabel = Txt("now", 12, Theme.SubText);
            drawingContext.DrawText(startLabel, new Point(plot.Left - startLabel.Width / 2, labelY));
            drawingContext.DrawText(middleLabel, new Point(plot.Left + plot.Width / 2 - middleLabel.Width / 2, labelY));
            drawingContext.DrawText(endLabel, new Point(plot.Right - endLabel.Width / 2, labelY));

            // lines
            double step = plot.Width / 60.0;
            double progress = Progress;
            drawingContext.PushClip(new RectangleGeometry(new Rect(plot.Left, plot.Top - 3, plot.Width, plot.Height + 6)));

            for (int seriesIndex = 0; seriesIndex < series.Length; seriesIndex++)
            {
                List<double> data = series[seriesIndex];
                int count = data.Count;
                if (count < 2) continue;
                Brush brush = seriesIndex < brushes.Length ? brushes[seriesIndex] : Theme.Accent;
                double useMax = (hasSecondary && seriesIndex >= secondaryFrom) ? secondaryMax : primaryMax;

                List<Point> points = new List<Point>(count);
                for (int k = 0; k < count; k++)
                {
                    int stepsFromNewest = count - 1 - k; // steps away from the newest sample
                    double x = plot.Right - stepsFromNewest * step + (1.0 - progress) * step;
                    double normalizedValue = Math.Max(0.0, Math.Min(1.0, data[k] / useMax));
                    double y = plot.Bottom - normalizedValue * plot.Height;
                    points.Add(new Point(x, y));
                }

                StreamGeometry line = new StreamGeometry();
                using (StreamGeometryContext lineContext = line.Open())
                {
                    lineContext.BeginFigure(points[0], false, false);
                    for (int k = 1; k < count; k++) lineContext.LineTo(points[k], true, true);
                }
                line.Freeze();

                StreamGeometry area = new StreamGeometry();
                using (StreamGeometryContext areaContext = area.Open())
                {
                    areaContext.BeginFigure(new Point(points[0].X, plot.Bottom), true, true);
                    for (int k = 0; k < count; k++) areaContext.LineTo(points[k], false, false);
                    areaContext.LineTo(new Point(points[count - 1].X, plot.Bottom), false, false);
                }
                area.Freeze();

                drawingContext.PushOpacity(0.18);
                drawingContext.DrawGeometry(brush, null, area);
                drawingContext.Pop();

                Pen pen = new Pen(brush, 2.4);
                pen.LineJoin = PenLineJoin.Round;
                pen.StartLineCap = PenLineCap.Round;
                pen.EndLineCap = PenLineCap.Round;
                drawingContext.DrawGeometry(null, pen, line);
            }

            drawingContext.Pop(); // clip
        }
    }
}
