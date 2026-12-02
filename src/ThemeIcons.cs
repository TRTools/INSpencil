// INStools Ink: toolbar theme helpers (light or dark icons, hover state, rounded corners).
// Kept in one file so that merges from upstream ppInk stay simple.
//
// The light icons are made by tools/make_toolbar_icons.py with these colours:
//   glyph #242424, accent #0067C0 (the active tile is the accent colour at low alpha).
// The dark theme recolours these two colours at load time. Only the toolbar icons in
// ThemedNames are changed, so user cliparts and stamps keep their colours.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace gInk
{
    public static class ThemeIcons
    {
        /// <summary>True when config.ini has Toolbar_Theme = dark.</summary>
        public static bool Dark = false;

        /// <summary>Value saved to config.ini. The Options switch changes it; Dark changes at the next start.</summary>
        public static bool DarkSetting = false;

        static readonly int[] LightGlyph = { 0x24, 0x24, 0x24 };
        static readonly int[] LightAccent = { 0x00, 0x67, 0xC0 };
        static readonly int[] DarkGlyph = { 0xF3, 0xF3, 0xF3 };
        static readonly int[] DarkAccent = { 0x4C, 0xC2, 0xFF };
        const int MatchDistance = 24;   // the icons use exact colours, so a small tolerance is enough

        static readonly Color DarkToolbar = Color.FromArgb(255, 0x2B, 0x2B, 0x2B);
        static readonly Color LightHover = Color.FromArgb(28, 0, 0, 0);
        static readonly Color DarkHover = Color.FromArgb(36, 255, 255, 255);

        static readonly HashSet<string> ThemedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "blackboard", "DashDotDotLSTag", "DashDotLSTag", "DashLSTag", "dock", "dockback",
            "dockbackV", "dockV", "DotLSTag", "eraser", "eraser_act", "eraseract",
            "exit", "eyedropper", "flashLight", "FloatingCall", "garbage", "lasso",
            "lasso_act", "Lpen_bg", "Lpen_col", "LpenS_bg", "LpenS_col", "Magnetic",
            "Magnetic_act", "Open", "open", "PageNext", "PagePrev", "pan",
            "pan1_act", "pan_act", "pan_copy", "pen_bg", "pen_col", "penS_bg",
            "penS_col", "penwidth", "picker", "pinned", "pointer", "pointer_act",
            "PRpen_bg", "PRpen_col", "PRpenS_bg", "PRpenS_col", "rotate_act", "save",
            "scale", "scale_act", "snap", "SolidLSTag", "StrokeLSTag", "tool_clipart",
            "tool_clipart_act", "tool_edit", "tool_edit_act", "tool_enAr", "tool_enAr_act", "tool_hand",
            "tool_hand_act", "tool_hand_filledB", "tool_hand_filledC", "tool_hand_filledW", "tool_hand_out", "tool_line",
            "tool_line_act", "tool_mlines", "tool_mlines_filledB", "tool_mlines_filledC", "tool_mlines_filledW", "tool_mlines_out",
            "tool_numb", "tool_numb_act", "tool_numb_fillB", "tool_numb_fillC", "tool_numb_fillW", "tool_oval",
            "tool_oval_act", "tool_oval_filledB", "tool_oval_filledC", "tool_oval_filledW", "tool_oval_out", "tool_picker",
            "tool_rect", "tool_rect_act", "tool_rect_filledB", "tool_rect_filledC", "tool_rect_filledW", "tool_rect_out",
            "tool_StAr", "tool_stAr", "tool_stAr_act", "tool_StAr_act", "tool_txtL", "tool_txtL_act",
            "tool_txtR", "tool_txtR_act", "toolbar2Down", "toolbar2Left", "toolbar2Right", "toolbar2Up",
            "undo", "unknown", "unpinned", "VidBroadcast", "VidDead", "VidPause",
            "VidRecord", "VidStop", "VidUnk", "visible", "visible_not", "Zoom",
            "Zoom_act", "ZoomWin_act",
        };

        /// <summary>Recolour a toolbar icon for the dark theme. Other images are returned unchanged.</summary>
        public static Bitmap Apply(Bitmap bmp, string name)
        {
            if (!Dark || bmp == null || string.IsNullOrEmpty(name))
                return bmp;
            string key;
            try { key = Path.GetFileNameWithoutExtension(name); } catch { return bmp; }
            if (name.IndexOfAny(new[] { '/', '\\', ':' }) >= 0 || !ThemedNames.Contains(key))
                return bmp;
            Recolor(bmp);
            return bmp;
        }

        /// <summary>Recolour an image taken directly from the embedded resources (dark theme only).</summary>
        public static Image Themed(Image img)
        {
            if (!Dark || !(img is Bitmap))
                return img;
            Bitmap copy = new Bitmap(img);
            Recolor(copy);
            return copy;
        }

        /// <summary>Recolour the icons that the designer code put on the controls. Call it before cliparts are loaded.</summary>
        public static void ApplyToControls(Control root)
        {
            if (!Dark || root == null)
                return;
            foreach (Control c in root.Controls)
            {
                if (c.BackgroundImage != null)
                    c.BackgroundImage = Themed(c.BackgroundImage);
                Button b = c as Button;
                if (b != null && b.Image != null)
                    b.Image = Themed(b.Image);
                PictureBox p = c as PictureBox;
                if (p != null && p.Image != null)
                    p.Image = Themed(p.Image);
                if (c.HasChildren)
                    ApplyToControls(c);
            }
        }

        /// <summary>Toolbar background: a light colour is replaced with the dark default when the theme is dark.</summary>
        public static Color ToolbarColor(int[] argb)
        {
            Color c = Color.FromArgb(argb[0], argb[1], argb[2], argb[3]);
            if (Dark && (c.R * 299 + c.G * 587 + c.B * 114) / 1000 > 128)
                return Color.FromArgb(c.A, DarkToolbar.R, DarkToolbar.G, DarkToolbar.B);
            return c;
        }

        /// <summary>Show a hover fill on the buttons of a panel. redraw must request a toolbar repaint.</summary>
        public static void AttachHover(Control panel, Action redraw)
        {
            foreach (Control c in panel.Controls)
                AttachHoverToButton(c, redraw);
            panel.ControlAdded += (s, e) => AttachHoverToButton(e.Control, redraw);
        }

        static readonly HashSet<Button> HoverAttached = new HashSet<Button>();

        static void AttachHoverToButton(Control c, Action redraw)
        {
            Button b = c as Button;
            if (b == null || HoverAttached.Contains(b))
                return;
            HoverAttached.Add(b);
            Color saved = Color.Transparent;
            bool hovered = false;
            b.MouseEnter += (s, e) =>
            {
                if (hovered) return;
                hovered = true;
                saved = b.BackColor;
                b.BackColor = Dark ? DarkHover : LightHover;
                redraw();
            };
            b.MouseLeave += (s, e) =>
            {
                if (!hovered) return;
                hovered = false;
                b.BackColor = saved;
                redraw();
            };
        }

        /// <summary>Make the corners of a toolbar bitmap transparent (rounded panel).</summary>
        public static void RoundCorners(Bitmap bmp, int width, int height)
        {
            if (bmp == null || width <= 0 || height <= 0)
                return;
            int r = Math.Max(4, Math.Min(width, height) / 5);
            if (r * 2 > Math.Min(width, height))
                return;
            using (GraphicsPath round = new GraphicsPath())
            using (Region corners = new Region(new Rectangle(0, 0, width, height)))
            using (Graphics g = Graphics.FromImage(bmp))
            using (SolidBrush clear = new SolidBrush(Color.FromArgb(0, 0, 0, 0)))
            {
                int d = r * 2;
                round.AddArc(0, 0, d, d, 180, 90);
                round.AddArc(width - d, 0, d, d, 270, 90);
                round.AddArc(width - d, height - d, d, d, 0, 90);
                round.AddArc(0, height - d, d, d, 90, 90);
                round.CloseFigure();
                corners.Exclude(round);
                g.CompositingMode = CompositingMode.SourceCopy;
                g.SmoothingMode = SmoothingMode.None;
                g.FillRegion(clear, corners);
            }
        }

        static void Recolor(Bitmap bmp)
        {
            Rectangle rect = new Rectangle(0, 0, bmp.Width, bmp.Height);
            BitmapData data;
            try { data = bmp.LockBits(rect, ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb); }
            catch { return; }
            try
            {
                int bytes = Math.Abs(data.Stride) * bmp.Height;
                byte[] px = new byte[bytes];
                Marshal.Copy(data.Scan0, px, 0, bytes);
                for (int i = 0; i + 3 < bytes; i += 4)
                {
                    if (px[i + 3] == 0)
                        continue;
                    int b = px[i], g = px[i + 1], r = px[i + 2];
                    if (Near(r, g, b, LightGlyph))
                    { px[i + 2] = (byte)DarkGlyph[0]; px[i + 1] = (byte)DarkGlyph[1]; px[i] = (byte)DarkGlyph[2]; }
                    else if (Near(r, g, b, LightAccent))
                    { px[i + 2] = (byte)DarkAccent[0]; px[i + 1] = (byte)DarkAccent[1]; px[i] = (byte)DarkAccent[2]; }
                }
                Marshal.Copy(px, 0, data.Scan0, bytes);
            }
            finally
            {
                bmp.UnlockBits(data);
            }
        }

        static bool Near(int r, int g, int b, int[] c)
        {
            return Math.Abs(r - c[0]) <= MatchDistance && Math.Abs(g - c[1]) <= MatchDistance && Math.Abs(b - c[2]) <= MatchDistance;
        }
    }
}
