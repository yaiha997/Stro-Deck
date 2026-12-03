using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace StroDeck
{
    internal static class Theme
    {
        public static readonly Color Bg = Color.FromArgb(16, 18, 22);
        public static readonly Color PanelBg = Color.FromArgb(25, 29, 36);
        public static readonly Color CardBg = Color.FromArgb(32, 37, 45);
        public static readonly Color CardBg2 = Color.FromArgb(38, 44, 53);
        public static readonly Color Fg = Color.FromArgb(240, 244, 250);
        public static readonly Color Muted = Color.FromArgb(168, 183, 203);
        public static readonly Color Dim = Color.FromArgb(132, 149, 173);
        public static readonly Color Accent = Color.FromArgb(131, 228, 212);
        public static readonly Color AccentSoft = Color.FromArgb(170, 236, 224);
        public static readonly Color Line = Color.FromArgb(58, 65, 76);
        public static readonly Color Hover = Color.FromArgb(51, 61, 72);
        public static readonly Color Danger = Color.FromArgb(255, 106, 106);

        public static GraphicsPath Round(Rectangle r, int radius)
        {
            GraphicsPath p = new GraphicsPath();
            int d = radius * 2;
            if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height;
            if (d < 2)
            {
                p.AddRectangle(r);
                return p;
            }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }

    internal static class DarkChrome
    {
        [System.Runtime.InteropServices.DllImport("uxtheme.dll", CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
        static extern int SetWindowTheme(IntPtr hwnd,string app,string id);
        public static void Apply(Control control)
        {
            try { SetWindowTheme(control.Handle,"DarkMode_Explorer",null); } catch { }
        }
    }
    internal class DarkScrollPanel : Panel
    {
        public DarkScrollPanel(){BackColor=Theme.PanelBg;ForeColor=Theme.Fg;DoubleBuffered=true;}
        protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);DarkChrome.Apply(this);}
    }
    internal class DarkScrollFlow : FlowLayoutPanel
    {
        public DarkScrollFlow(){BackColor=Theme.PanelBg;ForeColor=Theme.Fg;DoubleBuffered=true;}
        protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);DarkChrome.Apply(this);}
    }
    internal class DarkInput : TextBox
    {
        public DarkInput(){BackColor=Theme.CardBg;ForeColor=Theme.Fg;BorderStyle=BorderStyle.FixedSingle;AutoSize=false;}
        protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);DarkChrome.Apply(this);}
    }

    internal class CardPanel : Panel
    {
        public Color FillColor = Theme.PanelBg;
        public Color BorderColor = Theme.Line;
        public int Radius = 18;

        public CardPanel()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = FillColor;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (Width <= 0 || Height <= 0) return;
            using (GraphicsPath path = Theme.Round(new Rectangle(0, 0, Width, Height), Radius))
            {
                Region old = Region;
                Region = new Region(path);
                if (old != null) old.Dispose();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            if(Width<2||Height<2)return;
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = Theme.Round(r, Radius))
            {
                using (Pen p = new Pen(BorderColor)) e.Graphics.DrawPath(p, path);
            }
        }
    }

    internal class UiButton : Button
    {
        public Color HoverColor = Theme.Hover;
        public Color BorderColor = Theme.Line;
        public int Radius = 10;
        public bool DrawBorder = true;
        protected virtual int RightTextInset { get { return 10; } }
        bool hover;
        bool down;

        public UiButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            BackColor = Theme.CardBg;
            ForeColor = Theme.Fg;
            Font = new Font("Segoe UI", 10f);
            Cursor = Cursors.Hand;
            UseVisualStyleBackColor = false;
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            hover = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hover = false;
            down = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            down = true;
            Invalidate();
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            down = false;
            Invalidate();
            base.OnMouseUp(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color parentColor = Theme.PanelBg;
            if (Parent != null && Parent.BackColor.A > 0 && Parent.BackColor != Color.Transparent)
                parentColor = Parent.BackColor;
            using (SolidBrush pb = new SolidBrush(parentColor)) g.FillRectangle(pb, ClientRectangle);

            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            Color fill = BackColor;
            if (!Enabled) fill = Theme.CardBg;
            else if (down) fill = Color.FromArgb(47, 68, 88);
            else if (hover) fill = HoverColor;

            using (GraphicsPath path = Theme.Round(r, Radius))
            {
                using (SolidBrush b = new SolidBrush(fill)) g.FillPath(b, path);
                if (DrawBorder)
                {
                    using (Pen p = new Pen(Enabled ? BorderColor : Theme.Line)) g.DrawPath(p, path);
                }
            }

            if (Focused && ShowFocusCues && Width > 10 && Height > 10)
                ControlPaint.DrawFocusRectangle(g, new Rectangle(4, 4, Width - 8, Height - 8), Theme.Accent, fill);
            Color text = Enabled ? ForeColor : Theme.Dim;
            Rectangle tr = new Rectangle(10, 0, Math.Max(0, Width - 10 - RightTextInset), Height);
            TextRenderer.DrawText(g, Text, Font, tr, text,
                (TextAlign == ContentAlignment.MiddleLeft ? TextFormatFlags.Left : TextFormatFlags.HorizontalCenter) | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }

    internal class DeckTile : Button
    {
        bool hovered;
        public DeckTile()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }
        protected override void OnMouseEnter(EventArgs e) { hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hovered = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent == null ? Theme.PanelBg : Parent.BackColor);
            if (Width < 8 || Height < 8) return;
            Rectangle r = new Rectangle(1, 1, Width - 3, Height - 3);
            using (GraphicsPath path = Theme.Round(r, 16))
            using (LinearGradientBrush fill = new LinearGradientBrush(r, hovered ? Theme.Hover : BackColor, Theme.CardBg, 90f))
            using (Pen border = new Pen(FlatAppearance.BorderColor, FlatAppearance.BorderSize))
            {
                g.FillPath(fill, path); g.DrawPath(border, path);
            }
            string[] parts = Text.Split(new char[] {'\n'}, 2);
            string label = Image == null && parts.Length > 1 ? parts[1] : Text;
            int iconSize = Math.Max(14, Math.Min(44, (Height - 24) / 2));
            int top = Math.Max(3, (Height - iconSize - 22) / 2);
            if (Image != null) g.DrawImage(Image, new Rectangle((Width - iconSize) / 2, top, iconSize, iconSize));
            else if (parts.Length > 1)
            {
                using (Font font = new Font("Segoe UI Emoji", Math.Max(10, iconSize * .65f)))
                    TextRenderer.DrawText(g, parts[0], font, new Rectangle(4, top, Width - 8, iconSize), ForeColor,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
            else top = (Height - 22) / 2 - iconSize;
            using (Font labelFont = new Font("Segoe UI", 9f, FontStyle.Bold))
                TextRenderer.DrawText(g, label, labelFont, new Rectangle(5, Math.Max(0, top + iconSize + 3), Width - 10, 20),
                    Theme.Fg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            if (Focused && ShowFocusCues && Width > 14 && Height > 14)
                ControlPaint.DrawFocusRectangle(g, new Rectangle(5, 5, Width - 10, Height - 10));
        }
    }

    internal class UiCheck : CheckBox
    {
        bool hover;

        public UiCheck()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            ForeColor = Theme.Fg;
            BackColor = Color.Transparent;
            Font = new Font("Segoe UI", 9f);
            Cursor = Cursors.Hand;
            AutoSize = false;
            Height = 24;
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            hover = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hover = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int box = 16;
            Rectangle r = new Rectangle(1, (Height - box) / 2, box, box);

            Color parentColor = Theme.PanelBg;
            if (Parent != null && Parent.BackColor.A > 0 && Parent.BackColor != Color.Transparent)
                parentColor = Parent.BackColor;
            using (SolidBrush pb = new SolidBrush(parentColor)) g.FillRectangle(pb, ClientRectangle);

            using (GraphicsPath path = Theme.Round(r, 4))
            {
                using (SolidBrush b = new SolidBrush(Checked ? Theme.Accent : (hover ? Theme.Hover : Theme.CardBg)))
                    g.FillPath(b, path);
                using (Pen p = new Pen(Checked ? Theme.Accent : Theme.Line)) g.DrawPath(p, path);
            }

            if (Checked)
            {
                using (Pen p = new Pen(Color.FromArgb(10, 20, 8), 2f))
                {
                    p.StartCap = LineCap.Round;
                    p.EndCap = LineCap.Round;
                    g.DrawLines(p, new Point[]
                    {
                        new Point(r.X + 4, r.Y + 8),
                        new Point(r.X + 7, r.Y + 11),
                        new Point(r.X + 12, r.Y + 5)
                    });
                }
            }

            Rectangle tr = new Rectangle(box + 7, 0, Width - box - 8, Height);
            TextRenderer.DrawText(g, Text, Font, tr, ForeColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }

    // Entirely managed selector: no native white arrow or Win32 combo popup.
    internal class DarkCombo : UiButton
    {
        readonly System.Collections.Generic.List<object> items = new System.Collections.Generic.List<object>();
        int selected = -1;
        ContextMenuStrip popup;
        public event EventHandler SelectedIndexChanged;
        public System.Collections.Generic.List<object> Items { get { return items; } }
        public int SelectedIndex
        {
            get { return selected; }
            set {
                if (value < -1 || value >= items.Count) throw new ArgumentOutOfRangeException("value");
                if (selected == value) return;
                selected = value;
                Text = value < 0 ? "" : Convert.ToString(items[value]);
                AccessibleDescription = Text;
                Invalidate();
                if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
            }
        }
        protected override int RightTextInset { get { return 30; } }
        public DarkCombo()
        {
            Height = 34; Radius = 10; TextAlign = ContentAlignment.MiddleLeft;
            Margin = new Padding(0, 2, 8, 2);
            BackColor = Theme.CardBg; ForeColor = Theme.Fg;
            AccessibleRole = AccessibleRole.ComboBox;
            AccessibleName = "Choose an option";
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (Pen p = new Pen(Theme.Muted, 1.5f))
            {
                int x = Width-17, y = Height/2;
                e.Graphics.DrawLines(p, new Point[] { new Point(x-4,y-2), new Point(x,y+2), new Point(x+4,y-2) });
            }
        }
        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            if (popup != null) { popup.Close(); popup.Dispose(); }
            popup = new UiPopup();
            int menuWidth=Math.Max(Width,225);
            foreach(object choice in items) menuWidth=Math.Max(menuWidth,TextRenderer.MeasureText("\u2713  "+Convert.ToString(choice),popup.Font).Width+36);
            menuWidth=Math.Min(menuWidth,Math.Max(225,Screen.FromControl(this).WorkingArea.Width-32));
            for (int i = 0; i < items.Count; i++)
            {
                int idx = i;
                ToolStripMenuItem item = new ToolStripMenuItem((i==selected ? "\u2713  " : "    ") + Convert.ToString(items[i]));
                item.AutoSize = false; item.Size = new Size(menuWidth, 36);
                item.Click += delegate { SelectedIndex = idx; };
                popup.Items.Add(item);
                item.ForeColor = i==selected ? Theme.Accent : Theme.Fg;
            }
            popup.Show(this, new Point(0, Height + 4));
        }
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Down || keyData == Keys.Up)
            {
                if (items.Count > 0) SelectedIndex = Math.Max(0, Math.Min(items.Count-1, selected + (keyData==Keys.Down ? 1 : -1)));
                return true;
            }
            if (keyData == Keys.F4 || keyData == (Keys.Alt | Keys.Down)) { OnClick(EventArgs.Empty); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing && popup != null) { popup.Dispose(); popup = null; }
            base.Dispose(disposing);
        }
    }

    internal class DarkStepper : Panel
    {
        readonly Label number;
        int current, min, max;
        public event EventHandler ValueChanged;
        public int Minimum { get { return min; } set { min=value; } }
        public int Maximum { get { return max; } set { max=value; } }
        public int Value
        {
            get { return current; }
            set {
                int n=Math.Max(min,Math.Min(max,value));
                if (current==n) return;
                current=n; number.Text=n.ToString();
                if(ValueChanged!=null) ValueChanged(this,EventArgs.Empty);
            }
        }
        public DarkStepper()
        {
            max=100; BackColor=Theme.CardBg; Height=34; Width=96;
            number=new Label(); number.Dock=DockStyle.Fill; number.TextAlign=ContentAlignment.MiddleCenter; number.ForeColor=Theme.Fg; number.Text="0";
            UiButton minus=new UiButton(); minus.Text="-"; minus.Dock=DockStyle.Left; minus.Width=29; minus.DrawBorder=false;
            UiButton plus=new UiButton(); plus.Text="+"; plus.Dock=DockStyle.Right; plus.Width=29; plus.DrawBorder=false;
            minus.AccessibleName="Decrease"; plus.AccessibleName="Increase";
            minus.Click+=delegate {Value--;}; plus.Click+=delegate {Value++;};
            Controls.Add(number); Controls.Add(minus); Controls.Add(plus);
        }
    }

    internal sealed class UiPopup : ContextMenuStrip
    {
        public UiPopup()
        {
            ShowImageMargin=false; ShowCheckMargin=false;
            BackColor=Theme.CardBg; ForeColor=Theme.Fg;
            Font=new Font("Segoe UI",10f);
            Padding=new Padding(6);
            Renderer=new UiPopupRenderer();
        }
        protected override void OnItemAdded(ToolStripItemEventArgs e)
        {
            base.OnItemAdded(e);
            e.Item.ForeColor=Theme.Fg;
            e.Item.BackColor=Theme.CardBg;
            if(e.Item is ToolStripMenuItem) e.Item.Padding=new Padding(10,6,12,6);
        }
        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            if(Width<2||Height<2)return;
            using(GraphicsPath p=Theme.Round(new Rectangle(0,0,Width,Height),12))
            {
                Region old=Region;Region=new Region(p);if(old!=null)old.Dispose();
            }
        }
    }

    internal sealed class UiPopupRenderer : ToolStripProfessionalRenderer
    {
        public UiPopupRenderer():base(new DarkMenuColors()){RoundedEdges=false;}
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            Rectangle r=new Rectangle(2,1,Math.Max(1,e.Item.Width-4),Math.Max(1,e.Item.Height-2));
            using(GraphicsPath p=Theme.Round(r,8))
            using(SolidBrush b=new SolidBrush(e.Item.Selected&&e.Item.Enabled?Theme.Hover:Theme.CardBg))
                e.Graphics.FillPath(b,p);
        }
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            using(GraphicsPath p=Theme.Round(new Rectangle(0,0,e.ToolStrip.Width-1,e.ToolStrip.Height-1),12))
            using(Pen pen=new Pen(Theme.Line))e.Graphics.DrawPath(pen,p);
        }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor=e.Item.Enabled?(e.Item.Selected?Theme.Accent:e.Item.ForeColor):Theme.Dim;
            base.OnRenderItemText(e);
        }
    }

    internal class DarkMenuColors : ProfessionalColorTable
    {
        static readonly Color MenuBg = Color.FromArgb(32, 37, 45);
        static readonly Color Sel = Color.FromArgb(51, 61, 72);

        public override Color ToolStripDropDownBackground { get { return MenuBg; } }
        public override Color ImageMarginGradientBegin { get { return MenuBg; } }
        public override Color ImageMarginGradientMiddle { get { return MenuBg; } }
        public override Color ImageMarginGradientEnd { get { return MenuBg; } }
        public override Color MenuBorder { get { return Color.FromArgb(52, 52, 64); } }
        public override Color MenuItemBorder { get { return Color.FromArgb(44, 44, 56); } }
        public override Color MenuItemSelected { get { return Sel; } }
        public override Color MenuItemSelectedGradientBegin { get { return Sel; } }
        public override Color MenuItemSelectedGradientEnd { get { return Sel; } }
        public override Color MenuItemPressedGradientBegin { get { return Color.FromArgb(58, 65, 76); } }
        public override Color MenuItemPressedGradientEnd { get { return Color.FromArgb(58, 65, 76); } }
        public override Color ButtonSelectedHighlight { get { return Sel; } }
        public override Color ButtonSelectedGradientBegin { get { return Sel; } }
        public override Color ButtonSelectedGradientEnd { get { return Sel; } }
        public override Color ButtonPressedGradientBegin { get { return Color.FromArgb(58, 65, 76); } }
        public override Color ButtonPressedGradientEnd { get { return Color.FromArgb(58, 65, 76); } }
        public override Color SeparatorDark { get { return Color.FromArgb(40, 40, 50); } }
        public override Color SeparatorLight { get { return Color.FromArgb(55, 55, 66); } }
        public override Color CheckBackground { get { return Sel; } }
        public override Color CheckSelectedBackground { get { return Color.FromArgb(44, 58, 40); } }
        public override Color CheckPressedBackground { get { return Color.FromArgb(44, 58, 40); } }
        public override Color GripDark { get { return Color.FromArgb(45, 45, 55); } }
        public override Color GripLight { get { return Color.FromArgb(60, 60, 72); } }
    }
}
