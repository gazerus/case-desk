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
using System.Threading;
using System.Web.Script.Serialization;

namespace CaseDesk
{
    public class UnreadableException : Exception { public UnreadableException(Exception e) : base("The case file could not be read.", e) { } }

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
                    File.Copy(file, Path.Combine(dir, "unreadable-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + ".dat"));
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
            string copy = Path.Combine(dir, "day-" + DateTime.Now.ToString("yyyyMMdd") + ".dat");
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
        readonly Mailbox mail; readonly Diary diary; readonly Updater updater; public Action<string> OpenLink;
        string wanted = ""; long heard;
        /// Asks the open window to show a screen when it next comes to the front.
        public void Want(string view) { Interlocked.Exchange(ref wanted, view); }
        /// True if a window has been in touch lately, so there is one to bring forward.
        public bool HasWindow { get { return DateTime.UtcNow.Ticks - Interlocked.Read(ref heard) < TimeSpan.FromSeconds(90).Ticks; } }
        public string Url { get; private set; }

        public Server(Store s, Mailbox box, Diary days, Updater up, byte[] html)
        {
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
                    case "new": string cal = Calendar(Str(d, "date"), Str(d, "time"), Str(d, "ref")); if (cal != null && OpenLink != null) OpenLink(cal); else error = "Set the interview date first."; break;
                    default: Send(c, 400, "text/plain", new byte[0]); return;
                }
            }
            else if (m != "GET") { Send(c, 405, "text/plain", new byte[0]); return; }
            if (error != "") Send(c, 409, "text/plain; charset=utf-8", Encoding.UTF8.GetBytes(error));
            else Send(c, 200, "application/json; charset=utf-8", Encoding.UTF8.GetBytes(diary.Json()));
        }

        /// A filled-in new event to check and save. It carries the case number only. An event with no time is all day.
        public static string Calendar(string date, string time, string reference)
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture; DateTime at; bool timed = time != "";
            if (!DateTime.TryParseExact(date + (timed ? " " + time : ""), timed ? "yyyy-MM-dd HH:mm" : "yyyy-MM-dd", inv, System.Globalization.DateTimeStyles.None, out at)) return null;
            string f = timed ? "yyyyMMdd'T'HHmmss" : "yyyyMMdd"; DateTime end = timed ? at.AddHours(1) : at.AddDays(1);
            return "https://calendar.google.com/calendar/render?action=TEMPLATE&text=" + Uri.EscapeDataString("Interview" + (reference == "" ? "" : " (" + reference + ")")) +
                "&dates=" + at.ToString(f, inv) + "/" + end.ToString(f, inv);
        }

        string Cases() { try { return store.Read(); } catch (UnreadableException) { return ""; } }

        void Mail(HttpListenerContext c, string m, string body)
        {
            string error = "";
            if (m == "POST")
            {
                var d = Due.Parse(body) as Dictionary<string, object>;
                if (d == null) { Send(c, 400, "text/plain", new byte[0]); return; }
                switch (Str(d, "do"))
                {
                    case "connect": error = mail.Connect(Str(d, "user"), Str(d, "pass")); break;
                    case "disconnect": mail.Disconnect(); break;
                    case "check": mail.Check(); break;
                    case "open": string link = mail.Link(Str(d, "id")); if (link != null && OpenLink != null) OpenLink(link); else error = "That email is no longer in the recent list."; break;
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
            if (path != "/state" && path != "/mail" && path != "/calendar" && path != "/update") { Send(c, 404, "text/plain", new byte[0]); return; }
            if (!Same(c.Request.Headers["X-Key"], key)) { Send(c, 403, "text/plain", new byte[0]); return; }
            Interlocked.Exchange(ref heard, DateTime.UtcNow.Ticks);
            if (path == "/update")
            {
                if (m == "POST")
                {
                    string sent = Body(c, MaxBody);
                    try
                    {
                        if (sent == "check") { if (!updater.Look(true)) throw new UpdateException("Could not check for updates. Check the internet connection and try again later."); }
                        else { string v = sent == "latest" ? updater.InstallLatest() : updater.Install(sent); Send(c, 200, "application/json; charset=utf-8", Encoding.UTF8.GetBytes("{\"installed\":\"" + v + "\"}")); return; }
                    }
                    catch (UpdateException e) { Send(c, 409, "text/plain; charset=utf-8", Encoding.UTF8.GetBytes(e.Message)); return; }
                }
                Send(c, 200, "application/json; charset=utf-8", Encoding.UTF8.GetBytes(updater.Json())); return;
            }
            if (path == "/calendar") { Dates(c, m, m == "POST" ? Body(c, 10000) : ""); return; }
            if (path == "/mail") { Mail(c, m, m == "POST" ? Body(c, 10000) : ""); return; }
            if (m == "GET") { string view = Interlocked.Exchange(ref wanted, ""); if (view != "") c.Response.Headers["X-View"] = view; string s = store.Read(); Send(c, 200, "application/json; charset=utf-8", Encoding.UTF8.GetBytes(s)); return; }
            if (m != "PUT") { Send(c, 405, "text/plain", new byte[0]); return; }
            string body = Body(c, MaxBody);
            if (!(Due.Parse(body) is Dictionary<string, object>)) { Send(c, 400, "text/plain", new byte[0]); return; }
            int rev; int.TryParse(c.Request.Headers["X-Rev"], out rev);
            bool ok = store.Write(body, rev, c.Request.Headers["X-Force"] == "1");
            Send(c, ok ? 200 : 409, "text/plain", new byte[0]);
        }

        void Send(HttpListenerContext c, int code, string type, byte[] body)
        {
            var r = c.Response;
            r.StatusCode = code; r.ContentType = type; r.ContentLength64 = body.Length;
            r.Headers["Cache-Control"] = "no-store"; r.Headers["X-Rev"] = store.Rev.ToString();
            r.Headers["X-Content-Type-Options"] = "nosniff"; r.Headers["Referrer-Policy"] = "no-referrer"; r.Headers["X-Frame-Options"] = "DENY";
            r.OutputStream.Write(body, 0, body.Length); r.Close();
        }

        public void Dispose() { try { http.Close(); } catch (ObjectDisposedException) { } }
    }

    /// Works out what needs a reminder. The same rules as the circles on the page.
    public class Due
    {
        public List<string> Chase = new List<string>(), Tasks = new List<string>(), Interviews = new List<string>(), Deadlines = new List<string>();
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
                live.Add(S(c, "id"));
                if (Reached(S(c, "due"), soon)) due.Deadlines.Add(S(c, "id"));
            }
            var items = L(root, "items"); var open = new HashSet<string>();
            var interviewing = new HashSet<string>();
            foreach (var v in L(root, "ivs")) { object st; v.TryGetValue("state", out st); if (!(st is int && (int)st == 3)) interviewing.Add(S(v, "caseId")); }
            foreach (var i in items) if (S(i, "done") == "") open.Add(S(i, "id"));
            foreach (var i in items)
            {
                object all; i.TryGetValue("allIv", out all);
                if (all is bool && (bool)all && interviewing.Contains(S(i, "caseId"))) continue;
                if (S(i, "done") != "" || !live.Contains(S(i, "caseId")) || (S(i, "after") != "" && open.Contains(S(i, "after")))) continue;
                if (S(i, "who") == "other") { if (Reached(S(i, "chaseOn"), today)) due.Chase.Add(S(i, "id")); }
                else if (S(i, "k") == "int" && S(i, "due") == today) due.Interviews.Add(S(i, "id"));
                else if (Reached(S(i, "due"), today)) due.Tasks.Add(S(i, "id"));
            }
            return due;
        }

        public void Skip(ICollection<string> seen)
        {
            Chase.RemoveAll(seen.Contains); Tasks.RemoveAll(seen.Contains); Interviews.RemoveAll(seen.Contains); Deadlines.RemoveAll(seen.Contains);
        }
        static string N(int n, string one, string many) { return n + " " + (n == 1 ? one : many); }
        /// Counts only, so nothing private shows on the screen.
        public string Text()
        {
            var p = new List<string>();
            if (Interviews.Count > 0) p.Add(N(Interviews.Count, "interview", "interviews") + " today");
            if (Chase.Count > 0) p.Add(N(Chase.Count, "person", "people") + " to chase");
            if (Tasks.Count > 0) p.Add(N(Tasks.Count, "task", "tasks") + " due");
            if (Deadlines.Count > 0) p.Add(N(Deadlines.Count, "final deadline", "final deadlines") + " close or overdue");
            return string.Join(", ", p.ToArray()) + ".";
        }
    }
}
