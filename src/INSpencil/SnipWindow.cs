using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using SD = System.Drawing;
using WF = System.Windows.Forms;

namespace INSpencil
{
    /// <summary>
    /// Area selection for a screenshot (like the Snipping Tool). Shows the frozen picture of one monitor,
    /// dimmed, and a clear rectangle where you drag. Escape or right click cancels.
    /// </summary>
    public class SnipWindow : Window
    {
        readonly WF.Screen screen;
        IntPtr hwnd;
        readonly Path dim;
        readonly Rectangle frame;
        Point start;
        bool dragging;

        /// <summary>Selected area in physical screen pixels, or null when cancelled.</summary>
        public event Action<SD.Rectangle?> Done;

        public SnipWindow(WF.Screen sc, BitmapSource picture)
        {
            screen = sc;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            Topmost = true;
            ShowInTaskbar = false;
            Title = "INSpencil select area";
            Background = Brushes.Black;
            Cursor = Cursors.Cross;
            Left = sc.Bounds.Left;
            Top = sc.Bounds.Top;
            Width = sc.Bounds.Width;
            Height = sc.Bounds.Height;

            var grid = new Grid();
            grid.Children.Add(new Image { Source = picture, Stretch = Stretch.Fill });
            dim = new Path { Fill = new SolidColorBrush(Color.FromArgb(0x80, 0, 0, 0)), IsHitTestVisible = false };
            grid.Children.Add(dim);
            var canvas = new Canvas { IsHitTestVisible = false };
            frame = new Rectangle
            {
                Stroke = new SolidColorBrush(Color.FromRgb(0x4C, 0xC2, 0xFF)),
                StrokeThickness = 2,
                Visibility = Visibility.Collapsed,
            };
            canvas.Children.Add(frame);
            grid.Children.Add(canvas);
            Content = grid;

            Loaded += (o, e) => UpdateDim(Rect.Empty);
            SizeChanged += (o, e) => UpdateDim(dragging ? Current(Mouse.GetPosition(this)) : Rect.Empty);

            MouseLeftButtonDown += (o, e) =>
            {
                start = e.GetPosition(this);
                dragging = true;
                CaptureMouse();
                UpdateDim(new Rect(start, start));
            };
            MouseMove += (o, e) =>
            {
                if (dragging)
                    UpdateDim(Current(e.GetPosition(this)));
            };
            MouseLeftButtonUp += (o, e) =>
            {
                if (!dragging)
                    return;
                dragging = false;
                ReleaseMouseCapture();
                Rect r = Current(e.GetPosition(this));
                if (r.Width < 4 || r.Height < 4)
                {
                    UpdateDim(Rect.Empty);   // a click without a drag: select again
                    return;
                }
                Done?.Invoke(ToPhysical(r));
            };
            MouseRightButtonDown += (o, e) => Done?.Invoke(null);
            KeyDown += (o, e) =>
            {
                if (e.Key == Key.Escape)
                    Done?.Invoke(null);
            };

            SourceInitialized += (o, e) =>
            {
                hwnd = new WindowInteropHelper(this).Handle;
                Native.SetExFlag(hwnd, Native.WS_EX_TOOLWINDOW, true);
                HwndSource.FromHwnd(hwnd)?.AddHook((IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled) =>
                {
                    if (msg == 0x02E0)   // WM_DPICHANGED: keep the window on its monitor
                        Dispatcher.BeginInvoke(new Action(Place));
                    return IntPtr.Zero;
                });
                Place();
            };
        }

        void Place()
        {
            var b = screen.Bounds;
            Native.SetWindowPos(hwnd, Native.HWND_TOPMOST, b.Left, b.Top, b.Width, b.Height, 0);
        }

        public bool ContainsPhysical(SD.Point p)
        {
            return screen.Bounds.Contains(p);
        }

        Rect Current(Point p)
        {
            double w = ActualWidth, h = ActualHeight;
            p = new Point(Math.Max(0, Math.Min(w, p.X)), Math.Max(0, Math.Min(h, p.Y)));
            return new Rect(start, p);
        }

        void UpdateDim(Rect sel)
        {
            var full = new RectangleGeometry(new Rect(0, 0, ActualWidth, ActualHeight));
            if (sel.IsEmpty)
            {
                dim.Data = full;
                frame.Visibility = Visibility.Collapsed;
                return;
            }
            dim.Data = new CombinedGeometry(GeometryCombineMode.Exclude, full, new RectangleGeometry(sel));
            frame.Visibility = Visibility.Visible;
            Canvas.SetLeft(frame, sel.X);
            Canvas.SetTop(frame, sel.Y);
            frame.Width = sel.Width;
            frame.Height = sel.Height;
        }

        SD.Rectangle ToPhysical(Rect r)
        {
            double sx = 1, sy = 1;
            var src = PresentationSource.FromVisual(this);
            if (src != null && src.CompositionTarget != null)
            {
                sx = src.CompositionTarget.TransformToDevice.M11;
                sy = src.CompositionTarget.TransformToDevice.M22;
            }
            int x0 = (int)Math.Round(r.Left * sx), y0 = (int)Math.Round(r.Top * sy);
            int x1 = (int)Math.Round(r.Right * sx), y1 = (int)Math.Round(r.Bottom * sy);
            return new SD.Rectangle(screen.Bounds.Left + x0, screen.Bounds.Top + y0, x1 - x0, y1 - y0);
        }
    }
}
