using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using WF = System.Windows.Forms;

namespace INSpencil
{
    /// <summary>
    /// Transparent full screen window on one monitor. It holds the ink, shapes and text.
    /// In cursor mode it is click through, so the apps under it work and the ink stays visible.
    /// </summary>
    public class Overlay : Window
    {
        static readonly Brush HitBrush = MakeHitBrush();   // alpha 1: invisible, but catches the mouse
        static readonly Brush WhiteBoardBrush = Brushes.White;
        static readonly Brush BlackBoardBrush = new SolidColorBrush(Color.FromRgb(0x1E, 0x1E, 0x1E));

        readonly Session session;
        WF.Screen screen;
        IntPtr hwnd;

        public readonly InkCanvas Ink;
        readonly Rectangle boardRect;
        readonly Rectangle flashRect;

        // shapes
        bool shaping;
        Point shapeStart;
        StrokeCollection preview;

        // text
        TextBox editor;
        TextBlock editingOriginal;

        static Brush MakeHitBrush()
        {
            var b = new SolidColorBrush(Color.FromArgb(1, 255, 255, 255));
            b.Freeze();
            return b;
        }

        public Overlay(Session s, WF.Screen sc)
        {
            session = s;
            screen = sc;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ShowActivated = false;
            ResizeMode = ResizeMode.NoResize;
            Title = "INSpencil overlay";
            // first guess in DIPs; the real position is set in physical pixels when the handle exists
            Left = sc.Bounds.Left;
            Top = sc.Bounds.Top;
            Width = sc.Bounds.Width;
            Height = sc.Bounds.Height;

            var grid = new Grid();
            boardRect = new Rectangle { IsHitTestVisible = false };
            Ink = new InkCanvas
            {
                Background = Brushes.Transparent,
                EditingMode = InkCanvasEditingMode.None,
                UseCustomCursor = true,
                Cursor = Cursors.Arrow,
            };
            flashRect = new Rectangle { Fill = Brushes.White, Opacity = 0, IsHitTestVisible = false };
            grid.Children.Add(boardRect);
            grid.Children.Add(Ink);
            grid.Children.Add(flashRect);
            Content = grid;

            Ink.Strokes.StrokesChanged += OnStrokesChanged;
            Ink.PreviewMouseLeftButtonDown += OnMouseDown;
            Ink.PreviewMouseMove += OnMouseMove;
            Ink.PreviewMouseLeftButtonUp += OnMouseUp;
            // safety: a right click always returns to the cursor
            Ink.PreviewMouseRightButtonDown += (o, e) =>
            {
                e.Handled = true;
                if (editor != null)
                    CommitText();
                session.SetTool(Tool.Cursor);
            };

            SourceInitialized += (o, e) =>
            {
                hwnd = new WindowInteropHelper(this).Handle;
                Native.SetExFlag(hwnd, Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE, true);
                // WPF resizes the window itself after a DPI change; put it back on its monitor
                HwndSource.FromHwnd(hwnd)?.AddHook((IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled) =>
                {
                    if (msg == 0x02E0)   // WM_DPICHANGED
                        Dispatcher.BeginInvoke(new Action(() => PlaceOnScreen(screen)));
                    return IntPtr.Zero;
                });
                PlaceOnScreen(screen);
                ApplyTool();
            };
        }

        public void PlaceOnScreen(WF.Screen sc)
        {
            screen = sc;
            if (hwnd == IntPtr.Zero)
                return;
            var b = sc.Bounds;
            Native.SetWindowPos(hwnd, Native.HWND_TOPMOST, b.Left, b.Top, b.Width, b.Height, Native.SWP_NOACTIVATE);
        }

        // ------------------------------------------------------------------ modes
        public void ApplyTool()
        {
            Tool t = session.Tool;
            bool cursor = t == Tool.Cursor;
            Native.SetExFlag(hwnd, Native.WS_EX_TRANSPARENT, cursor);
            Ink.Background = cursor ? Brushes.Transparent : HitBrush;
            Ink.IsHitTestVisible = !cursor;

            if (t != Tool.Text)
                CommitText();
            else if (editor != null)
                StyleEditor(editor);

            switch (t)
            {
                case Tool.Pen:
                    Ink.EditingMode = InkCanvasEditingMode.Ink;
                    Ink.DefaultDrawingAttributes = session.PenAttributes();
                    Ink.UseCustomCursor = true;
                    Ink.Cursor = Cursors.Pen;
                    break;
                case Tool.Highlighter:
                    Ink.EditingMode = InkCanvasEditingMode.Ink;
                    Ink.DefaultDrawingAttributes = session.HighlighterAttributes();
                    Ink.UseCustomCursor = true;
                    Ink.Cursor = Cursors.Pen;
                    break;
                case Tool.Eraser:
                    Ink.EditingMode = InkCanvasEditingMode.EraseByStroke;
                    Ink.UseCustomCursor = false;
                    break;
                case Tool.Text:
                    Ink.EditingMode = InkCanvasEditingMode.None;
                    Ink.UseCustomCursor = true;
                    Ink.Cursor = Cursors.IBeam;
                    break;
                case Tool.Cursor:
                    Ink.EditingMode = InkCanvasEditingMode.None;
                    Ink.UseCustomCursor = true;
                    Ink.Cursor = Cursors.Arrow;
                    break;
                default: // shapes
                    Ink.EditingMode = InkCanvasEditingMode.None;
                    Ink.UseCustomCursor = true;
                    Ink.Cursor = Cursors.Cross;
                    break;
            }
        }

        public void ApplyBoard()
        {
            switch (session.Board)
            {
                case Board.White: boardRect.Fill = WhiteBoardBrush; break;
                case Board.Black: boardRect.Fill = BlackBoardBrush; break;
                default: boardRect.Fill = null; break;
            }
        }

        /// <summary>Short white flash: the screenshot was taken.</summary>
        public void Flash()
        {
            var a = new DoubleAnimation(0.55, 0, TimeSpan.FromMilliseconds(350)) { EasingFunction = new QuadraticEase() };
            flashRect.BeginAnimation(OpacityProperty, a);
        }

        public void ApplyInkHidden()
        {
            Ink.Visibility = session.InkHidden ? Visibility.Hidden : Visibility.Visible;
        }

        // --------------------------------------------------------- stroke history
        void OnStrokesChanged(object sender, StrokeCollectionChangedEventArgs e)
        {
            if (session.Suppress)
                return;
            session.Record(new StrokeUndo(this, new StrokeCollection(e.Added), new StrokeCollection(e.Removed)));
        }

        public void AddStrokes(StrokeCollection sc)
        {
            foreach (Stroke s in sc)
                if (!Ink.Strokes.Contains(s))
                    Ink.Strokes.Add(s);
        }

        public void RemoveStrokes(StrokeCollection sc)
        {
            foreach (Stroke s in sc)
                if (Ink.Strokes.Contains(s))
                    Ink.Strokes.Remove(s);
        }

        public IUndo ClearAll()
        {
            CommitText();
            var strokes = new StrokeCollection(Ink.Strokes);
            var elements = Ink.Children.OfType<UIElement>().ToList();
            if (strokes.Count == 0 && elements.Count == 0)
                return null;
            session.Suppress = true;
            try
            {
                Ink.Strokes.Clear();
                Ink.Children.Clear();
            }
            finally { session.Suppress = false; }
            return new ClearUndo(this, strokes, elements);
        }

        // ------------------------------------------------------------------ mouse
        void OnMouseDown(object sender, MouseButtonEventArgs e)
        {
            Tool t = session.Tool;
            Point p = e.GetPosition(Ink);
            if (t == Tool.Eraser)
            {
                EraseTextAt(p);
                return;   // the InkCanvas erases strokes
            }
            if (t == Tool.Text)
            {
                e.Handled = true;
                if (editor != null)
                {
                    // a click outside the box ends the text
                    if (!IsInside(editor, p))
                        CommitText();
                    else
                        e.Handled = false;
                    return;
                }
                TextBlock hit = TextAt(p);
                if (hit != null)
                    BeginEdit(hit);
                else
                    BeginNew(p);
                return;
            }
            if (Session.IsShape(t))
            {
                e.Handled = true;
                shaping = true;
                shapeStart = p;
                preview = null;
                Ink.CaptureMouse();
            }
        }

        void OnMouseMove(object sender, MouseEventArgs e)
        {
            if (session.Tool == Tool.Eraser && e.LeftButton == MouseButtonState.Pressed)
            {
                EraseTextAt(e.GetPosition(Ink));
                return;
            }
            if (!shaping)
                return;
            e.Handled = true;
            ReplacePreview(BuildShape(session.Tool, shapeStart, e.GetPosition(Ink), Native.IsShiftDown()));
        }

        void OnMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (!shaping)
                return;
            e.Handled = true;
            shaping = false;
            Ink.ReleaseMouseCapture();
            Point end = e.GetPosition(Ink);
            StrokeCollection final = BuildShape(session.Tool, shapeStart, end, Native.IsShiftDown());
            ReplacePreview(null);
            if ((end - shapeStart).Length >= 3 && final != null)
                Ink.Strokes.Add(final);   // recorded as one undo step
        }

        void ReplacePreview(StrokeCollection sc)
        {
            session.Suppress = true;
            try
            {
                if (preview != null)
                    RemoveStrokes(preview);
                preview = sc;
                if (sc != null)
                    Ink.Strokes.Add(sc);
            }
            finally { session.Suppress = false; }
        }

        // ----------------------------------------------------------------- shapes
        StrokeCollection BuildShape(Tool t, Point a, Point b, bool constrain)
        {
            DrawingAttributes da = session.ShapeAttributes();
            var sc = new StrokeCollection();
            if (constrain)
                b = Constrain(t, a, b);
            switch (t)
            {
                case Tool.Line:
                    sc.Add(Poly(da, a, b));
                    break;
                case Tool.Arrow:
                    sc.Add(Poly(da, a, b));
                    Vector v = b - a;
                    if (v.Length >= 1)
                    {
                        double len = Math.Max(12, da.Width * 4);
                        double ang = Math.Atan2(v.Y, v.X);
                        const double wing = 0.45;
                        Point p1 = new Point(b.X - len * Math.Cos(ang - wing), b.Y - len * Math.Sin(ang - wing));
                        Point p2 = new Point(b.X - len * Math.Cos(ang + wing), b.Y - len * Math.Sin(ang + wing));
                        sc.Add(Poly(da, p1, b, p2));
                    }
                    break;
                case Tool.Rectangle:
                    {
                        double x0 = Math.Min(a.X, b.X), x1 = Math.Max(a.X, b.X), y0 = Math.Min(a.Y, b.Y), y1 = Math.Max(a.Y, b.Y);
                        sc.Add(Poly(da, new Point(x0, y0), new Point(x1, y0), new Point(x1, y1), new Point(x0, y1), new Point(x0, y0)));
                    }
                    break;
                case Tool.Ellipse:
                    {
                        double cx = (a.X + b.X) / 2, cy = (a.Y + b.Y) / 2;
                        double rx = Math.Abs(b.X - a.X) / 2, ry = Math.Abs(b.Y - a.Y) / 2;
                        const int n = 72;
                        var pts = new Point[n + 1];
                        for (int i = 0; i <= n; i++)
                        {
                            double th = 2 * Math.PI * i / n;
                            pts[i] = new Point(cx + rx * Math.Cos(th), cy + ry * Math.Sin(th));
                        }
                        sc.Add(Poly(da, pts));
                    }
                    break;
                case Tool.Cloud:
                    {
                        double x0 = Math.Min(a.X, b.X), x1 = Math.Max(a.X, b.X), y0 = Math.Min(a.Y, b.Y), y1 = Math.Max(a.Y, b.Y);
                        if (x1 - x0 < 2 || y1 - y0 < 2)
                            return null;
                        sc.Add(Poly(da, CloudPoints(x0, y0, x1, y1, Math.Max(24, da.Width * 8))));
                    }
                    break;
                default:
                    return null;
            }
            return sc;
        }

        /// <summary>Revision cloud: outward circular scallops along the edges of a rectangle (Revit style).</summary>
        static Point[] CloudPoints(double x0, double y0, double x1, double y1, double scallop)
        {
            var corners = new[] { new Point(x0, y0), new Point(x1, y0), new Point(x1, y1), new Point(x0, y1) };
            var pts = new List<Point>();
            const int steps = 12;        // points per scallop
            const double sagitta = 0.32; // arc height as a part of the chord
            for (int e = 0; e < 4; e++)
            {
                Point p0 = corners[e], p1 = corners[(e + 1) % 4];
                Vector edge = p1 - p0;
                double len = edge.Length;
                int n = Math.Max(1, (int)Math.Round(len / scallop));
                Vector u = edge / len;
                Vector nrm = new Vector(u.Y, -u.X);   // clockwise on screen: this side is outside
                double chord = len / n;
                double h = chord * sagitta;
                double r = (chord * chord / 4 + h * h) / (2 * h);
                double half = Math.Asin(Math.Min(1.0, chord / 2 / r));
                for (int i = 0; i < n; i++)
                {
                    Point mid = p0 + u * (chord * (i + 0.5));
                    Point c = mid - nrm * (r - h);
                    for (int k = 0; k <= steps; k++)
                    {
                        if (k == 0 && pts.Count > 0)
                            continue;   // no double points at the joints
                        double f = -half + 2 * half * k / steps;
                        pts.Add(c + r * (nrm * Math.Cos(f) + u * Math.Sin(f)));
                    }
                }
            }
            return pts.ToArray();
        }

        static Point Constrain(Tool t, Point a, Point b)
        {
            Vector v = b - a;
            if (t == Tool.Rectangle || t == Tool.Ellipse || t == Tool.Cloud)
            {
                double d = Math.Max(Math.Abs(v.X), Math.Abs(v.Y));
                return new Point(a.X + Math.Sign(v.X) * d, a.Y + Math.Sign(v.Y) * d);
            }
            // lines and arrows: snap to 45 degrees
            double ang = Math.Round(Math.Atan2(v.Y, v.X) / (Math.PI / 4)) * (Math.PI / 4);
            double len = v.Length;
            return new Point(a.X + len * Math.Cos(ang), a.Y + len * Math.Sin(ang));
        }

        static Stroke Poly(DrawingAttributes da, params Point[] pts)
        {
            var spc = new StylusPointCollection();
            foreach (Point p in pts)
                spc.Add(new StylusPoint(p.X, p.Y));
            return new Stroke(spc, da.Clone());
        }

        // ------------------------------------------------------------------- text
        static bool IsInside(FrameworkElement el, Point p)
        {
            double x = InkCanvas.GetLeft(el), y = InkCanvas.GetTop(el);
            return p.X >= x && p.X <= x + el.ActualWidth && p.Y >= y && p.Y <= y + el.ActualHeight;
        }

        TextBlock TextAt(Point p)
        {
            for (int i = Ink.Children.Count - 1; i >= 0; i--)
            {
                var tb = Ink.Children[i] as TextBlock;
                if (tb != null && tb.Visibility == Visibility.Visible && IsInside(tb, p))
                    return tb;
            }
            return null;
        }

        void EraseTextAt(Point p)
        {
            TextBlock tb = TextAt(p);
            if (tb == null)
                return;
            Ink.Children.Remove(tb);
            session.Record(new ElementUndo(this, null, tb));
        }

        void StyleEditor(TextBox tb)
        {
            var brush = new SolidColorBrush(session.S.PenColor);
            tb.Foreground = brush;
            tb.CaretBrush = brush;
            tb.FontSize = session.S.TextSize;
        }

        TextBox MakeEditor()
        {
            var tb = new TextBox
            {
                Background = HitBrush,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(2, 0, 2, 0),
                FontFamily = new FontFamily("Segoe UI"),
                FontWeight = FontWeights.SemiBold,
                AcceptsReturn = true,
                TextWrapping = TextWrapping.NoWrap,
                MinWidth = 40,
            };
            tb.SetResourceReference(Control.BorderBrushProperty, "AccentBrush");
            StyleEditor(tb);
            tb.PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape)
                {
                    CancelText();
                    e.Handled = true;
                }
                else if (e.Key == Key.Enter && (Keyboard.Modifiers & ModifierKeys.Shift) == 0)
                {
                    CommitText();
                    e.Handled = true;
                }
            };
            tb.LostKeyboardFocus += (s, e) => CommitText();
            return tb;
        }

        void BeginNew(Point p)
        {
            editor = MakeEditor();
            InkCanvas.SetLeft(editor, p.X - 5);
            InkCanvas.SetTop(editor, p.Y - session.S.TextSize * 0.7);
            Ink.Children.Add(editor);
            FocusEditor();
        }

        void BeginEdit(TextBlock tb)
        {
            editingOriginal = tb;
            editor = MakeEditor();
            editor.Text = tb.Text;
            editor.Foreground = tb.Foreground;
            editor.CaretBrush = tb.Foreground;
            editor.FontSize = tb.FontSize;
            InkCanvas.SetLeft(editor, InkCanvas.GetLeft(tb));
            InkCanvas.SetTop(editor, InkCanvas.GetTop(tb));
            tb.Visibility = Visibility.Hidden;
            Ink.Children.Add(editor);
            FocusEditor();
            editor.CaretIndex = editor.Text.Length;
        }

        void FocusEditor()
        {
            // the overlay must take the keyboard while you type
            Native.SetExFlag(hwnd, Native.WS_EX_NOACTIVATE, false);
            Activate();
            editor.Focus();
            Keyboard.Focus(editor);
        }

        void ReleaseKeyboard()
        {
            Native.SetExFlag(hwnd, Native.WS_EX_NOACTIVATE, true);
            session.RaiseUi();
        }

        public void CommitText()
        {
            if (editor == null)
                return;
            TextBox ed = editor;
            editor = null;
            TextBlock orig = editingOriginal;
            editingOriginal = null;
            string text = ed.Text ?? "";
            double x = InkCanvas.GetLeft(ed), y = InkCanvas.GetTop(ed);
            Ink.Children.Remove(ed);
            ReleaseKeyboard();

            bool empty = string.IsNullOrWhiteSpace(text);
            if (orig != null)
            {
                orig.Visibility = Visibility.Visible;
                if (empty)
                {
                    Ink.Children.Remove(orig);
                    session.Record(new ElementUndo(this, null, orig));
                }
                else if (text != orig.Text)
                {
                    session.Record(new TextEditUndo(orig, orig.Text, text));
                    orig.Text = text;
                }
                return;
            }
            if (empty)
                return;
            var block = new TextBlock
            {
                Text = text,
                Foreground = ed.Foreground,
                FontFamily = ed.FontFamily,
                FontWeight = ed.FontWeight,
                FontSize = ed.FontSize,
                // border 1 + padding 2 + text box inner margin 2, so the text does not move
                Padding = new Thickness(5, 1, 5, 1),
            };
            InkCanvas.SetLeft(block, x);
            InkCanvas.SetTop(block, y);
            Ink.Children.Add(block);
            session.Record(new ElementUndo(this, block, null));
        }

        public bool IsEditingText { get { return editor != null; } }

        public void CancelText()
        {
            if (editor == null)
                return;
            TextBox ed = editor;
            editor = null;
            Ink.Children.Remove(ed);
            if (editingOriginal != null)
            {
                editingOriginal.Visibility = Visibility.Visible;
                editingOriginal = null;
            }
            ReleaseKeyboard();
        }
    }

    // ------------------------------------------------------------- undo records
    class StrokeUndo : IUndo
    {
        readonly Overlay o;
        readonly StrokeCollection added, removed;
        public StrokeUndo(Overlay overlay, StrokeCollection a, StrokeCollection r) { o = overlay; added = a; removed = r; }
        public void Undo() { o.RemoveStrokes(added); o.AddStrokes(removed); }
        public void Redo() { o.RemoveStrokes(removed); o.AddStrokes(added); }
    }

    class ElementUndo : IUndo
    {
        readonly Overlay o;
        readonly UIElement added, removed;
        public ElementUndo(Overlay overlay, UIElement a, UIElement r) { o = overlay; added = a; removed = r; }
        public void Undo()
        {
            if (added != null) o.Ink.Children.Remove(added);
            if (removed != null && !o.Ink.Children.Contains(removed)) o.Ink.Children.Add(removed);
        }
        public void Redo()
        {
            if (removed != null) o.Ink.Children.Remove(removed);
            if (added != null && !o.Ink.Children.Contains(added)) o.Ink.Children.Add(added);
        }
    }

    class TextEditUndo : IUndo
    {
        readonly TextBlock tb;
        readonly string before, after;
        public TextEditUndo(TextBlock block, string b, string a) { tb = block; before = b; after = a; }
        public void Undo() { tb.Text = before; }
        public void Redo() { tb.Text = after; }
    }

    class ClearUndo : IUndo
    {
        readonly Overlay o;
        readonly StrokeCollection strokes;
        readonly List<UIElement> elements;
        public ClearUndo(Overlay overlay, StrokeCollection s, List<UIElement> e) { o = overlay; strokes = s; elements = e; }
        public void Undo()
        {
            o.AddStrokes(strokes);
            foreach (UIElement el in elements)
                if (!o.Ink.Children.Contains(el))
                    o.Ink.Children.Add(el);
        }
        public void Redo()
        {
            o.RemoveStrokes(strokes);
            foreach (UIElement el in elements)
                o.Ink.Children.Remove(el);
        }
    }
}
