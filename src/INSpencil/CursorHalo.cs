using System;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace INSpencil
{
    /// <summary>Click through circle that follows the mouse pointer.</summary>
    public class CursorHalo : Window
    {
        readonly DispatcherTimer timer;
        IntPtr hwnd;
        Native.POINT last = new Native.POINT { X = int.MinValue, Y = int.MinValue };

        public CursorHalo(Color c, int size)
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ShowActivated = false;
            ResizeMode = ResizeMode.NoResize;
            IsHitTestVisible = false;
            Width = size;
            Height = size;
            Title = "INSpencil cursor";
            double ring = Math.Max(2, size / 20.0);
            Content = new Ellipse
            {
                Fill = new SolidColorBrush(Color.FromArgb(70, c.R, c.G, c.B)),
                Stroke = new SolidColorBrush(Color.FromArgb(210, c.R, c.G, c.B)),
                StrokeThickness = ring,
                Margin = new Thickness(ring / 2),
            };
            SourceInitialized += (o, e) =>
            {
                hwnd = new WindowInteropHelper(this).Handle;
                Native.SetExFlag(hwnd, Native.WS_EX_TRANSPARENT | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE, true);
            };
            timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(15) };
            timer.Tick += (o, e) => Follow();
        }

        public void Start()
        {
            if (!IsVisible)
                Show();
            last = new Native.POINT { X = int.MinValue, Y = int.MinValue };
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
            if (hwnd == IntPtr.Zero)
                return;
            Native.POINT p;
            if (!Native.GetCursorPos(out p) || (p.X == last.X && p.Y == last.Y))
                return;
            last = p;
            Native.RECT r;
            Native.GetWindowRect(hwnd, out r);
            int w = r.Right - r.Left, h = r.Bottom - r.Top;
            Native.SetWindowPos(hwnd, Native.HWND_TOPMOST, p.X - w / 2, p.Y - h / 2, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
        }
    }
}
