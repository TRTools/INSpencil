using System;
using System.Windows;
using SD = System.Drawing;
using WF = System.Windows.Forms;

namespace INSpencil
{
    /// <summary>Notification area icon and its menu.</summary>
    public sealed class TrayIcon : IDisposable
    {
        readonly Session session;
        readonly WF.NotifyIcon icon;
        readonly WF.ToolStripMenuItem toolbarItem, haloItem, darkItem;

        public TrayIcon(Session s)
        {
            session = s;
            icon = new WF.NotifyIcon { Text = "INSpencil", Visible = true };
            try
            {
                var info = Application.GetResourceStream(new Uri("pack://application:,,,/app.ico"));
                if (info != null)
                    icon.Icon = new SD.Icon(info.Stream, WF.SystemInformation.SmallIconSize);
            }
            catch { icon.Icon = SD.SystemIcons.Application; }

            var menu = new WF.ContextMenuStrip();
            toolbarItem = new WF.ToolStripMenuItem("Show toolbar", null, (o, e) => session.SetGhost(!session.Ghost));
            haloItem = new WF.ToolStripMenuItem("Highlight cursor", null, (o, e) => session.SetCursorHighlight(!session.S.CursorHighlight));
            darkItem = new WF.ToolStripMenuItem("Dark theme", null, (o, e) => session.SetDark(!session.S.Dark));
            menu.Items.Add(new WF.ToolStripMenuItem("Stop drawing (Esc)", null, (o, e) => session.SetTool(Tool.Cursor)));
            menu.Items.Add(new WF.ToolStripSeparator());
            menu.Items.Add(toolbarItem);
            menu.Items.Add(new WF.ToolStripMenuItem("Clear all ink", null, (o, e) => session.Clear()));
            menu.Items.Add(new WF.ToolStripMenuItem("Screenshot", null, (o, e) => Screenshot.Take(session)));
            menu.Items.Add(new WF.ToolStripMenuItem("Screenshot: select area", null, (o, e) => Screenshot.TakeArea(session)));
            menu.Items.Add(new WF.ToolStripSeparator());
            menu.Items.Add(haloItem);
            menu.Items.Add(darkItem);
            menu.Items.Add(new WF.ToolStripMenuItem("Open screenshots folder", null, (o, e) => Screenshot.OpenFolder(session.S)));
            menu.Items.Add(new WF.ToolStripSeparator());
            menu.Items.Add(new WF.ToolStripMenuItem("Exit INSpencil", null, (o, e) => session.Exit()));
            menu.Opening += (o, e) =>
            {
                toolbarItem.Checked = !session.Ghost;
                haloItem.Checked = session.S.CursorHighlight;
                darkItem.Checked = session.S.Dark;
            };
            icon.ContextMenuStrip = menu;
            icon.DoubleClick += (o, e) => session.SetGhost(false);
        }

        public void Balloon(string text)
        {
            try { icon.ShowBalloonTip(2500, "INSpencil", text, WF.ToolTipIcon.Info); } catch { }
        }

        public void Dispose()
        {
            icon.Visible = false;
            icon.Dispose();
        }
    }
}
