using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Media;

namespace INSpencil
{
    /// <summary>User settings in %APPDATA%\INSpencil\settings.ini.</summary>
    public class Settings
    {
        public static string Folder
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "INSpencil"); }
        }

        public static string FilePath
        {
            get { return Path.Combine(Folder, "settings.ini"); }
        }

        // [Toolbar]
        public double ToolbarLeft = double.NaN;
        public double ToolbarTop = double.NaN;
        public bool Dark;

        // [Ink]
        public Color PenColor = Color.FromRgb(0xE8, 0x11, 0x23);
        public Color HighlighterColor = Color.FromRgb(0xFF, 0xD5, 0x00);
        public int PenSize = 4;
        public int HighlighterSize = 20;
        public int TextSize = 24;
        public string Shape = "Arrow";

        // [Screenshot] empty = Desktop
        public string ScreenshotFolder = "";
        public bool ScreenshotAllMonitors;

        // [CursorHighlight]
        public bool CursorHighlight;
        public Color HaloColor = Color.FromRgb(0xFF, 0xC8, 0x00);
        public int HaloSize = 64;

        // [Hotkeys] action = key. Order sets the hotkey ids.
        public static readonly string[,] DefaultHotkeys =
        {
            { "Cursor", "Ctrl+Alt+1" },
            { "Pen", "Ctrl+Alt+2" },
            { "Highlighter", "Ctrl+Alt+3" },
            { "Eraser", "Ctrl+Alt+4" },
            { "Text", "Ctrl+Alt+5" },
            { "Line", "Ctrl+Alt+6" },
            { "Arrow", "Ctrl+Alt+7" },
            { "Rectangle", "Ctrl+Alt+8" },
            { "Ellipse", "Ctrl+Alt+9" },
            { "Cloud", "Ctrl+Alt+0" },
            { "Undo", "Ctrl+Alt+Z" },
            { "Redo", "Ctrl+Alt+Y" },
            { "Clear", "Ctrl+Alt+C" },
            { "HideInk", "Ctrl+Alt+V" },
            { "Ghost", "Ctrl+Alt+G" },
            { "CursorHighlight", "Ctrl+Alt+L" },
            { "Whiteboard", "Ctrl+Alt+W" },
            { "Blackboard", "Ctrl+Alt+B" },
            { "Screenshot", "Ctrl+Alt+S" },
            { "ScreenshotArea", "Ctrl+Alt+R" },
        };

        public readonly List<KeyValuePair<string, string>> Hotkeys = new List<KeyValuePair<string, string>>();

        public Settings()
        {
            for (int i = 0; i < DefaultHotkeys.GetLength(0); i++)
                Hotkeys.Add(new KeyValuePair<string, string>(DefaultHotkeys[i, 0], DefaultHotkeys[i, 1]));
        }

        public string HotkeyFor(string action)
        {
            foreach (var kv in Hotkeys)
                if (kv.Key == action)
                    return kv.Value;
            return "";
        }

        public static Settings Load()
        {
            var s = new Settings();
            if (!File.Exists(FilePath))
                return s;
            string section = "";
            try
            {
                foreach (string raw in File.ReadAllLines(FilePath))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";"))
                        continue;
                    if (line.StartsWith("[") && line.EndsWith("]"))
                    {
                        section = line.Substring(1, line.Length - 2).Trim().ToLowerInvariant();
                        continue;
                    }
                    int eq = line.IndexOf('=');
                    if (eq <= 0)
                        continue;
                    string key = line.Substring(0, eq).Trim();
                    string val = line.Substring(eq + 1).Trim();
                    s.Apply(section, key, val);
                }
            }
            catch { }
            return s;
        }

        void Apply(string section, string key, string val)
        {
            string k = key.ToLowerInvariant();
            switch (section)
            {
                case "toolbar":
                    if (k == "left") ToolbarLeft = ParseDouble(val, ToolbarLeft);
                    else if (k == "top") ToolbarTop = ParseDouble(val, ToolbarTop);
                    else if (k == "theme") Dark = val.Equals("dark", StringComparison.OrdinalIgnoreCase);
                    break;
                case "ink":
                    if (k == "pencolor") PenColor = ParseColor(val, PenColor);
                    else if (k == "highlightercolor") HighlighterColor = ParseColor(val, HighlighterColor);
                    else if (k == "pensize") PenSize = ParseInt(val, PenSize, 1, 100);
                    else if (k == "highlightersize") HighlighterSize = ParseInt(val, HighlighterSize, 4, 200);
                    else if (k == "textsize") TextSize = ParseInt(val, TextSize, 8, 200);
                    else if (k == "shape") Shape = val;
                    break;
                case "screenshot":
                    if (k == "folder") ScreenshotFolder = val;
                    else if (k == "area") ScreenshotAllMonitors = val.Equals("all", StringComparison.OrdinalIgnoreCase);
                    break;
                case "cursorhighlight":
                    if (k == "enabled") CursorHighlight = val.Equals("true", StringComparison.OrdinalIgnoreCase);
                    else if (k == "color") HaloColor = ParseColor(val, HaloColor);
                    else if (k == "size") HaloSize = ParseInt(val, HaloSize, 16, 256);
                    break;
                case "hotkeys":
                    for (int i = 0; i < Hotkeys.Count; i++)
                        if (Hotkeys[i].Key.Equals(key, StringComparison.OrdinalIgnoreCase))
                            Hotkeys[i] = new KeyValuePair<string, string>(Hotkeys[i].Key, val);
                    break;
            }
        }

        public void Save()
        {
            var sb = new StringBuilder();
            sb.AppendLine("# INSpencil settings. Exit INSpencil before you edit this file.");
            sb.AppendLine();
            sb.AppendLine("[Toolbar]");
            sb.AppendLine("Left = " + Fmt(ToolbarLeft));
            sb.AppendLine("Top = " + Fmt(ToolbarTop));
            sb.AppendLine("# light or dark");
            sb.AppendLine("Theme = " + (Dark ? "dark" : "light"));
            sb.AppendLine();
            sb.AppendLine("[Ink]");
            sb.AppendLine("PenColor = " + ToHex(PenColor));
            sb.AppendLine("HighlighterColor = " + ToHex(HighlighterColor));
            sb.AppendLine("PenSize = " + PenSize);
            sb.AppendLine("HighlighterSize = " + HighlighterSize);
            sb.AppendLine("TextSize = " + TextSize);
            sb.AppendLine("Shape = " + Shape);
            sb.AppendLine();
            sb.AppendLine("[Screenshot]");
            sb.AppendLine("# Folder for screenshots. Empty = your Desktop.");
            sb.AppendLine("Folder = " + ScreenshotFolder);
            sb.AppendLine("# Monitor = only the monitor with the mouse pointer. All = all monitors.");
            sb.AppendLine("Area = " + (ScreenshotAllMonitors ? "All" : "Monitor"));
            sb.AppendLine();
            sb.AppendLine("[CursorHighlight]");
            sb.AppendLine("Enabled = " + (CursorHighlight ? "True" : "False"));
            sb.AppendLine("Color = " + ToHex(HaloColor));
            sb.AppendLine("Size = " + HaloSize);
            sb.AppendLine();
            sb.AppendLine("[Hotkeys]");
            sb.AppendLine("# Format: Ctrl+Alt+Shift+Win+Key (for example Ctrl+Alt+2). Use None to turn a hotkey off.");
            foreach (var kv in Hotkeys)
                sb.AppendLine(kv.Key + " = " + kv.Value);
            try
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllText(FilePath, sb.ToString(), Encoding.UTF8);
            }
            catch { }
        }

        static string Fmt(double v)
        {
            return double.IsNaN(v) ? "" : v.ToString("0", CultureInfo.InvariantCulture);
        }

        static double ParseDouble(string s, double def)
        {
            double v;
            return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : def;
        }

        static int ParseInt(string s, int def, int min, int max)
        {
            int v;
            return int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? Math.Max(min, Math.Min(max, v)) : def;
        }

        public static Color ParseColor(string s, Color def)
        {
            try
            {
                object o = ColorConverter.ConvertFromString(s);
                if (o is Color)
                    return (Color)o;
            }
            catch { }
            return def;
        }

        public static string ToHex(Color c)
        {
            return string.Format("#{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B);
        }
    }
}
