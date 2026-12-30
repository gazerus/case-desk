// Case Desk mail check: looks at the inbox over IMAP, read-only, and fetches who, what and when. Never the message text.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace CaseDesk
{
    public class SignInException : Exception { public SignInException(string m) : base(m) { } }

    public class Message
    {
        public string id, address, name, subject, date, time; // date yyyy-MM-dd and time HH:mm, both local
        public bool unread;
        // Filled in by Sorter. about: the case it belongs to, or "". known: from someone on a case. replies: tasks waiting on this sender.
        public string about = ""; public bool known; public List<string> replies = new List<string>();
        [ScriptIgnore] public bool Matters { get { return about != "" || known; } }
        [ScriptIgnore] public string messageId;
    }

    /// One short visit to the mailbox.
    public class Imap : IDisposable
    {
        const int Wait = 20000, MaxLiteral = 1024 * 1024;
        readonly TcpClient tcp = new TcpClient(); readonly Stream net; int tag;

        public Imap(string host, int port, RemoteCertificateValidationCallback check)
        {
            var c = tcp.BeginConnect(host, port, null, null);
            if (!c.AsyncWaitHandle.WaitOne(Wait)) { tcp.Close(); throw new IOException("No answer from " + host); }
            tcp.EndConnect(c); tcp.ReceiveTimeout = tcp.SendTimeout = Wait;
            var ssl = new SslStream(tcp.GetStream(), false, check); // null means Windows checks the certificate
            ssl.ReadTimeout = ssl.WriteTimeout = Wait;
            ssl.AuthenticateAsClient(host, null, SslProtocols.Tls12, true);
            net = new BufferedStream(ssl);
            if (!Line().StartsWith("* OK")) throw new IOException("The mail server is not ready.");
        }

        string Line()
        {
            var b = new List<byte>(); int x;
            while ((x = net.ReadByte()) != '\n') { if (x < 0) throw new IOException("The mail server hung up."); if (b.Count > MaxLiteral) throw new IOException("Unexpected answer."); if (x != '\r') b.Add((byte)x); }
            return Encoding.UTF8.GetString(b.ToArray());
        }

        class Reply { public string Text = ""; public List<string> Blocks = new List<string>(); }

        List<Reply> Ask(string command)
        {
            string t = "a" + (++tag); byte[] w = Encoding.ASCII.GetBytes(t + " " + command + "\r\n");
            net.Write(w, 0, w.Length); net.Flush();
            var all = new List<Reply>();
            for (;;)
            {
                var r = new Reply();
                for (;;)
                {
                    string l = Line(); r.Text += l; var m = Regex.Match(l, @"\{(\d+)\}$");
                    if (!m.Success) break;
                    int n = int.Parse(m.Groups[1].Value); if (n > MaxLiteral) throw new IOException("Unexpected answer.");
                    byte[] b = new byte[n]; int got = 0;
                    while (got < n) { int k = net.Read(b, got, n - got); if (k <= 0) throw new IOException("The mail server hung up."); got += k; }
                    r.Blocks.Add(Encoding.UTF8.GetString(b));
                }
                if (r.Text.StartsWith(t + " "))
                {
                    string s = r.Text.Substring(t.Length + 1);
                    if (s.StartsWith("OK")) return all;
                    if (s.StartsWith("NO") && command.StartsWith("LOGIN") && !s.Contains("[UNAVAILABLE]")) throw new SignInException("Gmail did not accept that address and app password.");
                    throw new IOException("The mail server said: " + s);
                }
                all.Add(r);
            }
        }

        static string Quote(string s) { return "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\""; }

        public List<Message> Recent(string user, string pass, int days, int max)
        {
            Ask("LOGIN " + Quote(user) + " " + Quote(pass));
            string valid = "0";
            foreach (var r in Ask("EXAMINE INBOX")) { var m = Regex.Match(r.Text, @"\[UIDVALIDITY (\d+)\]"); if (m.Success) valid = m.Groups[1].Value; } // EXAMINE opens it read-only
            var ids = new List<long>();
            foreach (var r in Ask("UID SEARCH SINCE " + Brisbane.Now.AddDays(-days).ToString("d-MMM-yyyy", CultureInfo.InvariantCulture)))
                if (r.Text.StartsWith("* SEARCH")) foreach (Match m in Regex.Matches(r.Text.Substring(8), @"\d+")) ids.Add(long.Parse(m.Value));
            ids.Sort(); if (ids.Count > max) ids.RemoveRange(0, ids.Count - max);
            var list = new List<Message>();
            if (ids.Count > 0)
                foreach (var r in Ask("UID FETCH " + string.Join(",", ids.ConvertAll(i => i.ToString()).ToArray()) + " (UID FLAGS INTERNALDATE BODY.PEEK[HEADER.FIELDS (FROM SUBJECT MESSAGE-ID)])"))
                {
                    var uid = Regex.Match(r.Text, @"\bUID (\d+)"); var at = Regex.Match(r.Text, "INTERNALDATE \"([^\"]+)\"");
                    if (!uid.Success || !at.Success || r.Blocks.Count == 0) continue;
                    DateTimeOffset when;
                    if (!DateTimeOffset.TryParseExact(Regex.Replace(at.Groups[1].Value.Trim(), @"([+-]\d\d)(\d\d)$", "$1:$2"), "d-MMM-yyyy HH:mm:ss zzz", CultureInfo.InvariantCulture, DateTimeStyles.None, out when)) continue;
                    var flags = Regex.Match(r.Text, @"FLAGS \(([^)]*)\)"); var h = Headers(r.Blocks[0]); DateTime local = when.UtcDateTime.AddHours(10);
                    var msg = new Message { id = valid + "-" + uid.Groups[1].Value, subject = Decode(h["subject"]), messageId = h["message-id"].Trim().Trim('<', '>'),
                        date = local.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), time = local.ToString("HH:mm", CultureInfo.InvariantCulture),
                        unread = flags.Value.IndexOf("\\Seen", StringComparison.OrdinalIgnoreCase) < 0 };
                    From(h["from"], msg); list.Add(msg);
                }
            list.Sort((a, b) => string.CompareOrdinal(b.date + b.time + b.id, a.date + a.time + a.id));
            try { Ask("LOGOUT"); } catch (IOException) { }
            return list;
        }

        static Dictionary<string, string> Headers(string block)
        {
            var d = new Dictionary<string, string> { { "from", "" }, { "subject", "" }, { "message-id", "" } };
            foreach (string l in Regex.Replace(block, @"\r?\n[ \t]+", " ").Split('\n'))
            {
                int c = l.IndexOf(':'); if (c < 1) continue;
                string k = l.Substring(0, c).Trim().ToLowerInvariant(); if (d.ContainsKey(k)) d[k] = l.Substring(c + 1).Trim();
            }
            return d;
        }

        static void From(string raw, Message m)
        {
            var a = Regex.Match(raw, @"<([^<>]*)>\s*$");
            m.address = (a.Success ? a.Groups[1].Value : raw).Trim().ToLowerInvariant();
            string n = a.Success ? raw.Substring(0, a.Index).Trim() : "";
            if (n.Length > 1 && n[0] == '"' && n[n.Length - 1] == '"') n = Regex.Replace(n.Substring(1, n.Length - 2), @"\\(.)", "$1");
            m.name = Decode(n); if (m.name == "") m.name = m.address;
        }

        public static string Decode(string s) // =?utf-8?B?...?= words in names and subjects
        {
            s = Regex.Replace(s, @"(\?=)\s+(=\?)", "$1$2");
            // neighbouring words may split one character between them, so join their bytes before decoding
            return Regex.Replace(s, @"(?:=\?[^?\s]+\?[bBqQ]\?[^?]*\?=)+", delegate(Match run)
            {
                var o = new StringBuilder(); var bytes = new List<byte>(); string set = null;
                foreach (Match w in Regex.Matches(run.Value, @"=\?([^?*\s]+)(?:\*[^?]*)?\?([bBqQ])\?([^?]*)\?="))
                {
                    if (set != null && !set.Equals(w.Groups[1].Value, StringComparison.OrdinalIgnoreCase)) { o.Append(Text(set, bytes)); bytes.Clear(); }
                    set = w.Groups[1].Value; string t = w.Groups[3].Value;
                    if (w.Groups[2].Value.ToLowerInvariant() == "b") { try { bytes.AddRange(Convert.FromBase64String(t)); } catch (FormatException) { return run.Value; } }
                    else for (int i = 0; i < t.Length; i++)
                    {
                        byte b;
                        if (t[i] == '=' && i + 2 < t.Length && byte.TryParse(t.Substring(i + 1, 2), NumberStyles.HexNumber, null, out b)) { bytes.Add(b); i += 2; }
                        else bytes.Add(t[i] == '_' ? (byte)32 : (byte)t[i]);
                    }
                }
                return set == null ? run.Value : o.Append(Text(set, bytes)).ToString();
            });
        }
        static string Text(string set, List<byte> b)
        {
            Encoding e; try { e = Encoding.GetEncoding(set); } catch (ArgumentException) { e = Encoding.UTF8; }
            return e.GetString(b.ToArray());
        }
        public void Dispose() { try { if (net != null) net.Dispose(); } catch (IOException) { } tcp.Close(); }
    }

    /// Decides which emails matter: those about an open case, or from someone on one. Everything else stays quiet.
    public class Sorter
    {
        class Case { public string Id, Ref, Worker; public HashSet<string> Addresses = new HashSet<string>(), Names = new HashSet<string>(); }
        class Wait { public string Id, CaseId, Address, Name, Since; }
        readonly List<Case> cases = new List<Case>(); readonly List<Wait> waits = new List<Wait>();
        readonly Dictionary<string, string> chosen = new Dictionary<string, string>(); // picked by hand

        static string Low(string s) { return s.Trim().ToLowerInvariant(); }
        static string Name(string s) // "Voss, Priya" and "Priya Voss" are the same; one-word names are too loose to use
        {
            s = Regex.Replace(Low(s), @"\s+", " "); var m = Regex.Match(s, @"^([^,]+), ([^,]+)$");
            if (m.Success) s = m.Groups[2].Value + " " + m.Groups[1].Value;
            return s.Contains(" ") ? s : "";
        }
        static void Put(HashSet<string> set, string v) { if (v != "") set.Add(v); }

        public Sorter(string json)
        {
            var root = Due.Parse(json) as Dictionary<string, object>; if (root == null) return;
            var by = new Dictionary<string, Case>();
            foreach (var c in Due.L(root, "cases"))
            {
                if (Due.S(c, "closed") != "") continue;
                var x = new Case { Id = Due.S(c, "id"), Ref = Low(Due.S(c, "ref")), Worker = Low(Due.S(c, "worker")) };
                Put(x.Names, Name(Due.S(c, "worker"))); Put(x.Names, Name(Due.S(c, "employerContact")));
                object s; if (c.TryGetValue("senders", out s) && s is object[]) foreach (object a in (object[])s) if (a is string) Put(x.Addresses, Low((string)a));
                by[x.Id] = x; cases.Add(x);
            }
            foreach (var v in Due.L(root, "ivs")) { Case x; if (by.TryGetValue(Due.S(v, "caseId"), out x)) Put(x.Names, Name(Due.S(v, "who"))); }
            var items = Due.L(root, "items"); var open = new HashSet<string>();
            foreach (var i in items) if (Due.S(i, "done") == "") open.Add(Due.S(i, "id"));
            foreach (var i in items)
            {
                Case x; if (!by.TryGetValue(Due.S(i, "caseId"), out x)) continue;
                string address = Low(Due.S(i, "contact")), name = Name(Due.S(i, "person")); if (!address.Contains("@")) address = "";
                Put(x.Addresses, address); Put(x.Names, name);
                if (Due.S(i, "who") == "other" && Due.S(i, "done") == "" && !open.Contains(Due.S(i, "after")))
                    waits.Add(new Wait { Id = Due.S(i, "id"), CaseId = x.Id, Address = address, Name = name, Since = Due.S(i, "since") });
            }
            object mail; if (root.TryGetValue("mail", out mail) && mail is Dictionary<string, object>)
                foreach (var p in (Dictionary<string, object>)mail) { var d = p.Value as Dictionary<string, object>; if (d != null && d.ContainsKey("c")) chosen[p.Key] = Due.S(d, "c"); }
        }

        static bool Has(string subject, string word) // whole words only, so REF-77 is not found in REF-770
        {
            return word.Length >= 4 && Regex.IsMatch(subject, @"(?<![\p{L}\p{N}])" + Regex.Escape(word) + @"(?![\p{L}\p{N}])");
        }

        /// A long case number such as 12345-Abcd-678901 is often quoted by just its first number.
        static bool HasPart(string subject, string word)
        {
            var n = Regex.Match(word, @"^(\d{5,})-");
            return n.Success && Has(subject, n.Groups[1].Value);
        }

        public void Sort(Message m)
        {
            string subject = m.subject.ToLowerInvariant(), name = Name(m.name), pick;
            m.about = ""; m.known = false; m.replies = new List<string>();
            if (chosen.TryGetValue(m.id, out pick)) { if (pick == "") return; m.about = pick; m.known = true; }
            else
            {
                var sender = cases.FindAll(x => x.Addresses.Contains(m.address) || (name != "" && x.Names.Contains(name)));
                m.known = sender.Count > 0;
                var part = cases.FindAll(x => HasPart(subject, x.Ref));
                foreach (var hit in new[] { cases.FindAll(x => Has(subject, x.Ref)), part.Count == 1 ? part : new List<Case>(), cases.FindAll(x => Has(subject, x.Worker)), sender })
                    if (hit.Count > 0) { if (hit.Count == 1) m.about = hit[0].Id; else m.known = true; break; }
            }
            foreach (var w in waits)
                if ((w.CaseId == m.about || m.about == "") && ((w.Address != "" && w.Address == m.address) || (w.Name != "" && w.Name == name)) && string.CompareOrdinal(m.date, w.Since) >= 0) m.replies.Add(w.Id);
        }
    }

    /// Keeps the sign-in (sealed like the cases) and the latest look at the inbox.
    public class Mailbox
    {
        const int Days = 14, Max = 150;
        readonly string file, seenFile; readonly string host; readonly int port; readonly RemoteCertificateValidationCallback check;
        readonly object busy = new object(), gate = new object();
        string user = "", pass = "", state = "off", at = ""; // off, ok, offline, signin
        List<Message> list = new List<Message>(); HashSet<string> known;
        /// Unread messages that have come in since the last look, including while the computer was off.
        public Action<List<Message>> Arrived;

        public Mailbox(string folder) : this(folder, "imap.gmail.com", 993, null) { }
        public Mailbox(string folder, string h, int p, RemoteCertificateValidationCallback c)
        {
            file = Path.Combine(folder, "mail.dat"); seenFile = Path.Combine(folder, "mail-seen.txt"); host = h; port = p; check = c;
            if (!File.Exists(file)) return;
            try
            {
                string[] s = Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(file), null, DataProtectionScope.CurrentUser)).Split('\n');
                user = s[0]; pass = s[1]; state = "offline";
                if (File.Exists(seenFile)) known = new HashSet<string>(File.ReadAllLines(seenFile)); // message numbers only
            }
            catch (CryptographicException) { state = "signin"; }
        }

        public string Json(string cases)
        {
            var sort = new Sorter(cases);
            lock (gate) foreach (var m in list) sort.Sort(m);
            lock (gate) return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(new Dictionary<string, object> { { "state", state }, { "user", user }, { "at", at }, { "messages", list } });
        }

        /// Tries the sign-in first and only keeps it if Gmail accepts it. Returns "" or what went wrong.
        public string Connect(string u, string p)
        {
            u = u.Trim(); p = Regex.Replace(p, @"\s", "");
            if (!Regex.IsMatch(u, @"^[\x21-\x7e]+@[\x21-\x7e]+$") || !Regex.IsMatch(p, @"^[\x21-\x7e]+$")) return "Check the email address and app password.";
            lock (busy)
            {
                List<Message> got;
                try { got = Look(u, p); }
                catch (SignInException e) { return e.Message; }
                catch (Exception e) { if (!Net(e)) throw; return "Could not reach Gmail. Check the internet connection and try again."; }
                File.WriteAllBytes(file, ProtectedData.Protect(Encoding.UTF8.GetBytes(u + "\n" + p), null, DataProtectionScope.CurrentUser));
                lock (gate) { user = u; pass = p; known = null; }
                Keep(got); return "";
            }
        }

        public void Disconnect() { lock (busy) lock (gate) { File.Delete(file); File.Delete(seenFile); user = pass = at = ""; state = "off"; list = new List<Message>(); known = null; } }

        List<Message> Look(string u, string p) { using (var i = new Imap(host, port, check)) return i.Recent(u, p, Days, Max); }
        static bool Net(Exception e) { return e is IOException || e is SocketException || e is AuthenticationException || e is ObjectDisposedException; }

        /// A refused password is not tried again until it is entered again, so Google doesn't lock the account.
        public void Check()
        {
            if (!Monitor.TryEnter(busy)) return;
            try
            {
                if (state == "off" || state == "signin") return;
                List<Message> got;
                try { got = Look(user, pass); }
                catch (SignInException) { lock (gate) state = "signin"; return; }
                catch (Exception e) { if (!Net(e)) throw; lock (gate) state = "offline"; return; }
                Keep(got);
            }
            finally { Monitor.Exit(busy); }
        }

        void Keep(List<Message> got)
        {
            var fresh = new List<Message>();
            lock (gate)
            {
                if (known != null) fresh = got.FindAll(m => m.unread && !known.Contains(m.id));
                known = new HashSet<string>(got.ConvertAll(m => m.id));
                list = got; state = "ok"; at = Brisbane.Now.ToString("HH:mm", CultureInfo.InvariantCulture);
            }
            File.WriteAllLines(seenFile, got.ConvertAll(m => m.id).ToArray());
            if (fresh.Count > 0 && Arrived != null) Arrived(fresh);
        }

        /// The Gmail address of one message, or null. The page can only ask for messages listed here.
        public string Link(string id)
        {
            lock (gate) foreach (var m in list) if (m.id == id && m.messageId != "")
                return "https://mail.google.com/mail/?authuser=" + Uri.EscapeDataString(user) + "#search/" + Uri.EscapeDataString("rfc822msgid:" + m.messageId);
            return null;
        }
    }
}
