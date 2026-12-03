// INStools Ink: Epic Pen style behaviour, kept in one file so upstream ppInk merges stay simple.
//
//  * Quick keys: Windows hotkeys (default Ctrl + Alt + key) that work at all times, also in
//    pointer mode while you use the desktop. Set them in hotkeys.ini (QuickKey_<Action> = ...,
//    or None to turn one off).
//  * Ghost mode: hides the toolbar completely. You work with hotkeys only.
//  * Highlighted cursor: a coloured circle that follows the mouse pointer.
//    config.ini: Cursor_Highlight = True/False, Cursor_Highlight_Color = R,G,B, Cursor_Highlight_Size = px
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace gInk
{
    public static class QuickKeys
    {
        public const int FirstId = 100;   // ids 0 and 1 are used by ppInk

        public static bool Ghost;
        public static bool CursorHighlight;
        public static Color HaloColor = Color.FromArgb(255, 255, 200, 0);
        public static int HaloSize = 64;

        static readonly string[] Actions =
        {
            "Pen1", "Pen2", "Pen3", "Pen4", "Pen5",
            "Pointer", "Eraser", "Undo", "Clear", "InkVisible", "Ghost", "CursorHighlight"
        };
        static readonly string[] Defaults =
        {
            "Ctrl + Alt + D1", "Ctrl + Alt + D2", "Ctrl + Alt + D3", "Ctrl + Alt + D4", "Ctrl + Alt + D5",
            "Ctrl + Alt + P", "Ctrl + Alt + E", "Ctrl + Alt + Z", "Ctrl + Alt + C", "Ctrl + Alt + V", "Ctrl + Alt + H", "Ctrl + Alt + L"
        };
        static readonly Hotkey[] QKeys = new Hotkey[Actions.Length];

        static Root root;
        static CursorHalo halo;
        static MenuItem ghostItem, haloItem;

        /// <summary>Read quick keys (hotkeys.ini) and cursor highlight settings (config.ini).</summary>
        public static void Load(Root r)
        {
            root = r;
            for (int i = 0; i < Actions.Length; i++)
            {
                QKeys[i] = new Hotkey();
                QKeys[i].Parse(Defaults[i]);
            }
            ReadIni(Program.RunningFolder + "hotkeys.ini", (name, value) =>
            {
                if (!name.StartsWith("QUICKKEY_"))
                    return;
                int i = Array.FindIndex(Actions, a => a.ToUpperInvariant() == name.Substring(9));
                if (i >= 0)
                    QKeys[i].Parse(value);
            });
            ReadIni(Program.RunningFolder + "config.ini", (name, value) =>
            {
                switch (name)
                {
                    case "CURSOR_HIGHLIGHT":
                        CursorHighlight = value.Equals("true", StringComparison.OrdinalIgnoreCase);
                        break;
                    case "CURSOR_HIGHLIGHT_COLOR":
                        string[] t = value.Split(',');
                        int cr, cg, cb;
                        if (t.Length >= 3 && int.TryParse(t[0].Trim(), out cr) && int.TryParse(t[1].Trim(), out cg) && int.TryParse(t[2].Trim(), out cb))
                            HaloColor = Color.FromArgb(255, Clamp(cr), Clamp(cg), Clamp(cb));
                        break;
                    case "CURSOR_HIGHLIGHT_SIZE":
                        int s;
                        if (int.TryParse(value, out s))
                            HaloSize = Math.Max(16, Math.Min(256, s));
                        break;
                }
            });
            if (CursorHighlight)
                SetCursorHighlight(true);
        }

        static int Clamp(int v) { return Math.Max(0, Math.Min(255, v)); }

        static void ReadIni(string file, Action<string, string> handle)
        {
            if (!File.Exists(file))
                return;
            try
            {
                foreach (string line in File.ReadAllLines(file))
                {
                    string l = line.Trim();
                    if (l.Length == 0 || "#;[%'/!-".IndexOf(l[0]) >= 0 || !l.Contains("="))
                        continue;
                    int eq = l.IndexOf('=');
                    handle(l.Substring(0, eq).Trim().ToUpperInvariant(), l.Substring(eq + 1).Trim());
                }
            }
            catch { }
        }

        public static string KeyText(string action)
        {
            int i = Array.IndexOf(Actions, action);
            return i >= 0 && QKeys[i] != null ? QKeys[i].ToStringInvariant() : "";
        }

        /// <summary>Register the quick keys with Windows. A key that another app owns is skipped.</summary>
        public static void Register()
        {
            for (int i = 0; i < Actions.Length; i++)
            {
                Hotkey k = QKeys[i];
                if (k == null || k.Key <= 0)
                    continue;
                int mod = 0x4000;                 // MOD_NOREPEAT
                if (k.Alt) mod |= 0x1;
                if (k.Control) mod |= 0x2;
                if (k.Shift) mod |= 0x4;
                if (k.Win) mod |= 0x8;
                try { RegisterHotKey(IntPtr.Zero, FirstId + i, mod, k.Key); } catch { }
            }
        }

        public static void Unregister()
        {
            for (int i = 0; i < Actions.Length; i++)
                try { UnregisterHotKey(IntPtr.Zero, FirstId + i); } catch { }
        }

        /// <summary>Run the action for a WM_HOTKEY id. Returns false when the id is not a quick key.</summary>
        public static bool Handle(int id)
        {
            int i = id - FirstId;
            if (i < 0 || i >= Actions.Length || root == null)
                return false;
            string action = Actions[i];
            try
            {
                if (action == "CursorHighlight")
                {
                    SetCursorHighlight(!CursorHighlight);
                    return true;
                }
                bool inking = root.FormCollection != null && root.FormCollection.Visible;
                if (action == "Ghost")
                {
                    if (inking)
                        SetGhost(!Ghost);
                    return true;
                }
                if (!inking)
                {
                    if (action == "Undo" || action == "Clear" || action == "InkVisible" || action == "Pointer")
                        return true;              // nothing to do when not inking
                    root.StartInk();
                }
                root.FormCollection.QuickAction(action);
            }
            catch { }
            return true;
        }

        // ------------------------------------------------------------ ghost mode
        public static void SetGhost(bool on)
        {
            Ghost = on;
            if (ghostItem != null)
                ghostItem.Checked = on;
            FormCollection fc = root?.FormCollection;
            if (fc == null)
                return;
            fc.gpButtons.Visible = !on;
            if (on)
            {
                root.gpPenWidthVisible = false;
                root.UponSubPanelUpdate = true;
            }
            root.UponButtonsUpdate |= 0x2;
            if (on && fc.Visible)
                root.trayIcon.ShowBalloonTip(2000, "INStools Ink",
                    "Toolbar hidden. Press " + KeyText("Ghost") + " to show it again.", ToolTipIcon.Info);
        }

        // ------------------------------------------------------- cursor highlight
        public static void SetCursorHighlight(bool on)
        {
            CursorHighlight = on;
            if (haloItem != null)
                haloItem.Checked = on;
            if (on)
            {
                if (halo == null || halo.IsDisposed)
                    halo = new CursorHalo(HaloColor, HaloSize);
                halo.Start();
            }
            else if (halo != null)
                halo.Stop();
        }

        // --------------------------------------------------------------- tray menu
        public static void AddTrayItems(ContextMenu menu)
        {
            ghostItem = new MenuItem("Hide toolbar (" + KeyText("Ghost") + ")", (s, e) =>
            {
                if (root?.FormCollection != null && root.FormCollection.Visible)
                    SetGhost(!Ghost);
            });
            ghostItem.Checked = Ghost;
            haloItem = new MenuItem("Highlight cursor (" + KeyText("CursorHighlight") + ")", (s, e) => SetCursorHighlight(!CursorHighlight));
            haloItem.Checked = CursorHighlight;
            menu.MenuItems.Add("-");
            menu.MenuItems.Add(ghostItem);
            menu.MenuItems.Add(haloItem);
        }

        [DllImport("user32.dll")]
        static extern bool RegisterHotKey(IntPtr hWnd, int id, int fsModifiers, int vk);
        [DllImport("user32.dll")]
        static extern bool UnregisterHotKey(IntPtr hWnd, int id);
    }

    /// <summary>Quick key actions. They run the same code as the toolbar buttons.</summary>
    public partial class FormCollection
    {
        public void QuickAction(string action)
        {
            if (action.StartsWith("Pen"))
            {
                int n = int.Parse(action.Substring(3));         // 1 based, counts enabled pens only
                int found = 0;
                for (int p = 0; p < Root.MaxDisplayedPens; p++)
                {
                    if (!Root.PenEnabled[p])
                        continue;
                    if (++found == n)
                    {
                        MouseTimeDown = DateTime.Now;
                        btColor_Click(btPen[p], null);
                        return;
                    }
                }
                return;
            }
            switch (action)
            {
                case "Pointer":
                    MouseTimeDown = DateTime.Now;
                    btPointer_Click(btPointer, null);
                    break;
                case "Eraser":
                    btEraser_Click(null, null);
                    break;
                case "Undo":
                    btUndo_Click(null, null);
                    break;
                case "Clear":
                    MouseTimeDown = DateTime.Now;
                    btClear_Click(btClear, null);
                    break;
                case "InkVisible":
                    btInkVisible_Click(null, null);
                    break;
            }
        }
    }

    /// <summary>Click through, always on top circle that follows the mouse pointer.</summary>
    public class CursorHalo : Form
    {
        readonly Timer timer = new Timer { Interval = 15 };
        readonly Color color;
        readonly int d;
        Point last = new Point(int.MinValue, int.MinValue);

        public CursorHalo(Color c, int size)
        {
            color = c;
            d = size;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            Size = new Size(d, d);
            timer.Tick += (s, e) => Follow();
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x80000 | 0x20 | 0x80 | 0x8000000 | 0x8;   // LAYERED, TRANSPARENT, TOOLWINDOW, NOACTIVATE, TOPMOST
                return cp;
            }
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        public void Start()
        {
            if (!Visible)
            {
                Show();
                Render();
            }
            last = new Point(int.MinValue, int.MinValue);
            Follow();
            timer.Start();
        }

        public void Stop()
        {
            timer.Stop();
            Hide();
        }

        void Follow()
        {
            Point p = Cursor.Position;
            if (p == last)
                return;
            last = p;
            SetWindowPos(Handle, (IntPtr)(-1), p.X - d / 2, p.Y - d / 2, 0, 0, 0x0001 | 0x0010);   // TOPMOST, NOSIZE | NOACTIVATE
        }

        void Render()
        {
            using (Bitmap bmp = new Bitmap(d, d, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);
                    float w = Math.Max(2f, d / 20f);
                    RectangleF r = new RectangleF(w, w, d - 2 * w - 1, d - 2 * w - 1);
                    using (SolidBrush fill = new SolidBrush(Color.FromArgb(70, color)))
                        g.FillEllipse(fill, r);
                    using (Pen ring = new Pen(Color.FromArgb(210, color), w))
                        g.DrawEllipse(ring, r);
                }
                IntPtr screenDc = GetDC(IntPtr.Zero);
                IntPtr memDc = CreateCompatibleDC(screenDc);
                IntPtr hBmp = bmp.GetHbitmap(Color.FromArgb(0));
                IntPtr old = SelectObject(memDc, hBmp);
                try
                {
                    SIZE size = new SIZE { cx = d, cy = d };
                    POINT src = new POINT { x = 0, y = 0 };
                    POINT pos = new POINT { x = Left, y = Top };
                    BLENDFUNCTION blend = new BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = 255, AlphaFormat = 1 };
                    UpdateLayeredWindow(Handle, screenDc, ref pos, ref size, memDc, ref src, 0, ref blend, 2);
                }
                finally
                {
                    SelectObject(memDc, old);
                    DeleteObject(hBmp);
                    DeleteDC(memDc);
                    ReleaseDC(IntPtr.Zero, screenDc);
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                timer.Dispose();
            base.Dispose(disposing);
        }

        [StructLayout(LayoutKind.Sequential)] struct POINT { public int x, y; }
        [StructLayout(LayoutKind.Sequential)] struct SIZE { public int cx, cy; }
        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        struct BLENDFUNCTION { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }

        [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize, IntPtr hdcSrc, ref POINT pprSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hWnd);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr hDC);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr hdc);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr hDC, IntPtr hObject);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr hObject);
    }
}
