// =====================================================================
//  Pages.cs - the three pages: dashboard, detail (chart) and
//  system specifications
// =====================================================================
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace SystemMonitor
{
    internal enum Metric
    {
        Cpu,
        Ram,
        Disk,
        Network
    }

    internal sealed class DashboardPage : Grid
    {
        public event Action<Metric> CardClicked;

        private readonly ResourceCard cpu;
        private readonly ResourceCard ram;
        private readonly ResourceCard disk;
        private readonly NetworkCard net;
        private readonly ProcessBox processBox;
        private readonly List<UIElement> intro = new List<UIElement>();

        public DashboardPage()
        {
            Margin = new Thickness(24, 20, 24, 24);
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star), MinHeight = 235 });

            Grid cards = new Grid();
            cards.ColumnDefinitions.Add(new ColumnDefinition());
            cards.ColumnDefinitions.Add(new ColumnDefinition());
            cards.ColumnDefinitions.Add(new ColumnDefinition());

            cpu = new ResourceCard("cpu", "CPU", delegate { Raise(Metric.Cpu); });
            ram = new ResourceCard("ram", "RAM", delegate { Raise(Metric.Ram); });
            disk = new ResourceCard("disk", "DISK", delegate { Raise(Metric.Disk); });
            cpu.Margin = new Thickness(0, 0, 8, 0);
            ram.Margin = new Thickness(8, 0, 8, 0);
            disk.Margin = new Thickness(8, 0, 0, 0);
            Grid.SetColumn(ram, 1);
            Grid.SetColumn(disk, 2);
            cards.Children.Add(cpu);
            cards.Children.Add(ram);
            cards.Children.Add(disk);

            net = new NetworkCard(delegate { Raise(Metric.Network); });
            net.Margin = new Thickness(0, 16, 0, 0);
            Grid.SetRow(net, 1);

            processBox = new ProcessBox();
            processBox.Margin = new Thickness(0, 16, 0, 0);
            Grid.SetRow(processBox, 2);

            Children.Add(cards);
            Children.Add(net);
            Children.Add(processBox);

            cpu.Set(0, Environment.ProcessorCount.ToString(Fmt.Inv) + " logical processors");

            intro.Add(cpu);
            intro.Add(ram);
            intro.Add(disk);
            intro.Add(net);
            intro.Add(processBox);
        }

        private void Raise(Metric metric)
        {
            Action<Metric> handler = CardClicked;
            if (handler != null) handler(metric);
        }

        public void PlayIntro()
        {
            int i = 0;
            foreach (UIElement element in intro)
            {
                element.Opacity = 0;
                DoubleAnimation animation = new DoubleAnimation(0.0, 1.0, Anim.Ms(450));
                animation.BeginTime = TimeSpan.FromMilliseconds(90 * i);
                element.BeginAnimation(UIElement.OpacityProperty, animation);
                i++;
            }
        }

        public void Update(Snapshot snapshot)
        {
            cpu.Set(snapshot.Cpu, null);
            ram.Set(snapshot.RamPercent, Fmt.Gb(snapshot.RamUsed) + " / " + Fmt.Gb(snapshot.RamTotal) + " GB");
            disk.Set(snapshot.DiskActive, "Active time | " + Fmt.Gb(snapshot.DiskUsed) + " / " + Fmt.Gb(snapshot.DiskTotal) + " GB used");
            net.Set(snapshot.NetDown, snapshot.NetUp);
            if (snapshot.Processes != null) processBox.SetData(snapshot.Processes);
        }
    }

    internal sealed class DetailPage : Grid
    {
        public event Action BackClicked;

        private readonly History history;
        private readonly IconView titleIcon;
        private readonly TextBlock title;
        private readonly AnimatedNumber valueDisplay;
        private readonly LineChart chart;
        private readonly StackPanel legend;
        private readonly StatBox primaryStat;
        private readonly StatBox secondaryStat;
        private readonly StatBox tertiaryStat;
        private Metric metric;

        public DetailPage(History history)
        {
            this.history = history;
            Margin = new Thickness(24, 20, 24, 24);
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // top bar
            Grid topBar = new Grid();
            topBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            topBar.ColumnDefinitions.Add(new ColumnDefinition());
            topBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Border backButton = new Border();
            backButton.CornerRadius = new CornerRadius(10);
            backButton.Padding = new Thickness(14, 8, 16, 8);
            backButton.VerticalAlignment = VerticalAlignment.Center;
            StackPanel backContent = new StackPanel();
            backContent.Orientation = Orientation.Horizontal;
            IconView backIcon = new IconView("back", 16, Theme.Text);
            backIcon.Margin = new Thickness(0, 0, 8, 0);
            backIcon.VerticalAlignment = VerticalAlignment.Center;
            backContent.Children.Add(backIcon);
            TextBlock backText = new TextBlock();
            backText.Text = "Back";
            backText.FontSize = 14;
            backText.FontWeight = FontWeights.SemiBold;
            backText.Foreground = Theme.Text;
            backContent.Children.Add(backText);
            backButton.Child = backContent;
            Interactive.Attach(backButton, delegate
            {
                Action handler = BackClicked;
                if (handler != null) handler();
            }, 1.04);
            topBar.Children.Add(backButton);

            StackPanel titleRow = new StackPanel();
            titleRow.Orientation = Orientation.Horizontal;
            titleRow.Margin = new Thickness(20, 0, 0, 0);
            titleRow.VerticalAlignment = VerticalAlignment.Center;
            titleIcon = new IconView("cpu", 26, Theme.Accent);
            titleIcon.Margin = new Thickness(0, 0, 10, 0);
            titleRow.Children.Add(titleIcon);
            title = new TextBlock();
            title.FontSize = 22;
            title.FontWeight = FontWeights.Bold;
            title.Foreground = Theme.Text;
            title.VerticalAlignment = VerticalAlignment.Center;
            titleRow.Children.Add(title);
            Grid.SetColumn(titleRow, 1);
            topBar.Children.Add(titleRow);

            valueDisplay = new AnimatedNumber(Fmt.Percent);
            valueDisplay.FontSize = 28;
            valueDisplay.FontWeight = FontWeights.Bold;
            valueDisplay.Foreground = Theme.Text;
            valueDisplay.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(valueDisplay, 2);
            topBar.Children.Add(valueDisplay);

            // chart card
            Border chartCard = new Border();
            chartCard.Background = Theme.Card;
            chartCard.CornerRadius = new CornerRadius(16);
            chartCard.Margin = new Thickness(0, 16, 0, 16);
            chartCard.Padding = new Thickness(14);
            Grid.SetRow(chartCard, 1);

            Grid chartLayout = new Grid();
            chartLayout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            chartLayout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            legend = new StackPanel();
            legend.Orientation = Orientation.Horizontal;
            legend.HorizontalAlignment = HorizontalAlignment.Right;
            legend.Margin = new Thickness(0, 0, 8, 6);
            legend.Visibility = Visibility.Collapsed;
            chartLayout.Children.Add(legend);

            chart = new LineChart();
            Grid.SetRow(chart, 1);
            chartLayout.Children.Add(chart);
            chartCard.Child = chartLayout;

            // stats
            Grid statsGrid = new Grid();
            statsGrid.ColumnDefinitions.Add(new ColumnDefinition());
            statsGrid.ColumnDefinitions.Add(new ColumnDefinition());
            statsGrid.ColumnDefinitions.Add(new ColumnDefinition());
            primaryStat = new StatBox();
            secondaryStat = new StatBox();
            tertiaryStat = new StatBox();
            primaryStat.Margin = new Thickness(0, 0, 8, 0);
            secondaryStat.Margin = new Thickness(8, 0, 8, 0);
            tertiaryStat.Margin = new Thickness(8, 0, 0, 0);
            Grid.SetColumn(secondaryStat, 1);
            Grid.SetColumn(tertiaryStat, 2);
            statsGrid.Children.Add(primaryStat);
            statsGrid.Children.Add(secondaryStat);
            statsGrid.Children.Add(tertiaryStat);
            Grid.SetRow(statsGrid, 2);

            Children.Add(topBar);
            Children.Add(chartCard);
            Children.Add(statsGrid);
        }

        private static UIElement LegendItem(string text, Brush color)
        {
            StackPanel itemPanel = new StackPanel();
            itemPanel.Orientation = Orientation.Horizontal;
            itemPanel.Margin = new Thickness(12, 0, 0, 0);
            Border dot = new Border();
            dot.Width = 10;
            dot.Height = 10;
            dot.CornerRadius = new CornerRadius(5);
            dot.Background = color;
            dot.VerticalAlignment = VerticalAlignment.Center;
            dot.Margin = new Thickness(0, 0, 6, 0);
            itemPanel.Children.Add(dot);
            TextBlock labelText = new TextBlock();
            labelText.Text = text;
            labelText.FontSize = 12;
            labelText.Foreground = Theme.SubText;
            itemPanel.Children.Add(labelText);
            return itemPanel;
        }

        private void SetLegend(string[] names, Brush[] colors)
        {
            legend.Children.Clear();
            if (names == null)
            {
                legend.Visibility = Visibility.Collapsed;
                return;
            }
            for (int i = 0; i < names.Length; i++) legend.Children.Add(LegendItem(names[i], colors[i]));
            legend.Visibility = Visibility.Visible;
        }

        public void Show(Metric selectedMetric, Snapshot last)
        {
            metric = selectedMetric;
            SetLegend(null, null);

            switch (selectedMetric)
            {
                case Metric.Cpu:
                    titleIcon.SetIcon("cpu");
                    title.Text = "CPU";
                    valueDisplay.Format = Fmt.Percent;
                    chart.Configure(new List<double>[] { history.Cpu }, new Brush[] { Theme.Accent }, 100, 5, Fmt.Percent);
                    break;
                case Metric.Ram:
                    titleIcon.SetIcon("ram");
                    title.Text = "RAM";
                    valueDisplay.Format = Fmt.Percent;
                    chart.Configure(new List<double>[] { history.Ram }, new Brush[] { Theme.Accent }, 100, 5, Fmt.Percent);
                    break;
                case Metric.Disk:
                    titleIcon.SetIcon("disk");
                    title.Text = "DISK";
                    valueDisplay.Format = Fmt.Percent;
                    SetLegend(new string[] { "Active time (left axis)", "Read speed (right axis)", "Write speed (right axis)" },
                              new Brush[] { Theme.Accent, Theme.Accent2, Theme.Accent3 });
                    chart.Configure(new List<double>[] { history.DiskActive, history.DiskRead, history.DiskWrite },
                        new Brush[] { Theme.Accent, Theme.Accent2, Theme.Accent3 }, 100, 5, Fmt.Percent, 1, Fmt.Speed);
                    break;
                default:
                    titleIcon.SetIcon("network");
                    title.Text = "NETWORK";
                    SetLegend(new string[] { "Download", "Upload" }, new Brush[] { Theme.Accent, Theme.Accent2 });
                    valueDisplay.Format = delegate(double speed) { return "\u2193 " + Fmt.Speed(speed); };
                    chart.Configure(new List<double>[] { history.Down, history.Up }, new Brush[] { Theme.Accent, Theme.Accent2 },
                        double.NaN, 4, Fmt.Speed);
                    break;
            }

            if (last != null) Update(last, false);
            else valueDisplay.SetNow(0);
        }

        public void Update(Snapshot snapshot, bool animate)
        {
            switch (metric)
            {
                case Metric.Cpu:
                    SetBig(snapshot.Cpu, animate);
                    primaryStat.Set("Current", Fmt.Percent(snapshot.Cpu));
                    secondaryStat.Set("Average (60s)", Fmt.Percent(history.Cpu.Count > 0 ? history.Cpu.Average() : 0));
                    tertiaryStat.Set("Peak (60s)", Fmt.Percent(history.Cpu.Count > 0 ? history.Cpu.Max() : 0));
                    break;
                case Metric.Ram:
                    SetBig(snapshot.RamPercent, animate);
                    primaryStat.Set("Used", Fmt.Gb(snapshot.RamUsed) + " GB");
                    secondaryStat.Set("Available", Fmt.Gb(snapshot.RamTotal - snapshot.RamUsed) + " GB");
                    tertiaryStat.Set("Total", Fmt.Gb(snapshot.RamTotal) + " GB");
                    break;
                case Metric.Disk:
                    SetBig(snapshot.DiskActive, animate);
                    primaryStat.Set("Active time", Fmt.Percent(snapshot.DiskActive));
                    secondaryStat.Set("Read speed", Fmt.Speed(snapshot.DiskRead));
                    tertiaryStat.Set("Write speed", Fmt.Speed(snapshot.DiskWrite));
                    break;
                default:
                    SetBig(snapshot.NetDown, animate);
                    primaryStat.Set("Download", Fmt.Speed(snapshot.NetDown));
                    secondaryStat.Set("Upload", Fmt.Speed(snapshot.NetUp));
                    tertiaryStat.Set("Peak download (60s)", Fmt.Speed(history.Down.Count > 0 ? history.Down.Max() : 0));
                    break;
            }

            if (animate) chart.Advance();
            else chart.Settle();
        }

        private void SetBig(double value, bool animate)
        {
            if (animate) valueDisplay.AnimateTo(value);
            else valueDisplay.SetNow(value);
        }
    }

    internal sealed class SpecsPage : Grid
    {
        private readonly SpecCard cpu;
        private readonly SpecCard mem;
        private readonly SpecCard gpu;
        private readonly SpecCard storage;
        private readonly SpecCard net;

        public SpecsPage()
        {
            ScrollViewer scrollViewer = new ScrollViewer();
            scrollViewer.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;

            Grid layoutGrid = new Grid();
            layoutGrid.Margin = new Thickness(16, 12, 16, 16);
            layoutGrid.ColumnDefinitions.Add(new ColumnDefinition());
            layoutGrid.ColumnDefinitions.Add(new ColumnDefinition());
            layoutGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            layoutGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            layoutGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            cpu = new SpecCard("cpu", "CPU");
            mem = new SpecCard("ram", "MEMORY");
            gpu = new SpecCard("gpu", "GPU");
            storage = new SpecCard("disk", "STORAGE");
            net = new SpecCard("network", "NETWORK");

            Grid.SetColumn(mem, 1);
            Grid.SetRow(gpu, 1);
            Grid.SetRow(storage, 1);
            Grid.SetColumn(storage, 1);
            Grid.SetRow(net, 2);
            Grid.SetColumnSpan(net, 2);

            layoutGrid.Children.Add(cpu);
            layoutGrid.Children.Add(mem);
            layoutGrid.Children.Add(gpu);
            layoutGrid.Children.Add(storage);
            layoutGrid.Children.Add(net);

            scrollViewer.Content = layoutGrid;
            Children.Add(scrollViewer);
        }

        public void SetData(SpecsData data)
        {
            cpu.SetItems(data.Cpu);
            mem.SetItems(data.Memory);
            gpu.SetItems(data.Gpu);
            storage.SetItems(data.Storage);
            net.SetItems(data.Network);
        }
    }
}
