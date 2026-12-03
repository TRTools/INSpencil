using System.Windows;
using System.Windows.Media;

namespace INSpencil
{
    /// <summary>Light and dark toolbar colours (Windows 11 style). Styles use them as DynamicResource.</summary>
    public static class Theme
    {
        public static void Apply(bool dark)
        {
            ResourceDictionary r = Application.Current.Resources;
            if (dark)
            {
                Set(r, "ToolbarBrush", 0xFF, 0x2B, 0x2B, 0x2B);
                Set(r, "PopupBrush", 0xFF, 0x2F, 0x2F, 0x2F);
                Set(r, "BorderBrush", 0xFF, 0x45, 0x45, 0x45);
                Set(r, "GlyphBrush", 0xFF, 0xF3, 0xF3, 0xF3);
                Set(r, "SubtleBrush", 0xFF, 0xA8, 0xA8, 0xA8);
                Set(r, "HoverBrush", 0x1A, 0xFF, 0xFF, 0xFF);
                Set(r, "AccentBrush", 0xFF, 0x4C, 0xC2, 0xFF);
                Set(r, "AccentTileBrush", 0x38, 0x4C, 0xC2, 0xFF);
            }
            else
            {
                Set(r, "ToolbarBrush", 0xFF, 0xF9, 0xF9, 0xF9);
                Set(r, "PopupBrush", 0xFF, 0xFC, 0xFC, 0xFC);
                Set(r, "BorderBrush", 0xFF, 0xDD, 0xDD, 0xDD);
                Set(r, "GlyphBrush", 0xFF, 0x24, 0x24, 0x24);
                Set(r, "SubtleBrush", 0xFF, 0x61, 0x61, 0x61);
                Set(r, "HoverBrush", 0x12, 0x00, 0x00, 0x00);
                Set(r, "AccentBrush", 0xFF, 0x00, 0x67, 0xC0);
                Set(r, "AccentTileBrush", 0x24, 0x00, 0x67, 0xC0);
            }
        }

        static void Set(ResourceDictionary r, string key, byte a, byte red, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromArgb(a, red, g, b));
            brush.Freeze();
            r[key] = brush;
        }
    }
}
