// Case Desk transcripts: runs Vibe's own transcription program on this computer and collects what each speaker said.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace CaseDesk
{
    /// Vibe comes with a program called vibe-server that answers on this computer only (127.0.0.1) and never goes online for a transcript.
    /// Case Desk starts its own copy, hands it one recording, and stops it again. Vibe's settings and models are read, never changed.
    public class Scribe
    {
        const string Exe = "vibe-server.exe", Id = "github.com.thewh1teagle.vibe";
        static readonly byte[] Salt = Encoding.UTF8.GetBytes("CaseDesk.transcript");
        public static readonly string[] Kinds = { ".mp3", ".wav", ".m4a", ".m4b", ".aac", ".flac", ".ogg", ".oga", ".opus", ".wma", ".amr", ".3gp", ".mp4", ".m4v", ".mkv", ".avi", ".mov", ".wmv", ".webm" };

        readonly string kept, scratch, config, models; readonly string[] places; readonly object gate = new object();
        Dictionary<string, object> job; Process run;
        /// Told when a transcript is finished or has failed: the surname, and whether it worked.
        public Action<string, bool> Over;

        public Scribe(string home) : this(home, Installed(), Path.Combine(Env(Environment.SpecialFolder.ApplicationData), Id, "app_config.json"), Path.Combine(Env(Environment.SpecialFolder.LocalApplicationData), Id)) { }
        public Scribe(string home, string[] where, string settings, string folder)
        {
            kept = Path.Combine(home, "data", "transcript.sealed"); scratch = Path.Combine(home, "transcribing"); places = where; config = settings; models = folder;
            Sweep(); // left behind if the computer went off part way through
            try { if (File.Exists(kept)) job = Json().Deserialize<Dictionary<string, object>>(Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(kept), Salt, DataProtectionScope.CurrentUser))); }
            catch (CryptographicException) { } catch (IOException) { } catch (ArgumentException) { }
        }

        static string Env(Environment.SpecialFolder f) { return Environment.GetFolderPath(f); }
        static JavaScriptSerializer Json() { return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }; }

        static string[] Installed()
        {
            var a = new List<string>();
            foreach (string hive in new[] { "HKEY_CURRENT_USER", "HKEY_LOCAL_MACHINE" })
                try { var v = Microsoft.Win32.Registry.GetValue(hive + @"\Software\Microsoft\Windows\CurrentVersion\Uninstall\vibe", "InstallLocation", null) as string; if (!string.IsNullOrEmpty(v)) a.Add(v.Trim().Trim('"')); }
                catch (System.Security.SecurityException) { } catch (IOException) { }
            a.Add(Path.Combine(Env(Environment.SpecialFolder.LocalApplicationData), "vibe")); a.Add(Path.Combine(Env(Environment.SpecialFolder.LocalApplicationData), "Programs", "vibe")); a.Add(Path.Combine(Env(Environment.SpecialFolder.ProgramFiles), "vibe"));
            return a.ToArray();
        }

        public bool Busy { get { lock (gate) return job != null && Due.S(job, "state") == "busy"; } }

        void Sweep() { try { if (Directory.Exists(scratch)) Directory.Delete(scratch, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }

        class Unready : IOException { public readonly string What; public Unready(string what, string why) : base(why) { What = what; } }
        class Kit { public string exe, folder, model, voices; public Dictionary<string, object> set; }

        /// Everything Vibe needs before it can type up an interview, or what is missing. Only looks at what is on this computer.
        Kit Ready(string told)
        {
            var k = new Kit { exe = Find(told), set = Settings() };
            k.folder = Due.S(k.set, "models_folder"); if (k.folder == "" || !Directory.Exists(k.folder)) k.folder = models;
            k.model = Due.S(k.set, "model.path"); if (k.model == "") k.model = Due.S(k.set, "prefs_model_path");
            if (k.model == "" || !File.Exists(k.model)) throw new Unready("model", "Vibe hasn't been set up yet. Open Vibe, transcribe something short once so it has what it needs, then try again.");
            string now = Path.Combine(k.folder, "nemotron-3-diarization-Q8_0.gguf"), before = Path.Combine(k.folder, "diar_streaming_sortformer_4spk-v2.q8_0.gguf"); k.voices = File.Exists(now) ? now : File.Exists(before) ? before : "";
            if (k.voices == "") throw new Unready("voices", "Vibe isn't set up to tell speakers apart yet. Open Vibe, turn on Recognize speakers, transcribe something short once, then try again.");
            return k;
        }

        static Version Number(string exe)
        {
            try { var v = FileVersionInfo.GetVersionInfo(Path.Combine(Path.GetDirectoryName(exe), "vibe.exe")); if (v.FileMajorPart > 0) return new Version(v.FileMajorPart, v.FileMinorPart, v.FileBuildPart); }
            catch (IOException) { } catch (ArgumentException) { }
            return null;
        }

        /// Looked at by itself, so a problem shows up before a recording is waiting. "what" is ok, none, old, model or voices.
        Dictionary<string, object> Check(string told)
        {
            var r = new Dictionary<string, object> { { "what", "ok" }, { "why", "" }, { "version", "" } };
            try
            {
                var v = Number(Find(told)); if (v != null) r["version"] = v.ToString();
                if (Path.GetFileName(Ready(told).voices).StartsWith("diar_") && v != null && v >= new Version(3, 3, 4)) throw new Unready("voices", Again);
            }
            catch (Unready e) { r["what"] = e.What; r["why"] = e.Message; }
            return r;
        }
        const string Again = "Vibe has been updated and needs one more download to tell speakers apart. Open Vibe, transcribe something short once with Recognize speakers on, then try again.";

        string Find(string told)
        {
            bool old = false; var look = new List<string>(); told = (told ?? "").Trim().Trim('"');
            if (told != "" && !told.StartsWith("\\\\") && !told.StartsWith("//") && told.IndexOfAny(Path.GetInvalidPathChars()) < 0 && Path.IsPathRooted(told)) look.Add(File.Exists(told) ? Path.GetDirectoryName(told) : told);
            look.AddRange(places);
            foreach (string d in look)
            {
                if (d.IndexOfAny(Path.GetInvalidPathChars()) >= 0) continue;
                string at = Path.Combine(d, Exe); if (File.Exists(at)) return at;
                if (File.Exists(Path.Combine(d, "vibe.exe"))) old = true;
            }
            throw new Unready(old ? "old" : "none", old ? "This Vibe is an older version that Case Desk can't use. Open Vibe, update it, then try again." : "Case Desk can't find Vibe on this computer.");
        }

        Dictionary<string, object> Settings()
        {
            try { if (File.Exists(config)) using (var f = new FileStream(config, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var r = new StreamReader(f)) return Due.Parse(r.ReadToEnd()) as Dictionary<string, object> ?? new Dictionary<string, object>(); }
            catch (IOException) { } catch (UnauthorizedAccessException) { }
            return new Dictionary<string, object>();
        }

        public object Do(Dictionary<string, object> o)
        {
            switch (Due.S(o, "do"))
            {
                case "state": break;
                case "check": return Check(Due.S(o, "vibe"));
                case "start": Start(Due.S(o, "path"), Due.S(o, "caseId"), Due.S(o, "name"), Due.S(o, "vibe")); break;
                case "lines": lock (gate) { if (job == null || Due.S(job, "state") != "done") throw new IOException("That transcript isn't ready."); return new Dictionary<string, object>(job); }
                case "stop":
                    lock (gate) { if (job != null && Due.S(job, "state") == "busy") { job["stopped"] = true; job = null; Kill(run); } } break;
                case "clear": // once it is saved as a Word file, or not wanted
                    lock (gate) { if (job != null && Due.S(job, "state") != "busy") { job = null; File.Delete(kept); } } break;
                default: throw new IOException("Case Desk could not do that.");
            }
            lock (gate)
            {
                var r = new Dictionary<string, object>(); if (job == null) { r["state"] = "none"; return r; }
                foreach (var k in job) if (k.Key != "lines") r[k.Key] = k.Value;
                return r;
            }
        }

        void Start(string path, string caseId, string name, string told)
        {
            path = (path ?? "").Trim().Trim('"');
            if (path == "" || path.StartsWith("\\\\") || path.StartsWith("//") || path.IndexOfAny(Path.GetInvalidPathChars()) >= 0 || !Path.IsPathRooted(path) || !File.Exists(path)) throw new IOException("That recording isn't on this computer.");
            if (Array.IndexOf(Kinds, Path.GetExtension(path).ToLowerInvariant()) < 0) throw new IOException("That isn't a sound or video recording.");
            var k = Ready(told);
            lock (gate)
            {
                if (job != null && Due.S(job, "state") == "busy") throw new IOException("Case Desk is already transcribing a recording. Wait for it to finish, or stop it first.");
                if (job != null && Due.S(job, "state") == "done") throw new IOException("A finished transcript is still waiting for you to say who each speaker is. Do that one first.");
                var f = new FileInfo(path);
                job = new Dictionary<string, object> { { "state", "busy" }, { "stage", "starting" }, { "progress", 0 }, { "path", path }, { "file", f.Name }, { "caseId", caseId }, { "name", name }, { "error", "" } };
            }
            var mine = job; var t = new Thread(delegate() { Work(mine, k.exe, k.set, k.folder, k.model, k.voices); }); t.IsBackground = true; t.Start();
        }

        class Trouble : Exception { public readonly string Code; public Trouble(string code, string why) : base(why) { Code = code; } }

        void Set(Dictionary<string, object> mine, string k, object v) { lock (gate) mine[k] = v; }

        [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint flags);
        static void Awake(bool on) { try { SetThreadExecutionState(on ? 0x80000001 : 0x80000000); } catch (DllNotFoundException) { } catch (EntryPointNotFoundException) { } } // so the computer doesn't go to sleep half way

        void Work(Dictionary<string, object> mine, string exe, Dictionary<string, object> set, string folder, string model, string voices)
        {
            string why = ""; Awake(true);
            try
            {
                bool cpu = Is(set, "model.noGpu") || Listed(set, model); List<object> lines;
                for (; ; )
                {
                    try { lines = Once(mine, exe, set, folder, model, voices, cpu); break; }
                    catch (Trouble e) // a graphics card that can't manage it is Vibe's most common failure, and the processor can always do it
                    {
                        if (cpu || Off(mine) || !(e.Code == "gone" || e.Code.StartsWith("gpu"))) throw;
                        cpu = true; Set(mine, "progress", 0);
                    }
                }
                if (lines.Count == 0) throw new Trouble("", "Vibe found no speech in that recording.");
                lock (gate)
                {
                    if (Off(mine)) return;
                    mine["lines"] = lines; mine["on"] = DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); mine["state"] = "done";
                    Directory.CreateDirectory(Path.GetDirectoryName(kept)); // kept, sealed, so a restart doesn't lose an hour's work
                    File.WriteAllBytes(kept, ProtectedData.Protect(Encoding.UTF8.GetBytes(Json().Serialize(mine)), Salt, DataProtectionScope.CurrentUser));
                }
            }
            catch (Trouble e) { why = e.Message; }
            catch (IOException e) { why = e.Message; } catch (UnauthorizedAccessException e) { why = e.Message; } catch (System.ComponentModel.Win32Exception e) { why = "Vibe could not be started. " + e.Message; }
            finally { Awake(false); }
            if (Off(mine)) return;
            if (why != "") lock (gate) if (Due.S(mine, "state") == "busy") { mine["state"] = "failed"; mine["error"] = why; }
            var tell = Over; if (tell != null) tell(Due.S(mine, "name"), Due.S(mine, "state") == "done");
        }

        bool Off(Dictionary<string, object> mine) { lock (gate) return Is(mine, "stopped"); }
        static bool Is(Dictionary<string, object> d, string k) { object v; return d.TryGetValue(k, out v) && v is bool && (bool)v; }
        static bool Listed(Dictionary<string, object> set, string model) // models Vibe has already found won't run on this graphics card
        {
            object v; var all = new List<object>(); if (set.TryGetValue("model.gpuOutOfMemoryModels", out v) && v is System.Collections.IEnumerable && !(v is string)) foreach (object x in (System.Collections.IEnumerable)v) all.Add(x);
            if (set.TryGetValue("model.gpuFailedModels", out v) && v is Dictionary<string, object> && ((Dictionary<string, object>)v).TryGetValue("models", out v) && v is System.Collections.IEnumerable && !(v is string)) foreach (object x in (System.Collections.IEnumerable)v) all.Add(x);
            foreach (object x in all) if (x is string && string.Equals((string)x, model, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// Case Desk is closing, so Vibe's program closes too.
        public void Halt() { lock (gate) { if (job != null) job["stopped"] = true; Kill(run); } Sweep(); }

        static void Kill(Process p)
        {
            if (p == null) return;
            try { if (!p.HasExited) { p.Kill(); p.WaitForExit(5000); } } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { }
        }

        List<object> Once(Dictionary<string, object> mine, string exe, Dictionary<string, object> set, string folder, string model, string voices, bool cpu)
        {
            Set(mine, "stage", "starting"); string tmp = Path.Combine(scratch, Guid.NewGuid().ToString("N")); Directory.CreateDirectory(tmp);
            var i = new ProcessStartInfo(exe, "serve --host 127.0.0.1 --port 0") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = Path.GetDirectoryName(exe), StandardOutputEncoding = Encoding.UTF8 };
            i.EnvironmentVariables["TEMP"] = tmp; i.EnvironmentVariables["TMP"] = tmp; i.EnvironmentVariables["RUST_LOG"] = "warn"; i.EnvironmentVariables["GGML_NO_BACKTRACE"] = "1";
            foreach (string k in new[] { "GGML_BACKEND_PATH", "VIBE_SERVER_ALLOW_LOCAL_PATH", "VIBE_SERVER_UNLOAD_TIMEOUT" }) i.EnvironmentVariables.Remove(k);
            string ff = Path.Combine(Path.GetDirectoryName(exe), "ffmpeg.exe"), chip = Due.S(set, "server.cpuVariant");
            if (File.Exists(ff)) i.EnvironmentVariables["VIBE_SERVER_FFMPEG_PATH"] = ff;
            if (chip == "avx2" || chip == "baseline" || chip == "sse") i.EnvironmentVariables["VIBE_SERVER_CPU_VARIANT"] = chip;
            int port = 0; string version = "";
            using (var ready = new ManualResetEvent(false))
            {
                Process p; lock (gate) { if (Is(mine, "stopped")) throw new Trouble("", ""); p = run = Process.Start(i); }
                try { p.PriorityClass = ProcessPriorityClass.BelowNormal; } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { } // so the rest of the computer stays usable
                var t1 = new Thread(delegate()
                {
                    try
                    {
                        string l; bool first = true;
                        while ((l = p.StandardOutput.ReadLine()) != null)
                        {
                            if (!first) continue;
                            var d = Due.Parse(l) as Dictionary<string, object>; if (d == null || Due.S(d, "status") != "ready") continue;
                            first = false; port = (int)Num(d, "port"); version = Due.S(d, "version"); ready.Set();
                        }
                    }
                    catch (IOException) { } catch (ObjectDisposedException) { } catch (InvalidOperationException) { }
                    try { ready.Set(); } catch (ObjectDisposedException) { }
                });
                var t2 = new Thread(delegate() { try { while (p.StandardError.ReadLine() != null) { } } catch (IOException) { } catch (ObjectDisposedException) { } catch (InvalidOperationException) { } });
                t1.IsBackground = t2.IsBackground = true; t1.Start(); t2.Start();
                try
                {
                    ready.WaitOne(60000); if (port <= 0) throw new Trouble("gone", "Vibe didn't start. Open Vibe to check it works, then try again.");
                    if (Path.GetFileName(voices).StartsWith("diar_") && Newer(version)) throw new Trouble("", Again);
                    string root = "http://127.0.0.1:" + port;
                    bool vad = model.EndsWith(".gguf", StringComparison.OrdinalIgnoreCase); // Vibe's newer kinds of model need a second small one, which finds the speech
                    try { var m = Post(root + "/v1/models/metadata", new Dictionary<string, object> { { "path", model } }); object cap; if (m != null && m.TryGetValue("capabilities", out cap) && cap is Dictionary<string, object>) vad = Is((Dictionary<string, object>)cap, "requires_vad"); } catch (Trouble e) { if (e.Code == "gone") throw; }
                    string ear = Path.Combine(folder, "ggml-silero-v6.2.0.bin"); if (vad && !File.Exists(ear)) throw new Trouble("", "Vibe is missing one of its downloads. Open Vibe, transcribe something short once, then try again.");
                    Set(mine, "stage", "loading");
                    var load = new Dictionary<string, object> { { "path", model } }; object g; if (cpu) load["no_gpu"] = true; if (set.TryGetValue("model.gpuDevice", out g) && g is int) load["gpu_device"] = g;
                    Post(root + "/v1/models/load", load);
                    return Send(mine, root, set, voices, vad ? ear : "");
                }
                finally { Kill(p); t1.Join(2000); t2.Join(2000); lock (gate) { if (run == p) run = null; } p.Close(); try { Directory.Delete(tmp, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
            }
        }

        static bool Newer(string v) { var a = v.TrimStart('v').Split('.', '-'); int x, y, z; return a.Length > 2 && int.TryParse(a[0], out x) && int.TryParse(a[1], out y) && int.TryParse(a[2], out z) && (x > 0 || y > 6 || y == 6 && z >= 15); } // the engine that came with Vibe 3.3.4

        static double Num(Dictionary<string, object> d, string k) { object v; if (!d.TryGetValue(k, out v) || v == null || v is string || v is bool) return -1; return Convert.ToDouble(v, CultureInfo.InvariantCulture); }

        static HttpWebRequest Ask(string url)
        {
            var r = (HttpWebRequest)WebRequest.Create(url); r.Method = "POST"; r.Proxy = null; r.AllowAutoRedirect = false; r.KeepAlive = false; r.ServicePoint.Expect100Continue = false;
            r.Timeout = Timeout.Infinite; r.ReadWriteTimeout = Timeout.Infinite; return r; // a long interview can take longer than the interview did
        }

        static Trouble Bad(WebException e)
        {
            var a = e.Response as HttpWebResponse; if (a == null) return new Trouble("gone", "Vibe stopped part way through. Close other programs and try again.");
            string text; using (a) using (var s = new StreamReader(a.GetResponseStream())) text = s.ReadToEnd();
            var d = Due.Parse(text) as Dictionary<string, object>; object x; var err = d != null && d.TryGetValue("error", out x) ? x as Dictionary<string, object> : null;
            return Say(err == null ? "" : Due.S(err, "code"), err == null ? text : Due.S(err, "message"));
        }

        static Trouble Say(string code, string message)
        {
            switch (code)
            {
                case "invalid_audio": return new Trouble(code, "Vibe couldn't read that recording. Check that it plays.");
                case "disk_full": return new Trouble(code, "This computer has run out of space. Free some up, then try again.");
                case "out_of_memory": return new Trouble(code, "This computer ran out of memory. Close other programs, or choose a smaller model in Vibe, then try again.");
            }
            message = (message ?? "").Trim(); if (message.Length > 200) message = message.Substring(0, 200) + "...";
            return new Trouble(code == "" && message.IndexOf("gpu", StringComparison.OrdinalIgnoreCase) >= 0 ? "gpu" : code, "Vibe had a problem. " + message);
        }

        static Dictionary<string, object> Post(string url, Dictionary<string, object> body)
        {
            byte[] b = Encoding.UTF8.GetBytes(Json().Serialize(body)); var r = Ask(url); r.ContentType = "application/json"; r.ContentLength = b.Length;
            try { using (var s = r.GetRequestStream()) s.Write(b, 0, b.Length); using (var a = r.GetResponse()) using (var s = new StreamReader(a.GetResponseStream())) return Due.Parse(s.ReadToEnd()) as Dictionary<string, object>; }
            catch (WebException e) { throw Bad(e); } catch (IOException) { throw new Trouble("gone", "Vibe stopped part way through. Close other programs and try again."); }
        }

        /// Hands over a copy of the recording and collects the words as they come. The recording itself is only ever read.
        List<object> Send(Dictionary<string, object> mine, string root, Dictionary<string, object> set, string voices, string ear)
        {
            string path = Due.S(mine, "path"), edge = "----casedesk" + Guid.NewGuid().ToString("N"); object v; var m = set.TryGetValue("transcription.modelOptions", out v) || set.TryGetValue("prefs_modal_args", out v) ? v as Dictionary<string, object> : null; if (m == null) m = new Dictionary<string, object>();
            var form = new List<string[]> { new[] { "stream", "true" }, new[] { "diarize_model", voices }, new[] { "language", Due.S(m, "lang") == "" ? "en" : Due.S(m, "lang") } };
            if (ear != "") form.Add(new[] { "vad_model", ear });
            if (Due.S(m, "init_prompt") != "") form.Add(new[] { "prompt", Due.S(m, "init_prompt") });
            foreach (string k in new[] { "n_threads", "best_of", "beam_size", "max_text_ctx" }) if (Num(m, k) > 0) form.Add(new[] { k, ((int)Num(m, k)).ToString(CultureInfo.InvariantCulture) });
            if (Num(m, "temperature") > 0) form.Add(new[] { "temperature", Num(m, "temperature").ToString(CultureInfo.InvariantCulture) });
            if (Due.S(m, "sampling_strategy") == "beam search") form.Add(new[] { "sampling_strategy", "beam_search" });
            var top = new StringBuilder(); foreach (var f in form) top.Append("--" + edge + "\r\nContent-Disposition: form-data; name=\"" + f[0] + "\"\r\n\r\n" + f[1] + "\r\n");
            top.Append("--" + edge + "\r\nContent-Disposition: form-data; name=\"file\"; filename=\"recording" + Path.GetExtension(path).ToLowerInvariant() + "\"\r\nContent-Type: application/octet-stream\r\n\r\n");
            byte[] a = Encoding.UTF8.GetBytes(top.ToString()), z = Encoding.UTF8.GetBytes("\r\n--" + edge + "--\r\n"); var lines = new List<object>(); bool whole = false;
            Set(mine, "stage", "preparing");
            try
            {
                FileStream rec; try { rec = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete); } catch (IOException) { throw new Trouble("", "That recording is open in another program. Close it and try again."); }
                using (rec)
                {
                    var r = Ask(root + "/v1/audio/transcriptions"); r.ContentType = "multipart/form-data; boundary=" + edge; r.AllowWriteStreamBuffering = false; r.ContentLength = a.Length + rec.Length + z.Length;
                    using (var s = r.GetRequestStream()) { s.Write(a, 0, a.Length); rec.CopyTo(s, 65536); s.Write(z, 0, z.Length); }
                    using (var w = r.GetResponse()) using (var s = new StreamReader(w.GetResponseStream(), Encoding.UTF8))
                    {
                        string l; var js = Json();
                        while ((l = s.ReadLine()) != null)
                        {
                            if (l.Trim() == "") continue;
                            var d = js.DeserializeObject(l) as Dictionary<string, object>; if (d == null) continue;
                            switch (Due.S(d, "type"))
                            {
                                case "stage": Set(mine, "stage", Due.S(d, "stage")); break;
                                case "progress": lock (gate) { mine["stage"] = "transcribing"; mine["progress"] = Math.Max(0, Math.Min(100, (int)Num(d, "progress"))); } break;
                                case "segment": string t = Due.S(d, "text").Trim(); if (t != "") lines.Add(new object[] { Math.Max(0, (int)Num(d, "start")), (int)Num(d, "speaker"), t }); break;
                                case "error": throw Say(Due.S(d, "code"), Due.S(d, "message"));
                                case "result": whole = true; break;
                            }
                        }
                    }
                }
            }
            catch (WebException e) { throw Bad(e); }
            catch (ArgumentException) { throw new Trouble("gone", "Vibe stopped part way through. Close other programs and try again."); } // half a line
            catch (IOException) { throw new Trouble("gone", "Vibe stopped part way through. Close other programs and try again."); }
            if (!whole) throw new Trouble("gone", "Vibe stopped part way through. Close other programs and try again.");
            return lines;
        }
    }
}
