// Updates for release packages: the launcher has no network code. About -> Updates opens the project's releases
// page in the browser; the player downloads the package there and unpacks it over this folder, and at the next Play
// the game is converted again for the new engine (NativePrepare.RuntimeChanged). Not offered in a source build or
// when RecompLauncher manages the game (it updates it itself). License: GPL-2.0-only (see LICENSE).
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace PlayroomNative
{
    static class Updater
    {
        const string ReleasesPage = "https://github.com/KakaoXI/PlayroomNative/releases/latest";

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

        // Updates are offered here: a release package not managed by RecompLauncher.
        public static bool Available { get { return Current() != null && !ManagedByRecompLauncher && NativePrepare.Available; } }

        public static void OpenPage()
        {
            Process.Start(new ProcessStartInfo(ReleasesPage) { UseShellExecute = true });
        }
    }
}
