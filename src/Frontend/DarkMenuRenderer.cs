using System.Drawing;
using System.Windows.Forms;

namespace ClubLive.Frontend
{
    /// <summary>Menu escuro no estilo do Discord.</summary>
    public class DarkMenuRenderer : ToolStripProfessionalRenderer
    {
        public DarkMenuRenderer() : base(new DarkColors()) { RoundedEdges = false; }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? Theme.Text : Theme.Muted;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = Theme.Muted;
            base.OnRenderArrow(e);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            var r = new Rectangle(e.ImageRectangle.X - 1, e.ImageRectangle.Y - 1, e.ImageRectangle.Width + 2, e.ImageRectangle.Height + 2);
            using (var b = new SolidBrush(Theme.Blurple)) e.Graphics.FillRectangle(b, r);
            using (var p = new Pen(Color.White, 2))
            {
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                e.Graphics.DrawLines(p, new[]
                {
                    new Point(r.X + r.Width / 4, r.Y + r.Height / 2),
                    new Point(r.X + r.Width / 2 - 1, r.Y + r.Height * 3 / 4 - 1),
                    new Point(r.X + r.Width * 3 / 4 + 1, r.Y + r.Height / 4 + 1)
                });
            }
        }

        class DarkColors : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground { get { return Theme.Darker; } }
            public override Color ImageMarginGradientBegin { get { return Theme.Darker; } }
            public override Color ImageMarginGradientMiddle { get { return Theme.Darker; } }
            public override Color ImageMarginGradientEnd { get { return Theme.Darker; } }
            public override Color MenuBorder { get { return Theme.Panel; } }
            public override Color MenuItemBorder { get { return Theme.Hover; } }
            public override Color MenuItemSelected { get { return Theme.Hover; } }
            public override Color MenuItemSelectedGradientBegin { get { return Theme.Hover; } }
            public override Color MenuItemSelectedGradientEnd { get { return Theme.Hover; } }
            public override Color MenuItemPressedGradientBegin { get { return Theme.Hover; } }
            public override Color MenuItemPressedGradientEnd { get { return Theme.Hover; } }
            public override Color SeparatorDark { get { return Theme.Hover; } }
            public override Color SeparatorLight { get { return Theme.Darker; } }
            public override Color CheckBackground { get { return Theme.Blurple; } }
            public override Color CheckSelectedBackground { get { return Theme.Blurple; } }
            public override Color CheckPressedBackground { get { return Theme.Blurple; } }
        }
    }
}
