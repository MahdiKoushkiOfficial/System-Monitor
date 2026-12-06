// =====================================================================
//  MainWindow.cs - the main window: header, tabs, theme button,
//  page navigation and the sampler start-up
// =====================================================================
using System;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace SystemMonitor
{
    internal sealed class MainWindow : Window
    {
        private readonly History history = new History();
        private readonly DashboardPage dashboard;
        private readonly DetailPage detail;
        private readonly SpecsPage specs;
        private readonly TabButton usageTab;
        private readonly TabButton specsTab;
        private readonly IconView themeIcon;
        private readonly RotateTransform themeRotate = new RotateTransform(0);
        private readonly Grid host = new Grid();
        private SystemSampler sampler;
        private UIElement current;
        private Snapshot last;

        public MainWindow()
        {
            Title = "System Monitor";
            Width = 1000;
            Height = 837;      // was 780 (+1.5 cm)
            MinWidth = 900;
            MinHeight = 777;   // was 720
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            FontFamily = new FontFamily("Segoe UI");
            Background = Theme.Bg;
            try
            {
                Icon = BitmapFrame.Create(new Uri("pack://application:,,,/Assets/app.ico", UriKind.Absolute));
            }
            catch (Exception)
            {
            }

            Grid root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            // ---------- header ----------
            Grid header = new Grid();
            header.Height = 64;
            header.ColumnDefinitions.Add(new ColumnDefinition());
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition());

            TextBlock appTitle = new TextBlock();
            appTitle.Text = "SYSTEM MONITOR";
            appTitle.FontSize = 18;
            appTitle.FontWeight = FontWeights.Bold;
            appTitle.Foreground = Theme.Text;
            appTitle.VerticalAlignment = VerticalAlignment.Center;

            StackPanel titleBox = new StackPanel();
            titleBox.Orientation = Orientation.Horizontal;
            titleBox.VerticalAlignment = VerticalAlignment.Center;
            titleBox.Margin = new Thickness(26, 0, 0, 0);
            IconView appLogo = new IconView("app", 34, Theme.Text);
            appLogo.Margin = new Thickness(0, 0, 12, 0);
            appLogo.VerticalAlignment = VerticalAlignment.Center;
            titleBox.Children.Add(appLogo);
            titleBox.Children.Add(appTitle);
            header.Children.Add(titleBox);

            usageTab = new TabButton("usage", "System Usage", delegate { Navigate(dashboard, -1); });
            specsTab = new TabButton("specs", "System Specifications", delegate { Navigate(specs, 1); });
            StackPanel tabs = new StackPanel();
            tabs.Orientation = Orientation.Horizontal;
            tabs.VerticalAlignment = VerticalAlignment.Center;
            tabs.Children.Add(usageTab);
            tabs.Children.Add(specsTab);
            Grid.SetColumn(tabs, 1);
            header.Children.Add(tabs);

            Border themeToggle = new Border();
            themeToggle.Width = 42;
            themeToggle.Height = 42;
            themeToggle.CornerRadius = new CornerRadius(21);
            themeToggle.HorizontalAlignment = HorizontalAlignment.Right;
            themeToggle.VerticalAlignment = VerticalAlignment.Center;
            themeToggle.Margin = new Thickness(0, 0, 24, 0);
            themeIcon = new IconView(Theme.IsDark ? "sun" : "moon", 22, Theme.Text);
            themeIcon.HorizontalAlignment = HorizontalAlignment.Center;
            themeIcon.VerticalAlignment = VerticalAlignment.Center;
            themeIcon.RenderTransform = themeRotate;
            themeIcon.RenderTransformOrigin = new Point(0.5, 0.5);
            themeToggle.Child = themeIcon;
            Interactive.Attach(themeToggle, ToggleTheme, 1.08);
            Grid.SetColumn(themeToggle, 2);
            header.Children.Add(themeToggle);

            Border headerBar = new Border();
            headerBar.BorderBrush = Theme.Divider;
            headerBar.BorderThickness = new Thickness(0, 0, 0, 1);
            headerBar.Child = header;
            root.Children.Add(headerBar);

            // ---------- pages ----------
            dashboard = new DashboardPage();
            detail = new DetailPage(history);
            specs = new SpecsPage();
            AddPage(dashboard, true);
            AddPage(detail, false);
            AddPage(specs, false);
            Grid.SetRow(host, 1);
            root.Children.Add(host);

            current = dashboard;
            usageTab.SetActive(true);

            dashboard.CardClicked += OpenDetail;
            detail.BackClicked += delegate { Navigate(dashboard, -1); };

            Content = root;

            Loaded += OnLoaded;
            Closed += delegate
            {
                if (sampler != null) sampler.Stop();
            };
        }

        private void AddPage(UIElement page, bool visible)
        {
            page.RenderTransform = new TranslateTransform();
            page.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
            host.Children.Add(page);
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            dashboard.PlayIntro();

            sampler = new SystemSampler(Dispatcher);
            sampler.Updated += OnUpdated;
            sampler.Start();

            // read hardware specs in the background (WMI can be slow)
            ThreadPool.QueueUserWorkItem(delegate(object state)
            {
                SpecsData data = SpecsLoader.Load();
                Dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(delegate { specs.SetData(data); }));
            });
        }

        private void OnUpdated(Snapshot snapshot)
        {
            last = snapshot;
            history.Add(snapshot);
            dashboard.Update(snapshot);
            if (current == detail) detail.Update(snapshot, true);
        }

        private void OpenDetail(Metric metric)
        {
            detail.Show(metric, last);
            Navigate(detail, 1);
        }

        private void ToggleTheme()
        {
            Theme.SetDark(!Theme.IsDark, true);
            themeIcon.SetIcon(Theme.IsDark ? "sun" : "moon");
            DoubleAnimation rotation = new DoubleAnimation(-90.0, 0.0, Anim.Ms(420));
            rotation.EasingFunction = Anim.Ease();
            themeRotate.BeginAnimation(RotateTransform.AngleProperty, rotation);
        }

        // direction: +1 = new page slides in from the right, -1 = from the left
        private void Navigate(UIElement next, int direction)
        {
            if (next == current) return;
            UIElement previous = current;
            current = next;
            usageTab.SetActive(next != specs);
            specsTab.SetActive(next == specs);

            if (previous != null)
            {
                previous.IsHitTestVisible = false;
                DoubleAnimation fadeOut = new DoubleAnimation(0.0, Anim.Ms(150));
                fadeOut.Completed += delegate
                {
                    if (current != previous) previous.Visibility = Visibility.Collapsed;
                };
                previous.BeginAnimation(UIElement.OpacityProperty, fadeOut);
            }

            next.Visibility = Visibility.Visible;
            next.IsHitTestVisible = true;

            next.BeginAnimation(UIElement.OpacityProperty, null);
            next.Opacity = 0;
            DoubleAnimation fadeIn = new DoubleAnimation(0.0, 1.0, Anim.Ms(280));
            fadeIn.BeginTime = TimeSpan.FromMilliseconds(80);
            next.BeginAnimation(UIElement.OpacityProperty, fadeIn);

            TranslateTransform translateTransform = next.RenderTransform as TranslateTransform;
            if (translateTransform != null)
            {
                translateTransform.BeginAnimation(TranslateTransform.XProperty, null);
                translateTransform.X = direction * 48;
                DoubleAnimation slide = new DoubleAnimation(direction * 48.0, 0.0, Anim.Ms(340));
                slide.EasingFunction = Anim.Ease();
                slide.BeginTime = TimeSpan.FromMilliseconds(80);
                translateTransform.BeginAnimation(TranslateTransform.XProperty, slide);
            }
        }
    }
}
