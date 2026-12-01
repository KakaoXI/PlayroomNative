using System;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace PlayroomNative
{
    // The graphics cards in this PC, by the names Windows gives them ("NVIDIA GeForce RTX 5080").
    static class GraphicsCards
    {
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential, CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        struct DisplayDevice
        {
            public int cb;
            [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
            [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceString;
            public int StateFlags;
            [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceID;
            [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey;
        }

        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        static extern bool EnumDisplayDevices(string device, uint index, ref DisplayDevice info, uint flags);

        static System.Collections.Generic.List<string> names;

        public static System.Collections.Generic.List<string> Names()
        {
            if (names != null) return names;
            var found = new System.Collections.Generic.List<string>();
            for (uint index = 0; index < 64; ++index)
            {
                var info = new DisplayDevice();
                info.cb = System.Runtime.InteropServices.Marshal.SizeOf(typeof(DisplayDevice));
                if (!EnumDisplayDevices(null, index, ref info, 0)) break;
                if (!string.IsNullOrWhiteSpace(info.DeviceString) && !found.Contains(info.DeviceString.Trim())) found.Add(info.DeviceString.Trim());
            }
            names = found;
            return names;
        }

        // NVIDIA GTX cards (10 and 16 series) offer Vulkan ray queries without RT cores: the driver runs them in software,
        // far too slowly for the game. On such a card (the chosen one, or the only kind present) ray tracing is computed
        // in the game's shaders instead (KYTY_NATIVE_RT=0).
        public static bool SoftwareRayTracing(string chosen)
        {
            bool gtx = false;
            foreach (var name in Names())
            {
                if (!string.IsNullOrWhiteSpace(chosen) && name.IndexOf(chosen.Trim(), StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (name.IndexOf("RTX", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("Radeon", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Arc", StringComparison.Ordinal) >= 0) return false;
                if (name.IndexOf("GTX", StringComparison.OrdinalIgnoreCase) >= 0) gtx = true;
            }
            return gtx;
        }

        // DLSS needs an NVIDIA RTX card; with a GPU chosen in the settings ("gpu", part of its name), that card.
        public static bool DlssCapable(string chosen)
        {
            foreach (var name in Names())
            {
                if (!string.IsNullOrWhiteSpace(chosen) && name.IndexOf(chosen.Trim(), StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (name.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) >= 0 && name.IndexOf("RTX", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }
    }

    static class DlssProfiles
    {
        public static string FrameGenerationDirectory()
        {
            var configured = Environment.GetEnvironmentVariable("PLAYROOM_STREAMLINE_DIR");
            var folder = string.IsNullOrWhiteSpace(configured) ? Path.Combine(NativePrepare.RuntimeDir, "streamline") : Path.GetFullPath(configured);
            foreach (var name in new[] { "sl.interposer.dll", "sl.common.dll", "sl.dlss_g.dll",
                "sl.pcl.dll", "sl.reflex.dll", "nvngx_dlssg.dll", "NvLowLatencyVk.dll" })
            {
                if (!File.Exists(Path.Combine(folder, name)))
                    throw new InvalidOperationException("Frame Generation needs " + name + " in runtime\\streamline. You can also set PLAYROOM_STREAMLINE_DIR to your NVIDIA Streamline runtime folder.");
            }
            return folder;
        }

        public static string ModelDirectory()
        {
            var configured = Environment.GetEnvironmentVariable("KYTY_DLSS_FOLDER");
            var folder = string.IsNullOrWhiteSpace(configured) ? Path.Combine(NativePrepare.RuntimeDir, "dlss") : Path.GetFullPath(configured);
            if (!File.Exists(Path.Combine(folder, "nvngx_dlss.dll")))
                throw new InvalidOperationException("DLSS needs nvngx_dlss.dll in runtime\\dlss. You can also set KYTY_DLSS_FOLDER to the folder containing that file.");
            return folder;
        }

        public static string Executable(Settings settings)
        {
            if (settings.UpscaleType != "dlss") return Game.Exe;
            var mode = settings.DlssMode;
            var packaged = NativePrepare.Available;
            var relinker = packaged ? Path.Combine(NativePrepare.RuntimeDir, "relinker.exe") :
                Path.Combine(Game.Root, "Build", "anykyty", "core", "relinker", "relinker.exe");
            var patchDir = packaged ? Path.Combine(NativePrepare.RuntimeDir, "patches") : Path.Combine(Game.Root, "Source", "patches");
            var basePatch = Path.Combine(patchDir, "PPSA01325.toml");
            var modePatch = Path.Combine(patchDir, "PPSA01325-dlss-" + mode + ".toml");
            var eboot = Path.Combine(Game.Root, "Build", "elf-input", "eboot.elf");
            if (!File.Exists(relinker) || !File.Exists(eboot))
                throw new InvalidOperationException("Choose your dump and press Convert / Update to prepare the files needed for DLSS.");
            if (!File.Exists(basePatch) || !File.Exists(modePatch))
                throw new InvalidOperationException("The DLSS conversion patches are missing. Use a complete PlayroomNative package.");

            var work = Path.Combine(Game.Root, "Build", "dlss");
            Directory.CreateDirectory(work);
            var exe = Path.Combine(Game.GameDir, "AstroPlayroom-dlss-" + mode + ".exe");
            var stamp = Path.Combine(work, mode + ".stamp");
            using (NativePrepare.OpenConversionLock())
            {
                var patches = File.ReadAllText(basePatch) + "\n" + File.ReadAllText(modePatch);
                string fingerprint;
                using (var sha = SHA256.Create())
                using (var input = File.OpenRead(eboot))
                {
                    var executableInfo = new FileInfo(relinker);
                    fingerprint = string.Join("\n",
                        BitConverter.ToString(sha.ComputeHash(input)),
                        BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(patches))),
                        File.GetLastWriteTimeUtc(Game.Exe).Ticks.ToString(CultureInfo.InvariantCulture),
                        executableInfo.LastWriteTimeUtc.Ticks.ToString(CultureInfo.InvariantCulture),
                        executableInfo.Length.ToString(CultureInfo.InvariantCulture));
                }
                if (File.Exists(exe) && File.Exists(Path.ChangeExtension(exe, ".registry.json")) &&
                    File.Exists(Path.ChangeExtension(exe, ".needed.json")) &&
                    File.Exists(stamp) && File.ReadAllText(stamp) == fingerprint) return exe;

                File.Delete(stamp);
                var mergedPatch = Path.Combine(work, mode + ".toml");
                File.WriteAllText(mergedPatch, patches, new UTF8Encoding(false));
                Directory.CreateDirectory(Game.LogDir);
                NativePrepare.RelinkGame(relinker, eboot, mergedPatch, exe,
                    Path.Combine(Game.LogDir, "relink_dlss_" + mode + ".log"), null, null);
                if (!File.Exists(exe)) throw new InvalidOperationException("The relinker did not write the DLSS game executable.");
                File.WriteAllText(stamp, fingerprint);
                return exe;
            }
        }
    }
}
