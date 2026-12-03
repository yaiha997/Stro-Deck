using System;
using System.Threading;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Text.RegularExpressions;

namespace StroDeck
{
    internal static class Program
    {
        [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int pid);
        [STAThread]
        static void Main()
        {
            bool created;
            using (Mutex m = new Mutex(true, "Stro-Deck_single_instance", out created))
            {
                if (!created)
                {
                    // A user-initiated launch may transfer its foreground permission to the running instance.
                    if(Array.IndexOf(Environment.GetCommandLineArgs(),"--tray")>=0)return;
                    try{
                        using(Process self=Process.GetCurrentProcess())
                        foreach(Process other in Process.GetProcessesByName(self.ProcessName)){
                            using(other){
                                try{if(other.Id!=self.Id&&other.SessionId==self.SessionId&&String.Equals(other.MainModule.FileName,self.MainModule.FileName,StringComparison.OrdinalIgnoreCase))AllowSetForegroundWindow(other.Id);}catch{}
                            }
                        }
                        for(int i=0;i<20;i++){
                            try{using(EventWaitHandle signal=EventWaitHandle.OpenExisting("Stro-Deck_show")){signal.Set();break;}}
                            catch(WaitHandleCannotBeOpenedException){Thread.Sleep(100);}
                        }
                    }catch{}
                    return;
                }

                using (EventWaitHandle show = new EventWaitHandle(false, EventResetMode.AutoReset, "Stro-Deck_show"))
                {
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e)
                    {
                        try
                        {
                            string logDirectory = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Stro-Deck");
                            System.IO.Directory.CreateDirectory(logDirectory);
                            string logPath = System.IO.Path.Combine(logDirectory, "error.log");
                            if (System.IO.File.Exists(logPath) && new System.IO.FileInfo(logPath).Length > 1024 * 1024)
                                System.IO.File.Delete(logPath);
                            System.IO.File.AppendAllText(
                                logPath,
                                    DateTime.Now.ToString("u") + "  " +
                                    Regex.Replace(e.Exception.ToString(), @"(?<!\d)(?:\d{1,3}\.){3}\d{1,3}(?!\d)", "[IPv4]") +
                                    Environment.NewLine);
                        }
                        catch { }
                    };
                    Application.Run(new MainForm(show));
                }
            }
        }
    }
}
