using System.Drawing;

namespace ClubLive.Frontend
{
    /// <summary>Cores no estilo do Discord.</summary>
    public static class Theme
    {
        public static readonly Color Darker = Hex(0x1E1F22);
        public static readonly Color Panel = Hex(0x2B2D31);
        public static readonly Color Hover = Hex(0x404249);
        public static readonly Color Text = Hex(0xF2F3F5);
        public static readonly Color Muted = Hex(0xB5BAC1);
        public static readonly Color Blurple = Hex(0x5865F2);
        public static readonly Color Green = Hex(0x23A55A);
        public static readonly Color Yellow = Hex(0xF0B232);
        public static readonly Color Red = Hex(0xDA373C);

        static Color Hex(int rgb)
        {
            return Color.FromArgb(255, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255);
        }
    }
}
