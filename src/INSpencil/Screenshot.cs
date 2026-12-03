using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using SD = System.Drawing;
using SDI = System.Drawing.Imaging;
using WF = System.Windows.Forms;

namespace INSpencil
{
    /// <summary>Screenshot of all monitors with the ink, saved to the Desktop (or the folder in settings) and copied to the clipboard.</summary>
    public static class Screenshot
    {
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
            session.HideUiForCapture(true);
            try
            {
                await Task.Delay(250);   // let the toolbar disappear from the screen
                SD.Rectangle vs = WF.SystemInformation.VirtualScreen;
                using (var bmp = new SD.Bitmap(vs.Width, vs.Height, SDI.PixelFormat.Format32bppArgb))
                {
                    using (SD.Graphics g = SD.Graphics.FromImage(bmp))
                        g.CopyFromScreen(vs.Left, vs.Top, 0, 0, vs.Size, SD.CopyPixelOperation.SourceCopy | SD.CopyPixelOperation.CaptureBlt);
                    string folder = Folder(session.S);
                    Directory.CreateDirectory(folder);
                    string file = Path.Combine(folder, "INSpencil_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png");
                    bmp.Save(file, SDI.ImageFormat.Png);
                    try { WF.Clipboard.SetImage(bmp); } catch { }
                    session.Tray?.Balloon("Screenshot saved: " + Path.GetFileName(file) + " (" + folder + "). Also copied to the clipboard.");
                }
            }
            catch (Exception ex)
            {
                session.Tray?.Balloon("Screenshot failed: " + ex.Message);
            }
            finally
            {
                session.HideUiForCapture(false);
            }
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
