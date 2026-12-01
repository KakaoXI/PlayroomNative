// Updates for release packages: the launcher asks GitHub for the latest PlayroomNative release, downloads its Windows
// package (checked against the SHA-256 GitHub publishes for it), unpacks it and lets the new launcher copy itself over
// this folder once the old one has closed: saves, trophies, settings and the converted game (Output) are not touched. The launcher then starts again with
// --updated and refreshes the converted game. Not offered in a source build or when RecompLauncher manages the game
// (it updates it itself). License: GPL-2.0-only (see LICENSE).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace PlayroomNative
{
    sealed class ReleaseInfo
    {
        public string Tag = "", ZipName = "", ZipUrl = "", Sha256 = "", Page = "";
        public long Size;
    }

    static class Updater
    {
        const string Repository = "KakaoXI/PlayroomNative";
        const string DownloadPrefix = "https://github.com/" + Repository + "/releases/download/";

        // The version of this package ("v0.3.1-preview"), from the first line of its README.txt; null in a source build.
        public static string Current()
        {
            try
            {
                var readme = Path.Combine(Game.Root, "README.txt");
                if (!File.Exists(readme)) return null;
                var parts = (File.ReadLines(readme).FirstOrDefault() ?? "").Split(' ');
                return parts.Length > 1 && parts[0] == "PlayroomNative" && parts[1].StartsWith("v", StringComparison.Ordinal) ? parts[1] : null;
            }
            catch (Exception) { return null; }
        }

        public static bool ManagedByRecompLauncher
        {
            get { return !string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("RECOMPLAUNCHER_MODE")); }
        }

        // Updates can be installed here: a release package not managed by RecompLauncher.
        public static bool Available { get { return Current() != null && !ManagedByRecompLauncher && NativePrepare.Available; } }

        static HttpWebRequest Request(string url)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var request = (HttpWebRequest)WebRequest.Create(url);
            request.UserAgent = "PlayroomNative-launcher";
            request.Accept = "application/vnd.github+json";
            request.Timeout = 15000;
            request.ReadWriteTimeout = 30000;
            return request;
        }

        public static ReleaseInfo Latest()
        {
            string text;
            using (var response = Request("https://api.github.com/repos/" + Repository + "/releases/latest").GetResponse())
            using (var reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8))
                text = reader.ReadToEnd();
            var release = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<Dictionary<string, object>>(text);
            var info = new ReleaseInfo { Tag = System.Convert.ToString(release["tag_name"]), Page = System.Convert.ToString(release["html_url"]) };
            foreach (Dictionary<string, object> asset in (System.Collections.ArrayList)release["assets"])
            {
                var name = System.Convert.ToString(asset["name"]);
                if (!name.EndsWith("-Windows-x64.zip", StringComparison.OrdinalIgnoreCase)) continue;
                info.ZipName = name;
                info.ZipUrl = System.Convert.ToString(asset["browser_download_url"]);
                info.Size = System.Convert.ToInt64(asset["size"], CultureInfo.InvariantCulture);
                object digest;
                if (asset.TryGetValue("digest", out digest) && digest != null && System.Convert.ToString(digest).StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
                    info.Sha256 = System.Convert.ToString(digest).Substring(7).ToLowerInvariant();
            }
            return info;
        }

        // v0.3.10 is newer than v0.3.9; a suffix such as -preview does not count.
        public static bool Newer(string candidate, string current)
        {
            var a = Numbers(candidate);
            var b = Numbers(current);
            for (int index = 0; index < Math.Max(a.Count, b.Count); ++index)
            {
                var x = index < a.Count ? a[index] : 0;
                var y = index < b.Count ? b[index] : 0;
                if (x != y) return x > y;
            }
            return false;
        }

        static List<int> Numbers(string version)
        {
            var core = (version ?? "").TrimStart('v', 'V').Split('-')[0];
            var numbers = new List<int>();
            foreach (var part in core.Split('.'))
            {
                int value;
                numbers.Add(int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out value) ? value : 0);
            }
            return numbers;
        }

        // Downloads the package into %TEMP%\PlayroomNative-update and checks it; returns its path.
        public static string Download(ReleaseInfo release, Action<int> percent)
        {
            if (!release.ZipUrl.StartsWith(DownloadPrefix, StringComparison.Ordinal) || release.ZipName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                throw new InvalidDataException("unexpected download address " + release.ZipUrl);
            var folder = Path.Combine(Path.GetTempPath(), "PlayroomNative-update");
            Directory.CreateDirectory(folder);
            var target = Path.Combine(folder, release.ZipName);
            var partial = target + ".part";
            using (var sha = SHA256.Create())
            {
                using (var response = Request(release.ZipUrl).GetResponse())
                using (var input = response.GetResponseStream())
                using (var output = File.Create(partial))
                {
                    var buffer = new byte[1 << 16];
                    long done = 0;
                    int read, shown = -1;
                    while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        output.Write(buffer, 0, read);
                        sha.TransformBlock(buffer, 0, read, null, 0);
                        done += read;
                        var now = release.Size > 0 ? (int)(done * 100 / release.Size) : 0;
                        if (now != shown) { shown = now; percent(now); }
                    }
                    if (release.Size > 0 && done != release.Size) throw new InvalidDataException("the download stopped early");
                }
                sha.TransformFinalBlock(new byte[0], 0, 0);
                var hash = BitConverter.ToString(sha.Hash).Replace("-", "").ToLowerInvariant();
                if (release.Sha256.Length != 0 && hash != release.Sha256)
                {
                    File.Delete(partial);
                    throw new InvalidDataException("the download does not match GitHub's SHA-256");
                }
            }
            if (File.Exists(target)) File.Delete(target);
            File.Move(partial, target);
            return target;
        }

        // Unpacks the downloaded package and starts its own launcher with --install-update: that launcher waits for this
        // one to close, copies its package over this folder (InstallInto) and starts the launcher again. No script or
        // shell is involved. The caller closes the launcher right after.
        public static void Install(string zip)
        {
            var work = Path.Combine(Path.GetTempPath(), "PlayroomNative-update", "extracted");
            if (Directory.Exists(work)) Directory.Delete(work, true);
            ZipFile.ExtractToDirectory(zip, work);
            var package = Directory.GetDirectories(work).FirstOrDefault();
            var installer = package == null ? null : Path.Combine(package, "PlayroomNative.exe");
            if (installer == null || !File.Exists(installer)) throw new InvalidDataException("not a PlayroomNative package");
            File.Delete(zip);
            var arguments = "--install-update \"" + Game.Root + "\" " + Process.GetCurrentProcess().Id.ToString(CultureInfo.InvariantCulture);
            Process.Start(new ProcessStartInfo(installer, arguments) { UseShellExecute = false, WorkingDirectory = package });
        }

        // Runs in the launcher of an unpacked package (--install-update <folder> <launcher process id>): waits for the
        // old launcher, copies this package over the folder and starts the launcher there with --updated. Saves,
        // trophies and the converted game live in Output, which is not copied; the settings file stays as it is.
        public static int InstallInto(string root, int launcherId)
        {
            root = Path.GetFullPath(root).TrimEnd('\\');
            var package = Path.GetFullPath(Game.Root).TrimEnd('\\');
            string failure = null;
            var form = new Form
            {
                Text = "PlayroomNative", FormBorderStyle = FormBorderStyle.FixedDialog, ControlBox = false, TopMost = true,
                StartPosition = FormStartPosition.CenterScreen, ClientSize = new Size(420, 76), Font = new Font("Segoe UI", 9.5f)
            };
            var label = new Label { AutoSize = false, Text = "Installing " + (Current() ?? "the update") + "...", Bounds = new Rectangle(14, 10, 392, 22) };
            var bar = new ProgressBar { Style = ProgressBarStyle.Marquee, Bounds = new Rectangle(14, 40, 392, 20) };
            form.Controls.AddRange(new Control[] { label, bar });
            form.Shown += delegate
            {
                new Thread(() =>
                {
                    try
                    {
                        if (string.Equals(root, package, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("the update cannot install over itself");
                        if (!File.Exists(Path.Combine(root, "PlayroomNative.exe"))) throw new InvalidOperationException("no PlayroomNative in " + root);
                        try { using (var launcher = Process.GetProcessById(launcherId)) launcher.WaitForExit(120000); }
                        catch (ArgumentException) { }   // already closed
                        CopyPackage(package, root, true);
                    }
                    catch (Exception error) { failure = error.Message; }
                    form.BeginInvoke((MethodInvoker)delegate { form.Close(); });
                }) { IsBackground = true }.Start();
            };
            Application.EnableVisualStyles();
            Application.Run(form);
            if (failure != null)
            {
                MessageBox.Show("The update could not be installed: " + failure, "PlayroomNative", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return 1;
            }
            Process.Start(new ProcessStartInfo(Path.Combine(root, "PlayroomNative.exe"), "--updated") { UseShellExecute = false, WorkingDirectory = root });
            return 0;
        }

        static void CopyPackage(string source, string target, bool top)
        {
            Directory.CreateDirectory(target);
            foreach (var file in Directory.GetFiles(source))
            {
                var name = Path.GetFileName(file);
                if (top && name.Equals("PlayroomNative.settings.json", StringComparison.OrdinalIgnoreCase)) continue;
                var destination = Path.Combine(target, name);
                for (int attempt = 1; ; ++attempt)
                {
                    try { File.Copy(file, destination, true); break; }
                    catch (IOException)
                    {
                        if (attempt >= 5) throw;
                        Thread.Sleep(1000);   // a file still held open for a moment
                    }
                }
            }
            foreach (var directory in Directory.GetDirectories(source))
            {
                var name = Path.GetFileName(directory);
                if ((top && name.Equals("Output", StringComparison.OrdinalIgnoreCase)) ||
                    name.Equals("_sd_mem", StringComparison.OrdinalIgnoreCase) || name.Equals("_trophy", StringComparison.OrdinalIgnoreCase)) continue;
                CopyPackage(directory, Path.Combine(target, name), false);
            }
        }
    }
}
