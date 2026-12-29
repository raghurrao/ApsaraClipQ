using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace ClipQueue
{
    public class KeyboardService : IDisposable
    {
        private readonly AppSettings _settings;
        private readonly Func<bool> _isActiveProvider;
        private readonly NativeMethods.LowLevelKeyboardProc _proc;
        private readonly HashSet<int> _suppressedDownKeys = new HashSet<int>();
        private readonly HashSet<int> _activationDownKeys = new HashSet<int>();
        private readonly object _keyLock = new object();
        private IntPtr _hookId = IntPtr.Zero;
        private bool _isDisposed;

        public bool PauseHotkeys { get; set; }

        public event Action ActivationTogglePressed;
        public event Action QueueCopyPressed;
        public event Action QueuePastePressed;
        public event Action ToggleModePressed;
        public event Action ClearQueuePressed;

        public KeyboardService(AppSettings settings, Func<bool> isActiveProvider)
        {
            _settings = settings;
            _isActiveProvider = isActiveProvider;
            _proc = HookCallback;
        }

        public void Start()
        {
            if (_hookId != IntPtr.Zero) return;
            using (Process curProcess = Process.GetCurrentProcess())
            using (ProcessModule curModule = curProcess.MainModule)
            {
                IntPtr hMod = NativeMethods.GetModuleHandle(curModule.ModuleName);
                _hookId = NativeMethods.SetWindowsHookEx(NativeMethods.WH_KEYBOARD_LL, _proc, hMod, 0);
            }
        }

        public void Stop()
        {
            if (_hookId != IntPtr.Zero)
            {
                NativeMethods.UnhookWindowsHookEx(_hookId);
                _hookId = IntPtr.Zero;
            }
            lock (_keyLock)
            {
                _suppressedDownKeys.Clear();
                _activationDownKeys.Clear();
            }
        }

        public void Dispose()
        {
            if (_isDisposed) return;
            _isDisposed = true;
            Stop();
        }

        private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && !PauseHotkeys)
            {
                int msg = wParam.ToInt32();
                bool isDown = (msg == NativeMethods.WM_KEYDOWN || msg == NativeMethods.WM_SYSKEYDOWN);
                bool isUp = (msg == NativeMethods.WM_KEYUP || msg == NativeMethods.WM_SYSKEYUP);

                if (isDown || isUp)
                {
                    NativeMethods.KBDLLHOOKSTRUCT hookStruct =
                        (NativeMethods.KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(NativeMethods.KBDLLHOOKSTRUCT));

                    // Ignore our own synthetic keystrokes and any injected events
                    if (hookStruct.dwExtraInfo == NativeMethods.INJECTED_TAG ||
                        (hookStruct.flags & NativeMethods.LLKHF_INJECTED) != 0)
                    {
                        return NativeMethods.CallNextHookEx(_hookId, nCode, wParam, lParam);
                    }

                    int vk = (int)hookStruct.vkCode;

                    if (isUp)
                    {
                        bool wasSuppressed = false;
                        lock (_keyLock)
                        {
                            _activationDownKeys.Remove(vk);
                            if (_suppressedDownKeys.Contains(vk))
                            {
                                _suppressedDownKeys.Remove(vk);
                                wasSuppressed = true;
                            }
                        }
                        if (wasSuppressed)
                        {
                            return (IntPtr)1;
                        }
                        return NativeMethods.CallNextHookEx(_hookId, nCode, wParam, lParam);
                    }

                    // Ignore auto-repeat for keys we already handled on initial keydown
                    lock (_keyLock)
                    {
                        if (_suppressedDownKeys.Contains(vk))
                        {
                            return (IntPtr)1;
                        }
                        if (_activationDownKeys.Contains(vk))
                        {
                            return NativeMethods.CallNextHookEx(_hookId, nCode, wParam, lParam);
                        }
                    }

                    if (!IsModifierKey(vk))
                    {
                        bool ctrl = NativeMethods.IsKeyDown(NativeMethods.VK_CONTROL) ||
                                    NativeMethods.IsKeyDown(NativeMethods.VK_LCONTROL) ||
                                    NativeMethods.IsKeyDown(NativeMethods.VK_RCONTROL);
                        bool shift = NativeMethods.IsKeyDown(NativeMethods.VK_SHIFT) ||
                                     NativeMethods.IsKeyDown(NativeMethods.VK_LSHIFT) ||
                                     NativeMethods.IsKeyDown(NativeMethods.VK_RSHIFT);
                        bool alt = NativeMethods.IsKeyDown(NativeMethods.VK_MENU) ||
                                   NativeMethods.IsKeyDown(NativeMethods.VK_LMENU) ||
                                   NativeMethods.IsKeyDown(NativeMethods.VK_RMENU);
                        bool win = NativeMethods.IsKeyDown(NativeMethods.VK_LWIN) ||
                                   NativeMethods.IsKeyDown(NativeMethods.VK_RWIN);

                        // 1. Activation key (F11 / F12 / custom) ALWAYS listens so user can turn ON/OFF
                        if (_settings.MatchesActivationKey(vk, ctrl, shift, alt, win))
                        {
                            lock (_keyLock) { _activationDownKeys.Add(vk); }
                            RaiseAsync(ActivationTogglePressed);
                            if (_settings.BlockActivationKey)
                            {
                                lock (_keyLock) { _suppressedDownKeys.Add(vk); }
                                return (IntPtr)1;
                            }
                            return NativeMethods.CallNextHookEx(_hookId, nCode, wParam, lParam);
                        }

                        // 2. Custom copy / paste / mode / clear keys ONLY active when clipboard mode is ON
                        bool active = _isActiveProvider != null && _isActiveProvider();
                        if (active)
                        {
                            if (_settings.CopyKey != null && _settings.CopyKey.Matches(vk, ctrl, shift, alt, win))
                            {
                                lock (_keyLock) { _suppressedDownKeys.Add(vk); }
                                RaiseAsync(QueueCopyPressed);
                                return (IntPtr)1;
                            }

                            if (_settings.PasteKey != null && _settings.PasteKey.Matches(vk, ctrl, shift, alt, win))
                            {
                                lock (_keyLock) { _suppressedDownKeys.Add(vk); }
                                RaiseAsync(QueuePastePressed);
                                return (IntPtr)1;
                            }

                            if (_settings.ToggleModeKey != null && !_settings.ToggleModeKey.IsEmpty &&
                                _settings.ToggleModeKey.Matches(vk, ctrl, shift, alt, win))
                            {
                                lock (_keyLock) { _suppressedDownKeys.Add(vk); }
                                RaiseAsync(ToggleModePressed);
                                return (IntPtr)1;
                            }

                            if (_settings.ClearQueueKey != null && !_settings.ClearQueueKey.IsEmpty &&
                                _settings.ClearQueueKey.Matches(vk, ctrl, shift, alt, win))
                            {
                                lock (_keyLock) { _suppressedDownKeys.Add(vk); }
                                RaiseAsync(ClearQueuePressed);
                                return (IntPtr)1;
                            }
                        }
                    }
                }
            }

            return NativeMethods.CallNextHookEx(_hookId, nCode, wParam, lParam);
        }

        private static void RaiseAsync(Action handler)
        {
            if (handler == null) return;
            ThreadPool.QueueUserWorkItem(delegate { handler(); });
        }

        public static bool IsModifierKey(int vk)
        {
            return vk == NativeMethods.VK_SHIFT ||
                   vk == NativeMethods.VK_LSHIFT ||
                   vk == NativeMethods.VK_RSHIFT ||
                   vk == NativeMethods.VK_CONTROL ||
                   vk == NativeMethods.VK_LCONTROL ||
                   vk == NativeMethods.VK_RCONTROL ||
                   vk == NativeMethods.VK_MENU ||
                   vk == NativeMethods.VK_LMENU ||
                   vk == NativeMethods.VK_RMENU ||
                   vk == NativeMethods.VK_LWIN ||
                   vk == NativeMethods.VK_RWIN;
        }

        public static void SendCtrlShortcut(int targetVirtualKey)
        {
            // Release all potentially held modifiers so the target app receives a pure Ctrl+<key>
            List<NativeMethods.INPUT> releaseList = new List<NativeMethods.INPUT>();
            int[] mods = new int[]
            {
                NativeMethods.VK_LSHIFT, NativeMethods.VK_RSHIFT,
                NativeMethods.VK_LMENU, NativeMethods.VK_RMENU,
                NativeMethods.VK_LWIN, NativeMethods.VK_RWIN,
                NativeMethods.VK_LCONTROL, NativeMethods.VK_RCONTROL
            };

            for (int i = 0; i < mods.Length; i++)
            {
                if (NativeMethods.IsKeyDown(mods[i]))
                {
                    releaseList.Add(CreateKeyInput(mods[i], true));
                }
            }

            if (releaseList.Count > 0)
            {
                NativeMethods.INPUT[] relArr = releaseList.ToArray();
                NativeMethods.SendInput((uint)relArr.Length, relArr, Marshal.SizeOf(typeof(NativeMethods.INPUT)));
                Thread.Sleep(20);
            }

            NativeMethods.INPUT[] combo = new NativeMethods.INPUT[4];
            combo[0] = CreateKeyInput(NativeMethods.VK_LCONTROL, false);
            combo[1] = CreateKeyInput(targetVirtualKey, false);
            combo[2] = CreateKeyInput(targetVirtualKey, true);
            combo[3] = CreateKeyInput(NativeMethods.VK_LCONTROL, true);

            NativeMethods.SendInput((uint)combo.Length, combo, Marshal.SizeOf(typeof(NativeMethods.INPUT)));
        }

        private static NativeMethods.INPUT CreateKeyInput(int vk, bool keyUp)
        {
            uint scan = NativeMethods.MapVirtualKey((uint)vk, 0);
            uint flags = keyUp ? NativeMethods.KEYEVENTF_KEYUP : 0;
            if (vk == NativeMethods.VK_RCONTROL || vk == NativeMethods.VK_RMENU ||
                vk == NativeMethods.VK_LWIN || vk == NativeMethods.VK_RWIN)
            {
                flags |= NativeMethods.KEYEVENTF_EXTENDEDKEY;
            }

            NativeMethods.INPUT input = new NativeMethods.INPUT();
            input.type = NativeMethods.INPUT_KEYBOARD;
            input.U.ki.wVk = (ushort)vk;
            input.U.ki.wScan = (ushort)scan;
            input.U.ki.dwFlags = flags;
            input.U.ki.time = 0;
            input.U.ki.dwExtraInfo = NativeMethods.INJECTED_TAG;
            return input;
        }
    }
}
