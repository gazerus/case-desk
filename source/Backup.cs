// Case Desk: one backup of the cases and the case files, onto a drive that isn't part of this computer.
// Kept to C# 5 so the compiler that ships with Windows can build it.
//
// On the drive, in "Case Desk backup":
//   key.json (and a second copy)   the backup's own key, locked with a password
//   files\ab\<name>.cdb            one locked copy of each different file. Never changed or deleted once it is there
//   backups\<date time>.cdl        a locked list: the cases, and which copies make up the case files on that day
// So every backup is complete, only new or changed files are copied, and nothing that happens to a file later can reach an older backup.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace CaseDesk
{
    public class Drive { public string Path = "", Label = ""; public long Free, Total; public bool Usb; public string Why = ""; }

    /// Looks at the drives Windows has. Swapped for a stand-in when testing.
    public static class Drives
    {
        public static Func<IEnumerable<string>, List<Drive>> Find = Look;
        static readonly System.Text.RegularExpressions.Regex Cloud = new System.Text.RegularExpressions.Regex(@"one ?drive|google ?drive|dropbox|i-?cloud|\bbox\b|pcloud|mega ?sync|\bsync\b|nextcloud|proton ?drive", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        public static Func<string, long> Room = p => new DriveInfo(Path.GetPathRoot(p)).AvailableFreeSpace; // swapped in the tests
        public static Func<string, string> Format = p => new DriveInfo(Path.GetPathRoot(p)).DriveFormat;
        public static bool Clouded(string name) { return Cloud.IsMatch(name ?? ""); }

        static List<Drive> Look(IEnumerable<string> from)
        {
            var mine = new List<int>(); var letters = new List<string>();
            letters.Add(System.IO.Path.GetPathRoot(Environment.SystemDirectory)); foreach (string f in from) letters.Add(System.IO.Path.GetPathRoot(f));
            foreach (string l in letters) { int n, b; if (Ask(l, out n, out b)) mine.Add(n); }
            var sync = SyncRoots(); var list = new List<Drive>();
            foreach (var d in DriveInfo.GetDrives())
            {
                if (letters.Exists(l => string.Equals(l, d.Name, StringComparison.OrdinalIgnoreCase)) || d.DriveType == DriveType.CDRom || d.DriveType == DriveType.NoRootDirectory || d.DriveType == DriveType.Ram) continue;
                try
                {
                    if (!d.IsReady) continue;
                    var x = new Drive { Path = d.Name, Label = d.VolumeLabel, Free = d.AvailableFreeSpace, Total = d.TotalSize }; int n, b; bool known = Ask(d.Name, out n, out b);
                    x.Usb = d.DriveType == DriveType.Removable || known && (b == 7 || b == 4 || b == 12 || b == 13);
                    if (d.DriveType == DriveType.Network) x.Why = "It's on the network, not plugged in to this computer.";
                    else if (Clouded(x.Label) || sync.Exists(s => s.StartsWith(d.Name, StringComparison.OrdinalIgnoreCase) && s.TrimEnd('\\').Length <= 3)) x.Why = "It goes to the cloud.";
                    else if (known && mine.Contains(n)) x.Why = "It's part of the same disk as your files, so it would fail with them.";
                    else if (!known && !x.Usb) x.Why = "Windows doesn't say what kind of drive this is, so it could be a cloud drive.";
                    list.Add(x);
                }
                catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
            return list;
        }

        static List<string> SyncRoots() // folders Windows knows are kept in step with a cloud
        {
            var a = new List<string>();
            foreach (string v in new[] { "OneDrive", "OneDriveCommercial", "OneDriveConsumer" }) { string p = Environment.GetEnvironmentVariable(v); if (!string.IsNullOrEmpty(p)) a.Add(p); }
            try
            {
                using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\SyncRootManager"))
                    if (k != null) foreach (string s in k.GetSubKeyNames()) using (var u = k.OpenSubKey(s + @"\UserSyncRoots")) if (u != null) foreach (string n in u.GetValueNames()) { string p = u.GetValue(n) as string; if (!string.IsNullOrEmpty(p)) a.Add(p); }
            }
            catch (System.Security.SecurityException) { } catch (IOException) { } catch (UnauthorizedAccessException) { }
            return a;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateFile(string name, uint access, uint share, IntPtr sec, uint how, uint flags, IntPtr template);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool DeviceIoControl(IntPtr h, uint code, byte[] a, int an, byte[] b, int bn, out int got, IntPtr o);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        /// Which physical disk a drive letter is on, and how it is plugged in (7 is USB).
        static bool Ask(string letter, out int disk, out int bus)
        {
            disk = -1; bus = 0; if (string.IsNullOrEmpty(letter) || letter.Length < 2 || letter[1] != ':') return false;
            try
            {
                IntPtr h = CreateFile("\\\\.\\" + letter.Substring(0, 2), 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero); if (h == new IntPtr(-1)) return false;
                try
                {
                    int got; var b = new byte[12]; if (!DeviceIoControl(h, 0x2D1080, null, 0, b, b.Length, out got, IntPtr.Zero)) return false;
                    disk = BitConverter.ToInt32(b, 4); var d = new byte[1024];
                    if (DeviceIoControl(h, 0x2D1400, new byte[12], 12, d, d.Length, out got, IntPtr.Zero) && got >= 32) bus = BitConverter.ToInt32(d, 28);
                    return true;
                }
                finally { CloseHandle(h); }
            }
            catch (DllNotFoundException) { return false; } catch (EntryPointNotFoundException) { return false; }
        }
    }

    /// Locks and unlocks: AES-256, then HMAC-SHA256 over the result, so a wrong password or a damaged copy is always noticed.
    public class Vault
    {
        static readonly byte[] Mark = Encoding.ASCII.GetBytes("CDB1"); readonly byte[] enc, mac, id; public readonly byte[] Master;
        public const int Extra = 4 + 16 + 32;
        public Vault(byte[] master) { if (master == null || master.Length != 32) throw new IOException("Case Desk could not do that."); Master = master; enc = Sub("enc"); mac = Sub("mac"); id = Sub("id"); }
        byte[] Sub(string s) { using (var h = new HMACSHA256(Master)) return h.ComputeHash(Encoding.ASCII.GetBytes("case desk backup " + s)); }
        public static byte[] Random(int n) { var b = new byte[n]; using (var r = new RNGCryptoServiceProvider()) r.GetBytes(b); return b; }
        public static bool Same(byte[] a, byte[] b) { if (a.Length != b.Length) return false; int d = 0; for (int i = 0; i < a.Length; i++) d |= a[i] ^ b[i]; return d == 0; }

        /// Returns the name the content goes by: the same content always gets the same name, and the name says nothing about it.
        public string Lock(Stream from, Stream to, Func<int, bool> on)
        {
            byte[] iv = Random(16);
            using (var aes = new AesCryptoServiceProvider { KeySize = 256, Key = enc, IV = iv, Mode = CipherMode.CBC, Padding = PaddingMode.PKCS7 }) using (var t = aes.CreateEncryptor()) using (var m = new HMACSHA256(mac)) using (var n = new HMACSHA256(id))
            {
                Action<byte[], int> put = delegate(byte[] b, int k) { m.TransformBlock(b, 0, k, null, 0); to.Write(b, 0, k); };
                put(Mark, 4); put(iv, 16); var a = new byte[1 << 20]; var o = new byte[(1 << 20) + 16]; int have;
                while ((have = Fill(from, a)) == a.Length) { if (on != null && !on(have)) throw new OperationCanceledException(); n.TransformBlock(a, 0, have, null, 0); put(o, t.TransformBlock(a, 0, have, o, 0)); }
                if (on != null && !on(have)) throw new OperationCanceledException();
                n.TransformFinalBlock(a, 0, have); byte[] z = t.TransformFinalBlock(a, 0, have); put(z, z.Length); m.TransformFinalBlock(new byte[0], 0, 0); to.Write(m.Hash, 0, 32);
                return Hex(n.Hash);
            }
        }
        static int Fill(Stream s, byte[] b) { int n = 0, k; while (n < b.Length && (k = s.Read(b, n, b.Length - n)) > 0) n += k; return n; }
        static string Hex(byte[] b) { return BitConverter.ToString(b).Replace("-", "").ToLowerInvariant(); }

        /// Reads a locked copy from start to end and says whether every byte is as it was written.
        public bool Sound(Stream s, Func<int, bool> on)
        {
            long left = s.Length - 32; if (left < 36) return false; var b = new byte[1 << 20];
            using (var m = new HMACSHA256(mac))
            {
                while (left > 0) { int k = s.Read(b, 0, (int)Math.Min(b.Length, left)); if (k <= 0) return false; if (on != null && !on(k)) throw new OperationCanceledException(); m.TransformBlock(b, 0, k, null, 0); left -= k; }
                m.TransformFinalBlock(new byte[0], 0, 0); var z = new byte[32]; return Fill(s, z) == 32 && Same(z, m.Hash);
            }
        }

        public void Open(Stream s, Stream to, Func<int, bool> on)
        {
            if (!Sound(s, null)) throw new InvalidDataException("damaged");
            s.Position = 0; var head = new byte[20]; Fill(s, head); var iv = new byte[16]; Buffer.BlockCopy(head, 4, iv, 0, 16); for (int i = 0; i < 4; i++) if (head[i] != Mark[i]) throw new InvalidDataException("damaged");
            using (var aes = new AesCryptoServiceProvider { KeySize = 256, Key = enc, IV = iv, Mode = CipherMode.CBC, Padding = PaddingMode.PKCS7 }) using (var t = aes.CreateDecryptor()) using (var c = new CryptoStream(to, t, CryptoStreamMode.Write))
            {
                long left = s.Length - Extra; var b = new byte[1 << 20]; while (left > 0) { int k = s.Read(b, 0, (int)Math.Min(b.Length, left)); if (k <= 0) throw new InvalidDataException("damaged"); if (on != null && !on(k)) throw new OperationCanceledException(); c.Write(b, 0, k); left -= k; }
                c.FlushFinalBlock();
            }
        }
        public byte[] Lock(byte[] b) { using (var a = new MemoryStream(b)) using (var o = new MemoryStream()) { Lock(a, o, null); return o.ToArray(); } }
        public byte[] Open(byte[] b) { using (var a = new MemoryStream(b)) using (var o = new MemoryStream()) { Open(a, new Keep(o), null); return o.ToArray(); } }
        class Keep : Stream // CryptoStream closes what it writes to
        {
            readonly Stream s; public Keep(Stream x) { s = x; } public override bool CanRead { get { return false; } } public override bool CanSeek { get { return false; } } public override bool CanWrite { get { return true; } } public override long Length { get { return s.Length; } } public override long Position { get { return s.Position; } set { } }
            public override void Flush() { } public override int Read(byte[] b, int o, int n) { return 0; } public override long Seek(long o, SeekOrigin w) { return 0; } public override void SetLength(long v) { } public override void Write(byte[] b, int o, int n) { s.Write(b, o, n); }
        }
    }

    public class Backup
    {
        public const string Name = "Case Desk backup";
        static readonly byte[] Salt = Encoding.UTF8.GetBytes("CaseDesk.backup"); const int ShowMost = 200;
        readonly string known; readonly object gate = new object(); Thread worker; volatile bool stop;
        string state = "none", kind = "", error = ""; long did, all; int files, count; Dictionary<string, object> result;
        public Backup(string data) { known = Path.Combine(data, "backup-keys.dat"); }
        public bool Busy { get { return state == "busy"; } }

        static JavaScriptSerializer Js() { return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }; }
        static string Hold(string drive) { return Path.Combine(drive, Name); }
        static Dictionary<string, object> D(object o) { return o as Dictionary<string, object> ?? new Dictionary<string, object>(); }
        static string S(Dictionary<string, object> d, string k) { return Due.S(d, k); }
        static List<string> L(object o) { var a = new List<string>(); var e = o as System.Collections.IEnumerable; if (e != null && !(o is string)) foreach (object x in e) if (x is string) a.Add((string)x); return a; }

        // ---- keys: kept on this computer for this Windows sign-in, so a weekly backup needs no typing
        Dictionary<string, object> Keys() { try { return D(Js().DeserializeObject(Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(known), Salt, DataProtectionScope.CurrentUser)))); } catch (IOException) { } catch (CryptographicException) { } catch (ArgumentException) { } return new Dictionary<string, object>(); }
        void Remember(string id, byte[] master) { lock (gate) { var k = Keys(); k[id] = Convert.ToBase64String(master); File.WriteAllBytes(known + ".new", ProtectedData.Protect(Encoding.UTF8.GetBytes(Js().Serialize(k)), Salt, DataProtectionScope.CurrentUser)); if (File.Exists(known)) File.Replace(known + ".new", known, null); else File.Move(known + ".new", known); } }
        static Dictionary<string, object> KeyFile(string hold)
        {
            foreach (string n in new[] { "key.json", "key copy.json" }) try { var k = D(Js().DeserializeObject(File.ReadAllText(Path.Combine(hold, n)))); if (S(k, "id") != "" && S(k, "salt") != "" && S(k, "key") != "") return k; } catch (IOException) { } catch (ArgumentException) { } catch (InvalidOperationException) { } catch (UnauthorizedAccessException) { }
            return null;
        }
        static void WriteKey(string hold, Dictionary<string, object> k) { foreach (string n in new[] { "key.json", "key copy.json" }) { string at = Path.Combine(hold, n), t = at + ".part"; Put(t, new UTF8Encoding(false).GetBytes(Js().Serialize(k))); if (File.Exists(at)) { File.Copy(t, at, true); File.Delete(t); } else File.Move(t, at); } }
        static void Put(string at, byte[] b) { using (var f = new FileStream(at, FileMode.Create, FileAccess.Write)) { f.Write(b, 0, b.Length); f.Flush(true); } }
        static byte[] B(string s) { try { return Convert.FromBase64String(s); } catch (FormatException) { throw new IOException("Case Desk could not do that."); } }
        Vault Mine(string hold) { var k = KeyFile(hold); object m; return k != null && Keys().TryGetValue(S(k, "id"), out m) && m is string ? new Vault(B((string)m)) : null; }

        static List<string> Roots(object o)
        {
            var a = new List<string>();
            foreach (string r in L(o))
            {
                string p = r.Trim().Trim('"'); if (p == "" || p.StartsWith("\\\\") || p.StartsWith("//") || p.IndexOfAny(Path.GetInvalidPathChars()) >= 0 || !Path.IsPathRooted(p)) throw new IOException(r + " isn't a folder on this computer.");
                try { p = Path.GetFullPath(p); } catch (ArgumentException) { throw new IOException(r + " isn't a folder on this computer."); } catch (NotSupportedException) { throw new IOException(r + " isn't a folder on this computer."); }
                if (p.TrimEnd('\\', '/') == Path.GetPathRoot(p).TrimEnd('\\', '/')) throw new IOException("Choose the folder your case files are in, not a whole drive.");
                a.Add(p.TrimEnd('\\', '/'));
            }
            a.Sort((x, y) => x.Length.CompareTo(y.Length)); var b = new List<string>(); foreach (string p in a) if (!b.Exists(q => In(p, q))) b.Add(p); return b;
        }
        static List<string> Outs(object o) { var a = new List<string>(); foreach (string p in L(o)) a.AddRange(Roots(new[] { p })); return a; }
        static bool In(string p, string root) { return (p + Path.DirectorySeparatorChar).StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase); }

        Drive Pick(string path, IEnumerable<string> roots)
        {
            var d = Drives.Find(roots).Find(x => string.Equals(x.Path, path, StringComparison.OrdinalIgnoreCase)); if (d == null) throw new IOException("That drive isn't plugged in any more. Plug it in and try again.");
            if (d.Why != "") throw new IOException("Case Desk can't use that drive. " + d.Why); return d;
        }
        static List<string> Lists(string hold) { var a = new List<string>(); string p = Path.Combine(hold, "backups"); if (Directory.Exists(p)) foreach (string f in Directory.GetFiles(p, "*.cdl")) a.Add(Path.GetFileNameWithoutExtension(f)); a.Sort(StringComparer.Ordinal); a.Reverse(); return a; }
        static Dictionary<string, object> ReadList(string hold, Vault v, string name) { return D(Js().DeserializeObject(Encoding.UTF8.GetString(v.Open(File.ReadAllBytes(Path.Combine(hold, "backups", Files.Tidy(name) + ".cdl")))))); }
        static string Blob(string hold, string id) { if (id.Length != 64 || !System.Text.RegularExpressions.Regex.IsMatch(id, "^[0-9a-f]+$")) throw new InvalidDataException("damaged"); return Path.Combine(hold, "files", id.Substring(0, 2), id + ".cdb"); }
        static long Size(long plain) { return (plain / 16 + 1) * 16 + Vault.Extra; }

        public Dictionary<string, object> Do(Dictionary<string, object> o)
        {
            string what = S(o, "do"), drive = S(o, "drive"), hold = drive == "" ? "" : Hold(drive); var r = new Dictionary<string, object>();
            try
            {
                switch (what)
                {
                    case "state": break;
                    case "clear": lock (gate) if (!Busy) { state = "none"; kind = ""; error = ""; result = null; } break;
                    case "stop": stop = true; break;
                    case "drives":
                    {
                        var list = new List<object>(); var keys = Keys();
                        foreach (var d in Drives.Find(Roots(Get(o, "roots")))) { var k = d.Why == "" ? KeyFile(Hold(d.Path)) : null; var l = k == null ? null : Lists(Hold(d.Path)); list.Add(new Dictionary<string, object> { { "path", d.Path }, { "label", d.Label }, { "free", d.Free }, { "total", d.Total }, { "usb", d.Usb }, { "why", d.Why }, { "has", k != null }, { "known", k != null && keys.ContainsKey(S(k, "id")) }, { "salt", k == null ? Convert.ToBase64String(Vault.Random(16)) : S(k, "salt") }, { "last", l != null && l.Count > 0 ? l[0] : "" }, { "count", l == null ? 0 : l.Count } }); }
                        r["drives"] = list; break;
                    }
                    case "make": // a new backup on a drive that hasn't one yet
                    {
                        Pick(drive, new string[0]); if (KeyFile(hold) != null) throw new IOException("There's already a backup on that drive."); if (Directory.Exists(hold) && Directory.GetFileSystemEntries(hold).Length > 0) throw new IOException("There's already a \"" + Name + "\" folder on that drive, and Case Desk can't read it. Rename it or use another drive.");
                        var p = new Vault(B(S(o, "key"))); byte[] m = Vault.Random(32); string id = Guid.NewGuid().ToString("N"); Directory.CreateDirectory(Path.Combine(hold, "backups")); Directory.CreateDirectory(Path.Combine(hold, "files"));
                        Remember(id, m); WriteKey(hold, new Dictionary<string, object> { { "caseDeskBackup", 2 }, { "id", id }, { "salt", S(o, "salt") }, { "key", Convert.ToBase64String(p.Lock(m)) } });
                        File.WriteAllText(Path.Combine(hold, "Read me.txt"), "This is a locked backup made by Case Desk. Don't rename, change or delete anything in this folder.\r\n\r\nTo get things back: install Case Desk (github.com/gazerus/case-desk), open Settings, choose Restore a backup, and type the password.\r\n"); break;
                    }
                    case "unlock": // the password, on a computer that hasn't used this backup, or to check it's still known
                    {
                        var k = KeyFile(hold); if (k == null) throw new IOException("There's no Case Desk backup on that drive."); byte[] m;
                        try { m = new Vault(B(S(o, "key"))).Open(B(S(k, "key"))); } catch (InvalidDataException) { throw new IOException("That password isn't right."); }
                        Remember(S(k, "id"), m); break;
                    }
                    case "repass": // a new password for the same backup. Only a computer that already has the key can do this
                    {
                        var k = KeyFile(hold); var v = Mine(hold); if (k == null || v == null) throw new IOException("Type the old password first."); k["salt"] = S(o, "salt"); k["key"] = Convert.ToBase64String(new Vault(B(S(o, "key"))).Lock(v.Master)); WriteKey(hold, k); break;
                    }
                    case "lists": { Need(hold); r["lists"] = Lists(hold); break; }
                    case "look": // what is in one backup
                    {
                        var x = ReadList(hold, Need(hold), S(o, "list")); r["data"] = S(x, "data"); r["roots"] = L(Get(x, "roots")); int n = 0; var dirs = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase); var roots = L(Get(x, "roots"));
                        foreach (var f in Items(x)) { n++; string p = S(f, "p"), root = roots.Find(q => p.StartsWith(q, StringComparison.OrdinalIgnoreCase)) ?? "", at = root; dirs[at] = (dirs.ContainsKey(at) ? dirs[at] : 0) + 1; string[] bits = p.Substring(root.Length).TrimStart('\\', '/').Split('\\', '/'); for (int i = 0; i < Math.Min(3, bits.Length - 1); i++) { at = at + p[root.Length] + bits[i]; dirs[at] = (dirs.ContainsKey(at) ? dirs[at] : 0) + 1; } }
                        r["files"] = n; var dl = new List<object>(); var names = new List<string>(dirs.Keys); names.Sort(StringComparer.CurrentCultureIgnoreCase); foreach (string d in names) dl.Add(new Dictionary<string, object> { { "dir", d }, { "n", dirs[d] } }); r["dirs"] = dl; break;
                    }
                    case "start":
                    {
                        var outs = Outs(Get(o, "out")); foreach (string n in L(Get(o, "shared"))) { string sub = Share.Kind(n.Substring(0, Math.Max(0, n.IndexOf('|')))), file = Path.GetFileName(n.Substring(n.IndexOf('|') + 1)); if (file != "") outs.Add(Path.GetFullPath(Path.Combine(sub, file))); }
                        var roots = Roots(Get(o, "roots")); if (outs.Exists(x => roots.Exists(q => In(q, x)))) throw new IOException("The folder that holds all your case files can't come out of the backup."); if (roots.Count == 0) throw new IOException("Say which folder your case files are in."); string main = Roots(new[] { S(o, "main") }).Find(q => true) ?? roots[0]; foreach (string p in new[] { main }) if (!Directory.Exists(p)) throw new IOException("There is no folder called " + p + " on this computer.");
                        Pick(drive, roots); if (roots.Exists(p => In(hold, p))) throw new IOException("The backup can't go inside the folder it's backing up."); var v = Need(hold); string data = S(o, "data"); if (data == "") throw new IOException("Case Desk could not do that.");
                        at0 = hold; Run("backup", delegate { Make(hold, v, roots, data, outs); }); break;
                    }
                    case "check": { var v = Need(hold); at0 = hold; Run("check", delegate { Check(hold, v); }); break; }
                    case "restore":
                    {
                        var v = Need(hold); string to = Roots(new[] { S(o, "to") }).Find(q => true), dir = S(o, "dir"), list = S(o, "list");
                        if (to == null) throw new IOException("Say where the files should go."); if (Directory.Exists(to) && Directory.GetFileSystemEntries(to).Length > 0 || File.Exists(to)) throw new IOException("There's already something in " + to + ". Choose a new folder, so nothing you have now can be replaced.");
                        if (L(Get(o, "roots")).Exists(q => In(to, q.TrimEnd('\\', '/')))) throw new IOException("Choose a folder outside your case files, so nothing gets mixed up.");
                        if (Drives.Clouded(to)) throw new IOException("That folder goes to the cloud. Choose another one."); if (In(to, hold)) throw new IOException("Choose a folder on this computer.");
                        at0 = hold; Run("restore", delegate { Back(hold, v, list, dir, to); }); break;
                    }
                    default: throw new IOException("Case Desk could not do that.");
                }
            }
            catch (UnauthorizedAccessException) { throw new IOException("Windows wouldn't let Case Desk use that drive or folder."); }
            catch (InvalidDataException) { throw new IOException("That part of the backup is damaged. Try an older one."); }
            lock (gate) { r["state"] = state; r["kind"] = kind; r["error"] = error; r["did"] = Interlocked.Read(ref did); r["all"] = Interlocked.Read(ref all); r["file"] = files; r["of"] = count; if (result != null) r["result"] = result; }
            return r;
        }
        static object Get(Dictionary<string, object> d, string k) { object v; return d.TryGetValue(k, out v) ? v : null; }
        static IEnumerable<Dictionary<string, object>> Items(Dictionary<string, object> x) { var e = Get(x, "files") as System.Collections.IEnumerable; if (e != null) foreach (object f in e) { var d = f as Dictionary<string, object>; if (d != null) yield return d; } }
        Vault Need(string hold) { if (!Directory.Exists(hold)) throw new IOException("That drive isn't plugged in, or has no Case Desk backup on it."); var v = Mine(hold); if (v == null) throw new IOException("Type the backup's password first."); return v; }

        string at0 = ""; // the backup folder in use, to tell a missing drive from other trouble
        void Run(string what, Action go)
        {
            lock (gate)
            {
                if (Busy) throw new IOException("Case Desk is still working on the last one."); state = "busy"; kind = what; error = ""; result = null; stop = false; did = all = 0; files = count = 0;
                worker = new Thread(delegate()
                {
                    string why = "";
                    try { go(); }
                    catch (OperationCanceledException) { why = "It was stopped before it finished."; }
                    catch (InvalidDataException) { why = "Part of the backup on that drive is damaged."; }
                    catch (UnauthorizedAccessException) { why = "Windows wouldn't let Case Desk use that drive or folder."; }
                    catch (IOException e) { why = Full(e) ? "The drive is full." : e.Message; }
                    catch (CryptographicException) { why = "Part of the backup on that drive is damaged."; }
                    catch (Exception e) { why = "Case Desk ran into a problem: " + e.Message; } // a background job must never close the app
                    if (why != "" && !stop && !Directory.Exists(at0)) why = "The drive was unplugged or stopped answering.";
                    lock (gate) { error = why; state = why == "" ? "done" : "failed"; }
                }); worker.IsBackground = true; worker.Priority = ThreadPriority.BelowNormal; worker.Start();
            }
        }
        static bool Full(IOException e) { int h = Marshal.GetHRForException(e) & 0xFFFF; return h == 112 || h == 39; }
        bool On(int n) { Interlocked.Add(ref did, n); return !stop; }

        // ---- making one
        class Found { public string P; public long Size; public DateTime At; }
        static void Walk(DirectoryInfo at, List<Found> list, List<string[]> missed, string skip)
        {
            FileSystemInfo[] a; try { a = at.GetFileSystemInfos(); } catch (UnauthorizedAccessException) { missed.Add(new[] { at.FullName, "Windows wouldn't open this folder" }); return; } catch (IOException) { missed.Add(new[] { at.FullName, "This folder couldn't be opened" }); return; }
            foreach (var x in a)
            {
                var d = x as DirectoryInfo; var f = x as FileInfo; string n = x.Name.ToLowerInvariant();
                try
                {
                    if (d != null) { if ((d.Attributes & FileAttributes.ReparsePoint) != 0) missed.Add(new[] { d.FullName, "It's a link to somewhere else" }); else if (!string.Equals(d.FullName, skip, StringComparison.OrdinalIgnoreCase)) Walk(d, list, missed, skip); }
                    else if (f != null && !n.StartsWith("~$") && n != "desktop.ini" && n != "thumbs.db") list.Add(new Found { P = f.FullName, Size = f.Length, At = f.LastWriteTimeUtc });
                }
                catch (PathTooLongException) { missed.Add(new[] { at.FullName + Path.DirectorySeparatorChar + x.Name, "Its address is too long for Windows" }); }
                catch (IOException) { missed.Add(new[] { at.FullName + Path.DirectorySeparatorChar + x.Name, "It couldn't be opened" }); }
            }
        }

        void Make(string hold, Vault v, List<string> roots, string data, List<string> outs)
        {
            string name = Brisbane.Now.ToString("yyyy-MM-dd HH.mm.ss", System.Globalization.CultureInfo.InvariantCulture); var list = new List<Found>(); var missed = new List<string[]>();
            Mend(hold, v);
            foreach (string r in roots) if (Directory.Exists(r)) Walk(new DirectoryInfo(r), list, missed, hold); else missed.Add(new[] { r, "This folder isn't there any more" });
            Predicate<string> leave = p => outs.Exists(z => In(p, z)); list.RemoveAll(f => leave(f.P)); missed.RemoveAll(m => leave(m[0])); // finished cases
            var before = new Dictionary<string, Dictionary<string, object>>(StringComparer.OrdinalIgnoreCase); string last = "";
            foreach (string l in Lists(hold)) try { foreach (var f in Items(ReadList(hold, v, l))) if (!leave(S(f, "p"))) before[S(f, "p")] = f; last = l; break; } catch (InvalidDataException) { } // a damaged list is passed over, never used
            var need = new List<Found>(); var outp = new List<object>(); long bytes = 0;
            foreach (var f in list)
            {
                Dictionary<string, object> b; string id;
                if (before.TryGetValue(f.P, out b) && S(b, "t") == f.At.Ticks.ToString() && S(b, "s") == f.Size.ToString() && Get(b, "old") == null && Whole(hold, id = S(b, "i"), f.Size)) outp.Add(One(f, id, null)); else { need.Add(f); bytes += f.Size; }
            }
            // older USB sticks can't hold a file of 4 GB or more, and Windows only says they're full
            string form = ""; try { form = Drives.Format(hold); } catch (ArgumentException) { } catch (IOException) { } catch (UnauthorizedAccessException) { }
            if (form.StartsWith("FAT", StringComparison.OrdinalIgnoreCase)) foreach (var f in need.ToArray()) if (Size(f.Size) > 4294967295) { need.Remove(f); bytes -= f.Size; missed.Add(new[] { f.P, "It's over 4 GB, too big for the way this drive is set up (" + form + "). Use a drive set up as exFAT or NTFS" }); }
            Interlocked.Exchange(ref all, bytes * 2 + 1); lock (gate) count = need.Count; int fresh = 0;
            var room = new DriveInfoSafe(hold); if (last == "" && room.Free >= 0 && room.Free < bytes) throw new IOException("There isn't enough room on that drive. The files need " + Gb(bytes) + " and it has " + Gb(room.Free) + " free.");
            foreach (var f in need)
            {
                lock (gate) files++; long was = Interlocked.Read(ref did); string why = "";
                for (int go = 0; go < 2; go++) try { why = ""; outp.Add(One(f, Copy(hold, v, f, ref fresh), null)); break; }
                    catch (SourceException e) { why = e.Message; Interlocked.Exchange(ref did, was); if (go == 0 && e.Again) Thread.Sleep(1500); else break; }
                if (why != "")
                {
                    Dictionary<string, object> b; if (before.TryGetValue(f.P, out b)) { b["old"] = Get(b, "old") ?? last; outp.Add(b); why += ". The copy from the last backup was kept"; } missed.Add(new[] { f.P, why });
                }
                Interlocked.Exchange(ref did, was + f.Size * 2);
            }
            var now = new HashSet<string>(StringComparer.OrdinalIgnoreCase); foreach (var f in list) now.Add(f.P);
            // a folder or file that couldn't be looked at isn't gone: what the last backup had of it is kept
            foreach (var m in missed.ToArray()) { bool kept = false; foreach (var b in before) if (!now.Contains(b.Key) && (In(b.Key, m[0]) || string.Equals(b.Key, m[0], StringComparison.OrdinalIgnoreCase))) { b.Value["old"] = Get(b.Value, "old") ?? last; outp.Add(b.Value); now.Add(b.Key); kept = true; } if (kept) m[1] += ". What the last backup had of it was kept"; }
            int gone = 0; foreach (string p in before.Keys) if (!now.Contains(p) && roots.Exists(r => In(p, r))) gone++;
            var skipped = new List<object>(); foreach (var m in missed) skipped.Add(new Dictionary<string, object> { { "p", m[0] }, { "why", m[1] } });
            byte[] sealed_ = v.Lock(Encoding.UTF8.GetBytes(Js().Serialize(new Dictionary<string, object> { { "v", 1 }, { "at", name }, { "roots", roots }, { "data", data }, { "files", outp }, { "skipped", skipped } })));
            string at = Path.Combine(hold, "backups", name + ".cdl"); Directory.CreateDirectory(Path.GetDirectoryName(at)); Put(at + ".part", sealed_); if (!Vault.Same(File.ReadAllBytes(at + ".part"), sealed_)) throw new InvalidDataException("damaged"); File.Move(at + ".part", at);
            // read it back the way a restore would, and make sure every copy it names is there
            int bad = 0, n = 0; var x = ReadList(hold, v, name); if (S(x, "data") != data) throw new InvalidDataException("damaged"); foreach (var f in Items(x)) { n++; long s; if (!long.TryParse(S(f, "s"), out s) || !Whole(hold, S(f, "i"), s)) bad++; }
            if (bad > 0) throw new InvalidDataException("damaged");
            // only now, with a complete new backup on the drive, do finished cases come out of the older ones
            int took = 0; string outWhy = ""; if (outs.Count > 0) try { took = Clear(hold, v, leave); } catch (IOException) { outWhy = "x"; } catch (UnauthorizedAccessException) { outWhy = "x"; } catch (InvalidDataException) { outWhy = "x"; }
            lock (gate) result = new Dictionary<string, object> { { "took", took }, { "outWhy", outWhy }, { "name", name }, { "files", n }, { "copied", fresh }, { "gone", last == "" ? 0 : gone }, { "last", last }, { "missed", missed.Count }, { "list", skipped.GetRange(0, Math.Min(ShowMost, skipped.Count)) }, { "free", new DriveInfoSafe(hold).Free } };
        }
        /// Takes files out of every backup on the drive. A copy that a kept file also uses stays. The copies go first and the lists after,
        /// so if the drive is unplugged part way, the lists still name them and the next backup finishes the job.
        int Clear(string hold, Vault v, Predicate<string> leave)
        {
            var change = new Dictionary<string, Dictionary<string, object>>(); var go = new HashSet<string>(); var stay = new HashSet<string>(); var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string l in Lists(hold))
            {
                Dictionary<string, object> x; try { x = ReadList(hold, v, l); } catch (InvalidDataException) { continue; }
                var kept = new List<object>(); bool any = false; foreach (var f in Items(x)) if (leave(S(f, "p"))) { any = true; go.Add(S(f, "i")); paths.Add(S(f, "p")); } else { kept.Add(f); stay.Add(S(f, "i")); }
                var said = new List<object>(); foreach (object m in Get(x, "skipped") as System.Collections.IEnumerable ?? new object[0]) if (leave(S(D(m), "p"))) any = true; else said.Add(m);
                if (any) { x["files"] = kept; x["skipped"] = said; change[l] = x; }
            }
            go.ExceptWith(stay); string spare = Path.Combine(hold, "files", "new.part"); if (File.Exists(spare)) File.Delete(spare);
            foreach (string id in go) { string at = Blob(hold, id), dir = Path.GetDirectoryName(at); if (Directory.Exists(dir)) foreach (string f in Directory.GetFiles(dir, id + ".cdb*")) File.Delete(f); }
            foreach (var c in change)
            {
                string at = Path.Combine(hold, "backups", c.Key + ".cdl"); byte[] b = v.Lock(Encoding.UTF8.GetBytes(Js().Serialize(c.Value))); Put(at + ".part", b);
                if (!Vault.Same(File.ReadAllBytes(at + ".part"), b)) throw new InvalidDataException("damaged"); File.Delete(at); File.Move(at + ".part", at);
            }
            return paths.Count;
        }
        /// Finishes a list that was being replaced when the drive went away.
        static void Mend(string hold, Vault v)
        {
            string dir = Path.Combine(hold, "backups"); if (!Directory.Exists(dir)) return;
            foreach (string p in Directory.GetFiles(dir, "*.cdl.part")) { string at = p.Substring(0, p.Length - 5); bool good = false; if (!File.Exists(at)) try { v.Open(File.ReadAllBytes(p)); good = true; } catch (InvalidDataException) { } if (good) File.Move(p, at); else File.Delete(p); }
        }
        static Dictionary<string, object> One(Found f, string id, string old) { return new Dictionary<string, object> { { "p", f.P }, { "i", id }, { "s", f.Size.ToString() }, { "t", f.At.Ticks.ToString() } }; }
        static bool Whole(string hold, string id, long size) { try { var b = new FileInfo(Blob(hold, id)); return b.Exists && b.Length == Size(size); } catch (InvalidDataException) { return false; } }
        static string Gb(long n) { return n >= 1000000000 ? (n / 1e9).ToString("0.0") + " GB" : Math.Max(1, n / 1000000) + " MB"; }
        class DriveInfoSafe { public long Free = -1; public DriveInfoSafe(string p) { try { Free = Drives.Room(p); } catch (ArgumentException) { } catch (IOException) { } catch (UnauthorizedAccessException) { } } }
        class SourceException : Exception { public readonly bool Again; public SourceException(string m, bool again) : base(m) { Again = again; } }

        string Copy(string hold, Vault v, Found f, ref int fresh)
        {
            FileStream from; string part = Path.Combine(hold, "files", "new.part"), id;
            try { from = new FileStream(f.P, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16, FileOptions.SequentialScan); }
            catch (UnauthorizedAccessException) { throw new SourceException("Windows wouldn't let Case Desk read it", false); } catch (FileNotFoundException) { throw new SourceException("It was moved or deleted during the backup", false); } catch (DirectoryNotFoundException) { throw new SourceException("It was moved or deleted during the backup", false); } catch (PathTooLongException) { throw new SourceException("Its address is too long for Windows", false); } catch (IOException) { throw new SourceException("It's open in another program", true); }
            using (from) using (var to = new FileStream(part, FileMode.Create, FileAccess.Write)) { id = v.Lock(new Source(from), to, On); to.Flush(true); }
            var now = new FileInfo(f.P); if (!now.Exists || now.Length != f.Size || now.LastWriteTimeUtc != f.At || new FileInfo(part).Length != Size(f.Size)) { File.Delete(part); if (now.Exists) { f.Size = now.Length; f.At = now.LastWriteTimeUtc; } throw new SourceException("It was being changed during the backup", true); }
            string at = Blob(hold, id);
            if (File.Exists(at)) { bool ok; using (var s = File.OpenRead(at)) ok = v.Sound(s, On); if (ok) { File.Delete(part); return id; } File.Move(at, at + ".damaged-" + DateTime.UtcNow.Ticks); } // a copy that has gone bad is put aside and made again
            else using (var s = File.OpenRead(part)) if (!v.Sound(s, On)) throw new IOException("The drive didn't keep what was written to it. It may be failing, so use another one.");
            Directory.CreateDirectory(Path.GetDirectoryName(at)); File.Move(part, at); fresh++; return id;
        }
        /// Keeps trouble reading a case file apart from trouble with the drive.
        class Source : Stream
        {
            readonly Stream s; public Source(Stream x) { s = x; } public override bool CanRead { get { return true; } } public override bool CanSeek { get { return false; } } public override bool CanWrite { get { return false; } } public override long Length { get { return s.Length; } } public override long Position { get { return s.Position; } set { } }
            public override int Read(byte[] b, int o, int n) { try { return s.Read(b, o, n); } catch (IOException) { throw new SourceException("It couldn't be read. The file or this computer's disk may be damaged", true); } }
            public override void Flush() { } public override long Seek(long o, SeekOrigin w) { return 0; } public override void SetLength(long v) { } public override void Write(byte[] b, int o, int n) { }
        }

        // ---- reading every copy from start to end
        void Check(string hold, Vault v)
        {
            var uses = new Dictionary<string, string>(); var missed = new List<object>(); int lists = 0;
            foreach (string l in Lists(hold)) try { foreach (var f in Items(ReadList(hold, v, l))) { string i = S(f, "i"); if (!uses.ContainsKey(i)) uses[i] = S(f, "p"); } lists++; } catch (InvalidDataException) { missed.Add(new Dictionary<string, object> { { "p", "The backup from " + l }, { "why", "It's damaged. The others are separate" } }); }
            long total = 0; foreach (string i in uses.Keys) { var b = new FileInfo(Blob(hold, i)); if (b.Exists) total += b.Length; } Interlocked.Exchange(ref all, total + 1); lock (gate) count = uses.Count;
            foreach (var u in uses)
            {
                lock (gate) files++; string at = Blob(hold, u.Key), why = ""; if (!File.Exists(at)) why = "Its copy is missing"; else try { using (var s = File.OpenRead(at)) if (!v.Sound(s, On)) why = "Its copy is damaged"; } catch (IOException) { if (!Directory.Exists(hold)) throw new IOException("The drive was unplugged or stopped answering."); why = "Its copy couldn't be read"; }
                if (why != "") { missed.Add(new Dictionary<string, object> { { "p", u.Value }, { "why", why } }); if (File.Exists(at)) try { File.Move(at, at + ".damaged-" + DateTime.UtcNow.Ticks); } catch (IOException) { } } // so the next backup makes a good one
            }
            lock (gate) result = new Dictionary<string, object> { { "files", uses.Count }, { "lists", lists }, { "missed", missed.Count }, { "list", missed.GetRange(0, Math.Min(ShowMost, missed.Count)) } };
        }

        // ---- getting files back, always into a new folder
        void Back(string hold, Vault v, string list, string dir, string to)
        {
            var x = ReadList(hold, v, list); var roots = L(Get(x, "roots")); var pick = new List<Dictionary<string, object>>(); long total = 0, s;
            foreach (var f in Items(x)) if (dir == "" || S(f, "p").StartsWith(dir + "\\", StringComparison.OrdinalIgnoreCase) || S(f, "p").StartsWith(dir + "/", StringComparison.OrdinalIgnoreCase)) { pick.Add(f); if (long.TryParse(S(f, "s"), out s)) total += s; }
            if (pick.Count == 0) throw new IOException("There are no files there in that backup."); long free = new DriveInfoSafe(to).Free; if (free >= 0 && free < total) throw new IOException("There isn't enough room. The files need " + Gb(total) + ".");
            Interlocked.Exchange(ref all, total + 1); lock (gate) count = pick.Count; var missed = new List<object>(); int done = 0; Directory.CreateDirectory(to);
            foreach (var f in pick)
            {
                lock (gate) files++; string p = S(f, "p"), root = dir != "" ? Up(dir) : Up(roots.Find(q => p.StartsWith(q, StringComparison.OrdinalIgnoreCase)) ?? p), rel = p.Substring(root.Length).TrimStart('\\', '/').Replace('\\', Path.DirectorySeparatorChar), at = Path.GetFullPath(Path.Combine(to, rel)), why = "";
                if (!In(at, to)) continue; string old = S(f, "old");
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(at)); using (var b = File.OpenRead(Blob(hold, S(f, "i")))) using (var o = new FileStream(at, FileMode.CreateNew, FileAccess.Write)) v.Open(b, o, On);
                    long t; if (long.TryParse(S(f, "t"), out t)) File.SetLastWriteTimeUtc(at, new DateTime(t, DateTimeKind.Utc)); done++; if (old != "") why = "This is the copy from " + old + ", because the newer one couldn't be read that day";
                }
                catch (InvalidDataException) { why = "Its copy is damaged. Try an older backup"; try { File.Delete(at); } catch (IOException) { } }
                catch (FileNotFoundException) { why = "Its copy is missing. Try an older backup"; } catch (DirectoryNotFoundException) { why = "Its copy is missing. Try an older backup"; } catch (PathTooLongException) { why = "Its address is too long for Windows. Restore to a shorter folder"; }
                catch (IOException e) { if (Full(e)) throw; if (!Directory.Exists(hold)) throw new IOException("The drive was unplugged or stopped answering."); why = "It couldn't be written"; }
                if (why != "") missed.Add(new Dictionary<string, object> { { "p", p }, { "why", why } });
            }
            lock (gate) result = new Dictionary<string, object> { { "files", done }, { "to", to }, { "missed", missed.Count }, { "list", missed.GetRange(0, Math.Min(ShowMost, missed.Count)) } };
        }
        static string Up(string p) { int n = Math.Max(p.LastIndexOf('\\'), p.LastIndexOf('/')); return n < 0 ? "" : p.Substring(0, n); }
    }
}
