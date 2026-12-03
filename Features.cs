using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Collections.Generic;

namespace StroDeck
{
    internal static class SafeCatalog
    {
        public static DeckButton[] Entries()
        {
            return new DeckButton[] {
                new DeckButton {Label="Windows Settings",Icon="\u2699",Color="#83E4D4",Action="app",Target="ms-settings:"},
                new DeckButton {Label="Task Manager",Icon="\u25A3",Color="#60A5FA",Action="app",Target="taskmgr.exe"},
                new DeckButton {Label="File Explorer",Icon="\U0001F4C1",Color="#FBBF24",Action="app",Target="explorer.exe"},
                new DeckButton {Label="Spotify",Icon="\u266B",Color="#1ED760",Action="app",Target="spotify:"},
                new DeckButton {Label="Media Play / Pause",Icon="\u23EF",Color="#C084FC",Action="media",Target="play"},
                new DeckButton {Label="Screenshot",Icon="\u25A3",Color="#83E4D4",Action="key",Target="win+shift+s"},
                new DeckButton {Label="Volume mute",Icon="\u266A",Color="#F472B6",Action="media",Target="mute"}
            };
        }
    }
    internal sealed class MonitorSample
    {
        public double? cpu, memory, disk, gpu, receive, transmit;
        public string Display()
        {
            return "CPU             "+Fmt(cpu,"%")+"\n\nGPU             "+Fmt(gpu,"%")+"\n\nMemory       "+Fmt(memory,"%")+"\n\nSystem drive   "+Fmt(disk,"%")+"\n\nNetwork      "+Fmt(receive," KB/s down")+"   "+Fmt(transmit," KB/s up");
        }
        static string Fmt(double? n,string unit) {return n.HasValue?n.Value.ToString("0.0",CultureInfo.InvariantCulture)+unit:"N/A";}
        public string Json() {return new JavaScriptSerializer().Serialize(new {cpu=cpu,gpu=gpu,memory=memory,disk=disk,receive=receive,transmit=transmit});}
    }
    internal static class PcMonitor
    {
        static readonly object Sync=new object();
        static MonitorSample cached=new MonitorSample();
        static DateTime sampled=DateTime.MinValue;
        static int sampling;
        static ulong lastIdle,lastKernel,lastUser;
        static long lastRx,lastTx;
        static bool haveCpu,haveNet;
        static DateTime netAt;
        [StructLayout(LayoutKind.Sequential)]
        struct Memory {public uint length,load;public ulong total,avail,pagetotal,pageavail,virtualtotal,virtualavail,extended;}
        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref Memory status);
        [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out ulong idle,out ulong kernel,out ulong user);
        static PerformanceCounter[] gpuCounters;
        static DateTime gpuRefresh=DateTime.MinValue;
        public static MonitorSample Snapshot()
        {
            lock(Sync)
            {
                if((DateTime.UtcNow-sampled).TotalSeconds>=1 && Interlocked.CompareExchange(ref sampling,1,0)==0)
                    ThreadPool.QueueUserWorkItem(delegate {try {MonitorSample s=Read();lock(Sync){cached=s;sampled=DateTime.UtcNow;}}catch{}finally{Interlocked.Exchange(ref sampling,0);}});
                return cached;
            }
        }
        static MonitorSample Read()
        {
            MonitorSample s=new MonitorSample();
            try{ulong i,k,u;if(GetSystemTimes(out i,out k,out u)){if(haveCpu&&k>=lastKernel&&u>=lastUser&&i>=lastIdle){double total=(double)(k-lastKernel)+(u-lastUser);if(total>0)s.cpu=Math.Max(0,Math.Min(100,100*(total-(i-lastIdle))/total));}lastIdle=i;lastKernel=k;lastUser=u;haveCpu=true;}}catch{}
            try{Memory m=new Memory();m.length=(uint)Marshal.SizeOf(typeof(Memory));if(GlobalMemoryStatusEx(ref m))s.memory=m.load;}catch{}
            try{DriveInfo d=new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory));if(d.IsReady&&d.TotalSize>0)s.disk=100.0*(d.TotalSize-d.AvailableFreeSpace)/d.TotalSize;}catch{}
            try{
                long rx=0,tx=0;foreach(NetworkInterface n in NetworkInterface.GetAllNetworkInterfaces()){if(n.OperationalStatus!=OperationalStatus.Up||n.NetworkInterfaceType==NetworkInterfaceType.Loopback||n.NetworkInterfaceType==NetworkInterfaceType.Tunnel)continue;IPv4InterfaceStatistics st=n.GetIPv4Statistics();rx+=st.BytesReceived;tx+=st.BytesSent;}
                DateTime now=DateTime.UtcNow;double elapsed=(now-netAt).TotalSeconds;
                if(haveNet&&elapsed>0&&rx>=lastRx&&tx>=lastTx){s.receive=(rx-lastRx)/1024.0/elapsed;s.transmit=(tx-lastTx)/1024.0/elapsed;}
                lastRx=rx;lastTx=tx;netAt=now;haveNet=true;
            }catch{}
            try{
                if(gpuCounters==null||(DateTime.UtcNow-gpuRefresh).TotalSeconds>60){
                    if(gpuCounters!=null)foreach(PerformanceCounter c in gpuCounters)c.Dispose();
                    List<PerformanceCounter> list=new List<PerformanceCounter>();
                    if(PerformanceCounterCategory.Exists("GPU Engine")){
                        foreach(string n in new PerformanceCounterCategory("GPU Engine").GetInstanceNames()){
                            if(!n.EndsWith("engtype_3D",StringComparison.OrdinalIgnoreCase)||list.Count>=64)continue;
                            try{PerformanceCounter c=new PerformanceCounter("GPU Engine","Utilization Percentage",n,true);c.NextValue();list.Add(c);}catch{}
                        }
                    }
                    gpuCounters=list.ToArray();gpuRefresh=DateTime.UtcNow;
                }else if(gpuCounters.Length>0){
                    double total=0;int count=0;foreach(PerformanceCounter c in gpuCounters){try{total+=Math.Max(0,c.NextValue());count++;}catch{}}
                    if(count>0)s.gpu=Math.Min(100,total);
                }
            }catch{}
            return s;
        }
    }
    internal sealed class ReleaseUpdate
    {
        const string Api="https://api.github.com/repos/yaiha997/Stro-Deck/releases/latest";
        const string Prefix="https://github.com/yaiha997/Stro-Deck/releases/download/";
        public string Tag, ZipUrl, HashUrl;
        public static string Installed {get{return Assembly.GetExecutingAssembly().GetName().Version.ToString(3);}}
        static WebClient Client()
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
            WebClient c=new WebClient();c.Headers[HttpRequestHeader.UserAgent]="Stro-Deck-Updater";return c;
        }
        public static ReleaseUpdate Check()
        {
            string json;using(WebClient c=Client())json=c.DownloadString(Api);
            Dictionary<string,object> r=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(json);
            string tag=Convert.ToString(r["tag_name"]);
            if(!Regex.IsMatch(tag,@"\Av[0-9]+\.[0-9]+\.[0-9]+\z"))return null;
            if(new Version(tag.Substring(1)).CompareTo(new Version(Installed))<=0)return null;
            ReleaseUpdate u=new ReleaseUpdate();u.Tag=tag;
            foreach(object item in (System.Collections.IEnumerable)r["assets"]){
                Dictionary<string,object> a=item as Dictionary<string,object>;if(a==null)continue;
                string name=Convert.ToString(a["name"]),url=Convert.ToString(a["browser_download_url"]);
                if(url!=Prefix+tag+"/"+name)continue;
                if(name=="Stro-Deck-"+tag+".zip")u.ZipUrl=url;
                if(name=="SHA256SUMS.txt")u.HashUrl=url;
            }
            if(u.ZipUrl==null||u.HashUrl==null)throw new InvalidDataException("Required release assets missing");
            return u;
        }
        public string Download()
        {
            string name="Stro-Deck-"+Tag+".zip", expected;
            using(WebClient c=Client()){
                string sums=c.DownloadString(HashUrl);
                Match m=Regex.Match(sums,@"(?im)^([0-9a-f]{64})[ \t]+\*?"+Regex.Escape(name)+@"[ \t]*\r?$");
                if(!m.Success)throw new InvalidDataException("Missing checksum");
                expected=m.Groups[1].Value;
            }
            string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads");Directory.CreateDirectory(dir);
            string tmp=Path.Combine(dir,Guid.NewGuid().ToString("N")+".partial");
            string dest=Path.Combine(dir,name);
            try{
                using(WebClient c=Client())c.DownloadFile(ZipUrl,tmp);
                string actual;using(FileStream stream=File.OpenRead(tmp))using(SHA256 sha=SHA256.Create())actual=BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","");
                if(!String.Equals(actual,expected,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Checksum mismatch");
                if(File.Exists(dest))dest=Path.Combine(dir,"Stro-Deck-"+Tag+"-"+DateTime.Now.Ticks+".zip");
                File.Move(tmp,dest);return dest;
            }finally{if(File.Exists(tmp))File.Delete(tmp);}
        }
    }
}
