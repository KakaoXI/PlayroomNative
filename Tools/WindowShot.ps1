# Dot-source helper: capture ONE window's own content with PrintWindow (PW_RENDERFULLCONTENT),
# never the screen area, so other windows on the user's desktop are never captured.
Add-Type -AssemblyName System.Drawing
if (-not ('AstroShot' -as [type])) {
    Add-Type @'
using System; using System.Runtime.InteropServices;
public class AstroShot {
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out R r);
  [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint flags);
  public struct R { public int L, T, Rt, B; }
}
'@
}
function Save-WindowShot([IntPtr]$Handle, [string]$Path) {
    if ($Handle -eq [IntPtr]::Zero) { return $false }
    $r = New-Object AstroShot+R
    [AstroShot]::GetWindowRect($Handle, [ref]$r) | Out-Null
    $w = $r.Rt - $r.L; $h = $r.B - $r.T
    if ($w -le 0 -or $h -le 0) { return $false }
    $bmp = New-Object System.Drawing.Bitmap $w, $h
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $hdc = $g.GetHdc()
    $ok = [AstroShot]::PrintWindow($Handle, $hdc, 2)
    $g.ReleaseHdc($hdc); $g.Dispose()
    if ($ok) { $bmp.Save($Path) }
    $bmp.Dispose()
    return $ok
}
