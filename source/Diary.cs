// Case Desk calendar check: reads Google Calendar through its private iCal link. It can only read; it cannot add or change events.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace CaseDesk
{
    public class Event { public string date, time, text, meet; } // local yyyy-MM-dd and HH:mm ("" for all day)

    public class Diary
    {
        const int MaxSize = 30 * 1024 * 1024, Ahead = 370;
        readonly string file, home; readonly RemoteCertificateValidationCallback check;
        readonly object busy = new object(), gate = new object();
        string link = "", state = "off", at = ""; // off, ok, offline, refused
        List<Event> list = new List<Event>();

        public Diary(string folder) : this(folder, "https://calendar.google.com/calendar/ical/", null) { }
        public Diary(string folder, string start, RemoteCertificateValidationCallback c)
        {
            file = Path.Combine(folder, "calendar.dat"); home = start; check = c;
            if (!File.Exists(file)) return;
            try { link = Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(file), null, DataProtectionScope.CurrentUser)); state = "offline"; }
            catch (CryptographicException) { state = "refused"; }
        }

        public string Json()
        {
            lock (gate) return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(new Dictionary<string, object> { { "state", state }, { "at", at }, { "events", list } });
        }

        /// Tries the link first and only keeps it if it works. Returns "" or what went wrong.
        public string Connect(string url)
        {
            url = url.Trim();
            if (url.StartsWith(home) && url.Contains("/public/")) return "That is the public address. Copy the one called Secret address in iCal format.";
            if (!url.StartsWith(home) || !Regex.IsMatch(url, @"^[\x21-\x7e]+/private-[^/]+/basic\.ics$")) return "That doesn't look like the secret address. It starts with " + home + " and ends with basic.ics.";
            lock (busy)
            {
                List<Event> got;
                try { got = Look(url); }
                catch (UnauthorizedAccessException) { return "Google did not accept that address. Copy it again from the calendar's settings."; }
                catch (IOException) { return "Could not reach Google Calendar. Check the internet connection and try again."; }
                File.WriteAllBytes(file, ProtectedData.Protect(Encoding.UTF8.GetBytes(url), null, DataProtectionScope.CurrentUser));
                lock (gate) link = url;
                Keep(got); return "";
            }
        }

        public void Disconnect() { lock (busy) lock (gate) { File.Delete(file); link = at = ""; state = "off"; list = new List<Event>(); } }

        public void Check()
        {
            if (!Monitor.TryEnter(busy)) return;
            try
            {
                if (link == "") return;
                try { Keep(Look(link)); }
                catch (UnauthorizedAccessException) { lock (gate) state = "refused"; }
                catch (IOException) { lock (gate) state = "offline"; }
            }
            finally { Monitor.Exit(busy); }
        }

        void Keep(List<Event> got) { lock (gate) { list = got; state = "ok"; at = Brisbane.Now.ToString("HH:mm", CultureInfo.InvariantCulture); } }

        List<Event> Look(string url)
        {
            var r = (HttpWebRequest)WebRequest.Create(url);
            r.AllowAutoRedirect = false; r.Timeout = r.ReadWriteTimeout = 20000; r.AutomaticDecompression = DecompressionMethods.GZip;
            r.CachePolicy = new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
            if (check != null) r.ServerCertificateValidationCallback = check;
            try
            {
                using (var a = (HttpWebResponse)r.GetResponse())
                {
                    if (a.StatusCode != HttpStatusCode.OK) throw new UnauthorizedAccessException();
                    using (var s = a.GetResponseStream()) using (var m = new MemoryStream())
                    {
                        var b = new byte[65536]; int n;
                        while ((n = s.Read(b, 0, b.Length)) > 0) { m.Write(b, 0, n); if (m.Length > MaxSize) throw new IOException("The calendar is too big to read."); }
                        string text = Encoding.UTF8.GetString(m.ToArray());
                        if (!text.StartsWith("BEGIN:VCALENDAR")) throw new UnauthorizedAccessException();
                        return Read(text, Brisbane.Now.Date);
                    }
                }
            }
            catch (WebException e)
            {
                var a = e.Response as HttpWebResponse; int code = a == null ? 0 : (int)a.StatusCode; if (a != null) a.Close();
                if (code == 401 || code == 403 || code == 404 || code == 410) throw new UnauthorizedAccessException();
                throw new IOException(e.Message);
            }
        }

        /// One-off events from yesterday on. Repeating events are left out, as an interview is a single booking.
        /// The Google Meet link of an event, or "".
        static string Meet(Dictionary<string, string> e)
        {
            foreach (string k in new[] { "X-GOOGLE-CONFERENCE", "LOCATION", "DESCRIPTION" })
            {
                string s; var m = Regex.Match(e.TryGetValue(k, out s) ? s : "", @"https://meet\.google\.com/[a-z0-9-]{6,40}"); if (m.Success) return m.Value;
            }
            return "";
        }

        public static List<Event> Read(string text, DateTime today)
        {
            var o = new List<Event>(); Dictionary<string, string> e = null; int inner = 0;
            foreach (string l in Regex.Replace(text, @"\r?\n[ \t]", "").Split('\n'))
            {
                string s = l.TrimEnd('\r');
                if (s == "BEGIN:VEVENT") { e = new Dictionary<string, string>(); inner = 0; continue; }
                if (e == null) continue;
                if (s.StartsWith("BEGIN:")) { inner++; continue; } // an alarm inside the event has fields of its own
                if (s != "END:VEVENT" && s.StartsWith("END:")) { inner--; continue; }
                if (s == "END:VEVENT")
                {
                    DateTime at; bool allDay; string start;
                    if (!e.ContainsKey("RRULE") && !(e.ContainsKey("STATUS") && e["STATUS"].EndsWith(":CANCELLED")) && e.TryGetValue("DTSTART", out start) && When(start, out at, out allDay) && at >= today.AddDays(-1) && at < today.AddDays(Ahead))
                        o.Add(new Event { date = at.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), time = allDay ? "" : at.ToString("HH:mm", CultureInfo.InvariantCulture), text = (Plain(e, "SUMMARY") + " " + Plain(e, "DESCRIPTION") + " " + Plain(e, "LOCATION")).Trim(), meet = Meet(e) });
                    e = null; continue;
                }
                var m = Regex.Match(s, "^([A-Z-]+)[;:]"); if (inner == 0 && m.Success) e[m.Groups[1].Value] = s;
            }
            return o;
        }

        static string Plain(Dictionary<string, string> e, string k)
        {
            string s; if (!e.TryGetValue(k, out s)) return "";
            var m = Regex.Match(s, "^[A-Z-]+(?:;[A-Z-]+=(?:\"[^\"]*\"|[^:;]*))*:(.*)$"); if (!m.Success) return "";
            s = Regex.Replace(m.Groups[1].Value, @"\\(.)", x => x.Groups[1].Value == "n" || x.Groups[1].Value == "N" ? " " : x.Groups[1].Value);
            return s.Length > 2000 ? s.Substring(0, 2000) : s;
        }

        static readonly Dictionary<string, string> Zones = new Dictionary<string, string> { { "Australia/Brisbane", "E. Australia Standard Time" }, { "Australia/Lindeman", "E. Australia Standard Time" }, { "Australia/Sydney", "AUS Eastern Standard Time" }, { "Australia/Melbourne", "AUS Eastern Standard Time" }, { "Australia/Canberra", "AUS Eastern Standard Time" }, { "Australia/Hobart", "Tasmania Standard Time" }, { "Australia/Adelaide", "Cen. Australia Standard Time" }, { "Australia/Darwin", "AUS Central Standard Time" }, { "Australia/Perth", "W. Australia Standard Time" } };

        static bool When(string line, out DateTime at, out bool allDay)
        {
            string v = line.Substring(line.LastIndexOf(':') + 1); allDay = v.Length == 8;
            var inv = CultureInfo.InvariantCulture;
            if (allDay) return DateTime.TryParseExact(v, "yyyyMMdd", inv, DateTimeStyles.None, out at);
            if (v.EndsWith("Z")) return DateTime.TryParseExact(v, "yyyyMMdd'T'HHmmss'Z'", inv, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out at) && Brisbane.From(ref at);
            if (!DateTime.TryParseExact(v, "yyyyMMdd'T'HHmmss", inv, DateTimeStyles.None, out at)) return false;
            var z = Regex.Match(line, "TZID=\"?([^:;\"]+)"); string id;
            if (z.Success && Zones.TryGetValue(z.Groups[1].Value, out id))
                foreach (string name in new[] { id, z.Groups[1].Value })
                    try { at = TimeZoneInfo.ConvertTimeToUtc(at, TimeZoneInfo.FindSystemTimeZoneById(name)); Brisbane.From(ref at); break; }
                    catch (TimeZoneNotFoundException) { } catch (InvalidTimeZoneException) { } catch (ArgumentException) { }
            return true;
        }
    }
}
