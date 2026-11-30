using System;
using System.Threading;
using System.Windows.Forms;
using System.Text.RegularExpressions;

namespace StroDeck
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            bool created;
            using (Mutex m = new Mutex(true, "Stro-Deck_single_instance", out created))
            {
                if (!created)
                {
                    try
                    {
                        using (EventWaitHandle show = EventWaitHandle.OpenExisting("Stro-Deck_show"))
                        {
                            show.Set();
                        }
                    }
                    catch { }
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
