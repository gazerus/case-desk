// Case Desk core: encrypted storage, the local page server and the reminder rules.
// Kept to C# 5 so the compiler that ships with Windows can build it.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace CaseDesk
{
    /// Windows opens things behind Case Desk, because the click was in the browser window and the opening is done by this program.
    /// So what is about to open is named here first, and App.cs watches for its window and brings it forward.
    public static class Front
    {
        public class Pane { public long Id; public string Title = "", Kind = ""; }
        public static Action<string, string> Coming = delegate { }; // what: file, folder, mail or web. And its name.
        const string Folder = "CabinetWClass", Mail = "rctrl_renwnd32";

        /// Which window is the thing that was opened, or null if it isn't there yet.
        public static Pane Pick(List<Pane> before, List<Pane> now, string what, string name, long ms)
        {
            string full = name.Trim(), stem = full;
            if (what == "file" || what == "folder") { full = full.TrimEnd('\\', '/'); stem = full.Substring(full.LastIndexOfAny(new[] { '\\', '/' }) + 1); }
            if (what == "file") { full = stem; int dot = full.LastIndexOf('.'); if (dot > 0) stem = full.Substring(0, dot); }
            Pane old = null, other = null;
            foreach (var w in now) // the frontmost is first
            {
                if (w.Title == "" || w.Title == "Case Desk" || (w.Kind == Folder) != (what == "folder") || (what == "mail" && w.Kind != Mail)) continue;
                bool browser = w.Kind == "Chrome_WidgetWin_1" || w.Kind == "MozillaWindowClass";
                var was = before.Find(b => b.Id == w.Id); bool changed = was == null || (was.Title != w.Title && (what != "web" || browser));
                bool named = stem != "" && what != "web" && (Begins(w.Title, stem) || (stem != full && w.Title.IndexOf(full, StringComparison.OrdinalIgnoreCase) >= 0) || Begins(w.Title, full));
                if (named && changed) return w;
                if (named && old == null) old = w;
                if (was == null && other == null || what == "web" && changed && browser && other == null) other = w;
            }
            if (old != null && ms >= 700) return old; // it was open already
            return other != null && ms >= (what == "file" ? 2500 : what == "folder" ? 1000 : 300) ? other : null; // a new window under some other name
        }
        /// "Report - Word" begins with "Report", and "Report 2 - Word" doesn't.
        static bool Begins(string title, string name)
        {
            if (!title.StartsWith(name, StringComparison.OrdinalIgnoreCase)) return false;
            string rest = title.Substring(name.Length); return rest == "" || Regex.IsMatch(rest, @"^(\s+[-\u2013\u2014\[(]|\.\w{1,5}\b|\s*:)");
        }
    }

    public class UnreadableException : Exception { public UnreadableException(Exception e) : base("The case file could not be read.", e) { } }

    /// Every date and time is Brisbane's, whatever the computer is set to. Queensland is ten hours ahead of UTC all year.
    static class Brisbane
    {
        public static DateTime Now { get { return DateTime.SpecifyKind(DateTime.UtcNow.AddHours(10), DateTimeKind.Unspecified); } }
        public static bool From(ref DateTime utc) { utc = DateTime.SpecifyKind(utc.AddHours(10), DateTimeKind.Unspecified); return true; }
    }

    /// Holds the cases in one file that only this Windows sign-in can open, plus a copy per day.
    public class Store
    {
        const int KeepDays = 30;
        static readonly byte[] Salt = Encoding.UTF8.GetBytes("CaseDesk.v1");
        readonly string dir, file;
        readonly object gate = new object();
        public int Rev { get; private set; }

        public Store(string folder)
        {
            dir = folder; file = Path.Combine(dir, "cases.dat"); Rev = 1;
            Directory.CreateDirectory(dir);
        }

        public string Read() // "" when nothing has been saved yet
        {
            lock (gate)
            {
                if (!File.Exists(file)) return "";
                byte[] raw = File.ReadAllBytes(file); // a locked file is an IO error, not a damaged one
                try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(raw, Salt, DataProtectionScope.CurrentUser)); }
                catch (CryptographicException e) { throw new UnreadableException(e); }
            }
        }

        /// Returns false if someone else saved since `rev`. A file that can't be read is only replaced when forced, and is kept.
        public bool Write(string json, int rev, bool force)
        {
            lock (gate)
            {
                if (rev != Rev) return false;
                bool unreadable = false;
                try { Read(); } catch (UnreadableException) { unreadable = true; }
                if (unreadable)
                {
                    if (!force) throw new UnreadableException(null);
                    File.Copy(file, Path.Combine(dir, "unreadable-" + Brisbane.Now.ToString("yyyyMMdd-HHmmss-fff") + ".dat"));
                }
                else if (File.Exists(file)) KeepDaily();
                string tmp = file + ".new";
                byte[] sealedBytes = ProtectedData.Protect(Encoding.UTF8.GetBytes(json), Salt, DataProtectionScope.CurrentUser);
                using (var f = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    f.Write(sealedBytes, 0, sealedBytes.Length); f.Flush(true);
                }
                if (File.Exists(file)) File.Replace(tmp, file, null); else File.Move(tmp, file);
                Rev++;
                return true;
            }
        }

        void KeepDaily() // the file as it stood before the first change each day
        {
            string copy = Path.Combine(dir, "day-" + Brisbane.Now.ToString("yyyyMMdd") + ".dat");
            if (File.Exists(copy)) return;
            File.Copy(file, copy);
            string[] old = Directory.GetFiles(dir, "day-*.dat");
            Array.Sort(old, StringComparer.Ordinal);
            for (int i = 0; i < old.Length - KeepDays; i++) File.Delete(old[i]);
        }
    }

    /// Serves the page to this computer only. Every request must carry the key made at start-up.
    public class Server : IDisposable
    {
        const int MaxBody = 50 * 1024 * 1024;
        readonly HttpListener http = new HttpListener();
        readonly Store store; readonly byte[] page; readonly string key;
        readonly Post mail; readonly Diary diary; readonly Updater updater; public Action<string> OpenLink;
        public Action<string> OpenFolder, OpenFile; public Scribe Vibe;
        readonly Finder finder; readonly byte[] hider;
        string wanted = ""; long heard;
        /// Asks the open window to show a screen when it next comes to the front.
        public void Want(string view) { Interlocked.Exchange(ref wanted, view); }
        /// True if a window has been in touch lately, so there is one to bring forward.
        public bool HasWindow { get { return DateTime.UtcNow.Ticks - Interlocked.Read(ref heard) < TimeSpan.FromSeconds(90).Ticks; } }
        public string Url { get; private set; }

        public Server(Store s, Post box, Diary days, Updater up, byte[] html) : this(s, box, days, up, html, null, null) { }
        public Finder Reader; public Backup Safe;
        public Server(Store s, Post box, Diary days, Updater up, byte[] html, byte[] redactor, Finder names)
        {
            hider = redactor; finder = names;
            store = s; mail = box; diary = days; updater = up; page = html;
            byte[] k = new byte[24];
            using (var r = RandomNumberGenerator.Create()) r.GetBytes(k);
            key = BitConverter.ToString(k).Replace("-", "").ToLowerInvariant();
            for (int attempt = 0; ; attempt++)
            {
                var probe = new TcpListener(IPAddress.Loopback, 0); probe.Start();
                int port = ((IPEndPoint)probe.LocalEndpoint).Port; probe.Stop();
                http.Prefixes.Clear(); http.Prefixes.Add("http://localhost:" + port + "/");
                try { http.Start(); Url = "http://localhost:" + port + "/?k=" + key; break; }
                catch (HttpListenerException) { if (attempt >= 9) throw; }
            }
            var t = new Thread(Loop); t.IsBackground = true; t.Start();
        }

        void Loop()
        {
            while (http.IsListening)
            {
                HttpListenerContext c;
                try { c = http.GetContext(); }
                catch (HttpListenerException) { return; }
                catch (ObjectDisposedException) { return; }
                catch (InvalidOperationException) { return; }
                ThreadPool.QueueUserWorkItem(delegate { Answer(c); }); // so a slow mail check never holds up a save
            }
        }

        void Answer(HttpListenerContext c)
        {
            try { Handle(c); }
            catch (Exception e)
            {
                try { Send(c, e is UnreadableException ? 422 : 500, "text/plain", Encoding.UTF8.GetBytes(e.Message)); }
                catch (Exception) { } // the window went away before the answer
            }
        }

        static string Str(Dictionary<string, object> d, string k) { object v; return d.TryGetValue(k, out v) && v is string ? (string)v : ""; }

        void Dates(HttpListenerContext c, string m, string body)
        {
            string error = "";
            if (m == "POST")
            {
                var d = Due.Parse(body) as Dictionary<string, object>;
                if (d == null) { Send(c, 400, "text/plain", new byte[0]); return; }
                switch (Str(d, "do"))
                {
                    case "connect": error = diary.Connect(Str(d, "link")); break;
                    case "disconnect": diary.Disconnect(); break;
                    case "check": diary.Check(); break;
                    case "link": Uri go; if (OpenLink != null && Uri.TryCreate(Str(d, "link"), UriKind.Absolute, out go) && go.Scheme == "https") OpenLink(go.AbsoluteUri); else error = "That link could not be opened."; break;
                    case "new": string cal = Calendar(Str(d, "date"), Str(d, "time"), Str(d, "ref"), Due.Surname(Str(d, "worker")), Str(d, "mins"), Str(d, "link")); if (cal != null && OpenLink != null) OpenLink(cal); else error = "Set the interview date first."; break;
                    default: Send(c, 400, "text/plain", new byte[0]); return;
                }
            }
            else if (m != "GET") { Send(c, 405, "text/plain", new byte[0]); return; }
            if (error != "") Send(c, 409, "text/plain; charset=utf-8", Encoding.UTF8.GetBytes(error));
            else Send(c, 200, "application/json; charset=utf-8", Encoding.UTF8.GetBytes(diary.Json()));
        }

        /// A filled-in new event to check and save. It carries the worker's surname and the case number only. An event with no time is all day.
        public static string Calendar(string date, string time, string reference, string surname, string mins = "", string link = "")
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture; DateTime at; bool timed = time != ""; int len;
            if (!DateTime.TryParseExact(date + (timed ? " " + time : ""), timed ? "yyyy-MM-dd HH:mm" : "yyyy-MM-dd", inv, System.Globalization.DateTimeStyles.None, out at)) return null;
            string f = timed ? "yyyyMMdd'T'HHmmss" : "yyyyMMdd"; DateTime end = timed ? at.AddMinutes(int.TryParse(mins, out len) && len > 0 && len <= 600 ? len : 60) : at.AddDays(1);
            return "https://calendar.google.com/calendar/render?action=TEMPLATE&text=" + Uri.EscapeDataString("Interview" + (surname == "" ? "" : " " + surname) + (reference == "" ? "" : " (" + reference + ")")) +
                "&dates=" + at.ToString(f, inv) + "/" + end.ToString(f, inv) + (timed ? "&ctz=Australia%2FBrisbane" : "") + (link.StartsWith("https://") ? "&details=" + Uri.EscapeDataString("Join: " + link) : "");
        }

        string Cases() { try { return store.Read(); } catch (UnreadableException) { return ""; } }

        /// Shows "Save as" starting in a folder, and returns where the person chose, or "".
        public Func<string, string, string> AskWhere;

        void Mail(HttpListenerContext c, string m, string body)
        {
            string error = "";
            if (m == "POST")
            {
                var d = Due.Parse(body) as Dictionary<string, object>;
                if (d == null) { Send(c, 400, "text/plain", new byte[0]); return; }
                string what = Str(d, "do");
                if (what == "message" || what == "peek" || what == "keep" || what == "keepas") // one email, and only when the person asks for it. What it says stays between Outlook and this page
                {
                    try
                    {
                        object back = what == "message" ? mail.Outlook.Message(Str(d, "id")) : what == "peek" ? mail.Outlook.Peek(Str(d, "id"), Due.L(d, "files")) : mail.Outlook.Keep(Str(d, "id"), Due.L(d, "files"), Str(d, "dir"), Str(d, "sub"), what == "keepas" ? AskWhere : null);
                        Send(c, 200, "application/json; charset=utf-8", Encoding.UTF8.GetBytes(new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(back)));
                    }
                    catch (IOException e) { Send(c, 409, "text/plain; charset=utf-8", Encoding.UTF8.GetBytes(e.Message)); }
                    catch (UnauthorizedAccessException) { Send(c, 409, "text/plain; charset=utf-8", Encoding.UTF8.GetBytes("Windows won't let Case Desk use that folder.")); }
                    return;
                }
                if (what == "invite" || what == "joined" || what == "meeting") // a meeting invitation, opened for the person to check and send. Case Desk never sends it
                {
                    try
                    {
                        object back = what == "invite" ? mail.Outlook.Invite(Str(d, "box"), Str(d, "to"), Due.L0(d, "cc"), Str(d, "subject"), Str(d, "at") + " " + Str(d, "time"), d.ContainsKey("mins") && d["mins"] is int ? (int)d["mins"] : 60, Str(d, "body")) : what == "meeting" ? mail.Outlook.Meeting(Str(d, "box"), Str(d, "subject"), Str(d, "at") + " " + Str(d, "time")) : mail.Outlook.Joined(Str(d, "box"), Str(d, "subject"), Str(d, "at") + " " + Str(d, "time"));
                        Send(c, 200, "application/json; charset=utf-8", Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(back)));
                    }
                    catch (IOException e) { Send(c, 409, "text/plain; charset=utf-8", Encoding.UTF8.GetBytes(e.Message)); }
                    return;
                }
                switch (what)
                {
                    case "connect": error = mail.Connect(Str(d, "user"), Str(d, "pass")); break;
                    case "disconnect": mail.Disconnect(Str(d, "user")); break;
                    case "find": mail.Outlook.Look(); break;
                    case "outlook":
                        object want; var use = new List<string>(); if (d.TryGetValue("use", out want) && want is System.Collections.IEnumerable) foreach (object a in (System.Collections.IEnumerable)want) if (a is string && ((string)a).Contains("@")) use.Add((string)a);
                        mail.Outlook.Use(use); if (use.Count > 0) mail.Outlook.Look(); break;
                    case "check": mail.Check(); break;
                    case "open": if (Str(d, "id").StartsWith("o:")) { if (!mail.Outlook.Show(Str(d, "id"))) error = "Outlook couldn't open that email. Check that Outlook is open. The email may have been moved."; break; }
                        string link = mail.Link(Str(d, "id")); if (link != null && OpenLink != null) OpenLink(link); else error = "That email is no longer in the recent list."; break;
                    default: Send(c, 400, "text/plain", new byte[0]); return;
                }
            }
            else if (m != "GET") { Send(c, 405, "text/plain", new byte[0]); return; }
            if (error != "") Send(c, 409, "text/plain; charset=utf-8", Encoding.UTF8.GetBytes(error));
            else Send(c, 200, "application/json; charset=utf-8", Encoding.UTF8.GetBytes(mail.Json(Cases())));
        }

        static bool Same(string a, string b)
        {
            if (a == null || a.Length != b.Length) return false;
            int d = 0; for (int i = 0; i < a.Length; i++) d |= a[i] ^ b[i];
            return d == 0;
        }

        static string Body(HttpListenerContext c, int max)
        {
            if (c.Request.ContentLength64 > max) throw new IOException("Too much to save at once.");
            using (var r = new StreamReader(c.Request.InputStream, new UTF8Encoding(false))) return r.ReadToEnd();
        }

        void Handle(HttpListenerContext c)
        {
            string path = c.Request.Url.AbsolutePath, m = c.Request.HttpMethod;
            if (path == "/" && m == "GET")
            {
                if (Same(c.Request.QueryString["k"], key)) Send(c, 200, "text/html; charset=utf-8", page);
                else Send(c, 403, "text/plain", Encoding.UTF8.GetBytes("Open Case Desk from its icon."));
                return;
            }
            if (path == "/redactor" && m == "GET" && hider != null)
            {
                if (Same(c.Request.QueryString["k"], key)) Send(c, 200, "text/html; charset=utf-8", hider, true); else Send(c, 403, "text/plain", new byte[0]);
                return;
            }
            if (path != "/files" && path != "/finder" && path != "/reader" && path != "/backup" && path != "/vibe" && path != "/state" && path != "/mail" && path != "/calendar" && path != "/update" && path != "/folders" && path != "/claude") { Send(c, 404, "text/plain", new byte[0]); return; }
            if (!Same(c.Request.Headers["X-Key"], key)) { Send(c, 403, "text/plain", new byte[0]); return; }
            Interlocked.Exchange(ref heard, DateTime.UtcNow.Ticks);
            if (path == "/update")
            {
                if (m == "POST")
                {
                    string sent = Body(c, MaxBody);
                    try
                    {
                        if (sent != "check" && Vibe != null && Vibe.Busy) throw new UpdateException("Case Desk is transcribing a recording. Update once that has finished.");
                        if (sent != "check" && Safe != null && Safe.Busy) throw new UpdateException("Case Desk is working on a backup. Update once that has finished.");
                        if (sent == "check") { string why = updater.Look(true); if (why != "") throw new UpdateException("Could not reach the updates page. Check the internet connection and try again. (" + why + ")"); }
                        else { string v = sent == "latest" ? updater.InstallLatest() : updater.Install(sent); Send(c, 200, "application/json; charset=utf-8", Encoding.UTF8.GetBytes("{\"installed\":\"" + v + "\"}")); return; }
                    }
                    catch (UpdateException e) { Send(c, 409, "text/plain; charset=utf-8", Encoding.UTF8.GetBytes(e.Message)); return; }
                }
                Send(c, 200, "application/json; charset=utf-8", Encoding.UTF8.GetBytes(updater.Json())); return;
            }
            if (path == "/finder" && finder != null || path == "/reader" && Reader != null)
            {
                Finder pack = path == "/reader" ? Reader : finder;
                if (c.Request.QueryString["data"] == "1") { if (!pack.Ready) { Send(c, 409, "text/plain", new byte[0]); return; } c.Response.ContentType = "application/octet-stream"; c.Response.Headers["Cache-Control"] = "no-store"; pack.Pour(c.Response); return; }
                if (m == "POST") pack.Get();
                Send(c, 200, "application/json; charset=utf-8", Encoding.UTF8.GetBytes(pack.Json())); return;
            }
            if (path == "/vibe" && Vibe != null)
            {
                if (m != "POST") { Send(c, 405, "text/plain", new byte[0]); return; }
                try
                {
                    var o = Due.Parse(Body(c, 20000)) as Dictionary<string, object>; if (o == null) { Send(c, 400, "text/plain", new byte[0]); return; }
                    Send(c, 200, "application/json; charset=utf-8", Encoding.UTF8.GetBytes(new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(Vibe.Do(o))));
                }
                catch (IOException e) { Send(c, 409, "text/plain; charset=utf-8", Encoding.UTF8.GetBytes(e.Message)); }
                return;
            }
            if (path == "/backup" && Safe != null)
            {
                if (m != "POST") { Send(c, 405, "text/plain", new byte[0]); return; }
                try
                {
                    var o = Due.Parse(Body(c, MaxBody)) as Dictionary<string, object>; if (o == null) { Send(c, 400, "text/plain", new byte[0]); return; }
                    Send(c, 200, "application/json; charset=utf-8", Encoding.UTF8.GetBytes(new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(Safe.Do(o))));
                }
                catch (IOException e) { Send(c, 409, "text/plain; charset=utf-8", Encoding.UTF8.GetBytes(e.Message)); }
                return;
            }
            if (path == "/files")
            {
                if (m != "POST") { Send(c, 405, "text/plain", new byte[0]); return; }
                try
                {
                    var o = Due.Parse(Body(c, MaxBody)) as Dictionary<string, object>; if (o == null) { Send(c, 400, "text/plain", new byte[0]); return; }
                    Send(c, 200, "application/json; charset=utf-8", Encoding.UTF8.GetBytes(new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(Files.Do(o, OpenFile))));
                }
                catch (IOException e) { Send(c, 409, "text/plain; charset=utf-8", Encoding.UTF8.GetBytes(e.Message)); }
                catch (UnauthorizedAccessException) { Send(c, 409, "text/plain; charset=utf-8", Encoding.UTF8.GetBytes("Windows would not let Case Desk do that in this folder.")); }
                return;
            }
            if (path == "/claude")
            {
                try
                {
                    if (m == "POST")
                    {
                        var o = Due.Parse(Body(c, MaxBody)) as Dictionary<string, object>; string what = o == null ? "" : Due.S(o, "do");
                        if (what == "move") { int stuck = Share.Move(Due.S(o, "to")); if (stuck > 0) c.Response.Headers["X-Stuck"] = stuck.ToString(); }
                        else if (what == "on") Share.On(); else if (what == "off") Share.Off(); else if (what == "jobs") Share.Jobs(Due.S(o, "text"));
                        else if (what == "open") { Share.On(); if (OpenFolder != null) OpenFolder(Share.Dir); }
                        else if (what == "used") { object n; var names = new List<string>(); if (o.TryGetValue("names", out n) && n is IEnumerable) foreach (object x in (IEnumerable)n) names.Add(x as string); Share.Used(names); }
                    }
                    Send(c, 200, "application/json; charset=utf-8", Encoding.UTF8.GetBytes(Share.Json()));
                }
                catch (IOException e) { Send(c, 409, "text/plain; charset=utf-8", Encoding.UTF8.GetBytes("Case Desk could not use the shared folder. " + e.Message)); }
                catch (UnauthorizedAccessException) { Send(c, 409, "text/plain; charset=utf-8", Encoding.UTF8.GetBytes("Windows would not let Case Desk use the folder " + Share.Dir + ".")); }
                return;
            }
            if (path == "/folders")
            {
                if (m != "POST") { Send(c, 405, "text/plain", new byte[0]); return; }
                string ask = Body(c, 2000).Trim();
                try
                {
                    if (ask.StartsWith("open:")) { string dir = Folders.Check(ask.Substring(5)); if (OpenFolder != null) OpenFolder(dir); Send(c, 200, "application/json", Encoding.UTF8.GetBytes("{}")); }
                    else Send(c, 200, "application/json; charset=utf-8", Encoding.UTF8.GetBytes(Folders.Json(ask)));
                }
                catch (IOException e) { Send(c, 409, "text/plain; charset=utf-8", Encoding.UTF8.GetBytes(e.Message)); }
                return;
            }
            if (path == "/calendar") { Dates(c, m, m == "POST" ? Body(c, 10000) : ""); return; }
            if (path == "/mail") { Mail(c, m, m == "POST" ? Body(c, 200000) : ""); return; }
            if (m == "GET") { string view = Interlocked.Exchange(ref wanted, ""); if (view != "") c.Response.Headers["X-View"] = view; string s = store.Read(); Send(c, 200, "application/json; charset=utf-8", Encoding.UTF8.GetBytes(s)); return; }
            if (m != "PUT") { Send(c, 405, "text/plain", new byte[0]); return; }
            string body = Body(c, MaxBody);
            if (!(Due.Parse(body) is Dictionary<string, object>)) { Send(c, 400, "text/plain", new byte[0]); return; }
            int rev; int.TryParse(c.Request.Headers["X-Rev"], out rev);
            bool ok = store.Write(body, rev, c.Request.Headers["X-Force"] == "1");
            Send(c, ok ? 200 : 409, "text/plain", new byte[0]);
        }

        void Send(HttpListenerContext c, int code, string type, byte[] body) { Send(c, code, type, body, false); }
        void Send(HttpListenerContext c, int code, string type, byte[] body, bool inside)
        {
            var r = c.Response;
            r.StatusCode = code; r.ContentType = type; r.ContentLength64 = body.Length;
            r.Headers["Cache-Control"] = "no-store"; r.Headers["X-Rev"] = store.Rev.ToString();
            r.Headers["X-Content-Type-Options"] = "nosniff"; r.Headers["Referrer-Policy"] = "no-referrer"; r.Headers["X-Frame-Options"] = inside ? "SAMEORIGIN" : "DENY";
            r.OutputStream.Write(body, 0, body.Length); r.Close();
        }

        public void Dispose() { try { http.Close(); } catch (ObjectDisposedException) { } }
    }

    /// Works out what needs a reminder. The same rules as the circles on the page.
    public class Due
    {
        public List<string> Chase = new List<string>(), Tasks = new List<string>(), Interviews = new List<string>(), Deadlines = new List<string>();
        readonly Dictionary<string, string> who = new Dictionary<string, string>(); // task or case id -> the worker's surname
        /// "Voss, Priya" and "Priya Voss" both give Voss; "Ana van der Berg" gives van der Berg.
        public static string Surname(string name)
        {
            name = System.Text.RegularExpressions.Regex.Replace(name.Trim(), @"\s+", " "); int comma = name.IndexOf(',');
            if (comma > 0) return name.Substring(0, comma).Trim();
            return System.Text.RegularExpressions.Regex.Match(name, @"(?:(?<= )(?:van|von|der|den|de|di|da|del|la|le|al|el|bin|st\.?) )*[^ ]*$", System.Text.RegularExpressions.RegexOptions.IgnoreCase).Value;
        }
        /// Surnames for a pop-up: " (Voss, Aling)", each once and no more than three.
        public static string Names(IEnumerable<string> all)
        {
            var one = new List<string>(); foreach (string s in all) if (s != "" && !one.Contains(s)) one.Add(s.Length > 24 ? s.Substring(0, 24) : s);
            if (one.Count == 0) return "";
            return " (" + string.Join(", ", one.GetRange(0, Math.Min(3, one.Count)).ToArray()) + (one.Count > 3 ? " and " + (one.Count - 3) + " more" : "") + ")";
        }
        string Of(List<string> ids) { return Names(ids.ConvertAll(id => { string s; return who.TryGetValue(id, out s) ? s : ""; })); }
        public int Count { get { return Chase.Count + Tasks.Count + Interviews.Count + Deadlines.Count; } }

        public static object Parse(string json)
        {
            try { return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(json); }
            catch (ArgumentException) { return null; }
            catch (InvalidOperationException) { return null; }
        }

        internal static string S(Dictionary<string, object> d, string k) { object v; return d.TryGetValue(k, out v) && v is string ? (string)v : ""; }
        internal static List<Dictionary<string, object>> L(Dictionary<string, object> d, string k)
        {
            var o = new List<Dictionary<string, object>>(); object v;
            if (d.TryGetValue(k, out v) && v is IEnumerable && !(v is string))
                foreach (object x in (IEnumerable)v) { var e = x as Dictionary<string, object>; if (e != null) o.Add(e); }
            return o;
        }
        static bool Reached(string date, string limit) { return date.Length == 10 && string.CompareOrdinal(date, limit) <= 0; }

        public static Due Find(string json, DateTime now)
        {
            var due = new Due(); var root = Parse(json) as Dictionary<string, object>;
            if (root == null) return due;
            string today = now.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
            string soon = now.AddDays(2).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
            var live = new HashSet<string>();
            foreach (var c in L(root, "cases"))
            {
                object sample; c.TryGetValue("sample", out sample);
                if (S(c, "closed") != "" || (sample is bool && (bool)sample)) continue;
                live.Add(S(c, "id")); due.who[S(c, "id")] = Surname(S(c, "worker"));
                if (Reached(S(c, "due"), soon)) due.Deadlines.Add(S(c, "id"));
            }
            var items = L(root, "items"); var open = new HashSet<string>();
            var interviewing = new HashSet<string>();
            foreach (var v in L(root, "ivs")) { object st; v.TryGetValue("state", out st); if (!(st is int && (int)st == 3)) interviewing.Add(S(v, "caseId")); }
            foreach (var i in items) if (S(i, "done") == "") open.Add(S(i, "id"));
            var held = Held(root);
            foreach (var i in items)
            {
                object all; i.TryGetValue("allIv", out all);
                if (all is bool && (bool)all && interviewing.Contains(S(i, "caseId"))) continue;
                if (S(i, "done") != "" || !live.Contains(S(i, "caseId")) || (S(i, "after") != "" && open.Contains(S(i, "after")))) continue;
                if (Paused(i, held)) continue;
                string name; if (due.who.TryGetValue(S(i, "caseId"), out name)) due.who[S(i, "id")] = name;
                if (S(i, "who") == "other") { if (Reached(S(i, "chaseOn"), today)) due.Chase.Add(S(i, "id")); }
                else if (S(i, "k") == "int" && S(i, "due") == today) due.Interviews.Add(S(i, "id"));
                else if (Reached(S(i, "due"), today)) due.Tasks.Add(S(i, "id"));
            }
            return due;
        }

        /// A list of plain words in what the page sent.
        public static List<string> L0(Dictionary<string, object> d, string k)
        {
            object v; var list = new List<string>(); if (d.TryGetValue(k, out v) && v is System.Collections.IEnumerable && !(v is string)) foreach (object x in (System.Collections.IEnumerable)v) if (x is string) list.Add((string)x); return list;
        }

        /// People on hold, as the page keeps them: each interview of theirs, and "case|role" for the jobs that go with a role.
        static HashSet<string> Held(Dictionary<string, object> root)
        {
            var all = new Dictionary<string, Dictionary<string, object>>(); var held = new HashSet<string>(); object h;
            foreach (var v in L(root, "ivs")) all[S(v, "id")] = v;
            foreach (var v in all.Values)
            {
                var top = v; for (int n = 0; n < 50 && all.ContainsKey(S(top, "from")); n++) top = all[S(top, "from")];
                if (!top.TryGetValue("hold", out h) || !(h is Dictionary<string, object>)) continue;
                held.Add(S(v, "id")); if (top == v) held.Add(S(v, "caseId") + "|" + S(v, "role"));
            }
            return held;
        }
        static bool Paused(Dictionary<string, object> i, HashSet<string> held)
        {
            string k = S(i, "k"), role = k == "wem" || k == "owrk" || k == "sol1" || k == "sol2" ? "wrk" : k == "eem" || k == "orep" ? "rep" : "";
            if (k == "htell" || k == "hchk" || k == "copy" || k == "sclient") return false;
            return S(i, "iv") != "" ? held.Contains(S(i, "iv")) : role != "" && held.Contains(S(i, "caseId") + "|" + role);
        }

        public void Skip(ICollection<string> seen)
        {
            Chase.RemoveAll(seen.Contains); Tasks.RemoveAll(seen.Contains); Interviews.RemoveAll(seen.Contains); Deadlines.RemoveAll(seen.Contains);
        }
        /// Interviews that start within the next 20 minutes: what was not mentioned yet, as one line, or "".
        public static string Soon(string json, DateTime now, ICollection<string> seen)
        {
            var root = Parse(json) as Dictionary<string, object>; if (root == null) return "";
            var inv = System.Globalization.CultureInfo.InvariantCulture; var names = new Dictionary<string, string>(); var vic = new HashSet<string>(); bool ipd = false; var held = Held(root); var said = new List<string>();
            foreach (var c in L(root, "cases")) { object x; if (S(c, "closed") == "" && !(c.TryGetValue("sample", out x) && x is bool && (bool)x)) { names[S(c, "id")] = Surname(S(c, "worker")); if (S(c, "state") == "VIC") vic.Add(S(c, "id")); } }
            foreach (var v in L(root, "ivs"))
            {
                DateTime at; string name; object st;
                if (!names.TryGetValue(S(v, "caseId"), out name) || (v.TryGetValue("state", out st) && st is int && (int)st == 3) || held.Contains(S(v, "id"))) continue;
                if (!DateTime.TryParseExact(S(v, "at") + " " + S(v, "time"), "yyyy-MM-dd HH:mm", inv, System.Globalization.DateTimeStyles.None, out at) || at < now || at > now.AddMinutes(20)) continue;
                string key = S(v, "id") + "@" + S(v, "time"); if (seen.Contains(key)) continue;
                object prep, back, follow; var ready = v.TryGetValue("prep", out prep) ? prep as Dictionary<string, object> : null;
                if (vic.Contains(S(v, "caseId")) && S(v, "ipdgo") == "" && !(v.TryGetValue("follow", out follow) && follow is bool && (bool)follow) && !(ready != null && ready.TryGetValue("ipd", out back) && back is bool && (bool)back)) ipd = true;
                seen.Add(key); said.Add((S(v, "how") == "phone" ? "Phone interview at " : S(v, "how") == "video" ? "Video interview at " : S(v, "how") == "person" ? "In-person interview at " : "Interview at ") + at.ToString("h:mm tt", inv).ToLowerInvariant() + Names(new[] { name }));
            }
            return said.Count == 0 ? "" : string.Join(", ", said.ToArray()) + ". " + (ipd ? "The signed IPD isn't back yet. " : "") + "Click here for the number or meeting link.";
        }

        /// A work timer that has been running for 2 hours or more, mentioned every 2 hours, or "".
        public static string Left(string json, DateTime utc, ICollection<string> seen)
        {
            var root = Parse(json) as Dictionary<string, object>; object o, p, s, h; if (root == null || !root.TryGetValue("timer", out o)) return "";
            var t = o as Dictionary<string, object>; if (t == null || (t.TryGetValue("paused", out p) && p is bool && (bool)p) || !t.TryGetValue("start", out s) || !t.TryGetValue("held", out h)) return "";
            double ran; try { ran = (utc - new DateTime(1970, 1, 1)).TotalMinutes + (Convert.ToDouble(h) - Convert.ToDouble(s)) / 60000; } catch (InvalidCastException) { return ""; }
            int two = (int)(ran / 120); if (two < 1) return "";
            string key = "timer@" + s + "@" + two; if (seen.Contains(key)) return ""; seen.Add(key);
            string name = ""; foreach (var c in L(root, "cases")) if (S(c, "id") == S(t, "caseId")) name = Surname(S(c, "worker"));
            return "The timer has been running for " + (int)(ran / 60) + " hours" + Names(new[] { name }) + ". Is that right?";
        }

        static string N(int n, string one, string many) { return n + " " + (n == 1 ? one : many); }
        /// Counts and the workers' surnames only: anyone near the screen can read it.
        public string Text()
        {
            var p = new List<string>();
            if (Interviews.Count > 0) p.Add(N(Interviews.Count, "interview", "interviews") + " today" + Of(Interviews));
            if (Chase.Count > 0) p.Add(N(Chase.Count, "person", "people") + " to chase" + Of(Chase));
            if (Tasks.Count > 0) p.Add(N(Tasks.Count, "task", "tasks") + " due" + Of(Tasks));
            if (Deadlines.Count > 0) p.Add(N(Deadlines.Count, "final deadline", "final deadlines") + " close or overdue" + Of(Deadlines));
            return string.Join(", ", p.ToArray()) + ".";
        }
    }

    /// The folder shared with Claude, when that is turned on: jobs.txt goes out with no names, and update*.txt comes back.
    /// Nothing in an update is acted on here. The page reads it, and keeps back anything only the person can say yes to.
    public static class Share
    {
        const int MaxFile = 100000;
        public const string Name = "Case Desk and Claude";
        public static string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), Name);
        static string choice = "", own = ""; static readonly object gate = new object();

        /// The folder someone chose is kept beside the cases, so an update or a restart doesn't change it.
        public static void Load(string data)
        {
            own = Path.GetFullPath(data); choice = Path.Combine(data, "claude-folder.txt");
            try { if (File.Exists(choice)) { string d = File.ReadAllText(choice).Trim(); if (d != "" && Path.IsPathRooted(d)) Dir = Path.GetFullPath(d); } }
            catch (IOException) { } catch (ArgumentException) { } catch (NotSupportedException) { } catch (UnauthorizedAccessException) { }
        }

        public static bool Within(string dir, string root) { return (dir.TrimEnd('\\', '/') + Path.DirectorySeparatorChar).StartsWith(root.TrimEnd('\\', '/') + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase); }
        public static bool Same(string dir) { return Within(dir, Dir) && Within(Dir, dir); }

        /// Moves the shared folder. Claude can see everything in it, so a folder that already holds other things is never used itself: a new one is made inside it.
        /// Returns how many files could not be moved because something had them open. Nothing is ever overwritten.
        public static int Move(string to)
        {
            to = (to ?? "").Trim().Trim('"').Trim();
            if (to == "" || to.StartsWith("\\\\") || to.StartsWith("//") || to.IndexOfAny(Path.GetInvalidPathChars()) >= 0 || !Path.IsPathRooted(to)) throw new IOException("Type the whole folder address, such as C:\\PIWORK\\" + Name + ".");
            try { to = Path.GetFullPath(to); } catch (ArgumentException) { throw new IOException("That folder address isn't one Windows can use."); } catch (NotSupportedException) { throw new IOException("That folder address isn't one Windows can use."); }
            lock (gate)
            {
                if (Same(to)) return 0;
                if (Directory.Exists(to) && !string.Equals(Path.GetFileName(to.TrimEnd('\\', '/')), Name, StringComparison.OrdinalIgnoreCase) && Directory.GetFileSystemEntries(to).Length > 0) to = Path.Combine(to, Name);
                if (Same(to)) return 0;
                if (File.Exists(to)) throw new IOException("There is already a file with that name.");
                if (Within(to, Dir) || Within(Dir, to)) throw new IOException("Choose a folder that isn't inside the one it's in now, or around it.");
                if (own != "" && (Within(to, own) || Within(own, to))) throw new IOException("That is where Case Desk keeps its own files. Choose another folder.");
                string up = Path.GetDirectoryName(to);
                if (up == null || !Directory.Exists(up)) throw new IOException("There is no folder called " + up + " on this computer.");
                string old = Dir;
                try
                {
                    Directory.CreateDirectory(to); string test = Path.Combine(to, Guid.NewGuid().ToString("N") + ".tmp"); File.WriteAllText(test, ""); File.Delete(test);
                    if (choice != "") File.WriteAllText(choice, to, new UTF8Encoding(false));
                }
                catch (UnauthorizedAccessException) { throw new IOException("Windows would not let Case Desk use " + to + "."); }
                Dir = to;
                if (!Directory.Exists(old)) return 0;
                try { File.Delete(Path.Combine(old, "jobs.txt")); } catch (IOException) { } catch (UnauthorizedAccessException) { } // written fresh in the new place
                return Across(new DirectoryInfo(old), to);
            }
        }

        static int Across(DirectoryInfo from, string to)
        {
            int stuck = 0; Directory.CreateDirectory(to);
            foreach (var f in from.GetFiles())
            {
                string name = Path.GetFileNameWithoutExtension(f.Name), at = Path.Combine(to, f.Name);
                for (int n = 2; File.Exists(at) || Directory.Exists(at); n++) at = Path.Combine(to, name + " (" + n + ")" + f.Extension);
                try { File.Move(f.FullName, at); } catch (IOException) { stuck++; } catch (UnauthorizedAccessException) { stuck++; }
            }
            foreach (var d in from.GetDirectories())
            {
                if ((d.Attributes & FileAttributes.ReparsePoint) != 0) { stuck++; continue; }
                try { stuck += Across(d, Path.Combine(to, d.Name)); } catch (IOException) { stuck++; } catch (UnauthorizedAccessException) { stuck++; }
            }
            try { if (from.GetFileSystemInfos().Length == 0) from.Delete(); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            return stuck;
        }

        public static string Outbox { get { return Path.Combine(Dir, "To file"); } }
        public static string Scripts { get { return Path.Combine(Dir, "Transcripts"); } }
        public static string Claims { get { return Path.Combine(Dir, "Claim files"); } }
        public static string Plain { get { return Path.Combine(Dir, "Files for Claude"); } } // copies someone has said don't need redacting
        public static string Kind(string k) { return k == "claim" ? Claims : k == "plain" ? Plain : Scripts; }
        public static string Kept { get { return own == "" ? Path.Combine(Path.GetTempPath(), "Case Desk transcripts") : Path.Combine(own, "old redacted transcripts"); } }
        public static void On() { Directory.CreateDirectory(Dir); Directory.CreateDirectory(Outbox); Directory.CreateDirectory(Scripts); }
        /// Files Claude has saved to be put away in a case folder, once they have finished being written.
        public static List<FileInfo> ToFile()
        {
            var list = new List<FileInfo>(); if (Directory.Exists(Outbox)) Gather(new DirectoryInfo(Outbox), 5, list); return list;
        }
        static void Gather(DirectoryInfo at, int deep, List<FileInfo> list)
        {
            try
            {
                foreach (var f in at.GetFiles()) if (list.Count < 200 && !f.Name.StartsWith("~$") && !f.Name.StartsWith(".") && (f.Attributes & (FileAttributes.Hidden | FileAttributes.ReparsePoint)) == 0 && DateTime.UtcNow - f.LastWriteTimeUtc > TimeSpan.FromSeconds(2)) list.Add(f);
                if (deep > 1) foreach (var d in at.GetDirectories()) if ((d.Attributes & FileAttributes.ReparsePoint) == 0) Gather(d, deep - 1, list);
            }
            catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
        public static void Off() { File.Delete(Path.Combine(Dir, "jobs.txt")); }
        public static void Jobs(string text)
        {
            lock (gate)
            {
                On(); string to = Path.Combine(Dir, "jobs.txt"), part = to + ".new";
                File.WriteAllText(part, text.Replace("\r\n", "\n").Replace("\n", "\r\n"), new UTF8Encoding(true));
                if (File.Exists(to)) File.Delete(to);
                File.Move(part, to);
            }
        }

        /// Updates that have finished being written, oldest first.
        public static List<FileInfo> Waiting()
        {
            var list = new List<FileInfo>(); if (!Directory.Exists(Dir)) return list;
            foreach (var f in new DirectoryInfo(Dir).GetFiles("update*"))
            {
                string ext = f.Extension.ToLowerInvariant();
                if ((ext == ".txt" || ext == ".md") && f.Length > 0 && f.Length <= MaxFile && (f.Attributes & FileAttributes.ReparsePoint) == 0 && DateTime.UtcNow - f.LastWriteTimeUtc > TimeSpan.FromSeconds(2)) list.Add(f);
            }
            list.Sort((a, b) => a.LastWriteTimeUtc.CompareTo(b.LastWriteTimeUtc)); return list;
        }

        public static string Json()
        {
            var files = new List<object>();
            foreach (var f in Waiting()) try { files.Add(new Dictionary<string, object> { { "name", f.Name }, { "text", File.ReadAllText(f.FullName) }, { "on", f.LastWriteTimeUtc.AddHours(10).ToString("yyyy-MM-dd") } }); } catch (IOException) { } // still being written: next time
            return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(new Dictionary<string, object> { { "dir", Dir }, { "files", files }, { "put", ToFile().Count } });
        }

        /// Moves updates that have been dealt with into "used", so they are not offered again but can still be looked at.
        public static void Used(List<string> names)
        {
            string used = Path.Combine(Dir, "used"); Directory.CreateDirectory(used);
            foreach (var f in Waiting()) if (names.Contains(f.Name)) File.Move(f.FullName, Path.Combine(used, Brisbane.Now.ToString("yyyyMMdd-HHmmss-fff") + " " + f.Name));
            foreach (var f in new DirectoryInfo(used).GetFiles("*update*")) // Case Desk's own stamped copies, so the folder doesn't fill up with old tasks
                if (System.Text.RegularExpressions.Regex.IsMatch(f.Name, @"^\d{8}-\d{6}-\d{3} update") && DateTime.UtcNow - f.LastWriteTimeUtc > TimeSpan.FromDays(30)) try { f.Delete(); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }

        /// One line for a pop-up, or "" when there is nothing new.
        public static string News(ICollection<string> seen)
        {
            bool any = false;
            foreach (var f in Waiting()) { string k = "claude@" + f.Name + "@" + f.LastWriteTimeUtc.Ticks; if (!seen.Contains(k)) { seen.Add(k); any = true; } }
            bool put = false;
            foreach (var f in ToFile()) { string k = "file@" + f.FullName + "@" + f.LastWriteTimeUtc.Ticks; if (!seen.Contains(k)) { seen.Add(k); put = true; } }
            return any && put ? "Claude has sent an update and finished a file. Open Case Desk to see them." : any ? "Claude has sent an update. Open Case Desk to see it." : put ? "Claude has finished a file. Open Case Desk to check it." : "";
        }
    }

    /// Lists folder names, three levels down, so cases can be added from them. It never opens, changes or copies a file.
    public static class Folders
    {
        const int Most = 5000;

        public static string Check(string root)
        {
            root = root.Trim('"');
            if (root.StartsWith("\\\\") || root.StartsWith("//") || root.IndexOfAny(Path.GetInvalidPathChars()) >= 0 || !Path.IsPathRooted(root)) throw new IOException("Type the whole folder address, such as C:\\PIWORK.");
            if (!Directory.Exists(root)) throw new IOException("There is no folder called " + root + " on this computer.");
            return Path.GetFullPath(root);
        }

        public static string Json(string root)
        {
            root = Check(root);
            int left = Most;
            var list = Inside(new DirectoryInfo(root), 3, ref left);
            return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(new Dictionary<string, object> { { "folders", list }, { "cut", left <= 0 } });
        }

        static List<object> Inside(DirectoryInfo at, int deep, ref int left)
        {
            var list = new List<object>(); DirectoryInfo[] all;
            try { all = at.GetDirectories(); } catch (UnauthorizedAccessException) { return list; } catch (IOException) { return list; }
            Array.Sort(all, (a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase));
            foreach (var d in all)
            {
                if ((d.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0) continue;
                if (Share.Same(d.FullName) || string.Equals(d.Name, Share.Name, StringComparison.OrdinalIgnoreCase)) continue; // shared with Claude, not a case
                if (--left < 0) break;
                list.Add(new Dictionary<string, object> { { "name", d.Name }, { "in", deep > 1 ? Inside(d, deep - 1, ref left) : new List<object>() } });
            }
            return list;
        }
    }
}
