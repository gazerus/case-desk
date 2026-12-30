// Case Desk updates: takes an update file, checks it is genuine, backs up the cases, builds it, tries it, then swaps it in.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace CaseDesk
{
    public class UpdateException : Exception { public UpdateException(string m) : base(m) { } }

    public class Updater
    {
        // Updates are signed with a private key that is kept with the project, never in the app. This is the public half.
        const string Modulus = "7VPfJgBhiHkc9E/l301cMFAg8hPn8MDgkZfehudTL09jJktsRsflL2PIVQf6KdrgeISzx0jInT/JxcIMp5bLi+QHiM3IX5AljLQk68cBwdIC4AchrWiVS8kqsuxkAuawt8wB7sm6gZd0a9RlYmlKXJflou7JRD+boUz9Zhg4EQpoVBRYY1DenJtewBVV5Zw8CG31FlxKn3stE3VU4hNiXViqrXfuvVkkLAH4hz5t4Sg9lCJ/6dk6H7TINN6jdTlNt5yinDcqw5aXurxtsaXI6zb/7U98hA4upF6aaXEpYAxnE/a49bR2EZC69jcbGe+96rBWlaCDYniecR6BpLB6iwuQWJFVg02HrRk0lJbqRZ2MP2eCW+7ejPsbQW6zCe+f7MEDT+NRfi5yGoi5SQ5xhh81TXEG/5f8OJoMRmMXa0SM1VpT5RYBFwbNwF89cy7GRIMfox0dJRvZNNsfkORszzCgoxlNL3jiPrhKiUOY3cgG8X3O33cXbdqcJYfRC7Xn";
        readonly string home, exe, compiler, runner; readonly Version current; readonly string modulus;
        readonly object busy = new object();
        // Where new versions are published. The check asks for one small file and sends nothing about the cases or the person.
        const string Site = "https://raw.githubusercontent.com/gazerus/case-desk/main/";
        const int MaxSize = 20 * 1024 * 1024;
        readonly string site; readonly RemoteCertificateValidationCallback check; DateTime looked = DateTime.MinValue; bool missed;
        volatile string latest = "", news = "";
        /// Called once the new version is in place, to hand over to it.
        public Action Swapped;
        public string Current { get { return current.ToString(2); } }

        public Updater(string homeFolder, string exePath, Version now) : this(homeFolder, exePath, now, Path.Combine(System.Runtime.InteropServices.RuntimeEnvironment.GetRuntimeDirectory(), "csc.exe"), "", Modulus, Site, null) { }
        public Updater(string homeFolder, string exePath, Version now, string csc, string run, string key, string from, RemoteCertificateValidationCallback c) { home = homeFolder; exe = exePath; current = now; compiler = csc; runner = run; modulus = key; site = from; check = c; }

        public string Json() { return new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(new Dictionary<string, object> { { "version", Current }, { "latest", latest }, { "news", news }, { "missed", missed }, { "checked", looked == DateTime.MinValue ? "" : looked.ToLocalTime().ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture) } }); }

        /// Looks for a newer version when the app starts and every 3 hours after that, or when asked. Returns "" or why it could not find out.
        public string Look(bool now)
        {
            if (!now && (DateTime.UtcNow - looked).TotalHours < 3) return "";
            try
            {
                var o = Due.Parse(Get("latest.json", 10000)) as Dictionary<string, object>; Version v; object n;
                if (o == null || !o.ContainsKey("version") || !Version.TryParse(o["version"] as string, out v)) { missed = true; return "The answer from GitHub was not readable."; }
                looked = DateTime.UtcNow; missed = false;
                bool newer = v.CompareTo(new Version(current.Major, current.Minor)) > 0;
                news = newer && o.TryGetValue("news", out n) ? n as string ?? "" : ""; latest = newer ? v.ToString(2) : "";
                return "";
            }
            catch (IOException e) { missed = true; return e.Message; }
        }

        /// The pop-up for a new version, or "" if there isn't one or it has been mentioned today.
        public string Notice(ICollection<string> told)
        {
            string v = latest; if (v == "" || told.Contains("version " + v)) return "";
            told.Add("version " + v); return "Case Desk " + v + " is ready. Click here, then Update now.";
        }

        public string InstallLatest()
        {
            string text;
            try { text = Get("CaseDesk.cdupdate", MaxSize); }
            catch (IOException) { throw new UpdateException("The update could not be downloaded. Check the internet connection and try again. Nothing was changed."); }
            return Install(text);
        }

        string Get(string name, int max)
        {
            var r = (HttpWebRequest)WebRequest.Create(site + name);
            r.AllowAutoRedirect = false; r.Timeout = r.ReadWriteTimeout = 20000; r.UserAgent = "CaseDesk";
            r.CachePolicy = new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
            if (check != null) r.ServerCertificateValidationCallback = check;
            try
            {
                using (var a = (HttpWebResponse)r.GetResponse()) using (var s = a.GetResponseStream()) using (var m = new MemoryStream())
                {
                    if (a.StatusCode != HttpStatusCode.OK) throw new IOException("Unexpected answer.");
                    var b = new byte[65536]; int n;
                    while ((n = s.Read(b, 0, b.Length)) > 0) { m.Write(b, 0, n); if (m.Length > max) throw new IOException("Too big."); }
                    return Encoding.UTF8.GetString(m.ToArray());
                }
            }
            catch (WebException e) { if (e.Response != null) e.Response.Close(); throw new IOException(e.Message); }
        }

        static string Str(Dictionary<string, object> d, string k) { object v; string s = d != null && d.TryGetValue(k, out v) ? v as string : null; if (s == null) throw new UpdateException("That is not a Case Desk update file. Nothing was changed."); return s; }

        Dictionary<string, object> Open(string text)
        {
            var o = Due.Parse(text) as Dictionary<string, object>; byte[] body, sig;
            string b = Str(o, "caseDeskUpdate"), g = Str(o, "signature");
            try { body = Convert.FromBase64String(b); sig = Convert.FromBase64String(g); } catch (FormatException) { throw new UpdateException("That update file is damaged. Download it again. Nothing was changed."); }
            bool genuine;
            using (var rsa = new RSACryptoServiceProvider())
            {
                rsa.PersistKeyInCsp = false;
                rsa.ImportParameters(new RSAParameters { Modulus = Convert.FromBase64String(modulus), Exponent = new byte[] { 1, 0, 1 } });
                try { genuine = rsa.VerifyData(body, "SHA256", sig); } catch (CryptographicException) { genuine = false; }
            }
            if (!genuine) throw new UpdateException("That file is damaged or is not a genuine Case Desk update, so it was refused. Nothing was changed.");
            return Due.Parse(Encoding.UTF8.GetString(body)) as Dictionary<string, object>;
        }

        /// Returns the new version number. Until the last step the working version is untouched.
        public string Install(string text)
        {
            lock (busy)
            {
                var u = Open(text); string v = Str(u, "version"); Version next;
                if (!Version.TryParse(v, out next)) throw new UpdateException("That update file has no version number. Nothing was changed.");
                if (next.CompareTo(new Version(current.Major, current.Minor)) <= 0) throw new UpdateException("You already have version " + Current + ", and that file is version " + v + ". Nothing was changed.");
                string work = Path.Combine(home, "update"), made = Path.Combine(work, "CaseDesk.exe");
                if (Directory.Exists(work)) Directory.Delete(work, true);
                Directory.CreateDirectory(work);
                object ready; string program = u.TryGetValue("program", out ready) ? ready as string : null; // a finished, signed program, for when updates no longer need building here
                var files = u["files"] as Dictionary<string, object>; if (files == null) throw new UpdateException("That update file is empty. Nothing was changed.");
                var args = new StringBuilder("-nologo -target:winexe -optimize+ -out:\"" + made + "\"");
                foreach (string r in Str(u, "references").Split(' ')) args.Append(" -r:").Append(r);
                foreach (var f in files)
                {
                    if (!Regex.IsMatch(f.Key, @"^[A-Za-z]+\.(cs|html|ico)$")) throw new UpdateException("That update file has something unexpected in it. Nothing was changed.");
                    string p = Path.Combine(work, f.Key); File.WriteAllBytes(p, Convert.FromBase64String((string)f.Value));
                    args.Append(f.Key.EndsWith(".cs") ? " \"" + p + "\"" : f.Key.EndsWith(".ico") ? " -win32icon:\"" + p + "\"" : " -resource:\"" + p + "\"," + f.Key);
                }
                if (program != null) File.WriteAllBytes(made, Convert.FromBase64String(program));
                else if (Run(compiler, args.ToString()) != 0 || !File.Exists(made)) throw new UpdateException("The new version could not be built on this computer. Nothing was changed." + (snag == "" ? "" : " The reason: " + snag));
                string data = Path.Combine(home, "data");
                if (Run(runner == "" ? made : runner, (runner == "" ? "" : "\"" + made + "\" ") + "/selftest \"" + data + "\"") != 0) throw new UpdateException("The new version did not pass its check on this computer, so it was not installed. Nothing was changed.");
                BackUp(data);
                string old = Path.ChangeExtension(exe, ".old");
                try
                {
                    if (File.Exists(old)) File.Delete(old);
                    File.Move(exe, old); // Windows lets a running program be renamed, though not overwritten
                    try { File.Move(made, exe); } catch (Exception) { File.Move(old, exe); throw; }
                }
                catch (IOException e) { throw new UpdateException("Windows would not let the new version be put in place: " + e.Message + " The current version still works."); }
                catch (UnauthorizedAccessException e) { throw new UpdateException("Windows would not let the new version be put in place: " + e.Message + " The current version still works."); }
                if (Swapped != null) Swapped();
                return v;
            }
        }

        void BackUp(string data)
        {
            if (!Directory.Exists(data)) return;
            string to = Path.Combine(home, "before updates", Brisbane.Now.ToString("yyyyMMdd-HHmmss") + " from " + Current);
            Directory.CreateDirectory(to);
            foreach (string f in Directory.GetFiles(data, "*.dat")) if (!Path.GetFileName(f).StartsWith("day-")) File.Copy(f, Path.Combine(to, Path.GetFileName(f)));
        }

        string snag = ""; // the first thing the compiler refused
        int Run(string file, string args)
        {
            snag = "";
            try
            {
                using (var p = Process.Start(new ProcessStartInfo(file, args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true }))
                {
                    p.OutputDataReceived += delegate(object sender, DataReceivedEventArgs a) { var hit = Regex.Match(a.Data ?? "", @"([A-Za-z]+\.cs\(\d+).*?(error CS\d+)"); if (hit.Success && snag == "") snag = hit.Groups[1].Value.Replace("(", " line ") + ", " + hit.Groups[2].Value + "."; };
                    p.BeginOutputReadLine();
                    if (!p.WaitForExit(90000)) { p.Kill(); return -1; }
                    p.WaitForExit(); // lets the last of its output arrive
                    return p.ExitCode;
                }
            }
            catch (System.ComponentModel.Win32Exception) { return -1; }
        }
    }
}
