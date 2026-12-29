using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace ClipQueue
{
    public class SettingsWindow : Window
    {
        private readonly AppSettings _working;
        private readonly KeyboardService _keyboardService;

        private ComboBox _activationCombo;
        private Button _customActivationBtn;
        private Grid _customActivationRow;
        private CheckBox _blockActivationChk;

        private Button _copyKeyBtn;
        private Button _pasteKeyBtn;
        private Button _modeKeyBtn;
        private Button _clearKeyBtn;

        private CheckBox _preserveClipboardChk;
        private CheckBox _keepItemsDisabledChk;
        private CheckBox _keepItemsAfterPasteChk;
        private CheckBox _showWindowChk;
        private CheckBox _alwaysOnTopChk;
        private CheckBox _showToastsChk;
        private CheckBox _soundCueChk;

        private TextBlock _errorText;
        private Button _recordingButton;
        private Action<HotkeyBinding> _recordingSetter;
        private string _recordingDefaultLabel;

        public AppSettings ResultSettings { get; private set; }
        public bool QuitRequested { get; private set; }

        private static readonly Brush BgBrush = new SolidColorBrush(Color.FromRgb(15, 23, 42));
        private static readonly Brush CardBrush = new SolidColorBrush(Color.FromRgb(30, 41, 59));
        private static readonly Brush BorderBrushCol = new SolidColorBrush(Color.FromRgb(51, 65, 85));
        private static readonly Brush TextPrimary = new SolidColorBrush(Color.FromRgb(248, 250, 252));
        private static readonly Brush TextMuted = new SolidColorBrush(Color.FromRgb(148, 163, 184));
        private static readonly Brush AccentBlue = new SolidColorBrush(Color.FromRgb(59, 130, 246));
        private static readonly Brush AccentAmber = new SolidColorBrush(Color.FromRgb(245, 158, 11));
        private static readonly Brush DangerRed = new SolidColorBrush(Color.FromRgb(239, 68, 68));

        public SettingsWindow(AppSettings current, KeyboardService keyboardService)
        {
            _working = current.Clone();
            _keyboardService = keyboardService;

            Title = "Apsara Clip Queue Settings";
            Width = 490;
            Height = 768;
            MinWidth = 460;
            MinHeight = 620;
            MaxHeight = SystemParameters.WorkArea.Height - 24;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = BgBrush;
            Foreground = TextPrimary;
            ResizeMode = ResizeMode.NoResize;
            FontFamily = new FontFamily("Segoe UI");

            BuildUI();

            PreviewKeyDown += OnWindowPreviewKeyDown;
            Closed += delegate
            {
                if (_keyboardService != null)
                    _keyboardService.PauseHotkeys = false;
            };
        }

        private void BuildUI()
        {
            Grid root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // Header
            Border header = new Border
            {
                Padding = new Thickness(20, 16, 20, 14),
                BorderBrush = BorderBrushCol,
                BorderThickness = new Thickness(0, 0, 0, 1)
            };
            StackPanel hStack = new StackPanel();
            hStack.Children.Add(new TextBlock
            {
                Text = "Apsara Clip Queue Settings",
                FontSize = 17,
                FontFamily = new FontFamily("Segoe UI Semibold"),
                Foreground = TextPrimary
            });
            hStack.Children.Add(new TextBlock
            {
                Text = "Customize your activation key, copy/paste hotkeys, and queue behavior.",
                FontSize = 12,
                Foreground = TextMuted,
                Margin = new Thickness(0, 3, 0, 0)
            });
            header.Child = hStack;
            Grid.SetRow(header, 0);
            root.Children.Add(header);

            // Scrollable body
            ScrollViewer scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Padding = new Thickness(20, 10, 20, 12)
            };
            StackPanel body = new StackPanel();

            // Section 1: Activation Key
            body.Children.Add(MakeSectionLabel("ACTIVATION KEY (ENABLE / DISABLE CLIPBOARD)"));
            Border actCard = MakeCard();
            StackPanel actStack = new StackPanel();

            Grid presetRow = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            presetRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
            presetRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            presetRow.Children.Add(new TextBlock
            {
                Text = "Turn ON / OFF with:",
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = TextPrimary,
                FontSize = 12.5
            });

            _activationCombo = new ComboBox
            {
                Height = 30,
                FontSize = 12.5,
                Foreground = new SolidColorBrush(Color.FromRgb(15, 23, 42)),
                Background = Brushes.White,
                VerticalContentAlignment = VerticalAlignment.Center,
                Padding = new Thickness(8, 2, 8, 2)
            };
            _activationCombo.Items.Add(new ComboBoxItem { Content = "F11 or F12 (Either key)", Foreground = Brushes.Black });
            _activationCombo.Items.Add(new ComboBoxItem { Content = "F11 only", Foreground = Brushes.Black });
            _activationCombo.Items.Add(new ComboBoxItem { Content = "F12 only", Foreground = Brushes.Black });
            _activationCombo.Items.Add(new ComboBoxItem { Content = "Custom key combination...", Foreground = Brushes.Black });
            _activationCombo.SelectedIndex = (int)_working.ActivationPreset;
            _activationCombo.SelectionChanged += delegate
            {
                _working.ActivationPreset = (ActivationKeyPreset)_activationCombo.SelectedIndex;
                UpdateCustomActivationVisibility();
            };
            Grid.SetColumn(_activationCombo, 1);
            presetRow.Children.Add(_activationCombo);
            actStack.Children.Add(presetRow);

            _customActivationRow = MakeHotkeyRow(
                "Custom toggle key:",
                _working.CustomActivationKey,
                false,
                out _customActivationBtn,
                delegate(HotkeyBinding b) { _working.CustomActivationKey = b; },
                delegate { _working.CustomActivationKey = new HotkeyBinding(false, false, false, false, NativeMethods.VK_F12); }
            );
            _customActivationRow.Margin = new Thickness(0, 2, 0, 8);
            actStack.Children.Add(_customActivationRow);
            UpdateCustomActivationVisibility();

            _blockActivationChk = MakeCheckBox(
                "Block activation key from other apps (avoids browser fullscreen / DevTools)",
                _working.BlockActivationKey);
            actStack.Children.Add(_blockActivationChk);

            actCard.Child = actStack;
            body.Children.Add(actCard);

            // Section 2: Customized Hotkeys
            body.Children.Add(MakeSectionLabel("CUSTOM COPY & PASTE KEYS (ACTIVE ONLY WHEN ON)"));
            Border hkCard = MakeCard();
            StackPanel hkStack = new StackPanel();

            hkStack.Children.Add(new TextBlock
            {
                Text = "Click any key box below, then press the key combination you want to assign. Press Esc to cancel.",
                FontSize = 11.5,
                Foreground = TextMuted,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 10)
            });

            Grid copyRow = MakeHotkeyRow(
                "Copy to Queue / Stack:",
                _working.CopyKey,
                false,
                out _copyKeyBtn,
                delegate(HotkeyBinding b) { _working.CopyKey = b; },
                delegate { _working.CopyKey = new HotkeyBinding(true, true, false, false, 0x43); }
            );
            copyRow.Margin = new Thickness(0, 0, 0, 8);
            hkStack.Children.Add(copyRow);

            Grid pasteRow = MakeHotkeyRow(
                "Paste Next Item:",
                _working.PasteKey,
                false,
                out _pasteKeyBtn,
                delegate(HotkeyBinding b) { _working.PasteKey = b; },
                delegate { _working.PasteKey = new HotkeyBinding(true, true, false, false, 0x56); }
            );
            pasteRow.Margin = new Thickness(0, 0, 0, 8);
            hkStack.Children.Add(pasteRow);

            Grid modeRow = MakeHotkeyRow(
                "Switch FIFO / FILO:",
                _working.ToggleModeKey,
                true,
                out _modeKeyBtn,
                delegate(HotkeyBinding b) { _working.ToggleModeKey = b; },
                delegate { _working.ToggleModeKey = new HotkeyBinding(); }
            );
            modeRow.Margin = new Thickness(0, 0, 0, 8);
            hkStack.Children.Add(modeRow);

            Grid clearRow = MakeHotkeyRow(
                "Clear Queue:",
                _working.ClearQueueKey,
                true,
                out _clearKeyBtn,
                delegate(HotkeyBinding b) { _working.ClearQueueKey = b; },
                delegate { _working.ClearQueueKey = new HotkeyBinding(); }
            );
            hkStack.Children.Add(clearRow);

            hkCard.Child = hkStack;
            body.Children.Add(hkCard);

            // Section 3: Behavior
            body.Children.Add(MakeSectionLabel("BEHAVIOR"));
            Border behCard = MakeCard();
            StackPanel behStack = new StackPanel();

            _preserveClipboardChk = MakeCheckBox("Preserve regular Windows clipboard (Ctrl+C / Ctrl+V stays separate)", _working.PreserveRegularClipboard);
            _keepItemsDisabledChk = MakeCheckBox("Keep stored items when toggled OFF with F11 / F12", _working.KeepItemsWhenDisabled);
            _keepItemsAfterPasteChk = MakeCheckBox("Keep items after pasting (repeat / cycle instead of removing)", _working.KeepItemsAfterPaste);
            _showWindowChk = MakeCheckBox("Open compact queue window when turned ON", _working.ShowWindowWhenEnabled);
            _alwaysOnTopChk = MakeCheckBox("Keep queue window always on top when ON", _working.AlwaysOnTop);
            _showToastsChk = MakeCheckBox("Show brief corner notification on copy / paste / toggle", _working.ShowToasts);
            _soundCueChk = MakeCheckBox("Play subtle sound cue on copy / paste", _working.PlaySoundCue);

            behStack.Children.Add(_preserveClipboardChk);
            behStack.Children.Add(_keepItemsDisabledChk);
            behStack.Children.Add(_keepItemsAfterPasteChk);
            behStack.Children.Add(_showWindowChk);
            behStack.Children.Add(_alwaysOnTopChk);
            behStack.Children.Add(_showToastsChk);
            behStack.Children.Add(_soundCueChk);

            behCard.Child = behStack;
            body.Children.Add(behCard);

            _errorText = new TextBlock
            {
                Foreground = DangerRed,
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(2, 10, 2, 0),
                Visibility = Visibility.Collapsed
            };
            body.Children.Add(_errorText);

            scroll.Content = body;
            Grid.SetRow(scroll, 1);
            root.Children.Add(scroll);

            // Footer
            Border footer = new Border
            {
                Padding = new Thickness(20, 12, 20, 14),
                BorderBrush = BorderBrushCol,
                BorderThickness = new Thickness(0, 1, 0, 0)
            };
            DockPanel fDock = new DockPanel();

            Button quitBtn = MakeFooterButton("Quit App", new SolidColorBrush(Color.FromRgb(69, 26, 26)), new SolidColorBrush(Color.FromRgb(252, 165, 165)));
            quitBtn.Click += delegate
            {
                QuitRequested = true;
                DialogResult = false;
                Close();
            };
            DockPanel.SetDock(quitBtn, Dock.Left);
            fDock.Children.Add(quitBtn);

            StackPanel rightBtns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            Button cancelBtn = MakeFooterButton("Cancel", new SolidColorBrush(Color.FromRgb(30, 41, 59)), TextPrimary);
            cancelBtn.Margin = new Thickness(0, 0, 8, 0);
            cancelBtn.Click += delegate
            {
                DialogResult = false;
                Close();
            };

            Button saveBtn = MakeFooterButton("Save Settings", AccentBlue, Brushes.White);
            saveBtn.Click += OnSaveClick;

            rightBtns.Children.Add(cancelBtn);
            rightBtns.Children.Add(saveBtn);
            fDock.Children.Add(rightBtns);

            footer.Child = fDock;
            Grid.SetRow(footer, 2);
            root.Children.Add(footer);

            Content = root;
        }

        private void UpdateCustomActivationVisibility()
        {
            if (_customActivationRow != null)
            {
                _customActivationRow.Visibility =
                    _working.ActivationPreset == ActivationKeyPreset.Custom
                        ? Visibility.Visible
                        : Visibility.Collapsed;
            }
        }

        private Grid MakeHotkeyRow(string label, HotkeyBinding initial, bool allowClear, out Button keyBtn, Action<HotkeyBinding> setter, Action resetAction)
        {
            Grid row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            row.Children.Add(new TextBlock
            {
                Text = label,
                FontSize = 12.5,
                Foreground = TextPrimary,
                VerticalAlignment = VerticalAlignment.Center
            });

            Button captureBtn = new Button
            {
                Content = initial != null ? initial.ToDisplayString() : "Not set",
                Height = 30,
                FontSize = 12,
                FontFamily = new FontFamily("Segoe UI Semibold"),
                Foreground = TextPrimary,
                Background = new SolidColorBrush(Color.FromRgb(15, 23, 42)),
                BorderBrush = BorderBrushCol,
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                Padding = new Thickness(10, 0, 10, 0),
                Template = CreateRoundedButtonTemplate(6)
            };

            captureBtn.Click += delegate
            {
                StartRecording(captureBtn, setter, initial != null ? initial.ToDisplayString() : "Not set");
            };

            Grid.SetColumn(captureBtn, 1);
            row.Children.Add(captureBtn);

            Button auxBtn = new Button
            {
                Content = allowClear ? "Clear" : "Reset",
                Height = 30,
                Width = 54,
                Margin = new Thickness(6, 0, 0, 0),
                FontSize = 11.5,
                Foreground = TextMuted,
                Background = new SolidColorBrush(Color.FromRgb(15, 23, 42)),
                BorderBrush = BorderBrushCol,
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                Template = CreateRoundedButtonTemplate(6)
            };
            auxBtn.Click += delegate
            {
                StopRecording(false);
                resetAction();
                if (ReferenceEquals(captureBtn, _copyKeyBtn))
                    captureBtn.Content = _working.CopyKey.ToDisplayString();
                else if (ReferenceEquals(captureBtn, _pasteKeyBtn))
                    captureBtn.Content = _working.PasteKey.ToDisplayString();
                else if (ReferenceEquals(captureBtn, _modeKeyBtn))
                    captureBtn.Content = _working.ToggleModeKey.ToDisplayString();
                else if (ReferenceEquals(captureBtn, _clearKeyBtn))
                    captureBtn.Content = _working.ClearQueueKey.ToDisplayString();
                else if (ReferenceEquals(captureBtn, _customActivationBtn))
                    captureBtn.Content = _working.CustomActivationKey.ToDisplayString();
            };

            Grid.SetColumn(auxBtn, 2);
            row.Children.Add(auxBtn);

            keyBtn = captureBtn;
            return row;
        }

        private void StartRecording(Button btn, Action<HotkeyBinding> setter, string fallbackLabel)
        {
            if (_recordingButton != null && !ReferenceEquals(_recordingButton, btn))
            {
                StopRecording(true);
            }

            _recordingButton = btn;
            _recordingSetter = setter;
            _recordingDefaultLabel = btn.Content as string ?? fallbackLabel;

            btn.Content = "Press key combo...";
            btn.BorderBrush = AccentAmber;
            btn.Foreground = AccentAmber;

            if (_keyboardService != null)
                _keyboardService.PauseHotkeys = true;
        }

        private void StopRecording(bool restoreLabel)
        {
            if (_recordingButton != null)
            {
                if (restoreLabel)
                    _recordingButton.Content = _recordingDefaultLabel;
                _recordingButton.BorderBrush = BorderBrushCol;
                _recordingButton.Foreground = TextPrimary;
                _recordingButton = null;
                _recordingSetter = null;
            }
            if (_keyboardService != null)
                _keyboardService.PauseHotkeys = false;
        }

        private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (_recordingButton == null) return;

            e.Handled = true;
            Key key = (e.Key == Key.System) ? e.SystemKey : e.Key;

            if (key == Key.Escape)
            {
                StopRecording(true);
                return;
            }

            int vk = KeyInterop.VirtualKeyFromKey(key);
            if (vk <= 0 || KeyboardService.IsModifierKey(vk))
            {
                return;
            }

            ModifierKeys mods = Keyboard.Modifiers;
            bool ctrl = (mods & ModifierKeys.Control) != 0;
            bool shift = (mods & ModifierKeys.Shift) != 0;
            bool alt = (mods & ModifierKeys.Alt) != 0;
            bool win = (mods & ModifierKeys.Windows) != 0;

            HotkeyBinding binding = new HotkeyBinding(ctrl, shift, alt, win, vk);
            if (_recordingSetter != null)
            {
                _recordingSetter(binding);
            }
            _recordingButton.Content = binding.ToDisplayString();
            StopRecording(false);
        }

        private void OnSaveClick(object sender, RoutedEventArgs e)
        {
            StopRecording(true);

            // Validation: Copy and Paste cannot be empty
            if (_working.CopyKey == null || _working.CopyKey.IsEmpty)
            {
                ShowError("Please assign a Copy key.");
                return;
            }
            if (_working.PasteKey == null || _working.PasteKey.IsEmpty)
            {
                ShowError("Please assign a Paste key.");
                return;
            }
            if (_working.ActivationPreset == ActivationKeyPreset.Custom &&
                (_working.CustomActivationKey == null || _working.CustomActivationKey.IsEmpty))
            {
                ShowError("Please assign a Custom activation key or choose F11 / F12.");
                return;
            }

            // Conflict check among active keys
            List<KeyValuePair<string, HotkeyBinding>> assigned = new List<KeyValuePair<string, HotkeyBinding>>();
            assigned.Add(new KeyValuePair<string, HotkeyBinding>("Copy key", _working.CopyKey));
            assigned.Add(new KeyValuePair<string, HotkeyBinding>("Paste key", _working.PasteKey));
            if (_working.ToggleModeKey != null && !_working.ToggleModeKey.IsEmpty)
                assigned.Add(new KeyValuePair<string, HotkeyBinding>("Switch Mode key", _working.ToggleModeKey));
            if (_working.ClearQueueKey != null && !_working.ClearQueueKey.IsEmpty)
                assigned.Add(new KeyValuePair<string, HotkeyBinding>("Clear Queue key", _working.ClearQueueKey));

            if (_working.ActivationPreset == ActivationKeyPreset.Custom)
                assigned.Add(new KeyValuePair<string, HotkeyBinding>("Activation key", _working.CustomActivationKey));
            else if (_working.ActivationPreset == ActivationKeyPreset.F11Only)
                assigned.Add(new KeyValuePair<string, HotkeyBinding>("Activation key", new HotkeyBinding(false, false, false, false, NativeMethods.VK_F11)));
            else if (_working.ActivationPreset == ActivationKeyPreset.F12Only)
                assigned.Add(new KeyValuePair<string, HotkeyBinding>("Activation key", new HotkeyBinding(false, false, false, false, NativeMethods.VK_F12)));
            else
            {
                assigned.Add(new KeyValuePair<string, HotkeyBinding>("Activation key (F11)", new HotkeyBinding(false, false, false, false, NativeMethods.VK_F11)));
                assigned.Add(new KeyValuePair<string, HotkeyBinding>("Activation key (F12)", new HotkeyBinding(false, false, false, false, NativeMethods.VK_F12)));
            }

            for (int i = 0; i < assigned.Count; i++)
            {
                for (int j = i + 1; j < assigned.Count; j++)
                {
                    if (assigned[i].Value.EqualsBinding(assigned[j].Value))
                    {
                        ShowError(string.Format("Conflict: {0} and {1} are both set to {2}.",
                            assigned[i].Key, assigned[j].Key, assigned[i].Value.ToDisplayString()));
                        return;
                    }
                }
            }

            _working.BlockActivationKey = _blockActivationChk.IsChecked == true;
            _working.PreserveRegularClipboard = _preserveClipboardChk.IsChecked == true;
            _working.KeepItemsWhenDisabled = _keepItemsDisabledChk.IsChecked == true;
            _working.KeepItemsAfterPaste = _keepItemsAfterPasteChk.IsChecked == true;
            _working.ShowWindowWhenEnabled = _showWindowChk.IsChecked == true;
            _working.AlwaysOnTop = _alwaysOnTopChk.IsChecked == true;
            _working.ShowToasts = _showToastsChk.IsChecked == true;
            _working.PlaySoundCue = _soundCueChk.IsChecked == true;

            ResultSettings = _working;
            DialogResult = true;
            Close();
        }

        private void ShowError(string message)
        {
            _errorText.Text = message;
            _errorText.Visibility = Visibility.Visible;
        }

        private TextBlock MakeSectionLabel(string text)
        {
            return new TextBlock
            {
                Text = text,
                FontSize = 10.5,
                FontFamily = new FontFamily("Segoe UI Semibold"),
                Foreground = TextMuted,
                Margin = new Thickness(2, 9, 0, 5)
            };
        }

        private Border MakeCard()
        {
            return new Border
            {
                Background = CardBrush,
                BorderBrush = BorderBrushCol,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(14, 10, 14, 10)
            };
        }

        private CheckBox MakeCheckBox(string text, bool isChecked)
        {
            return new CheckBox
            {
                Content = new TextBlock
                {
                    Text = text,
                    Foreground = TextPrimary,
                    FontSize = 12,
                    TextWrapping = TextWrapping.Wrap
                },
                IsChecked = isChecked,
                Margin = new Thickness(0, 3, 0, 3),
                VerticalContentAlignment = VerticalAlignment.Center,
                Cursor = Cursors.Hand
            };
        }

        private Button MakeFooterButton(string text, Brush bg, Brush fg)
        {
            return new Button
            {
                Content = text,
                Height = 34,
                Padding = new Thickness(16, 0, 16, 0),
                FontSize = 12.5,
                FontFamily = new FontFamily("Segoe UI Semibold"),
                Background = bg,
                Foreground = fg,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                Template = CreateRoundedButtonTemplate(7)
            };
        }

        public static ControlTemplate CreateRoundedButtonTemplate(double radius)
        {
            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory border = new FrameworkElementFactory(typeof(Border));
            border.Name = "bd";
            border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            border.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Button.BorderBrushProperty));
            border.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Button.BorderThicknessProperty));
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(radius));
            border.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Button.PaddingProperty));

            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            border.AppendChild(cp);

            tpl.VisualTree = border;

            Trigger hover = new Trigger { Property = Button.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(UIElement.OpacityProperty, 0.88, "bd"));
            tpl.Triggers.Add(hover);

            Trigger disabled = new Trigger { Property = Button.IsEnabledProperty, Value = false };
            disabled.Setters.Add(new Setter(UIElement.OpacityProperty, 0.42, "bd"));
            tpl.Triggers.Add(disabled);

            return tpl;
        }
    }
}
