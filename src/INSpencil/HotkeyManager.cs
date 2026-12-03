using System;
using System.Collections.Generic;
using System.Windows.Input;
using System.Windows.Interop;

namespace INSpencil
{
    /// <summary>Global hotkeys. They work in every app, also in cursor mode.</summary>
    public sealed class HotkeyManager : IDisposable
    {
        readonly HwndSource source;
        readonly Action<string> handler;
        readonly Dictionary<int, string> ids = new Dictionary<int, string>();
        public readonly List<string> Failed = new List<string>();

        public HotkeyManager(Action<string> onHotkey)
        {
            handler = onHotkey;
            var p = new HwndSourceParameters("INSpencil hotkeys")
            {
                Width = 0,
                Height = 0,
                WindowStyle = 0,
                ParentWindow = new IntPtr(-3),   // HWND_MESSAGE: message only window
            };
            source = new HwndSource(p);
            source.AddHook(WndProc);
        }

        public void Register(IEnumerable<KeyValuePair<string, string>> keys)
        {
            UnregisterAll();
            Failed.Clear();
            int id = 1;
            foreach (var kv in keys)
            {
                int mod, vk;
                if (TryParse(kv.Value, out mod, out vk))
                {
                    if (Native.RegisterHotKey(source.Handle, id, mod | Native.MOD_NOREPEAT, vk))
                        ids[id] = kv.Key;
                    else
                        Failed.Add(kv.Key + " (" + kv.Value + ")");
                }
                id++;
            }
        }

        const int EscapeId = 999;
        bool escapeOn;

        /// <summary>While a drawing tool is active, Escape is a global hotkey that returns to the cursor.</summary>
        public void SetEscape(bool on)
        {
            if (on == escapeOn)
                return;
            if (on)
            {
                if (Native.RegisterHotKey(source.Handle, EscapeId, Native.MOD_NOREPEAT, 0x1B))
                {
                    ids[EscapeId] = "Escape";
                    escapeOn = true;
                }
            }
            else
            {
                Native.UnregisterHotKey(source.Handle, EscapeId);
                ids.Remove(EscapeId);
                escapeOn = false;
            }
        }

        public void UnregisterAll()
        {
            foreach (int id in ids.Keys)
                Native.UnregisterHotKey(source.Handle, id);
            ids.Clear();
            escapeOn = false;
        }

        IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == Native.WM_HOTKEY)
            {
                string action;
                if (ids.TryGetValue(wParam.ToInt32(), out action))
                {
                    handled = true;
                    try { handler(action); } catch { }
                }
            }
            return IntPtr.Zero;
        }

        /// <summary>Parse text like "Ctrl+Alt+2" or "Ctrl+Shift+F9". "None" or empty gives false.</summary>
        public static bool TryParse(string text, out int mod, out int vk)
        {
            mod = 0;
            vk = 0;
            if (string.IsNullOrWhiteSpace(text) || text.Trim().Equals("None", StringComparison.OrdinalIgnoreCase))
                return false;
            Key key = Key.None;
            foreach (string raw in text.Split('+'))
            {
                string t = raw.Trim();
                if (t.Length == 0)
                    continue;
                string u = t.ToUpperInvariant();
                if (u == "CTRL" || u == "CONTROL") mod |= Native.MOD_CONTROL;
                else if (u == "ALT") mod |= Native.MOD_ALT;
                else if (u == "SHIFT") mod |= Native.MOD_SHIFT;
                else if (u == "WIN" || u == "WINDOWS") mod |= Native.MOD_WIN;
                else
                {
                    if (t.Length == 1 && char.IsDigit(t[0]))
                        t = "D" + t;
                    if (!Enum.TryParse(t, true, out key))
                        return false;
                }
            }
            if (key == Key.None)
                return false;
            vk = KeyInterop.VirtualKeyFromKey(key);
            return vk != 0;
        }

        public void Dispose()
        {
            UnregisterAll();
            source.RemoveHook(WndProc);
            source.Dispose();
        }
    }
}
