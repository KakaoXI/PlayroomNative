// NVIDIA's development nvngx_dlss.dll draws "DLSS SDK - DO NOT DISTRIBUTE" over the game (DlssProfiles.DevelopmentDll).
// When Play finds one, the launcher says so and can open NVIDIA's page with the release DLL and the folder to put it in.
// It downloads nothing itself; nothing of NVIDIA's is shipped or changed. License: GPL-2.0-only (see LICENSE).
using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;

namespace PlayroomNative
{
    static class DlssFix
    {
        const string ReleaseDllPage = "https://github.com/NVIDIA/DLSS/tree/main/lib/Windows_x86_64/rel";

        public static void Offer(IWin32Window owner, string folder)
        {
            if (!DlssProfiles.DevelopmentDll(folder)) return;
            if (MessageBox.Show(owner, L.S("dlss.devdll"), "PlayroomNative", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            try
            {
                Process.Start(new ProcessStartInfo(ReleaseDllPage) { UseShellExecute = true });
                Process.Start(new ProcessStartInfo(Path.GetFullPath(folder)) { UseShellExecute = true });
            }
            catch (Exception) { }   // no browser or folder window: the message said where everything is
        }
    }
}
