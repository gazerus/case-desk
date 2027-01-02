// Case Desk files: putting files away in case folders, reading and saving documents, and the one-time download of the name finder.
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace CaseDesk
{
    /// Everything here happens because a button was clicked. Nothing is ever overwritten or deleted. Discarding moves something into the Discarded folder in the case.
    public static class Files
    {
        const int Most = 3000; const long Biggest = 100 * 1024 * 1024;
        public static string Downloads = FindDownloads();

        static string FindDownloads() // people can move this folder, and Windows notes where in the registry
        {
            string home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
            try { var v = Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Shell Folders", "{374DE290-123F-4565-9164-39C4925E467B}", null) as string; if (!string.IsNullOrEmpty(v) && Directory.Exists(v)) return v; }
            catch (System.Security.SecurityException) { } catch (IOException) { }
            return home;
        }

        static string Full(string p)
        {
            p = (p ?? "").Trim().Trim('"');
            if (p == "" || p.StartsWith("\\\\") || p.StartsWith("//") || p.IndexOfAny(Path.GetInvalidPathChars()) >= 0 || !Path.IsPathRooted(p)) throw new IOException("That isn't a folder or file on this computer.");
            try { return Path.GetFullPath(p); } catch (ArgumentException) { throw new IOException("That address isn't one Windows can use."); } catch (NotSupportedException) { throw new IOException("That address isn't one Windows can use."); }
        }
        static string Folder(string p) { p = Full(p); if (!Directory.Exists(p)) throw new IOException("There is no folder called " + p + " on this computer."); return p; }
        static string Existing(string p) { p = Full(p); if (!File.Exists(p)) throw new IOException(Path.GetFileName(p) + " isn't there any more."); return p; }

        /// A file name Windows will take, with no folders in it.
        public static string Tidy(string name)
        {
            var b = new StringBuilder();
            foreach (char ch in name ?? "") b.Append(ch < 32 || "<>:\"/\\|?*".IndexOf(ch) >= 0 ? ' ' : ch);
            string n = System.Text.RegularExpressions.Regex.Replace(b.ToString(), " +", " ").Trim(' ', '.');
            if (n.Length > 150) { string e = Path.GetExtension(n); n = n.Substring(0, 150 - e.Length).Trim(' ', '.') + e; }
            if (n == "") throw new IOException("Type a name for the file.");
            if (System.Text.RegularExpressions.Regex.IsMatch(n, @"^(con|prn|aux|nul|com\d|lpt\d)(\.|$)", System.Text.RegularExpressions.RegexOptions.IgnoreCase)) n = "_" + n;
            return n;
        }
        static string Free(string dir, string name)
        {
            name = Tidy(name); string at = Path.Combine(dir, name);
            for (int n = 2; File.Exists(at) || Directory.Exists(at); n++) at = Path.Combine(dir, Path.GetFileNameWithoutExtension(name) + " (" + n + ")" + Path.GetExtension(name));
            return at;
        }
        /// Puts a file that has just been taken out of an email where it belongs. Nothing is ever replaced: the same file again is left alone, and a different one gets a number.
        public static Dictionary<string, object> Put(string from, string dir, string sub, string name)
        {
            var r = new Dictionary<string, object>();
            try
            {
                dir = Under(dir, sub); for (string up = dir; up != null; up = Path.GetDirectoryName(up)) if (Share.Same(up)) throw new IOException("Claude can see that folder, so attachments can't go there. Choose another one.");
                name = Tidy(name); string at = Path.Combine(dir, name);
                for (int n = 2; File.Exists(at) || Directory.Exists(at); n++)
                {
                    if (File.Exists(at) && Alike(from, at)) { r["state"] = "there"; r["name"] = Path.GetFileName(at); r["path"] = at; return r; }
                    at = Path.Combine(dir, Path.GetFileNameWithoutExtension(name) + " (" + n + ")" + Path.GetExtension(name));
                }
                long size = new FileInfo(from).Length; File.Move(from, at); if (new FileInfo(at).Length != size) throw new IOException("It didn't save properly. Check there's room on the disk.");
                r["state"] = "saved"; r["name"] = Path.GetFileName(at); r["path"] = at; return r;
            }
            catch (UnauthorizedAccessException) { r["why"] = "Windows won't let Case Desk save in that folder."; }
            catch (PathTooLongException) { r["why"] = "The file name and folder together are too long for Windows. Use a shorter name."; }
            catch (DirectoryNotFoundException) { r["why"] = "That folder isn't there any more."; }
            catch (FileNotFoundException) { r["why"] = "Outlook couldn't save it."; }
            catch (IOException e) { int h = System.Runtime.InteropServices.Marshal.GetHRForException(e) & 0xFFFF; r["why"] = h == 112 || h == 39 ? "The disk is full." : e.Message; }
            r["state"] = "failed"; return r;
        }
        static bool Alike(string a, string b)
        {
            try
            {
                using (var x = new FileStream(a, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var y = new FileStream(b, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    if (x.Length != y.Length) return false; var p = new BufferedStream(x, 1 << 16); var q = new BufferedStream(y, 1 << 16); int k;
                    while ((k = p.ReadByte()) >= 0) if (k != q.ReadByte()) return false; return true;
                }
            }
            catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } // open in another program and can't be compared, so it is kept apart
        }
        static bool Skip(FileSystemInfo f)
        {
            if ((f.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0) return true;
            string n = f.Name.ToLowerInvariant();
            return n.StartsWith("~$") || n.StartsWith(".") || n.EndsWith(".crdownload") || n.EndsWith(".partial") || n.EndsWith(".part") || n.EndsWith(".tmp") || n.EndsWith(".download") || n == "desktop.ini";
        }
        static bool Link(FileSystemInfo f) { return (f.Attributes & FileAttributes.ReparsePoint) != 0 && f is DirectoryInfo; }

        static Dictionary<string, object> One(FileInfo f, string root)
        {
            string rel = f.FullName.Substring(root.TrimEnd('\\', '/').Length + 1);
            return new Dictionary<string, object> { { "path", f.FullName }, { "name", f.Name }, { "in", (Path.GetDirectoryName(rel) ?? "").Replace('/', '\\') }, { "size", f.Length }, { "at", f.LastWriteTime.ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture) } };
        }

        /// The files and folders under a folder, leaving out the one shared with Claude.
        static void Walk(DirectoryInfo at, string root, int deep, List<object> files, List<string> dirs, ref int left)
        {
            FileSystemInfo[] all;
            try { all = at.GetFileSystemInfos(); } catch (UnauthorizedAccessException) { return; } catch (IOException) { return; }
            Array.Sort(all, (a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase));
            foreach (var x in all)
            {
                if (Skip(x)) continue;
                if (--left < 0) return;
                var d = x as DirectoryInfo;
                if (d == null) { files.Add(One((FileInfo)x, root)); continue; }
                if (Share.Same(d.FullName) || Link(d)) continue;
                dirs.Add(d.FullName.Substring(root.TrimEnd('\\', '/').Length + 1).Replace('/', '\\'));
                if (deep > 1) Walk(d, root, deep - 1, files, dirs, ref left);
            }
        }

        const string Out = "Discarded";
        /// Moves a file or a whole folder. If the name is taken, both are kept and this one gets a number.
        static string Shift(string from, string dir, string name)
        {
            bool folder = Directory.Exists(from); string at = Path.Combine(dir, Tidy(name));
            if (!folder) at = Free(dir, name); else for (int n = 2; File.Exists(at) || Directory.Exists(at); n++) at = Path.Combine(dir, Tidy(name) + " (" + n + ")");
            try { if (folder) Directory.Move(from, at); else File.Move(from, at); }
            catch (PathTooLongException) { throw new IOException("The name and folder together are too long for Windows, so nothing was moved."); }
            catch (IOException) { throw new IOException(Path.GetFileName(from) + " couldn't be moved. " + (folder ? "Something in it" : "It") + " may be open in another program. Close it and try again."); }
            return at;
        }
        /// Something inside a case folder that may be discarded. Never the case folder itself, the blank templates, or anything Claude's folder is part of.
        static string Mine(string dir, string path)
        {
            dir = Folder(dir).TrimEnd('\\', '/'); path = Full(path).TrimEnd('\\', '/');
            if (!File.Exists(path) && !Directory.Exists(path)) throw new IOException("That isn't there any more.");
            if (Path.GetPathRoot(dir).TrimEnd('\\', '/') == dir || Share.Within(dir, path) || !Share.Within(path, dir)) throw new IOException("Case Desk only discards things inside the case's own folder.");
            foreach (string part in path.Split('\\', '/')) if (part.Trim().Equals("Resources", StringComparison.OrdinalIgnoreCase)) throw new IOException("Case Desk never moves anything in Resources.");
            if (Share.Within(path, Share.Dir) || Share.Within(Share.Dir, path)) throw new IOException("That is part of the folder shared with Claude, so it can't be discarded here.");
            for (string up = path; up != null && up.Length >= dir.Length; up = Path.GetDirectoryName(up)) if (Directory.Exists(up) && (File.GetAttributes(up) & FileAttributes.ReparsePoint) != 0) throw new IOException("That is a link to a folder somewhere else, so Case Desk won't move it.");
            if (Share.Within(path, Path.Combine(dir, Out))) throw new IOException("That has been discarded already.");
            return path;
        }
        /// Counts everything, hidden files too, so nothing goes that the person wasn't told about.
        static void Inside(DirectoryInfo at, string root, List<string> names, ref int dirs)
        {
            FileSystemInfo[] all; try { all = at.GetFileSystemInfos(); } catch (UnauthorizedAccessException) { throw new IOException("Windows won't let Case Desk look at everything in that folder, so it can't be discarded here."); }
            foreach (var x in all)
            {
                var d = x as DirectoryInfo;
                if (d == null) { names.Add(x.FullName.Substring(root.Length + 1)); continue; }
                if ((d.Attributes & FileAttributes.ReparsePoint) != 0) throw new IOException("There is a link to another folder in it, so Case Desk won't move it.");
                dirs++; Inside(d, root, names, ref dirs);
            }
        }

        static string Under(string dir, string sub) // a folder inside the case folder, never above it
        {
            dir = Folder(dir); sub = (sub ?? "").Trim(); if (sub == "") return dir;
            string to = dir;
            foreach (string part in sub.Split('\\', '/')) { if (part.Trim() == "") continue; if (part.Trim() == "..") throw new IOException("Choose a folder inside the case folder."); to = Path.Combine(to, Tidy(part)); }
            Directory.CreateDirectory(to); return to;
        }

        /// Looks for a Templates folder near the case: in its own folder, then the ones around it, up to the client company's.
        public static string Templates(string near, string stop)
        {
            if (near == "" || !Directory.Exists(near)) return "";
            int left = Most; string spare = ""; bool own = true;
            for (var at = new DirectoryInfo(Full(near)); at != null && at.Parent != null && at.Parent.Parent != null && !(stop != "" && string.Equals(at.FullName.TrimEnd('\\', '/'), stop.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase)); at = at.Parent) // stops below the folder that holds every company
            {
                var level = new List<DirectoryInfo> { at };
                for (int deep = 0; deep < 3; deep++)
                {
                    var next = new List<DirectoryInfo>();
                    foreach (var d in level)
                    {
                        DirectoryInfo[] all; try { all = d.GetDirectories(); } catch (UnauthorizedAccessException) { continue; } catch (IOException) { continue; }
                        foreach (var x in all)
                        {
                            if (Skip(x) || Link(x) || Share.Same(x.FullName)) continue;
                            if (System.Text.RegularExpressions.Regex.IsMatch(x.Name, @"\btemplates?\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                            {
                                if (string.Equals(d.Name, "Resources", StringComparison.OrdinalIgnoreCase)) return x.FullName; // the client's masters
                                if (spare == "" && (own || !Numbered(x.Name)) && HasWord(x)) spare = x.FullName; continue; // a numbered one belongs to a single case
                            }
                            if (--left < 0) return spare;
                            next.Add(x);
                        }
                    }
                    level = next;
                }
                own = false; if (spare != "" && !Numbered(Path.GetFileName(spare))) return spare;
            }
            return spare;
        }
        static bool Numbered(string n) { return n.Length > 0 && char.IsDigit(n[0]); }
        static bool HasWord(DirectoryInfo d)
        {
            try { foreach (var f in d.GetFiles("*.do*", SearchOption.AllDirectories)) if (!Skip(f)) return true; } catch (UnauthorizedAccessException) { } catch (IOException) { } return false;
        }

        public static object Do(Dictionary<string, object> o, Action<string> open)
        {
            string what = Due.S(o, "do"); var r = new Dictionary<string, object>();
            switch (what)
            {
                case "list":
                {
                    string dir = Folder(Due.S(o, "dir")); var files = new List<object>(); var dirs = new List<string>(); int left = Most;
                    Walk(new DirectoryInfo(dir), dir, 5, files, dirs, ref left);
                    r["files"] = files; r["dirs"] = dirs; r["cut"] = left < 0; break;
                }
                case "beside": // the names of the folders where a new case folder would go
                {
                    string dir = Full(Due.S(o, "dir")); var names = new List<string>(); bool there = Directory.Exists(dir);
                    if (there) try { foreach (var d in new DirectoryInfo(dir).GetDirectories()) if (!Skip(d) && !Share.Same(d.FullName) && names.Count < Most) names.Add(d.Name); } catch (UnauthorizedAccessException) { throw new IOException("Windows won't let Case Desk look in " + dir + "."); }
                    r["there"] = there; r["names"] = names; break;
                }
                case "mkcase": // a new case folder with its usual folders inside. If the name is taken, nothing is touched
                {
                    string dir = Full(Due.S(o, "dir")), up = Path.GetDirectoryName(dir), name = Tidy(Due.S(o, "name")), at = Path.Combine(dir, name);
                    if (up == null) throw new IOException("Choose a folder to put it in, such as C:\\PIWORK\\Company.");
                    if (Share.Same(dir) || Share.Same(up)) throw new IOException("Claude can see that folder. Choose the client company's folder instead.");
                    if (!Directory.Exists(dir) && !Directory.Exists(up)) throw new IOException("There is no folder called " + up + " on this computer.");
                    if (Directory.Exists(at) || File.Exists(at)) throw new IOException("There is already a folder called " + name + " there, so nothing was made. Click \"It already has a folder\" to use it.");
                    var subs = new List<string>(); object l; if (o.TryGetValue("subs", out l) && l is System.Collections.IEnumerable && !(l is string)) foreach (object s in (System.Collections.IEnumerable)l) if (s is string && ((string)s).Trim() != "" && subs.Count < 30) subs.Add(Tidy((string)s));
                    try { Directory.CreateDirectory(at); foreach (string s in subs) Directory.CreateDirectory(Path.Combine(at, s)); }
                    catch (UnauthorizedAccessException) { throw new IOException("Windows won't let Case Desk make a folder in " + dir + "."); }
                    r["path"] = at; r["name"] = name; break;
                }
                case "copies": // blank templates into a case folder. A file that's already there is left alone
                {
                    string dir = Folder(Due.S(o, "dir")); int made = 0, there = 0; var bad = new List<string>();
                    foreach (var f in Due.L(o, "files"))
                    {
                        string name = Tidy(Due.S(f, "name"));
                        try
                        {
                            string from = Existing(Due.S(f, "from")), at = Path.Combine(Under(dir, Due.S(f, "sub")), name); if (File.Exists(at) || Directory.Exists(at)) { there++; continue; }
                            string part = at + ".part"; if (File.Exists(part)) File.Delete(part); // left from a copy that was cut short
                            try { using (var i = new FileStream(from, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var t = new FileStream(part, FileMode.CreateNew, FileAccess.Write)) i.CopyTo(t); File.Move(part, at); made++; }
                            finally { if (File.Exists(part)) File.Delete(part); }
                        }
                        catch (UnauthorizedAccessException) { bad.Add(name + ": Windows won't let Case Desk copy it."); }
                        catch (PathTooLongException) { bad.Add(name + ": the file name and folder together are too long for Windows."); }
                        catch (IOException e) { bad.Add(name + ": " + e.Message); }
                    }
                    r["made"] = made; r["there"] = there; r["bad"] = bad; break;
                }
                case "mksubs": // the usual folders inside a case folder that has none
                {
                    string dir = Folder(Due.S(o, "dir")); object l; int made = 0; if (o.TryGetValue("subs", out l) && l is System.Collections.IEnumerable && !(l is string)) foreach (object s in (System.Collections.IEnumerable)l) if (s is string && ((string)s).Trim() != "" && made++ < 30) Under(dir, Tidy((string)s));
                    break;
                }
                case "read":
                {
                    string p = Existing(o.ContainsKey("name") ? Path.Combine(Share.Kind(Due.S(o, "kind")), Tidy(Due.S(o, "name"))) : Due.S(o, "path")); if (new FileInfo(p).Length > Biggest) throw new IOException("That file is too big for Case Desk to open. If it is a PDF, print it to PDF in smaller parts.");
                    try { using (var f = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var m = new MemoryStream()) { f.CopyTo(m); r["data"] = Convert.ToBase64String(m.ToArray()); } }
                    catch (IOException) { throw new IOException(Path.GetFileName(p) + " is open in another program. Close it and try again."); }
                    r["name"] = Path.GetFileName(p);
                    if (o.ContainsKey("word") && Path.GetExtension(p).Equals(".doc", StringComparison.OrdinalIgnoreCase)) { r["data"] = Convert.ToBase64String(OldWord.Docx(Convert.FromBase64String((string)r["data"]))); r["name"] = Path.GetFileName(p) + "x"; }
                    break;
                }
                case "save":
                {
                    byte[] data; try { data = Convert.FromBase64String(Due.S(o, "data")); } catch (FormatException) { throw new IOException("Nothing was saved."); }
                    string dir = Under(Due.S(o, "dir"), Due.S(o, "sub")), at = Free(dir, Due.S(o, "name"));
                    using (var f = new FileStream(at, FileMode.CreateNew, FileAccess.Write)) f.Write(data, 0, data.Length);
                    r["path"] = at; r["name"] = Path.GetFileName(at); break;
                }
                case "move":
                {
                    string from = Existing(Due.S(o, "from")), dir = Under(Due.S(o, "dir"), Due.S(o, "sub")), at = Free(dir, Due.S(o, "name"));
                    try { File.Move(from, at); } catch (IOException) { throw new IOException(Path.GetFileName(from) + " could not be moved. It may be open in another program. Close it and try again."); }
                    r["path"] = at; r["name"] = Path.GetFileName(at); break;
                }
                case "inbox":
                {
                    var mine = new List<object>(); foreach (var f in Share.ToFile()) mine.Add(One(f, Share.Outbox));
                    var down = new List<FileInfo>();
                    if (Directory.Exists(Downloads)) foreach (var f in new DirectoryInfo(Downloads).GetFiles()) if (!Skip(f)) down.Add(f);
                    down.Sort((a, b) => b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc));
                    r["claude"] = mine; r["downloads"] = down.GetRange(0, Math.Min(30, down.Count)).ConvertAll(f => (object)One(f, Downloads)); break;
                }
                case "share": // a transcript or claim file with the details hidden, checked and sent by the person using Case Desk, or a file they say has none
                {
                    byte[] data; try { data = Convert.FromBase64String(Due.S(o, "data")); } catch (FormatException) { throw new IOException("Nothing was saved."); }
                    string dir = Share.Kind(Due.S(o, "kind")); Directory.CreateDirectory(dir); string at = Free(dir, Due.S(o, "name"));
                    using (var f = new FileStream(at, FileMode.CreateNew, FileAccess.Write)) f.Write(data, 0, data.Length);
                    r["name"] = Path.GetFileName(at); break;
                }
                case "shared":
                {
                    var names = new List<string>(); if (Directory.Exists(Share.Scripts)) foreach (var f in new DirectoryInfo(Share.Scripts).GetFiles()) if (!Skip(f)) names.Add(f.Name);
                    r["names"] = names; names = new List<string>(); if (Directory.Exists(Share.Claims)) foreach (var f in new DirectoryInfo(Share.Claims).GetFiles()) if (!Skip(f)) names.Add(f.Name);
                    r["claims"] = names; names = new List<string>(); if (Directory.Exists(Share.Plain)) foreach (var f in new DirectoryInfo(Share.Plain).GetFiles()) if (!Skip(f)) names.Add(f.Name);
                    r["plain"] = names; break;
                }
                case "unshare": // takes a transcript or claim file back out of Claude's reach, into Case Desk's own folder
                {
                    string from = Path.Combine(Share.Kind(Due.S(o, "kind")), Tidy(Due.S(o, "name")));
                    if (File.Exists(from)) { string dir = Share.Kept; Directory.CreateDirectory(dir); File.Move(from, Free(dir, Path.GetFileName(from))); }
                    break;
                }
                case "retire": // Claude's version of a finished statement, once the one with real names is in the case folder
                {
                    string from = Existing(Due.S(o, "from")), dir = Path.Combine(Share.Dir, "used"); Directory.CreateDirectory(dir); File.Move(from, Free(dir, Path.GetFileName(from))); break;
                }
                case "inside": // what would go, so the person sees it before saying yes
                case "discard":
                {
                    string p = Mine(Due.S(o, "dir"), Due.S(o, "path")); var names = new List<string>(); int dirs = 0;
                    if (File.Exists(p)) names.Add(Path.GetFileName(p)); else Inside(new DirectoryInfo(p), p, names, ref dirs);
                    if (what == "inside") { r["files"] = names.GetRange(0, Math.Min(200, names.Count)); r["n"] = names.Count; r["dirs"] = dirs; break; }
                    string to = Path.Combine(Folder(Due.S(o, "dir")), Out); if (!Directory.Exists(to)) Directory.CreateDirectory(to);
                    r["name"] = Path.GetFileName(Shift(p, to, Path.GetFileName(p))); break;
                }
                case "putback": // something in Discarded, back to where it was
                {
                    string dir = Folder(Due.S(o, "dir")), from = Path.Combine(Path.Combine(dir, Out), Tidy(Due.S(o, "item")));
                    if (!File.Exists(from) && !Directory.Exists(from)) throw new IOException("That isn't in the Discarded folder any more.");
                    string at = Shift(from, Under(dir, Due.S(o, "sub")), Due.S(o, "name")); r["name"] = Path.GetFileName(at); r["path"] = at; break;
                }
                case "templates": r["dir"] = Templates(Due.S(o, "near"), Due.S(o, "stop")); break;
                case "open":
                {
                    string p = Existing(o.ContainsKey("name") ? Path.Combine(Share.Kind(Due.S(o, "kind")), Tidy(Due.S(o, "name"))) : Due.S(o, "path")), e = Path.GetExtension(p).ToLowerInvariant(); // a name is one of the copies Claude has
                    if (Array.IndexOf(new[] { ".docx", ".doc", ".pdf", ".txt", ".rtf", ".xlsx", ".jpg", ".jpeg", ".png" }, e) < 0) throw new IOException("Open that one from its folder.");
                    if (open != null) open(p); break;
                }
                default: throw new IOException("Case Desk could not do that.");
            }
            return r;
        }
    }

    /// Older Word files (.doc): the Word on this computer opens a copy, read-only and with macros off, and hands back a .docx. The file itself isn't touched.
    public static class OldWord
    {
        const string Else = " You can also open it in Word yourself, choose File, Save As, pick Word Document (*.docx), and save it in the same folder.";
        public static Func<bool> Has = delegate { try { return Type.GetTypeFromProgID("Word.Application") != null; } catch (NotImplementedException) { return false; } catch (PlatformNotSupportedException) { return false; } };
        public static Func<object> Start = delegate { return Activator.CreateInstance(Type.GetTypeFromProgID("Word.Application")); }; // always a new one, apart from any Word the person has open
        public static int Patience = 90000;
        static readonly object one = new object();

        public static byte[] Docx(byte[] old)
        {
            if (old.Length > 3 && old[0] == 'P' && old[1] == 'K' && old[2] == 3 && old[3] == 4) return old; // a newer file with the older ending
            if (!Has()) throw new IOException("This is an older Word file, and Case Desk needs Microsoft Word on this computer to read it. Word wasn't found.");
            if (!Monitor.TryEnter(one, 2000)) throw new IOException("Word is still busy with another file. Try again in a minute.");
            string home = Path.Combine(Path.GetTempPath(), "CaseDesk Word"), dir = Path.Combine(home, Guid.NewGuid().ToString("N"));
            try
            {
                Clear(home); Directory.CreateDirectory(dir); string from = Path.Combine(dir, "file.doc"), to = Path.Combine(dir, "file.docx"); File.WriteAllBytes(from, old);
                string why = null; var before = Running(); var ours = new List<int>();
                var t = new Thread(delegate()
                {
                    try { Turn(from, to, before, ours); }
                    catch (Exception e) { System.Diagnostics.Trace.WriteLine("Case Desk, older Word file: " + (e.InnerException ?? e).Message); why = "Word couldn't open this file. It may be damaged, locked with a password, or a kind that Word blocks."; }
                });
                t.IsBackground = true; if (Environment.OSVersion.Platform == PlatformID.Win32NT) t.SetApartmentState(ApartmentState.STA); t.Start();
                if (!t.Join(Patience)) { Stop(ours); t.Join(3000); throw new IOException("Word took too long to open this file. Open Word, close any message it shows, then try again." + Else); }
                if (why == null && (!File.Exists(to) || new FileInfo(to).Length == 0)) why = "Word couldn't make a copy of this file.";
                if (why != null) throw new IOException(why + Else);
                return File.ReadAllBytes(to);
            }
            finally { Clear(home); Monitor.Exit(one); }
        }

        static void Turn(string from, string to, List<int> before, List<int> ours)
        {
            object word = Start(), none = Type.Missing;
            try
            {
                foreach (int id in Running()) if (!before.Contains(id)) lock (ours) ours.Add(id);
                Put(word, "Visible", false); Put(word, "DisplayAlerts", 0); Put(word, "AutomationSecurity", 3); // 3: macros never run
                // read-only, not in Word's recent list, and a made-up password so a locked file is refused instead of asking where nobody can see
                object doc = Get(Get(word, "Documents"), "Open", from, false, true, false, "case desk", none, none, none, none, none, none, false, false, none, true);
                try { Get(doc, "SaveAs", to, 12); } finally { Get(doc, "Close", 0); } // 12: .docx, which can't hold macros
            }
            finally
            {
                if (Convert.ToInt32(Get(Get(word, "Documents"), "Count")) == 0) Get(word, "Quit", 0); else Put(word, "Visible", true); // the person opened something in it meanwhile
                if (System.Runtime.InteropServices.Marshal.IsComObject(word)) System.Runtime.InteropServices.Marshal.FinalReleaseComObject(word);
            }
        }

        static List<int> Running() { var l = new List<int>(); foreach (var p in System.Diagnostics.Process.GetProcessesByName("WINWORD")) using (p) l.Add(p.Id); return l; }
        static void Stop(List<int> ours) // only the Word started here, and only while it has no window the person could be using
        {
            int id; lock (ours) { if (ours.Count != 1) return; id = ours[0]; }
            try { using (var p = System.Diagnostics.Process.GetProcessById(id)) if (p.ProcessName.Equals("WINWORD", StringComparison.OrdinalIgnoreCase) && p.MainWindowHandle == IntPtr.Zero) { p.Kill(); p.WaitForExit(3000); } }
            catch (ArgumentException) { } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { }
        }
        static void Clear(string home) // the copies are only ever here for a moment
        {
            for (int n = 0; n < 8 && Directory.Exists(home); n++) { try { Directory.Delete(home, true); } catch (IOException) { Thread.Sleep(250); } catch (UnauthorizedAccessException) { Thread.Sleep(250); } }
        }

        static readonly System.Globalization.CultureInfo Office = new System.Globalization.CultureInfo("en-US");
        static object Get(object o, string name, params object[] args) { return Do(o, name, System.Reflection.BindingFlags.GetProperty | System.Reflection.BindingFlags.InvokeMethod, args); }
        static void Put(object o, string name, object value) { Do(o, name, System.Reflection.BindingFlags.SetProperty, new[] { value }); }
        static object Do(object o, string name, System.Reflection.BindingFlags how, object[] args)
        {
            for (int n = 0; ; n++)
                try { return o.GetType().InvokeMember(name, how, null, o, args, Office); }
                catch (Exception e) // Word says "busy" for a moment while it starts
                {
                    var c = (e as System.Runtime.InteropServices.COMException) ?? (e.InnerException as System.Runtime.InteropServices.COMException);
                    if (c == null || n >= 40 || c.ErrorCode != unchecked((int)0x80010001) && c.ErrorCode != unchecked((int)0x8001010A)) throw;
                }
                finally { if (n > 0) Thread.Sleep(250); }
        }
    }

    /// The AI that finds names in transcripts. It is too big to go in every update, so it is downloaded once and checked against the fingerprints below.
    public class Finder
    {
        const string Site = "https://raw.githubusercontent.com/gazerus/case-desk/name-finder/";
        public static readonly string[] Prints = { "3e662f37b5bca7de55f729400c8a6071268d326de3f5ea5bae5db13e26e7eace", "5db2924d06e494d60ff3c70af6b2ddb7a4b1fbaa41d66dd24e9d4c29c51d0267", "35fe4f5b6423581ecd396fdfa6edc018afe332be2343fc20a077924d208aa7db" };
        public static readonly long[] Sizes = { 45000000, 45000000, 33741755 };
        /// The part that reads PDFs, scans and photos on this computer: PDF.js and Tesseract (both Apache 2.0) and Leptonica (BSD).
        public static readonly string[] PagePrints = { "76188ab269fe7356112a13457b5be30d69b5170c83f9dc98ac86840161777d68" };
        public static readonly long[] PageSizes = { 7749473 };
        public static Finder ForPages(string home) { return new Finder(home, "https://raw.githubusercontent.com/gazerus/case-desk/page-reader/", PagePrints, PageSizes, null, "page reader"); }

        readonly string what; readonly string dir, site; readonly string[] prints; readonly long[] sizes; readonly RemoteCertificateValidationCallback check; readonly object gate = new object();
        long got; bool busy, good; string error = "";

        public Finder(string home) : this(home, Site, Prints, Sizes, null) { }
        public Finder(string home, string from, string[] p, long[] s, RemoteCertificateValidationCallback c, string name = "name finder") { what = name; dir = Path.Combine(home, name); site = from; prints = p; sizes = s; check = c; }

        long Total { get { long t = 0; foreach (long s in sizes) t += s; return t; } }
        string Part(int n) { return Path.Combine(dir, "part" + (n + 1) + ".bin"); }
        static string Print(string file) { using (var h = SHA256.Create()) using (var f = File.OpenRead(file)) return BitConverter.ToString(h.ComputeHash(f)).Replace("-", "").ToLowerInvariant(); }
        bool Fine(int n) { var f = new FileInfo(Part(n)); return f.Exists && f.Length == sizes[n] && Print(f.FullName) == prints[n]; }

        public bool Ready { get { lock (gate) { if (good) return true; if (busy) return false; for (int n = 0; n < prints.Length; n++) if (!Fine(n)) return false; good = prints.Length > 0; return good; } } }

        public string Json()
        {
            bool r = Ready;
            return new JavaScriptSerializer().Serialize(new Dictionary<string, object> { { "ready", r }, { "busy", busy }, { "got", Interlocked.Read(ref got) }, { "total", Total }, { "error", error } });
        }

        public void Get()
        {
            lock (gate) { if (busy || good) return; busy = true; error = ""; Interlocked.Exchange(ref got, 0); }
            var t = new Thread(delegate()
            {
                string why = "";
                try
                {
                    Directory.CreateDirectory(dir);
                    for (int n = 0; n < prints.Length; n++)
                    {
                        if (Fine(n)) { Interlocked.Add(ref got, sizes[n]); continue; } // a download that was cut off carries on from here
                        for (int go = 1; ; go++)
                        {
                            long before = Interlocked.Read(ref got);
                            try { Fetch(n); if (!Fine(n)) throw new IOException("the download was damaged"); break; }
                            catch (IOException) { Interlocked.Exchange(ref got, before); if (go >= 3) throw; Thread.Sleep(2000); }
                        }
                    }
                }
                catch (IOException e) { why = e.Message; } catch (UnauthorizedAccessException e) { why = e.Message; }
                lock (gate) { busy = false; good = why == ""; error = why == "" ? "" : "The " + what + " could not be downloaded. Check the internet connection and try again. (" + why + ")"; }
            });
            t.IsBackground = true; t.Start();
        }

        void Fetch(int n)
        {
            var r = (HttpWebRequest)WebRequest.Create(site + "part" + (n + 1) + ".bin");
            r.AllowAutoRedirect = false; r.Timeout = 30000; r.ReadWriteTimeout = 60000; r.UserAgent = "CaseDesk"; if (check != null) r.ServerCertificateValidationCallback = check;
            try
            {
                using (var a = (HttpWebResponse)r.GetResponse()) using (var s = a.GetResponseStream()) using (var f = new FileStream(Part(n), FileMode.Create, FileAccess.Write))
                {
                    if (a.StatusCode != HttpStatusCode.OK) throw new IOException("unexpected answer");
                    var b = new byte[65536]; int k; long all = 0;
                    while ((k = s.Read(b, 0, b.Length)) > 0) { all += k; if (all > sizes[n]) throw new IOException("the download was too big"); f.Write(b, 0, k); Interlocked.Add(ref got, k); }
                }
            }
            catch (WebException e) { if (e.Response != null) e.Response.Close(); throw new IOException(e.Message); }
        }

        /// Sends the parts as one piece, to the Case Desk window only.
        public void Pour(HttpListenerResponse r)
        {
            r.ContentLength64 = Total;
            for (int n = 0; n < prints.Length; n++) using (var f = File.OpenRead(Part(n))) f.CopyTo(r.OutputStream, 65536);
            r.Close();
        }
    }
}
