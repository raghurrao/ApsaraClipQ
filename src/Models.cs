using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Input;

namespace ClipQueue
{
    public enum QueueMode
    {
        FIFO = 0, // First In, First Out (Queue)
        FILO = 1  // First In, Last Out (Stack)
    }

    public enum ActivationKeyPreset
    {
        F11OrF12 = 0,
        F11Only = 1,
        F12Only = 2,
        Custom = 3
    }

    public class HotkeyBinding
    {
        public bool Ctrl { get; set; }
        public bool Shift { get; set; }
        public bool Alt { get; set; }
        public bool Win { get; set; }
        public int VirtualKey { get; set; }

        public HotkeyBinding()
        {
        }

        public HotkeyBinding(bool ctrl, bool shift, bool alt, bool win, int virtualKey)
        {
            Ctrl = ctrl;
            Shift = shift;
            Alt = alt;
            Win = win;
            VirtualKey = virtualKey;
        }

        public bool IsEmpty
        {
            get { return VirtualKey <= 0; }
        }

        public HotkeyBinding Clone()
        {
            return new HotkeyBinding(Ctrl, Shift, Alt, Win, VirtualKey);
        }

        public bool Matches(int vk, bool ctrl, bool shift, bool alt, bool win)
        {
            if (VirtualKey <= 0) return false;
            return VirtualKey == vk &&
                   Ctrl == ctrl &&
                   Shift == shift &&
                   Alt == alt &&
                   Win == win;
        }

        public bool EqualsBinding(HotkeyBinding other)
        {
            if (other == null) return false;
            if (IsEmpty && other.IsEmpty) return true;
            return VirtualKey == other.VirtualKey &&
                   Ctrl == other.Ctrl &&
                   Shift == other.Shift &&
                   Alt == other.Alt &&
                   Win == other.Win;
        }

        public string ToDisplayString()
        {
            if (IsEmpty) return "Not set";

            List<string> parts = new List<string>();
            if (Ctrl) parts.Add("Ctrl");
            if (Alt) parts.Add("Alt");
            if (Shift) parts.Add("Shift");
            if (Win) parts.Add("Win");
            parts.Add(FormatVirtualKey(VirtualKey));
            return string.Join(" + ", parts.ToArray());
        }

        public static string FormatVirtualKey(int vk)
        {
            if (vk >= 0x30 && vk <= 0x39) return ((char)vk).ToString();
            if (vk >= 0x41 && vk <= 0x5A) return ((char)vk).ToString();
            if (vk >= 0x70 && vk <= 0x87) return "F" + (vk - 0x6F).ToString();
            if (vk >= 0x60 && vk <= 0x69) return "Num" + (vk - 0x60).ToString();

            switch (vk)
            {
                case 0x20: return "Space";
                case 0x09: return "Tab";
                case 0x0D: return "Enter";
                case 0x1B: return "Esc";
                case 0x08: return "Backspace";
                case 0x2D: return "Insert";
                case 0x2E: return "Delete";
                case 0x24: return "Home";
                case 0x23: return "End";
                case 0x21: return "PageUp";
                case 0x22: return "PageDown";
                case 0x25: return "Left";
                case 0x26: return "Up";
                case 0x27: return "Right";
                case 0x28: return "Down";
                case 0xC0: return "`";
                case 0xBD: return "-";
                case 0xBB: return "=";
                case 0xDB: return "[";
                case 0xDD: return "]";
                case 0xDC: return "\\";
                case 0xBA: return ";";
                case 0xDE: return "'";
                case 0xBC: return ",";
                case 0xBE: return ".";
                case 0xBF: return "/";
                case 0x6A: return "Num*";
                case 0x6B: return "Num+";
                case 0x6D: return "Num-";
                case 0x6E: return "Num.";
                case 0x6F: return "Num/";
                case 0x13: return "Pause";
                case 0x91: return "ScrollLock";
                case 0x2C: return "PrintScreen";
                case 0x14: return "CapsLock";
                default:
                    try
                    {
                        Key k = KeyInterop.KeyFromVirtualKey(vk);
                        if (k != Key.None) return k.ToString();
                    }
                    catch
                    {
                    }
                    return string.Format("VK_0x{0:X2}", vk);
            }
        }
    }

    public class AppSettings
    {
        public ActivationKeyPreset ActivationPreset { get; set; }
        public HotkeyBinding CustomActivationKey { get; set; }
        public bool BlockActivationKey { get; set; }

        public HotkeyBinding CopyKey { get; set; }
        public HotkeyBinding PasteKey { get; set; }
        public HotkeyBinding ToggleModeKey { get; set; }
        public HotkeyBinding ClearQueueKey { get; set; }

        public QueueMode Mode { get; set; }
        public bool PreserveRegularClipboard { get; set; }
        public bool KeepItemsWhenDisabled { get; set; }
        public bool PlaySoundCue { get; set; }
        public bool ShowToasts { get; set; }
        public bool AlwaysOnTop { get; set; }
        public bool ShowWindowWhenEnabled { get; set; }
        public bool KeepItemsAfterPaste { get; set; }

        public double WindowLeft { get; set; }
        public double WindowTop { get; set; }
        public double WindowWidth { get; set; }
        public double WindowHeight { get; set; }

        public AppSettings()
        {
            ActivationPreset = ActivationKeyPreset.F11OrF12;
            CustomActivationKey = new HotkeyBinding(false, false, false, false, 0x7B); // F12
            BlockActivationKey = true;

            CopyKey = new HotkeyBinding(true, true, false, false, 0x43);       // Ctrl + Shift + C
            PasteKey = new HotkeyBinding(true, true, false, false, 0x56);      // Ctrl + Shift + V
            ToggleModeKey = new HotkeyBinding(true, true, false, false, 0x4D); // Ctrl + Shift + M
            ClearQueueKey = new HotkeyBinding(true, true, false, false, 0x58); // Ctrl + Shift + X

            Mode = QueueMode.FIFO;
            PreserveRegularClipboard = true;
            KeepItemsWhenDisabled = true;
            PlaySoundCue = false;
            ShowToasts = true;
            AlwaysOnTop = true;
            ShowWindowWhenEnabled = true;
            KeepItemsAfterPaste = false;

            WindowLeft = -1;
            WindowTop = -1;
            WindowWidth = 392;
            WindowHeight = 560;
        }

        public AppSettings Clone()
        {
            AppSettings copy = new AppSettings();
            copy.ActivationPreset = ActivationPreset;
            copy.CustomActivationKey = CustomActivationKey != null ? CustomActivationKey.Clone() : new HotkeyBinding();
            copy.BlockActivationKey = BlockActivationKey;

            copy.CopyKey = CopyKey != null ? CopyKey.Clone() : new HotkeyBinding();
            copy.PasteKey = PasteKey != null ? PasteKey.Clone() : new HotkeyBinding();
            copy.ToggleModeKey = ToggleModeKey != null ? ToggleModeKey.Clone() : new HotkeyBinding();
            copy.ClearQueueKey = ClearQueueKey != null ? ClearQueueKey.Clone() : new HotkeyBinding();

            copy.Mode = Mode;
            copy.PreserveRegularClipboard = PreserveRegularClipboard;
            copy.KeepItemsWhenDisabled = KeepItemsWhenDisabled;
            copy.PlaySoundCue = PlaySoundCue;
            copy.ShowToasts = ShowToasts;
            copy.AlwaysOnTop = AlwaysOnTop;
            copy.ShowWindowWhenEnabled = ShowWindowWhenEnabled;
            copy.KeepItemsAfterPaste = KeepItemsAfterPaste;

            copy.WindowLeft = WindowLeft;
            copy.WindowTop = WindowTop;
            copy.WindowWidth = WindowWidth;
            copy.WindowHeight = WindowHeight;
            return copy;
        }

        public string GetActivationDisplayString()
        {
            switch (ActivationPreset)
            {
                case ActivationKeyPreset.F11Only: return "F11";
                case ActivationKeyPreset.F12Only: return "F12";
                case ActivationKeyPreset.Custom:
                    return CustomActivationKey != null ? CustomActivationKey.ToDisplayString() : "F12";
                case ActivationKeyPreset.F11OrF12:
                default:
                    return "F11 / F12";
            }
        }

        public bool MatchesActivationKey(int vk, bool ctrl, bool shift, bool alt, bool win)
        {
            switch (ActivationPreset)
            {
                case ActivationKeyPreset.F11Only:
                    return vk == NativeMethods.VK_F11 && !ctrl && !shift && !alt && !win;
                case ActivationKeyPreset.F12Only:
                    return vk == NativeMethods.VK_F12 && !ctrl && !shift && !alt && !win;
                case ActivationKeyPreset.Custom:
                    return CustomActivationKey != null && CustomActivationKey.Matches(vk, ctrl, shift, alt, win);
                case ActivationKeyPreset.F11OrF12:
                default:
                    return (vk == NativeMethods.VK_F11 || vk == NativeMethods.VK_F12) && !ctrl && !shift && !alt && !win;
            }
        }

        public static string SettingsPath
        {
            get
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ApsaraClipQueue");
                return Path.Combine(dir, "settings.json");
            }
        }

        public static AppSettings Load()
        {
            try
            {
                string path = SettingsPath;
                if (!File.Exists(path)) return new AppSettings();

                string json = File.ReadAllText(path, Encoding.UTF8);
                JavaScriptSerializer ser = new JavaScriptSerializer();
                AppSettings loaded = ser.Deserialize<AppSettings>(json);
                if (loaded == null) return new AppSettings();

                if (loaded.CopyKey == null) loaded.CopyKey = new HotkeyBinding(true, true, false, false, 0x43);
                if (loaded.PasteKey == null) loaded.PasteKey = new HotkeyBinding(true, true, false, false, 0x56);
                if (loaded.ToggleModeKey == null) loaded.ToggleModeKey = new HotkeyBinding();
                if (loaded.ClearQueueKey == null) loaded.ClearQueueKey = new HotkeyBinding();
                if (loaded.CustomActivationKey == null) loaded.CustomActivationKey = new HotkeyBinding(false, false, false, false, NativeMethods.VK_F12);
                if (loaded.WindowWidth < 356) loaded.WindowWidth = 392;
                if (loaded.WindowHeight < 380) loaded.WindowHeight = 560;
                return loaded;
            }
            catch
            {
                return new AppSettings();
            }
        }

        public void Save()
        {
            try
            {
                string path = SettingsPath;
                string dir = Path.GetDirectoryName(path);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

                JavaScriptSerializer ser = new JavaScriptSerializer();
                string json = ser.Serialize(this);
                File.WriteAllText(path, json, Encoding.UTF8);
            }
            catch
            {
                // Ignore save errors gracefully
            }
        }
    }

    public class ClipItem
    {
        public string Id { get; set; }
        public string Text { get; set; }
        public DateTime CreatedAt { get; set; }

        public ClipItem(string text)
        {
            Id = Guid.NewGuid().ToString("N");
            Text = text ?? string.Empty;
            CreatedAt = DateTime.Now;
        }

        public string PreviewText
        {
            get
            {
                if (string.IsNullOrEmpty(Text)) return "(empty)";
                string normalized = Text.Replace("\r\n", " ").Replace("\n", " ").Replace("\r", " ").Replace("\t", " ");
                while (normalized.Contains("  "))
                    normalized = normalized.Replace("  ", " ");
                normalized = normalized.Trim();
                if (normalized.Length == 0) return "(whitespace)";
                if (normalized.Length > 140) return normalized.Substring(0, 140) + "...";
                return normalized;
            }
        }

        public string ShortPreview
        {
            get
            {
                string p = PreviewText;
                if (p.Length > 36) return p.Substring(0, 36) + "...";
                return p;
            }
        }

        public string MetaText
        {
            get
            {
                int len = Text != null ? Text.Length : 0;
                int lines = 1;
                if (!string.IsNullOrEmpty(Text))
                {
                    for (int i = 0; i < Text.Length; i++)
                    {
                        if (Text[i] == '\n') lines++;
                    }
                }
                if (lines > 1)
                    return string.Format("{0} chars · {1} lines · {2}", len, lines, CreatedAt.ToString("HH:mm:ss"));
                return string.Format("{0} chars · {1}", len, CreatedAt.ToString("HH:mm:ss"));
            }
        }
    }

    public class UndoEntry
    {
        public ClipItem Item { get; set; }
        public int OriginalIndex { get; set; }
        public QueueMode ModeWhenPopped { get; set; }

        public UndoEntry(ClipItem item, int originalIndex, QueueMode modeWhenPopped)
        {
            Item = item;
            OriginalIndex = originalIndex;
            ModeWhenPopped = modeWhenPopped;
        }
    }
}
