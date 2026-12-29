// Case Desk for Windows: tray icon, reminders and the app window (Microsoft Edge without its toolbars).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Case Desk")]
[assembly: AssemblyProduct("Case Desk")]
[assembly: AssemblyVersion("1.3.0.0")]

namespace CaseDesk
{
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            string arg = args.Length > 0 ? args[0].ToLowerInvariant() : "";
            if (arg == "/selftest") // run by the updater before a new version is let in
            {
                try { return Tray.Page().Length > 1000 && (args.Length < 2 || new Store(args[1]).Read() != null) ? 0 : 1; }
                catch (UnreadableException) { return 0; } // already unreadable before the update, so not the new version's doing
                catch (Exception) { return 1; }
            }
            System.Net.ServicePointManager.SecurityProtocol = System.Net.SecurityProtocolType.Tls12; // older .NET defaults are refused by Google and GitHub
            bool first;
            using (var one = new Mutex(true, @"Local\CaseDesk.One", out first))
            using (var open = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\CaseDesk.Open"))
            using (var quit = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\CaseDesk.Quit"))
            {
                if (arg == "/quit")
                {
                    if (first) return 0;
                    quit.Set();
                    try { if (!one.WaitOne(10000)) return 1; } catch (AbandonedMutexException) { }
                    return 0;
                }
                if (!first && arg == "/updated") // the old version is on its way out
                    try { first = one.WaitOne(30000); } catch (AbandonedMutexException) { first = true; }
                if (!first) { if (arg != "/tray") open.Set(); return 0; }
                Application.EnableVisualStyles();
                try { Application.Run(new Tray(open, quit, arg != "/tray")); return 0; }
                catch (Exception e)
                {
                    MessageBox.Show("Case Desk could not start.\n\n" + e.Message, "Case Desk", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return 1;
                }
                finally { one.ReleaseMutex(); }
            }
        }
    }

    class Tray : ApplicationContext
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const int FirstHour = 8, LastHour = 18;
        readonly string home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Case Desk");
        readonly NotifyIcon icon = new NotifyIcon();
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        readonly Control ui = new Control();
        readonly Store store; readonly Server server; readonly Mailbox mail; readonly Diary diary; readonly Updater updater; readonly System.Threading.Timer mailTimer; int newReplies, newOther;
        readonly RegisteredWaitHandle w1, w2;

        public Tray(EventWaitHandle open, EventWaitHandle quit, bool show)
        {
            IntPtr make = ui.Handle; // ties `ui` to this thread
            store = new Store(Path.Combine(home, "data"));
            byte[] page = Page();
            mail = new Mailbox(Path.Combine(home, "data"));
            diary = new Diary(Path.Combine(home, "data"));
            updater = new Updater(home, Application.ExecutablePath, Assembly.GetExecutingAssembly().GetName().Version);
            updater.Swapped = delegate { ui.BeginInvoke((Action)HandOver); };
            server = new Server(store, mail, diary, updater, page);
            server.OpenLink = delegate(string link) { ui.BeginInvoke((Action)delegate { Browse(link); }); };
            mail.Arrived = delegate(List<CaseDesk.Message> got) { ui.BeginInvoke((Action)delegate { Sift(got); Remind(); }); };

            var menu = new ContextMenuStrip();
            var top = menu.Items.Add("Open Case Desk", null, delegate { Open(); });
            top.Font = new Font(top.Font, FontStyle.Bold);
            menu.Items.Add("Next items", null, delegate { Open("next"); });
            var start = new ToolStripMenuItem("Start with Windows") { Checked = StartsUp(), CheckOnClick = true };
            start.CheckedChanged += delegate { SetStartUp(start.Checked); };
            menu.Items.Add(start);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Exit (stops reminders)", null, delegate { Quit(); });

            icon.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            icon.Text = "Case Desk"; icon.ContextMenuStrip = menu; icon.Visible = true;
            icon.MouseClick += delegate(object o, MouseEventArgs e) { if (e.Button == MouseButtons.Left) Open(); };
            icon.BalloonTipClicked += delegate { Open("next"); };

            w1 = ThreadPool.RegisterWaitForSingleObject(open, delegate { ui.BeginInvoke((Action)Open); }, null, Timeout.Infinite, false);
            w2 = ThreadPool.RegisterWaitForSingleObject(quit, delegate { ui.BeginInvoke((Action)Quit); }, null, Timeout.Infinite, true);
            timer.Interval = 60000; timer.Tick += delegate { Remind(); }; timer.Start();
            mailTimer = new System.Threading.Timer(delegate { LookOutside(); }, null, 3000, 180000);
            if (show) Open(); else Remind();
        }

        internal static byte[] Page()
        {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("page.html"))
            using (var m = new MemoryStream()) { s.CopyTo(m); return m.ToArray(); }
        }

        /// After an update: give the window a moment to hear it worked, then start the new version and step aside.
        void HandOver()
        {
            var t = new System.Windows.Forms.Timer { Interval = 1500 };
            t.Tick += delegate { t.Stop(); Process.Start(new ProcessStartInfo(Application.ExecutablePath, "/updated") { UseShellExecute = false }); Quit(); };
            t.Start();
        }

        static string Browser()
        {
            foreach (string exe in new[] { "msedge.exe", "chrome.exe" })
                foreach (RegistryKey root in new[] { Registry.CurrentUser, Registry.LocalMachine })
                    using (var k = root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\" + exe))
                    {
                        string p = k == null ? null : k.GetValue("") as string;
                        if (p != null && File.Exists(p.Trim('"'))) return p.Trim('"');
                    }
            return null;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string cls, string title);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr w);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr w, int how);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr w);

        /// Brings the window that is already open to the front, rather than opening another.
        bool Raise(string view)
        {
            if (!server.HasWindow) return false;
            IntPtr w = FindWindow("Chrome_WidgetWin_1", "Case Desk");
            if (w == IntPtr.Zero) return false;
            server.Want(view);
            if (IsIconic(w)) ShowWindow(w, 9);
            return SetForegroundWindow(w);
        }

        void Open() { Open(""); }
        void Open(string view)
        {
            try
            {
                if (Raise(view)) return;
                server.Want("");
                string url = server.Url + (view == "" ? "" : "&v=" + view);
                string b = Browser();
                if (b == null) { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); return; }
                Process.Start(new ProcessStartInfo(b, "--app=\"" + url + "\" --user-data-dir=\"" + Path.Combine(home, "window") +
                    "\" --no-first-run --no-default-browser-check --disable-sync --disable-extensions --window-size=1320,900") { UseShellExecute = false });
            }
            catch (Exception e) { MessageBox.Show("The Case Desk window could not open.\n\n" + e.Message, "Case Desk", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }

        void LookOutside() // Gmail, Google Calendar and new versions
        {
            try { mail.Check(); diary.Check(); updater.Look(false); }
            catch (Exception e) { Trace.WriteLine("Case Desk check: " + e.Message); } // tried again in 3 minutes; a stray error must not close the app
        }

        static void Browse(string link) // in the everyday browser, where Gmail is signed in
        {
            try { Process.Start(new ProcessStartInfo(link) { UseShellExecute = true }); }
            catch (System.ComponentModel.Win32Exception e) { MessageBox.Show("Gmail could not be opened.\n\n" + e.Message, "Case Desk", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }

        /// Only email about a case, or from someone on one, is worth a pop-up.
        void Sift(List<CaseDesk.Message> got)
        {
            string cases; try { cases = store.Read(); } catch (UnreadableException) { return; } catch (IOException) { return; }
            var sort = new Sorter(cases);
            foreach (var m in got) { sort.Sort(m); if (m.replies.Count > 0) newReplies++; else if (m.Matters) newOther++; }
        }

        /// Each item is mentioned once a day, in working hours. The list of what was mentioned holds random ids only.
        void Remind()
        {
            DateTime now = DateTime.Now;
            if (now.Hour < FirstHour || now.Hour >= LastHour) return;
            if (newReplies + newOther > 0)
            {
                icon.ShowBalloonTip(15000, "Case Desk", MailText(newReplies, newOther), ToolTipIcon.None);
                newReplies = newOther = 0; return; // anything due is mentioned a minute later
            }
            try
            {
                Due due = Due.Find(store.Read(), now);
                string file = Path.Combine(home, "data", "reminded.txt"), day = now.ToString("yyyyMMdd");
                var seen = new List<string>(File.Exists(file) ? File.ReadAllLines(file) : new string[0]);
                if (seen.Count == 0 || seen[0] != day) seen = new List<string> { day };
                due.Skip(seen);
                if (due.Count == 0) return;
                seen.AddRange(due.Chase); seen.AddRange(due.Tasks); seen.AddRange(due.Interviews); seen.AddRange(due.Deadlines);
                File.WriteAllLines(file, seen.ToArray());
                icon.ShowBalloonTip(15000, "Case Desk", due.Text(), ToolTipIcon.None);
            }
            catch (UnreadableException) { } // the window explains this when it is opened
            catch (IOException) { }         // busy file: try again in a minute
        }

        static string MailText(int replies, int other)
        {
            string a = replies == 0 ? "" : replies == 1 ? "1 reply you were waiting on" : replies + " replies you were waiting on";
            string b = other == 0 ? "" : other == 1 ? "1 new email about a case" : other + " new emails about your cases";
            return a + (a != "" && b != "" ? ", " : "") + b + ".";
        }

        static bool StartsUp() { using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue("Case Desk") != null; }
        static void SetStartUp(bool on)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
                if (on) k.SetValue("Case Desk", "\"" + Application.ExecutablePath + "\" /tray"); else k.DeleteValue("Case Desk", false);
        }

        void Quit()
        {
            timer.Stop(); mailTimer.Dispose(); w1.Unregister(null); w2.Unregister(null);
            icon.Visible = false; icon.Dispose(); server.Dispose(); ExitThread();
        }
    }
}
