using System.Linq;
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
        DarkStepper numCols, numRows, numPages;
        UiCheck chkCastOn, chkAutoDisplay, chkHotspotLogin;
        volatile bool hotspotAllowed;
        DarkCombo displayChoices;
        Label savedDisplay;
        List<Caster.DisplayDevice> discoveredDisplays=new List<Caster.DisplayDevice>();
        System.Windows.Forms.Timer netTimer, uiTimer;
        NotifyIcon tray;
        ContextMenuStrip trayMenu;
        ToolStripMenuItem miServer, miCastOn, miCastNow, miCastStatus, miStartWin, miStartTray;
        readonly EventWaitHandle showEvent;
        Icon appIcon;
        bool startHidden;
        RegisteredWaitHandle showRegistration;
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr window,int command);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool FlashWindow(IntPtr window,bool invert);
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
            startHidden = trayArg && cfg.StartInTray;

            Text = "Stro-Deck";
            BackColor = Bg;
            ForeColor = Fg;
            Font = new Font("Segoe UI", 9f);
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(1280, 800);
            MinimumSize = new Size(1040, 720);
            FormBorderStyle = FormBorderStyle.Sizable;
            ShowInTaskbar = true;
            MinimizeBox = true;
            MaximizeBox = true;
            Padding = new Padding(6);
            DoubleBuffered = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
            KeyPreview = true;

            appIcon = LoadAppIcon();
            Icon = appIcon;

            BuildRoot();
            ApplyDarkContainers(this);
            RebuildGrid();

            caster = new Caster();
            caster.DeviceIp=cfg.CastIp;caster.Identity=cfg.CastIdentity;caster.AutoConnect=cfg.CastAuto;
            caster.Found+=delegate(Caster.DisplayDevice d){try{BeginInvoke(new MethodInvoker(delegate{
                if(!cfg.CastAuto||cfg.CastIdentity!=d.uuid||cfg.CastIp==d.host)return;
                cfg.CastIp=d.host;txtCastIp.Text=d.host;DeckConfig.Save(cfg,configPath);
            }));}catch{}};
            caster.Enabled = false;
            caster.Start();

            SetupTray();
            StartServer();
            hotspotAllowed=cfg.HotspotAtLogin;
            if(trayArg&&hotspotAllowed)ThreadPool.QueueUserWorkItem(delegate{
                for(int i=0;i<6&&!exiting&&hotspotAllowed;i++){
                    try{if(Caster.StartHotspot(delegate{return hotspotAllowed&&!exiting;})){caster.Wake();break;}}catch{}
                    for(int j=0;j<15&&!exiting&&hotspotAllowed;j++)Thread.Sleep(1000);
                }
            });
            if (cfg.VideoEnabled && VideoRelay.ValidUrl(cfg.VideoUrl)) { try { VideoRelay.Start(cfg.VideoUrl, cfg.VideoHeight); } catch { } }
            UpdateCastStatus();

            netTimer = new System.Windows.Forms.Timer();
            netTimer.Interval = 30000;
            netTimer.Tick += delegate { RefreshUrl(); };
            netTimer.Start();

            uiTimer = new System.Windows.Forms.Timer();
            uiTimer.Interval = 2000;
            uiTimer.Tick += delegate { if(!Visible||WindowState==FormWindowState.Minimized)return; UpdateCastStatus(); UpdateVideoStatus(); if(monitorPanel.Visible) RefreshMonitorCards(); if(padStatus!=null)padStatus.Text=PrecisionPad.Enabled?(PrecisionPad.Busy?"Connected / control active":"Enabled / waiting for a device"):"Trackpad off"; if(screenStatus!=null)screenStatus.Text=ScreenShare.Active?(ScreenShare.ControlEnabled?"Sharing active / remote control on":"Sharing active / view only"):"Sharing off"; };
            uiTimer.Start();
            StartUpdateSchedule();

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
        UiButton navDeck, navSettings, navVideo, navMonitor, navPlugins, navDevices, navUpdates, navScreen, navPad;
        Panel screenPanel, padPanel;
        Label screenStatus, padStatus;
        Panel monitorPanel, pluginPanel, devicePanel, updatePanel;
        Label[] monitorMetrics;
        Label updateStatus;
        ReleaseUpdate offeredUpdate;
        System.Windows.Forms.Timer updateTimer;
        int updateBusy;
        bool autoCheck, autoDownload;
        string autoDownloadedTag;
        Label automaticStatus;
        Panel videoSettings;
        TextBox videoUrl;
        DarkCombo videoQuality, videoMode;
        Label videoStatus;
        Label heading;

        void BuildRoot()
        {
            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.ColumnCount = 2;
            root.RowCount = 2;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 202));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.BackColor = Bg;
            root.Margin = new Padding(0);
            Controls.Add(root);

            CardPanel side = new CardPanel();
            side.FillColor = Theme.PanelBg; side.BackColor = Theme.PanelBg; side.Radius = 18;
            side.Dock = DockStyle.Fill;
            side.Margin = new Padding(6, 8, 8, 6);
            side.Padding = new Padding(12);
            root.Controls.Add(side, 0, 0);
            root.SetRowSpan(side, 2);

            FlowLayoutPanel nav = new DarkScrollFlow();
            nav.Dock = DockStyle.Fill;
            nav.AutoScroll = true;
            nav.FlowDirection = FlowDirection.TopDown;
            nav.WrapContents = false;
            nav.Padding = new Padding(0,0,0,8);
            nav.Resize += delegate { foreach(Control item in nav.Controls) item.Width=Math.Max(96,nav.ClientSize.Width-8-SystemInformation.VerticalScrollBarWidth); };
            side.Controls.Add(nav);
            Label brand = new Label();
            brand.Text = "Stro-Deck"; brand.Font = new Font("Segoe UI", 18f, FontStyle.Bold);
            brand.ForeColor = Fg; brand.Width = 156; brand.Height = 48; brand.TextAlign = ContentAlignment.MiddleLeft;
            nav.Controls.Add(brand);
            Label sub = new Label();
            sub.Text = "WORKSPACE"; sub.Font = new Font("Segoe UI", 8f, FontStyle.Bold);
            sub.ForeColor = Muted; sub.Width = 165; sub.Height = 34;
            nav.Controls.Add(sub);
            navDeck = NavButton("Deck editor", delegate { ShowWorkspace(false); });
            navSettings = NavButton("Settings", delegate { ShowWorkspace(true); });
            nav.Controls.Add(navDeck);
            navVideo = NavButton("Video display", delegate { ShowVideoSettings(); });
            nav.Controls.Add(navVideo);
            navScreen=NavButton("Screen Sharing",delegate{ShowPage(screenPanel,navScreen,"Screen Sharing");});nav.Controls.Add(navScreen);
            navPad=NavButton("Precision Trackpad",delegate{ShowPage(padPanel,navPad,"Precision Trackpad");});nav.Controls.Add(navPad);
            navMonitor = NavButton("PC Monitor", delegate { ShowPage(monitorPanel, navMonitor, "PC Monitor"); });
            navPlugins = NavButton("Plugin Store", delegate { ShowPage(pluginPanel, navPlugins, "Plugin Store"); });
            navDevices = NavButton("Device Profiles", delegate { ShowPage(devicePanel, navDevices, "Device Profiles"); });
            navUpdates = NavButton("Updates", delegate { ShowPage(updatePanel, navUpdates, "Software Update"); });
            nav.Controls.Add(navMonitor); nav.Controls.Add(navPlugins); nav.Controls.Add(navDevices); nav.Controls.Add(navUpdates); nav.Controls.Add(navSettings);
            Label tools = new Label();
            tools.Text = "QUICK ACTIONS"; tools.ForeColor = Muted; tools.Width = 165; tools.Height = 32;
            tools.Font = sub.Font; nav.Controls.Add(tools);
            nav.Controls.Add(NavButton("Open display", delegate { OpenUrl(); }));
            nav.Controls.Add(NavButton("Copy link", delegate { CopyUrl(); }));
            UiButton more = NavButton("Windows & help", null);
            ContextMenuStrip options = new UiPopup();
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
            nav.BringToFront();

            Panel title = new Panel();
            title.Dock = DockStyle.Fill; title.Margin = new Padding(0);
            heading = new Label();
            heading.Text = "Control center"; heading.Font = new Font("Segoe UI", 18f, FontStyle.Bold);
            heading.ForeColor = Fg; heading.Dock = DockStyle.Fill; heading.TextAlign = ContentAlignment.MiddleLeft;
            heading.Padding = new Padding(18, 0, 0, 0);
            title.Controls.Add(heading);
            title.BackColor = Bg;
            root.Controls.Add(title, 1, 0);

            Panel body = new Panel();
            body.Dock = DockStyle.Fill; body.Margin = new Padding(0);
            root.Controls.Add(body, 1, 1);
            workspace = new Panel(); workspace.Dock = DockStyle.Fill;
            TableLayoutPanel content = new TableLayoutPanel();
            content.Dock = DockStyle.Fill; content.ColumnCount = 2; content.RowCount = 1;
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 315));
            content.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            content.Controls.Add(BuildGridArea(), 0, 0);
            content.Controls.Add(BuildEditor(), 1, 0);
            content.Resize += delegate {content.ColumnStyles[1].Width=Math.Max(300,Math.Min(460,content.ClientSize.Width*0.29f));};
            workspace.Controls.Add(content);
            settings = new DarkScrollPanel(); settings.Dock = DockStyle.Fill; settings.AutoScroll = true;
            Control header = BuildHeader();
            header.Dock = DockStyle.Top; header.Height = 900;
            settings.Resize += delegate { header.Width = Math.Max(0,settings.ClientSize.Width-SystemInformation.VerticalScrollBarWidth); header.Height = Math.Max(900,settings.ClientSize.Height); };
            settings.Controls.Add(header);
            videoSettings = BuildVideoSettings(); videoSettings.Dock = DockStyle.Fill;
            screenPanel=BuildScreenSharing();padPanel=BuildTrackpad();
            monitorPanel = BuildMonitor(); pluginPanel = BuildPlugins(); devicePanel = BuildDevices(); updatePanel = BuildUpdates();
            foreach (Panel panel in new Panel[] {monitorPanel,pluginPanel,devicePanel,updatePanel,screenPanel,padPanel}) {panel.Dock=DockStyle.Fill; body.Controls.Add(panel);}
            body.Controls.Add(videoSettings); body.Controls.Add(settings); body.Controls.Add(workspace);
            ShowWorkspace(false);
        }

        UiButton NavButton(string text, EventHandler action)
        {
            UiButton b = (UiButton)MakeButton(text, 164, action);
            b.Height = 36; b.Width = 156; b.Margin = new Padding(0, 2, 0, 2); b.Radius = 10; b.Font = new Font("Segoe UI", 10f);
            b.DrawBorder = false; b.BackColor = Theme.PanelBg;
            b.TextAlign = ContentAlignment.MiddleLeft;
            return b;
        }

        UiButton WindowControl(string name, string glyph, EventHandler action, bool close)
        {
            UiButton b = new UiButton();
            b.Width = 44; b.Height = 38; b.Radius = 8; b.Margin = new Padding(1, 0, 1, 0);
            b.BackColor = Bg; b.HoverColor = close ? Color.FromArgb(190, 42, 52) : Theme.Hover;
            b.DrawBorder = false; b.ForeColor = Fg; b.Text = glyph;
            b.Font = new Font("Segoe UI", 15f); b.AccessibleName = name; b.Click += action;
            return b;
        }

        void ToggleMaximize()
        {
            if (WindowState == FormWindowState.Maximized) WindowState = FormWindowState.Normal;
            else { MaximizedBounds = Screen.FromHandle(Handle).WorkingArea; WindowState = FormWindowState.Maximized; }
        }

        void ShowPage(Panel target, UiButton selectedNav, string title)
        {
            foreach (Panel p in new Panel[] {workspace,settings,videoSettings,monitorPanel,pluginPanel,devicePanel,updatePanel,screenPanel,padPanel}) p.Visible = p == target;
            foreach (UiButton b in new UiButton[] {navDeck,navSettings,navVideo,navMonitor,navPlugins,navDevices,navUpdates,navScreen,navPad})
            {
                b.BackColor = b == selectedNav ? Theme.Hover : Theme.PanelBg;
                b.ForeColor = b == selectedNav ? Accent : Fg; b.Invalidate();
            }
            target.BringToFront(); heading.Text=title;
        }
        void ShowWorkspace(bool showSettings) { ShowPage(showSettings?settings:workspace,showSettings?navSettings:navDeck,showSettings?"Settings":"Control center"); }
        void ShowVideoSettings() { ShowPage(videoSettings,navVideo,"Video display"); UpdateVideoStatus(); }

        FlowLayoutPanel FeaturePage(out Panel host, string title, string detail)
        {
            host = new Panel(); host.Padding = new Padding(12,0,12,12);
            CardPanel card = new CardPanel(); card.Dock=DockStyle.Fill; card.Padding=new Padding(22);
            host.Controls.Add(card);
            FlowLayoutPanel flow = new DarkScrollFlow(); flow.Dock=DockStyle.Fill;
            flow.FlowDirection=FlowDirection.TopDown; flow.WrapContents=false; flow.AutoScroll=true;
            card.Controls.Add(flow);
            Label h=FieldLabel(title); h.AutoSize=false; h.Width=650; h.Height=40; h.Font=new Font("Segoe UI",18f,FontStyle.Bold); h.ForeColor=Fg; flow.Controls.Add(h);
            Label d=FieldLabel(detail); d.AutoSize=false; d.Width=650; d.Height=58; flow.Controls.Add(d);
            flow.Resize+=delegate {ResizeFeatureRows(flow);};
            flow.ControlAdded+=delegate {ResizeFeatureRows(flow);};
            return flow;
        }
        static void ApplyDarkContainers(Control parent)
        {
            foreach(Control child in parent.Controls)
            {
                if(child is Panel || child is TableLayoutPanel || child is FlowLayoutPanel)
                {
                    if(!(child is CardPanel) && !(child is DarkStepper) &&
                        (child.BackColor==SystemColors.Control || child.BackColor==SystemColors.Window || child.BackColor==Color.Transparent))
                        child.BackColor=parent.BackColor;
                    child.ForeColor=Fg;
                }
                ApplyDarkContainers(child);
            }
        }
        static void ResizeFeatureRows(FlowLayoutPanel flow)
        {
            int width=Math.Max(180,flow.ClientSize.Width-SystemInformation.VerticalScrollBarWidth-8);
            foreach(Control child in flow.Controls)
            {
                if(child.Width!=width)child.Width=width;
                child.Dock=DockStyle.None;
                child.Anchor=AnchorStyles.Top|AnchorStyles.Left;
                child.Margin=new Padding(0,3,0,5);
            }
        }
        Panel BuildTrackpad()
        {
            Panel host;FlowLayoutPanel f=FeaturePage(out host,"Precision Trackpad","Use a paired phone or tablet as a wireless multi-finger trackpad. No video stream is needed. Enable control here, then open the Trackpad profile.");
            Label details=FieldLabel("One finger: move, tap, hold and drag. Two fingers: scroll, pinch zoom, right click. Three and four fingers: customizable Windows gestures.");details.Height=64;f.Controls.Add(details);
            Button enable=MakeButton("Enable trackpad",210,delegate{
                if(server==null||!server.Running){MessageBox.Show(this,"Start the local server first.");return;}
                if(MessageBox.Show(this,"Allow one paired browser on this private LAN to control your PC? Screen sharing with remote input will be stopped.","Precision Trackpad",MessageBoxButtons.YesNo,MessageBoxIcon.Warning)!=DialogResult.Yes)return;
                if(ScreenShare.ControlEnabled)ScreenShare.Stop();
                PrecisionPad.Start();
            });
            enable.BackColor=Theme.Accent;enable.ForeColor=Bg;((UiButton)enable).HoverColor=Theme.AccentSoft;f.Controls.Add(enable);
            f.Controls.Add(MakeButton("Disable trackpad",210,delegate{PrecisionPad.Stop();}));
            f.Controls.Add(MakeButton("Copy trackpad link",210,delegate{Clipboard.SetText(CurrentUrl()+"?profile=trackpad&view=trackpad");}));
            padStatus=FieldLabel("Trackpad off");padStatus.Height=40;f.Controls.Add(padStatus);
            Label safety=FieldLabel("Control is off by default and stops when the server or application exits. Use only a trusted private network. Gesture preferences are stored on each device.");safety.Height=70;f.Controls.Add(safety);
            return host;
        }
        Panel BuildScreenSharing()
        {
            Panel host; FlowLayoutPanel f=FeaturePage(out host,"Share your PC screen","Mirror a Windows display using low-latency H.264 video at up to 30 FPS. Sharing stays active until stopped or the app exits. Use a trusted private network only.");
            Label choose=FieldLabel("Select display");choose.Height=24;f.Controls.Add(choose);
            DarkCombo monitors=new DarkCombo();monitors.Height=40;f.Controls.Add(monitors);
            Action refresh=delegate {monitors.SelectedIndex=-1;monitors.Items.Clear();foreach(Screen s in Screen.AllScreens)monitors.Items.Add(s.DeviceName+(s.Primary?" (Primary)":"")+"  "+s.Bounds.Width+" x "+s.Bounds.Height);if(monitors.Items.Count>0)monitors.SelectedIndex=0;};
            refresh();
            f.Controls.Add(MakeButton("Refresh displays",210,delegate{refresh();}));
            Label qualityLabel=FieldLabel("Streaming quality");qualityLabel.Height=24;f.Controls.Add(qualityLabel);
            DarkCombo quality=new DarkCombo();quality.Height=40;quality.Items.AddRange(new string[]{"720p / 30 FPS - low bandwidth","1080p / 30 FPS - high quality","1440p / 30 FPS - high detail"});quality.SelectedIndex=1;f.Controls.Add(quality);
            UiCheck input=new UiCheck();input.Text="Allow remote mouse and keyboard input";input.Height=34;f.Controls.Add(input);
            Button start=MakeButton("Start sharing",240,delegate{
                Screen[] screens=Screen.AllScreens;if(monitors.SelectedIndex<0||monitors.SelectedIndex>=screens.Length)return;
                if(MessageBox.Show(this,"Paired devices on this LAN can view this screen"+(input.Checked?" and control your PC":"")+". Start sharing until manually stopped?","Screen Sharing",MessageBoxButtons.YesNo,MessageBoxIcon.Warning)!=DialogResult.Yes)return;
                if(input.Checked)PrecisionPad.Stop();
                ScreenShare.Start(screens[monitors.SelectedIndex].DeviceName,input.Checked,new int[]{720,1080,1440}[quality.SelectedIndex]);screenStatus.Text="Sharing active. Stop at any time.";});
            start.BackColor=Theme.Accent;start.ForeColor=Bg;((UiButton)start).HoverColor=Theme.AccentSoft;f.Controls.Add(start);
            f.Controls.Add(MakeButton("Stop sharing",210,delegate{ScreenShare.Stop();screenStatus.Text="Sharing off";}));
            f.Controls.Add(MakeButton("Copy screen link",210,delegate{Clipboard.SetText(CurrentUrl()+"?view=screen");}));
            f.Controls.Add(MakeButton("Windows display settings",230,delegate{Process.Start("ms-settings:display");}));
            screenStatus=FieldLabel("Sharing off");screenStatus.Height=35;f.Controls.Add(screenStatus);
            Label info=FieldLabel("To extend your desktop, connect a physical or supported virtual display in Windows first, then select it here. This app does not install a virtual display driver. Native Windows touch is available on supported applications, with a scroll mode for older apps.");info.Height=90;f.Controls.Add(info);
            return host;
        }
        Panel BuildMonitor()
        {
            Panel host;FlowLayoutPanel f=FeaturePage(out host,"PC Monitor","Customize the glass tiles on every connected display. Changes take effect after saving.");
            MonitorLayout draft=MonitorLayout.Get();
            Label note=FieldLabel("CPU package telemetry uses NVIDIA FrameView when available, with existing sensor providers as fallback. Missing readings are never estimated.");note.Height=45;f.Controls.Add(note);
            CardPanel card;TableLayoutPanel settings=SettingsCard(out card,"Display layout","Choose the grid and resource usage",5);
            card.Dock=DockStyle.None;card.Height=310;card.Width=650;f.Controls.Add(card);
            DarkCombo cols=new DarkCombo();cols.Items.AddRange(new string[]{"2 columns","3 columns","4 columns","5 columns","6 columns"});cols.SelectedIndex=draft.columns-2;SettingsRow(settings,2,"Columns",cols);
            DarkCombo size=new DarkCombo();size.Items.AddRange(new string[]{"Compact","Balanced","Large"});size.SelectedIndex=draft.size=="compact"?0:draft.size=="large"?2:1;SettingsRow(settings,3,"Tile size",size);
            DarkCombo refresh=new DarkCombo();refresh.Items.AddRange(new string[]{"0.5 sec","1 sec","2 sec"});refresh.SelectedIndex=draft.interval==500?0:draft.interval==2000?2:1;SettingsRow(settings,4,"Refresh",refresh);
            DarkCombo background=new DarkCombo();background.Items.AddRange(new string[]{"Static gradient","Still background / video poster"});background.SelectedIndex=draft.background=="image"?1:0;SettingsRow(settings,5,"Background",background);
            DarkStepper glass=MakeNumber(draft.opacity,30,85);SettingsRow(settings,6,"Tile opacity %",glass);
            Label title=FieldLabel("Metrics and order");title.Font=new Font("Segoe UI",13f,FontStyle.Bold);title.Height=32;f.Controls.Add(title);
            Label hint=FieldLabel("Select a metric, then show/hide it or move it. Checked entries appear on the display.");hint.Height=42;f.Controls.Add(hint);
            DarkCombo metric=new DarkCombo();metric.Height=40;f.Controls.Add(metric);
            List<string> order=new List<string>(draft.metrics);
            foreach(string k in MonitorLayout.Keys)if(!order.Contains(k))order.Add(k);
            HashSet<string> visible=new HashSet<string>(draft.metrics);
            Action<int> refreshList=delegate(int index){
                metric.SelectedIndex=-1;metric.Items.Clear();
                foreach(string k in order)metric.Items.Add((visible.Contains(k)?"[On]  ":"[Off]  ")+MonitorLayout.Names[Array.IndexOf(MonitorLayout.Keys,k)]);
                metric.SelectedIndex=Math.Max(0,Math.Min(order.Count-1,index));
            };
            refreshList(0);
            f.Controls.Add(MakeButton("Show / hide selected metric",260,delegate{int i=metric.SelectedIndex;if(i<0)return;string k=order[i];if(visible.Contains(k)){if(visible.Count>1)visible.Remove(k);}else visible.Add(k);refreshList(i);}));
            TableLayoutPanel move=new TableLayoutPanel();move.ColumnCount=2;move.RowCount=1;move.Height=42;move.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));move.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
            Button up=MakeButton("Move up",120,delegate{int i=metric.SelectedIndex;if(i>0){string k=order[i];order.RemoveAt(i);order.Insert(i-1,k);refreshList(i-1);}});
            Button down=MakeButton("Move down",120,delegate{int i=metric.SelectedIndex;if(i>=0&&i<order.Count-1){string k=order[i];order.RemoveAt(i);order.Insert(i+1,k);refreshList(i+1);}});
            up.Dock=down.Dock=DockStyle.Fill;move.Controls.Add(up,0,0);move.Controls.Add(down,1,0);f.Controls.Add(move);
            Label status=FieldLabel("Layout ready");status.Height=30;
            Button save=MakeButton("Save monitor layout",220,delegate{
                try{MonitorLayout.Save(new MonitorLayout{metrics=order.FindAll(delegate(string k){return visible.Contains(k);}).ToArray(),columns=cols.SelectedIndex+2,size=new string[]{"compact","balanced","large"}[size.SelectedIndex],interval=new int[]{500,1000,2000}[refresh.SelectedIndex],background=background.SelectedIndex==1?"image":"gradient",opacity=glass.Value});status.Text="Saved. Connected displays update automatically.";}
                catch(Exception ex){status.Text="Save failed: "+ex.Message;}
            });
            save.BackColor=Accent;save.ForeColor=Bg;f.Controls.Add(save);f.Controls.Add(status);
            f.Controls.Add(MakeButton("Reset to recommended layout",240,delegate{MonitorLayout d=MonitorLayout.Default();order=new List<string>(d.metrics);foreach(string k in MonitorLayout.Keys)if(!order.Contains(k))order.Add(k);visible=new HashSet<string>(d.metrics);cols.SelectedIndex=2;size.SelectedIndex=1;refresh.SelectedIndex=1;background.SelectedIndex=d.background=="image"?1:0;glass.Value=d.opacity;refreshList(0);status.Text="Defaults selected. Save to apply.";}));
            f.Controls.Add(MakeButton("Open monitor on display",210,delegate{Process.Start(CurrentUrl()+"?view=monitor");}));
            f.Controls.Add(MakeButton("CPU sensor provider / setup",230,delegate{
                string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Stro-Deck","sensor-provider-v0.9.6","LibreHardwareMonitor.exe");
                MessageBox.Show(this,"Use LibreHardwareMonitor with the official compatible sensor driver. Approve the driver's normal installer only if you trust it. In the sensor app, enable the remote web server bound to localhost (127.0.0.1), port 8085. Do not expose it to your network. Stro-Deck will read CPU temperature automatically.","CPU sensor setup");
                if(File.Exists(path))Process.Start("explorer.exe","/select,\""+path+"\"");
                else Process.Start("https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/releases");
            }));
            Label live=FieldLabel("Live sensor preview");live.Height=30;f.Controls.Add(live);
            monitorMetrics=new Label[MonitorLayout.Keys.Length];
            TableLayoutPanel cards=new TableLayoutPanel();cards.ColumnCount=2;cards.RowCount=8;cards.Width=640;cards.Height=640;
            cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
            for(int i=0;i<8;i++)cards.RowStyles.Add(new RowStyle(SizeType.Percent,12.5f));
            string[] names=MonitorLayout.Names;
            for(int i=0;i<names.Length;i++){CardPanel tile=new CardPanel();tile.FillColor=CardBg;tile.Dock=DockStyle.Fill;tile.Padding=new Padding(10);tile.Margin=new Padding(4);Label name=FieldLabel(names[i]);name.Dock=DockStyle.Top;name.Height=23;Label value=FieldLabel("Unavailable");value.Dock=DockStyle.Fill;value.Font=new Font("Segoe UI",16f,FontStyle.Bold);value.ForeColor=Accent;tile.Controls.Add(value);tile.Controls.Add(name);cards.Controls.Add(tile,i%2,i/2);monitorMetrics[i]=value;}
            f.Controls.Add(cards);
            return host;
        }
        void RefreshMonitorCards()
        {
            MonitorSample s=PcMonitor.Snapshot();double?[] values={s.cpu,s.cpuTemp,s.cpuClock,s.cpuPower,s.gpu,s.gpuTemp,s.vram,s.gpuPower,s.gpuClock,s.gpuFan,s.memory,s.ramUsed,s.disk,s.diskFree,s.receive,s.transmit};
            string[] units={"%"," \u00b0C"," MHz"," W","%"," \u00b0C"," MB"," W"," MHz","%","%"," GB","%"," GB"," KB/s"," KB/s"};
            for(int i=0;i<values.Length;i++)monitorMetrics[i].Text=values[i].HasValue?values[i].Value.ToString("0.0",System.Globalization.CultureInfo.InvariantCulture)+units[i]:"Unavailable";
        }
        void ApplyPluginTile(DeckButton item)
        {
            if(selected<0||selected>=cfg.Buttons.Count)return;
            if(MessageBox.Show(this,"Replace the selected tile with "+item.Label+"?","Apply extension",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
            cfg.Buttons[selected]=new DeckButton {Label=item.Label,Icon=item.Icon,Color=item.Color,Action=item.Action,Target=item.Target};
            DeckConfig.Save(cfg,configPath); RebuildGrid(); ShowWorkspace(false);
        }
        Panel BuildPlugins()
        {
            Panel host; FlowLayoutPanel f=FeaturePage(out host,"Extension library","Install, update or remove JSON extensions. Only approved website, application and media actions are accepted.");
            Label installed=FieldLabel("Installed extensions");installed.Font=new Font("Segoe UI",12f,FontStyle.Bold);installed.Width=400;installed.Height=30;f.Controls.Add(installed);
            DarkCombo list=new DarkCombo();list.Width=390;f.Controls.Add(list);
            Action refresh=delegate {
                list.SelectedIndex=-1;list.Items.Clear();
                foreach(PluginManifest p in PluginManifest.Installed())list.Items.Add(p);
                if(list.Items.Count>0)list.SelectedIndex=0;
                else list.Text="No extensions installed";
            };
            refresh();
            f.Controls.Add(MakeButton("Import / update JSON",210,delegate {
                using(OpenFileDialog dlg=new OpenFileDialog()){
                    dlg.Filter="Stro-Deck extensions (*.json)|*.json";dlg.CheckFileExists=true;
                    if(dlg.ShowDialog(this)!=DialogResult.OK)return;
                    try{
                        if(new FileInfo(dlg.FileName).Length>16384)throw new InvalidDataException("Manifest exceeds 16 KB");
                        PluginManifest p=PluginManifest.Parse(File.ReadAllText(dlg.FileName));
                        if(MessageBox.Show(this,p.name+" "+p.version+"\nAction: "+p.action+"\nTarget: "+p.target+"\nInstall or replace this extension?","Extension permissions",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
                        PluginManifest.Install(p);refresh();
                    }catch(Exception ex){MessageBox.Show(this,ex.Message,"Extension rejected");}
                }
            }));
            f.Controls.Add(MakeButton("Add installed extension to tile",245,delegate {if(list.SelectedIndex>=0)ApplyPluginTile(((PluginManifest)list.Items[list.SelectedIndex]).Tile());}));
            f.Controls.Add(MakeButton("Remove installed extension",230,delegate {
                if(list.SelectedIndex<0)return;
                PluginManifest p=(PluginManifest)list.Items[list.SelectedIndex];
                if(MessageBox.Show(this,"Remove "+p.name+" from the library? Existing tiles remain.","Remove extension",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
                try{PluginManifest.Remove(p);refresh();}catch(Exception ex){MessageBox.Show(this,ex.Message);}
            }));
            Label built=FieldLabel("Built-in extensions");built.Font=new Font("Segoe UI",12f,FontStyle.Bold);built.Width=400;built.Height=34;f.Controls.Add(built);
            foreach (DeckButton entry in SafeCatalog.Entries())
            {
                DeckButton item=entry;
                UiButton button=(UiButton)MakeButton("Add "+item.Label,260,delegate {ApplyPluginTile(item);});
                button.Height=38;f.Controls.Add(button);
            }
            return host;
        }
        Panel BuildDevices()
        {
            Panel host; FlowLayoutPanel f=FeaturePage(out host,"Display profiles","Create a named display link with its own layout, background visibility, clock and appearance. Each browser remembers its settings independently.");
            CardPanel profileCard; TableLayoutPanel form=SettingsCard(out profileCard,"Display preferences","Choose each setting directly",7);
            profileCard.Width=650;profileCard.Height=390;profileCard.Dock=DockStyle.None;f.Controls.Add(profileCard);
            TextBox name=MakeText(); name.Text="My display"; SettingsRow(form,2,"Profile name",name);
            string[][] choices={
                new string[]{"Deck","Performance monitor","Video only","Low power"},
                new string[]{"Default columns","2 columns","3 columns","4 columns","5 columns","6 columns"},
                new string[]{"Default rows","2 rows","3 rows","4 rows","5 rows","6 rows"},
                new string[]{"Default clock","Bold clock","Thin clock","Minimal clock","Glass clock","Split clock","Compact clock","Analog clock","Flip clock","Hidden clock"},
                new string[]{"Default background","Show background","Hide background"},
                new string[]{"Default style","Graphite","Midnight","Ocean","Warm charcoal"}
            };
            string[] labels={"Display mode","Columns","Rows","Clock","Background","Color theme"};
            DarkCombo[] controls=new DarkCombo[choices.Length];
            for(int i=0;i<choices.Length;i++){
                DarkCombo box=new DarkCombo();box.Items.AddRange(choices[i]);box.SelectedIndex=0;
                controls[i]=box;SettingsRow(form,i+3,labels[i],box);
            }
            Button copyProfile=MakeButton("Copy profile link",210,delegate {
                string n=name.Text.Trim();if(n.Length==0||n.Length>48){MessageBox.Show(this,"Enter a name of 1 to 48 characters.");return;}
                string[] views={"deck","monitor","video","low"};
                string[] clocks={"default","bold","thin","minimal","glass","split","compact","analog","flip","hidden"};
                string[] backgrounds={"default","show","hide"};
                string[] themes={"default","graphite","midnight","ocean","warm"};
                string url=CurrentUrl()+"?profile="+Uri.EscapeDataString(n)+"&view="+views[controls[0].SelectedIndex]+
                    "&cols="+(controls[1].SelectedIndex==0?0:controls[1].SelectedIndex+1)+"&rows="+(controls[2].SelectedIndex==0?0:controls[2].SelectedIndex+1)+
                    "&clock="+clocks[controls[3].SelectedIndex]+"&background="+backgrounds[controls[4].SelectedIndex]+"&theme="+themes[controls[5].SelectedIndex];
                Clipboard.SetText(url);MessageBox.Show(this,"Profile link copied. Open it on the target display.","Device Profiles");
            });
            copyProfile.BackColor=Theme.Accent;copyProfile.ForeColor=Bg;((UiButton)copyProfile).HoverColor=Theme.AccentSoft;copyProfile.Height=44;f.Controls.Add(copyProfile);
            Label info=FieldLabel("Shortcut actions and the PC video source remain shared. Display presets are stored in each browser. Use the Profile menu to change or reset them.");info.Width=600;info.Height=65;f.Controls.Add(info);
            return host;
        }
        Panel BuildUpdates()
        {
            Panel host; FlowLayoutPanel f=FeaturePage(out host,"Software Update","Check official GitHub releases and download the verified ZIP. Installation remains manual until signed update packages are available.");
            updateStatus=FieldLabel("Installed: "+ReleaseUpdate.Installed); updateStatus.AutoSize=false; updateStatus.Width=640; updateStatus.Height=95;
            f.Controls.Add(updateStatus);
            Button download=MakeButton("Download verified ZIP",210,null); download.Enabled=false;
            Button check=MakeButton("Check for updates",210,null);
            check.Click+=delegate {
                if(Interlocked.CompareExchange(ref updateBusy,1,0)!=0){updateStatus.Text="An update check is already running.";return;}
                check.Enabled=false; download.Enabled=false; updateStatus.Text="Checking GitHub...";
                ThreadPool.QueueUserWorkItem(delegate {
                    ReleaseUpdate result=null; string message;
                    try {result=ReleaseUpdate.Check();message=result==null?"You have the latest stable version.":"Available: "+result.Tag;}
                    catch {message="Could not check updates. Try again later.";}
                    finally{Interlocked.Exchange(ref updateBusy,0);}
                    try {BeginInvoke((MethodInvoker)delegate {offeredUpdate=result; updateStatus.Text=message;check.Enabled=true;download.Enabled=result!=null;});}catch{}
                });
            };
            download.Click+=delegate {
                ReleaseUpdate item=offeredUpdate;if(item==null||Interlocked.CompareExchange(ref updateBusy,1,0)!=0)return;download.Enabled=false;check.Enabled=false;updateStatus.Text="Downloading and verifying...";
                ThreadPool.QueueUserWorkItem(delegate {
                    string path=null,message;
                    try {path=item.Download();message="Verified ZIP saved in Downloads. Close Stro-Deck before replacing application files; preserve deck-config.txt, icons and backgrounds.";}
                    catch {message="Download failed or checksum did not match.";}
                    finally{Interlocked.Exchange(ref updateBusy,0);}
                    try {BeginInvoke((MethodInvoker)delegate {updateStatus.Text=message;check.Enabled=true;download.Enabled=true;if(path!=null)Process.Start("explorer.exe","/select,\""+path+"\"");});}catch{}
                });
            };
            f.Controls.Add(check);f.Controls.Add(download);
            autoCheck=UpdateSettings.Read("check");autoDownload=UpdateSettings.Read("download");
            UiCheck automatic=new UiCheck();automatic.Text="Check automatically once a day (recommended)";automatic.Width=390;automatic.Checked=autoCheck;f.Controls.Add(automatic);
            UiCheck preload=new UiCheck();preload.Text="Automatically download verified ZIP updates";preload.Width=430;preload.Checked=autoDownload;preload.Enabled=autoCheck;f.Controls.Add(preload);
            automatic.CheckedChanged+=delegate {autoCheck=automatic.Checked;UpdateSettings.Write("check",autoCheck);preload.Enabled=autoCheck;if(autoCheck)CheckScheduledUpdate();};
            preload.CheckedChanged+=delegate {autoDownload=preload.Checked;UpdateSettings.Write("download",autoDownload);};
            automaticStatus=FieldLabel("Automatic updates never execute unsigned packages.");automaticStatus.Width=650;automaticStatus.Height=65;f.Controls.Add(automaticStatus);
            return host;
        }

        void StartUpdateSchedule()
        {
            updateTimer=new System.Windows.Forms.Timer();updateTimer.Interval=24*60*60*1000;updateTimer.Tick+=delegate {CheckScheduledUpdate();};updateTimer.Start();
            System.Windows.Forms.Timer initial=new System.Windows.Forms.Timer();initial.Interval=8000;initial.Tick+=delegate {initial.Stop();initial.Dispose();CheckScheduledUpdate();};initial.Start();
        }
        void CheckScheduledUpdate()
        {
            if(!autoCheck||Interlocked.CompareExchange(ref updateBusy,1,0)!=0)return;
            bool download=autoDownload;string already=autoDownloadedTag;
            ThreadPool.QueueUserWorkItem(delegate {
                string message="Automatic check complete: no newer stable release.";string fetched=null;
                try {ReleaseUpdate update=ReleaseUpdate.Check();if(update!=null){message="Update available: "+update.Tag;if(download&&already!=update.Tag){update.Download();fetched=update.Tag;message="Verified update downloaded to Downloads: "+update.Tag;}}}
                catch {message="Automatic update check or download failed. Existing version retained.";}
                finally {Interlocked.Exchange(ref updateBusy,0);}
                try {BeginInvoke((MethodInvoker)delegate {if(fetched!=null)autoDownloadedTag=fetched;automaticStatus.Text=message;});}catch{}
            });
        }

        Panel BuildVideoSettings()
        {
            Panel host = new Panel(); host.Padding = new Padding(12, 0, 12, 12);
            CardPanel card = new CardPanel(); card.Dock = DockStyle.Fill; card.Padding = new Padding(24);
            host.Controls.Add(card);
            Panel scroll = new DarkScrollPanel(); scroll.Dock=DockStyle.Fill;scroll.AutoScroll=true;card.Controls.Add(scroll);
            TableLayoutPanel t = new TableLayoutPanel(); t.Dock = DockStyle.Top; t.Height = 430;
            t.ColumnCount = 1; t.RowCount = 10; t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            foreach (int h in new int[] { 36, 52, 24, 38, 28, 44, 28, 44, 48, 50 }) t.RowStyles.Add(new RowStyle(SizeType.Absolute, h));
            scroll.Controls.Add(t);
            Label title = FieldLabel("Silent video display"); title.Font = new Font("Segoe UI", 18f, FontStyle.Bold); title.ForeColor = Fg;
            t.Controls.Add(title, 0, 0);
            t.Controls.Add(FieldLabel("Play supported public YouTube, Twitch or direct video links using this PC's connection. Audio is removed."), 0, 1);
            t.Controls.Add(FieldLabel("Video link"), 0, 2);
            videoUrl = MakeText(); videoUrl.Text = cfg.VideoUrl; t.Controls.Add(videoUrl, 0, 3);
            t.Controls.Add(FieldLabel("Playback quality"), 0, 4);
            videoQuality = new DarkCombo(); videoQuality.Dock = DockStyle.Fill;
            videoQuality.Items.AddRange(new string[] { "360p · Low bandwidth", "480p · Balanced", "720p · High quality" });
            videoQuality.SelectedIndex = cfg.VideoHeight == 360 ? 0 : cfg.VideoHeight == 720 ? 2 : 1;
            t.Controls.Add(videoQuality, 0, 5);
            t.Controls.Add(FieldLabel("Display mode"), 0, 6);
            videoMode = new DarkCombo(); videoMode.Dock = DockStyle.Fill;
            videoMode.Items.AddRange(new string[] { "Video background behind deck", "Fullscreen video only" });
            videoMode.SelectedIndex = cfg.VideoOnly ? 1 : 0;
            videoMode.SelectedIndexChanged += delegate { cfg.VideoOnly = videoMode.SelectedIndex == 1; DeckConfig.Save(cfg, configPath); };
            t.Controls.Add(videoMode, 0, 7);
            TableLayoutPanel row = new TableLayoutPanel(); row.Dock = DockStyle.Fill; row.ColumnCount=3;row.RowCount=1;
            for(int i=0;i<3;i++)row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,33.333f));
            row.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            Button start = MakeButton("Play video", 150, delegate { StartVideoFromFields(); });
            start.BackColor = Theme.Accent; start.ForeColor = Bg; ((UiButton)start).HoverColor = Theme.AccentSoft;
            row.Controls.Add(start,0,0);
            row.Controls.Add(MakeButton("Stop video", 120, delegate { cfg.VideoEnabled = false; DeckConfig.Save(cfg, configPath); VideoRelay.Stop(); UpdateVideoStatus(); }),1,0);
            row.Controls.Add(MakeButton("Open display", 120, delegate { OpenUrl(); }),2,0);
            foreach(Control button in row.Controls)button.Dock=DockStyle.Fill;
            t.Controls.Add(row, 0, 8);
            videoStatus = FieldLabel("Ready"); videoStatus.AutoEllipsis = true; t.Controls.Add(videoStatus, 0, 9);
            return host;
        }

        void StartVideoFromFields()
        {
            string url = videoUrl.Text.Trim();
            if (!VideoRelay.ValidUrl(url)) { videoStatus.Text = "Enter a valid public HTTP/HTTPS video link."; return; }
            cfg.VideoUrl = url; cfg.VideoHeight = videoQuality.SelectedIndex == 0 ? 360 : videoQuality.SelectedIndex == 2 ? 720 : 480;
            cfg.VideoOnly = videoMode.SelectedIndex == 1;
            cfg.VideoEnabled = true; DeckConfig.Save(cfg, configPath);
            try { VideoRelay.Start(cfg.VideoUrl, cfg.VideoHeight); } catch { videoStatus.Text = "Could not start video helper."; return; }
            UpdateVideoStatus();
        }

        void UpdateVideoStatus()
        {
            if (videoStatus == null) return;
            string id; string state = VideoRelay.State(out id);
            videoStatus.Text = state == "vod" ? "Silent video ready · loops on each display" :
                state == "live" ? "Silent live stream ready" : state == "starting" ? "Preparing video on this PC…" :
                state == "error" ? "Source unavailable. Check the link and media tools." : "Video stopped";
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
            if (FormBorderStyle!=FormBorderStyle.None || m.Msg != 0x84 || (int)m.Result != 1 || WindowState != FormWindowState.Normal) return;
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

            FlowLayoutPanel bar1 = MakeBar(98);
            card.Controls.Add(bar1);
            Label serverHeading = MiniLabel("CONNECTION"); serverHeading.Width = 200; serverHeading.Font = new Font("Segoe UI", 12f, FontStyle.Bold); bar1.Controls.Add(serverHeading); bar1.SetFlowBreak(serverHeading, true);
            bar1.Controls.Add(MakeButton("Copy link", 94, delegate { CopyUrl(); }));
            bar1.Controls.Add(MakeButton("Open in browser", 122, delegate { OpenUrl(); }));
            bar1.Controls.Add(MakeButton("Allow firewall", 112, delegate { AllowFirewall(); }));
            btnToggle = MakeButton("Stop server", 104, delegate { ToggleServer(); });
            bar1.Controls.Add(btnToggle); bar1.SetFlowBreak(btnToggle, true);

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

            FlowLayoutPanel bar2 = MakeBar(245);
            card.Controls.Add(bar2);
            Label appearanceHeading = MiniLabel("APPEARANCE"); appearanceHeading.Width = 200; appearanceHeading.Font = new Font("Segoe UI", 12f, FontStyle.Bold); bar2.Controls.Add(appearanceHeading); bar2.SetFlowBreak(appearanceHeading, true);
            bar2.Controls.Add(MakeButton("Background", 102, delegate { PickBackground(); }));

            Label lpos = SmallLabel("Position", new Padding(8, 7, 4, 0));
            bar2.Controls.Add(lpos);

            cmbBgPos = MakeCombo(150);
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
            bar2.Controls.Add(lblBg); bar2.SetFlowBreak(lblBg, true);

            Label lclock = SmallLabel("Clock", new Padding(10, 7, 4, 0));
            bar2.Controls.Add(lclock);

            cmbClock = MakeCombo(150);
            cmbClock.Items.AddRange(new string[] { "Bold", "Thin", "Minimal", "Glass", "Split", "Compact", "Analog", "Flip", "Hidden" });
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

            cmbClockFmt = MakeCombo(150);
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

            FlowLayoutPanel bar3 = MakeBar(390);
            card.Controls.Add(bar3);
            Label castHeading = MiniLabel("CAST TO DISPLAY"); castHeading.Width = 200; castHeading.Font = new Font("Segoe UI", 12f, FontStyle.Bold); bar3.Controls.Add(castHeading); bar3.SetFlowBreak(castHeading, true);
            bar3.Controls.Add(SmallLabel("Display IP", new Padding(0, 7, 4, 0)));

            txtCastIp = MakeText();
            txtCastIp.Dock = DockStyle.None;
            txtCastIp.Width = 128;
            txtCastIp.Height = 34;
            txtCastIp.Margin = new Padding(0, 2, 8, 2);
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

            // Reparent the existing controls, preserving their events and values.
            Control copy = bar1.Controls.Cast<Control>().First(x => x.Text == "Copy link");
            Control open = bar1.Controls.Cast<Control>().First(x => x.Text == "Open in browser");
            Control firewall = bar1.Controls.Cast<Control>().First(x => x.Text == "Allow firewall");
            Control pickBackground = bar2.Controls.Cast<Control>().First(x => x.Text == "Background");
            Control removeBackground = bar2.Controls.Cast<Control>().First(x => x.Text == "Remove");
            Control castNow = bar3.Controls.Cast<Control>().First(x => x.Text == "Cast now");

            TableLayoutPanel sections = new TableLayoutPanel();
            sections.Dock=DockStyle.Fill; sections.ColumnCount=2; sections.RowCount=2;
            sections.BackColor=Bg; sections.Margin=new Padding(0);
            sections.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
            sections.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
            sections.RowStyles.Add(new RowStyle(SizeType.Absolute,320));
            sections.RowStyles.Add(new RowStyle(SizeType.Percent,100));

            CardPanel connection, layout, appearance, casting;
            TableLayoutPanel connectionRows=SettingsCard(out connection,"Connection","Local network access",5);
            TableLayoutPanel layoutRows=SettingsCard(out layout,"Deck layout","Default grid on connected displays",3);
            TableLayoutPanel appearanceRows=SettingsCard(out appearance,"Appearance","Background and clock",9);
            TableLayoutPanel castingRows=SettingsCard(out casting,"Cast to display","Choose a display, then set your connection preferences.",8);
            sections.Controls.Add(connection,0,0); sections.Controls.Add(layout,1,0);
            sections.Controls.Add(appearance,0,1); sections.Controls.Add(casting,1,1);

            lblUrl.Font=new Font("Segoe UI",11f,FontStyle.Bold);
            lblSub.Font=new Font("Segoe UI",9f); lblSub.ForeColor=Fg;
            lblStatus.TextAlign=ContentAlignment.MiddleRight;
            SettingsRow(connectionRows,2,"Address",lblUrl);
            SettingsRow(connectionRows,3,"Status",lblStatus);
            SettingsRow(connectionRows,4,"Pairing",lblSub);
            SettingsRow(connectionRows,5,null,SettingsActions(copy,open));
            SettingsRow(connectionRows,6,null,SettingsActions(firewall,btnToggle));

            SettingsRow(layoutRows,2,"Columns",numCols);
            SettingsRow(layoutRows,3,"Rows",numRows);
            SettingsRow(layoutRows,4,"Pages",numPages);

            SettingsRow(appearanceRows,2,null,SettingsActions(pickBackground,removeBackground));
            SettingsRow(appearanceRows,3,"Current file",lblBg);
            SettingsRow(appearanceRows,4,"Position",cmbBgPos);
            SettingsRow(appearanceRows,5,"Clock style",cmbClock);
            SettingsRow(appearanceRows,6,"Time format",cmbClockFmt);
            string[][] clockChoices={new string[]{"off","fade","slide","glow"},new string[]{"small","medium","large"},new string[]{"off","on"},new string[]{"full","date","day","off"}};
            string[] clockLabels={"Clock animation","Clock size","Show seconds","Date / day"};
            string[] clockValues={cfg.ClockAnimation,cfg.ClockSize,cfg.ClockSeconds,cfg.ClockDate};
            for(int i=0;i<clockChoices.Length;i++){
                int index=i;DarkCombo choice=new DarkCombo();choice.Items.AddRange(clockChoices[i]);choice.SelectedIndex=Math.Max(0,Array.IndexOf(clockChoices[i],clockValues[i]));
                SettingsRow(appearanceRows,7+i,clockLabels[i],choice);
                choice.SelectedIndexChanged+=delegate{
                    if(loadingFields||choice.SelectedIndex<0)return;
                    string value=clockChoices[index][choice.SelectedIndex];
                    switch(index){case 0:cfg.ClockAnimation=value;break;case 1:cfg.ClockSize=value;break;case 2:cfg.ClockSeconds=value;break;case 3:cfg.ClockDate=value;break;}
                    DeckConfig.Save(cfg,configPath);
                };
            }

            savedDisplay=FieldLabel(String.IsNullOrEmpty(cfg.CastName)?"No saved display":cfg.CastName);
            SettingsRow(castingRows,2,"Saved display",savedDisplay);
            displayChoices=new DarkCombo();displayChoices.Items.Add("Scan to find displays");displayChoices.SelectedIndex=0;
            SettingsRow(castingRows,3,null,displayChoices);
            Button scan=MakeButton("Find displays",120,null);
            Button choose=MakeButton("Save display",120,delegate{SaveDiscoveredDisplay();});
            scan.Click+=delegate{
                scan.Enabled=false;choose.Enabled=false;displayChoices.Items.Clear();displayChoices.Items.Add("Searching hotspot...");displayChoices.SelectedIndex=0;
                ThreadPool.QueueUserWorkItem(delegate{
                    List<Caster.DisplayDevice> devices=null;string message="";
                    try{devices=caster.Scan("","");}catch(Exception ex){message=ex.Message;}
                    try{BeginInvoke(new MethodInvoker(delegate{
                        discoveredDisplays=devices??new List<Caster.DisplayDevice>();displayChoices.Items.Clear();
                        foreach(Caster.DisplayDevice d in discoveredDisplays)displayChoices.Items.Add(d.ToString());
                        if(displayChoices.Items.Count==0)displayChoices.Items.Add(String.IsNullOrEmpty(message)?"No displays found":message);
                        displayChoices.SelectedIndex=0;scan.Enabled=true;choose.Enabled=discoveredDisplays.Count>0;
                    }));}catch{}
                });
            };
            choose.Enabled=false;SettingsRow(castingRows,4,null,SettingsActions(scan,choose));
            chkAutoDisplay=new UiCheck();chkAutoDisplay.Text="Reconnect to saved display automatically";chkAutoDisplay.Checked=cfg.CastAuto;
            chkAutoDisplay.CheckedChanged+=delegate{if(loadingFields)return;if(chkAutoDisplay.Checked&&String.IsNullOrEmpty(cfg.CastIdentity)){chkAutoDisplay.Checked=false;lblCast.Text="Find and save your display first";return;}cfg.CastAuto=chkAutoDisplay.Checked;if(caster!=null){caster.AutoConnect=cfg.CastAuto;caster.Wake();}DeckConfig.Save(cfg,configPath);};
            SettingsRow(castingRows,5,null,chkAutoDisplay);
            chkHotspotLogin=new UiCheck();chkHotspotLogin.Text="Start Windows hotspot at sign-in";chkHotspotLogin.Checked=cfg.HotspotAtLogin;
            chkHotspotLogin.CheckedChanged+=delegate{if(loadingFields)return;cfg.HotspotAtLogin=chkHotspotLogin.Checked;hotspotAllowed=cfg.HotspotAtLogin;if(cfg.HotspotAtLogin){SetStartWithWindows(true);if(!IsStartWithWindows()){cfg.HotspotAtLogin=false;hotspotAllowed=false;chkHotspotLogin.Checked=false;}}DeckConfig.Save(cfg,configPath);};
            SettingsRow(castingRows,6,null,chkHotspotLogin);
            SettingsRow(castingRows,7,"Manual IP",txtCastIp);
            SettingsRow(castingRows,8,null,SettingsActions(castNow,chkCastOn));
            SettingsRow(castingRows,9,"Status",lblCast);
            card.Dispose(); host.Controls.Add(sections);

            return host;
        }

        static TableLayoutPanel SettingsCard(out CardPanel card,string title,string detail,int count)
        {
            card=new CardPanel();card.Dock=DockStyle.Fill;card.Margin=new Padding(5);
            card.Padding=new Padding(16);card.Radius=16;
            TableLayoutPanel rows=new TableLayoutPanel();
            rows.Dock=DockStyle.Fill;rows.ColumnCount=2;rows.RowCount=count+3;rows.Margin=new Padding(0);
            rows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,38));rows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,62));
            rows.RowStyles.Add(new RowStyle(SizeType.Absolute,30));rows.RowStyles.Add(new RowStyle(SizeType.Absolute,29));
            for(int i=0;i<count;i++)rows.RowStyles.Add(new RowStyle(SizeType.Absolute,40));
            rows.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            Label heading=FieldLabel(title);heading.ForeColor=Fg;heading.Font=new Font("Segoe UI",13f,FontStyle.Bold);
            rows.Controls.Add(heading,0,0);rows.SetColumnSpan(heading,2);
            Label description=FieldLabel(detail);description.AutoEllipsis=true;
            rows.Controls.Add(description,0,1);rows.SetColumnSpan(description,2);
            card.Controls.Add(rows);return rows;
        }
        static void SettingsRow(TableLayoutPanel rows,int index,string name,Control value)
        {
            value.Dock=DockStyle.Fill;value.Margin=new Padding(0,3,0,3);
            if(name==null){rows.Controls.Add(value,0,index);rows.SetColumnSpan(value,2);}
            else {
                Label label=FieldLabel(name);label.Font=new Font("Segoe UI",10f);
                rows.Controls.Add(label,0,index);rows.Controls.Add(value,1,index);
            }
        }
        static TableLayoutPanel SettingsActions(Control first,Control second)
        {
            TableLayoutPanel row=new TableLayoutPanel();row.ColumnCount=2;row.RowCount=1;row.Margin=new Padding(0);
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
            row.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            first.Dock=DockStyle.Fill;second.Dock=DockStyle.Fill;
            first.Margin=new Padding(0,0,4,0);second.Margin=new Padding(4,0,0,0);
            row.Controls.Add(first,0,0);row.Controls.Add(second,1,0);return row;
        }

        FlowLayoutPanel MakeBar(int y)
        {
            FlowLayoutPanel bar = new FlowLayoutPanel();
            bar.Location = new Point(18, y);
            bar.Size = new Size(800, 112);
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

        static DarkStepper MakeNumber(int value, int min, int max)
        {
            DarkStepper n = new DarkStepper();
            n.Minimum = min;
            n.Maximum = max;
            n.Value = value;
            n.Width = 96;
            n.Height = 34;
            n.Margin = new Padding(0, 2, 8, 2);
            n.BackColor = CardBg;
            n.ForeColor = Fg;

            return n;
        }

        static DarkCombo MakeCombo(int width)
        {
            DarkCombo c = new DarkCombo();
            c.Width = width;
            c.Margin = new Padding(0, 2, 8, 2);
            return c;
        }

        static Button MakeButton(string text, int width, EventHandler onClick)
        {
            UiButton b = new UiButton();
            b.Text = text;
            b.Width = width;
            b.Height = 34;
            b.Margin = new Padding(0, 2, 8, 2);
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
            host.Padding = new Padding(10, 0, 5, 10);
            host.Margin = new Padding(0);

            CardPanel card = new CardPanel();
            card.Dock = DockStyle.Fill;
            card.FillColor = Theme.PanelBg;
            card.BackColor = Theme.PanelBg;
            card.BorderColor = Line;
            card.Padding = new Padding(10);
            card.Margin = new Padding(0);
            host.Controls.Add(card);

            tabBar = new DarkScrollFlow();
            tabBar.Dock = DockStyle.Top;
            tabBar.Height = 42;
            tabBar.WrapContents = false;
            tabBar.AutoScroll = true;
            tabBar.BackColor = Color.Transparent;
            tabBar.Margin = new Padding(0);
            card.Controls.Add(tabBar);

            grid = new TableLayoutPanel();
            grid.Dock = DockStyle.Fill;
            grid.BackColor = Theme.PanelBg;
            grid.Padding = new Padding(2);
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
            caption.Width = 90;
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
                tab.Width = 64;
                tab.Height = 28;
                tab.Margin = new Padding(0, 3, 5, 0);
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
            host.Dock = DockStyle.Fill; host.BackColor = Bg; host.Margin = new Padding(0);
            host.Padding = new Padding(5, 0, 12, 10);
            CardPanel card = new CardPanel();
            card.Dock = DockStyle.Fill; card.Padding = new Padding(16); card.Radius = 18;
            host.Controls.Add(card);
            TableLayoutPanel t = new TableLayoutPanel();
            Panel editorScroll=new DarkScrollPanel();editorScroll.Dock=DockStyle.Fill;editorScroll.AutoScroll=true;card.Controls.Add(editorScroll);
            t.Dock = DockStyle.Top; t.ColumnCount = 1; t.RowCount = 14; t.Margin = new Padding(0);
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            int[] heights = { 30, 25, 22, 36, 22, 36, 22, 36, 22, 36, 22, 36, 50, 90 };
            foreach (int h in heights) t.RowStyles.Add(new RowStyle(SizeType.Absolute, h));
            t.Height=heights.Sum()+4;
            editorScroll.Controls.Add(t);
            editorScroll.Resize+=delegate{t.Height=Math.Max(heights.Sum()+4,editorScroll.ClientSize.Height);};
            lblSection = FieldLabel("Selected tile");
            lblSection.Font = new Font("Segoe UI", 13f, FontStyle.Bold); lblSection.ForeColor = Fg;
            t.Controls.Add(lblSection, 0, 0);
            lblResult = FieldLabel("Ready"); lblResult.AutoEllipsis = true; t.Controls.Add(lblResult, 0, 1);
            t.Controls.Add(FieldLabel("Label"), 0, 2);
            txtLabel = MakeText(); t.Controls.Add(txtLabel, 0, 3);
            t.Controls.Add(FieldLabel("Action"), 0, 4);
            cmbAction = new DarkCombo(); cmbAction.Dock = DockStyle.Fill; cmbAction.Margin = new Padding(0, 2, 0, 4);
            cmbAction.Items.AddRange(actionNames); cmbAction.SelectedIndex = 0;
            cmbAction.SelectedIndexChanged += delegate { if (!loadingFields) UpdateHint(); };
            t.Controls.Add(cmbAction, 0, 5);
            t.Controls.Add(FieldLabel("Target"), 0, 6);
            txtTarget = MakeText(); t.Controls.Add(txtTarget, 0, 7);
            t.Controls.Add(FieldLabel("Icon"), 0, 8);
            txtIcon = MakeText(); txtIcon.AllowDrop = true;
            txtIcon.DragEnter += delegate(object sender, DragEventArgs e) {
                if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy;
            };
            txtIcon.DragDrop += delegate(object sender, DragEventArgs e) {
                string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (files != null && files.Length > 0) SetIconFromFile(files[0]);
            };
            t.Controls.Add(txtIcon, 0, 9);
            t.Controls.Add(FieldLabel("Accent color"), 0, 10);
            btnColor = MakeButton("#83E4D4", 110, delegate { PickColor(); });
            btnColor.Dock = DockStyle.Fill; btnColor.Margin = new Padding(0, 2, 0, 4);
            t.Controls.Add(btnColor, 0, 11);
            lblHint = FieldLabel(""); lblHint.AutoEllipsis = true; t.Controls.Add(lblHint, 0, 12);
            TableLayoutPanel actions = new TableLayoutPanel();
            actions.Dock = DockStyle.Top; actions.Height = 82; actions.Margin = new Padding(0); actions.ColumnCount = 2; actions.RowCount = 2;
            actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50)); actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            actions.RowStyles.Add(new RowStyle(SizeType.Absolute, 42)); actions.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            Button save = MakeButton("Save tile", 100, delegate { SaveCurrent(); });
            save.BackColor = Theme.Accent; save.ForeColor = Theme.Bg; ((UiButton)save).HoverColor = Theme.AccentSoft;
            save.Dock = DockStyle.Fill; save.Margin = new Padding(0, 0, 0, 5);
            actions.Controls.Add(save, 0, 0); actions.SetColumnSpan(save, 2);
            Button test = MakeButton("Test action", 100, delegate { TestAction(); });
            test.Dock = DockStyle.Fill; test.Margin = new Padding(0, 0, 4, 0); actions.Controls.Add(test, 0, 1);
            Button pick = MakeButton("Pick icon", 100, delegate { PickIconImage(); });
            pick.Dock = DockStyle.Fill; pick.Margin = new Padding(4, 0, 0, 0); actions.Controls.Add(pick, 1, 1);
            t.Controls.Add(actions, 0, 13);
            actions.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            lblNet = FieldLabel("Changes go live automatically");
            lblNet.Visible = false; card.Controls.Add(lblNet);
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
            TextBox t = new DarkInput();
            t.Dock = DockStyle.Fill;
            t.BorderStyle = BorderStyle.FixedSingle;
            t.AutoSize = false;
            t.Height = 32;
            t.BackColor = CardBg;
            t.ForeColor = Fg;
            t.Margin = new Padding(0, 2, 0, 4);
            t.Font = new Font("Segoe UI", 10f);
            return t;
        }

        // ---------- tray / background ----------

        void SetupTray()
        {
            trayMenu = new UiPopup();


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
            tray.MouseDoubleClick += delegate(object sender,MouseEventArgs e){if(e.Button==MouseButtons.Left)ShowEditor();};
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
            Hide();
            SaveCurrent();
            ShowTrayTip();
        }

        public void ShowEditor()
        {
            if(IsDisposed||exiting)return;
            if(InvokeRequired){try{BeginInvoke(new MethodInvoker(ShowEditor));}catch{}return;}
            startHidden=false;
            ShowInTaskbar=true;
            if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;
            Rectangle bounds=Bounds;
            if(!Screen.AllScreens.Any(screen=>Rectangle.Intersect(screen.WorkingArea,bounds).Width>=80&&Rectangle.Intersect(screen.WorkingArea,bounds).Height>=40)){Rectangle area=Screen.PrimaryScreen.WorkingArea;Location=new Point(area.Left+20,area.Top+20);}
            if(!Visible)Show();
            ShowWindowAsync(Handle,WindowState==FormWindowState.Maximized?3:9);
            BringToFront();Activate();
            if(!SetForegroundWindow(Handle)&&GetForegroundWindow()!=Handle)FlashWindow(Handle,true);
        }

        void WatchForShow()
        {
            if(showEvent==null)return;
            // Create the UI handle before registering; no polling or lost callback on hidden startup.
            IntPtr window=Handle;
            showRegistration=ThreadPool.RegisterWaitForSingleObject(showEvent,delegate(object state,bool timeout){
                if(IsDisposed||exiting)return;
                try{BeginInvoke(new MethodInvoker(ShowEditor));}catch{}
            },null,Timeout.Infinite,false);
        }

        void SaveDiscoveredDisplay(){
            int i=displayChoices.SelectedIndex;if(i<0||i>=discoveredDisplays.Count)return;
            Caster.DisplayDevice d=discoveredDisplays[i];Guid id;if(!Guid.TryParse(d.uuid,out id))return;
            cfg.CastIdentity=id.ToString();cfg.CastName=d.name;cfg.CastIp=d.host;txtCastIp.Text=d.host;savedDisplay.Text=d.name;
            caster.Identity=cfg.CastIdentity;caster.DeviceIp=d.host;
            chkAutoDisplay.Checked=true;cfg.CastAuto=true;caster.AutoConnect=true;
            SetCastEnabled(true);caster.CastNow();DeckConfig.Save(cfg,configPath);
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
            cfg.CastIp=ip;cfg.CastIdentity="";cfg.CastName="";cfg.CastAuto=false;
            if(chkAutoDisplay!=null)chkAutoDisplay.Checked=false;
            if(savedDisplay!=null)savedDisplay.Text="No saved display";
            if(caster!=null){caster.Identity="";caster.AutoConnect=false;}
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
                    else {k.DeleteValue(RunName,false);cfg.HotspotAtLogin=false;hotspotAllowed=false;if(chkHotspotLogin!=null)chkHotspotLogin.Checked=false;DeckConfig.Save(cfg,configPath);}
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

        static readonly string[] ClockStyles = { "bold", "thin", "minimal", "glass", "split", "compact", "analog", "flip", "hidden" };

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
            string sub = "Pair code: " + server.PairingCode;
            if (lblSub.Text != sub) lblSub.Text = sub;
            /*
            sub += localOnly
                ? "No LAN interface detected. The actual local URL can be copied, but is hidden here."
                : "Actual URL is copied on request and used internally for casting; it is hidden here.";
            sub += "  ·  closing this window keeps it running in the tray";
            */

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
                ScreenShare.Stop();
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

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if(startHidden)BeginInvoke(new MethodInvoker(delegate{if(startHidden){startHidden=false;Hide();}}));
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
            if(showRegistration!=null){showRegistration.Unregister(null);showRegistration=null;}
            if (updateTimer != null) {updateTimer.Stop();updateTimer.Dispose();}
            ScreenShare.Stop();
            VideoRelay.Stop();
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
