using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

sealed class TrayMenu : ContextMenuStrip
{
    readonly ToolStripLabel summary = new ToolStripLabel();
    readonly Icon logo;
    string lifetime, today, session, limits;
    bool privateMode;
    Color muted, accent, warning, line, hover;

    internal TrayMenu(Icon icon, bool light)
    {
        logo = icon;
        ShowImageMargin = false;
        ShowItemToolTips = false;
        summary.AutoSize = false;
        summary.Margin = Padding.Empty;
        summary.Paint += DrawSummary;
        Items.Add(summary);
        Items.Add(new ToolStripSeparator());
        SetUsage(null, null, null, null, true);
        SetTheme(light);
        Opening += (s,e) => {
            foreach(ToolStripItem item in Items)
                if(item is ToolStripMenuItem) item.Padding = new Padding(0, Font.Height/3, 0, Font.Height/3);
        };
    }

    internal void SetTheme(bool light)
    {
        bool contrast = SystemInformation.HighContrast;
        BackColor = contrast ? SystemColors.Menu : ColorTranslator.FromHtml(light ? "#ffffff" : "#191b25");
        ForeColor = contrast ? SystemColors.MenuText : ColorTranslator.FromHtml(light ? "#191b2a" : "#f4f5fc");
        muted = contrast ? ForeColor : ColorTranslator.FromHtml(light ? "#586078" : "#a8adc3");
        accent = contrast ? ForeColor : ColorTranslator.FromHtml(light ? "#6548c4" : "#b6a5ff");
        warning = contrast ? ForeColor : ColorTranslator.FromHtml(light ? "#995007" : "#ffca89");
        line = ColorTranslator.FromHtml(light ? "#dfe2ed" : "#303340");
        hover = ColorTranslator.FromHtml(light ? "#eef0f8" : "#292c3a");
        if(contrast) RenderMode = ToolStripRenderMode.System;
        else Renderer = new TrayRenderer(this);
        Invalidate(true);
    }

    static string Reading(string text)
    {
        return String.IsNullOrWhiteSpace(text) || text.Length>64 || text.Any(Char.IsControl) ? "Unavailable" : text;
    }

    internal void SetUsage(string total, string today, string session, string limits, bool hidden)
    {
        privateMode = hidden;
        lifetime = hidden ? null : Reading(total);
        this.today = hidden ? null : Reading(today);
        this.session = hidden ? null : Reading(session);
        this.limits = hidden ? null : Reading(limits);
        summary.AccessibleName = hidden ? "TokenTally" : String.Format(
            "TokenTally. Lifetime tokens {0}. Today UTC {1}. Latest session {2}. Lowest quota {3}.",
            lifetime, this.today, this.session, this.limits);
        summary.Size = new Size(Font.Height*19, Font.Height*(hidden ? 3 : 11));
        summary.Invalidate();
    }

    const TextFormatFlags Format = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine |
        TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;

    void DrawSummary(object sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        int h = Font.Height, right = summary.Width;
        g.DrawIcon(logo, new Rectangle(h/2,h*3/4,h*3/2,h*3/2));
        using(var bold = new Font(Font, FontStyle.Bold)) {
            TextRenderer.DrawText(g, "TokenTally", bold, new Rectangle(5*h/2,0,right-5*h/2,3*h), ForeColor, Format);
            if(privateMode) return;
            var row = new Rectangle(h/2,0,right-h/2,3*h);
            TextRenderer.DrawText(g, "Lifetime tokens", Font, row, muted, Format | TextFormatFlags.Right);
            using(var large = new Font(Font.FontFamily, Font.Size*1.85f, FontStyle.Bold))
                TextRenderer.DrawText(g, lifetime, large, new Rectangle(row.X,3*h,row.Width,2*h), ForeColor, Format);
            string[] labels = { "Today (UTC)", "Latest session", "Lowest quota" };
            string[] readings = { today, session, limits };
            int percent;
            bool low = limits.Contains("%") && Int32.TryParse(limits.Split('%')[0], out percent) && percent<=10;
            for(int i=0; i<labels.Length; ++i) {
                row.Y = (11+i*3)*h/2;
                row.Height = 3*h/2;
                TextRenderer.DrawText(g, labels[i], Font, row, muted, Format);
                var value = Rectangle.FromLTRB(row.Left+6*h, row.Top, row.Right, row.Bottom);
                TextRenderer.DrawText(g, readings[i], bold, value, i==2 ? low ? warning : accent : ForeColor, Format | TextFormatFlags.Right);
            }
        }
    }

    sealed class TrayRenderer : ToolStripRenderer
    {
        readonly TrayMenu menu;
        public TrayRenderer(TrayMenu menu) { this.menu = menu; }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            e.Graphics.Clear(menu.BackColor);
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using(var pen = new Pen(menu.line))
                e.Graphics.DrawRectangle(pen,0,0,menu.Width-1,menu.Height-1);
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            int margin = menu.Font.Height, y = e.Item.Height/2;
            using(var pen = new Pen(menu.line))
                e.Graphics.DrawLine(pen,margin,y,e.Item.Width-margin,y);
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if(e.Item.Selected && e.Item.Enabled)
                using(var fill = new SolidBrush(menu.hover))
                    e.Graphics.FillRectangle(fill,4,0,e.Item.Width-8,e.Item.Height);
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            if(!(e.Item is ToolStripMenuItem)) return;
            int h = menu.Font.Height;
            string glyph;
            switch(e.Item.Text) {
                case "Show TokenTally": glyph = "\uE80F"; break;
                case "Account limits": glyph = "\uE9D9"; break;
                case "Open Analytics": glyph = "\uE9D2"; break;
                case "Refresh usage": glyph = "\uE72C"; break;
                case "Settings": glyph = "\uE713"; break;
                case "Quit": glyph = "\uE8BB"; break;
                default: glyph = "\uE896"; break;
            }
            using(var icons = new Font("Segoe MDL2 Assets", menu.Font.Size)) {
                var bounds = new Rectangle(h,0,h,e.Item.Height);
                TextRenderer.DrawText(e.Graphics, glyph, icons, bounds, e.Item.Selected ? menu.accent : menu.muted, Format);
            }
            e.TextRectangle = new Rectangle(5*h/2,0,e.Item.Width-7*h/2,e.Item.Height);
            e.TextColor = !e.Item.Enabled ? menu.muted : e.Item.Selected ? menu.accent : menu.ForeColor;
            base.OnRenderItemText(e);
        }
    }
}
