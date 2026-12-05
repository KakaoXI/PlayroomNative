// PlayroomNative launcher: the processor and controller checks made before the game starts.
// License: GPL-2.0-only (see LICENSE).
using System;
using System.Runtime.InteropServices;

namespace PlayroomNative
{
    static class HostCpu
    {
        [DllImport("kernel32.dll")]
        static extern bool IsProcessorFeaturePresent(uint feature);

        const uint PF_AVX_INSTRUCTIONS_AVAILABLE = 39;
        const uint PF_AVX2_INSTRUCTIONS_AVAILABLE = 40;

        // The game runs the PS5's Zen 2 instructions natively (AVX2, FMA, BMI1, BMI2, LZCNT, MOVBE): the engine stops at
        // once on a processor without them. Every processor with AVX2 (Intel Haswell or newer, AMD Excavator or Ryzen)
        // also has the others, so AVX2 stands for all. A Windows that does not know these feature numbers answers false
        // for AVX too: then nothing is said, the engine still reports it.
        public static bool TooOld
        {
            get
            {
                try { return IsProcessorFeaturePresent(PF_AVX_INSTRUCTIONS_AVAILABLE) && !IsProcessorFeaturePresent(PF_AVX2_INSTRUCTIONS_AVAILABLE); }
                catch (Exception) { return false; }
            }
        }

        public static string Name
        {
            get
            {
                try
                {
                    using (var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0"))
                    {
                        var name = key != null ? key.GetValue("ProcessorNameString") as string : null;
                        if (!string.IsNullOrWhiteSpace(name)) return System.Text.RegularExpressions.Regex.Replace(name.Trim(), @"\s+", " ");
                    }
                }
                catch (Exception) { }
                return "This processor";
            }
        }

        // Steam Input (a game started from Steam, also as a non-Steam shortcut) hides PlayStation controllers from the
        // game and gives it a virtual controller without motion sensor, touchpad or light bar: Steam lists their IDs
        // (Sony vendor 0x054c) in SDL_GAMECONTROLLER_IGNORE_DEVICES.
        public static bool SteamInputHidesPlayStationPads
        {
            get
            {
                var ignored = Environment.GetEnvironmentVariable("SDL_GAMECONTROLLER_IGNORE_DEVICES") ?? "";
                return ignored.IndexOf("0x054c/", StringComparison.OrdinalIgnoreCase) >= 0;
            }
        }
    }
}
