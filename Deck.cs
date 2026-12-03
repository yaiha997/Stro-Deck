using System.Web.Script.Serialization;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace StroDeck
{
    internal class DeckButton
    {
        public string Label = "Button";
        public string Icon = "\u2022";
        public string Color = "#39FF14";
        public string Action = "app";
        public string Target = "";
    }

    internal class DeckConfig
    {
        public int Cols = 4;
        public int Rows = 3;
        public int Pages = 1;
        public string Title = "STRO-DECK";
        public string Background = "";
        public string VideoUrl = "";
        public int VideoHeight = 480;
        public bool VideoEnabled = false;
        public bool VideoOnly = false;
        public string BackgroundPos = "center";
        public string ClockStyle = "bold";
        public string ClockFormat = "24";
        public string ClockAnimation="fade", ClockSize="medium", ClockSeconds="off", ClockDate="full";
        public string CastIp = "";
        public bool CastOn = false;
        public bool CastAuto=false, HotspotAtLogin=false;
        public string CastIdentity="", CastName="";
        public bool StartInTray = false;
        public List<DeckButton> Buttons = new List<DeckButton>();

        public void Normalize()
        {
            if(Array.IndexOf(new string[]{"bold","thin","minimal","glass","split","compact","analog","flip","hidden"},ClockStyle)<0)ClockStyle="bold";
            if(Array.IndexOf(new string[]{"off","fade","slide","glow"},ClockAnimation)<0)ClockAnimation="fade";
            if(Array.IndexOf(new string[]{"small","medium","large"},ClockSize)<0)ClockSize="medium";
            if(ClockSeconds!="on")ClockSeconds="off";
            if(Array.IndexOf(new string[]{"full","date","day","off"},ClockDate)<0)ClockDate="full";
            if (VideoHeight != 360 && VideoHeight != 480 && VideoHeight != 720) VideoHeight = 480;
            if (Cols < 1) Cols = 1;
            if (Cols > 8) Cols = 8;
            if (Rows < 1) Rows = 1;
            if (Rows > 8) Rows = 8;
            if (Pages < 1) Pages = 1;
            if (Pages > 4) Pages = 4;
            int need = Cols * Rows * Pages;
            while (Buttons.Count < need)
                Buttons.Add(new DeckButton { Label = "Empty", Icon = "+", Action = "none", Target = "" });
            while (Buttons.Count > need)
                Buttons.RemoveAt(Buttons.Count - 1);
        }

        static DeckButton Btn(string label, string icon, string color, string action, string target)
        {
            return new DeckButton { Label = label, Icon = icon, Color = color, Action = action, Target = target };
        }

        public static DeckConfig Defaults()
        {
            DeckConfig c = new DeckConfig();
            c.Buttons.AddRange(new DeckButton[]
            {
                Btn("Chrome",     "\U0001F310", "#4FC3F7", "app",          "chrome.exe"),
                Btn("Files",      "\U0001F4C1", "#FFB74D", "app",          "explorer.exe"),
                Btn("Notepad",    "\U0001F4DD", "#B0BEC5", "app",          "notepad.exe"),
                Btn("Task Mgr",   "\U0001F9E0", "#FF8A65", "app",          "taskmgr.exe"),
                Btn("Terminal",   "\u2328\uFE0F", "#81C784", "app",        "cmd.exe"),
                Btn("Settings",   "\u2699\uFE0F", "#90A4AE", "app",        "ms-settings:"),
                Btn("Play/Pause", "\u23EF\uFE0F", "#BA68C8", "media",      "play"),
                Btn("Next",       "\u23ED\uFE0F", "#BA68C8", "media",      "next"),
                Btn("Prev",       "\u23EE\uFE0F", "#BA68C8", "media",      "prev"),
                Btn("Vol +",      "\U0001F50A", "#F06292", "media",        "volup"),
                Btn("Vol -",      "\U0001F509", "#F06292", "media",        "voldown"),
                Btn("Spotify",    "img:icon_20261106_105745_944.png", "#81C784", "app", "spotify:")
            });
            return c;
        }

        static string B64E(string s)
        {
            return Convert.ToBase64String(Encoding.UTF8.GetBytes(s == null ? "" : s));
        }

        static string B64D(string s)
        {
            try { return Encoding.UTF8.GetString(Convert.FromBase64String(s)); }
            catch { return ""; }
        }

        static int ParseInt(string s, int fallback)
        {
            int v;
            if (int.TryParse(s.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out v)) return v;
            return fallback;
        }

        public static DeckConfig Load(string path)
        {
            try
            {
                if (!File.Exists(path))
                {
                    DeckConfig d = Defaults();
                    d.Normalize();
                    Save(d, path);
                    return d;
                }
                DeckConfig c = new DeckConfig();
                string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                foreach (string raw in lines)
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#")) continue;
                    if (line.StartsWith("cols=")) c.Cols = ParseInt(line.Substring(5), c.Cols);
                    else if (line.StartsWith("rows=")) c.Rows = ParseInt(line.Substring(5), c.Rows);
                    else if (line.StartsWith("pages=")) c.Pages = ParseInt(line.Substring(6), c.Pages);
                    else if (line.StartsWith("title=")) c.Title = B64D(line.Substring(6));
                    else if (line.StartsWith("bgpos=")) c.BackgroundPos = B64D(line.Substring(6));
                    else if (line.StartsWith("clock=")) c.ClockStyle = B64D(line.Substring(6));
                    else if (line.StartsWith("clockfmt=")) c.ClockFormat = B64D(line.Substring(9));
                    else if(line.StartsWith("clockanim="))c.ClockAnimation=B64D(line.Substring(10));
                    else if(line.StartsWith("clocksize="))c.ClockSize=B64D(line.Substring(10));
                    else if(line.StartsWith("clockseconds="))c.ClockSeconds=B64D(line.Substring(13));
                    else if(line.StartsWith("clockdate="))c.ClockDate=B64D(line.Substring(10));
                    else if (line.StartsWith("castip=")) c.CastIp = B64D(line.Substring(7));
                    else if (line.StartsWith("caston=")) c.CastOn = line.Substring(7).Trim() == "1";
                    else if(line.StartsWith("castauto="))c.CastAuto=line.Substring(9)=="1";
                    else if(line.StartsWith("hotspotlogin="))c.HotspotAtLogin=line.Substring(13)=="1";
                    else if(line.StartsWith("castidentity="))c.CastIdentity=B64D(line.Substring(13));
                    else if(line.StartsWith("castname="))c.CastName=B64D(line.Substring(9));
                    else if (line.StartsWith("starttray=")) c.StartInTray = line.Substring(10).Trim() == "1";
                    else if (line.StartsWith("videourl=")) c.VideoUrl = B64D(line.Substring(9));
                    else if (line.StartsWith("videoheight=")) c.VideoHeight = ParseInt(line.Substring(12), 480);
                    else if (line.StartsWith("videoonly=")) c.VideoOnly = line.Substring(10) == "1";
                    else if (line.StartsWith("videoenabled=")) c.VideoEnabled = line.Substring(13) == "1";
                    else if (line.StartsWith("bg=")) c.Background = B64D(line.Substring(3));
                    else if (line.StartsWith("b|"))
                    {
                        string[] p = line.Split('|');
                        if (p.Length >= 6)
                        {
                            c.Buttons.Add(new DeckButton
                            {
                                Label = B64D(p[1]),
                                Icon = B64D(p[2]),
                                Color = B64D(p[3]),
                                Action = B64D(p[4]),
                                Target = B64D(p[5])
                            });
                        }
                    }
                }
                c.Normalize();
                return c;
            }
            catch
            {
                DeckConfig d = Defaults();
                d.Normalize();
                return d;
            }
        }

        public static void Save(DeckConfig c, string path)
        {
            c.Normalize();
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("# Stro-Deck config (edited by the app)");
            sb.AppendLine("cols=" + c.Cols.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("rows=" + c.Rows.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("pages=" + c.Pages.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("title=" + B64E(c.Title));
            sb.AppendLine("bg=" + B64E(c.Background));
            sb.AppendLine("videourl=" + B64E(c.VideoUrl));
            sb.AppendLine("videoheight=" + c.VideoHeight);
            sb.AppendLine("videoenabled=" + (c.VideoEnabled ? "1" : "0"));
            sb.AppendLine("videoonly=" + (c.VideoOnly ? "1" : "0"));
            sb.AppendLine("bgpos=" + B64E(c.BackgroundPos));
            sb.AppendLine("clock=" + B64E(c.ClockStyle));
            sb.AppendLine("clockfmt=" + B64E(c.ClockFormat));
            sb.AppendLine("clockanim="+B64E(c.ClockAnimation));
            sb.AppendLine("clocksize="+B64E(c.ClockSize));
            sb.AppendLine("clockseconds="+B64E(c.ClockSeconds));
            sb.AppendLine("clockdate="+B64E(c.ClockDate));
            sb.AppendLine("castip=" + B64E(c.CastIp));
            sb.AppendLine("caston=" + (c.CastOn ? "1" : "0"));
            sb.AppendLine("castauto="+(c.CastAuto?"1":"0"));
            sb.AppendLine("hotspotlogin="+(c.HotspotAtLogin?"1":"0"));
            sb.AppendLine("castidentity="+B64E(c.CastIdentity));
            sb.AppendLine("castname="+B64E(c.CastName));
            sb.AppendLine("starttray=" + (c.StartInTray ? "1" : "0"));
            foreach (DeckButton b in c.Buttons)
            {
                sb.AppendLine("b|" + B64E(b.Label) + "|" + B64E(b.Icon) + "|" + B64E(b.Color) + "|" +
                              B64E(b.Action) + "|" + B64E(b.Target));
            }
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temp, sb.ToString(), new UTF8Encoding(false));
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            finally
            {
                if (File.Exists(temp)) File.Delete(temp);
            }
        }
    }

    // Only the local Windows editor can configure the relay; HTTP serves selected media only.
    internal static class VideoRelay
    {
        static readonly object Sync = new object();
        static string id = "", folder = "";
        static Process worker;
        static readonly string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Stro-Deck", "video");
        public static bool ValidUrl(string text)
        {
            Uri u;
            return text != null && text.Length <= 4096 && Uri.TryCreate(text, UriKind.Absolute, out u) &&
                (u.Scheme == "https" || u.Scheme == "http") && string.IsNullOrEmpty(u.UserInfo) && !u.IsLoopback;
        }
        public static void Start(string url, int height)
        {
            if (!ValidUrl(url)) throw new ArgumentException("Enter a public HTTP or HTTPS video URL.");
            lock (Sync)
            {
                Stop();
                id = Guid.NewGuid().ToString("N"); folder = Path.Combine(root, id);
                Directory.CreateDirectory(folder);
                File.WriteAllText(Path.Combine(folder, "source.txt"), url, new UTF8Encoding(false));
                string helper = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "video_relay.py");
                try
                {
                    if (!File.Exists(helper)) throw new FileNotFoundException("Video helper missing");
                    ProcessStartInfo psi = new ProcessStartInfo("py.exe",
                        "-3 \"" + helper + "\" \"" + folder + "\" " + height.ToString(CultureInfo.InvariantCulture) + " " + Process.GetCurrentProcess().Id);
                    psi.UseShellExecute = false; psi.CreateNoWindow = true;
                    worker = Process.Start(psi);
                }
                catch { File.WriteAllText(Path.Combine(folder, "error.txt"), "Video helper unavailable"); }
            }
        }
        public static void Stop()
        {
            lock (Sync)
            {
                string old = folder;
                if (worker != null)
                {
                    try
                    {
                        if (!worker.HasExited)
                        {
                            File.WriteAllText(Path.Combine(old, "stop.txt"), "");
                            if (!worker.WaitForExit(1400))
                            {
                                using (Process kill = Process.Start(new ProcessStartInfo("taskkill.exe", "/PID " + worker.Id + " /T /F") { UseShellExecute = false, CreateNoWindow = true }))
                                    if (kill != null) kill.WaitForExit(1200);
                            }
                        }
                    }
                    catch { }
                    worker.Dispose(); worker = null;
                }
                folder = ""; id = "";
                try { if (old.Length != 0) Directory.Delete(old, true); } catch { }
            }
        }
        public static string State(out string streamId)
        {
            lock (Sync)
            {
                streamId = id;
                if (id.Length == 0) return "off";
                if (File.Exists(Path.Combine(folder, "error.txt"))) return "error";
                if (File.Exists(Path.Combine(folder, "ready.mp4"))) return "vod";
                if (File.Exists(Path.Combine(folder, "index.m3u8"))) return "live";
                try { if (worker == null || worker.HasExited) return "error"; } catch { return "error"; }
                return "starting";
            }
        }
        public static bool TryFile(string path, out string file, out string mime)
        {
            file = ""; mime = "";
            lock (Sync)
            {
                string prefix = "/video/" + id + "/";
                if (id.Length == 0 || !path.StartsWith(prefix, StringComparison.Ordinal)) return false;
                string name = path.Substring(prefix.Length);
                if (name == "ready.mp4") mime = "video/mp4";
                else if (name == "index.m3u8") mime = "application/vnd.apple.mpegurl";
                else if (System.Text.RegularExpressions.Regex.IsMatch(name, @"\Aseg[0-9]{6,12}\.ts\z")) mime = "video/mp2t";
                else return false;
                file = Path.Combine(folder, name);
                return File.Exists(file);
            }
        }
    }

    internal static class Runner
    {
        const int INPUT_KEYBOARD = 1;
        const uint KEYEVENTF_EXTENDEDKEY = 0x0001;
        const uint KEYEVENTF_KEYUP = 0x0002;
        const uint KEYEVENTF_UNICODE = 0x0004;

        [StructLayout(LayoutKind.Sequential)]
        struct MOUSEINPUT
        {
            public int dx;
            public int dy;
            public uint mouseData;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct KEYBDINPUT
        {
            public ushort wVk;
            public ushort wScan;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct HARDWAREINPUT
        {
            public uint uMsg;
            public ushort wParamL;
            public ushort wParamH;
        }

        [StructLayout(LayoutKind.Explicit)]
        struct INPUTUNION
        {
            [FieldOffset(0)] public MOUSEINPUT mi;
            [FieldOffset(0)] public KEYBDINPUT ki;
            [FieldOffset(0)] public HARDWAREINPUT hi;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct INPUT
        {
            public int type;
            public INPUTUNION u;
        }

        [DllImport("user32.dll", SetLastError = true)]
        static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

        [DllImport("user32.dll")]
        static extern bool LockWorkStation();

        [DllImport("user32.dll")]
        static extern IntPtr SendMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

        static readonly ushort[] Modifiers = { 0x11, 0x12, 0x10, 0x5B };

        static bool IsExtended(ushort vk)
        {
            if (vk >= 0x21 && vk <= 0x2E) return true;
            if (vk >= 0xA6 && vk <= 0xB7) return true;
            if (vk == 0x5B || vk == 0x5C) return true;
            return false;
        }

        static void SendKeyRaw(ushort vk, bool up)
        {
            INPUT[] inp = new INPUT[1];
            inp[0].type = INPUT_KEYBOARD;
            inp[0].u.ki.wVk = vk;
            inp[0].u.ki.wScan = 0;
            inp[0].u.ki.dwFlags = (up ? KEYEVENTF_KEYUP : 0u) | (IsExtended(vk) ? KEYEVENTF_EXTENDEDKEY : 0u);
            inp[0].u.ki.time = 0;
            inp[0].u.ki.dwExtraInfo = IntPtr.Zero;
            SendInput(1, inp, Marshal.SizeOf(typeof(INPUT)));
        }

        static ushort Vk(string key)
        {
            string k = (key ?? "").Trim().ToLowerInvariant();
            switch (k)
            {
                case "ctrl": case "control": return 0x11;
                case "alt": return 0x12;
                case "shift": return 0x10;
                case "win": case "windows": return 0x5B;
                case "esc": case "escape": return 0x1B;
                case "enter": case "return": return 0x0D;
                case "tab": return 0x09;
                case "space": return 0x20;
                case "backspace": case "back": return 0x08;
                case "delete": case "del": return 0x2E;
                case "insert": return 0x2D;
                case "up": return 0x26;
                case "down": return 0x28;
                case "left": return 0x25;
                case "right": return 0x27;
                case "home": return 0x24;
                case "end": return 0x23;
                case "pageup": return 0x21;
                case "pagedown": return 0x22;
                case "printscreen": case "prtsc": return 0x2C;
                case "pause": case "play": case "playpause": case "play/pause": return 0xB3;
                case "next": case "nexttrack": return 0xB0;
                case "prev": case "prevtrack": return 0xB1;
                case "stop": case "stoptrack": return 0xB2;
                case "mute": return 0xAD;
                case "volup": case "volumeup": case "vol+": return 0xAF;
                case "voldown": case "volumedown": case "vol-": return 0xAE;
                case "browserback": return 0xA6;
                case "browserforward": return 0xA7;
                case "browserhome": return 0xAC;
            }
            if (k.Length == 1)
            {
                char ch = char.ToUpperInvariant(k[0]);
                if ((ch >= 'A' && ch <= 'Z') || (ch >= '0' && ch <= '9')) return (ushort)ch;
            }
            if (k.Length >= 2 && k[0] == 'f')
            {
                int f;
                if (int.TryParse(k.Substring(1), NumberStyles.Integer, CultureInfo.InvariantCulture, out f) &&
                    f >= 1 && f <= 24)
                    return (ushort)(0x6F + f);
            }
            return 0;
        }

        public static void SendCombo(string combo)
        {
            string[] tokens = (combo ?? "").Split(new char[] { '+' }, StringSplitOptions.RemoveEmptyEntries);
            List<ushort> mods = new List<ushort>();
            List<ushort> keys = new List<ushort>();
            foreach (string t in tokens)
            {
                ushort vk = Vk(t);
                if (vk == 0) continue;
                if (Array.IndexOf(Modifiers, vk) >= 0)
                {
                    if (!mods.Contains(vk)) mods.Add(vk);
                }
                else keys.Add(vk);
            }
            foreach (ushort m in mods) SendKeyRaw(m, false);
            foreach (ushort k in keys)
            {
                SendKeyRaw(k, false);
                System.Threading.Thread.Sleep(18);
                SendKeyRaw(k, true);
            }
            for (int i = mods.Count - 1; i >= 0; i--) SendKeyRaw(mods[i], true);
        }

        public static void TypeText(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            foreach (char ch in text)
            {
                INPUT[] down = new INPUT[1];
                down[0].type = INPUT_KEYBOARD;
                down[0].u.ki.wVk = 0;
                down[0].u.ki.wScan = ch;
                down[0].u.ki.dwFlags = KEYEVENTF_UNICODE;
                down[0].u.ki.dwExtraInfo = IntPtr.Zero;
                SendInput(1, down, Marshal.SizeOf(typeof(INPUT)));

                INPUT[] up = new INPUT[1];
                up[0].type = INPUT_KEYBOARD;
                up[0].u.ki.wVk = 0;
                up[0].u.ki.wScan = ch;
                up[0].u.ki.dwFlags = KEYEVENTF_UNICODE | KEYEVENTF_KEYUP;
                up[0].u.ki.dwExtraInfo = IntPtr.Zero;
                SendInput(1, up, Marshal.SizeOf(typeof(INPUT)));
            }
        }

        public static string Run(DeckButton b)
        {
            string act = (b.Action ?? "").Trim().ToLowerInvariant();
            string t = (b.Target ?? "").Trim();
            try
            {
                switch (act)
                {
                    case "app":
                    case "url":
                        if (t.Length == 0) return "No target set";
                        Process.Start(new ProcessStartInfo(t) { UseShellExecute = true });
                        return "Opened";
                    case "cmd":
                        if (t.Length == 0) return "No command set";
                        Process.Start(new ProcessStartInfo("cmd.exe", "/c " + t)
                        {
                            UseShellExecute = false,
                            CreateNoWindow = true
                        });
                        return "Command sent";
                    case "powershell":
                        if (t.Length == 0) return "No script set";
                        Process.Start(new ProcessStartInfo("powershell.exe",
                            "-NoProfile -Command \"" +
                            t.Replace("\"", "\\\"") + "\"")
                        {
                            UseShellExecute = false,
                            CreateNoWindow = true
                        });
                        return "Script sent";
                    case "media":
                    case "key":
                        if (t.Length == 0) return "No keys set";
                        SendCombo(t);
                        return "Key sent";
                    case "text":
                        TypeText(t);
                        return "Typed";
                    case "lock":
                        LockWorkStation();
                        return "Locked";
                    case "sleep":
                        Process.Start("rundll32.exe", "powrprof.dll,SetSuspendState 0,1,0");
                        return "Sleeping";
                    case "monitoroff":
                        SendMessage(new IntPtr(0xFFFF), 0x0112, new IntPtr(0xF170), new IntPtr(2));
                        return "Monitor off";
                    case "shutdown":
                        Process.Start("shutdown.exe", "/s /t 0");
                        return "Shutting down";
                    case "restart":
                        Process.Start("shutdown.exe", "/r /t 0");
                        return "Restarting";
                    case "none":
                        return "No action";
                }
                return "Unknown action: " + act;
            }
            catch (Exception ex)
            {
                return "Error: " + ex.Message;
            }
        }
    }

    internal class Caster
    {
        public volatile string DeviceIp = "";
        public volatile string Url = "";
        public volatile bool Enabled;
        public volatile string LastStatus = "Off";
        public string CattPath;
        public volatile bool AutoConnect;
        public volatile string Identity="";
        public event Action<DisplayDevice> Found;
        string lastTarget="";
        public sealed class DisplayDevice {
            public string host{get;set;} public string uuid{get;set;} public string name{get;set;} public string model{get;set;}
            public override string ToString(){return name+" - "+model+" ("+host+")";}
        }
        internal static string[] Hotspot(){
            try{
                List<string[]> list=new List<string[]>();
                foreach(NetworkInterface n in NetworkInterface.GetAllNetworkInterfaces()){
                    if(n.OperationalStatus!=OperationalStatus.Up||n.Description.IndexOf("Wi-Fi Direct",StringComparison.OrdinalIgnoreCase)<0)continue;
                    foreach(UnicastIPAddressInformation a in n.GetIPProperties().UnicastAddresses){
                        if(a.Address.AddressFamily!=AddressFamily.InterNetwork||a.IPv4Mask==null||a.IPv4Mask.ToString()!="255.255.255.0")continue;
                        byte[] b=a.Address.GetAddressBytes();
                        if(!(b[0]==10||(b[0]==172&&b[1]>=16&&b[1]<=31)||(b[0]==192&&b[1]==168)))continue;
                        string[] candidate={a.Address.ToString(),a.IPv4Mask.ToString()};
                        if(candidate[0]=="192.168.137.1")return candidate;
                        list.Add(candidate);
                    }
                }
                if(list.Count==1)return list[0];
            }catch{}
            return null;
        }
        static bool ValidIp(string s){IPAddress a;return IPAddress.TryParse(s,out a)&&a.AddressFamily==AddressFamily.InterNetwork&&a.ToString()==s;}
        public List<DisplayDevice> Scan(string previous,string identity)
        {
            string[] h=Hotspot();if(h==null)throw new InvalidOperationException("Turn on Windows Mobile Hotspot first.");
            string python=Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(CattPath))??"","python.exe");
            string script=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"cast_discovery.py");
            if(!File.Exists(python)||!File.Exists(script))throw new IOException("Install the casting dependencies first.");
            Guid id;if(!String.IsNullOrEmpty(identity)&&!Guid.TryParse(identity,out id))throw new IOException("Invalid saved display.");
            string result=RunBounded(python,"\""+script+"\" "+h[0]+" "+h[1]+" \""+(ValidIp(previous)?previous:"")+"\" \""+identity+"\"",22000);
            if(result==null)throw new IOException("Display scan timed out.");
            List<DisplayDevice> all=new JavaScriptSerializer().Deserialize<List<DisplayDevice>>(result);
            return all??new List<DisplayDevice>();
        }
        internal static DisplayDevice Match(List<DisplayDevice> devices,string identity){
            if(String.IsNullOrEmpty(identity)||devices==null)return null;
            foreach(DisplayDevice d in devices)if(d!=null&&ValidIp(d.host)&&String.Equals(d.uuid,identity,StringComparison.OrdinalIgnoreCase))return d;
            return null;
        }
        bool Resolve(){
            string id=Identity;
            if(String.IsNullOrEmpty(id)){LastStatus="Choose a display first";return false;}
            if(Hotspot()==null){LastStatus="Waiting for Windows hotspot";return false;}
            LastStatus="Finding saved display...";
            DisplayDevice d=Match(Scan(DeviceIp,id),id);
            if(!running||!Enabled||!AutoConnect||id!=Identity)return false;
            if(d==null){LastStatus="Waiting for saved display";return false;}
            if(DeviceIp!=d.host)forceCast=true;
            DeviceIp=d.host;Action<DisplayDevice> f=Found;if(f!=null)f(d);return true;
        }
        internal static string RunBounded(string exe,string args,int ms){
            using(Process p=Process.Start(new ProcessStartInfo(exe,args){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true})){
                var output=p.StandardOutput.ReadToEndAsync();var error=p.StandardError.ReadToEndAsync();
                if(!p.WaitForExit(ms)){try{p.Kill();}catch{}return null;}
                if(!output.Wait(1500)||!error.Wait(1500)||p.ExitCode!=0)return null;
                return output.Result;
            }
        }
        // Use the Windows WinRT tethering API in-process, respecting system permissions.
        public static string HotspotState(bool start,Func<bool> allowed){
            Type network=Type.GetType("Windows.Networking.Connectivity.NetworkInformation, Windows.Networking.Connectivity, ContentType=WindowsRuntime",true);
            Type manager=Type.GetType("Windows.Networking.NetworkOperators.NetworkOperatorTetheringManager, Windows.Networking.NetworkOperators, ContentType=WindowsRuntime",true);
            object profile=network.GetMethod("GetInternetConnectionProfile").Invoke(null,null);
            if(profile==null)return "Waiting for internet connection";
            object tether=null;
            foreach(var method in manager.GetMethods()){
                if(method.Name=="CreateFromConnectionProfile"&&method.GetParameters().Length==1){tether=method.Invoke(null,new object[]{profile});break;}
            }
            if(tether==null)return "Hotspot unavailable";
            var state=manager.GetProperty("TetheringOperationalState");
            string current=Convert.ToString(state.GetValue(tether,null));
            if(!start||current=="On"||current=="InTransition"||allowed==null||!allowed())return current;
            var capability=manager.GetMethod("GetTetheringCapabilityFromConnectionProfile");
            if(Convert.ToString(capability.Invoke(null,new object[]{profile}))!="Enabled")return "Hotspot unavailable";
            var begin=manager.GetMethod("StartTetheringAsync",Type.EmptyTypes);
            if(begin==null||!allowed())return "Off";
            var result=NowPlaying.Await(begin.Invoke(tether,null),begin.ReturnType);
            return Convert.ToString(state.GetValue(tether,null));
        }
        public static bool StartHotspot(Func<bool> allowed){return HotspotState(true,allowed)=="On";}

        Thread thread;
        volatile bool running;
        volatile bool forceCast;
        AutoResetEvent wake = new AutoResetEvent(false);
        DateTime lastCast = DateTime.MinValue;

        public Caster()
        {
            CattPath = FindCatt();
        }

        public static string FindCatt()
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string[] versions = { "Python313", "Python312", "Python311", "Python310" };
            foreach (string v in versions)
            {
                string p = Path.Combine(local, @"Programs\Python\" + v + @"\Scripts\catt.exe");
                if (File.Exists(p)) return p;
            }
            try
            {
                string pathVar = Environment.GetEnvironmentVariable("PATH");
                if (pathVar != null)
                {
                    foreach (string dir in pathVar.Split(';'))
                    {
                        string d = (dir ?? "").Trim();
                        if (d.Length == 0) continue;
                        string p;
                        try { p = Path.Combine(d, "catt.exe"); }
                        catch { continue; }
                        if (File.Exists(p)) return p;
                    }
                }
            }
            catch { }
            return "catt.exe";
        }

        public void Start()
        {
            if (running) return;
            running = true;
            thread = new Thread(Loop);
            thread.IsBackground = true;
            thread.Priority = ThreadPriority.BelowNormal;
            thread.Start();
        }

        public void Stop()
        {
            running = false;
            try { wake.Set(); } catch { }
        }

        public void Wake()
        {
            try { wake.Set(); } catch { }
        }

        public void CastNow()
        {
            forceCast = true;
            LastStatus = "Casting...";
            Wake();
        }

        void Loop()
        {
            while (running)
            {
                try
                {
                    if (!Enabled)
                    {
                        LastStatus = "Off";
                    }
                    else if (!AutoConnect && string.IsNullOrEmpty(DeviceIp))
                    {
                        LastStatus = "Set display IP";
                    }
                    else if (string.IsNullOrEmpty(Url))
                    {
                        LastStatus = "Starting server...";
                    }
                    else
                    {
                        if(!AutoConnect||Resolve())Cycle();
                    }
                }
                catch (Exception ex)
                {
                    LastStatus = "Error: " + ex.Message;
                }
                wake.WaitOne(Enabled&&AutoConnect&&LastStatus!="Casting"?20000:120000, false);
            }
        }

        void Cycle()
        {
            Uri url;string[] hotspot=Hotspot();
            string target=Url;
            if(hotspot!=null&&ValidIp(DeviceIp)&&Uri.TryCreate(Url,UriKind.Absolute,out url)){
                byte[] a=IPAddress.Parse(DeviceIp).GetAddressBytes(),b=IPAddress.Parse(hotspot[0]).GetAddressBytes();
                if(a[0]==b[0]&&a[1]==b[1]&&a[2]==b[2])target=new UriBuilder(url){Host=hotspot[0]}.Uri.AbsoluteUri;
            }
            if(target!=lastTarget){forceCast=true;lastTarget=target;}
            bool force = forceCast;
            forceCast = false;
            if (force)
            {
                Cast();
                return;
            }

            string info = RunCatt("info", 25000);
            if (info == null) return;

            bool active = info.IndexOf("DashCast", StringComparison.OrdinalIgnoreCase) >= 0;
            bool standby = info.IndexOf("is_stand_by: True", StringComparison.OrdinalIgnoreCase) >= 0;

            if (!active) Cast();
            else if (standby && (DateTime.UtcNow - lastCast).TotalMinutes >= 4.0) Cast();
            else LastStatus = "Casting";
        }

        void Cast()
        {
            if(!Enabled||!running)return;
            LastStatus = "Casting...";
            string outp = RunCatt("cast_site \"" + lastTarget + "\"", 45000);
            if (outp != null)
            {
                lastCast = DateTime.UtcNow;
                LastStatus = "Casting";
            }
        }

        string RunCatt(string args, int timeoutMs)
        {
            if(!ValidIp(DeviceIp)||!Enabled||!running){LastStatus="Invalid or disabled display";return null;}
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(CattPath);
                psi.Arguments = "-d " + DeviceIp + " " + args;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.EnvironmentVariables["PYTHONIOENCODING"] = "utf-8";
                using (Process p = Process.Start(psi))
                {
                    var output=p.StandardOutput.ReadToEndAsync();var errors=p.StandardError.ReadToEndAsync();
                    Stopwatch clock=Stopwatch.StartNew();
                    while(!p.WaitForExit(200)){
                        if(!running||!Enabled||clock.ElapsedMilliseconds>=timeoutMs){try{p.Kill();}catch{}LastStatus="Cancelled or timeout";return null;}
                    }
                    if(!output.Wait(1000)||!errors.Wait(1000))return null;
                    string stdout=output.Result,stderr=errors.Result;
                    if (!p.HasExited)
                    {
                        try { p.Kill(); } catch { }
                        LastStatus = "Timeout";
                        return null;
                    }
                    if (p.ExitCode != 0)
                    {
                        LastStatus = FirstLine(stderr, stdout);
                        return null;
                    }
                    return stdout + stderr;
                }
            }
            catch
            {
                LastStatus = "catt not found";
                return null;
            }
        }

        static string FirstLine(string a, string b)
        {
            string text = !string.IsNullOrEmpty(a) ? a : b;
            if (string.IsNullOrEmpty(text)) return "Display unreachable";
            string[] lines = text.Replace("\r", "").Split('\n');
            foreach (string l in lines)
            {
                string t = (l ?? "").Trim();
                if (t.Length == 0) continue;
                if (t.Length > 70) t = t.Substring(0, 70) + "...";
                return t;
            }
            return "Display unreachable";
        }
    }

    // Session-gated LAN mirror. Sharing and input are opt-in on the Windows PC.
    internal static class ScreenShare
    {
        static readonly object Sync=new object();
        static readonly object CaptureSync=new object();
        static volatile bool active, control;
        static DateTime lastFrame=DateTime.MinValue;
        static int maxWidth=1920,maxHeight=1080;
        static long frameSequence, generation;
        public static long Generation {get{return Interlocked.Read(ref generation);}}
        public static int Height {get{return maxHeight;}}
        static readonly Semaphore StreamSlots=new Semaphore(4,4);
        static string display;
        static byte[] cached;
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hwnd);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hwnd,IntPtr dc);
        [DllImport("gdi32.dll")] static extern int SetStretchBltMode(IntPtr dc,int mode);
        [DllImport("gdi32.dll")] static extern bool StretchBlt(IntPtr dest,int x,int y,int w,int h,IntPtr src,int sx,int sy,int sw,int sh,uint rop);
        [DllImport("user32.dll")] static extern bool SetCursorPos(int x,int y);
        [DllImport("user32.dll")] static extern void mouse_event(uint flags,uint dx,uint dy,uint data,UIntPtr extra);
        [DllImport("user32.dll")] static extern void keybd_event(byte key,byte scan,uint flags,UIntPtr extra);
        public static void Start(string screen,bool allowInput,int height=1080)
        {
            Stop();
            lock(CaptureSync){display=screen;maxHeight=height==720?720:height==1440?1440:1080;maxWidth=maxHeight*16/9;cached=null;lastFrame=DateTime.MinValue;frameSequence=0;control=allowInput;active=true;}
        }
        public static void Stop(){active=false;Interlocked.Increment(ref generation);lock(Sync){control=false;ReleaseTouch(true);ReleaseDrag();}lock(CaptureSync){cached=null;}}
        public static bool Active {get{return active;}}
        public static bool ControlEnabled {get{return active&&control;}}
        public static bool TryStream(){return StreamSlots.WaitOne(0);}
        public static void EndStream(){StreamSlots.Release();}
        public static long Sequence {get{return Interlocked.Read(ref frameSequence);}}
        static Screen Selected(){foreach(Screen s in Screen.AllScreens)if(s.DeviceName==display)return s;return null;}
        static string EncoderPath()
        {
            try{
                foreach(string dir in (Environment.GetEnvironmentVariable("PATH")??"").Split(';')){
                    string clean=dir.Trim().Trim('"');if(!Path.IsPathRooted(clean))continue;
                    string file=Path.Combine(clean,"ffmpeg.exe");if(File.Exists(file))return file;
                }
            }catch{}
            return null;
        }
        public static Process StartEncoder(bool hardware)
        {
            if(!active)return null;
            Screen s=Selected();string exe=EncoderPath();if(s==null||exe==null)return null;
            Rectangle r=s.Bounds;
            double ratio=Math.Min(1.0,Math.Min((double)maxWidth/r.Width,(double)maxHeight/r.Height));
            int w=Math.Max(2,((int)(r.Width*ratio))&~1),h=Math.Max(2,((int)(r.Height*ratio))&~1);
            int bitrate=h<=720?2500:h<=1080?4000:6500;
            string enc=hardware?"-c:v h264_nvenc -preset p1 -tune ull -zerolatency 1 -rc cbr ":"-c:v libx264 -preset ultrafast -tune zerolatency -threads 4 ";
            string args=String.Format(CultureInfo.InvariantCulture,"-hide_banner -loglevel error -nostdin -f gdigrab -framerate 30 -draw_mouse 1 -offset_x {0} -offset_y {1} -video_size {2}x{3} -i desktop -vf scale={4}:{5}:flags=fast_bilinear,format=yuv420p {6}-bf 0 -g 30 -b:v {7}k -maxrate {7}k -bufsize {8}k -profile:v main -level:v {9} -an -movflags +empty_moov+default_base_moof+frag_every_frame -flush_packets 1 -f mp4 pipe:1",r.Left,r.Top,r.Width,r.Height,w,h,enc,bitrate,bitrate/8,maxHeight>1080?"5.1":"4.2");
            Process p=new Process();p.StartInfo=new ProcessStartInfo(exe,args){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
            p.ErrorDataReceived+=delegate{};
            try{if(!p.Start()){p.Dispose();return null;}p.BeginErrorReadLine();return p;}catch{try{if(!p.HasExited)p.Kill();}catch{}p.Dispose();return null;}
        }

        public static byte[] Frame()
        {
            lock(CaptureSync)
            {
                if(!active)return null;
                if(cached!=null&&(DateTime.UtcNow-lastFrame).TotalMilliseconds<30)return cached;
                DateTime captureStarted=DateTime.UtcNow;
                Screen s=Selected();if(s==null)return null;
                Rectangle r=s.Bounds;
                if(r.Width<1||r.Height<1||r.Width>10000||r.Height>10000)return null;
                try{
                    double ratio=Math.Min(1.0,Math.Min((double)maxWidth/r.Width,(double)maxHeight/r.Height));
                    int width=Math.Max(1,(int)(r.Width*ratio)),height=Math.Max(1,(int)(r.Height*ratio));
                    using(Bitmap scaled=new Bitmap(width,height,System.Drawing.Imaging.PixelFormat.Format24bppRgb))
                    using(Graphics g=Graphics.FromImage(scaled))
                    using(MemoryStream stream=new MemoryStream())
                    {
                        IntPtr from=GetDC(IntPtr.Zero),to=IntPtr.Zero;
                        try{
                            if(from==IntPtr.Zero)return null;
                            to=g.GetHdc();
                            SetStretchBltMode(to,3);
                            if(!StretchBlt(to,0,0,width,height,from,r.Left,r.Top,r.Width,r.Height,0x00CC0020))return null;
                        }finally{if(to!=IntPtr.Zero)g.ReleaseHdc(to);if(from!=IntPtr.Zero)ReleaseDC(IntPtr.Zero,from);}
                        System.Drawing.Imaging.ImageCodecInfo jpeg=null;
                        foreach(System.Drawing.Imaging.ImageCodecInfo c in System.Drawing.Imaging.ImageCodecInfo.GetImageEncoders())if(c.MimeType=="image/jpeg")jpeg=c;
                        if(jpeg==null)return null;
                        using(System.Drawing.Imaging.EncoderParameters p=new System.Drawing.Imaging.EncoderParameters(1))
                        {p.Param[0]=new System.Drawing.Imaging.EncoderParameter(System.Drawing.Imaging.Encoder.Quality,76L);scaled.Save(stream,jpeg,p);}
                        if(!active)return null;cached=stream.ToArray();lastFrame=captureStarted;Interlocked.Increment(ref frameSequence);return cached;
                    }
                }catch{return null;}
            }
        }
        [StructLayout(LayoutKind.Sequential)]
        struct PointerInfo
        {
            public uint type,id,frame,flags; public IntPtr source,target;
            public Point pixel,himetric,pixelRaw,himetricRaw;
            public uint time,history;public int input;public uint keys;public ulong performance;public uint change;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct TouchInfo
        {
            public PointerInfo pointer;public uint flags,mask;
            public int left,top,right,bottom,rawLeft,rawTop,rawRight,rawBottom;
            public uint orientation,pressure;
        }
        [DllImport("user32.dll",SetLastError=true)] static extern bool InitializeTouchInjection(uint max,uint feedback);
        [DllImport("user32.dll",SetLastError=true)] static extern bool InjectTouchInput(uint count,[In] TouchInfo[] contacts);
        static bool touchInitialized,touchDown,dragDown;
        static string dragOwner;
        static DateTime dragAt;
        static void ReleaseDrag(){if(dragDown)mouse_event(4,0,0,0,UIntPtr.Zero);dragDown=false;dragOwner=null;}
        static Point touchPoint;
        static string touchOwner;
        static DateTime touchAt;
        static readonly System.Threading.Timer TouchWatchdog=new System.Threading.Timer(delegate{
            lock(Sync){if(touchDown&&(DateTime.UtcNow-touchAt).TotalSeconds>2)ReleaseTouch(true);if(dragDown&&(DateTime.UtcNow-dragAt).TotalSeconds>3)ReleaseDrag();}
        },null,500,500);
        static bool Inject(uint flags,Point p)
        {
            try{
                if(!touchInitialized){touchInitialized=InitializeTouchInjection(1,3);if(!touchInitialized)return false;}
                TouchInfo t=new TouchInfo();
                t.pointer.type=2;t.pointer.id=1;t.pointer.flags=flags;t.pointer.pixel=p;
                t.mask=7;t.left=p.X-2;t.top=p.Y-2;t.right=p.X+2;t.bottom=p.Y+2;t.orientation=90;t.pressure=512;
                return InjectTouchInput(1,new TouchInfo[]{t});
            }catch{return false;}
        }
        static void ReleaseTouch(bool cancel)
        {
            if(touchDown)Inject(0x40000U|(cancel?0x8000U:0U),touchPoint);
            touchDown=false;touchOwner=null;
        }
        static bool Touch(string action,Rectangle r,double x,double y,string owner)
        {
            Point p=new Point(r.Left+(int)(x*(r.Width-1)),r.Top+(int)(y*(r.Height-1)));
            if(action=="touchDown"){
                if(touchDown&&touchOwner!=owner)return false;
                ReleaseTouch(true);
                if(!Inject(0x10006,p))return false;
                touchPoint=p;touchOwner=owner;touchDown=true;touchAt=DateTime.UtcNow;return true;
            }
            if(!touchDown||touchOwner!=owner)return false;
            if(action=="touchCancel"){ReleaseTouch(true);return true;}
            if(action=="touchUp"){
                if(p!=touchPoint&&Inject(0x20006,p))touchPoint=p;
                bool ok=Inject(0x40000,touchPoint);touchDown=false;touchOwner=null;return ok;
            }
            if(!Inject(0x20006,p)){ReleaseTouch(true);return false;}
            touchPoint=p;touchAt=DateTime.UtcNow;return true;
        }
        static double Coordinate(Dictionary<string,object> data,string name)
        {
            double n;if(!data.ContainsKey(name)||!Double.TryParse(Convert.ToString(data[name],CultureInfo.InvariantCulture),NumberStyles.Float,CultureInfo.InvariantCulture,out n)||Double.IsNaN(n)||Double.IsInfinity(n)||n<0||n>1)throw new ArgumentException("Invalid coordinate");
            return n;
        }
        static void Position(Rectangle r,double x,double y){SetCursorPos(r.Left+(int)(x*(r.Width-1)),r.Top+(int)(y*(r.Height-1)));}
        public static bool Input(string body,string owner)
        {
            lock(Sync)
            {
                if(!control||!active)return false;
                Screen s=Selected();if(s==null||body.Length>1024)return false;
                try{
                    Dictionary<string,object> d=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Dictionary<string,object>>(body);
                    string action=Convert.ToString(d["action"]);Rectangle r=s.Bounds;
                    if(action=="key"){
                        string key=Convert.ToString(d["key"]);
                        Dictionary<string,byte> keys=new Dictionary<string,byte>{{"Enter",13},{"Escape",27},{"Backspace",8},{"Tab",9},{"ArrowLeft",37},{"ArrowUp",38},{"ArrowRight",39},{"ArrowDown",40},{"Delete",46},{"Home",36},{"End",35},{"PageUp",33},{"PageDown",34},{" ",32}};
                        byte k;if(!keys.TryGetValue(key,out k)){
                            if(key.Length!=1)return false;char ch=Char.ToUpperInvariant(key[0]);if(!((ch>='A'&&ch<='Z')||(ch>='0'&&ch<='9')))return false;k=(byte)ch;
                        }
                        bool shift=key.Length==1&&Char.IsUpper(key[0]);if(shift)keybd_event(16,0,0,UIntPtr.Zero);
                        try{keybd_event(k,0,0,UIntPtr.Zero);keybd_event(k,0,2,UIntPtr.Zero);}finally{if(shift)keybd_event(16,0,2,UIntPtr.Zero);}return true;
                    }
                    double x=Coordinate(d,"x"),y=Coordinate(d,"y");
                    if(action=="dragStart"){
                        if((dragDown&&dragOwner!=owner)||(touchDown&&touchOwner!=owner))return false;
                        ReleaseTouch(true);ReleaseDrag();Position(r,x,y);mouse_event(2,0,0,0,UIntPtr.Zero);dragDown=true;dragOwner=owner;dragAt=DateTime.UtcNow;return true;
                    }
                    if(action=="dragMove"||action=="dragEnd"||action=="dragCancel"){
                        if(!dragDown||dragOwner!=owner)return false;
                        if(action!="dragCancel")Position(r,x,y);
                        dragAt=DateTime.UtcNow;if(action!="dragMove")ReleaseDrag();return true;
                    }
                    if(dragDown|| (touchDown&&touchOwner!=owner))return false;
                    if(action=="touchDown"||action=="touchMove"||action=="touchUp"||action=="touchCancel")return Touch(action,r,x,y,owner);
                    if(action=="wheel"){
                        double amount;if(!Double.TryParse(Convert.ToString(d["delta"],CultureInfo.InvariantCulture),NumberStyles.Float,CultureInfo.InvariantCulture,out amount)||Double.IsNaN(amount)||Double.IsInfinity(amount)||Math.Abs(amount)>480)return false;
                        Position(r,x,y);mouse_event(0x800,0,0,unchecked((uint)(int)amount),UIntPtr.Zero);return true;
                    }
                    if(action=="drag"){
                        double x2=Coordinate(d,"x2"),y2=Coordinate(d,"y2");Position(r,x,y);mouse_event(2,0,0,0,UIntPtr.Zero);
                        try{for(int i=1;i<=8;i++){Position(r,x+(x2-x)*i/8,y+(y2-y)*i/8);Thread.Sleep(12);}}finally{mouse_event(4,0,0,0,UIntPtr.Zero);}return true;
                    }
                    if(action!="tap"&&action!="right"&&action!="double"&&action!="scrollUp"&&action!="scrollDown")return false;
                    Position(r,x,y);
                    if(action=="scrollUp"||action=="scrollDown"){mouse_event(0x800,0,0,unchecked((uint)(action=="scrollUp"?120:-120)),UIntPtr.Zero);return true;}
                    uint down=action=="right"?8U:2U,up=action=="right"?16U:4U;
                    mouse_event(down,0,0,0,UIntPtr.Zero);mouse_event(up,0,0,0,UIntPtr.Zero);
                    if(action=="double"){Thread.Sleep(65);mouse_event(down,0,0,0,UIntPtr.Zero);mouse_event(up,0,0,0,UIntPtr.Zero);}return true;
                }catch{return false;}
            }
        }
    }

    // Relative mouse input, separate from video capture. One explicitly enabled controller.
    internal static class PrecisionPad
    {
        static readonly object Sync=new object();
        static bool enabled, dragging;
        static string owner;
        static long generation;
        public static bool Enabled {get{lock(Sync)return enabled;}}
        public static bool Busy {get{lock(Sync)return owner!=null;}}
        [DllImport("user32.dll")] static extern void mouse_event(uint flags,uint dx,uint dy,uint data,UIntPtr extra);
        [DllImport("user32.dll")] static extern void keybd_event(byte key,byte scan,uint flags,UIntPtr extra);
        static void Mouse(uint f,int x=0,int y=0,int data=0){mouse_event(f,unchecked((uint)x),unchecked((uint)y),unchecked((uint)data),UIntPtr.Zero);}
        static void Release(){if(dragging)Mouse(4);dragging=false;}
        public static void Start(){lock(Sync){Release();owner=null;generation++;enabled=true;}}
        public static void Stop(){lock(Sync){enabled=false;generation++;Release();owner=null;}}
        public static bool Open(string id,out long version){lock(Sync){version=generation;if(!enabled||owner!=null)return false;owner=id;return true;}}
        public static bool Valid(string id,long version){lock(Sync)return enabled&&generation==version&&owner==id;}
        public static void Close(string id,long version){lock(Sync){if(owner==id&&generation==version){Release();owner=null;}}}
        static void Chord(params byte[] keys)
        {
            int pressed=0;
            try{foreach(byte k in keys){keybd_event(k,0,0,UIntPtr.Zero);pressed++;}}
            finally{for(int i=pressed-1;i>=0;i--)keybd_event(keys[i],0,2,UIntPtr.Zero);}
        }
        static bool Number(string value,int limit,out int n){return Int32.TryParse(value,NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out n)&&n>=-limit&&n<=limit;}
        public static bool Command(string id,long version,string command)
        {
            lock(Sync)
            {
                if(!enabled||owner!=id||generation!=version||command.Length>96)return false;
                string[] p=command.Split(',');int x,y;
                switch(p[0]){
                    case "m":
                        if(p.Length!=3||!Number(p[1],500,out x)||!Number(p[2],500,out y))return false;
                        Mouse(1,x,y);return true;
                    case "w":
                        if(p.Length!=3||!Number(p[1],480,out x)||!Number(p[2],480,out y)||dragging)return false;
                        if(y!=0)Mouse(0x800,0,0,y);if(x!=0)Mouse(0x1000,0,0,x);return true;
                    case "z":
                        if(p.Length!=2||!Number(p[1],240,out y)||dragging)return false;
                        keybd_event(17,0,0,UIntPtr.Zero);try{Mouse(0x800,0,0,y);}finally{keybd_event(17,0,2,UIntPtr.Zero);}return true;
                    case "down":if(p.Length!=1)return false;if(!dragging){Mouse(2);dragging=true;}return true;
                    case "up":if(p.Length!=1)return false;Release();return true;
                }
                if(p.Length!=1||dragging)return false;
                switch(p[0]){
                    case "left":Mouse(2);Mouse(4);return true;
                    case "right":Mouse(8);Mouse(16);return true;
                    case "middle":Mouse(32);Mouse(64);return true;
                    case "task":Chord(91,9);return true;
                    case "desktop":Chord(91,68);return true;
                    case "nextapp":Chord(18,9);return true;
                    case "prevapp":Chord(18,16,9);return true;
                    case "leftdesk":Chord(91,17,37);return true;
                    case "rightdesk":Chord(91,17,39);return true;
                    case "back":Chord(18,37);return true;
                    case "forward":Chord(18,39);return true;
                    case "start":Chord(91);return true;
                    case "volumeup":Chord(175);return true;
                    case "volumedown":Chord(174);return true;
                    case "mute":Chord(173);return true;
                    case "play":Chord(179);return true;
                    case "escape":Chord(27);return true;
                    case "none":return true;
                    default:return false;
                }
            }
        }
    }

    internal class DeckServer
    {
        TcpListener listener;
        Thread thread;
        public volatile bool Running;
        public int Port;
        public DeckConfig Config;
        public NowPlaying Now;
        public string LastError = "";
        public string PairingCode { get; private set; }
        readonly byte[] html;
        readonly Func<DeckButton, string> actionRunner;
        readonly string secretPath;
        byte[] authKey;
        readonly object pairingLock = new object();
        readonly Semaphore requestSlots = new Semaphore(64, 64);
        readonly Dictionary<string, int> pairingAttempts = new Dictionary<string, int>();
        const string AuthCookie = "strodeck_session";
        const int SessionLifetimeSeconds = 604800;
        const int MaxPairingAttempts = 5;
        int totalFailedPairingAttempts;
        const int MaxGlobalPairingAttempts = 5;

        static readonly string Stamp = GetStamp();

        static string GetStamp()
        {
            try { return File.GetLastWriteTimeUtc(typeof(DeckServer).Assembly.Location).Ticks.ToString(); }
            catch { return "1"; }
        }

        public DeckServer(int port, DeckConfig config)
            : this(port, config, null, DefaultSecretPath(), null)
        {
        }

        internal DeckServer(int port, DeckConfig config, Func<DeckButton, string> runner,
            string keyPath, string pairingCode)
        {
            Port = port;
            Config = config;
            Now = new NowPlaying();
            html = LoadHtml();
            actionRunner = runner;
            secretPath = keyPath;
            PairingCode = pairingCode ?? GeneratePairingCode();
        }

        static string DefaultSecretPath()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Stro-Deck", "server.key");
        }

        static string GeneratePairingCode()
        {
            byte[] bytes = new byte[4];
            uint value;
            using (RandomNumberGenerator rng = RandomNumberGenerator.Create())
            {
                do { rng.GetBytes(bytes); value = BitConverter.ToUInt32(bytes, 0); }
                while (value >= 4294960000U);
            }
            return (value % 10000U).ToString("D4", System.Globalization.CultureInfo.InvariantCulture);
        }

        static byte[] LoadOrCreateKey(string path)
        {
            string directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            try
            {
                using (FileStream stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    byte[] created = new byte[32];
                    using (RandomNumberGenerator rng = RandomNumberGenerator.Create()) rng.GetBytes(created);
                    stream.Write(created, 0, created.Length);
                    stream.Flush(true);
                    return created;
                }
            }
            catch (IOException)
            {
                if (!File.Exists(path)) throw;
                byte[] existing = File.ReadAllBytes(path);
                if (existing.Length != 32) throw new InvalidDataException("The local authorization key is invalid.");
                return existing;
            }
        }

        static byte[] Hmac(byte[] key, byte[] data)
        {
            using (HMACSHA256 hmac = new HMACSHA256(key)) return hmac.ComputeHash(data);
        }

        static bool FixedTimeEquals(byte[] left, byte[] right)
        {
            if (left == null || right == null) return false;
            int diff = left.Length ^ right.Length;
            int length = Math.Max(left.Length, right.Length);
            for (int i = 0; i < length; i++)
            {
                byte a = i < left.Length ? left[i] : (byte)0;
                byte b = i < right.Length ? right[i] : (byte)0;
                diff |= a ^ b;
            }
            return diff == 0;
        }

        static bool FixedTimeEquals(string left, string right)
        {
            using (SHA256 sha = SHA256.Create())
                return FixedTimeEquals(sha.ComputeHash(Encoding.UTF8.GetBytes(left ?? "")),
                    sha.ComputeHash(Encoding.UTF8.GetBytes(right ?? "")));
        }

        static string Base64Url(byte[] value)
        {
            return Convert.ToBase64String(value).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        static byte[] FromBase64Url(string value)
        {
            string s = value.Replace('-', '+').Replace('_', '/');
            while (s.Length % 4 != 0) s += "=";
            return Convert.FromBase64String(s);
        }

        string CreateSessionToken()
        {
            byte[] payload = new byte[40];
            byte[] expiry = BitConverter.GetBytes(DateTime.UtcNow.AddSeconds(SessionLifetimeSeconds).Ticks);
            Buffer.BlockCopy(expiry, 0, payload, 0, expiry.Length);
            byte[] nonce = new byte[32];
            using (RandomNumberGenerator rng = RandomNumberGenerator.Create())
                rng.GetBytes(nonce);
            Buffer.BlockCopy(nonce, 0, payload, 8, nonce.Length);
            byte[] signature = Hmac(authKey, payload);
            byte[] token = new byte[payload.Length + signature.Length];
            Buffer.BlockCopy(payload, 0, token, 0, payload.Length);
            Buffer.BlockCopy(signature, 0, token, payload.Length, signature.Length);
            return Base64Url(token);
        }

        bool IsValidSession(string token)
        {
            if (string.IsNullOrEmpty(token)) return false;
            try
            {
                byte[] value = FromBase64Url(token);
                if (value.Length != 72) return false;
                byte[] payload = new byte[40];
                byte[] supplied = new byte[32];
                Buffer.BlockCopy(value, 0, payload, 0, payload.Length);
                Buffer.BlockCopy(value, payload.Length, supplied, 0, supplied.Length);
                if (!FixedTimeEquals(Hmac(authKey, payload), supplied)) return false;
                long expiryTicks = BitConverter.ToInt64(payload, 0);
                return expiryTicks > DateTime.UtcNow.Ticks &&
                    expiryTicks <= DateTime.UtcNow.AddSeconds(SessionLifetimeSeconds + 60).Ticks;
            }
            catch (FormatException) { return false; }
            catch (ArgumentException) { return false; }
        }

        static string CookieValue(string cookieHeader)
        {
            if (string.IsNullOrEmpty(cookieHeader)) return null;
            string[] cookies = cookieHeader.Split(';');
            foreach (string cookie in cookies)
            {
                int equals = cookie.IndexOf('=');
                if (equals > 0 && cookie.Substring(0, equals).Trim().Equals(AuthCookie, StringComparison.Ordinal))
                    return cookie.Substring(equals + 1).Trim();
            }
            return null;
        }

        static string JsonString(string body,string property)
        {
            try{
                JavaScriptSerializer parser=new JavaScriptSerializer{MaxJsonLength=8192,RecursionLimit=8};
                Dictionary<string,object> values=parser.Deserialize<Dictionary<string,object>>(body);
                object result;return values!=null&&values.TryGetValue(property,out result)?result as string:null;
            }catch{return null;}
        }

        bool IsAllowedHost(string host, IPAddress localAddress)
        {
            if (string.IsNullOrEmpty(host) || host.IndexOf('@') >= 0) return false;
            Uri uri;
            if (!Uri.TryCreate("http://" + host + "/", UriKind.Absolute, out uri) ||
                !string.IsNullOrEmpty(uri.UserInfo) || uri.Port != Port ||
                uri.AbsolutePath != "/" || uri.Query.Length != 0 || uri.Fragment.Length != 0)
                return false;

            IPAddress address;
            if (IPAddress.TryParse(uri.Host, out address))
                return address.AddressFamily == AddressFamily.InterNetwork && address.Equals(localAddress);
            return uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase) &&
                localAddress.Equals(IPAddress.Loopback);
        }

        bool IsSameOrigin(string origin, string host, IPAddress localAddress)
        {
            if (string.IsNullOrEmpty(origin)) return false;
            Uri uri;
            if (!Uri.TryCreate(origin, UriKind.Absolute, out uri) ||
                !uri.Scheme.Equals("http", StringComparison.OrdinalIgnoreCase) ||
                !string.IsNullOrEmpty(uri.UserInfo) || uri.Query.Length != 0 ||
                uri.Fragment.Length != 0 || uri.AbsolutePath != "/")
                return false;
            Uri hostUri;
            if (!Uri.TryCreate("http://" + host + "/", UriKind.Absolute, out hostUri)) return false;
            return uri.Host.Equals(hostUri.Host, StringComparison.OrdinalIgnoreCase) &&
                uri.Port == Port && hostUri.Port == Port && IsAllowedHost(host, localAddress);
        }

        bool AllowPairingAttempt(string remoteAddress, bool failedAttempt)
        {
            lock (pairingLock)
            {
                int attempts;
                pairingAttempts.TryGetValue(remoteAddress, out attempts);
                if (attempts >= MaxPairingAttempts || totalFailedPairingAttempts >= MaxGlobalPairingAttempts) return false;
                if (failedAttempt)
                {
                    if (attempts == 0 && pairingAttempts.Count >= 1024) return false;
                    pairingAttempts[remoteAddress] = attempts + 1;
                    totalFailedPairingAttempts++;
                }
                return true;
            }
        }

        static byte[] LoadHtml()
        {
            try
            {
                using (Stream s = typeof(DeckServer).Assembly.GetManifestResourceStream("deck.html"))
                {
                    if (s == null) return Encoding.UTF8.GetBytes("<h1>deck.html missing</h1>");
                    using (MemoryStream ms = new MemoryStream())
                    {
                        s.CopyTo(ms);
                        return ms.ToArray();
                    }
                }
            }
            catch
            {
                return Encoding.UTF8.GetBytes("<h1>deck.html missing</h1>");
            }
        }

        public bool Start()
        {
            try { authKey = LoadOrCreateKey(secretPath); }
            catch (Exception ex)
            {
                LastError = "Could not initialize local authorization: " + ex.Message;
                Running = false;
                return false;
            }
            for (int p = Port; p < Port + 20; p++)
            {
                try
                {
                    TcpListener l = new TcpListener(IPAddress.Any, p);
                    l.Start();
                    listener = l;
                    Port = p;
                    Running = true;
                    if (Now != null) Now.Start();
                    thread = new Thread(AcceptLoop);
                    thread.IsBackground = true;
                    thread.Start();
                    return true;
                }
                catch (Exception ex)
                {
                    LastError = ex.Message;
                }
            }
            Running = false;
            return false;
        }

        public void Stop()
        {
            Running = false;
            PrecisionPad.Stop();
            if (Now != null) Now.Stop();
            try { if (listener != null) listener.Stop(); }
            catch { }
        }

        void AcceptLoop()
        {
            while (Running)
            {
                TcpClient client = null;
                try
                {
                    client = listener.AcceptTcpClient();
                }
                catch
                {
                    if (!Running) break;
                    continue;
                }
                if (!requestSlots.WaitOne(0))
                {
                    client.Close();
                    continue;
                }
                TcpClient accepted = client;
                if (!ThreadPool.QueueUserWorkItem(delegate(object ignored)
                {
                    try { Handle(accepted); }
                    finally { requestSlots.Release(); }
                }))
                {
                    accepted.Close();
                    requestSlots.Release();
                }
            }
        }

        static string Esc(string s)
        {
            if (s == null) return "";
            StringBuilder sb = new StringBuilder(s.Length + 8);
            foreach (char ch in s)
            {
                switch (ch)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (ch < 32) sb.Append("\\u").Append(((int)ch).ToString("x4"));
                        else sb.Append(ch);
                        break;
                }
            }
            return sb.ToString();
        }

        string StateJson()
        {
            DeckConfig c = Config;
            StringBuilder sb = new StringBuilder();
            sb.Append("{\"v\":\"").Append(Stamp).Append("\",\"title\":\"").Append(Esc(c.Title));
            sb.Append("\",\"bg\":\"").Append(Esc(c.Background));
            sb.Append("\",\"bgpos\":\"").Append(Esc(c.BackgroundPos));
            sb.Append("\",\"clock\":\"").Append(Esc(c.ClockStyle));
            sb.Append("\",\"clockfmt\":\"").Append(Esc(c.ClockFormat));
            sb.Append("\",\"clockanim\":\"").Append(Esc(c.ClockAnimation));
            sb.Append("\",\"clocksize\":\"").Append(Esc(c.ClockSize));
            sb.Append("\",\"clockseconds\":\"").Append(Esc(c.ClockSeconds));
            sb.Append("\",\"clockdate\":\"").Append(Esc(c.ClockDate));
            sb.Append("\",\"cols\":").Append(c.Cols);
            sb.Append(",\"rows\":").Append(c.Rows);
            sb.Append(",\"pages\":").Append(c.Pages);
            string streamId; string videoMode = VideoRelay.State(out streamId);
            sb.Append(",\"videoMode\":\"").Append(videoMode).Append("\",\"videoId\":\"").Append(streamId).Append("\"");
            sb.Append(",\"videoOnly\":").Append(c.VideoOnly ? "true" : "false");
            sb.Append(",\"monitorLayout\":").Append(MonitorLayout.Json());
            sb.Append(",\"monitorPoster\":\"").Append(Esc(MonitorLayout.Poster(c.Background))).Append("\"");
            sb.Append(",\"buttons\":[");
            for (int i = 0; i < c.Buttons.Count; i++)
            {
                DeckButton b = c.Buttons[i];
                if (i > 0) sb.Append(',');
                sb.Append("{\"id\":\"").Append(i);
                sb.Append("\",\"label\":\"").Append(Esc(b.Label));
                sb.Append("\",\"icon\":\"").Append(Esc(b.Icon));
                sb.Append("\",\"color\":\"").Append(Esc(b.Color));
                sb.Append("\"}");
            }
            sb.Append("]}");
            return sb.ToString();
        }

        static int FindHeaderEnd(byte[] data, int len)
        {
            for (int i = 0; i + 3 < len; i++)
            {
                if (data[i] == 13 && data[i + 1] == 10 && data[i + 2] == 13 && data[i + 3] == 10)
                    return i;
            }
            return -1;
        }

        static string JsonId(string body){return JsonString(body,"id");}

        bool IsAuthorizedAction(Dictionary<string, string> headers, string host, IPAddress localAddress)
        {
            string token = headers.ContainsKey("Cookie") ? CookieValue(headers["Cookie"]) : null;
            return headers.ContainsKey("Origin") &&
                IsSameOrigin(headers["Origin"], host, localAddress) &&
                IsValidSession(token);
        }

        void Handle(object state)
        {
            TcpClient client = state as TcpClient;
            if (client == null) return;
            try
            {
                using (client)
                {
                    client.ReceiveTimeout = 8000;
                    client.SendTimeout = 8000;
                    NetworkStream ns = client.GetStream();
                    MemoryStream ms = new MemoryStream();
                    byte[] buf = new byte[4096];
                    int headerEnd = -1;
                    Stopwatch requestClock=Stopwatch.StartNew();
                    while (headerEnd < 0)
                    {
                        if(requestClock.ElapsedMilliseconds>10000)return;
                        int n = ns.Read(buf, 0, buf.Length);
                        if (n <= 0) return;
                        ms.Write(buf, 0, n);
                        if (ms.Length > 32768) { Send(ns, 413, "text/plain", Encoding.UTF8.GetBytes("header too large")); return; }
                        headerEnd = FindHeaderEnd(ms.GetBuffer(), (int)ms.Length);
                    }
                    byte[] data = ms.ToArray();
                    string head = Encoding.ASCII.GetString(data, 0, headerEnd);
                    string[] lines = head.Split(new string[] { "\r\n" }, StringSplitOptions.None);
                    if (lines.Length == 0) return;
                    string[] first = lines[0].Split(' ');
                    if (first.Length < 2) return;
                    string method = first[0].ToUpperInvariant();
                    string path = first[1];
                    int qi = path.IndexOf('?');
                    if (qi >= 0) path = path.Substring(0, qi);

                    int contentLength = 0;
                    Dictionary<string, string> headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    for (int i = 1; i < lines.Length; i++)
                    {
                        int c = lines[i].IndexOf(':');
                        if (c <= 0) continue;
                        string name = lines[i].Substring(0, c).Trim();
                        string value = lines[i].Substring(c + 1).Trim();
                        if (headers.ContainsKey(name) || name.Equals("Transfer-Encoding", StringComparison.OrdinalIgnoreCase))
                        {
                            Send(ns, 400, "text/plain", Encoding.UTF8.GetBytes("unsupported or duplicate header"));
                            return;
                        }
                        headers[name] = value;
                        if (name.Equals("Content-Length", StringComparison.OrdinalIgnoreCase))
                        {
                            if (!int.TryParse(value, out contentLength) || contentLength < 0 || contentLength > 8192)
                            {
                                Send(ns, 413, "text/plain; charset=utf-8", Encoding.UTF8.GetBytes("request too large"));
                                return;
                            }
                        }
                    }

                    int bodyStart = headerEnd + 4;
                    while ((int)ms.Length - bodyStart < contentLength)
                    {
                        if(requestClock.ElapsedMilliseconds>10000)return;
                        int n = ns.Read(buf, 0, buf.Length);
                        if (n <= 0) break;
                        ms.Write(buf, 0, n);
                        data = ms.ToArray();
                    }
                    if ((int)ms.Length - bodyStart < contentLength) return;
                    if (!Running) return;
                    string body = "";
                    if (contentLength > 0)
                    {
                        int avail = Math.Min(contentLength, Math.Max(0, data.Length - bodyStart));
                        body = Encoding.UTF8.GetString(data, bodyStart, avail);
                    }

                    IPAddress localAddress = ((IPEndPoint)client.Client.LocalEndPoint).Address;
                    string host = headers.ContainsKey("Host") ? headers["Host"] : null;
                    if (!IsAllowedHost(host, localAddress))
                    {
                        Send(ns, 403, "text/plain; charset=utf-8", Encoding.UTF8.GetBytes("invalid host"));
                    }
                    else if (method == "GET" && (path == "/" || path == "/index.html" || path == "/deck"))
                    {
                        Send(ns, 200, "text/html; charset=utf-8", html);
                    }
                    else if (method == "GET" && path == "/vendor/hls.js")
                    {
                        string lib = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "hls.light.min.js");
                        if (File.Exists(lib)) Send(ns, 200, "application/javascript; charset=utf-8", File.ReadAllBytes(lib));
                        else Send(ns, 404, "text/plain", Encoding.UTF8.GetBytes("HLS library not installed"));
                    }
                    else if (method == "GET" && path.StartsWith("/video/", StringComparison.Ordinal))
                    {
                        string file, mime;
                        if (VideoRelay.TryFile(path, out file, out mime))
                            SendFile(ns, file, mime, headers.ContainsKey("Range") ? headers["Range"] : null);
                        else Send(ns, 404, "text/plain", Encoding.UTF8.GetBytes("Video is not ready"));
                    }
                    else if (method == "GET" && path == "/api/trackpad/status")
                    {
                        string token=headers.ContainsKey("Cookie")?CookieValue(headers["Cookie"]):null;
                        if(!IsValidSession(token))Send(ns,403,"application/json",Encoding.UTF8.GetBytes("{\"ok\":false}"));
                        else Send(ns,200,"application/json",Encoding.UTF8.GetBytes("{\"enabled\":"+(PrecisionPad.Enabled?"true":"false")+",\"busy\":"+(PrecisionPad.Busy?"true":"false")+"}"));
                    }
                    else if (method == "GET" && path == "/api/trackpad/socket")
                    {
                        if(!IsAuthorizedAction(headers,host,localAddress)||!PrecisionPad.Enabled)Send(ns,403,"text/plain",Encoding.UTF8.GetBytes("Pair and enable trackpad on the PC"));
                        else if(contentLength!=0||data.Length!=bodyStart)Send(ns,400,"text/plain",Encoding.UTF8.GetBytes("Invalid upgrade"));
                        else ServeTrackpad(client,ns,headers);
                    }
                    else if (method == "GET" && path == "/api/screen/status")
                    {
                        string token = headers.ContainsKey("Cookie") ? CookieValue(headers["Cookie"]) : null;
                        if (!IsValidSession(token)) Send(ns,403,"application/json",Encoding.UTF8.GetBytes("{\"ok\":false}"));
                        else Send(ns,200,"application/json",Encoding.UTF8.GetBytes("{\"active\":"+(ScreenShare.Active?"true":"false")+",\"control\":"+(ScreenShare.ControlEnabled?"true":"false")+",\"height\":"+ScreenShare.Height+",\"generation\":"+ScreenShare.Generation+"}"));
                    }
                    else if (method == "GET" && path == "/api/screen/video")
                    {
                        string token = headers.ContainsKey("Cookie") ? CookieValue(headers["Cookie"]) : null;
                        if(!IsValidSession(token))Send(ns,403,"text/plain",Encoding.UTF8.GetBytes("Pair this browser"));
                        else if(!ScreenShare.Active || !ScreenShare.TryStream())Send(ns,404,"text/plain",Encoding.UTF8.GetBytes("Sharing is off or busy"));
                        else try{client.NoDelay=true;client.SendTimeout=2500;SendScreenVideo(ns,token);}finally{ScreenShare.EndStream();}
                    }
                    else if (method == "GET" && path == "/api/screen/stream")
                    {
                        string token = headers.ContainsKey("Cookie") ? CookieValue(headers["Cookie"]) : null;
                        if(!IsValidSession(token))Send(ns,403,"text/plain",Encoding.UTF8.GetBytes("Pair this browser"));
                        else if(!ScreenShare.Active || !ScreenShare.TryStream())Send(ns,404,"text/plain",Encoding.UTF8.GetBytes("Sharing is off or busy"));
                        else try{client.NoDelay=true;SendScreenStream(ns,token);}finally{ScreenShare.EndStream();}
                    }
                    else if (method == "GET" && path == "/api/screen/frame")
                    {
                        string token = headers.ContainsKey("Cookie") ? CookieValue(headers["Cookie"]) : null;
                        if (!IsValidSession(token)) Send(ns,403,"text/plain",Encoding.UTF8.GetBytes("Pair this browser"));
                        else { byte[] frame=ScreenShare.Frame(); if(frame==null)Send(ns,404,"text/plain",Encoding.UTF8.GetBytes("Sharing is off"));else Send(ns,200,"image/jpeg",frame); }
                    }
                    else if (method == "POST" && path == "/api/screen/input")
                    {
                        if(!IsAuthorizedAction(headers,host,localAddress)||!ScreenShare.ControlEnabled)Send(ns,403,"application/json",Encoding.UTF8.GetBytes("{\"ok\":false}"));
                        else if(!headers.ContainsKey("Content-Type")||!headers["Content-Type"].StartsWith("application/json",StringComparison.OrdinalIgnoreCase)||!ScreenShare.Input(body,headers.ContainsKey("Cookie")?CookieValue(headers["Cookie"]):""))Send(ns,400,"application/json",Encoding.UTF8.GetBytes("{\"ok\":false}"));
                        else Send(ns,200,"application/json",Encoding.UTF8.GetBytes("{\"ok\":true}"));
                    }
                    else if (method == "GET" && path == "/api/monitor")
                    {
                        string token = headers.ContainsKey("Cookie") ? CookieValue(headers["Cookie"]) : null;
                        if (!IsValidSession(token)) Send(ns, 403, "application/json", Encoding.UTF8.GetBytes("{\"ok\":false,\"msg\":\"Pair this browser\"}"));
                        else Send(ns, 200, "application/json", Encoding.UTF8.GetBytes(PcMonitor.Snapshot().Json()));
                    }
                    else if (method == "GET" && path == "/api/state")
                    {
                        Send(ns, 200, "application/json; charset=utf-8", Encoding.UTF8.GetBytes(StateJson()));
                    }
                    else if (method == "POST" && path == "/api/pair")
                    {
                        if (!headers.ContainsKey("Origin") ||
                            !IsSameOrigin(headers["Origin"], host, localAddress))
                        {
                            Send(ns, 403, "application/json; charset=utf-8",
                                Encoding.UTF8.GetBytes("{\"ok\":false,\"msg\":\"Pairing requires the same origin\"}"));
                        }
                        else if (!headers.ContainsKey("Content-Type") ||
                            !headers["Content-Type"].StartsWith("application/json", StringComparison.OrdinalIgnoreCase))
                        {
                            Send(ns, 400, "application/json; charset=utf-8",
                                Encoding.UTF8.GetBytes("{\"ok\":false,\"msg\":\"Expected JSON\"}"));
                        }
                        else
                        {
                            string remoteAddress = ((IPEndPoint)client.Client.RemoteEndPoint).Address.ToString();
                            string code = JsonString(body, "code");
                            bool validCode = code != null && code.Length == 4 && FixedTimeEquals(code, PairingCode);
                            if (!AllowPairingAttempt(remoteAddress, !validCode) || !validCode)
                            {
                                Send(ns, 403, "application/json; charset=utf-8",
                                    Encoding.UTF8.GetBytes("{\"ok\":false,\"msg\":\"Invalid or unavailable pairing code\"}"));
                            }
                            else
                            {
                                string token = CreateSessionToken();
                                string cookie = AuthCookie + "=" + token +
                                    "; Path=/; Max-Age=" + SessionLifetimeSeconds +
                                    "; HttpOnly; SameSite=Strict";
                                Send(ns, 200, "application/json; charset=utf-8",
                                    Encoding.UTF8.GetBytes("{\"ok\":true}"), cookie);
                            }
                        }
                    }
                    else if (method == "POST" && path == "/api/press")
                    {
                        if (!IsAuthorizedAction(headers, host, localAddress))
                        {
                            Send(ns, 403, "application/json; charset=utf-8",
                                Encoding.UTF8.GetBytes("{\"ok\":false,\"msg\":\"Pair this browser with the desktop app\"}"));
                        }
                        else if (!headers.ContainsKey("Content-Type") ||
                            !headers["Content-Type"].StartsWith("application/json", StringComparison.OrdinalIgnoreCase))
                        {
                            Send(ns, 400, "application/json; charset=utf-8",
                                Encoding.UTF8.GetBytes("{\"ok\":false,\"msg\":\"Expected JSON\"}"));
                        }
                        else
                        {
                            string id = JsonId(body);
                            int idx;
                            bool ok = false;
                            string msg = "Unknown button";
                            if (id != null && int.TryParse(id, out idx) && idx >= 0 && idx < Config.Buttons.Count)
                            {
                                DeckButton button = Config.Buttons[idx];
                                if (actionRunner != null)
                                    msg = actionRunner(button);
                                else if(String.Equals(button.Action,"cmd",StringComparison.OrdinalIgnoreCase)||String.Equals(button.Action,"powershell",StringComparison.OrdinalIgnoreCase))
                                    msg="Error: shell actions are local-only in this release";
                                else if (button.Action == "media" &&
                                    (button.Target == "play" || button.Target == "next" || button.Target == "prev"))
                                    msg = Now.Control(button.Target == "play" ? "toggle" : button.Target)
                                        ? "Media control sent" : "No active media session";
                                else
                                    msg = Runner.Run(button);
                                ok = !msg.StartsWith("Error") && !msg.StartsWith("Unknown action") && !msg.StartsWith("No ");
                            }
                            string json = "{\"ok\":" + (ok ? "true" : "false") + ",\"msg\":\"" + Esc(msg) + "\"}";
                            Send(ns, 200, "application/json; charset=utf-8", Encoding.UTF8.GetBytes(json));
                        }
                    }
                    else if (method == "GET" && path == "/api/now")
                    {
                        string token = headers.ContainsKey("Cookie") ? CookieValue(headers["Cookie"]) : null;
                        if (!IsValidSession(token))
                            Send(ns, 403, "application/json; charset=utf-8", Encoding.UTF8.GetBytes("{\"on\":0}"));
                        else
                            Send(ns, 200, "application/json; charset=utf-8", Encoding.UTF8.GetBytes(Now.Json()));
                    }
                    else if (method == "GET" && path == "/api/cover")
                    {
                        string token = headers.ContainsKey("Cookie") ? CookieValue(headers["Cookie"]) : null;
                        if (!IsValidSession(token))
                        {
                            Send(ns, 403, "text/plain; charset=utf-8", Encoding.UTF8.GetBytes("Pair this browser"));
                        }
                        else
                        {
                            byte[] cover = Now.CoverBytes;
                            if (cover == null || cover.Length == 0)
                                Send(ns, 404, "text/plain; charset=utf-8", Encoding.UTF8.GetBytes("no cover"));
                            else
                                Send(ns, 200, Now.CoverMime, cover);
                        }
                    }
                    else if (method == "POST" && path == "/api/media")
                    {
                        if (!IsAuthorizedAction(headers, host, localAddress))
                        {
                            Send(ns, 403, "application/json; charset=utf-8",
                                Encoding.UTF8.GetBytes("{\"ok\":false,\"msg\":\"Pair this browser with the desktop app\"}"));
                        }
                        else if (!headers.ContainsKey("Content-Type") ||
                            !headers["Content-Type"].StartsWith("application/json", StringComparison.OrdinalIgnoreCase))
                        {
                            Send(ns, 400, "application/json; charset=utf-8",
                                Encoding.UTF8.GetBytes("{\"ok\":false,\"msg\":\"Expected JSON\"}"));
                        }
                        else
                        {
                            string command = JsonString(body, "cmd");
                            if (command != "toggle" && command != "next" && command != "prev")
                            {
                                Send(ns, 400, "application/json; charset=utf-8",
                                    Encoding.UTF8.GetBytes("{\"ok\":false,\"msg\":\"Unknown media command\"}"));
                            }
                            else
                            {
                                bool ok = Now.Control(command);
                                Send(ns, 200, "application/json; charset=utf-8",
                                    Encoding.UTF8.GetBytes("{\"ok\":" + (ok ? "true" : "false") + "}"));
                            }
                        }
                    }
                    else if (method == "GET" && path == "/api/ping")
                    {
                        Send(ns, 200, "text/plain; charset=utf-8", Encoding.UTF8.GetBytes("ok"));
                    }
                    else if (method == "GET" && path.StartsWith("/bg/"))
                    {
                        string name = Uri.UnescapeDataString(path.Substring(4));
                        if (!IsSafeMediaName(name))
                        {
                            Send(ns, 404, "text/plain; charset=utf-8", Encoding.UTF8.GetBytes("not found"));
                        }
                        else
                        {
                            string file = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "backgrounds", name);
                            if (SafeMediaFile(file))
                                SendFile(ns, file, MimeFor(name), headers.ContainsKey("Range") ? headers["Range"] : null);
                            else Send(ns, 404, "text/plain; charset=utf-8", Encoding.UTF8.GetBytes("not found"));
                        }
                    }
                    else if (method == "GET" && path.StartsWith("/icons/"))
                    {
                        string name = Uri.UnescapeDataString(path.Substring(7));
                        if (!IsSafeMediaName(name))
                        {
                            Send(ns, 404, "text/plain; charset=utf-8", Encoding.UTF8.GetBytes("not found"));
                        }
                        else
                        {
                            string file = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "icons", name);
                            if (SafeMediaFile(file)&&new FileInfo(file).Length<=8*1024*1024) Send(ns, 200, MimeFor(name), File.ReadAllBytes(file));
                            else Send(ns, 404, "text/plain; charset=utf-8", Encoding.UTF8.GetBytes("not found"));
                        }
                    }
                    else
                    {
                        Send(ns, 404, "text/plain; charset=utf-8", Encoding.UTF8.GetBytes("not found"));
                    }
                }
            }
            catch (Exception ex)
            {
                LastError = "Request failed: " + ex.GetType().Name;
            }
        }

        static bool SafeMediaFile(string file){try{return File.Exists(file)&&(File.GetAttributes(file)&FileAttributes.ReparsePoint)==0&&(File.GetAttributes(Path.GetDirectoryName(file))&FileAttributes.ReparsePoint)==0;}catch{return false;}}

        static bool IsSafeMediaName(string name)
        {
            if (string.IsNullOrEmpty(name) || name.Length > 255 ||
                name.IndexOf("..", StringComparison.Ordinal) >= 0 ||
                name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                name.IndexOf(':') >= 0 || name.IndexOf('/') >= 0 || name.IndexOf('\\') >= 0 ||
                name.EndsWith(".", StringComparison.Ordinal) || name.EndsWith(" ", StringComparison.Ordinal) ||
                Path.IsPathRooted(name)) return false;
            return MimeFor(name) != "application/octet-stream";
        }

        static string MimeFor(string fileName)
        {
            string e = Path.GetExtension(fileName).ToLowerInvariant();
            switch (e)
            {
                case ".png": return "image/png";
                case ".jpg":
                case ".jpeg": return "image/jpeg";
                case ".gif": return "image/gif";
                case ".webp": return "image/webp";
                case ".bmp": return "image/bmp";
                case ".svg": return "image/svg+xml";
                case ".ico": return "image/x-icon";
                case ".mp4":
                case ".m4v":
                case ".mov": return "video/mp4";
                case ".webm": return "video/webm";
            }
            return "application/octet-stream";
        }

        static void SendFile(NetworkStream ns, string file, string mime, string rangeHeader)
        {
            using (FileStream stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete,
                65536, FileOptions.SequentialScan))
            {
                long length = stream.Length;
                long start = 0;
                long end = length - 1;
                bool partial = false;

                if (!string.IsNullOrEmpty(rangeHeader))
                {
                    if (length == 0 || !rangeHeader.StartsWith("bytes=", StringComparison.OrdinalIgnoreCase))
                    {
                        Send416(ns, length);
                        return;
                    }

                    string spec = rangeHeader.Substring(6).Trim();
                    int dash = spec.IndexOf('-');
                    if (dash < 0 || spec.IndexOf(',', dash) >= 0)
                    {
                        Send416(ns, length);
                        return;
                    }

                    string first = spec.Substring(0, dash).Trim();
                    string last = spec.Substring(dash + 1).Trim();
                    if (first.Length == 0)
                    {
                        long suffix;
                        if (!long.TryParse(last, NumberStyles.None, CultureInfo.InvariantCulture, out suffix) ||
                            suffix <= 0)
                        {
                            Send416(ns, length);
                            return;
                        }
                        start = Math.Max(0, length - suffix);
                    }
                    else
                    {
                        if (!long.TryParse(first, NumberStyles.None, CultureInfo.InvariantCulture, out start) ||
                            start >= length)
                        {
                            Send416(ns, length);
                            return;
                        }
                        if (last.Length > 0 &&
                            (!long.TryParse(last, NumberStyles.None, CultureInfo.InvariantCulture, out end) ||
                             end < start))
                        {
                            Send416(ns, length);
                            return;
                        }
                    }
                    if (end >= length) end = length - 1;
                    partial = true;
                }

                long count = end - start + 1;
                StringBuilder response = new StringBuilder();
                response.Append("HTTP/1.1 ").Append(partial ? "206 Partial Content" : "200 OK").Append("\r\n");
                response.Append("Content-Type: ").Append(mime).Append("\r\n");
                response.Append("Content-Length: ").Append(count.ToString(CultureInfo.InvariantCulture)).Append("\r\n");
                response.Append("Accept-Ranges: bytes\r\n");
                if (partial)
                {
                    response.Append("Content-Range: bytes ")
                        .Append(start.ToString(CultureInfo.InvariantCulture)).Append('-')
                        .Append(end.ToString(CultureInfo.InvariantCulture)).Append('/')
                        .Append(length.ToString(CultureInfo.InvariantCulture)).Append("\r\n");
                }
                response.Append("Cache-Control: no-store\r\n");
                response.Append("X-Content-Type-Options: nosniff\r\n");
                response.Append("Referrer-Policy: no-referrer\r\n");
                response.Append("Connection: close\r\n\r\n");
                byte[] header = Encoding.ASCII.GetBytes(response.ToString());
                ns.Write(header, 0, header.Length);

                stream.Seek(start, SeekOrigin.Begin);
                byte[] buffer = new byte[65536];
                long remaining = count;
                while (remaining > 0)
                {
                    int read = stream.Read(buffer, 0, (int)Math.Min(buffer.Length, remaining));
                    if (read <= 0) break;
                    ns.Write(buffer, 0, read);
                    remaining -= read;
                }
                ns.Flush();
            }
        }

        static void Send416(NetworkStream ns, long length)
        {
            byte[] body = Encoding.UTF8.GetBytes("range not satisfiable");
            StringBuilder response = new StringBuilder();
            response.Append("HTTP/1.1 416 Requested Range Not Satisfiable\r\n");
            response.Append("Content-Type: text/plain; charset=utf-8\r\n");
            response.Append("Content-Length: ").Append(body.Length).Append("\r\n");
            response.Append("Content-Range: bytes */").Append(length.ToString(CultureInfo.InvariantCulture)).Append("\r\n");
            response.Append("Accept-Ranges: bytes\r\n");
            response.Append("Cache-Control: no-store\r\n");
            response.Append("X-Content-Type-Options: nosniff\r\n");
            response.Append("Referrer-Policy: no-referrer\r\n");
            response.Append("Connection: close\r\n\r\n");
            byte[] header = Encoding.ASCII.GetBytes(response.ToString());
            ns.Write(header, 0, header.Length);
            ns.Write(body, 0, body.Length);
            ns.Flush();
        }

        static bool HeaderToken(Dictionary<string,string> h,string name,string token)
        {
            if(!h.ContainsKey(name))return false;
            foreach(string p in h[name].Split(','))if(p.Trim().Equals(token,StringComparison.OrdinalIgnoreCase))return true;
            return false;
        }
        static byte[] ReadExact(Stream s,int n)
        {
            byte[] b=new byte[n];int offset=0;
            while(offset<n){int k=s.Read(b,offset,n-offset);if(k<=0)throw new EndOfStreamException();offset+=k;}
            return b;
        }
        static void PadFrame(Stream s,int op,byte[] data)
        {
            if(data.Length>125)throw new InvalidDataException();
            byte[] frame=new byte[2+data.Length];frame[0]=(byte)(0x80|op);frame[1]=(byte)data.Length;
            Buffer.BlockCopy(data,0,frame,2,data.Length);s.Write(frame,0,frame.Length);
        }
        void ServeTrackpad(TcpClient client,NetworkStream ns,Dictionary<string,string> headers)
        {
            string key=headers.ContainsKey("Sec-WebSocket-Key")?headers["Sec-WebSocket-Key"]:null;
            bool valid=false;try{valid=key!=null&&Convert.FromBase64String(key).Length==16;}catch{}
            if(!valid||!HeaderToken(headers,"Connection","upgrade")||!HeaderToken(headers,"Upgrade","websocket")||!headers.ContainsKey("Sec-WebSocket-Version")||headers["Sec-WebSocket-Version"]!="13"){
                Send(ns,400,"text/plain",Encoding.UTF8.GetBytes("Invalid WebSocket handshake"));return;
            }
            string id=Guid.NewGuid().ToString("N");long version;
            if(!PrecisionPad.Open(id,out version)){Send(ns,403,"text/plain",Encoding.UTF8.GetBytes("Trackpad busy or disabled"));return;}
            string token=CookieValue(headers["Cookie"]);
            try{
                client.NoDelay=true;client.ReceiveTimeout=3500;client.SendTimeout=2000;
                string accept;
                using(SHA1 sha=SHA1.Create())accept=Convert.ToBase64String(sha.ComputeHash(Encoding.ASCII.GetBytes(key+"258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
                byte[] upgrade=Encoding.ASCII.GetBytes("HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: "+accept+"\r\n\r\n");
                ns.Write(upgrade,0,upgrade.Length);
                Stopwatch window=Stopwatch.StartNew();int count=0;
                UTF8Encoding strict=new UTF8Encoding(false,true);
                while(Running&&PrecisionPad.Valid(id,version)&&IsValidSession(token)){
                    byte[] header=ReadExact(ns,2);
                    int op=header[0]&15,len=header[1]&127;
                    if((header[0]&0xf0)!=0x80||(header[1]&128)==0||len>125||(op!=1&&op!=8&&op!=9&&op!=10))break;
                    byte[] mask=ReadExact(ns,4),payload=ReadExact(ns,len);
                    for(int i=0;i<len;i++)payload[i]^=mask[i&3];
                    if(!Running||!PrecisionPad.Valid(id,version)||!IsValidSession(token))break;
                    if(op==8){PadFrame(ns,8,new byte[0]);return;}
                    if(window.ElapsedMilliseconds>=1000){window.Restart();count=0;}
                    if(++count>240)break;
                    if(op==9){PadFrame(ns,10,payload);continue;}if(op==10)continue;
                    string msg=strict.GetString(payload);
                    if(msg.StartsWith("p,",StringComparison.Ordinal)&&msg.Length<=32){PadFrame(ns,1,payload);continue;}
                    if(!PrecisionPad.Command(id,version,msg))break;
                }
                try{PadFrame(ns,8,new byte[0]);}catch{}
            }catch{}finally{PrecisionPad.Close(id,version);}
        }
        void SendScreenVideo(NetworkStream ns,string token)
        {
            long generation=ScreenShare.Generation;
            bool sent=false;
            foreach(bool hardware in new bool[]{true,false})
            {
                Process encoder=ScreenShare.StartEncoder(hardware);
                if(encoder==null)continue;
                try{
                    byte[] buffer=new byte[65536];Stream input=encoder.StandardOutput.BaseStream;
                    while(Running&&ScreenShare.Active&&generation==ScreenShare.Generation&&IsValidSession(token))
                    {
                        IAsyncResult read=input.BeginRead(buffer,0,buffer.Length,null,null);
                        Stopwatch timeout=Stopwatch.StartNew();
                        using(WaitHandle wait=read.AsyncWaitHandle){
                            while(!wait.WaitOne(200)){
                                if(!Running||!ScreenShare.Active||generation!=ScreenShare.Generation||!IsValidSession(token)||timeout.ElapsedMilliseconds>5000)return;
                            }
                            int count=input.EndRead(read);if(count<=0)break;
                            if(!sent){
                                // FFmpeg writes an initialization segment before some encoders report errors.
                                // Once the HTTP stream starts, reconnect/fallback is handled by the browser.
                                byte[] header=Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: video/mp4\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff\r\nX-Frame-Options: DENY\r\nConnection: close\r\n\r\n");
                                ns.Write(header,0,header.Length);sent=true;
                            }
                            if(!ScreenShare.Active||generation!=ScreenShare.Generation)break;
                            ns.Write(buffer,0,count);ns.Flush();
                        }
                    }
                }catch{if(sent)return;}
                finally{try{if(!encoder.HasExited){encoder.Kill();encoder.WaitForExit(1000);}}catch{}encoder.Dispose();}
                if(sent||!ScreenShare.Active||generation!=ScreenShare.Generation)return;
            }
            if(!sent)Send(ns,503,"text/plain",Encoding.UTF8.GetBytes("Video encoder unavailable"));
        }
        void SendScreenStream(NetworkStream ns,string token)
        {
            byte[] header=Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: multipart/x-mixed-replace; boundary=stroframe\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff\r\nX-Frame-Options: DENY\r\nConnection: close\r\n\r\n");
            ns.Write(header,0,header.Length);
            long last=-1,generation=ScreenShare.Generation;
            Stopwatch clock=Stopwatch.StartNew();double next=0;
            while(Running&&ScreenShare.Active&&generation==ScreenShare.Generation&&IsValidSession(token))
            {
                byte[] frame=ScreenShare.Frame();long seq=ScreenShare.Sequence;
                if(frame==null||!ScreenShare.Active)break;
                if(seq==last){Thread.Sleep(1);continue;}
                {
                    byte[] part=Encoding.ASCII.GetBytes("--stroframe\r\nContent-Type: image/jpeg\r\nContent-Length: "+frame.Length.ToString(CultureInfo.InvariantCulture)+"\r\n\r\n");
                    ns.Write(part,0,part.Length);ns.Write(frame,0,frame.Length);ns.WriteByte(13);ns.WriteByte(10);ns.Flush();last=seq;
                }
                next+=1000.0/30;
                double delay=next-clock.Elapsed.TotalMilliseconds;
                if(delay>1)Thread.Sleep((int)delay);else if(delay< -33)next=clock.Elapsed.TotalMilliseconds;
            }
        }
        static void Send(NetworkStream ns, int code, string contentType, byte[] body)
        {
            Send(ns, code, contentType, body, null);
        }

        static void Send(NetworkStream ns, int code, string contentType, byte[] body, string setCookie)
        {
            string status;
            if (code == 200) status = "OK";
            else if (code == 400) status = "Bad Request";
            else if (code == 401) status = "Unauthorized";
            else if (code == 403) status = "Forbidden";
            else if (code == 404) status = "Not Found";
            else if (code == 413) status = "Payload Too Large";
            else status = "Error";
            StringBuilder h = new StringBuilder();
            h.Append("HTTP/1.1 ").Append(code).Append(' ').Append(status).Append("\r\n");
            h.Append("Content-Type: ").Append(contentType).Append("\r\n");
            h.Append("Content-Length: ").Append(body.Length).Append("\r\n");
            h.Append("Cache-Control: no-store\r\n");
            h.Append("X-Content-Type-Options: nosniff\r\n");
            h.Append("Referrer-Policy: no-referrer\r\n");
            h.Append("X-Frame-Options: DENY\r\n");
            if (contentType == "image/svg+xml")
                h.Append("Content-Security-Policy: sandbox; default-src 'none'; style-src 'unsafe-inline'\r\n");
            if (!string.IsNullOrEmpty(setCookie)) h.Append("Set-Cookie: ").Append(setCookie).Append("\r\n");
            h.Append("Connection: close\r\n\r\n");
            byte[] head = Encoding.ASCII.GetBytes(h.ToString());
            ns.Write(head, 0, head.Length);
            ns.Write(body, 0, body.Length);
            ns.Flush();
        }
    }
}
