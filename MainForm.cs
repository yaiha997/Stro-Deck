using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace StroDeck
{
    internal class MainForm : Form
    {
        static readonly Color Bg = Theme.Bg;
        static readonly Color PanelBg = Theme.PanelBg;
        static readonly Color CardBg = Theme.CardBg;
        static readonly Color Fg = Theme.Fg;
        static readonly Color Muted = Theme.Muted;
        static readonly Color Accent = Theme.Accent;
        static readonly Color Line = Theme.Line;

        DeckConfig cfg;
        DeckServer server;
        Caster caster;
        string configPath;
        string iconsDir;
        string backgroundsDir;
        int dragFrom = -1;
        bool dragging;

        TableLayoutPanel grid;
        FlowLayoutPanel tabBar;
        Button[] cells = new Button[0];
        int selected = 0;
        int page;
        bool loadingFields;
        bool syncingCast;

        Label lblUrl, lblSub, lblHint, lblResult, lblNet, lblBg, lblStatus, lblCast, lblSection;
        TextBox txtLabel, txtIcon, txtTarget, txtCastIp;
        DarkCombo cmbAction, cmbBgPos, cmbClock, cmbClockFmt;
        Button btnColor;
        Button btnToggle;
        NumericUpDown numCols, numRows, numPages;
        UiCheck chkCastOn;
        System.Windows.Forms.Timer netTimer, uiTimer;
        NotifyIcon tray;
        ContextMenuStrip trayMenu;
        ToolStripMenuItem miServer, miCastOn, miCastNow, miCastStatus, miStartWin, miStartTray;
        readonly EventWaitHandle showEvent;
        Icon appIcon;
        bool startHidden;
        bool exiting;
        bool tipShown;
        List<string> ipCache;
        DateTime ipCacheAt = DateTime.MinValue;

        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string RunName = "Stro-Deck";

        [DllImport("user32.dll")]
        static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        readonly string[] actionKeys =
        {
            "app", "url", "cmd", "powershell", "media", "key", "text",
            "lock", "sleep", "monitoroff", "shutdown", "restart", "none"
        };

        readonly string[] actionNames =
        {
            "Open app / file",
            "Open website",
            "Run CMD command",
            "Run PowerShell",
            "Media key",
            "Send keys",
            "Type text",
            "Lock PC",
            "Sleep",
            "Monitor off",
            "Shutdown",
            "Restart",
            "No action"
        };

        public MainForm(EventWaitHandle showHandle)
        {
            showEvent = showHandle;

            configPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "deck-config.txt");
            iconsDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "icons");
            backgroundsDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "backgrounds");
            cfg = DeckConfig.Load(configPath);
            cfg.Normalize();
            MigrateIcons();

            bool trayArg = false;
            foreach (string a in Environment.GetCommandLineArgs())
            {
                if (string.Equals(a, "--tray", StringComparison.OrdinalIgnoreCase)) trayArg = true;
            }
            startHidden = trayArg || cfg.StartInTray;

            Text = "Stro-Deck";
            BackColor = Bg;
            ForeColor = Fg;
            Font = new Font("Segoe UI", 9f);
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(1180, 800);
            MinimumSize = new Size(980, 660);
            FormBorderStyle = FormBorderStyle.None;
            MaximizeBox = true;
            Padding = new Padding(6);
            DoubleBuffered = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
            KeyPreview = true;

            appIcon = LoadAppIcon();
            Icon = appIcon;

            BuildRoot();
            RebuildGrid();

            caster = new Caster();
            caster.DeviceIp = cfg.CastIp;
            caster.Enabled = false;
            caster.Start();

            SetupTray();
            StartServer();
            UpdateCastStatus();

            netTimer = new System.Windows.Forms.Timer();
            netTimer.Interval = 30000;
            netTimer.Tick += delegate { RefreshUrl(); };
            netTimer.Start();

            uiTimer = new System.Windows.Forms.Timer();
            uiTimer.Interval = 2000;
            uiTimer.Tick += delegate { UpdateCastStatus(); };
            uiTimer.Start();

            WatchForShow();

            if (startHidden)
            {
                System.Windows.Forms.Timer hint = new System.Windows.Forms.Timer();
                hint.Interval = 1600;
                hint.Tick += delegate
                {
                    hint.Stop();
                    hint.Dispose();
                    ShowTrayTip();
                };
                hint.Start();
            }
        }

        Panel workspace, settings;
        UiButton navDeck, navSettings;
        Label heading;

        void BuildRoot()
        {
            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.ColumnCount = 2;
            root.RowCount = 2;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 196));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.BackColor = Bg;
            root.Margin = new Padding(0);
            Controls.Add(root);

            CardPanel side = new CardPanel();
            side.FillColor = Theme.PanelBg; side.BackColor = Theme.PanelBg; side.Radius = 18;
            side.Dock = DockStyle.Fill;
            side.Margin = new Padding(6, 6, 4, 6);
            side.Padding = new Padding(12);
            root.Controls.Add(side, 0, 0);
            root.SetRowSpan(side, 2);

            FlowLayoutPanel nav = new FlowLayoutPanel();
            nav.Dock = DockStyle.Top;
            nav.FlowDirection = FlowDirection.TopDown;
            nav.WrapContents = false;
            nav.Height = 410;
            side.Controls.Add(nav);
            FlowLayoutPanel lights = new FlowLayoutPanel();
            lights.Width = 164; lights.Height = 36; lights.WrapContents = false;
            lights.Margin = new Padding(0);
            lights.Controls.Add(WindowDot(Color.FromArgb(255, 95, 87), "Hide to tray", delegate { HideToTray(); }));
            lights.Controls.Add(WindowDot(Color.FromArgb(255, 189, 46), "Minimize", delegate { WindowState = FormWindowState.Minimized; }));
            lights.Controls.Add(WindowDot(Color.FromArgb(40, 200, 64), "Maximize / restore", delegate { ToggleMaximize(); }));
            nav.Controls.Add(lights);
            Label brand = new Label();
            brand.Text = "Stro-Deck"; brand.Font = new Font("Segoe UI", 17f, FontStyle.Bold);
            brand.ForeColor = Fg; brand.Width = 165; brand.Height = 38;
            nav.Controls.Add(brand);
            Label sub = new Label();
            sub.Text = "WORKSPACE"; sub.Font = new Font("Segoe UI", 8f, FontStyle.Bold);
            sub.ForeColor = Muted; sub.Width = 165; sub.Height = 34;
            nav.Controls.Add(sub);
            navDeck = NavButton("Deck editor", delegate { ShowWorkspace(false); });
            navSettings = NavButton("Settings", delegate { ShowWorkspace(true); });
            nav.Controls.Add(navDeck); nav.Controls.Add(navSettings);
            Label tools = new Label();
            tools.Text = "QUICK ACTIONS"; tools.ForeColor = Muted; tools.Width = 165; tools.Height = 32;
            tools.Font = sub.Font; nav.Controls.Add(tools);
            nav.Controls.Add(NavButton("Open display", delegate { OpenUrl(); }));
            nav.Controls.Add(NavButton("Copy link", delegate { CopyUrl(); }));
            UiButton more = NavButton("Windows & help", null);
            ContextMenuStrip options = new ContextMenuStrip();
            options.ForeColor = Fg; options.BackColor = CardBg;
            options.Renderer = new ToolStripProfessionalRenderer(new DarkMenuColors());
            options.Items.Add("Start with Windows", null, delegate { SetStartWithWindows(!IsStartWithWindows()); });
            options.Items.Add("Desktop shortcut", null, delegate { CreateDesktopShortcut(false); });
            options.Items.Add("Network security", null, delegate { MessageBox.Show(this, "Use a trusted private network. HTTP is not encrypted.", "Security"); });
            options.Items.Add(new ToolStripSeparator());
            options.Items.Add("Quit Stro-Deck", null, delegate { exiting = true; Close(); });
            more.Click += delegate { options.Show(more, new Point(0, more.Height)); };
            nav.Controls.Add(more);

            Label footer = new Label();
            footer.Dock = DockStyle.Bottom; footer.Height = 36;
            footer.ForeColor = Muted; footer.Text = "LOCAL WORKSPACE";
            side.Controls.Add(footer);

            Panel title = new Panel();
            title.Dock = DockStyle.Fill; title.Margin = new Padding(0);
            heading = new Label();
            heading.Text = "Control center"; heading.Font = new Font("Segoe UI", 18f, FontStyle.Bold);
            heading.ForeColor = Fg; heading.Dock = DockStyle.Fill; heading.TextAlign = ContentAlignment.MiddleLeft;
            heading.Padding = new Padding(18, 0, 0, 0);
            title.Controls.Add(heading);
            MouseEventHandler grab = delegate(object sender, MouseEventArgs e) {
                if (e.Button != MouseButtons.Left) return;
                ReleaseCapture(); SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero);
            };
            title.MouseDown += grab; heading.MouseDown += grab;
            title.DoubleClick += delegate { ToggleMaximize(); };
            heading.DoubleClick += delegate { ToggleMaximize(); };
            root.Controls.Add(title, 1, 0);

            Panel body = new Panel();
            body.Dock = DockStyle.Fill; body.Margin = new Padding(0);
            root.Controls.Add(body, 1, 1);
            workspace = new Panel(); workspace.Dock = DockStyle.Fill;
            TableLayoutPanel content = new TableLayoutPanel();
            content.Dock = DockStyle.Fill; content.ColumnCount = 1; content.RowCount = 2;
            content.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            content.RowStyles.Add(new RowStyle(SizeType.Absolute, 278));
            content.Controls.Add(BuildGridArea(), 0, 0);
            content.Controls.Add(BuildEditor(), 0, 1);
            workspace.Controls.Add(content);
            settings = new Panel(); settings.Dock = DockStyle.Fill; settings.AutoScroll = true;
            Control header = BuildHeader();
            header.Dock = DockStyle.Top; header.Height = 390;
            settings.Controls.Add(header);
            body.Controls.Add(settings); body.Controls.Add(workspace);
            ShowWorkspace(false);
        }

        UiButton NavButton(string text, EventHandler action)
        {
            UiButton b = (UiButton)MakeButton(text, 164, action);
            b.Height = 36; b.Margin = new Padding(0, 2, 0, 2); b.Radius = 9;
            b.DrawBorder = false; b.BackColor = Theme.PanelBg;
            b.TextAlign = ContentAlignment.MiddleLeft;
            return b;
        }

        UiButton WindowDot(Color color, string name, EventHandler action)
        {
            UiButton b = new UiButton();
            b.Width = 14; b.Height = 14; b.Radius = 7;
            b.Margin = new Padding(4, 8, 4, 0); b.BackColor = color;
            b.HoverColor = color; b.DrawBorder = false;
            b.AccessibleName = name; b.Click += action;
            return b;
        }

        void ToggleMaximize()
        {
            if (WindowState == FormWindowState.Maximized) WindowState = FormWindowState.Normal;
            else { MaximizedBounds = Screen.FromHandle(Handle).WorkingArea; WindowState = FormWindowState.Maximized; }
        }

        void ShowWorkspace(bool showSettings)
        {
            settings.Visible = showSettings; workspace.Visible = !showSettings;
            heading.Text = showSettings ? "Settings" : "Control center";
            navDeck.BackColor = showSettings ? Theme.PanelBg : Theme.Hover;
            navSettings.BackColor = showSettings ? Theme.Hover : Theme.PanelBg;
            navDeck.ForeColor = showSettings ? Fg : Accent;
            navSettings.ForeColor = showSettings ? Accent : Fg;
            navDeck.Invalidate(); navSettings.Invalidate();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.S)) { SaveCurrent(); return true; }
            if (keyData == (Keys.Control | Keys.O)) { OpenUrl(); return true; }
            if (keyData == (Keys.Control | Keys.Shift | Keys.C)) { CopyUrl(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg != 0x84 || (int)m.Result != 1 || WindowState != FormWindowState.Normal) return;
            Point p = PointToClient(Cursor.Position);
            const int b = 7;
            bool l = p.X <= b, r = p.X >= ClientSize.Width - b, t = p.Y <= b, d = p.Y >= ClientSize.Height - b;
            if (t && l) m.Result = (IntPtr)13;
            else if (t && r) m.Result = (IntPtr)14;
            else if (d && l) m.Result = (IntPtr)16;
            else if (d && r) m.Result = (IntPtr)17;
            else if (l) m.Result = (IntPtr)10;
            else if (r) m.Result = (IntPtr)11;
            else if (t) m.Result = (IntPtr)12;
            else if (d) m.Result = (IntPtr)15;
        }

        Control BuildHeader()
        {
            Panel host = new Panel();
            host.Dock = DockStyle.Fill;
            host.BackColor = Bg;
            host.Padding = new Padding(14, 10, 14, 6);
            host.Margin = new Padding(0);

            CardPanel card = new CardPanel();
            card.Dock = DockStyle.Fill;
            card.FillColor = PanelBg;
            card.BorderColor = Line;
            card.Margin = new Padding(0);
            host.Controls.Add(card);

            lblUrl = new Label();
            lblUrl.AutoSize = false;
            lblUrl.Location = new Point(20, 10);
            lblUrl.Size = new Size(650, 30);
            lblUrl.AutoEllipsis = true;
            lblUrl.Font = new Font("Segoe UI", 15f, FontStyle.Bold);
            lblUrl.ForeColor = Accent;
            lblUrl.BackColor = Color.Transparent;
            lblUrl.Text = "http://...";
            card.Controls.Add(lblUrl);

            lblStatus = new Label();
            lblStatus.AutoSize = false;
            lblStatus.Size = new Size(130, 22);
            lblStatus.Location = new Point(900, 15);
            lblStatus.TextAlign = ContentAlignment.MiddleRight;
            lblStatus.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            lblStatus.ForeColor = Muted;
            lblStatus.BackColor = Color.Transparent;
            lblStatus.Text = "\u25CF Offline";
            card.Controls.Add(lblStatus);

            lblSub = new Label();
            lblSub.AutoSize = false;
            lblSub.Location = new Point(22, 41);
            lblSub.Size = new Size(900, 28);
            lblSub.Font = new Font("Segoe UI", 8.25f);
            lblSub.ForeColor = Muted;
            lblSub.BackColor = Color.Transparent;
            lblSub.AutoEllipsis = true;
            lblSub.Text = "Open this link on your tablet / smart display (same Wi-Fi)  ·  closing this window keeps it running in the tray";
            card.Controls.Add(lblSub);

            FlowLayoutPanel bar1 = MakeBar(82);
            card.Controls.Add(bar1);
            bar1.Controls.Add(MiniLabel("SERVER"));
            bar1.Controls.Add(MakeButton("Copy link", 94, delegate { CopyUrl(); }));
            bar1.Controls.Add(MakeButton("Open in browser", 122, delegate { OpenUrl(); }));
            bar1.Controls.Add(MakeButton("Allow firewall", 112, delegate { AllowFirewall(); }));
            btnToggle = MakeButton("Stop server", 104, delegate { ToggleServer(); });
            bar1.Controls.Add(btnToggle);

            Label lc = SmallLabel("Cols", new Padding(12, 7, 4, 0));
            bar1.Controls.Add(lc);

            numCols = MakeNumber(cfg.Cols, 2, 6);
            numCols.ValueChanged += delegate { if (!loadingFields) ApplyGridSize(); };
            bar1.Controls.Add(numCols);

            Label lr = SmallLabel("Rows", new Padding(10, 7, 4, 0));
            bar1.Controls.Add(lr);

            numRows = MakeNumber(cfg.Rows, 1, 6);
            numRows.ValueChanged += delegate { if (!loadingFields) ApplyGridSize(); };
            bar1.Controls.Add(numRows);

            bar1.Controls.Add(SmallLabel("Pages", new Padding(10, 7, 4, 0)));
            numPages = MakeNumber(cfg.Pages, 1, 4);
            numPages.ValueChanged += delegate { if (!loadingFields) ApplyGridSize(); };
            bar1.Controls.Add(numPages);

            FlowLayoutPanel bar2 = MakeBar(175);
            card.Controls.Add(bar2);
            bar2.Controls.Add(MiniLabel("APPEARANCE"));
            bar2.Controls.Add(MakeButton("Background", 102, delegate { PickBackground(); }));

            Label lpos = SmallLabel("Position", new Padding(8, 7, 4, 0));
            bar2.Controls.Add(lpos);

            cmbBgPos = MakeCombo(110);
            cmbBgPos.Items.AddRange(new string[]
            {
                "center", "top", "bottom", "left", "right",
                "top left", "top right", "bottom left", "bottom right"
            });
            cmbBgPos.SelectedIndex = IndexOfPos(cfg.BackgroundPos);
            cmbBgPos.SelectedIndexChanged += delegate
            {
                if (loadingFields) return;
                cfg.BackgroundPos = cmbBgPos.Text;
                DeckConfig.Save(cfg, configPath);
                lblResult.Text = "Position: " + cmbBgPos.Text;
            };
            bar2.Controls.Add(cmbBgPos);

            bar2.Controls.Add(MakeButton("Remove", 78, delegate { ClearBackground(); }));

            lblBg = new Label();
            lblBg.AutoSize = false;
            lblBg.Width = 140;
            lblBg.Height = 22;
            lblBg.AutoEllipsis = true;
            lblBg.ForeColor = Muted;
            lblBg.BackColor = Color.Transparent;
            lblBg.TextAlign = ContentAlignment.MiddleLeft;
            lblBg.Margin = new Padding(9, 5, 0, 0);
            lblBg.Text = BackgroundLabel();
            bar2.Controls.Add(lblBg);

            Label lclock = SmallLabel("Clock", new Padding(10, 7, 4, 0));
            bar2.Controls.Add(lclock);

            cmbClock = MakeCombo(92);
            cmbClock.Items.AddRange(new string[] { "Bold", "Thin", "Minimal", "Hidden" });
            cmbClock.SelectedIndex = ClockStyleIndex(cfg.ClockStyle);
            cmbClock.SelectedIndexChanged += delegate
            {
                if (loadingFields) return;
                cfg.ClockStyle = ClockStyles[cmbClock.SelectedIndex];
                DeckConfig.Save(cfg, configPath);
                lblResult.Text = "Clock: " + cmbClock.Text;
            };
            bar2.Controls.Add(cmbClock);

            Label lfmt = SmallLabel("Format", new Padding(8, 7, 4, 0));
            bar2.Controls.Add(lfmt);

            cmbClockFmt = MakeCombo(78);
            cmbClockFmt.Items.AddRange(new string[] { "24-hour", "12-hour" });
            cmbClockFmt.SelectedIndex = (cfg.ClockFormat == "12") ? 1 : 0;
            cmbClockFmt.SelectedIndexChanged += delegate
            {
                if (loadingFields) return;
                cfg.ClockFormat = (cmbClockFmt.SelectedIndex == 1) ? "12" : "24";
                DeckConfig.Save(cfg, configPath);
                lblResult.Text = "Clock format: " + cmbClockFmt.Text;
            };
            bar2.Controls.Add(cmbClockFmt);

            FlowLayoutPanel bar3 = MakeBar(268);
            card.Controls.Add(bar3);
            bar3.Controls.Add(MiniLabel("CAST"));
            bar3.Controls.Add(SmallLabel("Display IP", new Padding(0, 7, 4, 0)));

            txtCastIp = MakeText();
            txtCastIp.Dock = DockStyle.None;
            txtCastIp.Width = 128;
            txtCastIp.Height = 22;
            txtCastIp.Margin = new Padding(0, 4, 8, 0);
            txtCastIp.Text = cfg.CastIp;
            txtCastIp.Leave += delegate { SaveCastIp(); };
            txtCastIp.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode != Keys.Enter) return;
                e.SuppressKeyPress = true;
                SaveCastIp();
                DoCastNow();
            };
            bar3.Controls.Add(txtCastIp);

            bar3.Controls.Add(MakeButton("Cast now", 90, delegate { DoCastNow(); }));

            chkCastOn = new UiCheck();
            chkCastOn.Text = "Keep casting";
            chkCastOn.Width = 116;
            chkCastOn.Margin = new Padding(2, 1, 8, 0);
            chkCastOn.Checked = cfg.CastOn;
            chkCastOn.CheckedChanged += delegate { if (!loadingFields) SetCastEnabled(chkCastOn.Checked); };
            bar3.Controls.Add(chkCastOn);

            lblCast = new Label();
            lblCast.AutoSize = false;
            lblCast.Width = 220;
            lblCast.Height = 22;
            lblCast.AutoEllipsis = true;
            lblCast.ForeColor = Muted;
            lblCast.BackColor = Color.Transparent;
            lblCast.TextAlign = ContentAlignment.MiddleLeft;
            lblCast.Margin = new Padding(4, 5, 0, 0);
            lblCast.Text = "\u25CF Off";
            bar3.Controls.Add(lblCast);

            card.Resize += delegate
            {
                lblStatus.Location = new Point(Math.Max(20, card.Width - 160), 15);
                lblUrl.Width = Math.Max(120, card.Width - 190);
                lblSub.Width = Math.Max(120, card.Width - 42);
                bar1.Width = Math.Max(120, card.Width - 36);
                bar2.Width = Math.Max(120, card.Width - 36);
                bar3.Width = Math.Max(120, card.Width - 36);
            };

            return host;
        }

        FlowLayoutPanel MakeBar(int y)
        {
            FlowLayoutPanel bar = new FlowLayoutPanel();
            bar.Location = new Point(18, y);
            bar.Size = new Size(800, 82);
            bar.WrapContents = true;
            bar.AutoScroll = false;
            bar.BackColor = Color.Transparent;
            bar.Margin = new Padding(0);
            return bar;
        }

        static Label MiniLabel(string text)
        {
            Label l = new Label();
            l.Text = text;
            l.AutoSize = false;
            l.Width = 80;
            l.Height = 22;
            l.TextAlign = ContentAlignment.MiddleLeft;
            l.ForeColor = Theme.AccentSoft;
            l.BackColor = Color.Transparent;
            l.Font = new Font("Segoe UI", 7.5f, FontStyle.Bold);
            l.Margin = new Padding(0, 6, 8, 0);
            return l;
        }

        static Label SmallLabel(string text, Padding margin)
        {
            Label l = new Label();
            l.Text = text;
            l.AutoSize = true;
            l.ForeColor = Muted;
            l.BackColor = Color.Transparent;
            l.Margin = margin;
            return l;
        }

        static NumericUpDown MakeNumber(int value, int min, int max)
        {
            NumericUpDown n = new NumericUpDown();
            n.Minimum = min;
            n.Maximum = max;
            n.Value = value;
            n.Width = 46;
            n.Height = 22;
            n.Margin = new Padding(0, 4, 8, 0);
            n.BackColor = CardBg;
            n.ForeColor = Fg;
            n.BorderStyle = BorderStyle.FixedSingle;
            return n;
        }

        static DarkCombo MakeCombo(int width)
        {
            DarkCombo c = new DarkCombo();
            c.Width = width;
            c.Margin = new Padding(0, 4, 8, 0);
            return c;
        }

        static Button MakeButton(string text, int width, EventHandler onClick)
        {
            UiButton b = new UiButton();
            b.Text = text;
            b.Width = width;
            b.Height = 28;
            b.Margin = new Padding(0, 1, 8, 0);
            b.BorderColor = Line;
            b.BackColor = CardBg;
            b.ForeColor = Fg;
            if (onClick != null) b.Click += onClick;
            return b;
        }

        Panel BuildGridArea()
        {
            Panel host = new Panel();
            host.Dock = DockStyle.Fill;
            host.BackColor = Bg;
            host.Padding = new Padding(14, 0, 14, 6);
            host.Margin = new Padding(0);

            CardPanel card = new CardPanel();
            card.Dock = DockStyle.Fill;
            card.FillColor = Theme.PanelBg;
            card.BackColor = Theme.PanelBg;
            card.BorderColor = Line;
            card.Padding = new Padding(10);
            card.Margin = new Padding(0);
            host.Controls.Add(card);

            tabBar = new FlowLayoutPanel();
            tabBar.Dock = DockStyle.Top;
            tabBar.Height = 36;
            tabBar.WrapContents = false;
            tabBar.AutoScroll = false;
            tabBar.BackColor = Color.Transparent;
            tabBar.Margin = new Padding(0);
            card.Controls.Add(tabBar);

            grid = new TableLayoutPanel();
            grid.Dock = DockStyle.Fill;
            grid.BackColor = Theme.PanelBg;
            grid.Margin = new Padding(0);
            card.Controls.Add(grid);
            grid.BringToFront();
            return host;
        }

        void RebuildTabs()
        {
            if (tabBar == null) return;
            tabBar.SuspendLayout();
            Control[] old = new Control[tabBar.Controls.Count];
            tabBar.Controls.CopyTo(old, 0);
            foreach (Control control in old) control.Dispose();
            tabBar.Controls.Clear();

            Label caption = new Label();
            caption.Text = "Your deck";
            caption.Width = 92;
            caption.Height = 26;
            caption.TextAlign = ContentAlignment.MiddleLeft;
            caption.ForeColor = Theme.AccentSoft;
            caption.BackColor = Color.Transparent;
            caption.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
            caption.Margin = new Padding(2, 5, 10, 0);
            tabBar.Controls.Add(caption);

            for (int i = 0; i < cfg.Pages; i++)
            {
                int targetPage = i;
                UiButton tab = new UiButton();
                tab.Text = "Page " + (i + 1);
                tab.Width = 86;
                tab.Height = 28;
                tab.Margin = new Padding(0, 3, 8, 0);
                tab.Radius = 14;
                tab.TabStop = false;
                bool current = i == page;
                tab.BackColor = current ? Theme.Hover : CardBg;
                tab.BorderColor = current ? Theme.Accent : Line;
                tab.ForeColor = current ? Color.FromArgb(220, 255, 240) : Muted;
                tab.Click += delegate
                {
                    SaveCurrent();
                    page = targetPage;
                    selected = targetPage * cfg.Cols * cfg.Rows;
                    RebuildGrid();
                };
                tabBar.Controls.Add(tab);
            }
            tabBar.ResumeLayout();
        }

        Panel BuildEditor()
        {
            Panel host = new Panel();
            host.Dock = DockStyle.Fill;
            host.BackColor = Bg;
            host.Padding = new Padding(14, 8, 14, 14);
            host.Margin = new Padding(0);

            CardPanel card = new CardPanel();
            card.Dock = DockStyle.Fill;
            card.FillColor = PanelBg;
            card.BorderColor = Line;
            card.Padding = new Padding(16);
            card.Margin = new Padding(0);
            host.Controls.Add(card);

            TableLayoutPanel t = new TableLayoutPanel();
            t.Dock = DockStyle.Fill;
            t.ColumnCount = 4;
            t.RowCount = 6;
            t.BackColor = PanelBg;
            t.Margin = new Padding(0);
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 70f));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 66f));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            t.RowStyles.Add(new RowStyle(SizeType.Absolute, 26f));
            t.RowStyles.Add(new RowStyle(SizeType.Absolute, 40f));
            t.RowStyles.Add(new RowStyle(SizeType.Absolute, 40f));
            t.RowStyles.Add(new RowStyle(SizeType.Absolute, 40f));
            t.RowStyles.Add(new RowStyle(SizeType.Absolute, 28f));
            t.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            card.Controls.Add(t);

            lblSection = new Label();
            lblSection.AutoSize = false;
            lblSection.Dock = DockStyle.Fill;
            lblSection.TextAlign = ContentAlignment.MiddleLeft;
            lblSection.ForeColor = Theme.AccentSoft;
            lblSection.BackColor = Color.Transparent;
            lblSection.Font = new Font("Segoe UI", 8f, FontStyle.Bold);
            lblSection.Margin = new Padding(0);
            lblSection.Text = "SELECTED TILE";
            t.Controls.Add(lblSection, 0, 0);
            t.SetColumnSpan(lblSection, 2);

            lblResult = new Label();
            lblResult.AutoSize = false;
            lblResult.Dock = DockStyle.Fill;
            lblResult.TextAlign = ContentAlignment.MiddleRight;
            lblResult.ForeColor = Muted;
            lblResult.BackColor = Color.Transparent;
            lblResult.AutoEllipsis = true;
            lblResult.Margin = new Padding(0);
            lblResult.Text = "Ready";
            t.Controls.Add(lblResult, 2, 0);
            t.SetColumnSpan(lblResult, 2);

            t.Controls.Add(FieldLabel("Label"), 0, 1);
            txtLabel = MakeText();
            t.Controls.Add(txtLabel, 1, 1);
            t.Controls.Add(FieldLabel("Icon"), 2, 1);
            txtIcon = MakeText();
            txtIcon.AllowDrop = true;
            txtIcon.DragEnter += delegate(object s, DragEventArgs e)
            {
                if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy;
            };
            txtIcon.DragDrop += delegate(object s, DragEventArgs e)
            {
                string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (files != null && files.Length > 0) SetIconFromFile(files[0]);
            };
            t.Controls.Add(txtIcon, 3, 1);

            t.Controls.Add(FieldLabel("Action"), 0, 2);
            cmbAction = new DarkCombo();
            cmbAction.Dock = DockStyle.Fill;
            cmbAction.Margin = new Padding(0, 6, 8, 6);
            cmbAction.Items.AddRange(actionNames);
            cmbAction.SelectedIndex = 0;
            cmbAction.SelectedIndexChanged += delegate { if (!loadingFields) UpdateHint(); };
            t.Controls.Add(cmbAction, 1, 2);

            t.Controls.Add(FieldLabel("Color"), 2, 2);
            btnColor = MakeButton("#73E0C9", 110, delegate { PickColor(); });
            btnColor.Dock = DockStyle.Fill;
            btnColor.Margin = new Padding(0, 6, 8, 6);
            t.Controls.Add(btnColor, 3, 2);

            t.Controls.Add(FieldLabel("Target"), 0, 3);
            txtTarget = MakeText();
            txtTarget.Margin = new Padding(0, 6, 8, 6);
            t.Controls.Add(txtTarget, 1, 3);
            t.SetColumnSpan(txtTarget, 3);

            lblHint = new Label();
            lblHint.AutoSize = false;
            lblHint.Dock = DockStyle.Fill;
            lblHint.ForeColor = Muted;
            lblHint.BackColor = Color.Transparent;
            lblHint.TextAlign = ContentAlignment.MiddleLeft;
            lblHint.AutoEllipsis = true;
            lblHint.Margin = new Padding(0);
            t.Controls.Add(lblHint, 0, 4);
            t.SetColumnSpan(lblHint, 4);

            FlowLayoutPanel actions = new FlowLayoutPanel();
            actions.Dock = DockStyle.Fill;
            actions.WrapContents = false;
            actions.AutoScroll = false;
            actions.WrapContents = true;
            actions.BackColor = Color.Transparent;
            actions.Margin = new Padding(0, 6, 0, 0);
            t.Controls.Add(actions, 0, 5);
            t.SetColumnSpan(actions, 4);
            actions.Controls.Add(MakeButton("Test action", 102, delegate { TestAction(); }));
            Button save = MakeButton("Save tile", 106, delegate { SaveCurrent(); });
            save.BackColor = Theme.Accent;
            save.ForeColor = Theme.Bg;
            UiButton saveStyle = save as UiButton;
            if (saveStyle != null) saveStyle.HoverColor = Theme.AccentSoft;
            actions.Controls.Add(save);
            actions.Controls.Add(MakeButton("Pick icon image", 124, delegate { PickIconImage(); }));

            lblNet = new Label();
            lblNet.AutoSize = false;
            lblNet.Width = 220;
            lblNet.Height = 26;
            lblNet.ForeColor = Theme.Dim;
            lblNet.BackColor = Color.Transparent;
            lblNet.TextAlign = ContentAlignment.MiddleLeft;
            lblNet.AutoEllipsis = true;
            lblNet.Margin = new Padding(12, 2, 0, 0);
            lblNet.Text = "Changes go live automatically  ·  no refresh needed on the display";
            actions.Controls.Add(lblNet);

            return host;
        }

        static Label FieldLabel(string text)
        {
            Label l = new Label();
            l.Text = text;
            l.Dock = DockStyle.Fill;
            l.ForeColor = Muted;
            l.BackColor = Color.Transparent;
            l.TextAlign = ContentAlignment.MiddleLeft;
            l.Margin = new Padding(0);
            return l;
        }

        static TextBox MakeText()
        {
            TextBox t = new TextBox();
            t.Dock = DockStyle.Fill;
            t.BorderStyle = BorderStyle.FixedSingle;
            t.BackColor = CardBg;
            t.ForeColor = Fg;
            t.Margin = new Padding(0, 6, 8, 6);
            return t;
        }

        // ---------- tray / background ----------

        void SetupTray()
        {
            trayMenu = new ContextMenuStrip();
            trayMenu.BackColor = Theme.CardBg;
            trayMenu.ForeColor = Fg;
            trayMenu.Font = new Font("Segoe UI", 9.5f);
            trayMenu.ShowImageMargin = false;
            trayMenu.Padding = new Padding(4);
            trayMenu.Renderer = new ToolStripProfessionalRenderer(new DarkMenuColors());


            ToolStripMenuItem open = new ToolStripMenuItem("Open editor");
            open.Font = new Font(trayMenu.Font, FontStyle.Bold);
            open.Click += delegate { ShowEditor(); };
            trayMenu.Items.Add(open);

            ToolStripMenuItem openPage = new ToolStripMenuItem("Open deck page");
            openPage.Click += delegate { OpenUrl(); };
            trayMenu.Items.Add(openPage);

            ToolStripMenuItem copy = new ToolStripMenuItem("Copy link");
            copy.Click += delegate { CopyUrl(); };
            trayMenu.Items.Add(copy);

            trayMenu.Items.Add(new ToolStripSeparator());

            miServer = new ToolStripMenuItem("Stop server");
            miServer.Click += delegate { ToggleServer(); };
            trayMenu.Items.Add(miServer);

            miCastOn = new ToolStripMenuItem("Keep casting to display");
            miCastOn.Click += delegate { SetCastEnabled(!cfg.CastOn); };
            trayMenu.Items.Add(miCastOn);

            miCastNow = new ToolStripMenuItem("Cast now");
            miCastNow.Click += delegate { DoCastNow(); };
            trayMenu.Items.Add(miCastNow);

            miCastStatus = new ToolStripMenuItem("Cast: Off");
            miCastStatus.Enabled = false;
            trayMenu.Items.Add(miCastStatus);

            trayMenu.Items.Add(new ToolStripSeparator());

            miStartWin = new ToolStripMenuItem("Start with Windows");
            miStartWin.Click += delegate { SetStartWithWindows(!IsStartWithWindows()); };
            trayMenu.Items.Add(miStartWin);

            miStartTray = new ToolStripMenuItem("Start in background");
            miStartTray.Click += delegate
            {
                cfg.StartInTray = !cfg.StartInTray;
                DeckConfig.Save(cfg, configPath);
                RefreshTrayState();
            };
            trayMenu.Items.Add(miStartTray);

            ToolStripMenuItem shortcut = new ToolStripMenuItem("Create desktop shortcut");
            shortcut.Click += delegate { CreateDesktopShortcut(false); };
            trayMenu.Items.Add(shortcut);

            trayMenu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem exit = new ToolStripMenuItem("Exit");
            exit.Click += delegate
            {
                exiting = true;
                Close();
            };
            trayMenu.Items.Add(exit);

            trayMenu.Opening += delegate { RefreshTrayState(); };

            tray = new NotifyIcon();
            tray.Icon = appIcon;
            tray.Text = "Stro-Deck";
            tray.Visible = true;
            tray.ContextMenuStrip = trayMenu;
            tray.MouseClick += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left) ShowEditor();
            };
            tray.BalloonTipClicked += delegate { ShowEditor(); };
        }

        void RefreshTrayState()
        {
            if (miServer != null)
                miServer.Text = (server != null && server.Running) ? "Stop server" : "Start server";
            if (miCastOn != null) miCastOn.Checked = cfg.CastOn;
            if (miStartWin != null) miStartWin.Checked = IsStartWithWindows();
            if (miStartTray != null) miStartTray.Checked = cfg.StartInTray;
            if (miCastStatus != null)
                miCastStatus.Text = "Cast: " + LocalAddresses.RedactIpv4(caster != null ? caster.LastStatus : "Off");
        }

        void UpdateCastStatus()
        {
            if (caster == null) return;
            string st = LocalAddresses.RedactIpv4(caster.LastStatus ?? "Off");

            if (lblCast != null)
            {
                string text = "\u25CF " + st;
                if (lblCast.Text != text) lblCast.Text = text;
                Color color = Muted;
                if (st.IndexOf("Casting", StringComparison.OrdinalIgnoreCase) >= 0) color = Accent;
                else if (st.IndexOf("not found", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         st.IndexOf("unreach", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         st.IndexOf("Timeout", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         st.IndexOf("Error", StringComparison.OrdinalIgnoreCase) >= 0) color = Theme.Danger;
                if (lblCast.ForeColor != color) lblCast.ForeColor = color;
            }

            if (miCastStatus != null)
            {
                string mt = "Cast: " + st;
                if (miCastStatus.Text != mt) miCastStatus.Text = mt;
            }
            if (miCastOn != null && miCastOn.Checked != cfg.CastOn) miCastOn.Checked = cfg.CastOn;

            if (tray != null)
            {
                string tip = "Stro-Deck";
                if (server != null && server.Running) tip += "  ·  Online";
                if (cfg.CastOn) tip += "  ·  Cast " + st;
                if (tip.Length > 63) tip = tip.Substring(0, 63);
                if (tray.Text != tip) tray.Text = tip;
            }
        }

        void ShowTrayTip()
        {
            if (tipShown || tray == null) return;
            tipShown = true;
            try
            {
                tray.ShowBalloonTip(3000, "Stro-Deck",
                    "Running in the background. Click the tray icon to open the editor.", ToolTipIcon.Info);
            }
            catch { }
        }

        void HideToTray()
        {
            SaveCurrent();
            Hide();
            ShowTrayTip();
        }

        public void ShowEditor()
        {
            if (InvokeRequired)
            {
                BeginInvoke(new MethodInvoker(ShowEditor));
                return;
            }
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Show();
            Activate();
            BringToFront();
            RefreshUrl();
            RefreshTrayState();
        }

        void WatchForShow()
        {
            if (showEvent == null) return;
            Thread th = new Thread(delegate()
            {
                while (true)
                {
                    try
                    {
                        if (!showEvent.WaitOne()) break;
                    }
                    catch { break; }
                    try
                    {
                        if (IsDisposed) break;
                        BeginInvoke(new MethodInvoker(ShowEditor));
                    }
                    catch { break; }
                }
            });
            th.IsBackground = true;
            th.Start();
        }

        void SetCastEnabled(bool on)
        {
            if (syncingCast) return;
            syncingCast = true;
            cfg.CastOn = on;
            if (chkCastOn != null) chkCastOn.Checked = on;
            DeckConfig.Save(cfg, configPath);
            if (caster != null)
            {
                caster.DeviceIp = cfg.CastIp;
                caster.Url = (server != null && server.Running) ? CurrentUrl() : "";
                caster.Enabled = on && server != null && server.Running;
                if (on) caster.Wake();
            }
            syncingCast = false;
            UpdateCastStatus();
            RefreshTrayState();
        }

        void SaveCastIp()
        {
            if (txtCastIp == null) return;
            string ip = txtCastIp.Text.Trim();
            if (ip == cfg.CastIp) return;
            cfg.CastIp = ip;
            DeckConfig.Save(cfg, configPath);
            if (caster != null)
            {
                caster.DeviceIp = ip;
                caster.Wake();
            }
            lblResult.Text = "Display IP saved";
        }

        void DoCastNow()
        {
            SaveCastIp();
            if (!cfg.CastOn) SetCastEnabled(true);
            if (caster != null)
            {
                caster.DeviceIp = cfg.CastIp;
                caster.Url = (server != null && server.Running) ? CurrentUrl() : "";
                caster.CastNow();
            }
            UpdateCastStatus();
        }

        bool IsStartWithWindows()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey, false))
                {
                    if (k == null) return false;
                    return k.GetValue(RunName) != null;
                }
            }
            catch { return false; }
        }

        void SetStartWithWindows(bool on)
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (k == null) return;
                    if (on) k.SetValue(RunName, "\"" + Application.ExecutablePath + "\" --tray");
                    else k.DeleteValue(RunName, false);
                }
                lblResult.Text = on ? "Will start with Windows" : "Start with Windows off";
                RefreshTrayState();
            }
            catch (Exception ex)
            {
                lblResult.Text = "Registry: " + ex.Message;
            }
        }

        void CreateDesktopShortcut(bool quiet)
        {
            object shell = null;
            object shortcut = null;
            try
            {
                string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                string lnk = Path.Combine(desktop, "Stro-Deck.lnk");
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null) throw new Exception("WScript.Shell unavailable");
                shell = Activator.CreateInstance(shellType);
                shortcut = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnk });
                Type st = shortcut.GetType();
                st.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { Application.ExecutablePath });
                st.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, new object[] { AppDomain.CurrentDomain.BaseDirectory });
                st.InvokeMember("IconLocation", BindingFlags.SetProperty, null, shortcut, new object[] { Application.ExecutablePath + ",0" });
                st.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut, new object[] { "Stro-Deck control center" });
                st.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
                if (!quiet && lblResult != null) lblResult.Text = "Desktop shortcut created";
            }
            catch (Exception ex)
            {
                if (!quiet && lblResult != null) lblResult.Text = "Shortcut: " + ex.Message;
            }
            finally
            {
                if (shortcut != null) { try { Marshal.ReleaseComObject(shortcut); } catch { } }
                if (shell != null) { try { Marshal.ReleaseComObject(shell); } catch { } }
            }
        }

        static Icon LoadAppIcon()
        {
            try
            {
                Icon i = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (i != null) return i;
            }
            catch { }
            return SystemIcons.Application;
        }

        // ---------- config / ui helpers ----------

        static readonly string[] ClockStyles = { "bold", "thin", "minimal", "hidden" };

        static int ClockStyleIndex(string s)
        {
            int i = Array.IndexOf(ClockStyles, (s ?? "").Trim().ToLowerInvariant());
            return i < 0 ? 0 : i;
        }

        static int IndexOfPos(string p)
        {
            string[] all = { "center", "top", "bottom", "left", "right", "top left", "top right", "bottom left", "bottom right" };
            int i = Array.IndexOf(all, (p ?? "").Trim().ToLowerInvariant());
            return i < 0 ? 0 : i;
        }

        static bool IsVideoExt(string ext)
        {
            ext = (ext ?? "").ToLowerInvariant();
            return ext == ".mp4" || ext == ".webm" || ext == ".mov" || ext == ".m4v";
        }

        static string FindFfmpeg()
        {
            string path = Environment.GetEnvironmentVariable("PATH");
            if (!string.IsNullOrEmpty(path))
            {
                foreach (string directory in path.Split(';'))
                {
                    if (directory.Trim().Length == 0) continue;
                    string candidate = Path.Combine(directory.Trim(), "ffmpeg.exe");
                    if (File.Exists(candidate)) return candidate;
                }
            }

            string packages = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                @"Microsoft\WinGet\Packages");
            if (Directory.Exists(packages))
            {
                string[] candidates = Directory.GetFiles(packages, "ffmpeg.exe", SearchOption.AllDirectories);
                if (candidates.Length > 0) return candidates[0];
            }
            return null;
        }

        static bool OptimizeVideo(string ffmpeg, string input, string output)
        {
            try
            {
                string filter = "scale='min(1280,iw)':'min(720,ih)':force_original_aspect_ratio=decrease,fps=30";
                ProcessStartInfo info = new ProcessStartInfo(ffmpeg);
                info.Arguments = "-hide_banner -loglevel error -y -i \"" + input +
                    "\" -an -c:v libx264 -preset veryfast -crf 27 -pix_fmt yuv420p " +
                    "-profile:v main -level 4.0 -vf \"" + filter +
                    "\" -movflags +faststart \"" + output + "\"";
                info.UseShellExecute = false;
                info.CreateNoWindow = true;
                info.RedirectStandardError = true;
                using (Process process = Process.Start(info))
                {
                    process.StandardError.ReadToEnd();
                    if (!process.WaitForExit(300000))
                    {
                        process.Kill();
                        process.WaitForExit();
                        return false;
                    }
                    return process.ExitCode == 0 && File.Exists(output) &&
                        new FileInfo(output).Length > 0;
                }
            }
            catch
            {
                return false;
            }
        }

        string BackgroundLabel()
        {
            if (string.IsNullOrEmpty(cfg.Background)) return "Background: none (black)";
            string n = cfg.Background.StartsWith("img:") || cfg.Background.StartsWith("vid:")
                ? cfg.Background.Substring(4) : cfg.Background;
            if (cfg.Background.StartsWith("vid:")) n = "\u25B6 " + n;
            return "Background: " + n;
        }

        static Color SafeColor(string hex, Color fallback)
        {
            try
            {
                if (string.IsNullOrEmpty(hex)) return fallback;
                return ColorTranslator.FromHtml(hex);
            }
            catch
            {
                return fallback;
            }
        }

        static string ToHex(Color c)
        {
            return "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2");
        }

        int ActionIndex()
        {
            int i = Array.IndexOf(actionKeys, (cfg.Buttons.Count > selected && selected >= 0)
                ? cfg.Buttons[selected].Action : "app");
            if (i < 0) i = 0;
            return i;
        }

        // ---------- grid ----------

        void RebuildGrid()
        {
            if (page >= cfg.Pages) page = cfg.Pages - 1;
            if (page < 0) page = 0;
            RebuildTabs();

            grid.SuspendLayout();
            Control[] old = new Control[grid.Controls.Count];
            grid.Controls.CopyTo(old, 0);
            foreach (Control c in old) c.Dispose();
            grid.Controls.Clear();
            grid.ColumnStyles.Clear();
            grid.RowStyles.Clear();
            grid.ColumnCount = cfg.Cols;
            grid.RowCount = cfg.Rows;
            for (int i = 0; i < cfg.Cols; i++)
                grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / cfg.Cols));
            for (int i = 0; i < cfg.Rows; i++)
                grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / cfg.Rows));

            int perPage = cfg.Cols * cfg.Rows;
            int baseIndex = page * perPage;
            cells = new Button[perPage];
            for (int i = 0; i < perPage; i++)
            {
                int idx = baseIndex + i;
                if (idx >= cfg.Buttons.Count) break;
                Button b = new DeckTile();
                b.Dock = DockStyle.Fill;
                b.Margin = new Padding(6);
                b.FlatStyle = FlatStyle.Flat;
                b.FlatAppearance.BorderSize = 1;
                b.FlatAppearance.BorderColor = Line;
                b.FlatAppearance.MouseOverBackColor = Theme.Hover;
                b.BackColor = CardBg;
                b.ForeColor = Fg;
                b.Font = new Font("Segoe UI Emoji", 10f);
                b.TextAlign = ContentAlignment.MiddleCenter;
                b.UseVisualStyleBackColor = false;
                b.Cursor = Cursors.Hand;
                b.Tag = idx;
                b.Click += delegate
                {
                    SaveCurrent();
                    SelectCell(idx);
                };
                b.MouseDown += delegate(object s2, MouseEventArgs e2)
                {
                    if (e2.Button == MouseButtons.Left) dragFrom = idx;
                };
                b.MouseMove += delegate(object s2, MouseEventArgs e2)
                {
                    if (e2.Button == MouseButtons.Left && dragFrom == idx && !dragging)
                    {
                        dragging = true;
                        try { b.DoDragDrop(idx.ToString(), DragDropEffects.Move); }
                        finally { dragging = false; dragFrom = -1; }
                    }
                };
                b.AllowDrop = true;
                b.DragEnter += delegate(object s2, DragEventArgs e2)
                {
                    if (e2.Data.GetDataPresent(DataFormats.Text)) e2.Effect = DragDropEffects.Move;
                };
                b.DragOver += delegate(object s2, DragEventArgs e2)
                {
                    if (e2.Data.GetDataPresent(DataFormats.Text)) e2.Effect = DragDropEffects.Move;
                };
                b.DragDrop += delegate(object s2, DragEventArgs e2)
                {
                    object d = e2.Data.GetData(DataFormats.Text);
                    int from;
                    if (d != null && int.TryParse(d.ToString(), out from)) MoveButton(from, idx);
                };
                cells[i] = b;
                grid.Controls.Add(b, i % cfg.Cols, i / cfg.Cols);
            }
            grid.ResumeLayout();

            if (selected >= cfg.Buttons.Count) selected = cfg.Buttons.Count - 1;
            if (selected < 0) selected = 0;
            if (selected < page * perPage || selected >= (page + 1) * perPage)
                selected = page * perPage;
            RefreshCells();
            SelectCell(selected);
        }

        void RefreshCells()
        {
            int perPage = cfg.Cols * cfg.Rows;
            int baseIndex = page * perPage;
            for (int i = 0; i < cells.Length; i++)
            {
                int index = baseIndex + i;
                if (index >= cfg.Buttons.Count) break;
                DeckButton b = cfg.Buttons[index];
                Button c = cells[i];
                if (c == null) continue;
                string icon = b.Icon ?? "";
                if (c.Image != null) { Image old = c.Image; c.Image = null; old.Dispose(); }
                if (icon.StartsWith("img:"))
                {
                    string file = Path.Combine(iconsDir, icon.Substring(4));
                    if (File.Exists(file))
                    {
                        try
                        {
                            using (Image tmp = Image.FromFile(file))
                            {
                                c.Image = new Bitmap(tmp, 44, 44);
                            }
                            c.Text = b.Label;
                            c.TextImageRelation = TextImageRelation.ImageAboveText;
                            c.ImageAlign = ContentAlignment.MiddleCenter;
                        }
                        catch
                        {
                            c.Text = b.Label;
                        }
                    }
                    else
                    {
                        c.Text = b.Label;
                    }
                }
                else
                {
                    c.Text = icon + "\n" + b.Label;
                    c.TextImageRelation = TextImageRelation.ImageBeforeText;
                }
                c.ForeColor = SafeColor(b.Color, Accent);
                bool sel = (index == selected);
                c.FlatAppearance.BorderSize = sel ? 2 : 1;
                c.FlatAppearance.BorderColor = sel ? Accent : Line;
                c.BackColor = sel ? Theme.Hover : CardBg;
                c.Invalidate();
            }
        }

        void SelectCell(int i)
        {
            if (cfg.Buttons.Count == 0) return;
            if (i < 0) i = 0;
            if (i >= cfg.Buttons.Count) i = cfg.Buttons.Count - 1;
            selected = i;
            int perPage = cfg.Cols * cfg.Rows;
            page = i / perPage;
            RebuildTabs();
            DeckButton b = cfg.Buttons[i];
            loadingFields = true;
            txtLabel.Text = b.Label;
            txtIcon.Text = b.Icon;
            int ai = Array.IndexOf(actionKeys, b.Action);
            cmbAction.SelectedIndex = ai >= 0 ? ai : 0;
            txtTarget.Text = b.Target;
            btnColor.Text = b.Color;
            btnColor.ForeColor = SafeColor(b.Color, Accent);
            lblSection.Text = "TILE " + (i % perPage + 1) + "  ·  PAGE " + (page + 1);
            UpdateHint();
            loadingFields = false;
            lblResult.Text = "Tile " + (i % perPage + 1) + " (page " + (page + 1) + ")";
            RefreshCells();
        }

        void UpdateHint()
        {
            int i = cmbAction.SelectedIndex;
            string key = (i >= 0 && i < actionKeys.Length) ? actionKeys[i] : "app";
            switch (key)
            {
                case "app":
                    lblHint.Text = "Examples:  chrome.exe   |   C:\\Windows\\notepad.exe   |   ms-settings:   |   C:\\folder";
                    break;
                case "url":
                    lblHint.Text = "Examples:  https://youtube.com   |   https://chat.openai.com";
                    break;
                case "cmd":
                    lblHint.Text = "Examples:  explorer %USERPROFILE%\\Desktop   |   start spotify";
                    break;
                case "powershell":
                    lblHint.Text = "Runs hidden.  Example:  Stop-Process -Name notepad   |   (New-Object -ComObject WScript.Shell).SendKeys([char]175)";
                    break;
                case "media":
                    lblHint.Text = "Keys:  play  |  next  |  prev  |  stop  |  mute  |  volup  |  voldown";
                    break;
                case "key":
                    lblHint.Text = "Combos:  win+shift+s   |   ctrl+shift+esc   |   alt+f4   |   win+d   |   f5";
                    break;
                case "text":
                    lblHint.Text = "Any text - it will be typed into the window that is currently focused.";
                    break;
                default:
                    lblHint.Text = "No target needed for this action.";
                    break;
            }
        }

        // ---------- files ----------

        void PickBackground()
        {
            using (OpenFileDialog d = new OpenFileDialog())
            {
                d.Title = "Pick a background - image, GIF or video";
                d.Filter = "Backgrounds|*.jpg;*.jpeg;*.png;*.webp;*.bmp;*.gif;*.mp4;*.webm;*.mov;*.m4v|" +
                    "Images & GIFs|*.jpg;*.jpeg;*.png;*.webp;*.bmp;*.gif|" +
                    "Videos|*.mp4;*.webm;*.mov;*.m4v|All files|*.*";
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    Directory.CreateDirectory(backgroundsDir);
                    string ext = Path.GetExtension(d.FileName).ToLowerInvariant();
                    if (ext.Length == 0) ext = ".jpg";
                    string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
                    bool isVideo = IsVideoExt(ext);
                    bool isAnimated = isVideo || ext == ".gif";
                    string ffmpeg = isAnimated ? FindFfmpeg() : null;
                    if (ffmpeg != null)
                    {
                        string optimizedName = "bg_" + stamp + ".mp4";
                        string optimizedPath = Path.Combine(backgroundsDir, optimizedName);
                        lblResult.Text = "Optimizing background for smooth playback...";
                        Cursor = Cursors.WaitCursor;
                        Application.DoEvents();
                        bool optimized;
                        try { optimized = OptimizeVideo(ffmpeg, d.FileName, optimizedPath); }
                        finally { Cursor = Cursors.Default; }
                        if (optimized)
                        {
                            cfg.Background = "vid:" + optimizedName;
                            lblResult.Text = "Video optimized for smooth cast playback";
                            DeckConfig.Save(cfg, configPath);
                            lblBg.Text = BackgroundLabel();
                            return;
                        }
                        if (File.Exists(optimizedPath)) File.Delete(optimizedPath);
                    }

                    string name = "bg_" + stamp + ext;
                    File.Copy(d.FileName, Path.Combine(backgroundsDir, name), true);
                    cfg.Background = (isVideo ? "vid:" : "img:") + name;
                    DeckConfig.Save(cfg, configPath);
                    lblBg.Text = BackgroundLabel();
                    lblResult.Text = isVideo
                        ? (ffmpeg == null ? "Video set; install ffmpeg for automatic cast optimization" : "Video set in original format")
                        : (isAnimated && ffmpeg == null ? "GIF set; install ffmpeg for cast optimization" : "Background set");
                }
                catch (Exception ex)
                {
                    lblResult.Text = "Error: " + ex.Message;
                }
            }
        }

        void ClearBackground()
        {
            cfg.Background = "";
            DeckConfig.Save(cfg, configPath);
            lblBg.Text = BackgroundLabel();
            lblResult.Text = "Background removed";
        }

        void PickIconImage()
        {
            using (OpenFileDialog d = new OpenFileDialog())
            {
                d.Title = "Pick an icon image";
                d.Filter = "Images|*.png;*.jpg;*.jpeg;*.gif;*.bmp;*.ico|All files|*.*";
                if (d.ShowDialog(this) != DialogResult.OK) return;
                SetIconFromFile(d.FileName);
            }
        }

        static Image LoadAny(string path)
        {
            if (Path.GetExtension(path).ToLowerInvariant() == ".ico")
            {
                using (Icon ico = new Icon(path, 256, 256)) return ico.ToBitmap();
            }
            return Image.FromFile(path);
        }

        static bool MakePng(string srcPath, string destPath, int size)
        {
            try
            {
                using (Image src = LoadAny(srcPath))
                {
                    using (Bitmap bmp = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
                    {
                        using (Graphics g = Graphics.FromImage(bmp))
                        {
                            g.Clear(Color.Transparent);
                            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            g.SmoothingMode = SmoothingMode.AntiAlias;
                            float s = Math.Min((float)size / src.Width, (float)size / src.Height);
                            int w = Math.Max(1, (int)(src.Width * s));
                            int h = Math.Max(1, (int)(src.Height * s));
                            g.DrawImage(src, (size - w) / 2, (size - h) / 2, w, h);
                        }
                        bmp.Save(destPath, System.Drawing.Imaging.ImageFormat.Png);
                    }
                }
                return true;
            }
            catch { return false; }
        }

        void MigrateIcons()
        {
            bool changed = false;
            foreach (DeckButton b in cfg.Buttons)
            {
                if (b.Icon == null || !b.Icon.StartsWith("img:")) continue;
                string name = b.Icon.Substring(4);
                if (!name.ToLowerInvariant().EndsWith(".ico")) continue;
                string src = Path.Combine(iconsDir, name);
                if (!File.Exists(src)) continue;
                string png = Path.ChangeExtension(name, ".png");
                if (MakePng(src, Path.Combine(iconsDir, png), 256))
                {
                    b.Icon = "img:" + png;
                    changed = true;
                }
            }
            if (changed) DeckConfig.Save(cfg, configPath);
        }

        void SetIconFromFile(string path)
        {
            try
            {
                Directory.CreateDirectory(iconsDir);
                string name = "icon_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".png";
                string dest = Path.Combine(iconsDir, name);
                if (!MakePng(path, dest, 256)) throw new Exception("Unsupported image file");
                txtIcon.Text = "img:" + name;
                lblResult.Text = "Image icon ready - press Save button";
            }
            catch (Exception ex)
            {
                lblResult.Text = "Error: " + ex.Message;
            }
        }

        void MoveButton(int from, int to)
        {
            if (from == to) return;
            if (from < 0 || to < 0 || from >= cfg.Buttons.Count || to >= cfg.Buttons.Count) return;
            DeckButton tmp = cfg.Buttons[from];
            cfg.Buttons[from] = cfg.Buttons[to];
            cfg.Buttons[to] = tmp;
            DeckConfig.Save(cfg, configPath);
            selected = to;
            RebuildGrid();
            lblResult.Text = "Moved to tile " + (to + 1);
        }

        void PickColor()
        {
            using (ColorDialog cd = new ColorDialog())
            {
                cd.FullOpen = true;
                cd.Color = SafeColor(btnColor.Text, Accent);
                if (cd.ShowDialog(this) == DialogResult.OK)
                {
                    btnColor.Text = ToHex(cd.Color);
                    btnColor.ForeColor = cd.Color;
                }
            }
        }

        // ---------- save / actions ----------

        DeckButton FromFields()
        {
            DeckButton b = new DeckButton();
            b.Label = txtLabel.Text.Trim().Length > 0 ? txtLabel.Text.Trim() : "Button";
            b.Icon = txtIcon.Text.Trim().Length > 0 ? txtIcon.Text.Trim() : "\u2022";
            b.Color = btnColor.Text.Trim();
            int i = cmbAction.SelectedIndex;
            b.Action = (i >= 0 && i < actionKeys.Length) ? actionKeys[i] : "app";
            b.Target = txtTarget.Text.Trim();
            return b;
        }

        void TestAction()
        {
            DeckButton b = FromFields();
            lblResult.Text = "Running...";
            Application.DoEvents();
            string msg = Runner.Run(b);
            lblResult.Text = msg;
        }

        void SaveCurrent()
        {
            if (selected < 0 || selected >= cfg.Buttons.Count) return;
            DeckButton b = cfg.Buttons[selected];
            DeckButton n = FromFields();
            b.Label = n.Label;
            b.Icon = n.Icon;
            b.Color = n.Color;
            b.Action = n.Action;
            b.Target = n.Target;
            DeckConfig.Save(cfg, configPath);
            RefreshCells();
            lblResult.Text = "Saved";
        }

        void ApplyGridSize()
        {
            cfg.Cols = (int)numCols.Value;
            cfg.Rows = (int)numRows.Value;
            cfg.Pages = (int)numPages.Value;
            cfg.Normalize();
            DeckConfig.Save(cfg, configPath);
            int perPage = cfg.Cols * cfg.Rows;
            if (selected >= cfg.Buttons.Count) selected = cfg.Buttons.Count - 1;
            if (selected < 0) selected = 0;
            page = selected / perPage;
            RebuildGrid();
        }

        // ---------- network / server ----------

        static List<string> ScanLocalIps()
        {
            return LocalAddresses.Discover();
        }

        List<string> GetLocalIps()
        {
            if (ipCache != null && (DateTime.UtcNow - ipCacheAt).TotalSeconds < 30) return ipCache;
            ipCache = ScanLocalIps();
            ipCacheAt = DateTime.UtcNow;
            return ipCache;
        }

        string CurrentUrl()
        {
            int port = server != null ? server.Port : 8090;
            return "http://" + GetLocalIps()[0] + ":" + port + "/";
        }

        void RefreshUrl()
        {
            if (server == null || !server.Running)
            {
                if (lblUrl.Text != "Server stopped") lblUrl.Text = "Server stopped";
                if (lblStatus.Text != "\u25CF Offline") lblStatus.Text = "\u25CF Offline";
                lblStatus.ForeColor = Theme.Dim;
                if (btnToggle != null) btnToggle.Text = "Start server";
                if (caster != null) caster.Enabled = false;
                return;
            }

            List<string> ips = GetLocalIps();
            int port = server.Port;
            string url = "http://" + ips[0] + ":" + port + "/";
            string displayUrl = LocalAddresses.FormatDisplayUrl();
            if (lblUrl.Text != displayUrl) lblUrl.Text = displayUrl;

            bool localOnly = ips.Count == 1 && ips[0] == "127.0.0.1";
            string sub = "Pair code: " + server.PairingCode + "  ·  ";
            sub += localOnly
                ? "No LAN interface detected. The actual local URL can be copied, but is hidden here."
                : "Actual URL is copied on request and used internally for casting; it is hidden here.";
            sub += "  ·  closing this window keeps it running in the tray";
            if (lblSub.Text != sub) lblSub.Text = sub;

            string status = localOnly ? "\u25CF Local only" : "\u25CF Online";
            if (lblStatus.Text != status) lblStatus.Text = status;
            lblStatus.ForeColor = localOnly ? Theme.Dim : Accent;

            if (caster != null)
            {
                caster.Url = url;
                caster.Enabled = cfg.CastOn;
            }
        }

        void StartServer()
        {
            if (server != null && server.Running) return;
            server = new DeckServer(8090, cfg);
            if (server.Start())
            {
                btnToggle.Text = "Stop server";
                RefreshUrl();
                if (caster != null && cfg.CastOn) caster.Wake();
            }
            else
            {
                lblUrl.Text = "Could not start server";
                lblSub.Text = "Could not start server: " + LocalAddresses.RedactIpv4(server.LastError);
                lblStatus.Text = "\u25CF Offline";
                lblStatus.ForeColor = Theme.Danger;
                btnToggle.Text = "Start server";
            }
        }

        void ToggleServer()
        {
            if (server != null && server.Running)
            {
                server.Stop();
                if (caster != null) caster.Enabled = false;
                lblUrl.Text = "Server stopped";
                lblSub.Text = "Server stopped.";
                lblStatus.Text = "\u25CF Offline";
                lblStatus.ForeColor = Theme.Dim;
                btnToggle.Text = "Start server";
            }
            else
            {
                StartServer();
            }
            UpdateCastStatus();
            RefreshTrayState();
        }

        void CopyUrl()
        {
            try
            {
                string url = CurrentUrl();
                Clipboard.SetText(url);
                lblSub.Text = "Current URL copied; pair code: " + (server != null ? server.PairingCode : "start server");
            }
            catch { lblSub.Text = "Could not copy the Stro-Deck URL."; }
        }

        void OpenUrl()
        {
            try { Process.Start(new ProcessStartInfo(CurrentUrl()) { UseShellExecute = true }); }
            catch { lblSub.Text = "Could not open the Stro-Deck page."; }
        }

        void AllowFirewall()
        {
            string args = "advfirewall firewall add rule name=\"Stro-Deck\" dir=in action=allow program=\"" +
                          Application.ExecutablePath + "\" protocol=TCP localport=8090-8109 enable=yes profile=private remoteip=localsubnet";
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("netsh", args);
                psi.UseShellExecute = true;
                psi.Verb = "runas";
                Process.Start(psi);
                lblSub.Text = "Firewall request opened. Approve only on a trusted private network.";
            }
            catch
            {
                lblSub.Text = "Firewall: permission was not granted. Use the Windows Firewall prompt on private networks only.";
            }
        }

        // ---------- window chrome ----------

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ClassStyle |= 0x20000;
                return cp;
            }
        }

        protected override void SetVisibleCore(bool value)
        {
            if (startHidden && !IsHandleCreated)
            {
                CreateHandle();
                base.SetVisibleCore(false);
                return;
            }
            base.SetVisibleCore(value);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!exiting && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                HideToTray();
                return;
            }

            SaveCurrent();
            if (netTimer != null) netTimer.Stop();
            if (uiTimer != null) uiTimer.Stop();
            if (caster != null) caster.Stop();
            if (server != null) server.Stop();
            if (tray != null)
            {
                tray.Visible = false;
                tray.Dispose();
                tray = null;
            }
            base.OnFormClosing(e);
        }
    }
}
