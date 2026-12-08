using System;
using System.IO;
using System.Threading;
using System.Windows;
using Microsoft.Win32;

namespace INSpencil
{
    public partial class App : Application
    {
        Mutex mutex;
        Session session;
        HotkeyManager hotkeys;
        TrayIcon tray;

        protected override void OnStartup(StartupEventArgs e)
        {
            bool created;
            mutex = new Mutex(true, "TRTools.INSpencil.SingleInstance", out created);
            if (!created)
            {
                Shutdown();
                return;
            }
            base.OnStartup(e);
            DispatcherUnhandledException += (o, a) =>
            {
                Log(a.Exception);
                a.Handled = true;
            };

            Settings settings = Settings.Load();
            Theme.Apply(settings.Dark);
            session = new Session(settings);
            session.SyncOverlays();

            var toolbar = new ToolbarWindow(session);
            session.Toolbar = toolbar;
            toolbar.Show();

            tray = new TrayIcon(session);
            session.Tray = tray;

            hotkeys = new HotkeyManager(session.RunAction);
            hotkeys.Register(settings.Hotkeys);
            session.Hotkeys = hotkeys;
            if (hotkeys.Failed.Count > 0)
                tray.Balloon("These hotkeys are used by another app: " + string.Join(", ", hotkeys.Failed));

            if (settings.CursorHighlight)
                session.SetCursorHighlight(true);

            session.RaiseUi();
            settings.Save();   // writes the file with all keys, so you can edit it

            SystemEvents.DisplaySettingsChanged += OnDisplayChanged;
        }

        void OnDisplayChanged(object sender, EventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(() => session?.SyncOverlays()));
        }

        protected override void OnExit(ExitEventArgs e)
        {
            SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
            try { hotkeys?.Dispose(); } catch { }
            try { tray?.Dispose(); } catch { }
            try { session?.S.Save(); } catch { }
            try { mutex?.ReleaseMutex(); } catch { }
            base.OnExit(e);
        }

        public static void Log(Exception ex)
        {
            try
            {
                Directory.CreateDirectory(Settings.Folder);
                File.AppendAllText(Path.Combine(Settings.Folder, "error.log"),
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + ex + Environment.NewLine + Environment.NewLine);
            }
            catch { }
        }
    }
}
