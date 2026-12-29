using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;

namespace ClipQueue
{
    public class ToastWindow : Window
    {
        private readonly Border _card;
        private readonly Border _accentDot;
        private readonly TextBlock _titleText;
        private readonly TextBlock _detailText;
        private readonly DispatcherTimer _hideTimer;

        public ToastWindow()
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = true;
            SizeToContent = SizeToContent.WidthAndHeight;
            IsHitTestVisible = false;

            _accentDot = new Border
            {
                Width = 9,
                Height = 9,
                CornerRadius = new CornerRadius(5),
                Margin = new Thickness(0, 0, 10, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Background = new SolidColorBrush(Color.FromRgb(59, 130, 246))
            };

            _titleText = new TextBlock
            {
                FontFamily = new FontFamily("Segoe UI Semibold"),
                FontSize = 13,
                Foreground = new SolidColorBrush(Color.FromRgb(248, 250, 252)),
                VerticalAlignment = VerticalAlignment.Center
            };

            _detailText = new TextBlock
            {
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 11.5,
                Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184)),
                Margin = new Thickness(0, 2, 0, 0),
                MaxWidth = 340,
                TextTrimming = TextTrimming.CharacterEllipsis
            };

            StackPanel textStack = new StackPanel { Orientation = Orientation.Vertical };
            textStack.Children.Add(_titleText);
            textStack.Children.Add(_detailText);

            StackPanel row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(_accentDot);
            row.Children.Add(textStack);

            _card = new Border
            {
                CornerRadius = new CornerRadius(12),
                Background = new SolidColorBrush(Color.FromArgb(242, 15, 23, 42)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(180, 51, 65, 85)),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(14, 10, 16, 10),
                Margin = new Thickness(12),
                Child = row,
                Effect = new DropShadowEffect
                {
                    Color = Colors.Black,
                    BlurRadius = 18,
                    ShadowDepth = 4,
                    Opacity = 0.45
                }
            };

            Content = _card;

            _hideTimer = new DispatcherTimer();
            _hideTimer.Tick += delegate
            {
                _hideTimer.Stop();
                Hide();
            };

            SourceInitialized += delegate
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                int exStyle = NativeMethods.GetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE);
                exStyle |= NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_TRANSPARENT;
                NativeMethods.SetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE, exStyle);
            };
        }

        public void ShowToast(string title, string detail, Color accentColor, int durationMs)
        {
            _titleText.Text = title ?? string.Empty;
            if (string.IsNullOrEmpty(detail))
            {
                _detailText.Visibility = Visibility.Collapsed;
            }
            else
            {
                _detailText.Text = detail;
                _detailText.Visibility = Visibility.Visible;
            }

            _accentDot.Background = new SolidColorBrush(accentColor);
            _card.BorderBrush = new SolidColorBrush(Color.FromArgb(130, accentColor.R, accentColor.G, accentColor.B));

            _hideTimer.Stop();
            UpdateLayout();

            Rect workArea = SystemParameters.WorkArea;
            Left = workArea.Right - ActualWidth - 16;
            Top = workArea.Bottom - ActualHeight - 16;

            if (!IsVisible) Show();

            // Re-position after first measure if needed
            UpdateLayout();
            Left = workArea.Right - ActualWidth - 16;
            Top = workArea.Bottom - ActualHeight - 16;

            _hideTimer.Interval = TimeSpan.FromMilliseconds(Math.Max(600, durationMs));
            _hideTimer.Start();
        }
    }
}
