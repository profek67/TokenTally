using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

static class ProfileLaunch
{
    internal static readonly string DesktopAlias=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            @"Microsoft\WindowsApps\OpenAI.Codex_2p2nqsd0c76g0\chatgpt-desktop.exe");

    internal static void SetProfile(ProcessStartInfo start,string home)
    {
        if(String.IsNullOrWhiteSpace(home) || !Path.IsPathRooted(home) || !Directory.Exists(home))
            throw new UserError("Could not open the local account folder.");
        foreach(var key in start.EnvironmentVariables.Keys.Cast<string>().ToArray()) {
            if(key.StartsWith("CODEX_", StringComparison.OrdinalIgnoreCase) ||
               key.StartsWith("OPENAI_", StringComparison.OrdinalIgnoreCase) ||
               key.StartsWith("CHATGPT_", StringComparison.OrdinalIgnoreCase))
                start.EnvironmentVariables.Remove(key);
        }
        start.EnvironmentVariables["CODEX_HOME"]=Path.GetFullPath(home);
    }

    internal static void EnsureFolder(string path)
    {
        if((Directory.CreateDirectory(path).Attributes & FileAttributes.ReparsePoint)!=0)
            throw new UserError("Choose a local, unlinked folder for desktop app data.");
    }

    internal static ProcessStartInfo DesktopStartInfo(string home,string alias)
    {
        if(!File.Exists(alias))
            throw new UserError("Install or update the ChatGPT desktop app from Microsoft Store and enable its chatgpt-desktop.exe app execution alias.");
        var start=new ProcessStartInfo(alias) { UseShellExecute=false, WorkingDirectory=Path.GetDirectoryName(alias) };
        SetProfile(start,home);
        // Desktop must use the same credential store as the linked CLI home.
        var config=Path.Combine(home,"config.toml");
        if(!File.Exists(config)) {
            using(var file=new FileStream(config,FileMode.CreateNew,FileAccess.Write))
            using(var writer=new StreamWriter(file)) writer.WriteLine("cli_auth_credentials_store = \"auto\"");
        }
        // Desktop builds may otherwise forward this launch to the default window.
        var data=Path.Combine(home,"Desktop");
        EnsureFolder(data);
        start.EnvironmentVariables["CODEX_ELECTRON_USER_DATA_PATH"]=data;
        start.Arguments="--user-data-dir=\""+data+"\"";
        return start;
    }
}

sealed class ChatWindows : IDisposable
{
    readonly Dictionary<string,Process> windows=new Dictionary<string,Process>();

    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr window,int action);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);

    internal static ProcessStartInfo StartInfo(string folder,string alias)
    {
        ProfileLaunch.EnsureFolder(Path.GetDirectoryName(folder));
        ProfileLaunch.EnsureFolder(folder);
        // Keep desktop sign-ins separate from old browser data and linked Codex homes.
        var home=Path.Combine(folder,"Native");
        ProfileLaunch.EnsureFolder(home);
        return ProfileLaunch.DesktopStartInfo(home,alias);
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
        process=Process.Start(StartInfo(folder,ProfileLaunch.DesktopAlias));
        if(process==null) throw new UserError("The ChatGPT desktop app did not start. Check its installation.");
        windows[folder]=process;
    }

    public void Dispose()
    {
        foreach(var p in windows.Values) p.Dispose();
        windows.Clear();
    }
}
