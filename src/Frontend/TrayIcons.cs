using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using ClubLive.Backend;

namespace ClubLive.Frontend
{
    /// <summary>Desenha o icone da bandeja: quadrado arredondado com uma tela (cor = estado da VPN).</summary>
    public static class TrayIcons
    {
        public static Icon Make(Color bg)
        {
            using (var bmp = new Bitmap(32, 32))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);
                    using (var path = RoundRect(new RectangleF(1, 1, 30, 30), 8))
                    using (var b = new SolidBrush(bg))
                        g.FillPath(b, path);
                    DrawScreen(g, new RectangleF(5, 5, 22, 22), Color.White);
                }
                IntPtr h = bmp.GetHicon();
                Icon icon = (Icon)Icon.FromHandle(h).Clone();
                Native.DestroyIcon(h);
                return icon;
            }
        }

        public static void DrawScreen(Graphics g, RectangleF r, Color c)
        {
            float w = r.Width, h = r.Height, x = r.X, y = r.Y;
            using (var pen = new Pen(c, Math.Max(1.6f, w / 9f)) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
            using (var br = new SolidBrush(c))
            {
                using (var mon = RoundRect(new RectangleF(x + w * 0.06f, y + h * 0.14f, w * 0.88f, h * 0.58f), w * 0.1f))
                    g.DrawPath(pen, mon);
                g.DrawLine(pen, x + w * 0.5f, y + h * 0.72f, x + w * 0.5f, y + h * 0.86f);
                g.DrawLine(pen, x + w * 0.3f, y + h * 0.88f, x + w * 0.7f, y + h * 0.88f);
                // "play" no meio da tela
                g.FillPolygon(br, new[]
                {
                    new PointF(x + w * 0.41f, y + h * 0.29f),
                    new PointF(x + w * 0.65f, y + h * 0.43f),
                    new PointF(x + w * 0.41f, y + h * 0.57f)
                });
            }
        }

        public static GraphicsPath RoundRect(RectangleF r, float radius)
        {
            var p = new GraphicsPath();
            float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }
}
