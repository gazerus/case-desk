// Case Desk mail check: looks at the inbox over IMAP, read-only, and fetches who, what and when. Never the message text.
// Outlook accounts are read the same way. One email and its attachments are read only when the person opens it. Nothing is ever sent, changed or deleted.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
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
        public bool unread; public string box = "", via = "gmail", twin = ""; public bool files; // twin: the same email seen the other way, through Outlook or Gmail
        // // the account it came to, and the program that opens it
        // Filled in by Sorter. about: the case it belongs to, or "". known: from someone on a case. replies: tasks waiting on this sender.
        public string about = ""; public bool known; public List<string> replies = new List<string>();
        public List<string> maybe = new List<string>(); // jobs in more than one case that this could answer, so nobody is marked as having replied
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
        class Case { public string Id, Ref, Worker, Client; public HashSet<string> Addresses = new HashSet<string>(), Names = new HashSet<string>(); }
        /// Everyone who answers for the employer: the main contact and anyone filling in.
        class Reps { public string Main = "", Employer = ""; public HashSet<string> Names = new HashSet<string>(), Addresses = new HashSet<string>(), Raw = new HashSet<string>(); }
        class Wait { public Reps Also; public string Id, CaseId, Address, Name, Since; public List<string[]> Tries = new List<string[]>(); } // Tries: everyone contacted about it {name, address, last time}
        readonly List<Case> cases = new List<Case>(); readonly List<Wait> waits = new List<Wait>();
        readonly Dictionary<string, string> client = new Dictionary<string, string>(); // an email account that belongs to one client company
        readonly Dictionary<string, string> chosen = new Dictionary<string, string>(); // picked by hand

        static readonly string[] Employer = { "eem", "orep", "wdet", "wback", "emp", "pae", "wexb" }; // jobs that go to the employer
        static string Low(string s) { return s.Trim().ToLowerInvariant(); }
        static string Name(string s) // "Voss, Priya" and "Priya Voss" are the same; one-word names are too loose to use
        {
            s = Regex.Replace(Low(s), @"\s+", " "); var m = Regex.Match(s, @"^([^,]+), ([^,]+)$");
            if (m.Success) s = m.Groups[2].Value + " " + m.Groups[1].Value;
            return s.Contains(" ") ? s : "";
        }
        static void Put(HashSet<string> set, string v) { if (v != "") set.Add(v); }
        static readonly Regex Free = new Regex(@"^(gmail|googlemail|outlook|hotmail|live|msn|yahoo|ymail|icloud|me|mac|aol|proton|protonmail|pm|gmx|mail|bigpond|optusnet|tpg|iinet|internode|westnet|dodo|ozemail|adam|aapt|exemail|fastmail|zoho)\.");
        /// The business part of an address, or "" when anyone can have one like it.
        static string Org(string address) { int at = address.LastIndexOf('@'); string d = at < 0 ? "" : address.Substring(at + 1); return d == "" || Free.IsMatch(d) ? "" : d; }
        /// 2: from someone who was contacted about it. 1: from someone else at the same business. 0: neither.
        int Fits(Wait w, Message m, string name)
        {
            if (string.CompareOrdinal(m.date, w.Since) >= 0 && ((w.Address != "" && w.Address == m.address) || (w.Name != "" && w.Name == name) || w.Also != null && (w.Also.Addresses.Contains(m.address) || name != "" && w.Also.Names.Contains(name)))) return 2;
            string org = Org(m.address); bool near = org != "" && org == Org(w.Address) && string.CompareOrdinal(m.date, w.Since) >= 0;
            foreach (var t in w.Tries)
            {
                if (string.CompareOrdinal(m.date, t[2]) < 0) continue;
                if (t[1] != "" && t[1] == m.address || t[0] != "" && t[0] == name) return 2;
                if (org != "" && org == Org(t[1])) near = true;
            }
            if (!near) return 0;
            foreach (string own in client.Keys) if (Org(own) == org && m.about != w.CaseId) return 0; // the client's own people write about every case
            return 1;
        }

        public Sorter(string json)
        {
            var root = Due.Parse(json) as Dictionary<string, object>; if (root == null) return;
            var by = new Dictionary<string, Case>();
            foreach (var c in Due.L(root, "cases"))
            {
                if (Due.S(c, "closed") != "") continue;
                var x = new Case { Id = Due.S(c, "id"), Ref = Low(Due.S(c, "ref")), Worker = Low(Due.S(c, "worker")), Client = Low(Due.S(c, "client")) };
                Put(x.Names, Name(Due.S(c, "worker"))); Put(x.Names, Name(Due.S(c, "employerContact")));
                object s; if (c.TryGetValue("senders", out s) && s is object[]) foreach (object a in (object[])s) if (a is string) Put(x.Addresses, Low((string)a));
                by[x.Id] = x; cases.Add(x);
            }
            var reps = new Dictionary<string, Reps>(); var others = new HashSet<string>(); var asRep = new HashSet<string>();
            foreach (var c in Due.L(root, "cases"))
            {
                Case x; if (!by.TryGetValue(Due.S(c, "id"), out x)) continue; var l = Due.L(c, "reps"); var r = new Reps { Main = Low(Due.S(c, "employerContact")), Employer = Low(Due.S(c, "employer")) };
                Put(r.Names, Name(r.Main)); Put(r.Raw, r.Main); Put(r.Addresses, Low(Due.S(c, "employerEmail"))); bool extra = false;
                foreach (var e in l) { extra = true; Put(r.Names, Name(Due.S(e, "name"))); Put(r.Raw, Low(Due.S(e, "name"))); Put(r.Addresses, Low(Due.S(e, "email"))); }
                foreach (string n in r.Names) Put(x.Names, n); foreach (string a in r.Addresses) Put(x.Addresses, a);
                if (extra) { reps[x.Id] = r; others.Add(x.Id + "|" + x.Worker); }
            }
            foreach (var v in Due.L(root, "ivs"))
            {
                Reps r; if (!reps.TryGetValue(Due.S(v, "caseId"), out r)) continue; string w = Low(Due.S(v, "who"));
                if (Due.S(v, "role") == "rep" && (w == "" || w == "employer rep" || r.Raw.Contains(w))) asRep.Add(Due.S(v, "id")); else others.Add(Due.S(v, "caseId") + "|" + w);
            }
            foreach (var v in Due.L(root, "ivs")) { Case x; if (by.TryGetValue(Due.S(v, "caseId"), out x)) Put(x.Names, Name(Due.S(v, "who"))); }
            var items = Due.L(root, "items"); var open = new HashSet<string>();
            foreach (var i in items) if (Due.S(i, "done") == "") open.Add(Due.S(i, "id"));
            foreach (var i in items)
            {
                Case x; if (!by.TryGetValue(Due.S(i, "caseId"), out x)) continue;
                string address = Low(Due.S(i, "contact")), name = Name(Due.S(i, "person")); if (!address.Contains("@")) address = "";
                Put(x.Addresses, address); Put(x.Names, name); var tries = new List<string[]>();
                foreach (var t in Due.L(i, "tr")) { string a = Low(Due.S(t, "c")), n = Name(Due.S(t, "n")); if (!a.Contains("@")) a = ""; Put(x.Addresses, a); Put(x.Names, n); tries.Add(new[] { n, a, Due.S(t, "d") }); }
                if (Due.S(i, "who") == "other" && Due.S(i, "done") == "" && !open.Contains(Due.S(i, "after")))
                    {
                    Reps r; string iv = Due.S(i, "iv"), who = Low(Due.S(i, "person"));
                    bool rep = reps.TryGetValue(x.Id, out r) && (iv != "" ? asRep.Contains(iv) : !others.Contains(x.Id + "|" + who) && (Array.IndexOf(Employer, Due.S(i, "k")) >= 0 || who == "employer" || r.Raw.Contains(who) || who != "" && who == r.Employer));
                    waits.Add(new Wait { Also = rep ? r : null, Id = Due.S(i, "id"), CaseId = x.Id, Address = address, Name = name, Since = Due.S(i, "since"), Tries = tries });
                }
            }
            object own; if (root.TryGetValue("boxes", out own) && own is Dictionary<string, object>)
                foreach (var p in (Dictionary<string, object>)own) if (p.Value is string && (string)p.Value != "") client[Low(p.Key)] = Low((string)p.Value);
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
            m.about = ""; m.known = false; m.replies = new List<string>(); m.maybe = new List<string>();
            if (chosen.TryGetValue(m.id, out pick) || m.twin != "" && chosen.TryGetValue(m.twin, out pick)) { if (pick == "") return; m.about = pick; m.known = true; }
            else
            {
                var sender = cases.FindAll(x => x.Addresses.Contains(m.address) || (name != "" && x.Names.Contains(name)));
                m.known = sender.Count > 0;
                var part = cases.FindAll(x => HasPart(subject, x.Ref));
                foreach (var hit in new[] { cases.FindAll(x => Has(subject, x.Ref)), part.Count == 1 ? part : new List<Case>(), cases.FindAll(x => Has(subject, x.Worker)), sender })
                {
                    string whose; // an email to a client's own address is about one of that client's cases
                    var mine = hit.Count > 1 && client.TryGetValue(m.box, out whose) ? hit.FindAll(x => x.Client == whose) : hit; if (mine.Count == 1) { m.about = mine[0].Id; break; }
                    if (hit.Count > 0) { if (hit.Count == 1) m.about = hit[0].Id; else m.known = true; break; }
                }
            }
            var fits = waits.FindAll(w => (m.about == "" || w.CaseId == m.about) && Fits(w, m, name) > 0); if (fits.Count == 0) return;
            var of = new HashSet<string>(); foreach (var w in fits) of.Add(w.CaseId);
            string org = Org(m.address); // another case may deal with the same business without waiting on it
            if (m.about == "") foreach (var x in cases) if (x.Addresses.Contains(m.address) || org != "" && new List<string>(x.Addresses).Exists(a => Org(a) == org)) of.Add(x.Id);
            m.known = true;
            if (m.about == "" && of.Count > 1) foreach (var w in fits) m.maybe.Add(w.Id); // it isn't clear which case, so she is asked
            else foreach (var w in fits) m.replies.Add(w.Id);
        }
    }

    /// Keeps one Gmail sign-in (sealed like the cases) and the latest look at its inbox.
    public class Mailbox
    {
        const int Days = 14, Max = 150;
        readonly string file, seenFile; readonly string host; readonly int port; readonly RemoteCertificateValidationCallback check;
        readonly object busy = new object(), gate = new object();
        readonly string mark; string user = "", pass = "", state = "off", at = ""; // off, ok, offline, signin
        List<Message> list = new List<Message>(); HashSet<string> known;
        /// Unread messages that have come in since the last look, including while the computer was off.
        public Action<List<Message>> Arrived;

        public Mailbox(string folder) : this(folder, "imap.gmail.com", 993, null) { }
        public Mailbox(string folder, string h, int p, RemoteCertificateValidationCallback c) : this(folder, h, p, c, "mail") { }
        /// The first account keeps the plain message numbers it always had, so what was marked on them stays marked.
        public Mailbox(string folder, string h, int p, RemoteCertificateValidationCallback c, string stem)
        {
            mark = stem == "mail" ? "" : stem + ":"; file = Path.Combine(folder, stem + ".dat"); seenFile = Path.Combine(folder, stem + "-seen.txt"); host = h; port = p; check = c;
            if (!File.Exists(file)) return;
            try
            {
                string[] s = Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(file), null, DataProtectionScope.CurrentUser)).Split('\n');
                user = s[0]; pass = s[1]; state = "offline";
                if (File.Exists(seenFile)) known = new HashSet<string>(File.ReadAllLines(seenFile)); // message numbers only
            }
            catch (CryptographicException) { state = "signin"; }
        }

        public bool Tried; // false until the first look since Case Desk started has finished, so the page can say it is still checking
        public string User { get { lock (gate) return user; } }
        public string State { get { lock (gate) return state; } }
        public string At { get { lock (gate) return at; } }
        public List<Message> List { get { lock (gate) return new List<Message>(list); } }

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

        List<Message> Look(string u, string p) { using (var i = new Imap(host, port, check)) { var got = i.Recent(u, p, Days, Max); foreach (var m in got) { m.id = mark + m.id; m.box = u.ToLowerInvariant(); } return got; } }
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
            finally { Tried = true; Monitor.Exit(busy); }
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

    /// Reads accounts that are set up in classic Outlook on this computer, while Outlook is open. The regular look asks for columns only: who, what and when, never the message.
    /// Turns one email into a PDF, using the browser Case Desk already runs in. Nothing in the email can load anything from the internet, so its sender can't tell it was saved.
    public static class Paper
    {
        public static Func<string> Browser = delegate { return null; };
        const RegexOptions Any = RegexOptions.IgnoreCase | RegexOptions.Singleline;
        public static string Page(string subject, List<string[]> top, string html, string text)
        {
            var b = new StringBuilder("<!doctype html><html><head><meta charset=\"utf-8\"><meta http-equiv=\"Content-Security-Policy\" content=\"default-src 'none'; img-src data:; style-src 'unsafe-inline'; form-action 'none'; base-uri 'none'\"><title>" + WebUtility.HtmlEncode(subject) + "</title></head><body>");
            string row = "font:10pt/1.45 Segoe UI,Arial,sans-serif;color:#000;margin:0;text-align:left;overflow-wrap:anywhere";
            b.Append("<div style=\"all:initial;display:block;border-bottom:1pt solid #888;padding:0 0 10pt;margin:0 0 14pt\"><div style=\"font:bold 14pt/1.3 Segoe UI,Arial,sans-serif;color:#000;margin:0 0 6pt;overflow-wrap:anywhere\">" + WebUtility.HtmlEncode(subject == "" ? "(no subject)" : subject) + "</div>");
            foreach (var t in top) if (t[1] != "") b.Append("<div style=\"" + row + "\"><b>" + t[0] + ":</b> " + WebUtility.HtmlEncode(t[1]) + "</div>");
            b.Append("</div>");
            if (html.Trim() == "") b.Append("<div style=\"" + row + ";white-space:pre-wrap\">" + WebUtility.HtmlEncode(text) + "</div>");
            else
            {
                html = Regex.Replace(html, @"<(script|iframe|object|applet|audio|video|title)\b.*?</\1\s*>", "", Any);
                b.Append(Regex.Replace(html, @"</?(meta|base|link|script|iframe|frame|frameset|object|embed|applet|title|form|plaintext|!doctype)\b[^>]*>", "", Any));
            }
            // after the email's own styles, so these win
            return b.Append("<style>@page{size:A4;margin:16mm 15mm}html,body{background:#fff!important;margin:0!important;padding:0!important}img{max-width:100%!important;height:auto!important}table{max-width:100%!important}pre{white-space:pre-wrap!important}</style></body></html>").ToString();
        }
        /// Null when it worked, or why not.
        public static string Print(string page, string pdf, string work)
        {
            const string other = " Open the email in Outlook instead, then choose File, Print, and Microsoft Print to PDF."; string exe = Browser(); if (exe == null) return "Case Desk needs Microsoft Edge to make a PDF, and couldn't find it." + other;
            string src = Path.Combine(work, "email.html"); File.WriteAllText(src, page, new UTF8Encoding(true));
            try
            {
                string say = "--headless --disable-gpu --no-first-run --no-default-browser-check --disable-extensions --disable-sync --disable-background-networking --host-resolver-rules=\"MAP * ~NOTFOUND\" --user-data-dir=\"" + Path.Combine(work, "browser") + "\" --no-pdf-header-footer --print-to-pdf-no-header --print-to-pdf=\"" + pdf + "\" \"" + new Uri(src).AbsoluteUri + "\"";
                using (var p = Process.Start(new ProcessStartInfo(exe, say) { UseShellExecute = false, CreateNoWindow = true }))
                    if (!p.WaitForExit(90000)) { try { p.Kill(); } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { } return "Making the PDF took too long. Try again." + other; }
                for (int i = 0; i < 20; i++) { if (Whole(pdf)) return null; Thread.Sleep(250); } // the file can land just after the browser closes
                return "The PDF couldn't be made." + other;
            }
            catch (System.ComponentModel.Win32Exception) { return "Microsoft Edge didn't start, so the PDF couldn't be made." + other; }
            finally { try { File.Delete(src); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        }
        static bool Whole(string pdf)
        {
            try { using (var f = new FileStream(pdf, FileMode.Open, FileAccess.Read, FileShare.None)) { if (f.Length < 200) return false; var b = new byte[4]; f.Read(b, 0, 4); return Encoding.ASCII.GetString(b) == "%PDF"; } }
            catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; }
        }
    }

    public class OutlookBox
    {
        const int Days = 14, Max = 150, Patience = 40000, Inbox = 6;
        const string Clip = "http://schemas.microsoft.com/mapi/proptag/0x0E1B000B", Cid = "http://schemas.microsoft.com/mapi/proptag/0x3712001F", Unseen = "http://schemas.microsoft.com/mapi/proptag/0x7FFE000B";
        const string Smtp = "http://schemas.microsoft.com/mapi/proptag/0x5D01001F";
        readonly string file, seenFile; readonly object gate = new object(); Thread at1;
        readonly Func<object> open; readonly Func<bool> installed;
        List<string> on = new List<string>(), all = new List<string>(); List<Message> list = new List<Message>(); HashSet<string> known;
        Dictionary<string, string[]> where = new Dictionary<string, string[]>(); // message -> Outlook's own numbers for it
        string state = "off", at = ""; // off, ok, closed (Outlook isn't open), none (not on this computer), busy
        public Action<List<Message>> Arrived;

        public OutlookBox(string folder) : this(folder, Running, Here) { }
        public OutlookBox(string folder, Func<object> app, Func<bool> has)
        {
            file = Path.Combine(folder, "outlook.dat"); seenFile = Path.Combine(folder, "outlook-seen.txt"); open = app; installed = has;
            if (!File.Exists(file)) return;
            try
            {
                foreach (string s in Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(file), null, DataProtectionScope.CurrentUser)).Split('\n')) if (s != "") on.Add(s);
                if (on.Count > 0) state = "closed"; if (File.Exists(seenFile)) known = new HashSet<string>(File.ReadAllLines(seenFile));
            }
            catch (CryptographicException) { }
        }

        static bool Here() { try { return Type.GetTypeFromProgID("Outlook.Application") != null; } catch (NotImplementedException) { return false; } catch (PlatformNotSupportedException) { return false; } }
        static object Running() { return Marshal.GetActiveObject("Outlook.Application"); } // the one that's already open. Case Desk never starts it

        public List<string> On { get { lock (gate) return new List<string>(on); } }
        public List<string> All { get { lock (gate) return new List<string>(all); } }
        public bool Tried; public string State { get { lock (gate) return state; } }
        public string At { get { lock (gate) return at; } }
        public List<Message> List { get { lock (gate) return new List<Message>(list); } }

        /// Which of Outlook's accounts to look at.
        public void Use(IEnumerable<string> addresses)
        {
            lock (gate)
            {
                on = new List<string>(); foreach (string a in addresses) { string s = a.Trim().ToLowerInvariant(); if (s != "" && !on.Contains(s)) on.Add(s); }
                list = list.FindAll(m => on.Contains(m.box)); known = null;
                if (on.Count == 0) { File.Delete(file); File.Delete(seenFile); state = "off"; at = ""; }
                else File.WriteAllBytes(file, ProtectedData.Protect(Encoding.UTF8.GetBytes(string.Join("\n", on.ToArray())), null, DataProtectionScope.CurrentUser));
            }
        }

        /// Finds the accounts, and reads the ones in use.
        public void Look()
        {
            if (!installed()) { lock (gate) state = "none"; return; }
            Run(delegate
            {
                object ns = Get(open(), "Session"); var found = new Dictionary<string, object>(); // address -> its mail store
                object accounts = Get(ns, "Accounts");
                for (int i = 1, n = Convert.ToInt32(Get(accounts, "Count")); i <= n; i++)
                {
                    object a = Get(accounts, "Item", i); string s = Convert.ToString(Get(a, "SmtpAddress")).Trim().ToLowerInvariant();
                    if (s.Contains("@") && !found.ContainsKey(s)) { object store = null; try { store = Get(a, "DeliveryStore"); } catch (TargetInvocationException) { } catch (COMException) { } if (store != null) found[s] = store; }
                }
                object stores = Get(ns, "Stores"); // a shared mailbox shows as a store, not an account
                for (int i = 1, n = Convert.ToInt32(Get(stores, "Count")); i <= n; i++)
                {
                    object store = Get(stores, "Item", i); string s = Convert.ToString(Get(store, "DisplayName")).Trim().ToLowerInvariant();
                    if (Regex.IsMatch(s, @"^[^@\s]+@[^@\s]+$") && !found.ContainsKey(s)) found[s] = store;
                }
                var use = On; var got = new List<Message>(); var spots = new Dictionary<string, string[]>();
                foreach (string s in use) if (found.ContainsKey(s)) Read(s, found[s], got, spots);
                got.Sort((a, b) => string.CompareOrdinal(b.date + b.time + b.id, a.date + a.time + a.id));
                Keep(new List<string>(found.Keys), use, got, spots);
            });
        }

        void Read(string box, object store, List<Message> got, Dictionary<string, string[]> spots)
        {
            string number = Convert.ToString(Get(store, "StoreID")); object table = Get(Get(store, "GetDefaultFolder", Inbox), "GetTable"), columns = Get(table, "Columns");
            Get(columns, "RemoveAll"); foreach (string c in new[] { "EntryID", "Subject", "SenderName", "ReceivedTime", "UnRead", "MessageClass" }) Get(columns, "Add", c);
            string who = Smtp; try { Get(columns, "Add", who); } catch (TargetInvocationException) { who = "SenderEmailAddress"; Get(columns, "Add", who); } catch (COMException) { who = "SenderEmailAddress"; Get(columns, "Add", who); }
            string clip = Clip; try { Get(columns, "Add", clip); } catch (TargetInvocationException) { clip = ""; } catch (COMException) { clip = ""; }
            Get(table, "Sort", "[ReceivedTime]", true); DateTime oldest = Brisbane.Now.AddDays(-Days);
            for (int n = 0; n < Max && !Convert.ToBoolean(Get(table, "EndOfTable")); )
            {
                object row = Get(table, "GetNextRow"), when = Get(row, "Item", "ReceivedTime"); if (!(when is DateTime)) continue;
                DateTime utc = DateTime.SpecifyKind((DateTime)when, DateTimeKind.Local).ToUniversalTime(); Brisbane.From(ref utc); if (utc < oldest) break;
                if (!Convert.ToString(Get(row, "Item", "MessageClass")).StartsWith("IPM.")) continue;
                string entry = Convert.ToString(Get(row, "Item", "EntryID")), name = Convert.ToString(Get(row, "Item", "SenderName")).Trim(), address = Convert.ToString(Get(row, "Item", who)).Trim().ToLowerInvariant();
                if (!address.Contains("@")) address = ""; // Outlook's own code for someone inside the company
                var m = new Message { id = Short(entry), address = address, name = name == "" ? address : name, subject = Convert.ToString(Get(row, "Item", "Subject")), date = utc.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), time = utc.ToString("HH:mm", CultureInfo.InvariantCulture), unread = Convert.ToBoolean(Get(row, "Item", "UnRead")), box = box, via = "outlook" }; if (clip != "") { object has = Get(row, "Item", clip); m.files = has is bool && (bool)has; }
                got.Add(m); spots[m.id] = new[] { entry, number }; n++;
            }
        }

        static string Short(string entry) { using (var h = SHA1.Create()) return "o:" + BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(entry)), 0, 12).Replace("-", "").ToLowerInvariant(); }

        void Keep(List<string> found, List<string> use, List<Message> got, Dictionary<string, string[]> spots)
        {
            var fresh = new List<Message>();
            lock (gate)
            {
                all = found; at = Brisbane.Now.ToString("HH:mm", CultureInfo.InvariantCulture); if (on.Count == 0) { state = "off"; return; }
                state = "ok"; if (string.Join("\n", on.ToArray()) != string.Join("\n", use.ToArray())) return; // changed while it was looking
                if (known != null) fresh = got.FindAll(m => m.unread && !known.Contains(m.id));
                known = new HashSet<string>(got.ConvertAll(m => m.id)); list = got; where = spots;
                File.WriteAllLines(seenFile, got.ConvertAll(m => m.id).ToArray());
            }
            if (fresh.Count > 0 && Arrived != null) Arrived(fresh);
        }

        /// Opens one message in Outlook. The page can only ask for messages listed here.
        public bool Show(string id)
        {
            string[] spot; Message m; lock (gate) { if (!where.TryGetValue(id, out spot)) return false; m = list.Find(x => x.id == id); }
            Front.Coming("mail", m == null ? "" : m.subject ?? "");
            bool done = false; Run(delegate { Get(Get(Get(open(), "Session"), "GetItemFromID", spot[0], spot[1]), "Display"); done = true; }); return done;
        }

        // ---- one email, when the person opens it
        bool asked; // the thread is busy with something the person asked for, which can take a while with big files
        T Ask<T>(Func<T> work, int patience)
        {
            T got = default(T); string why = ""; Thread t = null, before;
            for (int tries = 0; t == null; tries++)
            {
                lock (gate)
                {
                    before = at1;
                    if (before == null || !before.IsAlive)
                    {
                        asked = true;
                        t = at1 = new Thread(delegate()
                        {
                            try { got = work(); }
                            catch (Exception e)
                            {
                                Exception x = e is TargetInvocationException && e.InnerException != null ? e.InnerException : e; if (x is IOException) why = x.Message;
                                else if (x is COMException && ((COMException)x).ErrorCode == unchecked((int)0x800401E3)) why = "Outlook isn't open. Open it, then try again.";
                                else why = "Outlook couldn't do that. Check whether it's asking something on its own screen, then try again.";
                            }
                            finally { asked = false; GC.Collect(); GC.WaitForPendingFinalizers(); }
                        }) { IsBackground = true };
                        t.SetApartmentState(ApartmentState.STA); t.Start();
                    }
                }
                if (t == null && (tries > 0 || !before.Join(Patience))) throw new IOException("Outlook is busy. Try again in a minute.");
            }
            if (!t.Join(patience)) throw new IOException("Outlook is taking a long time. Check whether it's asking something on its own screen, then try again."); if (why != "") throw new IOException(why); return got;
        }
        object Item(string id)
        {
            string[] spot; lock (gate) if (!where.TryGetValue(id, out spot)) throw new IOException("That email is no longer in the recent list.");
            object ns = Get(open(), "Session"); try { return Get(ns, "GetItemFromID", spot[0], spot[1]); } catch (TargetInvocationException) { } catch (COMException) { }
            throw new IOException("That email isn't where it was. It may have been moved or deleted in Outlook.");
        }
        static string Say(object item, string name) { try { return Convert.ToString(Get(item, name)) ?? ""; } catch (TargetInvocationException) { } catch (COMException) { } catch (MissingMemberException) { } return ""; }
        static object Extra(object file, string tag) { try { return Get(Get(file, "PropertyAccessor"), "GetProperty", tag); } catch (TargetInvocationException) { } catch (COMException) { } catch (MissingMemberException) { } return null; }
        static string Named(object file) { string n = Say(file, "FileName"); if (n == "") n = Say(file, "DisplayName"); return n == "" ? "Attachment" : n; }

        const int Calendar = 9, NewMeeting = 1, Required = 1, Copied = 2;
        static void Put(object o, string name, object value) { o.GetType().InvokeMember(name, BindingFlags.SetProperty, null, o, new[] { value }, Office); }
        /// The account with this address, and the calendar that goes with it. A shared mailbox has a calendar but no account.
        object Dates(string box, out object account)
        {
            account = null; object ns = Get(open(), "Session"), accounts = Get(ns, "Accounts"); box = box.Trim().ToLowerInvariant(); object store = null;
            for (int i = 1, n = Convert.ToInt32(Get(accounts, "Count")); i <= n && store == null; i++)
            {
                object a = Get(accounts, "Item", i);
                if (Convert.ToString(Get(a, "SmtpAddress")).Trim().ToLowerInvariant() == box) { account = a; store = Get(a, "DeliveryStore"); }
            }
            object stores = Get(ns, "Stores");
            for (int i = 1, n = Convert.ToInt32(Get(stores, "Count")); i <= n && store == null; i++)
            {
                object s = Get(stores, "Item", i); if (Convert.ToString(Get(s, "DisplayName")).Trim().ToLowerInvariant() == box) store = s;
            }
            if (store == null) throw new IOException("Outlook doesn't have " + box + " on this computer.");
            return Get(store, "GetDefaultFolder", Calendar);
        }
        /// A Brisbane date and time as this computer's clock has it, which is what Outlook works in.
        static DateTime Clock(string at)
        {
            DateTime t; if (!DateTime.TryParseExact(at, "yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out t)) throw new IOException("Set the date and time first.");
            return TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(t.AddHours(-10), DateTimeKind.Utc), TimeZoneInfo.Local);
        }

        /// Opens a new meeting invitation from one account, filled in. It isn't sent or saved here: the person at the computer does that.
        public object Invite(string box, string to, List<string> copied, string subject, string at, int mins, string body)
        {
            if (!installed()) throw new IOException("Classic Outlook isn't on this computer.");
            var start = Clock(at); if (!Regex.IsMatch(to, @"^[^\s@,;<>]+@[^\s@,;<>]+$")) throw new IOException("That doesn't look like an email address.");
            return Ask<object>(delegate
            {
                object account, item = Get(Get(Dates(box, out account), "Items"), "Add", 1);
                Put(item, "MeetingStatus", NewMeeting); if (account != null) try { Put(item, "SendUsingAccount", account); } catch (TargetInvocationException) { } catch (COMException) { } // the calendar it's in already decides who it's from
                Put(item, "Subject", subject); Put(item, "Start", start); Put(item, "Duration", mins > 0 && mins <= 600 ? mins : 60); Put(item, "Location", "Microsoft Teams"); Put(item, "Body", body.Replace("\r\n", "\n").Replace("\n", "\r\n"));
                object people = Get(item, "Recipients"); Put(Get(people, "Add", to), "Type", Required);
                foreach (string c in copied) if (Regex.IsMatch(c, @"^[^\s@,;<>]+@[^\s@,;<>]+$")) Put(Get(people, "Add", c), "Type", Copied);
                Get(people, "ResolveAll"); Front.Coming("mail", subject); Get(item, "Display"); return new Dictionary<string, object> { { "open", true } };
            }, Patience);
        }

        /// Meetings in one account's calendar that start at that time or have that title. Used to check an invitation after it has gone out. Nothing is changed.
        List<object> Near(string box, string subject, DateTime start)
        {
            object account, items = Get(Dates(box, out account), "Items"); var got = new List<object>(); var ids = new HashSet<string>();
            foreach (string q in new[] { "[Start] >= '" + start.AddMinutes(-1).ToString("g") + "' AND [Start] <= '" + start.AddMinutes(1).ToString("g") + "'", "[Subject] = \"" + subject.Replace("\"", "") + "\"" })
            {
                object some = Get(items, "Restrict", q);
                for (int i = 1, n = Math.Min(50, Convert.ToInt32(Get(some, "Count"))); i <= n; i++) { object m = Get(some, "Item", i); string id = Say(m, "EntryID"); if (id == "" || ids.Add(id)) got.Add(m); }
            }
            return got;
        }
        const string Invited = "http://schemas.microsoft.com/mapi/id/{00062002-0000-0000-C000-000000000046}/8229000B", MailOf = "http://schemas.microsoft.com/mapi/proptag/0x39FE001F";
        public object Joined(string box, string subject, string at)
        {
            if (!installed()) throw new IOException("Classic Outlook isn't on this computer.");
            var start = Clock(at);
            return Ask<object>(delegate
            {
                var list = new List<object>();
                foreach (object m in Near(box, subject, start))
                {
                    var links = new List<string>(); foreach (Match x in Regex.Matches(Say(m, "Body"), @"https://[^\s""'<>]+")) if (links.Count < 40) links.Add(x.Value);
                    var who = new List<object>(); bool known = true;
                    try
                    {
                        object people = Get(m, "Recipients");
                        for (int i = 1, n = Convert.ToInt32(Get(people, "Count")); i <= n; i++)
                        {
                            object p = Get(people, "Item", i); string a = Say(p, "Address"); if (!a.Contains("@")) a = Convert.ToString(Extra(p, MailOf)) ?? ""; string said = Say(p, "MeetingResponseStatus");
                            who.Add(new Dictionary<string, object> { { "a", a.ToLowerInvariant() }, { "said", said == "4" ? "no" : said == "3" ? "yes" : "" } });
                        }
                    }
                    catch (TargetInvocationException) { known = false; } catch (COMException) { known = false; }
                    object sent = Extra(m, Invited), begins = Get(m, "Start"); string state = Say(m, "MeetingStatus");
                    string when = begins is DateTime ? TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind((DateTime)begins, DateTimeKind.Unspecified), TimeZoneInfo.Local).AddHours(10).ToString("yyyy-MM-dd HH:mm") : "";
                    list.Add(new Dictionary<string, object> { { "start", when }, { "links", links }, { "who", known ? who : null }, { "sent", state == "0" ? false : sent is bool ? sent : null }, { "off", state == "5" || state == "7" } });
                }
                return new Dictionary<string, object> { { "list", list } };
            }, Patience);
        }
        /// Opens that meeting in Outlook, for the person to put right.
        public object Meeting(string box, string subject, string at)
        {
            if (!installed()) throw new IOException("Classic Outlook isn't on this computer.");
            var start = Clock(at);
            return Ask<object>(delegate
            {
                var l = Near(box, subject, start); if (l.Count == 0) throw new IOException("That meeting isn't in the Outlook calendar any more.");
                Front.Coming("mail", subject); Get(l[0], "Display"); return new Dictionary<string, object> { { "open", true } };
            }, Patience);
        }

        /// What one email says, and what is attached to it. pic: a picture that is part of the message, such as a logo.
        public object Message(string id)
        {
            if (!installed()) throw new IOException("Classic Outlook isn't on this computer.");
            return Ask<object>(delegate
            {
                object item = Item(id); string text = Say(item, "Body"), html = Say(item, "HTMLBody"); bool cut = text.Length > Longest; var files = new List<object>(); object all = Get(item, "Attachments");
                for (int i = 1, n = Convert.ToInt32(Get(all, "Count")); i <= n; i++)
                {
                    object f = Get(all, "Item", i); string name = Named(f), cid = Convert.ToString(Extra(f, Cid)) ?? ""; object unseen = Extra(f, Unseen); int kind = 1; long size = 0; try { kind = Convert.ToInt32(Get(f, "Type")); size = Convert.ToInt64(Get(f, "Size")); } catch (TargetInvocationException) { } catch (COMException) { }
                    bool image = Regex.IsMatch(name, @"\.(png|jpe?g|gif|bmp|svg|webp|emz|wmz)$", RegexOptions.IgnoreCase);
                    bool pic = kind == 6 || image && (unseen is bool && (bool)unseen || cid != "" && html.IndexOf("cid:" + cid, StringComparison.OrdinalIgnoreCase) >= 0 || Regex.IsMatch(name, @"^(image\d{3}|outlook-[\w-]+)\.\w+$", RegexOptions.IgnoreCase));
                    files.Add(new Dictionary<string, object> { { "n", i }, { "name", name }, { "size", size }, { "pic", pic }, { "link", kind == 4 || kind == 7 } });
                }
                return new Dictionary<string, object> { { "to", Say(item, "To") }, { "cc", Say(item, "CC") }, { "text", cut ? text.Substring(0, Longest) : text }, { "cut", cut }, { "files", files } };
            }, Patience);
        }
        const int Longest = 300000, LongSave = 900000;

        /// Saves the chosen attachments. Outlook writes each one to Case Desk's own folder first, then it is put in the case folder without replacing anything.
        public object Keep(string id, List<Dictionary<string, object>> want, string dir, string sub, Func<string, string, string> ask)
        {
            if (!installed()) throw new IOException("Classic Outlook isn't on this computer."); if (want.Count == 0) throw new IOException("Tick at least one file.");
            string hold = Path.Combine(Path.GetDirectoryName(file), "from-email"); if (Directory.Exists(hold)) foreach (string old in Directory.GetDirectories(hold)) if (Directory.GetCreationTimeUtc(old) < DateTime.UtcNow.AddHours(-1)) Clean(old);
            string mine = Path.Combine(hold, Guid.NewGuid().ToString("N")), page = null; Directory.CreateDirectory(mine); var done = new List<object>();
            try
            {
                var why = Ask<Dictionary<int, string>>(delegate
                {
                    var bad = new Dictionary<int, string>(); object item = Item(id), all = Get(item, "Attachments"); int count = Convert.ToInt32(Get(all, "Count"));
                    foreach (var w in want)
                    {
                        if (Itself(w)) { page = Letter(item, all, count, w, mine); continue; }
                        int n = Number(w); if (n < 1 || n > count) { bad[n] = "It isn't in that email any more."; continue; } object f = Get(all, "Item", n);
                        if (Named(f) != Due.S(w, "name")) { bad[n] = "The email has changed. Open it again."; continue; }
                        try { Get(f, "SaveAsFile", Path.Combine(mine, n + ".file")); }
                        catch (TargetInvocationException) { bad[n] = "Outlook couldn't save it. The disk may be full, or the file may be blocked."; } catch (COMException) { bad[n] = "Outlook couldn't save it. The disk may be full, or the file may be blocked."; }
                    }
                    return bad;
                }, LongSave);
                if (page != null) { string no = Paper.Print(page, Path.Combine(mine, "0.file"), mine); if (no != null) why[0] = no; }
                foreach (var w in want)
                {
                    int n = Number(w); string at = Path.Combine(mine, n + ".file"), name = Due.S(w, "as"), no; if (name == "") name = Due.S(w, "name"); Dictionary<string, object> r;
                    if (why.TryGetValue(n, out no) || !File.Exists(at)) r = new Dictionary<string, object> { { "state", "failed" }, { "why", no ?? "Outlook couldn't save it." } };
                    else if (ask == null) r = Files.Put(at, dir, sub, name);
                    else { string to = ask(string.IsNullOrEmpty(sub) ? dir : Path.Combine(dir, sub), Files.Tidy(name)); r = to == "" ? new Dictionary<string, object> { { "state", "cancel" } } : Files.Put(at, Path.GetDirectoryName(to), "", Path.GetFileName(to)); }
                    r["n"] = n; done.Add(r);
                }
            }
            finally { Clean(mine); }
            return new Dictionary<string, object> { { "files", done } };
        }
        static bool Itself(Dictionary<string, object> w) { object v; return w.TryGetValue("mail", out v) && v is bool && (bool)v; }
        /// The whole email as one page: who, when, what's attached, then the message with its own pictures in it.
        static string Letter(object item, object all, int count, Dictionary<string, object> w, string mine)
        {
            string html = Say(item, "HTMLBody"); var names = new List<string>(); long room = 40000000;
            for (int i = 1; i <= count; i++)
            {
                object f = Get(all, "Item", i); string name = Named(f), cid = Convert.ToString(Extra(f, Cid)) ?? ""; bool used = cid != "" && html.IndexOf("cid:" + cid, StringComparison.OrdinalIgnoreCase) >= 0;
                if (!used) { object unseen = Extra(f, Unseen); if (!(unseen is bool && (bool)unseen)) names.Add(name); continue; }
                string kind = Path.GetExtension(name).ToLowerInvariant().TrimStart('.'), at = Path.Combine(mine, "pic" + i); if (kind == "jpg") kind = "jpeg"; if (!Regex.IsMatch(kind, "^(png|jpeg|gif|bmp|webp)$")) continue;
                try { Get(f, "SaveAsFile", at); } catch (TargetInvocationException) { continue; } catch (COMException) { continue; }
                byte[] b = File.ReadAllBytes(at); if ((room -= b.Length) < 0) break; html = Regex.Replace(html, "cid:" + Regex.Escape(cid), "data:image/" + kind + ";base64," + Convert.ToBase64String(b), RegexOptions.IgnoreCase);
            }
            return Paper.Page(Say(item, "Subject"), new List<string[]> { new[] { "From", Due.S(w, "from") }, new[] { "Received", Due.S(w, "when") }, new[] { "To", Say(item, "To") }, new[] { "Cc", Say(item, "CC") }, new[] { "Attachments", string.Join(", ", names.ToArray()) } }, html, Say(item, "Body"));
        }
        /// One small attachment for the page to look at, such as an invoice. It isn't kept.
        public object Peek(string id, List<Dictionary<string, object>> want)
        {
            if (!installed()) throw new IOException("Classic Outlook isn't on this computer."); if (want.Count != 1) throw new IOException("Choose one file.");
            string mine = Path.Combine(Path.GetDirectoryName(file), "from-email", Guid.NewGuid().ToString("N")); Directory.CreateDirectory(mine); string at = Path.Combine(mine, "look.file");
            try
            {
                return Ask<object>(delegate
                {
                    object all = Get(Item(id), "Attachments"); int n = Number(want[0]); if (n < 1 || n > Convert.ToInt32(Get(all, "Count"))) throw new IOException("It isn't in that email any more."); object f = Get(all, "Item", n);
                    if (Named(f) != Due.S(want[0], "name")) throw new IOException("The email has changed. Open it again."); if (Convert.ToInt64(Get(f, "Size")) > 15000000) throw new IOException("That file is too big to look inside.");
                    Get(f, "SaveAsFile", at); return new Dictionary<string, object> { { "data", Convert.ToBase64String(File.ReadAllBytes(at)) } };
                }, Patience);
            }
            finally { Clean(mine); }
        }
        static int Number(Dictionary<string, object> w) { object n; return w.TryGetValue("n", out n) && n is int ? (int)n : 0; }
        static void Clean(string dir) { try { Directory.Delete(dir, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }

        /// Outlook wants its callers on a thread of this kind. One at a time, and never waited on for long, in case Outlook has a question on the screen.
        void Run(Action work)
        {
            Thread t;
            lock (gate)
            {
                if (at1 != null && at1.IsAlive) { if (!asked) state = "busy"; return; }
                t = at1 = new Thread(delegate()
                {
                    try { work(); }
                    catch (Exception e)
                    {
                        Exception x = e is TargetInvocationException && e.InnerException != null ? e.InnerException : e; if (!(x is COMException || x is InvalidCastException || x is MissingMemberException || x is IOException)) throw;
                        lock (gate) if (on.Count > 0 || all.Count == 0) state = x is COMException && ((COMException)x).ErrorCode == unchecked((int)0x800401E3) ? "closed" : "busy";
                    }
                    finally { GC.Collect(); GC.WaitForPendingFinalizers(); } // lets go of Outlook
                }) { IsBackground = true };
                t.SetApartmentState(ApartmentState.STA); t.Start();
            }
            if (!t.Join(Patience)) lock (gate) state = "busy";
        }

        static readonly CultureInfo Office = new CultureInfo("en-US"); // the one Office always understands from outside
        static object Get(object o, string name, params object[] args) { return o.GetType().InvokeMember(name, BindingFlags.GetProperty | BindingFlags.InvokeMethod, null, o, args, Office); }
    }

    /// All the email accounts together: any number of Gmail ones, and any that are set up in Outlook.
    public class Post
    {
        readonly string dir, host; readonly int port; readonly RemoteCertificateValidationCallback check; readonly object gate = new object();
        readonly List<Mailbox> boxes = new List<Mailbox>(); public readonly OutlookBox Outlook;
        /// Unread messages that have come in since the last look, including while the computer was off.
        public Action<List<Message>> Arrived;

        public Post(string folder) : this(folder, "imap.gmail.com", 993, null, new OutlookBox(folder)) { }
        public Post(string folder, string h, int p, RemoteCertificateValidationCallback c, OutlookBox o)
        {
            dir = folder; host = h; port = p; check = c; Outlook = o; Outlook.Arrived = Pass; Directory.CreateDirectory(dir);
            Add("mail"); for (int n = 2; n <= 9; n++) if (File.Exists(Path.Combine(dir, "mail-" + n + ".dat"))) Add("mail-" + n);
        }
        /// An account can be in both Gmail and Outlook. While Outlook is open it speaks for the account, and Gmail does when it's closed.
        bool ByOutlook(string box) { return Outlook.State == "ok" && Outlook.On.Contains(box.ToLowerInvariant()); }
        static void Pair(List<Message> show, List<Message> other)
        {
            foreach (var m in show) foreach (var o in other)
                if (o.box == m.box && o.address == m.address && o.subject.Trim() == m.subject.Trim() && Math.Abs((Minute(o) - Minute(m)).TotalMinutes) <= 3) { m.twin = o.id; break; }
        }
        static DateTime Minute(Message m) { DateTime d; DateTime.TryParseExact(m.date + " " + m.time, "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out d); return d; }
        Mailbox Add(string stem) { var b = new Mailbox(dir, host, port, check, stem); b.Arrived = delegate(List<Message> got) { if (!ByOutlook(b.User)) Pass(got); }; lock (gate) boxes.Add(b); return b; }
        void Pass(List<Message> got) { if (Arrived != null) Arrived(got); }
        List<Mailbox> Boxes { get { lock (gate) return new List<Mailbox>(boxes); } }

        public string Json(string cases)
        {
            var sort = new Sorter(cases); var list = new List<Message>(); var each = new List<object>(); string state = "off", user = "", at = ""; var viaGmail = new List<Message>(); var viaOutlook = Outlook.List; var gmail = new HashSet<string>();
            foreach (var b in Boxes)
            {
                string s = b.State; if (s == "off") continue; var got = b.List; string mine = b.User.ToLowerInvariant(); gmail.Add(mine); if (ByOutlook(mine)) { viaGmail.AddRange(got); continue; } Pair(got, viaOutlook); each.Add(new Dictionary<string, object> { { "user", b.User }, { "via", "gmail" }, { "state", s }, { "wait", !b.Tried && s == "offline" }, { "at", b.At } });
                list.AddRange(got); if (user == "") { user = b.User; at = b.At; state = s; } else if (s == "signin" || state == "offline") state = s;
            }
            foreach (string u in Outlook.On) { if (gmail.Contains(u) && !ByOutlook(u)) continue; each.Add(new Dictionary<string, object> { { "user", u }, { "via", "outlook" }, { "state", Outlook.State }, { "wait", !Outlook.Tried && Outlook.State == "closed" }, { "at", Outlook.At } }); if (user == "") { user = u; at = Outlook.At; state = "ok"; } }
            viaOutlook.RemoveAll(m => gmail.Contains(m.box) && !ByOutlook(m.box)); Pair(viaOutlook, viaGmail); list.AddRange(viaOutlook); foreach (var m in list) sort.Sort(m); list.Sort((a, b) => string.CompareOrdinal(b.date + b.time + b.id, a.date + a.time + a.id));
            return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(new Dictionary<string, object> { { "state", state }, { "user", user }, { "at", at }, { "messages", list }, { "boxes", each }, { "outlook", new Dictionary<string, object> { { "state", Outlook.State }, { "all", Outlook.All } } } });
        }

        /// The same address again replaces its password. Returns "" or what went wrong.
        public string Connect(string u, string p)
        {
            u = u.Trim(); var all = Boxes; var b = all.Find(x => x.User.Equals(u, StringComparison.OrdinalIgnoreCase)) ?? all.Find(x => x.State == "off"); if (b != null) return b.Connect(u, p);
            for (int n = 2; n <= 9; n++) if (!File.Exists(Path.Combine(dir, "mail-" + n + ".dat")))
            {
                b = Add("mail-" + n); string error = b.Connect(u, p); if (error != "") lock (gate) boxes.Remove(b); return error;
            }
            return "That's the most Gmail accounts Case Desk can keep. Disconnect one first.";
        }

        public void Disconnect(string u = "")
        {
            foreach (var b in Boxes) if (u == "" || b.User.Equals(u, StringComparison.OrdinalIgnoreCase)) b.Disconnect();
            if (Outlook.On.Count > 0) Outlook.Use(u == "" ? new List<string>() : Outlook.On.FindAll(x => x != u.ToLowerInvariant()));
        }

        public void Check() { foreach (var b in Boxes) b.Check(); if (Outlook.On.Count > 0) { Outlook.Look(); Outlook.Tried = true; } }
        public string Link(string id) { foreach (var b in Boxes) { string l = b.Link(id); if (l != null) return l; } return null; }
    }
}
