using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using SD = System.Drawing;
using SDI = System.Drawing.Imaging;
using WF = System.Windows.Forms;

namespace INSpencil
{
    /// <summary>Screenshot of all monitors with the ink, saved to the Desktop (or the folder in settings) and copied to the clipboard.</summary>
    public static class Screenshot
    {
        const int SRCCOPY = 0x00CC0020;
        const int CAPTUREBLT = 0x40000000;

        [DllImport("gdi32.dll", SetLastError = true)]
        static extern bool BitBlt(IntPtr hdcDest, int xDest, int yDest, int w, int h, IntPtr hdcSrc, int xSrc, int ySrc, int rop);

        [DllImport("user32.dll")]
        static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll")]
        static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        static bool busy;

        public static string Folder(Settings s)
        {
            string f = s.ScreenshotFolder;
            if (!string.IsNullOrWhiteSpace(f))
            {
                try
                {
                    f = Environment.ExpandEnvironmentVariables(f.Trim().Trim('"'));
                    if (Path.IsPathRooted(f))
                        return f;
                }
                catch { }
            }
            // DesktopDirectory follows OneDrive folder redirection
            return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        }

        static Func<bool> cancelActive;

        /// <summary>Escape while you select an area: cancel it. Returns false when no selection is open.</summary>
        public static bool CancelActive()
        {
            var c = cancelActive;
            return c != null && c();
        }

        class Step { public string Name = "hide toolbar"; }

        /// <summary>Full screenshot: the monitor with the mouse pointer (or all monitors, see settings).</summary>
        public static async void Take(Session session)
        {
            if (busy)
                return;
            busy = true;
            var step = new Step();
            try
            {
                session.HideUiForCapture(true);
                await Task.Delay(250);   // let the toolbar disappear from the screen

                step.Name = "capture";
                // the monitor with the mouse pointer (the toolbar monitor when you click the camera button)
                SD.Rectangle vs = session.S.ScreenshotAllMonitors
                    ? WF.SystemInformation.VirtualScreen
                    : WF.Screen.FromPoint(WF.Cursor.Position).Bounds;
                using (SD.Bitmap bmp = Capture(vs))
                    SaveAndCopy(session, bmp, step);
            }
            catch (Exception ex)
            {
                ReportError(step.Name, ex);
            }
            finally
            {
                session.HideUiForCapture(false);
                busy = false;
            }
        }

        /// <summary>Area screenshot: freeze the screens, drag a rectangle, save that area.</summary>
        public static async void TakeArea(Session session)
        {
            if (busy)
                return;
            busy = true;
            var step = new Step();
            var windows = new List<SnipWindow>();
            try
            {
                session.HideUiForCapture(true);
                await Task.Delay(250);

                step.Name = "capture";
                SD.Rectangle vs = WF.SystemInformation.VirtualScreen;
                using (SD.Bitmap full = Capture(vs))
                {
                    step.Name = "select area";
                    var tcs = new TaskCompletionSource<SD.Rectangle?>();
                    foreach (WF.Screen sc in WF.Screen.AllScreens)
                    {
                        var part = new SD.Rectangle(sc.Bounds.Left - vs.Left, sc.Bounds.Top - vs.Top, sc.Bounds.Width, sc.Bounds.Height);
                        part.Intersect(new SD.Rectangle(0, 0, full.Width, full.Height));
                        if (part.Width <= 0 || part.Height <= 0)
                            continue;
                        BitmapSource picture;
                        using (SD.Bitmap crop = full.Clone(part, full.PixelFormat))
                            picture = ToBitmapSource(crop);
                        var w = new SnipWindow(sc, picture);
                        w.Done += r => tcs.TrySetResult(r);
                        windows.Add(w);
                        w.Show();
                    }
                    cancelActive = () => tcs.TrySetResult(null);
                    SD.Point cursor = WF.Cursor.Position;
                    foreach (SnipWindow w in windows)
                        if (w.ContainsPhysical(cursor))
                            w.Activate();   // so Escape reaches it

                    SD.Rectangle? sel = await tcs.Task;
                    cancelActive = null;
                    foreach (SnipWindow w in windows)
                        w.Close();
                    windows.Clear();
                    if (sel == null)
                        return;

                    step.Name = "crop";
                    SD.Rectangle r = sel.Value;
                    r.Offset(-vs.Left, -vs.Top);
                    r.Intersect(new SD.Rectangle(0, 0, full.Width, full.Height));
                    if (r.Width < 2 || r.Height < 2)
                        return;
                    using (SD.Bitmap area = full.Clone(r, full.PixelFormat))
                        SaveAndCopy(session, area, step);
                }
            }
            catch (Exception ex)
            {
                ReportError(step.Name, ex);
            }
            finally
            {
                cancelActive = null;
                foreach (SnipWindow w in windows)
                    try { w.Close(); } catch { }
                session.HideUiForCapture(false);
                busy = false;
            }
        }

        static void SaveAndCopy(Session session, SD.Bitmap bmp, Step step)
        {
            step.Name = "save";
            string folder = Folder(session.S);
            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, "INSpencil_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png");
            using (var ms = new MemoryStream())
            {
                bmp.Save(ms, SDI.ImageFormat.Png);
                File.WriteAllBytes(file, ms.ToArray());
            }

            step.Name = "clipboard";
            bool copied = CopyToClipboard(bmp);

            foreach (Overlay o in session.Overlays)
                o.Flash();
            session.Tray?.Balloon("Screenshot saved: " + file + (copied ? "\nAlso copied to the clipboard." : "\nThe clipboard was busy, so it was not copied."));
        }

        static void ReportError(string step, Exception ex)
        {
            App.Log(new Exception("Screenshot failed at step: " + step, ex));
            MessageBox.Show("The screenshot failed (" + step + "):\n\n" + ex.Message + "\n\nDetails are in " + Path.Combine(Settings.Folder, "error.log"),
                "INSpencil", MessageBoxButton.OK, MessageBoxImage.Warning, MessageBoxResult.OK, MessageBoxOptions.DefaultDesktopOnly);
        }

        [DllImport("gdi32.dll")]
        static extern bool DeleteObject(IntPtr hObject);

        static BitmapSource ToBitmapSource(SD.Bitmap bmp)
        {
            IntPtr h = bmp.GetHbitmap();
            try
            {
                BitmapSource src = Imaging.CreateBitmapSourceFromHBitmap(h, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                src.Freeze();
                return src;
            }
            finally { DeleteObject(h); }
        }

        /// <summary>BitBlt from the screen. Graphics.CopyFromScreen does not accept CAPTUREBLT in .NET Framework.</summary>
        static SD.Bitmap Capture(SD.Rectangle vs)
        {
            var bmp = new SD.Bitmap(vs.Width, vs.Height, SDI.PixelFormat.Format32bppArgb);
            IntPtr screenDc = GetDC(IntPtr.Zero);
            try
            {
                using (SD.Graphics g = SD.Graphics.FromImage(bmp))
                {
                    IntPtr dest = g.GetHdc();
                    try
                    {
                        if (!BitBlt(dest, 0, 0, vs.Width, vs.Height, screenDc, vs.Left, vs.Top, SRCCOPY | CAPTUREBLT))
                            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
                    }
                    finally { g.ReleaseHdc(dest); }
                }
            }
            catch
            {
                bmp.Dispose();
                throw;
            }
            finally
            {
                ReleaseDC(IntPtr.Zero, screenDc);
            }
            return bmp;
        }

        /// <summary>Another app can hold the clipboard for a moment, so try a few times.</summary>
        static bool CopyToClipboard(SD.Bitmap bmp)
        {
            for (int i = 0; i < 5; i++)
            {
                try
                {
                    WF.Clipboard.SetImage(bmp);
                    return true;
                }
                catch (ExternalException)
                {
                    Thread.Sleep(100);
                }
            }
            return false;
        }

        public static void OpenFolder(Settings s)
        {
            try
            {
                string folder = Folder(s);
                Directory.CreateDirectory(folder);
                Process.Start("explorer.exe", "\"" + folder + "\"");
            }
            catch { }
        }
    }
}
