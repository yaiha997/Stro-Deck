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
    internal sealed class MonitorLayout
    {
        public string[] metrics;
        public int columns=4, interval=1000, opacity=48;
        public string size="balanced",background="image";
        public static readonly string[] Keys={"cpu","cpuTemp","cpuClock","cpuPower","gpu","gpuTemp","vram","gpuPower","gpuClock","gpuFan","memory","ramUsed","disk","diskFree","receive","transmit"};
        public static readonly string[] Names={"CPU usage","CPU temperature","CPU clock","CPU package power","GPU usage","GPU temperature","GPU memory","GPU power","GPU clock","GPU fan","Memory","RAM used","System drive","Disk free","Download","Upload"};
        static readonly object Gate=new object();
        static string FileName {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Stro-Deck","monitor-layout.json");}}
        static MonitorLayout current=Load();
        public static MonitorLayout Default(){return new MonitorLayout{metrics=(string[])Keys.Clone()};}
        public void Normalize(){
            List<string> valid=new List<string>();
            if(metrics!=null)foreach(string k in metrics)if(Array.IndexOf(Keys,k)>=0&&!valid.Contains(k))valid.Add(k);
            if(valid.Count==0)valid.Add("cpu");
            metrics=valid.ToArray();columns=Math.Max(2,Math.Min(6,columns));interval=interval==500?500:interval==2000?2000:1000;opacity=Math.Max(30,Math.Min(85,opacity));
            if(size!="compact"&&size!="large")size="balanced";
            if(background!="image")background="gradient";
        }
        static MonitorLayout Load(){try{MonitorLayout m=new JavaScriptSerializer().Deserialize<MonitorLayout>(File.ReadAllText(FileName));m.Normalize();if(String.Join(",",m.metrics)=="cpu,cpuTemp,gpu,gpuTemp,vram,gpuPower,memory,receive,transmit")m.metrics=(string[])Keys.Clone();return m;}catch{return Default();}}
        public static MonitorLayout Get(){lock(Gate){return new MonitorLayout{metrics=(string[])current.metrics.Clone(),columns=current.columns,interval=current.interval,opacity=current.opacity,size=current.size,background=current.background};}}
        public static string Json(){return new JavaScriptSerializer().Serialize(Get());}
        static readonly object PosterGate=new object();
        static readonly HashSet<string> Pending=new HashSet<string>();
        static readonly Dictionary<string,DateTime> Failed=new Dictionary<string,DateTime>();
        public static string Poster(string source)
        {
            if(String.IsNullOrEmpty(source)||!source.StartsWith("vid:",StringComparison.Ordinal))return "";
            try{
                string name=source.Substring(4);
                if(name!=Path.GetFileName(name)||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0)return "";
                string dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"backgrounds"),input=Path.Combine(dir,name);
                if(!File.Exists(input))return "";
                string key;using(SHA256 sha=SHA256.Create())key=BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(name+"|"+File.GetLastWriteTimeUtc(input).Ticks))).Replace("-","").Substring(0,24).ToLowerInvariant();
                string poster="monitor-poster-"+key+".jpg",output=Path.Combine(dir,poster);
                if(File.Exists(output))return poster;
                lock(PosterGate){
                    DateTime failed;
                    if(Pending.Count>=1||Pending.Contains(key)||(Failed.TryGetValue(key,out failed)&&(DateTime.UtcNow-failed).TotalMinutes<5))return "";
                    Pending.Add(key);
                }
                ThreadPool.QueueUserWorkItem(delegate{
                    string tmp=output+".tmp.jpg";
                    try{
                        string exe=null;
                        foreach(string d in (Environment.GetEnvironmentVariable("PATH")??"").Split(';')){
                            string clean=d.Trim().Trim('"');if(!Path.IsPathRooted(clean))continue;
                            string f=Path.Combine(clean,"ffmpeg.exe");if(File.Exists(f)){exe=f;break;}
                        }
                        if(exe==null)return;
                        using(Process p=new Process()){
                            p.StartInfo=new ProcessStartInfo(exe,"-hide_banner -loglevel error -nostdin -y -i \""+input+"\" -frames:v 1 -vf scale=1280:-2 -q:v 4 -threads 1 \""+tmp+"\""){UseShellExecute=false,CreateNoWindow=true};
                            if(!p.Start())return;
                            if(!p.WaitForExit(12000)){try{p.Kill();}catch{}return;}
                            if(p.ExitCode==0&&File.Exists(tmp)&&new FileInfo(tmp).Length>0&&!File.Exists(output))File.Move(tmp,output);
                        }
                    }catch{}
                    finally{try{if(File.Exists(tmp))File.Delete(tmp);}catch{}lock(PosterGate){Pending.Remove(key);if(!File.Exists(output)){if(Failed.Count>50)Failed.Clear();Failed[key]=DateTime.UtcNow;}}}
                });
            }catch{}
            return "";
        }
        public static void Save(MonitorLayout m){
            m.Normalize();
            lock(Gate){
                string file=FileName;Directory.CreateDirectory(Path.GetDirectoryName(file));string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
                try{File.WriteAllText(tmp,new JavaScriptSerializer().Serialize(m),new UTF8Encoding(false));if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);current=m;}
                finally{if(File.Exists(tmp))File.Delete(tmp);}
            }
        }
    }
    internal sealed class MonitorSample
    {
        public double? cpu, memory, disk, gpu, receive, transmit, cpuTemp, gpuTemp, vram, gpuPower, cpuClock, cpuPower, gpuClock, gpuFan, ramUsed, diskFree;
        public string cpuTempSource="";
        public string Display()
        {
            return "CPU             "+Fmt(cpu,"%")+"\n\nGPU             "+Fmt(gpu,"%")+"\n\nMemory       "+Fmt(memory,"%")+"\n\nSystem drive   "+Fmt(disk,"%")+"\n\nNetwork      "+Fmt(receive," KB/s down")+"   "+Fmt(transmit," KB/s up");
        }
        static string Fmt(double? n,string unit) {return n.HasValue?n.Value.ToString("0.0",CultureInfo.InvariantCulture)+unit:"N/A";}
        public string Json() {return new JavaScriptSerializer().Serialize(new {layout=MonitorLayout.Get(),cpu=cpu,gpu=gpu,memory=memory,disk=disk,receive=receive,transmit=transmit,cpuTemp=cpuTemp,gpuTemp=gpuTemp,vram=vram,gpuPower=gpuPower,cpuClock=cpuClock,cpuPower=cpuPower,gpuClock=gpuClock,gpuFan=gpuFan,ramUsed=ramUsed,diskFree=diskFree,cpuTempSource=cpuTempSource});}
    }
    // Optional local NVIDIA FrameView bridge. It uses the installed vendor SDK
    // without loading or installing another kernel driver.
    internal static class FrameViewCpu
    {
        static readonly object Gate=new object();
        static Process child;
        static DateTime lastRequest=DateTime.MinValue, retryAfter=DateTime.MinValue;
        static FrameViewCpu(){AppDomain.CurrentDomain.ProcessExit+=delegate{lock(Gate)Stop();};}
        static readonly Timer Idle=new Timer(delegate{lock(Gate){if(child!=null&&(DateTime.UtcNow-lastRequest).TotalSeconds>25)Stop();}},null,5000,5000);
        static void Stop()
        {
            Process p=child;child=null;if(p==null)return;
            try{p.StandardInput.Close();if(!p.WaitForExit(700)){p.Kill();p.WaitForExit(700);}}catch{}finally{p.Dispose();}
        }
        public static double?[] Read()
        {
            double?[] result=new double?[3];
            lock(Gate){
                if(DateTime.UtcNow<retryAfter)return result;
                try{
                    if(child==null||child.HasExited){
                        Stop();
                        string exe=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"FrameViewSensor.exe");
                        string sdk=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"NVIDIA Corporation\FrameViewSDK\SDK\Public_Release\FvSDK_x64.dll");
                        if(!File.Exists(exe)||!File.Exists(sdk)){retryAfter=DateTime.UtcNow.AddMinutes(2);return result;}
                        child=new Process();child.StartInfo=new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,WorkingDirectory=AppDomain.CurrentDomain.BaseDirectory};
                        if(!child.Start())throw new IOException("FrameView startup failed");
                    }
                    lastRequest=DateTime.UtcNow;
                    child.StandardInput.WriteLine("sample");child.StandardInput.Flush();
                    var read=child.StandardOutput.ReadLineAsync();
                    if(!read.Wait(1500)||read.Result==null)throw new IOException("FrameView response unavailable");
                    string[] fields=read.Result.Split(',');
                    if(fields.Length==3)for(int i=0;i<3;i++){
                        double v;if(Double.TryParse(fields[i],NumberStyles.Float,CultureInfo.InvariantCulture,out v)&&v>0&&v<=(i==0?130:i==1?10000:1000))result[i]=v;
                    }
                }catch{Stop();retryAfter=DateTime.UtcNow.AddSeconds(30);}
            }
            return result;
        }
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
        static double? cpuTemperature,gpuTemperature,videoMemory,graphicsPower,cpuFrequency,cpuWatts,gpuFrequency,gpuFanSpeed,gpuUtil;
        static string cpuSource="";
        static DateTime frameAt=DateTime.MinValue;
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
            try{Memory m=new Memory();m.length=(uint)Marshal.SizeOf(typeof(Memory));if(GlobalMemoryStatusEx(ref m)){s.memory=m.load;s.ramUsed=(m.total-m.avail)/1073741824.0;}}catch{}
            try{DriveInfo d=new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory));if(d.IsReady&&d.TotalSize>0){s.disk=100.0*(d.TotalSize-d.AvailableFreeSpace)/d.TotalSize;s.diskFree=d.AvailableFreeSpace/1073741824.0;}}catch{}
            try{
                long rx=0,tx=0;foreach(NetworkInterface n in NetworkInterface.GetAllNetworkInterfaces()){if(n.OperationalStatus!=OperationalStatus.Up||n.NetworkInterfaceType==NetworkInterfaceType.Loopback||n.NetworkInterfaceType==NetworkInterfaceType.Tunnel)continue;IPv4InterfaceStatistics st=n.GetIPv4Statistics();rx+=st.BytesReceived;tx+=st.BytesSent;}
                DateTime now=DateTime.UtcNow;double elapsed=(now-netAt).TotalSeconds;
                if(haveNet&&elapsed>0&&rx>=lastRx&&tx>=lastTx){s.receive=(rx-lastRx)/1024.0/elapsed;s.transmit=(tx-lastTx)/1024.0/elapsed;}
                lastRx=rx;lastTx=tx;netAt=now;haveNet=true;
            }catch{}
            try{
                if(gpuUtil.HasValue){if(gpuCounters!=null){foreach(PerformanceCounter c in gpuCounters)c.Dispose();gpuCounters=null;}}
                else if(gpuCounters==null||(DateTime.UtcNow-gpuRefresh).TotalSeconds>60){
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
            // Sample the installed NVIDIA CPU telemetry separately from slower WMI/GPU polling.
            if((DateTime.UtcNow-frameAt).TotalSeconds>=1){
                frameAt=DateTime.UtcNow;double?[] fv=FrameViewCpu.Read();
                cpuFrequency=fv[1];cpuWatts=fv[2];
                if(fv[0].HasValue){cpuTemperature=fv[0];cpuSource="NVIDIA FrameView / CPU package";}
                else if(cpuSource.StartsWith("NVIDIA FrameView")){cpuTemperature=null;cpuSource="";}
            }
            if((DateTime.UtcNow-sensorRefresh).TotalSeconds>=3)
            {
                sensorRefresh=DateTime.UtcNow;
                if(!cpuSource.StartsWith("NVIDIA FrameView")){cpuTemperature=null;cpuSource="";}gpuTemperature=null;videoMemory=null;graphicsPower=null;gpuFrequency=null;gpuFanSpeed=null;gpuUtil=null;
                ReadSensors();
            }
            s.cpuTemp=cpuTemperature;s.cpuTempSource=cpuSource;s.cpuClock=cpuFrequency;s.cpuPower=cpuWatts;s.gpuTemp=gpuTemperature;s.vram=videoMemory;s.gpuPower=graphicsPower;s.gpuClock=gpuFrequency;s.gpuFan=gpuFanSpeed;if(gpuUtil.HasValue)s.gpu=gpuUtil;
            return s;
        }
        static double? SensorNumber(object value,double low,double high)
        {
            double n;
            return double.TryParse(Convert.ToString(value,CultureInfo.InvariantCulture),NumberStyles.Float,CultureInfo.InvariantCulture,out n)&&n>=low&&n<=high?n:(double?)null;
        }
        static double? ReadCpuHttp()
        {
            // Optional LHM local JSON provider. Never treat ambient ACPI zones as CPU temperature.
            try{
                HttpWebRequest req=(HttpWebRequest)WebRequest.Create("http://127.0.0.1:8085/data.json");req.Proxy=null;req.Timeout=350;req.ReadWriteTimeout=350;req.AllowAutoRedirect=false;
                using(WebResponse response=req.GetResponse())
                using(Stream stream=response.GetResponseStream())
                using(MemoryStream buffer=new MemoryStream()){
                    byte[] b=new byte[4096];int n;
                    while((n=stream.Read(b,0,b.Length))>0){if(buffer.Length+n>524288)return null;buffer.Write(b,0,n);}
                    object tree=new JavaScriptSerializer().DeserializeObject(Encoding.UTF8.GetString(buffer.ToArray()));
                    double? package=null,core=null;ReadCpuNode(tree,false,ref package,ref core,0);return package??core;
                }
            }catch{return null;}
        }
        static void ReadCpuNode(object node,bool cpu,ref double? package,ref double? core,int depth)
        {
            if(depth>18)return;
            Dictionary<string,object> d=node as Dictionary<string,object>;if(d==null)return;
            string label=d.ContainsKey("Text")?Convert.ToString(d["Text"]).ToLowerInvariant():"";
            string id=d.ContainsKey("SensorId")?Convert.ToString(d["SensorId"]).ToLowerInvariant():"";
            bool isCpu=cpu||label.Contains("ryzen")||label.Contains("intel core")||id.StartsWith("/amdcpu/")||id.StartsWith("/intelcpu/");
            if(isCpu&&d.ContainsKey("Value")){
                string v=Convert.ToString(d["Value"]);if(v.IndexOf("\u00b0C",StringComparison.OrdinalIgnoreCase)>=0){
                    Match m=Regex.Match(v,@"-?[0-9]+(?:[.,][0-9]+)?");
                    double? t=m.Success?SensorNumber(m.Value.Replace(',','.'),-10,130):null;
                    if(t.HasValue){
                        if(label.Contains("package")||label.Contains("tctl")||label.Contains("tdie"))package=Math.Max(package??t.Value,t.Value);
                        else if(label.Contains("core")||label.Contains("ccd"))core=Math.Max(core??t.Value,t.Value);
                    }
                }
            }
            if(d.ContainsKey("Children")){System.Collections.IEnumerable children=d["Children"] as System.Collections.IEnumerable;if(children!=null)foreach(object child in children)ReadCpuNode(child,isCpu,ref package,ref core,depth+1);}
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
                            if(!cpuSource.StartsWith("NVIDIA FrameView")&&(id.StartsWith("/intelcpu/")||id.StartsWith("/amdcpu/")||id.StartsWith("/cpu/"))&&(name.Contains("package")||name.Contains("tctl")||name.Contains("tdie")||name.Contains("core"))&&n.Value>0){cpuTemperature=!cpuTemperature.HasValue?n:Math.Max(cpuTemperature.Value,n.Value);cpuSource=provider;}
                            if((id.StartsWith("/gpu-nvidia/")||id.StartsWith("/gpu-amd/")||id.StartsWith("/gpu-intel/"))&&(name.Contains("core")||name.Contains("temperature")))
                                gpuTemperature=!gpuTemperature.HasValue?n:Math.Max(gpuTemperature.Value,n.Value);
                        }
                    }
                }catch{}
                if(cpuTemperature.HasValue&&gpuTemperature.HasValue)break;
            }
            if(!cpuTemperature.HasValue){cpuTemperature=ReadCpuHttp();if(cpuTemperature.HasValue&&cpuTemperature.Value>0)cpuSource="LibreHardwareMonitor";else cpuTemperature=null;}
            // Use NVIDIA's installed driver tool; do not search writable current directories.
            string[] candidates={Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"NVIDIA Corporation\NVSMI\nvidia-smi.exe"),Path.Combine(Environment.SystemDirectory,"nvidia-smi.exe")};
            foreach(string path in candidates)
            {
                if(!File.Exists(path))continue;
                try
                {
                    using(Process p=new Process())
                    {
                        p.StartInfo=new ProcessStartInfo(path,"--query-gpu=temperature.gpu,memory.used,power.draw,clocks.gr,fan.speed,utilization.gpu --format=csv,noheader,nounits"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true};
                        StringBuilder output=new StringBuilder();
                        p.OutputDataReceived+=delegate(object sender,DataReceivedEventArgs e){if(e.Data!=null&&output.Length<8192)output.AppendLine(e.Data);};
                        if(!p.Start())continue;p.BeginOutputReadLine();
                        if(!p.WaitForExit(1800)){try{p.Kill();}catch{}continue;}
                        p.WaitForExit();
                        foreach(string line in output.ToString().Split('\n'))
                        {
                            string[] parts=line.Split(',');if(parts.Length!=6)continue;
                            double? temp=SensorNumber(parts[0],-10,130),mem=SensorNumber(parts[1],0,1000000),power=SensorNumber(parts[2],0,2500);
                            if(temp.HasValue)gpuTemperature=!gpuTemperature.HasValue?temp:Math.Max(gpuTemperature.Value,temp.Value);
                            if(mem.HasValue)videoMemory=(videoMemory??0)+mem.Value;
                            if(power.HasValue)graphicsPower=(graphicsPower??0)+power.Value;
                            double? clk=SensorNumber(parts[3],0,10000),fan=SensorNumber(parts[4],0,100),util=SensorNumber(parts[5],0,100);
                            if(clk.HasValue)gpuFrequency=Math.Max(gpuFrequency??0,clk.Value);if(fan.HasValue)gpuFanSpeed=Math.Max(gpuFanSpeed??0,fan.Value);if(util.HasValue)gpuUtil=Math.Max(gpuUtil??0,util.Value);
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
        public static bool Read(string name){try{return File.ReadAllText(SettingPath(name))=="1";}catch{return name=="check";}}
        public static void Write(string name,bool enabled){try{string path=SettingPath(name);Directory.CreateDirectory(Path.GetDirectoryName(path));File.WriteAllText(path,enabled?"1":"0");}catch{}}
    }
    internal sealed class ReleaseUpdate
    {
        const string Api="https://api.github.com/repos/yaiha997/Stro-Deck/releases/latest";
        const string Prefix="https://github.com/yaiha997/Stro-Deck/releases/download/";
        public string Tag, ZipUrl, HashUrl, AssetDigest;
        public static string Installed {get{return Assembly.GetExecutingAssembly().GetName().Version.ToString(3);}}
        sealed class TimedClient:WebClient
        {
            protected override WebRequest GetWebRequest(Uri address){WebRequest r=base.GetWebRequest(address);r.Timeout=15000;HttpWebRequest h=r as HttpWebRequest;if(h!=null)h.ReadWriteTimeout=15000;return r;}
        }
        static WebClient Client()
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
            WebClient c=new TimedClient();c.Headers[HttpRequestHeader.UserAgent]="Stro-Deck-Updater";return c;
        }
        public static ReleaseUpdate Check()
        {
            string json;using(WebClient c=Client())json=c.DownloadString(Api);return Parse(json,Installed);
        }
        internal static ReleaseUpdate Parse(string json,string installed)
        {
            Dictionary<string,object> r=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(json);
            string tag=Convert.ToString(r["tag_name"]);
            if(!Regex.IsMatch(tag,@"\Av[0-9]+\.[0-9]+\.[0-9]+\z"))return null;
            if(new Version(tag.Substring(1)).CompareTo(new Version(installed))<=0)return null;
            ReleaseUpdate u=new ReleaseUpdate();u.Tag=tag;
            foreach(object item in (System.Collections.IEnumerable)r["assets"]){
                Dictionary<string,object> a=item as Dictionary<string,object>;if(a==null)continue;
                string name=Convert.ToString(a["name"]),url=Convert.ToString(a["browser_download_url"]);
                if(url!=Prefix+tag+"/"+name)continue;
                if(name=="Stro-Deck-"+tag+".zip"){u.ZipUrl=url;object digest;if(a.TryGetValue("digest",out digest)){string value=Convert.ToString(digest);if(Regex.IsMatch(value,@"\Asha256:[0-9a-fA-F]{64}\z"))u.AssetDigest=value.Substring(7);}}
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
                if(AssetDigest!=null&&!String.Equals(expected,AssetDigest,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Release digest mismatch");
            }
            string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads");Directory.CreateDirectory(dir);
            string tmp=Path.Combine(dir,Guid.NewGuid().ToString("N")+".partial");
            string dest=Path.Combine(dir,name);
            try{
                using(WebClient c=Client())c.DownloadFile(ZipUrl,tmp);
                string actual;using(FileStream stream=File.OpenRead(tmp))using(SHA256 sha=SHA256.Create())actual=BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","");
                if(!String.Equals(actual,expected,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Checksum mismatch");
                if(File.Exists(dest)){string existing;using(FileStream stream=File.OpenRead(dest))using(SHA256 sha=SHA256.Create())existing=BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","");if(String.Equals(existing,expected,StringComparison.OrdinalIgnoreCase))return dest;dest=Path.Combine(dir,"Stro-Deck-"+Tag+"-"+DateTime.Now.Ticks+".zip");}
                File.Move(tmp,dest);return dest;
            }finally{if(File.Exists(tmp))File.Delete(tmp);}
        }
    }
}
