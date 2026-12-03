using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using SD = System.Drawing;
using SDI = System.Drawing.Imaging;
using WF = System.Windows.Forms;

namespace INSpencil
{
    /// <summary>Screenshot of all monitors with the ink, to the clipboard and Pictures\INSpencil.</summary>
    public static class Screenshot
    {
        public static string Folder
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "INSpencil"); }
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
                    Directory.CreateDirectory(Folder);
                    string file = Path.Combine(Folder, "INSpencil_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png");
                    bmp.Save(file, SDI.ImageFormat.Png);
                    try { WF.Clipboard.SetImage(bmp); } catch { }
                    session.Tray?.Balloon("Screenshot copied to the clipboard and saved in Pictures\\INSpencil.");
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

        public static void OpenFolder()
        {
            try
            {
                Directory.CreateDirectory(Folder);
                Process.Start("explorer.exe", "\"" + Folder + "\"");
            }
            catch { }
        }
    }
}
