using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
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

        public static async void Take(Session session)
        {
            if (busy)
                return;
            busy = true;
            string step = "hide toolbar";
            try
            {
                session.HideUiForCapture(true);
                await Task.Delay(250);   // let the toolbar disappear from the screen

                step = "capture";
                // the monitor with the mouse pointer (the toolbar monitor when you click the camera button)
                SD.Rectangle vs = session.S.ScreenshotAllMonitors
                    ? WF.SystemInformation.VirtualScreen
                    : WF.Screen.FromPoint(WF.Cursor.Position).Bounds;
                using (SD.Bitmap bmp = Capture(vs))
                {
                    step = "save";
                    string folder = Folder(session.S);
                    Directory.CreateDirectory(folder);
                    string file = Path.Combine(folder, "INSpencil_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png");
                    using (var ms = new MemoryStream())
                    {
                        bmp.Save(ms, SDI.ImageFormat.Png);
                        File.WriteAllBytes(file, ms.ToArray());
                    }

                    step = "clipboard";
                    bool copied = CopyToClipboard(bmp);

                    foreach (Overlay o in session.Overlays)
                        o.Flash();
                    session.Tray?.Balloon("Screenshot saved: " + file + (copied ? "\nAlso copied to the clipboard." : "\nThe clipboard was busy, so it was not copied."));
                }
            }
            catch (Exception ex)
            {
                App.Log(new Exception("Screenshot failed at step: " + step, ex));
                MessageBox.Show("The screenshot failed (" + step + "):\n\n" + ex.Message + "\n\nDetails are in " + Path.Combine(Settings.Folder, "error.log"),
                    "INSpencil", MessageBoxButton.OK, MessageBoxImage.Warning, MessageBoxResult.OK, MessageBoxOptions.DefaultDesktopOnly);
            }
            finally
            {
                session.HideUiForCapture(false);
                busy = false;
            }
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
