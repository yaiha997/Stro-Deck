using System;
using System.IO;
namespace StroDeck
{
    internal static class FeatureTests
    {
        static void Assert(bool b,string msg){if(!b)throw new Exception(msg);}
        static void Reject(string id,string action,string target)
        {
            bool rejected=false;
            try{PluginManifest.Parse("{\"id\":\""+id+"\",\"name\":\"Example\",\"version\":\"1.0.0\",\"action\":\""+action+"\",\"target\":\""+target+"\"}");}catch(InvalidDataException){rejected=true;}
            Assert(rejected,"Unsafe manifest accepted");
        }
        static int Main()
        {
            PluginManifest p=PluginManifest.Parse("{\"id\":\"example.site\",\"name\":\"Example\",\"version\":\"1.0.0\",\"action\":\"url\",\"target\":\"https://example.com/\"}");
            Assert(p.Tile().Action=="url","HTTPS extension");
            Reject("bad","powershell","whoami");
            Reject("bad","app","cmd.exe");
            Reject("bad","url","file:///C:/Windows");
            Reject("con","media","play");
            Reject("bad..path","media","play");
            Assert(new MonitorSample().Json().Contains("\"cpuTemp\":null"),"Unavailable temperature is not fabricated");
            Console.WriteLine("Plugin manifest and monitor schema tests passed.");
            return 0;
        }
    }
}
