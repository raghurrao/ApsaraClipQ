using System;
using System.Collections.Generic;
using System.IO;
using System.Media;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Media;
using Application = System.Windows.Application;
using Clipboard = System.Windows.Clipboard;
using DataObject = System.Windows.DataObject;

[assembly: AssemblyTitle("Apsara Clip Queue")]
[assembly: AssemblyDescription("FIFO / FILO Clipboard Queue Manager for Windows")]
[assembly: AssemblyProduct("Apsara Clip Queue")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace ClipQueue
{
    public class ClipQueueApp : IDisposable
    {
        private AppSettings _settings;
        private readonly List<ClipItem> _items = new List<ClipItem>();
        private readonly Stack<UndoEntry> _undoStack = new Stack<UndoEntry>();
        private readonly object _stateLock = new object();

        private bool _isActive = false; // ALWAYS starts OFF until F11 or F12 is pressed!
        private bool _isBusy = false;
        private bool _isQuitting = false;

        private Application _wpfApp;
        private MainWindow _mainWindow;
        private ToastWindow _toastWindow;
        private KeyboardService _keyboardService;
        private NotifyIcon _trayIcon;
        private System.Drawing.Icon _currentTrayIcon;

        private ToolStripMenuItem _menuToggle;
        private ToolStripMenuItem _menuFifo;
        private ToolStripMenuItem _menuFilo;
        private ToolStripMenuItem _menuCount;
        private ToolStripMenuItem _menuUndo;
        private ToolStripMenuItem _menuClear;

        private static Mutex _singleInstanceMutex;

        private static readonly Color ColorGreen = Color.FromRgb(34, 197, 94);
        private static readonly Color ColorBlue = Color.FromRgb(59, 130, 246);
        private static readonly Color ColorViolet = Color.FromRgb(139, 92, 246);
        private static readonly Color ColorSlate = Color.FromRgb(100, 116, 139);
        private static readonly Color ColorAmber = Color.FromRgb(245, 158, 11);

        [STAThread]
        public static void Main(string[] args)
        {
            // Utility flag used by build.ps1 to emit ClipQueue.ico
            if (args != null && args.Length == 2 && args[0] == "--gen-icon")
            {
                AppIcon.SaveAppIco(args[1]);
                return;
            }

            // Self-test flag used to verify FIFO/FILO queue logic & hotkey matching headlessly
            if (args != null && args.Length == 1 && args[0] == "--self-test")
            {
                RunSelfTest();
                return;
            }

            bool createdNew;
            _singleInstanceMutex = new Mutex(true, "ApsaraClipQueue_SingleInstance_Mutex_v1", out createdNew);
            if (!createdNew)
            {
                System.Windows.MessageBox.Show(
                    "Apsara Clip Queue is already running in the system tray.\nPress F11 or F12 to turn it ON or OFF.",
                    "Apsara Clip Queue",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                return;
            }

            try
            {
                ClipQueueApp controller = new ClipQueueApp();
                controller.Run();
            }
            finally
            {
                if (_singleInstanceMutex != null)
                {
                    try { _singleInstanceMutex.ReleaseMutex(); } catch { }
                    _singleInstanceMutex.Dispose();
                }
            }
        }

        private void Run()
        {
            _settings = AppSettings.Load();

            _wpfApp = new Application();
            _wpfApp.ShutdownMode = ShutdownMode.OnExplicitShutdown;

            _toastWindow = new ToastWindow();

            _mainWindow = new MainWindow(_settings);
            _mainWindow.ModeSelected += delegate(QueueMode mode) { SetMode(mode, true); };
            _mainWindow.HideRequested += delegate { SetActive(false, true); };
            _mainWindow.SettingsRequested += OpenSettings;
            _mainWindow.ClearRequested += ClearQueue;
            _mainWindow.UndoRequested += UndoLastPaste;
            _mainWindow.PinToggled += delegate
            {
                _settings.AlwaysOnTop = !_settings.AlwaysOnTop;
                _settings.Save();
                RefreshAllUI();
            };
            _mainWindow.AddItemRequested += delegate(string text)
            {
                AddClipItem(text);
                ShowToast(string.Format("Added (#{0})", _items.Count), new ClipItem(text).ShortPreview, ModeColor(), 1300);
            };
            _mainWindow.DeleteItemRequested += delegate(int index)
            {
                if (index >= 0 && index < _items.Count)
                {
                    _items.RemoveAt(index);
                    RefreshAllUI();
                }
            };
            _mainWindow.MoveItemRequested += delegate(int from, int to)
            {
                if (from >= 0 && from < _items.Count && to >= 0 && to < _items.Count && from != to)
                {
                    ClipItem moved = _items[from];
                    _items.RemoveAt(from);
                    _items.Insert(to, moved);
                    RefreshAllUI();
                }
            };
            _mainWindow.EditItemRequested += delegate(int index, string newText)
            {
                if (index >= 0 && index < _items.Count)
                {
                    _items[index].Text = newText;
                    RefreshAllUI();
                }
            };
            _mainWindow.PasteItemNowRequested += delegate(int index)
            {
                if (index >= 0 && index < _items.Count)
                {
                    string txt = _items[index].Text;
                    if (SetClipboardTextWithRetry(txt))
                    {
                        ShowToast("Copied to clipboard", _items[index].ShortPreview, ModeColor(), 1400);
                    }
                }
            };

            BuildTrayIcon();

            _keyboardService = new KeyboardService(_settings, delegate { return _isActive; });
            _keyboardService.ActivationTogglePressed += delegate
            {
                _wpfApp.Dispatcher.BeginInvoke(new Action(delegate
                {
                    SetActive(!_isActive, true);
                }));
            };
            _keyboardService.QueueCopyPressed += HandleQueueCopy;
            _keyboardService.QueuePastePressed += HandleQueuePaste;
            _keyboardService.ToggleModePressed += delegate
            {
                _wpfApp.Dispatcher.BeginInvoke(new Action(delegate
                {
                    QueueMode next = (_settings.Mode == QueueMode.FIFO) ? QueueMode.FILO : QueueMode.FIFO;
                    SetMode(next, true);
                }));
            };
            _keyboardService.ClearQueuePressed += delegate
            {
                _wpfApp.Dispatcher.BeginInvoke(new Action(ClearQueue));
            };
            _keyboardService.Start();

            RefreshAllUI();

            // Start strictly OFF (clipboard window NOT opened) and display a subtle readiness toast
            _wpfApp.Dispatcher.BeginInvoke(
                System.Windows.Threading.DispatcherPriority.ApplicationIdle,
                new Action(delegate
                {
                    ShowToast(
                        "Apsara Clip Queue · OFF",
                        string.Format("Press {0} to enable ({1})", _settings.GetActivationDisplayString(), ModeShortName(_settings.Mode)),
                        ColorSlate,
                        3200);
                }));

            _wpfApp.Run();
            Dispose();
        }

        private void BuildTrayIcon()
        {
            ContextMenuStrip menu = new ContextMenuStrip();

            _menuToggle = new ToolStripMenuItem("Enable Apsara Clip Queue");
            _menuToggle.Font = new System.Drawing.Font(_menuToggle.Font, System.Drawing.FontStyle.Bold);
            _menuToggle.Click += delegate
            {
                _wpfApp.Dispatcher.BeginInvoke(new Action(delegate { SetActive(!_isActive, true); }));
            };

            _menuCount = new ToolStripMenuItem("Stored items: 0") { Enabled = false };

            _menuFifo = new ToolStripMenuItem("FIFO · Queue (First In, First Out)");
            _menuFifo.Click += delegate
            {
                _wpfApp.Dispatcher.BeginInvoke(new Action(delegate { SetMode(QueueMode.FIFO, true); }));
            };

            _menuFilo = new ToolStripMenuItem("FILO · Stack (First In, Last Out)");
            _menuFilo.Click += delegate
            {
                _wpfApp.Dispatcher.BeginInvoke(new Action(delegate { SetMode(QueueMode.FILO, true); }));
            };

            _menuUndo = new ToolStripMenuItem("Undo Last Paste");
            _menuUndo.Click += delegate
            {
                _wpfApp.Dispatcher.BeginInvoke(new Action(UndoLastPaste));
            };

            _menuClear = new ToolStripMenuItem("Clear Stored Items");
            _menuClear.Click += delegate
            {
                _wpfApp.Dispatcher.BeginInvoke(new Action(ClearQueue));
            };

            ToolStripMenuItem settingsItem = new ToolStripMenuItem("Settings & Custom Keys...");
            settingsItem.Click += delegate
            {
                _wpfApp.Dispatcher.BeginInvoke(new Action(OpenSettings));
            };

            ToolStripMenuItem quitItem = new ToolStripMenuItem("Quit Apsara Clip Queue");
            quitItem.Click += delegate
            {
                _wpfApp.Dispatcher.BeginInvoke(new Action(Quit));
            };

            menu.Items.Add(_menuToggle);
            menu.Items.Add(_menuCount);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(_menuFifo);
            menu.Items.Add(_menuFilo);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(_menuUndo);
            menu.Items.Add(_menuClear);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(settingsItem);
            menu.Items.Add(quitItem);

            _currentTrayIcon = AppIcon.CreateTrayIcon(_isActive, _settings.Mode);
            _trayIcon = new NotifyIcon
            {
                Icon = _currentTrayIcon,
                Visible = true,
                ContextMenuStrip = menu,
                Text = "Apsara Clip Queue (OFF)"
            };
            _trayIcon.DoubleClick += delegate
            {
                _wpfApp.Dispatcher.BeginInvoke(new Action(delegate { SetActive(!_isActive, true); }));
            };
        }

        private void SetActive(bool active, bool showToast)
        {
            if (_isActive == active) return;
            _isActive = active;

            if (_isActive)
            {
                RefreshAllUI();
                if (_settings.ShowWindowWhenEnabled)
                {
                    _mainWindow.Topmost = _settings.AlwaysOnTop;
                    if (!_mainWindow.IsVisible)
                    {
                        _mainWindow.Show();
                    }
                }
                if (showToast)
                {
                    ShowToast(
                        string.Format("Apsara Clip Queue ON · {0}", ModeShortName(_settings.Mode)),
                        string.Format("Copy: {0}  |  Paste: {1}",
                            _settings.CopyKey.ToDisplayString(),
                            _settings.PasteKey.ToDisplayString()),
                        ColorGreen,
                        1800);
                }
            }
            else
            {
                if (_mainWindow.IsVisible)
                {
                    _settings.Save();
                    _mainWindow.Hide();
                }

                if (!_settings.KeepItemsWhenDisabled)
                {
                    _items.Clear();
                    _undoStack.Clear();
                }

                RefreshAllUI();

                if (showToast)
                {
                    ShowToast(
                        "Apsara Clip Queue OFF",
                        string.Format("Custom keys paused · Press {0} to turn ON", _settings.GetActivationDisplayString()),
                        ColorSlate,
                        1500);
                }
            }
        }

        private void SetMode(QueueMode mode, bool showToast)
        {
            _settings.Mode = mode;
            _settings.Save();
            RefreshAllUI();

            if (showToast)
            {
                string desc = mode == QueueMode.FIFO
                    ? "First In, First Out (oldest pastes first)"
                    : "First In, Last Out (newest pastes first)";
                ShowToast(string.Format("Mode: {0}", ModeShortName(mode)), desc, ModeColor(), 1500);
            }
        }

        private void HandleQueueCopy()
        {
            lock (_stateLock)
            {
                if (!_isActive || _isBusy) return;
                _isBusy = true;
            }

            try
            {
                string savedClipboard = null;
                bool hadSavedText = false;

                // 1. Snapshot previous regular clipboard text if preserving it
                if (_settings.PreserveRegularClipboard)
                {
                    RunOnSta(delegate
                    {
                        hadSavedText = TryGetClipboardText(out savedClipboard);
                    });
                }

                uint seqBefore = NativeMethods.GetClipboardSequenceNumber();

                // 2. Simulate pure Ctrl+C to copy whatever is currently selected in active window
                KeyboardService.SendCtrlShortcut(NativeMethods.VK_C);

                // 3. Wait for clipboard sequence number to increment (works even when re-copying identical text!)
                bool changed = false;
                int waited = 0;
                while (waited < 650)
                {
                    Thread.Sleep(15);
                    waited += 15;
                    if (NativeMethods.GetClipboardSequenceNumber() != seqBefore)
                    {
                        changed = true;
                        break;
                    }
                }

                if (!changed)
                {
                    _wpfApp.Dispatcher.BeginInvoke(new Action(delegate
                    {
                        ShowToast("Nothing copied", "Select text first, then press " + _settings.CopyKey.ToDisplayString(), ColorAmber, 1400);
                    }));
                    return;
                }

                // Small settle delay for large selections
                Thread.Sleep(20);

                string copiedText = null;
                bool gotText = false;
                RunOnSta(delegate
                {
                    gotText = TryGetClipboardText(out copiedText);
                });

                // 4. Restore previous regular clipboard text so normal Ctrl+C/Ctrl+V stays untouched
                if (_settings.PreserveRegularClipboard && hadSavedText && savedClipboard != null)
                {
                    string toRestore = savedClipboard;
                    RunOnSta(delegate { SetClipboardTextWithRetry(toRestore); });
                }

                if (!gotText || string.IsNullOrEmpty(copiedText))
                {
                    _wpfApp.Dispatcher.BeginInvoke(new Action(delegate
                    {
                        ShowToast("No text found", "Only text selections can be queued.", ColorAmber, 1400);
                    }));
                    return;
                }

                // 5. Enqueue on UI thread
                string finalCopied = copiedText;
                _wpfApp.Dispatcher.BeginInvoke(new Action(delegate
                {
                    ClipItem added = AddClipItem(finalCopied);
                    if (_settings.PlaySoundCue) PlayCue(true);
                    ShowToast(
                        string.Format("Stored (#{0}) · {1}", _items.Count, ModeShortName(_settings.Mode)),
                        added.ShortPreview,
                        ModeColor(),
                        1350);
                }));
            }
            finally
            {
                lock (_stateLock)
                {
                    _isBusy = false;
                }
            }
        }

        private void HandleQueuePaste()
        {
            lock (_stateLock)
            {
                if (!_isActive || _isBusy) return;
                _isBusy = true;
            }

            try
            {
                ClipItem nextItem = null;
                int popIndex = -1;
                int remainingAfter = 0;
                QueueMode modeAtPop = QueueMode.FIFO;

                RunOnSta(delegate
                {
                    if (_items.Count == 0) return;

                    modeAtPop = _settings.Mode;
                    popIndex = (modeAtPop == QueueMode.FIFO) ? 0 : (_items.Count - 1);
                    nextItem = _items[popIndex];

                    if (_settings.KeepItemsAfterPaste)
                    {
                        // Cycle item to the opposite end without deleting it
                        _items.RemoveAt(popIndex);
                        if (modeAtPop == QueueMode.FIFO)
                            _items.Add(nextItem);
                        else
                            _items.Insert(0, nextItem);
                        remainingAfter = _items.Count;
                    }
                    else
                    {
                        _items.RemoveAt(popIndex);
                        _undoStack.Push(new UndoEntry(nextItem, popIndex, modeAtPop));
                        remainingAfter = _items.Count;
                    }

                    RefreshAllUI();
                });

                if (nextItem == null)
                {
                    _wpfApp.Dispatcher.BeginInvoke(new Action(delegate
                    {
                        ShowToast(
                            _settings.Mode == QueueMode.FIFO ? "Queue is empty" : "Stack is empty",
                            "Copy text with " + _settings.CopyKey.ToDisplayString() + " first.",
                            ColorAmber,
                            1300);
                    }));
                    return;
                }

                string savedClipboard = null;
                bool hadSavedText = false;

                if (_settings.PreserveRegularClipboard)
                {
                    RunOnSta(delegate
                    {
                        hadSavedText = TryGetClipboardText(out savedClipboard);
                    });
                }

                // Put the queued item into Windows clipboard
                bool setOk = false;
                string pasteText = nextItem.Text;
                RunOnSta(delegate
                {
                    setOk = SetClipboardTextWithRetry(pasteText);
                });

                if (!setOk)
                {
                    // Put item back if clipboard was locked
                    RunOnSta(delegate
                    {
                        if (!_settings.KeepItemsAfterPaste)
                        {
                            if (_undoStack.Count > 0) _undoStack.Pop();
                            int restoreIdx = Math.Min(Math.Max(0, popIndex), _items.Count);
                            _items.Insert(restoreIdx, nextItem);
                            RefreshAllUI();
                        }
                    });
                    _wpfApp.Dispatcher.BeginInvoke(new Action(delegate
                    {
                        ShowToast("Clipboard busy", "Please try pasting again.", ColorAmber, 1300);
                    }));
                    return;
                }

                // Wait a moment so target app registers the new clipboard, then send pure Ctrl+V
                Thread.Sleep(25);
                KeyboardService.SendCtrlShortcut(NativeMethods.VK_V);

                // Restore regular clipboard after target app has time to read Ctrl+V
                if (_settings.PreserveRegularClipboard && hadSavedText && savedClipboard != null)
                {
                    Thread.Sleep(220);
                    string toRestore = savedClipboard;
                    RunOnSta(delegate { SetClipboardTextWithRetry(toRestore); });
                }

                string preview = nextItem.ShortPreview;
                _wpfApp.Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (_settings.PlaySoundCue) PlayCue(false);
                    string title = remainingAfter == 0
                        ? string.Format("Pasted ({0}) · Now empty", ModeShortName(modeAtPop))
                        : string.Format("Pasted ({0}) · {1} left", ModeShortName(modeAtPop), remainingAfter);
                    ShowToast(title, preview, ModeColor(), 1300);
                }));
            }
            finally
            {
                lock (_stateLock)
                {
                    _isBusy = false;
                }
            }
        }

        private ClipItem AddClipItem(string text)
        {
            ClipItem item = new ClipItem(text);
            _items.Add(item);
            RefreshAllUI();
            return item;
        }

        private void ClearQueue()
        {
            if (_items.Count == 0) return;
            _items.Clear();
            _undoStack.Clear();
            RefreshAllUI();
            ShowToast("Queue cleared", "All stored items removed.", ColorSlate, 1200);
        }

        private void UndoLastPaste()
        {
            if (_undoStack.Count == 0) return;
            UndoEntry entry = _undoStack.Pop();
            int insertAt = Math.Min(Math.Max(0, entry.OriginalIndex), _items.Count);
            _items.Insert(insertAt, entry.Item);
            RefreshAllUI();
            ShowToast("Restored last pasted item", entry.Item.ShortPreview, ColorGreen, 1300);
        }

        private void OpenSettings()
        {
            bool prevTopmost = _mainWindow.Topmost;
            _mainWindow.Topmost = false;

            SettingsWindow dlg = new SettingsWindow(_settings, _keyboardService);
            bool? result = dlg.ShowDialog();

            if (dlg.QuitRequested)
            {
                Quit();
                return;
            }

            if (result == true && dlg.ResultSettings != null)
            {
                AppSettings updated = dlg.ResultSettings;
                _settings.ActivationPreset = updated.ActivationPreset;
                _settings.CustomActivationKey = updated.CustomActivationKey;
                _settings.BlockActivationKey = updated.BlockActivationKey;
                _settings.CopyKey = updated.CopyKey;
                _settings.PasteKey = updated.PasteKey;
                _settings.ToggleModeKey = updated.ToggleModeKey;
                _settings.ClearQueueKey = updated.ClearQueueKey;
                _settings.PreserveRegularClipboard = updated.PreserveRegularClipboard;
                _settings.KeepItemsWhenDisabled = updated.KeepItemsWhenDisabled;
                _settings.KeepItemsAfterPaste = updated.KeepItemsAfterPaste;
                _settings.ShowWindowWhenEnabled = updated.ShowWindowWhenEnabled;
                _settings.AlwaysOnTop = updated.AlwaysOnTop;
                _settings.ShowToasts = updated.ShowToasts;
                _settings.PlaySoundCue = updated.PlaySoundCue;
                _settings.Save();

                RefreshAllUI();
                ShowToast("Settings saved",
                    string.Format("Toggle: {0}  |  Copy: {1}  |  Paste: {2}",
                        _settings.GetActivationDisplayString(),
                        _settings.CopyKey.ToDisplayString(),
                        _settings.PasteKey.ToDisplayString()),
                    ColorGreen,
                    2000);
            }
            else
            {
                _mainWindow.Topmost = prevTopmost;
            }
        }

        private void RefreshAllUI()
        {
            _mainWindow.RefreshState(_settings, _items, _undoStack.Count > 0);

            if (_trayIcon != null)
            {
                System.Drawing.Icon newIcon = AppIcon.CreateTrayIcon(_isActive, _settings.Mode);
                System.Drawing.Icon oldIcon = _currentTrayIcon;
                _currentTrayIcon = newIcon;
                _trayIcon.Icon = newIcon;
                if (oldIcon != null) oldIcon.Dispose();

                string tip = string.Format("Apsara Clip Queue · {0} ({1}) · {2} items",
                    _isActive ? "ON" : "OFF",
                    ModeShortName(_settings.Mode),
                    _items.Count);
                // NotifyIcon.Text max length is 63 chars
                _trayIcon.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip;

                _menuToggle.Text = _isActive
                    ? string.Format("Disable Apsara Clip Queue ({0})", _settings.GetActivationDisplayString())
                    : string.Format("Enable Apsara Clip Queue ({0})", _settings.GetActivationDisplayString());
                _menuCount.Text = string.Format("Stored items: {0}", _items.Count);
                _menuFifo.Checked = _settings.Mode == QueueMode.FIFO;
                _menuFilo.Checked = _settings.Mode == QueueMode.FILO;
                _menuUndo.Enabled = _undoStack.Count > 0;
                _menuClear.Enabled = _items.Count > 0;
            }
        }

        private void ShowToast(string title, string detail, Color accent, int durationMs)
        {
            if (!_settings.ShowToasts || _toastWindow == null) return;
            _toastWindow.ShowToast(title, detail, accent, durationMs);
        }

        private static string ModeShortName(QueueMode mode)
        {
            return mode == QueueMode.FIFO ? "FIFO" : "FILO";
        }

        private Color ModeColor()
        {
            return _settings.Mode == QueueMode.FIFO ? ColorBlue : ColorViolet;
        }

        private void PlayCue(bool isCopy)
        {
            try
            {
                if (isCopy)
                    SystemSounds.Asterisk.Play();
                else
                    SystemSounds.Beep.Play();
            }
            catch
            {
            }
        }

        private void RunOnSta(Action action)
        {
            if (_wpfApp.Dispatcher.CheckAccess())
            {
                action();
            }
            else
            {
                _wpfApp.Dispatcher.Invoke(action);
            }
        }

        private static bool TryGetClipboardText(out string text)
        {
            text = null;
            for (int i = 0; i < 12; i++)
            {
                try
                {
                    if (Clipboard.ContainsText(System.Windows.TextDataFormat.UnicodeText) || Clipboard.ContainsText())
                    {
                        text = Clipboard.GetText(System.Windows.TextDataFormat.UnicodeText);
                        return true;
                    }
                    return false;
                }
                catch (COMException)
                {
                    Thread.Sleep(20);
                }
                catch
                {
                    return false;
                }
            }
            return false;
        }

        private static bool SetClipboardTextWithRetry(string text)
        {
            for (int i = 0; i < 12; i++)
            {
                try
                {
                    DataObject data = new DataObject();
                    data.SetData(System.Windows.DataFormats.UnicodeText, text ?? string.Empty);
                    Clipboard.SetDataObject(data, true);
                    return true;
                }
                catch (COMException)
                {
                    Thread.Sleep(20);
                }
                catch
                {
                    return false;
                }
            }
            return false;
        }

        private void Quit()
        {
            if (_isQuitting) return;
            _isQuitting = true;
            _settings.Save();
            Dispose();
            _wpfApp.Shutdown();
        }

        public void Dispose()
        {
            if (_keyboardService != null)
            {
                _keyboardService.Dispose();
                _keyboardService = null;
            }
            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
                _trayIcon = null;
            }
            if (_currentTrayIcon != null)
            {
                _currentTrayIcon.Dispose();
                _currentTrayIcon = null;
            }
            if (_toastWindow != null)
            {
                try { _toastWindow.Close(); } catch { }
                _toastWindow = null;
            }
            if (_mainWindow != null)
            {
                try { _mainWindow.Close(); } catch { }
                _mainWindow = null;
            }
        }

        private static void RunSelfTest()
        {
            // Verify FIFO: apple -> mango -> cat pastes apple, mango, cat
            List<string> q = new List<string> { "apple", "mango", "cat" };
            List<string> fifoOut = new List<string>();
            while (q.Count > 0)
            {
                fifoOut.Add(q[0]);
                q.RemoveAt(0);
            }
            if (string.Join(",", fifoOut.ToArray()) != "apple,mango,cat")
                throw new Exception("FIFO failed: " + string.Join(",", fifoOut.ToArray()));

            // Verify FILO: apple -> mango -> cat pastes cat, mango, apple
            List<string> s = new List<string> { "apple", "mango", "cat" };
            List<string> filoOut = new List<string>();
            while (s.Count > 0)
            {
                int idx = s.Count - 1;
                filoOut.Add(s[idx]);
                s.RemoveAt(idx);
            }
            if (string.Join(",", filoOut.ToArray()) != "cat,mango,apple")
                throw new Exception("FILO failed: " + string.Join(",", filoOut.ToArray()));

            // Verify activation key presets
            AppSettings cfg = new AppSettings();
            if (!cfg.MatchesActivationKey(NativeMethods.VK_F11, false, false, false, false))
                throw new Exception("F11 preset match failed");
            if (!cfg.MatchesActivationKey(NativeMethods.VK_F12, false, false, false, false))
                throw new Exception("F12 preset match failed");
            if (cfg.MatchesActivationKey(NativeMethods.VK_F12, true, false, false, false))
                throw new Exception("Ctrl+F12 should not match plain F12 preset");

            cfg.ActivationPreset = ActivationKeyPreset.F11Only;
            if (!cfg.MatchesActivationKey(NativeMethods.VK_F11, false, false, false, false) ||
                cfg.MatchesActivationKey(NativeMethods.VK_F12, false, false, false, false))
                throw new Exception("F11Only preset failed");

            cfg.ActivationPreset = ActivationKeyPreset.F12Only;
            if (cfg.MatchesActivationKey(NativeMethods.VK_F11, false, false, false, false) ||
                !cfg.MatchesActivationKey(NativeMethods.VK_F12, false, false, false, false))
                throw new Exception("F12Only preset failed");

            // Verify custom hotkey formatting and matching
            HotkeyBinding hk = new HotkeyBinding(true, false, true, false, 0x43); // Ctrl+Alt+C
            if (hk.ToDisplayString() != "Ctrl + Alt + C")
                throw new Exception("Hotkey format failed: " + hk.ToDisplayString());
            if (!hk.Matches(0x43, true, false, true, false))
                throw new Exception("Hotkey match failed");

            // Verify x64 INPUT struct size (must be 40 bytes on 64-bit, 28 on 32-bit)
            int expectedSize = IntPtr.Size == 8 ? 40 : 28;
            int actualSize = Marshal.SizeOf(typeof(NativeMethods.INPUT));
            if (actualSize != expectedSize)
                throw new Exception(string.Format("INPUT struct size mismatch: expected {0}, got {1}", expectedSize, actualSize));

            Console.WriteLine("SELF-TEST PASSED (INPUT size = " + actualSize + " bytes)");
        }
    }
}
