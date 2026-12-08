using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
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

        // The engine turns the PS5's primitive shaders into Vulkan mesh shaders and has no other way to draw them, so a card
        // without mesh shaders closes the game (AnyKyty pipelineCache: "Not implemented (!m_graphics.mesh_shader_enabled)").
        // They came with NVIDIA Turing (GTX 16 series, RTX), AMD RDNA2 (RX 6000) and Intel Arc. From the card's name:
        // true has them, false has not, null when the name is not recognised.
        public static bool? MeshShaders(string name)
        {
            var n = (name ?? "").ToUpperInvariant();
            if (n.Contains("NVIDIA") || n.Contains("GEFORCE") || n.Contains("QUADRO"))
            {
                if (n.Contains("RTX")) return true;
                var gtx = System.Text.RegularExpressions.Regex.Match(n, @"GTX\s*(\d{3,4})");
                if (gtx.Success) return gtx.Groups[1].Value.StartsWith("16", StringComparison.Ordinal);
                if (System.Text.RegularExpressions.Regex.IsMatch(n, @"\bGT\s*\d{3,4}") || System.Text.RegularExpressions.Regex.IsMatch(n, @"QUADRO\s+[KMP]\d")) return false;
                return null;
            }
            if (n.Contains("RADEON") || n.Contains("AMD"))
            {
                var rx = System.Text.RegularExpressions.Regex.Match(n, @"RX\s*(\d{3,4})");
                if (rx.Success) return rx.Groups[1].Value.Length == 4 && rx.Groups[1].Value[0] >= '6';   // RX 6000 and newer; RX 400/500/5000 not
                if (n.Contains("VEGA")) return false;
                if (System.Text.RegularExpressions.Regex.IsMatch(n, @"\b[6-9]\d0M\b")) return true;      // Radeon 680M, 780M, 890M
                return null;
            }
            if (n.Contains("INTEL"))
            {
                if (n.Contains("ARC")) return true;
                if (n.Contains("UHD") || n.Contains("IRIS") || n.Contains("HD GRAPHICS")) return false;
                return null;
            }
            return null;
        }

        // The cards the game would use (the chosen one, or all of them) when none of them has mesh shaders; empty when one
        // has them or is not recognised.
        public static System.Collections.Generic.List<string> WithoutMeshShaders(string chosen)
        {
            var candidates = Names().Where(name => string.IsNullOrWhiteSpace(chosen) || name.IndexOf(chosen.Trim(), StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            if (candidates.Count == 0 || candidates.Any(name => MeshShaders(name) != false)) return new System.Collections.Generic.List<string>();
            return candidates;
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

        // The game runs on an AMD Radeon card (the chosen one, or no RTX/Arc card beside it). Native ray tracing is off
        // there unless the player turns it on: the AMD driver failed to create a ray tracing compute pipeline on an
        // RX 6600 (vkCreateComputePipelines ErrorUnknown), and the shader path works on every card.
        public static bool AmdRayTracing(string chosen)
        {
            bool radeon = false;
            foreach (var name in Names())
            {
                if (!string.IsNullOrWhiteSpace(chosen) && name.IndexOf(chosen.Trim(), StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (name.IndexOf("RTX", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("Arc", StringComparison.Ordinal) >= 0) return false;
                if (name.IndexOf("Radeon", StringComparison.OrdinalIgnoreCase) >= 0) radeon = true;
            }
            return radeon;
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

        // NVIDIA's DLSS packages hold two nvngx_dlss.dll: the release one (bin\x64) and a development one
        // (bin\x64\development, or the SDK's dev folder) that always draws "DLSS SDK - DO NOT DISTRIBUTE - CONTACT NVIDIA
        // TO OBTAIN DLLs FOR YOUR TITLE" over the game; no setting hides it. Same version number, so the text itself
        // tells them apart. The answer is kept per file (path, size, date): the file is about 60 MB.
        static string checkedDll;
        static bool checkedDevelopment;

        public static bool DevelopmentDll(string folder)
        {
            try
            {
                var file = new FileInfo(Path.Combine(folder, "nvngx_dlss.dll"));
                if (!file.Exists) return false;
                var key = file.FullName + "|" + file.Length + "|" + file.LastWriteTimeUtc.Ticks;
                if (key == checkedDll) return checkedDevelopment;
                checkedDevelopment = ContainsWatermark(file.FullName);
                checkedDll = key;
                return checkedDevelopment;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        public static bool ContainsWatermark(string path)
        {
            {
                var marker = System.Text.Encoding.ASCII.GetBytes("DO NOT DISTRIBUTE");
                bool found = false;
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    var buffer = new byte[1 << 20];
                    int kept = 0, read;
                    while (!found && (read = stream.Read(buffer, kept, buffer.Length - kept)) > 0)
                    {
                        int length = kept + read;
                        for (int index = 0; index + marker.Length <= length && !found; ++index)
                        {
                            if (buffer[index] != marker[0]) continue;
                            int matched = 1;
                            while (matched < marker.Length && buffer[index + matched] == marker[matched]) ++matched;
                            found = matched == marker.Length;
                        }
                        // Keep the tail, so a marker across two reads is still found.
                        kept = Math.Min(marker.Length - 1, length);
                        Buffer.BlockCopy(buffer, length - kept, buffer, 0, kept);
                    }
                }
                return found;
            }
        }

        public static string ModelDirectory()
        {
            var configured = Environment.GetEnvironmentVariable("KYTY_DLSS_FOLDER");
            var folder = string.IsNullOrWhiteSpace(configured) ? Path.Combine(NativePrepare.RuntimeDir, "dlss") : Path.GetFullPath(configured);
            if (!File.Exists(Path.Combine(folder, "nvngx_dlss.dll")))
                throw new InvalidOperationException("DLSS needs nvngx_dlss.dll in runtime\\dlss. You can also set KYTY_DLSS_FOLDER to the folder containing that file.");
            return folder;
        }

        // The patch file without the [[patch]] entries whose name starts with the prefix. An entry runs from its
        // [[patch]] line to the next [[patch]] line or comment line; comments always stay (they change nothing).
        public static string WithoutPatches(string toml, string namePrefix)
        {
            var kept = new StringBuilder();
            var entry = new StringBuilder();
            bool inEntry = false, drop = false;
            foreach (var line in toml.Replace("\r\n", "\n").Split('\n'))
            {
                var trimmed = line.Trim();
                if (trimmed == "[[patch]]" || trimmed.StartsWith("#", StringComparison.Ordinal))
                {
                    if (inEntry && !drop) kept.Append(entry);
                    entry.Clear();
                    drop = false;
                    inEntry = trimmed == "[[patch]]";
                }
                if (!inEntry) { kept.Append(line).Append('\n'); continue; }
                var name = System.Text.RegularExpressions.Regex.Match(trimmed, "^name\\s*=\\s*\"([^\"]*)\"");
                if (name.Success && name.Groups[1].Value.StartsWith(namePrefix, StringComparison.Ordinal)) drop = true;
                entry.Append(line).Append('\n');
            }
            if (inEntry && !drop) kept.Append(entry);
            return kept.ToString();
        }

        // The game executable for the settings: the converted one, or a variant relinked with the extra game patches
        // the settings need (the DLSS scene size for a mode, the camera aspect ratio, the fixed timestep), made once
        // and reused.
        public static string Executable(Settings settings)
        {
            // The same scene size patches serve DLSS and the render scale without DLSS (same game file).
            var mode = settings.SceneMode;
            var aspect = settings.AspectKey;
            var fixedStep = settings.FixedTimestep;
            if (mode == null && aspect == null && !fixedStep) return Game.Exe;
            var variant = string.Join("-", new[] { mode != null ? "dlss-" + mode : null, aspect != null ? "aspect-" + aspect : null,
                fixedStep ? "fixed60" : null }.Where(part => part != null));
            var packaged = NativePrepare.Available;
            var relinker = packaged ? Path.Combine(NativePrepare.RuntimeDir, "relinker.exe") :
                Path.Combine(Game.Root, "Build", "anykyty", "core", "relinker", "relinker.exe");
            var patchDir = packaged ? Path.Combine(NativePrepare.RuntimeDir, "patches") : Path.Combine(Game.Root, "Source", "patches");
            var basePatch = Path.Combine(patchDir, "PPSA01325.toml");
            var extraPatches = new List<string>();
            if (mode != null) extraPatches.Add(Path.Combine(patchDir, "PPSA01325-dlss-" + mode + ".toml"));
            if (aspect != null) extraPatches.Add(Path.Combine(patchDir, "PPSA01325-aspect-" + aspect + ".toml"));
            var eboot = Path.Combine(Game.Root, "Build", "elf-input", "eboot.elf");
            if (!File.Exists(relinker) || !File.Exists(eboot))
                throw new InvalidOperationException("Choose your dump and press Convert / Update to prepare the files needed for DLSS or another aspect ratio.");
            if (!File.Exists(basePatch) || extraPatches.Any(patch => !File.Exists(patch)))
                throw new InvalidOperationException("The game patches for DLSS or the aspect ratio are missing. Use a complete PlayroomNative package.");

            var work = Path.Combine(Game.Root, "Build", "dlss");
            Directory.CreateDirectory(work);
            var exe = Path.Combine(Game.GameDir, "AstroPlayroom-" + variant + ".exe");
            var stamp = Path.Combine(work, variant + ".stamp");
            using (NativePrepare.OpenConversionLock())
            {
                var baseText = File.ReadAllText(basePatch);
                if (fixedStep) baseText = WithoutPatches(baseText, "timestep_");
                var patches = baseText + "\n" + string.Join("\n", extraPatches.Select(path => File.ReadAllText(path)));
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
                var mergedPatch = Path.Combine(work, variant + ".toml");
                File.WriteAllText(mergedPatch, patches, new UTF8Encoding(false));
                Directory.CreateDirectory(Game.LogDir);
                NativePrepare.RelinkGame(relinker, eboot, mergedPatch, exe,
                    Path.Combine(Game.LogDir, "relink_" + variant.Replace('-', '_') + ".log"), null, null);
                if (!File.Exists(exe)) throw new InvalidOperationException("The relinker did not write the game executable for " + variant + ".");
                File.WriteAllText(stamp, fingerprint);
                return exe;
            }
        }
    }
}
