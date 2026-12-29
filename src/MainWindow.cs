using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace ClipQueue
{
    public class MainWindow : Window
    {
        private AppSettings _settings;
        private List<ClipItem> _items;
        private bool _canUndo;

        private Border _outerBorder;
        private Border _statusDot;
        private TextBlock _statusLabel;
        private Button _pinBtn;

        private Button _fifoBtn;
        private Button _filoBtn;
        private TextBlock _modeCaption;

        private TextBlock _hotkeyCopyText;
        private TextBlock _hotkeyPasteText;
        private TextBlock _hotkeyToggleText;

        private StackPanel _itemsPanel;
        private StackPanel _emptyState;
        private TextBlock _emptyTitle;
        private TextBlock _emptySubtitle;
        private ScrollViewer _listScroll;

        private TextBlock _countText;
        private Button _undoBtn;
        private Button _clearBtn;

        public event Action<QueueMode> ModeSelected;
        public event Action HideRequested;
        public event Action SettingsRequested;
        public event Action ClearRequested;
        public event Action UndoRequested;
        public event Action PinToggled;
        public event Action<string> AddItemRequested;
        public event Action<int> DeleteItemRequested;
        public event Action<int> PasteItemNowRequested;
        public event Action<int, int> MoveItemRequested;
        public event Action<int, string> EditItemRequested;

        private static readonly Brush SurfaceDark = new SolidColorBrush(Color.FromRgb(15, 23, 42));
        private static readonly Brush SurfaceCard = new SolidColorBrush(Color.FromRgb(30, 41, 59));
        private static readonly Brush SurfaceElevated = new SolidColorBrush(Color.FromRgb(23, 32, 50));
        private static readonly Brush BorderSlate = new SolidColorBrush(Color.FromRgb(51, 65, 85));
        private static readonly Brush TextPrimary = new SolidColorBrush(Color.FromRgb(248, 250, 252));
        private static readonly Brush TextSecondary = new SolidColorBrush(Color.FromRgb(148, 163, 184));
        private static readonly Brush TextDim = new SolidColorBrush(Color.FromRgb(100, 116, 139));
        private static readonly Brush AccentBlue = new SolidColorBrush(Color.FromRgb(37, 99, 235));
        private static readonly Brush AccentBlueSoft = new SolidColorBrush(Color.FromArgb(40, 59, 130, 246));
        private static readonly Brush AccentViolet = new SolidColorBrush(Color.FromRgb(124, 58, 237));
        private static readonly Brush AccentVioletSoft = new SolidColorBrush(Color.FromArgb(42, 139, 92, 246));
        private static readonly Brush ActiveGreen = new SolidColorBrush(Color.FromRgb(34, 197, 94));
        private static readonly Brush DangerSoft = new SolidColorBrush(Color.FromRgb(248, 113, 113));

        public MainWindow(AppSettings settings)
        {
            _settings = settings;
            _items = new List<ClipItem>();

            Title = "Apsara Clip Queue";
            Width = Math.Max(settings.WindowWidth, 392);
            Height = settings.WindowHeight;
            MinWidth = 356;
            MinHeight = 380;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.CanResize;
            ShowInTaskbar = false;
            ShowActivated = false; // Do NOT steal focus from active document when toggled ON
            Topmost = settings.AlwaysOnTop;
            FontFamily = new FontFamily("Segoe UI");

            Rect work = SystemParameters.WorkArea;
            if (settings.WindowLeft >= work.Left - 50 && settings.WindowLeft <= work.Right - 100 &&
                settings.WindowTop >= work.Top - 20 && settings.WindowTop <= work.Bottom - 100)
            {
                Left = settings.WindowLeft;
                Top = settings.WindowTop;
            }
            else
            {
                Left = work.Right - Width - 22;
                Top = work.Bottom - Height - 28;
            }

            BuildUI();

            LocationChanged += delegate { SaveBounds(); };
            SizeChanged += delegate { SaveBounds(); };
        }

        private void SaveBounds()
        {
            if (WindowState == WindowState.Normal && ActualWidth > 200 && ActualHeight > 200)
            {
                _settings.WindowLeft = Left;
                _settings.WindowTop = Top;
                _settings.WindowWidth = ActualWidth;
                _settings.WindowHeight = ActualHeight;
            }
        }

        private void BuildUI()
        {
            _outerBorder = new Border
            {
                Margin = new Thickness(10),
                CornerRadius = new CornerRadius(14),
                Background = SurfaceDark,
                BorderBrush = BorderSlate,
                BorderThickness = new Thickness(1),
                Effect = new DropShadowEffect
                {
                    Color = Colors.Black,
                    BlurRadius = 22,
                    ShadowDepth = 6,
                    Opacity = 0.55
                }
            };

            Grid layout = new Grid();
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Header
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Mode switcher
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Hotkey bar
            layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Queue list
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Footer

            // 1. Header (draggable)
            Border header = new Border
            {
                Padding = new Thickness(14, 11, 10, 10),
                Background = new SolidColorBrush(Color.FromRgb(18, 26, 46)),
                CornerRadius = new CornerRadius(14, 14, 0, 0),
                BorderBrush = new SolidColorBrush(Color.FromRgb(36, 48, 70)),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Cursor = Cursors.SizeAll
            };
            header.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.ButtonState == MouseButtonState.Pressed)
                {
                    try { DragMove(); } catch { }
                }
            };

            DockPanel headerDock = new DockPanel();

            // Left: Logo + Title + Active pill
            StackPanel titleGroup = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            Border logo = new Border
            {
                Width = 22,
                Height = 22,
                CornerRadius = new CornerRadius(6),
                Background = AccentBlue,
                Margin = new Thickness(0, 0, 8, 0),
                Child = new TextBlock
                {
                    Text = "A",
                    FontSize = 12.5,
                    FontFamily = new FontFamily("Segoe UI Bold"),
                    Foreground = Brushes.White,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, -1, 0, 0)
                }
            };
            titleGroup.Children.Add(logo);

            titleGroup.Children.Add(new TextBlock
            {
                Text = "Apsara Clip Queue",
                FontSize = 13.5,
                FontFamily = new FontFamily("Segoe UI Semibold"),
                Foreground = TextPrimary,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 7, 0)
            });

            Border statusPill = new Border
            {
                CornerRadius = new CornerRadius(9),
                Background = new SolidColorBrush(Color.FromArgb(35, 34, 197, 94)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(95, 34, 197, 94)),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(7, 2, 7, 2),
                VerticalAlignment = VerticalAlignment.Center
            };
            StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal };
            _statusDot = new Border
            {
                Width = 6,
                Height = 6,
                CornerRadius = new CornerRadius(3),
                Background = ActiveGreen,
                Margin = new Thickness(0, 0, 5, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            _statusLabel = new TextBlock
            {
                Text = "ON",
                FontSize = 9.5,
                FontFamily = new FontFamily("Segoe UI Bold"),
                Foreground = new SolidColorBrush(Color.FromRgb(134, 239, 172)),
                VerticalAlignment = VerticalAlignment.Center
            };
            sp.Children.Add(_statusDot);
            sp.Children.Add(_statusLabel);
            statusPill.Child = sp;
            titleGroup.Children.Add(statusPill);

            // Right: Window action buttons
            StackPanel winBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(winBtns, Dock.Right);

            _pinBtn = MakeIconButton(_settings.AlwaysOnTop ? "📌" : "📍", "Toggle always on top", 26);
            _pinBtn.FontSize = 11;
            _pinBtn.Foreground = TextPrimary;
            _pinBtn.Click += delegate { if (PinToggled != null) PinToggled(); };

            Button addBtn = MakeIconButton("+", "Add text item manually", 26);
            addBtn.FontSize = 15;
            addBtn.FontFamily = new FontFamily("Segoe UI Semibold");
            addBtn.Click += delegate { OpenManualAddDialog(); };

            Button gearBtn = MakeIconButton("⚙", "Open Settings", 26);
            gearBtn.FontSize = 13.5;
            gearBtn.Foreground = TextPrimary;
            gearBtn.Click += delegate { if (SettingsRequested != null) SettingsRequested(); };

            Button closeBtn = MakeIconButton("×", "Turn OFF clipboard (press F11/F12 to reopen)", 26);
            closeBtn.FontSize = 16;
            closeBtn.Click += delegate { if (HideRequested != null) HideRequested(); };

            winBtns.Children.Add(_pinBtn);
            winBtns.Children.Add(addBtn);
            winBtns.Children.Add(gearBtn);
            winBtns.Children.Add(closeBtn);

            headerDock.Children.Add(winBtns);
            headerDock.Children.Add(titleGroup);
            header.Child = headerDock;
            Grid.SetRow(header, 0);
            layout.Children.Add(header);

            // 2. FIFO / FILO Segmented Mode Switcher
            StackPanel modeSection = new StackPanel { Margin = new Thickness(12, 11, 12, 6) };
            Border segTrack = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(10, 16, 30)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(38, 50, 72)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(3)
            };
            Grid segGrid = new Grid();
            segGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            segGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _fifoBtn = MakeModeButton("FIFO · Queue", "First In, First Out");
            _fifoBtn.Click += delegate { if (ModeSelected != null) ModeSelected(QueueMode.FIFO); };
            Grid.SetColumn(_fifoBtn, 0);
            segGrid.Children.Add(_fifoBtn);

            _filoBtn = MakeModeButton("FILO · Stack", "First In, Last Out");
            _filoBtn.Click += delegate { if (ModeSelected != null) ModeSelected(QueueMode.FILO); };
            Grid.SetColumn(_filoBtn, 1);
            segGrid.Children.Add(_filoBtn);

            segTrack.Child = segGrid;
            modeSection.Children.Add(segTrack);

            _modeCaption = new TextBlock
            {
                FontSize = 11,
                Foreground = TextSecondary,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 6, 0, 0)
            };
            modeSection.Children.Add(_modeCaption);

            Grid.SetRow(modeSection, 1);
            layout.Children.Add(modeSection);

            // 3. Hotkey summary pill bar (clickable to open Settings)
            Border hkBar = new Border
            {
                Margin = new Thickness(12, 2, 12, 8),
                Padding = new Thickness(10, 6, 10, 6),
                CornerRadius = new CornerRadius(8),
                Background = SurfaceElevated,
                BorderBrush = new SolidColorBrush(Color.FromRgb(38, 50, 72)),
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                ToolTip = "Click to customize keys"
            };
            hkBar.MouseLeftButtonUp += delegate { if (SettingsRequested != null) SettingsRequested(); };

            Grid hkGrid = new Grid();
            hkGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hkGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hkGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            hkGrid.Children.Add(MakeHotkeyChip("COPY", out _hotkeyCopyText, 0));
            hkGrid.Children.Add(MakeHotkeyChip("PASTE", out _hotkeyPasteText, 1));
            hkGrid.Children.Add(MakeHotkeyChip("ON / OFF", out _hotkeyToggleText, 2));

            hkBar.Child = hkGrid;
            Grid.SetRow(hkBar, 2);
            layout.Children.Add(hkBar);

            // 4. Queue / Stack list area
            Grid listContainer = new Grid { Margin = new Thickness(12, 0, 12, 8) };

            _listScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            _itemsPanel = new StackPanel { Margin = new Thickness(0, 0, 2, 0) };
            _listScroll.Content = _itemsPanel;
            listContainer.Children.Add(_listScroll);

            _emptyState = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(24, 10, 24, 20)
            };
            _emptyState.Children.Add(new Border
            {
                Width = 48,
                Height = 48,
                CornerRadius = new CornerRadius(12),
                Background = new SolidColorBrush(Color.FromRgb(30, 41, 59)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(51, 65, 85)),
                BorderThickness = new Thickness(1),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 12),
                Child = new TextBlock
                {
                    Text = "A",
                    FontSize = 21,
                    FontFamily = new FontFamily("Segoe UI Bold"),
                    Foreground = TextSecondary,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            });
            _emptyTitle = new TextBlock
            {
                Text = "Queue is empty",
                FontSize = 14,
                FontFamily = new FontFamily("Segoe UI Semibold"),
                Foreground = TextPrimary,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 5)
            };
            _emptySubtitle = new TextBlock
            {
                FontSize = 11.8,
                Foreground = TextSecondary,
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 18
            };
            _emptyState.Children.Add(_emptyTitle);
            _emptyState.Children.Add(_emptySubtitle);
            listContainer.Children.Add(_emptyState);

            Grid.SetRow(listContainer, 3);
            layout.Children.Add(listContainer);

            // 5. Footer bar
            Border footer = new Border
            {
                Padding = new Thickness(14, 9, 14, 10),
                Background = new SolidColorBrush(Color.FromRgb(18, 26, 46)),
                CornerRadius = new CornerRadius(0, 0, 14, 14),
                BorderBrush = new SolidColorBrush(Color.FromRgb(36, 48, 70)),
                BorderThickness = new Thickness(0, 1, 0, 0)
            };
            DockPanel fDock = new DockPanel();

            _countText = new TextBlock
            {
                Text = "0 items",
                FontSize = 11.5,
                Foreground = TextSecondary,
                VerticalAlignment = VerticalAlignment.Center
            };
            fDock.Children.Add(_countText);

            StackPanel fBtns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            DockPanel.SetDock(fBtns, Dock.Right);

            _undoBtn = MakeSmallFooterButton("Undo", TextPrimary, SurfaceCard);
            _undoBtn.ToolTip = "Restore the last pasted item";
            _undoBtn.Margin = new Thickness(0, 0, 6, 0);
            _undoBtn.Click += delegate { if (UndoRequested != null) UndoRequested(); };

            _clearBtn = MakeSmallFooterButton("Clear All", DangerSoft, new SolidColorBrush(Color.FromArgb(40, 239, 68, 68)));
            _clearBtn.ToolTip = "Remove all items from queue";
            _clearBtn.Click += delegate { if (ClearRequested != null) ClearRequested(); };

            fBtns.Children.Add(_undoBtn);
            fBtns.Children.Add(_clearBtn);
            fDock.Children.Add(fBtns);

            footer.Child = fDock;
            Grid.SetRow(footer, 4);
            layout.Children.Add(footer);

            _outerBorder.Child = layout;
            Content = _outerBorder;
        }

        private StackPanel MakeHotkeyChip(string label, out TextBlock valueText, int col)
        {
            StackPanel stack = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(2, 0, 2, 0)
            };
            stack.Children.Add(new TextBlock
            {
                Text = label,
                FontSize = 8.5,
                FontFamily = new FontFamily("Segoe UI Bold"),
                Foreground = TextDim,
                HorizontalAlignment = HorizontalAlignment.Center
            });
            valueText = new TextBlock
            {
                Text = "-",
                FontSize = 10.5,
                FontFamily = new FontFamily("Segoe UI Semibold"),
                Foreground = TextPrimary,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 1, 0, 0),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            stack.Children.Add(valueText);
            Grid.SetColumn(stack, col);
            return stack;
        }

        private Button MakeModeButton(string title, string subtitle)
        {
            StackPanel sp = new StackPanel { Margin = new Thickness(0, 3, 0, 3) };
            sp.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 12,
                FontFamily = new FontFamily("Segoe UI Semibold"),
                HorizontalAlignment = HorizontalAlignment.Center
            });
            sp.Children.Add(new TextBlock
            {
                Text = subtitle,
                FontSize = 9.5,
                Opacity = 0.82,
                HorizontalAlignment = HorizontalAlignment.Center
            });

            return new Button
            {
                Content = sp,
                Padding = new Thickness(6, 3, 6, 3),
                BorderThickness = new Thickness(0),
                Background = Brushes.Transparent,
                Foreground = TextSecondary,
                Cursor = Cursors.Hand,
                Template = SettingsWindow.CreateRoundedButtonTemplate(7)
            };
        }

        private Button MakeIconButton(string content, string tooltip, double size)
        {
            return new Button
            {
                Content = content,
                ToolTip = tooltip,
                Width = size,
                Height = size,
                Margin = new Thickness(2, 0, 0, 0),
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = TextSecondary,
                Cursor = Cursors.Hand,
                Template = SettingsWindow.CreateRoundedButtonTemplate(6)
            };
        }

        private Button MakeSmallFooterButton(string text, Brush fg, Brush bg)
        {
            return new Button
            {
                Content = text,
                Height = 26,
                Padding = new Thickness(10, 0, 10, 0),
                FontSize = 11.2,
                FontFamily = new FontFamily("Segoe UI Semibold"),
                Foreground = fg,
                Background = bg,
                BorderBrush = new SolidColorBrush(Color.FromArgb(80, 148, 163, 184)),
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                Template = SettingsWindow.CreateRoundedButtonTemplate(6)
            };
        }

        public void RefreshState(AppSettings settings, List<ClipItem> items, bool canUndo)
        {
            _settings = settings;
            _items = items ?? new List<ClipItem>();
            _canUndo = canUndo;

            Topmost = settings.AlwaysOnTop;
            _pinBtn.Content = settings.AlwaysOnTop ? "📌" : "📍";
            _pinBtn.Opacity = settings.AlwaysOnTop ? 1.0 : 0.45;

            bool isFifo = settings.Mode == QueueMode.FIFO;
            if (isFifo)
            {
                _fifoBtn.Background = AccentBlue;
                _fifoBtn.Foreground = Brushes.White;
                _filoBtn.Background = Brushes.Transparent;
                _filoBtn.Foreground = TextSecondary;
                _modeCaption.Text = "Queue order · Pastes OLDEST item first  (1 → 2 → 3)";
                _outerBorder.BorderBrush = new SolidColorBrush(Color.FromArgb(145, 59, 130, 246));
            }
            else
            {
                _fifoBtn.Background = Brushes.Transparent;
                _fifoBtn.Foreground = TextSecondary;
                _filoBtn.Background = AccentViolet;
                _filoBtn.Foreground = Brushes.White;
                _modeCaption.Text = "Stack order · Pastes NEWEST item first  (3 → 2 → 1)";
                _outerBorder.BorderBrush = new SolidColorBrush(Color.FromArgb(145, 139, 92, 246));
            }

            _hotkeyCopyText.Text = settings.CopyKey != null ? settings.CopyKey.ToDisplayString() : "Not set";
            _hotkeyPasteText.Text = settings.PasteKey != null ? settings.PasteKey.ToDisplayString() : "Not set";
            _hotkeyToggleText.Text = settings.GetActivationDisplayString();

            _countText.Text = _items.Count == 1 ? "1 item stored" : string.Format("{0} items stored", _items.Count);
            _undoBtn.IsEnabled = _canUndo;
            _clearBtn.IsEnabled = _items.Count > 0;

            _itemsPanel.Children.Clear();

            if (_items.Count == 0)
            {
                _emptyState.Visibility = Visibility.Visible;
                _listScroll.Visibility = Visibility.Collapsed;
                _emptyTitle.Text = isFifo ? "Queue is empty" : "Stack is empty";
                _emptySubtitle.Text = string.Format(
                    "Select any text and press {0} to store items.\nPress {1} to paste them in {2} order.",
                    _hotkeyCopyText.Text,
                    _hotkeyPasteText.Text,
                    isFifo ? "First In, First Out" : "First In, Last Out");
                return;
            }

            _emptyState.Visibility = Visibility.Collapsed;
            _listScroll.Visibility = Visibility.Visible;

            int nextIndex = isFifo ? 0 : (_items.Count - 1);

            for (int i = 0; i < _items.Count; i++)
            {
                int idx = i;
                ClipItem item = _items[i];
                bool isNext = (i == nextIndex);
                int pasteOrder = isFifo ? (i + 1) : (_items.Count - i);

                Border card = BuildItemCard(item, idx, pasteOrder, isNext, isFifo);
                _itemsPanel.Children.Add(card);
            }
        }

        private Border BuildItemCard(ClipItem item, int index, int pasteOrder, bool isNext, bool isFifo)
        {
            Brush accentSolid = isFifo ? AccentBlue : AccentViolet;
            Brush accentTint = isFifo ? AccentBlueSoft : AccentVioletSoft;

            Border card = new Border
            {
                Background = isNext ? accentTint : SurfaceCard,
                BorderBrush = isNext ? accentSolid : new SolidColorBrush(Color.FromRgb(45, 58, 80)),
                BorderThickness = new Thickness(isNext ? 1.4 : 1),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(10, 8, 8, 8),
                Margin = new Thickness(0, 0, 0, 7),
                ToolTip = item.Text
            };

            Grid row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // Left paste-order badge
            Border badge = new Border
            {
                CornerRadius = new CornerRadius(6),
                Background = isNext ? accentSolid : new SolidColorBrush(Color.FromRgb(15, 23, 42)),
                Padding = new Thickness(7, 3, 7, 3),
                Margin = new Thickness(0, 1, 9, 0),
                VerticalAlignment = VerticalAlignment.Top,
                MinWidth = isNext ? 42 : 28
            };
            badge.Child = new TextBlock
            {
                Text = isNext ? "NEXT" : string.Format("#{0}", pasteOrder),
                FontSize = isNext ? 9 : 10,
                FontFamily = new FontFamily("Segoe UI Bold"),
                Foreground = isNext ? Brushes.White : TextSecondary,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            Grid.SetColumn(badge, 0);
            row.Children.Add(badge);

            // Middle content
            StackPanel content = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            content.Children.Add(new TextBlock
            {
                Text = item.PreviewText,
                FontSize = 12.2,
                Foreground = TextPrimary,
                TextWrapping = TextWrapping.Wrap,
                MaxHeight = 36,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            content.Children.Add(new TextBlock
            {
                Text = item.MetaText,
                FontSize = 9.8,
                Foreground = TextDim,
                Margin = new Thickness(0, 3, 0, 0)
            });
            content.Cursor = Cursors.Hand;
            content.MouseLeftButtonUp += delegate
            {
                if (PasteItemNowRequested != null) PasteItemNowRequested(index);
            };
            Grid.SetColumn(content, 1);
            row.Children.Add(content);

            // Right micro actions
            StackPanel actions = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(6, 0, 0, 0)
            };

            Button upBtn = MakeMiniAction("↑", "Move earlier in list");
            upBtn.IsEnabled = index > 0;
            upBtn.Click += delegate { if (MoveItemRequested != null) MoveItemRequested(index, index - 1); };

            Button downBtn = MakeMiniAction("↓", "Move later in list");
            downBtn.IsEnabled = index < _items.Count - 1;
            downBtn.Click += delegate { if (MoveItemRequested != null) MoveItemRequested(index, index + 1); };

            Button editBtn = MakeMiniAction("✎", "Edit text");
            editBtn.Click += delegate { OpenEditDialog(index, item.Text); };

            Button delBtn = MakeMiniAction("×", "Remove item");
            delBtn.Foreground = DangerSoft;
            delBtn.FontSize = 14;
            delBtn.Click += delegate { if (DeleteItemRequested != null) DeleteItemRequested(index); };

            actions.Children.Add(upBtn);
            actions.Children.Add(downBtn);
            actions.Children.Add(editBtn);
            actions.Children.Add(delBtn);
            Grid.SetColumn(actions, 2);
            row.Children.Add(actions);

            card.Child = row;
            return card;
        }

        private Button MakeMiniAction(string text, string tip)
        {
            return new Button
            {
                Content = text,
                ToolTip = tip,
                Width = 21,
                Height = 22,
                FontSize = 11.5,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = TextSecondary,
                Cursor = Cursors.Hand,
                Template = SettingsWindow.CreateRoundedButtonTemplate(4)
            };
        }

        private void OpenManualAddDialog()
        {
            string entered = ShowTextPrompt("Add Item to Queue", "Type or paste text to add to Apsara Clip Queue:", "");
            if (!string.IsNullOrEmpty(entered) && AddItemRequested != null)
            {
                AddItemRequested(entered);
            }
        }

        private void OpenEditDialog(int index, string existing)
        {
            string updated = ShowTextPrompt("Edit Stored Item", "Update the text for this item:", existing);
            if (updated != null && EditItemRequested != null)
            {
                EditItemRequested(index, updated);
            }
        }

        private string ShowTextPrompt(string title, string prompt, string initialText)
        {
            Window dlg = new Window
            {
                Title = title,
                Width = 400,
                Height = 260,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                Background = SurfaceDark,
                Foreground = TextPrimary,
                ResizeMode = ResizeMode.NoResize,
                Topmost = true,
                FontFamily = new FontFamily("Segoe UI")
            };

            Grid g = new Grid { Margin = new Thickness(16) };
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            g.Children.Add(new TextBlock
            {
                Text = prompt,
                FontSize = 12.5,
                Foreground = TextSecondary,
                Margin = new Thickness(0, 0, 0, 8)
            });

            TextBox tb = new TextBox
            {
                Text = initialText ?? "",
                AcceptsReturn = true,
                TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Background = SurfaceCard,
                Foreground = TextPrimary,
                CaretBrush = TextPrimary,
                BorderBrush = BorderSlate,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8),
                FontSize = 12.5
            };
            Grid.SetRow(tb, 1);
            g.Children.Add(tb);

            StackPanel btns = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 12, 0, 0)
            };

            Button cancel = MakeSmallFooterButton("Cancel", TextPrimary, SurfaceCard);
            cancel.Height = 30;
            cancel.Margin = new Thickness(0, 0, 8, 0);
            cancel.Click += delegate { dlg.DialogResult = false; dlg.Close(); };

            Button ok = MakeSmallFooterButton("Save", Brushes.White, AccentBlue);
            ok.Height = 30;
            ok.BorderThickness = new Thickness(0);
            ok.Click += delegate { dlg.DialogResult = true; dlg.Close(); };

            btns.Children.Add(cancel);
            btns.Children.Add(ok);
            Grid.SetRow(btns, 2);
            g.Children.Add(btns);

            dlg.Content = g;
            dlg.Loaded += delegate { tb.Focus(); tb.CaretIndex = tb.Text.Length; };

            return dlg.ShowDialog() == true ? tb.Text : null;
        }
    }
}
