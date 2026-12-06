// =====================================================================
//  Helpers.cs - formatting, theme (light / dark), animation helpers,
//  button behavior and icon loading
// =====================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace SystemMonitor
{
    // =================================================================
    //  FORMATTING HELPERS
    // =================================================================
    internal static class Fmt
    {
        public static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static string Percent(double value)
        {
            return Math.Round(value).ToString("0", Inv) + "%";
        }

        public static string Bytes(double byteCount)
        {
            const double KB = 1024.0;
            const double MB = KB * 1024.0;
            const double GB = MB * 1024.0;
            const double TB = GB * 1024.0;
            if (byteCount >= TB) return (byteCount / TB).ToString("0.##", Inv) + " TB";
            if (byteCount >= GB) return (byteCount / GB).ToString("0.#", Inv) + " GB";
            if (byteCount >= MB) return (byteCount / MB).ToString("0", Inv) + " MB";
            if (byteCount >= KB) return (byteCount / KB).ToString("0", Inv) + " KB";
            return ((long)byteCount).ToString(Inv) + " B";
        }

        // Number of GB without the unit (e.g. "9.8")
        public static string Gb(double bytes)
        {
            double gigabytes = bytes / 1073741824.0;
            return gigabytes >= 100 ? gigabytes.ToString("0", Inv) : gigabytes.ToString("0.0", Inv);
        }

        public static string Speed(double bytesPerSec)
        {
            const double KB = 1024.0;
            const double MB = KB * 1024.0;
            const double GB = MB * 1024.0;
            if (bytesPerSec >= GB) return (bytesPerSec / GB).ToString("0.00", Inv) + " GB/s";
            if (bytesPerSec >= MB) return (bytesPerSec / MB).ToString("0.0", Inv) + " MB/s";
            if (bytesPerSec >= KB) return (bytesPerSec / KB).ToString("0.0", Inv) + " KB/s";
            return bytesPerSec.ToString("0", Inv) + " B/s";
        }

        public static string LinkSpeed(long bitsPerSec)
        {
            if (bitsPerSec <= 0) return "-";
            double bits = bitsPerSec;
            if (bits >= 1e9) return (bits / 1e9).ToString("0.#", Inv) + " Gbps";
            if (bits >= 1e6) return (bits / 1e6).ToString("0.#", Inv) + " Mbps";
            return (bits / 1e3).ToString("0", Inv) + " Kbps";
        }
    }

    // =================================================================
    //  THEME (light / dark)
    // =================================================================
    internal sealed class Palette
    {
        public Color Bg, Card, Hover, Text, Sub, Accent, Accent2, Accent3, Track, Divider;
    }

    internal static class Theme
    {
        private static Color C(string hex)
        {
            return (Color)ColorConverter.ConvertFromString(hex);
        }

        private static Palette Make(string bg, string card, string hover, string text, string sub,
                                    string accent, string accent2, string accent3, string track, string divider)
        {
            Palette palette = new Palette();
            palette.Bg = C(bg);
            palette.Card = C(card);
            palette.Hover = C(hover);
            palette.Text = C(text);
            palette.Sub = C(sub);
            palette.Accent = C(accent);
            palette.Accent2 = C(accent2);
            palette.Accent3 = C(accent3);
            palette.Track = C(track);
            palette.Divider = C(divider);
            return palette;
        }

        // ---- COLORS: change them here ----
        private static readonly Palette Light = Make(
            "#DBDBDB",  // background
            "#E5E5E5",  // buttons / cards
            "#D6E4FF",  // hover
            "#000000",  // text
            "#555555",  // secondary text
            "#2F6FED",  // accent (bars, chart line)
            "#E8890C",  // second accent (upload / read line)
            "#1E9E63",  // third accent (write line)
            "#C4C4C4",  // bar track
            "#C9C9C9"); // divider lines

        private static readonly Palette Dark = Make(
            "#2B2B2B",
            "#404040",
            "#3B4F73",
            "#FFFFFF",
            "#B8B8B8",
            "#5B9BFF",
            "#FFB347",
            "#4FD18B",
            "#5A5A5A",
            "#505050");

        // Start theme: false = light, true = dark
        public static bool IsDark = false;

        public static readonly SolidColorBrush Bg;
        public static readonly SolidColorBrush Card;
        public static readonly SolidColorBrush Text;
        public static readonly SolidColorBrush SubText;
        public static readonly SolidColorBrush Accent;
        public static readonly SolidColorBrush Accent2;
        public static readonly SolidColorBrush Accent3;
        public static readonly SolidColorBrush Track;
        public static readonly SolidColorBrush Divider;

        public static event Action Changed;

        static Theme()
        {
            Palette palette = IsDark ? Dark : Light;
            Bg = new SolidColorBrush(palette.Bg);
            Card = new SolidColorBrush(palette.Card);
            Text = new SolidColorBrush(palette.Text);
            SubText = new SolidColorBrush(palette.Sub);
            Accent = new SolidColorBrush(palette.Accent);
            Accent2 = new SolidColorBrush(palette.Accent2);
            Accent3 = new SolidColorBrush(palette.Accent3);
            Track = new SolidColorBrush(palette.Track);
            Divider = new SolidColorBrush(palette.Divider);
        }

        public static Palette Current
        {
            get { return IsDark ? Dark : Light; }
        }

        public static void SetDark(bool dark, bool animate)
        {
            IsDark = dark;
            Palette palette = Current;
            Apply(Bg, palette.Bg, animate);
            Apply(Card, palette.Card, animate);
            Apply(Text, palette.Text, animate);
            Apply(SubText, palette.Sub, animate);
            Apply(Accent, palette.Accent, animate);
            Apply(Accent2, palette.Accent2, animate);
            Apply(Accent3, palette.Accent3, animate);
            Apply(Track, palette.Track, animate);
            Apply(Divider, palette.Divider, animate);
            Action handler = Changed;
            if (handler != null) handler();
        }

        private static void Apply(SolidColorBrush brush, Color color, bool animate)
        {
            if (animate)
            {
                Anim.ColorTo(brush, SolidColorBrush.ColorProperty, color, 320);
            }
            else
            {
                brush.BeginAnimation(SolidColorBrush.ColorProperty, null);
                brush.Color = color;
            }
        }
    }

    // =================================================================
    //  ANIMATION HELPERS
    // =================================================================
    internal static class Anim
    {
        public static Duration Ms(int ms)
        {
            return new Duration(TimeSpan.FromMilliseconds(ms));
        }

        public static IEasingFunction Ease()
        {
            return new CubicEase { EasingMode = EasingMode.EaseOut };
        }

        public static void To(IAnimatable target, DependencyProperty prop, double to, int ms)
        {
            DoubleAnimation animation = new DoubleAnimation(to, Ms(ms));
            animation.EasingFunction = Ease();
            target.BeginAnimation(prop, animation);
        }

        public static void ColorTo(IAnimatable target, DependencyProperty prop, Color to, int ms)
        {
            ColorAnimation animation = new ColorAnimation(to, Ms(ms));
            animation.EasingFunction = Ease();
            target.BeginAnimation(prop, animation);
        }
    }

    // Makes a Border behave like a button: hover color, small zoom, click.
    internal static class Interactive
    {
        public static void Attach(Border border, Action click, double hoverScale)
        {
            Attach(border, click, hoverScale, false);
        }

        // idleIsPageColor = true: the idle color is the page background color (darker than a card),
        // so the button stands out from the card it sits on
        public static void Attach(Border border, Action click, double hoverScale, bool idleIsPageColor)
        {
            Func<Color> idle = delegate { return idleIsPageColor ? Theme.Current.Bg : Theme.Current.Card; };
            SolidColorBrush brush = new SolidColorBrush(idle());
            ScaleTransform scale = new ScaleTransform(1, 1);
            border.Background = brush;
            border.RenderTransform = scale;
            border.RenderTransformOrigin = new Point(0.5, 0.5);
            border.Cursor = Cursors.Hand;
            bool hover = false;

            border.MouseEnter += delegate
            {
                hover = true;
                Anim.ColorTo(brush, SolidColorBrush.ColorProperty, Theme.Current.Hover, 180);
                Anim.To(scale, ScaleTransform.ScaleXProperty, hoverScale, 180);
                Anim.To(scale, ScaleTransform.ScaleYProperty, hoverScale, 180);
            };

            border.MouseLeave += delegate
            {
                hover = false;
                Anim.ColorTo(brush, SolidColorBrush.ColorProperty, idle(), 180);
                Anim.To(scale, ScaleTransform.ScaleXProperty, 1.0, 180);
                Anim.To(scale, ScaleTransform.ScaleYProperty, 1.0, 180);
            };

            border.MouseLeftButtonDown += delegate
            {
                Anim.To(scale, ScaleTransform.ScaleXProperty, hoverScale - 0.03, 90);
                Anim.To(scale, ScaleTransform.ScaleYProperty, hoverScale - 0.03, 90);
            };

            border.MouseLeftButtonUp += delegate
            {
                if (!hover) return;
                Anim.To(scale, ScaleTransform.ScaleXProperty, hoverScale, 90);
                Anim.To(scale, ScaleTransform.ScaleYProperty, hoverScale, 90);
                if (click != null) click();
            };

            // When the element disappears (page change) reset its look
            border.IsVisibleChanged += delegate
            {
                if (border.IsVisible) return;
                hover = false;
                brush.BeginAnimation(SolidColorBrush.ColorProperty, null);
                brush.Color = idle();
                scale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
                scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                scale.ScaleX = 1;
                scale.ScaleY = 1;
            };

            Theme.Changed += delegate
            {
                Anim.ColorTo(brush, SolidColorBrush.ColorProperty,
                    hover ? Theme.Current.Hover : idle(), 320);
            };
        }
    }

    // =================================================================
    //  ICONS  (PNG files used as a mask, so they follow the theme color)
    // =================================================================
    internal static class Icons
    {
        private static readonly Dictionary<string, BitmapImage> cache = new Dictionary<string, BitmapImage>();
        private static bool errorShown;

        public static ImageSource Get(string name)
        {
            BitmapImage image;
            if (cache.TryGetValue(name, out image)) return image;
            try
            {
                image = new BitmapImage();
                image.BeginInit();
                image.UriSource = new Uri("pack://application:,,,/Assets/Icons/" + name + ".png", UriKind.Absolute);
                image.DecodePixelWidth = 96;
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.EndInit();
                image.Freeze();
            }
            catch (Exception ex)
            {
                image = null;
                if (!errorShown)
                {
                    errorShown = true;
                    MessageBox.Show("Icon could not be loaded: " + name + ".png\n\n" + ex.Message,
                        "System Monitor - icon error");
                }
            }
            cache[name] = image;
            return image;
        }
    }
}
