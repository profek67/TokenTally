using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.Win32;

// Only the external browser handles the ChatGPT sign-in and chat content.
sealed class ChatWindows : IDisposable
{
    readonly Dictionary<string,Process> windows=new Dictionary<string,Process>();
    static readonly string[] Browsers={
        @"Google\Chrome\Application\chrome.exe",
        @"BraveSoftware\Brave-Browser\Application\brave.exe",
        @"Microsoft\Edge\Application\msedge.exe"
    };

    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr window,int action);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);

    static void EnsureFolder(string path)
    {
        if((Directory.CreateDirectory(path).Attributes & FileAttributes.ReparsePoint)!=0)
            throw new UserError("Choose a local, unlinked folder for ChatGPT browser data.");
    }

    internal static ProcessStartInfo StartInfo(string folder,string[] roots)
    {
        EnsureFolder(Path.GetDirectoryName(folder));
        EnsureFolder(folder);
        // Keep using the same browser even if another one is installed later.
        var saved=Browsers.FirstOrDefault(b=>Directory.Exists(Path.Combine(folder,Path.GetFileNameWithoutExtension(b))));
        foreach(var browser in Browsers) {
            if(saved!=null && saved!=browser) continue;
            var exe=roots.Where(Path.IsPathRooted).Select(r=>Path.Combine(r,browser)).FirstOrDefault(File.Exists);
            if(exe==null) continue;
            string name=Path.GetFileNameWithoutExtension(browser);
            string policy=@"\SOFTWARE\Policies\"+(name=="chrome"?@"Google\Chrome":name=="brave"?@"BraveSoftware\Brave":@"Microsoft\Edge");
            if(Registry.GetValue("HKEY_LOCAL_MACHINE"+policy,"UserDataDir",null)!=null ||
               Registry.GetValue("HKEY_CURRENT_USER"+policy,"UserDataDir",null)!=null)
                throw new UserError("Your browser policy controls profile storage. Ask your admin about using separate ChatGPT windows.");
            var data=Path.Combine(folder,name);
            EnsureFolder(data);
            return new ProcessStartInfo(exe) {
                UseShellExecute=false, WorkingDirectory=Path.GetDirectoryName(exe),
                Arguments="--user-data-dir=\""+data+"\" --no-first-run --no-default-browser-check --disable-background-mode --app=https://chatgpt.com/"
            };
        }
        throw new UserError(saved==null?"Install Chrome, Brave or Edge for Windows to open ChatGPT.":
            "Restore "+Path.GetFileName(saved)+" to reopen this profile’s saved ChatGPT window.");
    }

    public void Open(string folder)
    {
        Process process;
        if(windows.TryGetValue(folder,out process)) {
            process.Refresh();
            if(!process.HasExited) {
                var window=process.MainWindowHandle;
                if(window!=IntPtr.Zero) {
                    if(IsIconic(window)) ShowWindowAsync(window,9); // SW_RESTORE
                    SetForegroundWindow(window);
                    return;
                }
                if(DateTime.Now-process.StartTime<TimeSpan.FromSeconds(5)) return;
            }
            process.Dispose();
            windows.Remove(folder);
        }
        var start=StartInfo(folder,new[]{
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)
        });
        process=Process.Start(start);
        if(process==null) throw new UserError("The browser did not start. Check your installation.");
        windows[folder]=process;
    }

    public void Dispose()
    {
        foreach(var p in windows.Values) p.Dispose();
        windows.Clear();
    }
}
