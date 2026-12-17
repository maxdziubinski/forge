if(!('ForgeChecks' -as [type])) {
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Text;
public static class ForgeChecks {
    delegate bool Callback(IntPtr h,IntPtr l);
    [DllImport("user32.dll")] static extern bool EnumWindows(Callback callback,IntPtr data);
    [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h,out int id);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder text,int limit);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h,int msg,IntPtr a,IntPtr b);
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h,IntPtr dc,int options);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h,out Rect rect);
    public struct Rect { public int Left,Top,Right,Bottom; }
    public static Dictionary<IntPtr,string> Windows(int pid, bool includeDialogs=false) {
        var result=new Dictionary<IntPtr,string>();
        EnumWindows((h,l)=>{
            int id;
            GetWindowThreadProcessId(h,out id);
            if(id==pid){
                var s=new StringBuilder(256);
                GetWindowText(h,s,256);
                if(s.ToString().StartsWith("Forge") || (includeDialogs && s.Length>0))result.Add(h,s.ToString());
            }
            return true;
        },IntPtr.Zero);
        return result;
    }
}
"@
}
function Save-ForgeCapture([IntPtr]$Handle,[string]$File) {
    Add-Type -AssemblyName System.Drawing
    $bounds=[ForgeChecks+Rect]::new()
    $null=[ForgeChecks]::GetWindowRect($Handle,[ref]$bounds)
    $bmp=[Drawing.Bitmap]::new(($bounds.Right-$bounds.Left),($bounds.Bottom-$bounds.Top))
    $graph=[Drawing.Graphics]::FromImage($bmp)
    $dc=$graph.GetHdc()
    $null=[ForgeChecks]::PrintWindow($Handle,$dc,2)
    $graph.ReleaseHdc($dc)
    $bmp.Save($File,[Drawing.Imaging.ImageFormat]::Png)
    $graph.Dispose();$bmp.Dispose()
}
