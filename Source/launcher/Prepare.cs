// Conversion of the player's dump with the prebuilt runtime of a release package (runtime\ beside PlayroomNative.exe):
// the same steps as Tools\build_anykyty_game.ps1, without Python or a compiler. The dump is only read.
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;

namespace PlayroomNative
{
    static class NativePrepare
    {
        public static string RuntimeDir { get { return Path.Combine(Game.Root, "runtime"); } }
        public static bool Available { get { return File.Exists(Path.Combine(RuntimeDir, "relinker.exe")); } }

        // report(fraction, text) prints one "progress" line; log(text) any other line. Returns 0 when it worked.
        public static int Run(string dump, Action<double, string> report, Action<string> log)
        {
            try
            {
                report(0.02, "Checking your dump");
                var problem = Game.CheckDump(dump);
                if (problem != null) { log(problem + " Choose the folder of your decrypted PPSA01325 dump."); return 1; }
                dump = Path.GetFullPath(dump);
                var work = Path.Combine(Game.Root, "Build", "elf-input");
                Directory.CreateDirectory(Path.Combine(work, "sce_module"));
                var output = Game.GameDir;
                Directory.CreateDirectory(Path.Combine(output, "libs"));

                report(0.05, "Unwrapping eboot.bin");
                var eboot = Path.Combine(work, "eboot.elf");
                log("wrote eboot.elf, " + SelfUnwrap.Unwrap(Path.Combine(dump, "eboot.bin"), eboot) + " bytes");
                report(0.15, "Unwrapping the game's bundled modules");
                var modules = Path.Combine(dump, "sce_module");
                if (Directory.Exists(modules))
                    foreach (var prx in Directory.GetFiles(modules, "*.prx"))
                        log("wrote " + Path.GetFileName(prx) + ", " + SelfUnwrap.Unwrap(prx, Path.Combine(work, "sce_module", Path.GetFileName(prx))) + " bytes");
                report(0.20, "Preparing the game code for the patches");
                log(SelfUnwrap.PrepareEboot(eboot));

                report(0.25, "Relinking the game for Windows (a few minutes)");
                var relink = new ProcessStartInfo(Path.Combine(RuntimeDir, "relinker.exe"),
                    "--windows --registry --patches \"" + Path.Combine(RuntimeDir, "patches", "PPSA01325.toml") + "\" --to-intel \"" + eboot + "\" \"" + Game.Exe + "\"");
                relink.UseShellExecute = false;
                relink.RedirectStandardOutput = true;
                relink.RedirectStandardError = true;
                relink.CreateNoWindow = true;
                Directory.CreateDirectory(Game.LogDir);
                using (var relinkLog = new StreamWriter(Path.Combine(Game.LogDir, "relink_anykyty.log"), false))
                using (var process = Process.Start(relink))
                {
                    var gate = new object();
                    DataReceivedEventHandler sink = (sender, e) =>
                    {
                        if (e.Data == null) return;
                        lock (gate)
                        {
                            relinkLog.WriteLine(e.Data);
                            if (e.Data.StartsWith("Patch:") || e.Data.StartsWith("error") || e.Data.Contains("FAIL")) log(e.Data);
                        }
                    };
                    process.OutputDataReceived += sink;
                    process.ErrorDataReceived += sink;
                    process.BeginOutputReadLine();
                    process.BeginErrorReadLine();
                    var started = DateTime.Now;
                    while (!process.WaitForExit(15000))
                        report(Math.Min(0.75, 0.25 + (DateTime.Now - started).TotalSeconds / 600), "Relinking the game for Windows (a few minutes)");
                    process.WaitForExit();
                    if (process.ExitCode != 0) { log("The relinker stopped with code " + process.ExitCode + "; see Logs\\relink_anykyty.log."); return 1; }
                }

                report(0.80, "Copying the system libraries");
                int copied = 0;
                foreach (var file in Directory.GetFiles(Path.Combine(RuntimeDir, "libs")))
                    if (CopyIfChanged(file, Path.Combine(output, "libs", Path.GetFileName(file)))) copied++;
                log(copied + " library files updated");

                report(0.88, "Linking the game data from your dump");
                var app0 = Path.Combine(output, "app0");
                Directory.CreateDirectory(app0);
                File.Copy(Path.Combine(dump, "eboot.bin"), Path.Combine(app0, "eboot.bin"), true);
                CopyTree(Path.Combine(dump, "sce_sys"), Path.Combine(app0, "sce_sys"));
                foreach (var directory in Directory.GetDirectories(dump))
                {
                    var name = Path.GetFileName(directory);
                    if (name.Equals("sce_sys", StringComparison.OrdinalIgnoreCase) || name.Equals("sce_module", StringComparison.OrdinalIgnoreCase)) continue;
                    Junction(Path.Combine(app0, name), directory, log);
                }
                foreach (var file in Directory.GetFiles(dump))
                    if (!Path.GetFileName(file).Equals("eboot.bin", StringComparison.OrdinalIgnoreCase) && new FileInfo(file).Length < 64L * 1024 * 1024)
                        File.Copy(file, Path.Combine(app0, Path.GetFileName(file)), true);

                report(0.95, "Fonts and keyboard/mouse profile");
                File.Copy(Path.Combine(RuntimeDir, "input", Game.InputProfile), Path.Combine(output, Game.InputProfile), true);
                var fonts = Path.Combine(output, "anyps5-fonts");
                Directory.CreateDirectory(fonts);
                foreach (var font in Directory.GetFiles(Path.Combine(RuntimeDir, "fonts"), "*.ttf")) CopyIfChanged(font, Path.Combine(fonts, Path.GetFileName(font)));
                if (!File.Exists(Game.Exe)) { log("The relinker did not write AstroPlayroom.exe."); return 1; }
                report(1.0, "Ready");
                return 0;
            }
            catch (RefusedException error) { log("Your dump was refused: " + error.Message); return 1; }
            catch (Exception error) { log("The conversion failed: " + error.Message); return 1; }
        }

        static bool CopyIfChanged(string source, string target)
        {
            var from = new FileInfo(source);
            var to = new FileInfo(target);
            if (to.Exists && to.Length == from.Length && to.LastWriteTimeUtc == from.LastWriteTimeUtc) return false;
            File.Copy(source, target, true);
            File.SetLastWriteTimeUtc(target, from.LastWriteTimeUtc);
            return true;
        }

        static void CopyTree(string source, string target)
        {
            Directory.CreateDirectory(target);
            foreach (var file in Directory.GetFiles(source)) File.Copy(file, Path.Combine(target, Path.GetFileName(file)), true);
            foreach (var directory in Directory.GetDirectories(source)) CopyTree(directory, Path.Combine(target, Path.GetFileName(directory)));
        }

        // A directory junction to a data folder of the dump (no copy, no administrator rights). An old junction is
        // replaced, so a dump that moved is followed; a real folder in its place is left alone.
        static void Junction(string link, string target, Action<string> log)
        {
            if (Directory.Exists(link))
            {
                if ((File.GetAttributes(link) & FileAttributes.ReparsePoint) == 0) return;
                Directory.Delete(link, false);   // removes the junction only, never the dump's files
            }
            var info = new ProcessStartInfo("cmd.exe", "/d /c mklink /J \"" + link + "\" \"" + target + "\"");
            info.UseShellExecute = false;
            info.CreateNoWindow = true;
            info.RedirectStandardOutput = true;
            using (var process = Process.Start(info))
            {
                process.StandardOutput.ReadToEnd();
                process.WaitForExit();
                if (process.ExitCode != 0) throw new IOException("cannot link " + link + " to " + target);
            }
        }
    }
}
