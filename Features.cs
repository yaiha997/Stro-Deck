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
using System.Management;
using System.Text;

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
        public double? cpu, memory, disk, gpu, receive, transmit, cpuTemp, gpuTemp, vram, gpuPower;
        public string Display()
        {
            return "CPU             "+Fmt(cpu,"%")+"\n\nGPU             "+Fmt(gpu,"%")+"\n\nMemory       "+Fmt(memory,"%")+"\n\nSystem drive   "+Fmt(disk,"%")+"\n\nNetwork      "+Fmt(receive," KB/s down")+"   "+Fmt(transmit," KB/s up");
        }
        static string Fmt(double? n,string unit) {return n.HasValue?n.Value.ToString("0.0",CultureInfo.InvariantCulture)+unit:"N/A";}
        public string Json() {return new JavaScriptSerializer().Serialize(new {cpu=cpu,gpu=gpu,memory=memory,disk=disk,receive=receive,transmit=transmit,cpuTemp=cpuTemp,gpuTemp=gpuTemp,vram=vram,gpuPower=gpuPower});}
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
        static DateTime sensorRefresh=DateTime.MinValue;
        static double? cpuTemperature,gpuTemperature,videoMemory,graphicsPower;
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
            if((DateTime.UtcNow-sensorRefresh).TotalSeconds>=5)
            {
                sensorRefresh=DateTime.UtcNow;
                cpuTemperature=null;gpuTemperature=null;videoMemory=null;graphicsPower=null;
                ReadSensors();
            }
            s.cpuTemp=cpuTemperature;s.gpuTemp=gpuTemperature;s.vram=videoMemory;s.gpuPower=graphicsPower;
            return s;
        }
        static double? SensorNumber(object value,double low,double high)
        {
            double n;
            return double.TryParse(Convert.ToString(value,CultureInfo.InvariantCulture),NumberStyles.Float,CultureInfo.InvariantCulture,out n)&&n>=low&&n<=high?n:(double?)null;
        }
        static void ReadSensors()
        {
            // Only explicit CPU/GPU sensor readings, never ACPI ambient thermal zones.
            foreach(string provider in new string[]{"LibreHardwareMonitor","OpenHardwareMonitor"})
            {
                try
                {
                    ManagementScope scope=new ManagementScope(@"\\.\root\"+provider);
                    EnumerationOptions opt=new EnumerationOptions();opt.Timeout=TimeSpan.FromSeconds(2);opt.ReturnImmediately=true;
                    using(ManagementObjectSearcher q=new ManagementObjectSearcher(scope,new ObjectQuery("SELECT Identifier, Name, Value FROM Sensor WHERE SensorType='Temperature'"),opt))
                    using(ManagementObjectCollection results=q.Get())
                    {
                        foreach(ManagementObject row in results)using(row)
                        {
                            string id=Convert.ToString(row["Identifier"]).ToLowerInvariant();
                            string name=Convert.ToString(row["Name"]).ToLowerInvariant();
                            double? n=SensorNumber(row["Value"],-10,130);
                            if(!n.HasValue)continue;
                            if((id.StartsWith("/intelcpu/")||id.StartsWith("/amdcpu/")||id.StartsWith("/cpu/"))&&(name.Contains("package")||name.Contains("tctl")||name.Contains("tdie")||name.Contains("core")))
                                cpuTemperature=!cpuTemperature.HasValue?n:Math.Max(cpuTemperature.Value,n.Value);
                            if((id.StartsWith("/gpu-nvidia/")||id.StartsWith("/gpu-amd/")||id.StartsWith("/gpu-intel/"))&&(name.Contains("core")||name.Contains("temperature")))
                                gpuTemperature=!gpuTemperature.HasValue?n:Math.Max(gpuTemperature.Value,n.Value);
                        }
                    }
                }catch{}
                if(cpuTemperature.HasValue&&gpuTemperature.HasValue)break;
            }
            // Use NVIDIA's installed driver tool; do not search writable current directories.
            string[] candidates={Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"NVIDIA Corporation\NVSMI\nvidia-smi.exe"),Path.Combine(Environment.SystemDirectory,"nvidia-smi.exe")};
            foreach(string path in candidates)
            {
                if(!File.Exists(path))continue;
                try
                {
                    using(Process p=new Process())
                    {
                        p.StartInfo=new ProcessStartInfo(path,"--query-gpu=temperature.gpu,memory.used,power.draw --format=csv,noheader,nounits"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true};
                        StringBuilder output=new StringBuilder();
                        p.OutputDataReceived+=delegate(object sender,DataReceivedEventArgs e){if(e.Data!=null&&output.Length<8192)output.AppendLine(e.Data);};
                        if(!p.Start())continue;p.BeginOutputReadLine();
                        if(!p.WaitForExit(1800)){try{p.Kill();}catch{}continue;}
                        p.WaitForExit();
                        foreach(string line in output.ToString().Split('\n'))
                        {
                            string[] parts=line.Split(',');if(parts.Length!=3)continue;
                            double? temp=SensorNumber(parts[0],-10,130),mem=SensorNumber(parts[1],0,1000000),power=SensorNumber(parts[2],0,2500);
                            if(temp.HasValue)gpuTemperature=!gpuTemperature.HasValue?temp:Math.Max(gpuTemperature.Value,temp.Value);
                            if(mem.HasValue)videoMemory=(videoMemory??0)+mem.Value;
                            if(power.HasValue)graphicsPower=(graphicsPower??0)+power.Value;
                        }
                    }
                }catch{}
                break;
            }
        }
    }
    // Imported extensions are data only, not executable plugins.
    internal sealed class PluginManifest
    {
        public string id, name, version, icon, color, action, target;
        public override string ToString(){return name+"  |  "+version;}
        public DeckButton Tile(){return new DeckButton {Label=name,Icon=icon,Color=color,Action=action,Target=target};}
        public static PluginManifest Parse(string json)
        {
            if(string.IsNullOrEmpty(json)||json.Length>16384)throw new InvalidDataException("Manifest too large");
            PluginManifest p=new JavaScriptSerializer().Deserialize<PluginManifest>(json);
            if(p==null||!Regex.IsMatch(p.id??"",@"\A[a-z0-9][a-z0-9.-]{0,63}\z")||p.id.Contains("..")||p.id.EndsWith(".")||
               !Regex.IsMatch(p.version??"",@"\A[0-9]{1,4}\.[0-9]{1,4}\.[0-9]{1,4}\z")||
               String.IsNullOrWhiteSpace(p.name)||p.name.Length>50||p.name.IndexOfAny(new char[]{'\r','\n','\t'})>=0)
                throw new InvalidDataException("Invalid plugin identity");
            // Reject reserved DOS device basenames on Windows.
            if(Regex.IsMatch(p.id.Split('.')[0],@"\A(con|prn|aux|nul|com[1-9]|lpt[1-9])\z",RegexOptions.IgnoreCase))throw new InvalidDataException("Reserved plugin ID");
            if(String.IsNullOrEmpty(p.icon)||p.icon.Length>12||p.icon.StartsWith("img:",StringComparison.OrdinalIgnoreCase))p.icon="\u25C7";
            if(!Regex.IsMatch(p.color??"",@"\A#[0-9a-fA-F]{6}\z"))p.color="#83E4D4";
            if(p.action=="url"){
                Uri uri;
                if(!Uri.TryCreate(p.target,UriKind.Absolute,out uri)||uri.Scheme!="https"||!String.IsNullOrEmpty(uri.UserInfo)||p.target.Length>2048)throw new InvalidDataException("Only HTTPS websites are allowed");
            }else if(p.action=="media"){
                if(Array.IndexOf(new string[]{"play","next","prev","stop","mute","volup","voldown"},p.target)<0)throw new InvalidDataException("Unsupported media action");
            }else if(p.action=="app"){
                if(Array.IndexOf(new string[]{"explorer.exe","taskmgr.exe","notepad.exe","ms-settings:","spotify:"},p.target)<0)throw new InvalidDataException("Application is not allowlisted");
            }else throw new InvalidDataException("Executable commands and arbitrary key injection are not allowed in imported plugins");
            return p;
        }
        static string DirectoryPath {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Stro-Deck","plugins");}}
        public static PluginManifest[] Installed()
        {
            List<PluginManifest> result=new List<PluginManifest>();
            try{
                if(!Directory.Exists(DirectoryPath))return result.ToArray();
                foreach(string file in Directory.GetFiles(DirectoryPath,"*.json")){
                    if(result.Count>=100)break;
                    try{if(new FileInfo(file).Length<=16384){PluginManifest p=Parse(File.ReadAllText(file));if(Path.GetFileNameWithoutExtension(file)==p.id)result.Add(p);}}catch{}
                }
            }catch{}
            result.Sort(delegate(PluginManifest a,PluginManifest b){return String.Compare(a.name,b.name,StringComparison.OrdinalIgnoreCase);});
            return result.ToArray();
        }
        public static void Install(PluginManifest manifest)
        {
            string json=new JavaScriptSerializer().Serialize(manifest);
            PluginManifest p=Parse(json);
            Directory.CreateDirectory(DirectoryPath);
            string dest=Path.Combine(DirectoryPath,p.id+".json"),tmp=Path.Combine(DirectoryPath,Guid.NewGuid().ToString("N")+".tmp");
            try{File.WriteAllText(tmp,json,new UTF8Encoding(false));if(File.Exists(dest))File.Replace(tmp,dest,null);else File.Move(tmp,dest);}
            finally{if(File.Exists(tmp))File.Delete(tmp);}
        }
        public static void Remove(PluginManifest manifest)
        {
            PluginManifest p=Parse(new JavaScriptSerializer().Serialize(manifest));
            File.Delete(Path.Combine(DirectoryPath,p.id+".json"));
        }
    }
    internal static class UpdateSettings
    {
        static string SettingPath(string name){return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Stro-Deck","update-"+name+".txt");}
        public static bool Read(string name){try{return File.ReadAllText(SettingPath(name))=="1";}catch{return false;}}
        public static void Write(string name,bool enabled){try{string path=SettingPath(name);Directory.CreateDirectory(Path.GetDirectoryName(path));File.WriteAllText(path,enabled?"1":"0");}catch{}}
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
