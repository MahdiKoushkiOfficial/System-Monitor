// =====================================================================
//  Controls.cs - reusable UI pieces: icons, animated number / bar,
//  header tabs, dashboard cards, process list, stat box, spec card
// =====================================================================
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Rectangle = System.Windows.Shapes.Rectangle;

namespace SystemMonitor
{
    // =================================================================
    //  ICON VIEW (PNG used as a mask, so it follows the theme color)
    // =================================================================
    internal sealed class IconView : Border
    {
        public IconView(string name, double size, Brush fill)
        {
            Width = size;
            Height = size;
            Background = fill;
            IsHitTestVisible = false;
            RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
            SetIcon(name);
        }

        public void SetIcon(string name)
        {
            ImageSource source = Icons.Get(name);
            if (source == null)
            {
                OpacityMask = null;
                Visibility = Visibility.Hidden;
                return;
            }
            Visibility = Visibility.Visible;
            ImageBrush imageBrush = new ImageBrush(source);
            imageBrush.Stretch = Stretch.Uniform;
            OpacityMask = imageBrush;
        }
    }

    // =================================================================
    //  SMALL ANIMATED CONTROLS
    // =================================================================
    // Text that counts smoothly from the old number to the new one
    internal sealed class AnimatedNumber : TextBlock
    {
        public static readonly DependencyProperty NumberProperty =
            DependencyProperty.Register("Number", typeof(double), typeof(AnimatedNumber),
                new PropertyMetadata(0.0, OnNumberChanged));

        public Func<double, string> Format;

        public AnimatedNumber(Func<double, string> format)
        {
            Format = format;
            Refresh();
        }

        public double Number
        {
            get { return (double)GetValue(NumberProperty); }
            set { SetValue(NumberProperty, value); }
        }

        private static void OnNumberChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((AnimatedNumber)d).Refresh();
        }

        public void Refresh()
        {
            Text = Format != null ? Format(Number) : Number.ToString("0", Fmt.Inv);
        }

        public void AnimateTo(double targetValue)
        {
            DoubleAnimation animation = new DoubleAnimation(targetValue, Anim.Ms(500));
            animation.EasingFunction = Anim.Ease();
            BeginAnimation(NumberProperty, animation);
        }

        public void SetNow(double value)
        {
            BeginAnimation(NumberProperty, null);
            Number = value;
            Refresh();
        }
    }

    // Progress bar whose fill grows smoothly
    internal sealed class BarControl : Grid
    {
        public static readonly DependencyProperty ValueProperty =
            DependencyProperty.Register("Value", typeof(double), typeof(BarControl),
                new PropertyMetadata(0.0, OnValueChanged));

        private readonly Border fill;

        public BarControl()
        {
            Height = 10;
            Border track = new Border();
            track.CornerRadius = new CornerRadius(5);
            track.Background = Theme.Track;
            fill = new Border();
            fill.CornerRadius = new CornerRadius(5);
            fill.Background = Theme.Accent;
            fill.HorizontalAlignment = HorizontalAlignment.Left;
            fill.Width = 0;
            Children.Add(track);
            Children.Add(fill);
            SizeChanged += delegate { UpdateFill(); };
        }

        public double Value
        {
            get { return (double)GetValue(ValueProperty); }
            set { SetValue(ValueProperty, value); }
        }

        private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((BarControl)d).UpdateFill();
        }

        private void UpdateFill()
        {
            double clampedValue = Math.Max(0.0, Math.Min(1.0, Value));
            fill.Width = ActualWidth * clampedValue;
        }

        public void AnimateTo(double fraction)
        {
            DoubleAnimation animation = new DoubleAnimation(fraction, Anim.Ms(600));
            animation.EasingFunction = Anim.Ease();
            BeginAnimation(ValueProperty, animation);
        }
    }

    // =================================================================
    //  UI PIECES
    // =================================================================
    // Header tab (System Usage / System Specifications)
    internal sealed class TabButton : Border
    {
        private readonly Rectangle underline;

        public TabButton(string icon, string text, Action click)
        {
            CornerRadius = new CornerRadius(10);
            Padding = new Thickness(18, 9, 18, 11);
            Margin = new Thickness(5, 0, 5, 0);

            Grid layoutGrid = new Grid();
            StackPanel contentPanel = new StackPanel();
            contentPanel.Orientation = Orientation.Horizontal;

            IconView iconView = new IconView(icon, 18, Theme.Text);
            iconView.Margin = new Thickness(0, 0, 8, 0);
            iconView.VerticalAlignment = VerticalAlignment.Center;
            contentPanel.Children.Add(iconView);

            TextBlock textBlock = new TextBlock();
            textBlock.Text = text;
            textBlock.FontSize = 14;
            textBlock.FontWeight = FontWeights.SemiBold;
            textBlock.Foreground = Theme.Text;
            textBlock.VerticalAlignment = VerticalAlignment.Center;
            contentPanel.Children.Add(textBlock);

            underline = new Rectangle();
            underline.Height = 3;
            underline.RadiusX = 1.5;
            underline.RadiusY = 1.5;
            underline.Fill = Theme.Accent;
            underline.VerticalAlignment = VerticalAlignment.Bottom;
            underline.Margin = new Thickness(0, 0, 0, -8);
            underline.Opacity = 0;
            underline.IsHitTestVisible = false;

            layoutGrid.Children.Add(contentPanel);
            layoutGrid.Children.Add(underline);
            Child = layoutGrid;

            Interactive.Attach(this, click, 1.04);
        }

        public void SetActive(bool active)
        {
            Anim.To(underline, UIElement.OpacityProperty, active ? 1.0 : 0.0, 220);
        }
    }

    // CPU / RAM / DISK card on the main page
    internal sealed class ResourceCard : Border
    {
        private readonly AnimatedNumber valueDisplay;
        private readonly BarControl progressBar;
        private readonly TextBlock subtitle;

        public ResourceCard(string icon, string title, Action click)
        {
            CornerRadius = new CornerRadius(16);
            Padding = new Thickness(20, 18, 20, 18);

            StackPanel contentPanel = new StackPanel();

            StackPanel headerPanel = new StackPanel();
            headerPanel.Orientation = Orientation.Horizontal;
            IconView iconView = new IconView(icon, 22, Theme.Accent);
            iconView.Margin = new Thickness(0, 0, 10, 0);
            headerPanel.Children.Add(iconView);
            TextBlock titleText = new TextBlock();
            titleText.Text = title;
            titleText.FontSize = 15;
            titleText.FontWeight = FontWeights.SemiBold;
            titleText.Foreground = Theme.Text;
            titleText.VerticalAlignment = VerticalAlignment.Center;
            headerPanel.Children.Add(titleText);

            valueDisplay = new AnimatedNumber(Fmt.Percent);
            valueDisplay.FontSize = 42;
            valueDisplay.FontWeight = FontWeights.Bold;
            valueDisplay.Foreground = Theme.Text;
            valueDisplay.Margin = new Thickness(0, 12, 0, 10);

            progressBar = new BarControl();

            subtitle = new TextBlock();
            subtitle.Text = " ";
            subtitle.FontSize = 13;
            subtitle.Foreground = Theme.SubText;
            subtitle.Margin = new Thickness(0, 10, 0, 0);

            contentPanel.Children.Add(headerPanel);
            contentPanel.Children.Add(valueDisplay);
            contentPanel.Children.Add(progressBar);
            contentPanel.Children.Add(subtitle);
            Child = contentPanel;

            Interactive.Attach(this, click, 1.02);
        }

        public void Set(double percent, string subText)
        {
            valueDisplay.AnimateTo(percent);
            progressBar.AnimateTo(percent / 100.0);
            if (subText != null) subtitle.Text = subText;
        }
    }

    // NETWORK card on the main page
    internal sealed class NetworkCard : Border
    {
        private readonly AnimatedNumber down;
        private readonly AnimatedNumber up;

        public NetworkCard(Action click)
        {
            CornerRadius = new CornerRadius(16);
            Padding = new Thickness(20, 16, 20, 16);

            StackPanel contentPanel = new StackPanel();

            StackPanel headerPanel = new StackPanel();
            headerPanel.Orientation = Orientation.Horizontal;
            IconView iconView = new IconView("network", 22, Theme.Accent);
            iconView.Margin = new Thickness(0, 0, 10, 0);
            headerPanel.Children.Add(iconView);
            TextBlock titleText = new TextBlock();
            titleText.Text = "NETWORK";
            titleText.FontSize = 15;
            titleText.FontWeight = FontWeights.SemiBold;
            titleText.Foreground = Theme.Text;
            titleText.VerticalAlignment = VerticalAlignment.Center;
            headerPanel.Children.Add(titleText);
            contentPanel.Children.Add(headerPanel);

            Grid columnsGrid = new Grid();
            columnsGrid.Margin = new Thickness(0, 12, 0, 0);
            columnsGrid.ColumnDefinitions.Add(new ColumnDefinition());
            columnsGrid.ColumnDefinitions.Add(new ColumnDefinition());

            down = new AnimatedNumber(Fmt.Speed);
            up = new AnimatedNumber(Fmt.Speed);
            UIElement left = Block("download", "Download", Theme.Accent, down);
            UIElement right = Block("upload", "Upload", Theme.Accent2, up);
            Grid.SetColumn(right, 1);
            columnsGrid.Children.Add(left);
            columnsGrid.Children.Add(right);
            contentPanel.Children.Add(columnsGrid);

            Child = contentPanel;
            Interactive.Attach(this, click, 1.015);
        }

        private static UIElement Block(string icon, string label, Brush iconBrush, AnimatedNumber number)
        {
            StackPanel outer = new StackPanel();
            outer.HorizontalAlignment = HorizontalAlignment.Center;

            TextBlock labelText = new TextBlock();
            labelText.Text = label;
            labelText.FontSize = 12;
            labelText.Foreground = Theme.SubText;
            labelText.HorizontalAlignment = HorizontalAlignment.Center;
            outer.Children.Add(labelText);

            StackPanel row = new StackPanel();
            row.Orientation = Orientation.Horizontal;
            row.Margin = new Thickness(0, 4, 0, 0);
            IconView iconView = new IconView(icon, 24, iconBrush);
            iconView.Margin = new Thickness(0, 0, 10, 0);
            iconView.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(iconView);
            number.FontSize = 26;
            number.FontWeight = FontWeights.Bold;
            number.Foreground = Theme.Text;
            number.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(number);
            outer.Children.Add(row);
            return outer;
        }

        public void Set(double downBytes, double upBytes)
        {
            down.AnimateTo(downBytes);
            up.AnimateTo(upBytes);
        }
    }

    // One row in the processes list
    internal sealed class ProcRow : Border
    {
        private readonly TextBlock name;
        private readonly TextBlock cpu;
        private readonly TextBlock ram;

        public ProcRow()
        {
            BorderBrush = Theme.Divider;
            BorderThickness = new Thickness(0, 0, 0, 1);
            Padding = new Thickness(0, 8, 0, 8);

            Grid layoutGrid = new Grid();
            layoutGrid.ColumnDefinitions.Add(new ColumnDefinition());
            layoutGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(90) });
            layoutGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) });

            name = MakeText(HorizontalAlignment.Left);
            name.TextTrimming = TextTrimming.CharacterEllipsis;
            cpu = MakeText(HorizontalAlignment.Right);
            ram = MakeText(HorizontalAlignment.Right);
            Grid.SetColumn(cpu, 1);
            Grid.SetColumn(ram, 2);
            layoutGrid.Children.Add(name);
            layoutGrid.Children.Add(cpu);
            layoutGrid.Children.Add(ram);
            Child = layoutGrid;
        }

        // Moves the CPU / RAM values to the left (used while the scrollbar is visible)
        public void SetRightGap(double gap)
        {
            Padding = new Thickness(0, 8, gap, 8);
        }

        private static TextBlock MakeText(HorizontalAlignment align)
        {
            TextBlock textBlock = new TextBlock();
            textBlock.FontSize = 14;
            textBlock.Foreground = Theme.Text;
            textBlock.HorizontalAlignment = align;
            return textBlock;
        }

        public void SetData(ProcInfo processInfo)
        {
            name.Text = processInfo.Name;
            cpu.Text = processInfo.Cpu.ToString("0.0", Fmt.Inv) + "%";
            ram.Text = Fmt.Bytes(processInfo.Ram);
        }
    }

    // "PROCESSES" box: top 5 by default, button expands to top 10 (scrolls inside)
    internal sealed class ProcessBox : Border
    {
        private readonly List<ProcRow> rows = new List<ProcRow>();
        private readonly ScrollViewer scroll;
        private readonly TextBlock toggleText;
        private readonly Grid colHeader;
        private bool expanded;
        private bool scrollbarShown;
        private int dataCount;

        public ProcessBox()
        {
            Background = Theme.Card;
            CornerRadius = new CornerRadius(16);
            Padding = new Thickness(20, 14, 20, 10);

            Grid root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            // header: title + toggle button
            Grid headerGrid = new Grid();
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition());
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            StackPanel titleBox = new StackPanel();
            titleBox.Orientation = Orientation.Horizontal;
            titleBox.VerticalAlignment = VerticalAlignment.Center;
            IconView titleIcon = new IconView("processes", 22, Theme.Accent);
            titleIcon.Margin = new Thickness(0, 0, 10, 0);
            titleIcon.VerticalAlignment = VerticalAlignment.Center;
            titleBox.Children.Add(titleIcon);
            TextBlock title = new TextBlock();
            title.Text = "PROCESSES";
            title.FontSize = 15;
            title.FontWeight = FontWeights.SemiBold;
            title.Foreground = Theme.Text;
            title.VerticalAlignment = VerticalAlignment.Center;
            titleBox.Children.Add(title);
            headerGrid.Children.Add(titleBox);

            // toggle button: idle color = page background color (darker than the card), black/white icon
            Border toggle = new Border();
            toggle.CornerRadius = new CornerRadius(8);
            toggle.Padding = new Thickness(12, 6, 14, 6);
            StackPanel toggleContent = new StackPanel();
            toggleContent.Orientation = Orientation.Horizontal;
            IconView moreIcon = new IconView("more", 14, Theme.Text);
            moreIcon.Margin = new Thickness(0, 0, 8, 0);
            moreIcon.VerticalAlignment = VerticalAlignment.Center;
            toggleContent.Children.Add(moreIcon);
            toggleText = new TextBlock();
            toggleText.Text = "Show top 10";
            toggleText.FontSize = 12;
            toggleText.FontWeight = FontWeights.SemiBold;
            toggleText.Foreground = Theme.Text;
            toggleText.VerticalAlignment = VerticalAlignment.Center;
            toggleContent.Children.Add(toggleText);
            toggle.Child = toggleContent;
            Grid.SetColumn(toggle, 1);
            headerGrid.Children.Add(toggle);
            Interactive.Attach(toggle, Toggle, 1.04, true);

            // column titles
            colHeader = new Grid();
            colHeader.Margin = new Thickness(0, 10, 0, 4);
            colHeader.ColumnDefinitions.Add(new ColumnDefinition());
            colHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(90) });
            colHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) });
            colHeader.Children.Add(ColTitle("Name", HorizontalAlignment.Left, 0));
            colHeader.Children.Add(ColTitle("CPU", HorizontalAlignment.Right, 1));
            colHeader.Children.Add(ColTitle("RAM", HorizontalAlignment.Right, 2));
            Grid.SetRow(colHeader, 1);

            // rows
            StackPanel rowsPanel = new StackPanel();
            for (int i = 0; i < 10; i++)
            {
                ProcRow row = new ProcRow();
                if (i >= 5) row.Visibility = Visibility.Collapsed;
                rows.Add(row);
                rowsPanel.Children.Add(row);
            }
            scroll = new ScrollViewer();
            scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
            scroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            scroll.Content = rowsPanel;
            Grid.SetRow(scroll, 2);
            scroll.ScrollChanged += delegate { UpdateScrollGap(); };

            root.Children.Add(headerGrid);
            root.Children.Add(colHeader);
            root.Children.Add(scroll);
            Child = root;
        }

        // While the vertical scrollbar is visible, CPU and RAM (titles and values) move a bit to the
        // left so the numbers do not touch the scrollbar. With only 5 rows nothing changes.
        private void UpdateScrollGap()
        {
            bool scrollbarVisible = scroll.ComputedVerticalScrollBarVisibility == Visibility.Visible;
            if (scrollbarVisible == scrollbarShown) return;
            scrollbarShown = scrollbarVisible;
            double gap = scrollbarVisible ? 16 : 0;
            foreach (ProcRow row in rows) row.SetRightGap(gap);
            // the header sits outside the ScrollViewer, so it also has to skip the scrollbar width
            double headerRight = scrollbarVisible ? SystemParameters.VerticalScrollBarWidth + gap : 0;
            colHeader.Margin = new Thickness(0, 10, headerRight, 4);
        }

        private static TextBlock ColTitle(string text, HorizontalAlignment align, int column)
        {
            TextBlock titleText = new TextBlock();
            titleText.Text = text;
            titleText.FontSize = 12;
            titleText.Foreground = Theme.SubText;
            titleText.HorizontalAlignment = align;
            Grid.SetColumn(titleText, column);
            return titleText;
        }

        private void Toggle()
        {
            expanded = !expanded;
            toggleText.Text = expanded ? "Show top 5" : "Show top 10";
            scroll.VerticalScrollBarVisibility = expanded ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled;

            for (int i = 5; i < rows.Count; i++)
            {
                if (expanded && i < dataCount)
                {
                    rows[i].Visibility = Visibility.Visible;
                    rows[i].Opacity = 0;
                    DoubleAnimation animation = new DoubleAnimation(0.0, 1.0, Anim.Ms(260));
                    animation.BeginTime = TimeSpan.FromMilliseconds((i - 5) * 45);
                    rows[i].BeginAnimation(UIElement.OpacityProperty, animation);
                }
                else
                {
                    rows[i].Visibility = Visibility.Collapsed;
                }
            }
            if (!expanded) scroll.ScrollToTop();
            scroll.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(UpdateScrollGap));
        }

        public void SetData(List<ProcInfo> list)
        {
            dataCount = list.Count;
            for (int i = 0; i < rows.Count; i++)
            {
                if (i < list.Count)
                {
                    rows[i].SetData(list[i]);
                    rows[i].Visibility = (i < 5 || expanded) ? Visibility.Visible : Visibility.Collapsed;
                }
                else
                {
                    rows[i].Visibility = Visibility.Collapsed;
                }
            }
        }
    }

    // Small stat box under the chart
    internal sealed class StatBox : Border
    {
        private readonly TextBlock label;
        private readonly TextBlock value;

        public StatBox()
        {
            Background = Theme.Card;
            CornerRadius = new CornerRadius(14);
            Padding = new Thickness(18, 12, 18, 12);
            Height = 107;   // was about 69 (+1 cm)

            StackPanel contentPanel = new StackPanel();
            label = new TextBlock();
            label.FontSize = 12;
            label.Foreground = Theme.SubText;
            value = new TextBlock();
            value.FontSize = 20;
            value.FontWeight = FontWeights.Bold;
            value.Foreground = Theme.Text;
            value.Margin = new Thickness(0, 2, 0, 0);
            contentPanel.VerticalAlignment = VerticalAlignment.Center;
            contentPanel.Children.Add(label);
            contentPanel.Children.Add(value);
            Child = contentPanel;
        }

        public void Set(string labelText, string valueText)
        {
            label.Text = labelText;
            value.Text = valueText;
        }
    }

    // Card used on the specifications page
    internal sealed class SpecCard : Border
    {
        private readonly StackPanel body = new StackPanel();

        public SpecCard(string icon, string title)
        {
            Background = Theme.Card;
            CornerRadius = new CornerRadius(16);
            Padding = new Thickness(22, 18, 22, 20);
            Margin = new Thickness(8);

            StackPanel root = new StackPanel();
            StackPanel headerPanel = new StackPanel();
            headerPanel.Orientation = Orientation.Horizontal;
            IconView iconView = new IconView(icon, 22, Theme.Accent);
            iconView.Margin = new Thickness(0, 0, 10, 0);
            headerPanel.Children.Add(iconView);
            TextBlock titleText = new TextBlock();
            titleText.Text = title;
            titleText.FontSize = 15;
            titleText.FontWeight = FontWeights.SemiBold;
            titleText.Foreground = Theme.Text;
            titleText.VerticalAlignment = VerticalAlignment.Center;
            headerPanel.Children.Add(titleText);

            TextBlock loading = new TextBlock();
            loading.Text = "Loading...";
            loading.FontSize = 13;
            loading.Foreground = Theme.SubText;
            loading.Margin = new Thickness(0, 12, 0, 0);
            body.Children.Add(loading);

            root.Children.Add(headerPanel);
            root.Children.Add(body);
            Child = root;
        }

        public void SetItems(List<SpecItem> items)
        {
            body.Children.Clear();
            bool first = true;
            foreach (SpecItem item in items)
            {
                if (!first)
                {
                    Border line = new Border();
                    line.Height = 1;
                    line.Background = Theme.Divider;
                    line.Margin = new Thickness(0, 14, 0, 2);
                    body.Children.Add(line);
                }
                first = false;

                TextBlock headlineText = new TextBlock();
                headlineText.Text = item.Headline;
                headlineText.FontSize = 17;
                headlineText.FontWeight = FontWeights.SemiBold;
                headlineText.Foreground = Theme.Text;
                headlineText.TextWrapping = TextWrapping.Wrap;
                headlineText.Margin = new Thickness(0, 12, 0, 8);
                body.Children.Add(headlineText);

                foreach (KeyValuePair<string, string> pair in item.Rows)
                {
                    Grid row = new Grid();
                    row.Margin = new Thickness(0, 3, 0, 3);
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) });
                    row.ColumnDefinitions.Add(new ColumnDefinition());

                    TextBlock labelText = new TextBlock();
                    labelText.Text = pair.Key + ":";
                    labelText.FontSize = 13;
                    labelText.Foreground = Theme.SubText;

                    TextBlock valueText = new TextBlock();
                    valueText.Text = pair.Value;
                    valueText.FontSize = 13;
                    valueText.Foreground = Theme.Text;
                    valueText.TextWrapping = TextWrapping.Wrap;
                    Grid.SetColumn(valueText, 1);

                    row.Children.Add(labelText);
                    row.Children.Add(valueText);
                    body.Children.Add(row);
                }
            }

            body.Opacity = 0;
            DoubleAnimation animation = new DoubleAnimation(0.0, 1.0, Anim.Ms(350));
            body.BeginAnimation(UIElement.OpacityProperty, animation);
        }
    }
}
