using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Ink;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using WF = System.Windows.Forms;

namespace INSpencil
{
    public enum Tool { Cursor, Pen, Highlighter, Eraser, Text, Line, Arrow, Rectangle, Ellipse, Cloud }

    public enum Board { None, White, Black }

    public interface IUndo
    {
        void Undo();
        void Redo();
    }

    /// <summary>App state: current tool, colours, sizes, boards, undo history and all overlays.</summary>
    public class Session
    {
        public readonly Settings S;
        public readonly List<Overlay> Overlays = new List<Overlay>();
        public ToolbarWindow Toolbar;
        public TrayIcon Tray;
        public HotkeyManager Hotkeys;
        readonly DispatcherTimer watchdog;
        CursorHalo halo;

        public Tool Tool { get; private set; } = Tool.Cursor;
        public Board Board { get; private set; } = Board.None;
        public bool InkHidden { get; private set; }
        public bool Ghost { get; private set; }

        /// <summary>True while code changes strokes that must not go into the undo history.</summary>
        public bool Suppress;

        readonly Stack<IUndo> undo = new Stack<IUndo>();
        readonly Stack<IUndo> redo = new Stack<IUndo>();

        public event Action Changed;

        public static readonly Color[] Palette =
        {
            Color.FromRgb(0x00, 0x00, 0x00), Color.FromRgb(0x5A, 0x5A, 0x5A), Color.FromRgb(0xC8, 0xC8, 0xC8), Color.FromRgb(0xFF, 0xFF, 0xFF),
            Color.FromRgb(0xE8, 0x11, 0x23), Color.FromRgb(0xF7, 0x63, 0x0C), Color.FromRgb(0xFF, 0xD5, 0x00), Color.FromRgb(0x8E, 0x56, 0x2E),
            Color.FromRgb(0x6C, 0xCB, 0x5F), Color.FromRgb(0x10, 0x7C, 0x10), Color.FromRgb(0x00, 0xB7, 0xC3), Color.FromRgb(0x4C, 0xC2, 0xFF),
            Color.FromRgb(0x00, 0x78, 0xD4), Color.FromRgb(0x1F, 0x3C, 0x88), Color.FromRgb(0x87, 0x64, 0xB8), Color.FromRgb(0xE3, 0x00, 0x8C),
        };

        public static readonly int[] PenSizes = { 2, 4, 8, 14 };
        public static readonly int[] HighlighterSizes = { 12, 20, 32, 48 };
        public static readonly int[] TextSizes = { 16, 24, 36, 56 };

        public Session(Settings settings)
        {
            S = settings;
            // While drawing, keep the toolbar above the drawing layer so you can always reach it
            watchdog = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
            watchdog.Tick += (o, e) => RaiseUi();
        }

        public static bool IsShape(Tool t)
        {
            return t == Tool.Line || t == Tool.Arrow || t == Tool.Rectangle || t == Tool.Ellipse || t == Tool.Cloud;
        }

        public static bool IsDrawing(Tool t)
        {
            return t != Tool.Cursor;
        }

        public Tool LastShape
        {
            get
            {
                Tool t;
                return Enum.TryParse(S.Shape, true, out t) && IsShape(t) ? t : Tool.Arrow;
            }
        }

        public Color CurrentColor
        {
            get { return Tool == Tool.Highlighter ? S.HighlighterColor : S.PenColor; }
        }

        public int[] CurrentSizes
        {
            get { return Tool == Tool.Highlighter ? HighlighterSizes : Tool == Tool.Text ? TextSizes : PenSizes; }
        }

        public int CurrentSize
        {
            get { return Tool == Tool.Highlighter ? S.HighlighterSize : Tool == Tool.Text ? S.TextSize : S.PenSize; }
        }

        public DrawingAttributes PenAttributes()
        {
            return new DrawingAttributes
            {
                Color = S.PenColor,
                Width = S.PenSize,
                Height = S.PenSize,
                FitToCurve = true,
                IgnorePressure = false,
                StylusTip = StylusTip.Ellipse,
            };
        }

        public DrawingAttributes HighlighterAttributes()
        {
            return new DrawingAttributes
            {
                Color = S.HighlighterColor,
                Width = Math.Max(2, S.HighlighterSize * 0.35),
                Height = S.HighlighterSize,
                IsHighlighter = true,
                FitToCurve = true,
                IgnorePressure = true,
                StylusTip = StylusTip.Rectangle,
            };
        }

        public DrawingAttributes ShapeAttributes()
        {
            return new DrawingAttributes
            {
                Color = S.PenColor,
                Width = S.PenSize,
                Height = S.PenSize,
                FitToCurve = false,
                IgnorePressure = true,
                StylusTip = StylusTip.Ellipse,
            };
        }

        void RaiseChanged()
        {
            Changed?.Invoke();
        }

        // ---------------------------------------------------------------- overlays
        public void SyncOverlays()
        {
            WF.Screen[] screens = WF.Screen.AllScreens;
            for (int i = 0; i < screens.Length; i++)
            {
                if (i < Overlays.Count)
                    Overlays[i].PlaceOnScreen(screens[i]);
                else
                {
                    var o = new Overlay(this, screens[i]);
                    Overlays.Add(o);
                    o.Show();
                }
            }
            while (Overlays.Count > screens.Length)
            {
                Overlay o = Overlays[Overlays.Count - 1];
                Overlays.RemoveAt(Overlays.Count - 1);
                o.Close();
            }
            foreach (Overlay o in Overlays)
            {
                o.ApplyTool();
                o.ApplyBoard();
                o.ApplyInkHidden();
            }
            RaiseUi();
        }

        /// <summary>Keep the toolbar and the cursor circle above the overlays.</summary>
        public void RaiseUi()
        {
            if (Toolbar != null && Toolbar.IsVisible)
                Native.RaiseTopmost(new WindowInteropHelper(Toolbar).Handle);
            if (halo != null && halo.IsVisible)
                Native.RaiseTopmost(new WindowInteropHelper(halo).Handle);
        }

        // ------------------------------------------------------------------- tools
        public void SetTool(Tool t)
        {
            foreach (Overlay o in Overlays)
                o.CommitText();
            Tool = t;
            if (IsShape(t))
                S.Shape = t.ToString();
            if (t == Tool.Cursor && Board != Board.None)
            {
                // a solid board would hide your apps while your clicks go to them
                Board = Board.None;
                foreach (Overlay o in Overlays)
                    o.ApplyBoard();
            }
            if (IsDrawing(t) && InkHidden)
                SetInkHidden(false);
            foreach (Overlay o in Overlays)
                o.ApplyTool();
            UpdateSafety();
            RaiseUi();
            RaiseChanged();
        }

        /// <summary>Escape hotkey and toolbar watchdog are on only while a drawing tool is active.</summary>
        void UpdateSafety()
        {
            bool drawing = IsDrawing(Tool);
            Hotkeys?.SetEscape(drawing);
            if (drawing) watchdog.Start(); else watchdog.Stop();
        }

        /// <summary>Escape: cancel the text you type, else go back to the cursor.</summary>
        public void Escape()
        {
            if (Screenshot.CancelActive())
                return;
            foreach (Overlay o in Overlays)
                if (o.IsEditingText)
                {
                    o.CancelText();
                    return;
                }
            SetTool(Tool.Cursor);
        }

        public void SetColor(Color c)
        {
            if (Tool == Tool.Highlighter)
                S.HighlighterColor = c;
            else
                S.PenColor = c;
            if (Tool == Tool.Cursor || Tool == Tool.Eraser)
                Tool = Tool.Pen;
            foreach (Overlay o in Overlays)
                o.ApplyTool();
            UpdateSafety();
            S.Save();
            RaiseUi();
            RaiseChanged();
        }

        public void SetSize(int size)
        {
            if (Tool == Tool.Highlighter)
                S.HighlighterSize = size;
            else if (Tool == Tool.Text)
                S.TextSize = size;
            else
                S.PenSize = size;
            if (Tool == Tool.Cursor || Tool == Tool.Eraser)
                Tool = Tool.Pen;
            foreach (Overlay o in Overlays)
                o.ApplyTool();
            UpdateSafety();
            S.Save();
            RaiseUi();
            RaiseChanged();
        }

        // -------------------------------------------------------------- undo/redo
        public bool CanUndo { get { return undo.Count > 0; } }
        public bool CanRedo { get { return redo.Count > 0; } }

        public void Record(IUndo u)
        {
            if (Suppress || u == null)
                return;
            undo.Push(u);
            redo.Clear();
            RaiseChanged();
        }

        public void Undo()
        {
            foreach (Overlay o in Overlays)
                o.CommitText();
            if (undo.Count == 0)
                return;
            IUndo u = undo.Pop();
            Suppress = true;
            try { u.Undo(); } finally { Suppress = false; }
            redo.Push(u);
            RaiseChanged();
        }

        public void Redo()
        {
            foreach (Overlay o in Overlays)
                o.CommitText();
            if (redo.Count == 0)
                return;
            IUndo u = redo.Pop();
            Suppress = true;
            try { u.Redo(); } finally { Suppress = false; }
            undo.Push(u);
            RaiseChanged();
        }

        public void Clear()
        {
            var parts = new List<IUndo>();
            foreach (Overlay o in Overlays)
            {
                IUndo u = o.ClearAll();
                if (u != null)
                    parts.Add(u);
            }
            if (parts.Count > 0)
                Record(new CompositeUndo(parts));
            RaiseChanged();
        }

        // ------------------------------------------------------- boards and views
        public void SetBoard(Board b)
        {
            Board = (Board == b) ? Board.None : b;
            foreach (Overlay o in Overlays)
                o.ApplyBoard();
            if (Board != Board.None && Tool == Tool.Cursor)
            {
                SetTool(Tool.Pen);
                return;
            }
            RaiseUi();
            RaiseChanged();
        }

        public void SetInkHidden(bool hidden)
        {
            InkHidden = hidden;
            if (hidden)
                foreach (Overlay o in Overlays)
                    o.CommitText();
            foreach (Overlay o in Overlays)
                o.ApplyInkHidden();
            RaiseChanged();
        }

        public void SetGhost(bool on)
        {
            Ghost = on;
            if (Toolbar != null)
            {
                if (on)
                {
                    Toolbar.ClosePopups();
                    Toolbar.Hide();
                    Tray?.Balloon("Toolbar hidden. Press " + S.HotkeyFor("Ghost") + " or double click the tray icon to show it.");
                }
                else
                {
                    Toolbar.Show();
                    RaiseUi();
                }
            }
            RaiseChanged();
        }

        public void SetCursorHighlight(bool on)
        {
            S.CursorHighlight = on;
            if (on)
            {
                if (halo == null)
                    halo = new CursorHalo(S.HaloColor, S.HaloSize);
                halo.Start();
            }
            else if (halo != null)
                halo.Stop();
            S.Save();
            RaiseChanged();
        }

        public void SetDark(bool dark)
        {
            S.Dark = dark;
            Theme.Apply(dark);
            S.Save();
            RaiseChanged();
        }

        public void HideUiForCapture(bool hide)
        {
            if (Toolbar != null && !Ghost)
            {
                if (hide) { Toolbar.ClosePopups(); Toolbar.Hide(); }
                else { Toolbar.Show(); }
            }
            if (halo != null && S.CursorHighlight)
            {
                if (hide) halo.Stop();
                else halo.Start();
            }
            if (!hide)
                RaiseUi();
        }

        /// <summary>Run an action by name (hotkeys and menus).</summary>
        public void RunAction(string action)
        {
            Tool t;
            if (Enum.TryParse(action, true, out t))
            {
                // Same key again on a drawing tool returns to the cursor (Epic Pen style toggle)
                SetTool(Tool == t && t != Tool.Cursor ? Tool.Cursor : t);
                return;
            }
            switch (action)
            {
                case "Escape": Escape(); break;
                case "Undo": Undo(); break;
                case "Redo": Redo(); break;
                case "Clear": Clear(); break;
                case "HideInk": SetInkHidden(!InkHidden); break;
                case "Ghost": SetGhost(!Ghost); break;
                case "CursorHighlight": SetCursorHighlight(!S.CursorHighlight); break;
                case "Whiteboard": SetBoard(Board.White); break;
                case "Blackboard": SetBoard(Board.Black); break;
                case "Screenshot": Screenshot.Take(this); break;
                case "ScreenshotArea": Screenshot.TakeArea(this); break;
            }
        }

        public void Exit()
        {
            foreach (Overlay o in Overlays)
                o.CommitText();
            S.Save();
            Application.Current.Shutdown();
        }
    }

    public class CompositeUndo : IUndo
    {
        readonly List<IUndo> parts;
        public CompositeUndo(List<IUndo> p) { parts = p; }
        public void Undo() { for (int i = parts.Count - 1; i >= 0; i--) parts[i].Undo(); }
        public void Redo() { foreach (IUndo u in parts) u.Redo(); }
    }
}
