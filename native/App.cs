using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

[assembly: AssemblyTitle("TokenTally")]
[assembly: AssemblyProduct("TokenTally")]
[assembly: AssemblyVersion("4.5.2.0")]

static class App
{
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr LoadLibraryEx(string path, IntPtr file, int flags);

    internal const string Home = "https://tokentally.invalid/";
    const string Headers = "Content-Type: text/html; charset=utf-8\r\nCache-Control: no-store\r\n" +
        "Content-Security-Policy: default-src 'none'; script-src 'unsafe-inline'; " +
        "style-src 'unsafe-inline'; font-src data:; img-src data:; " +
        "form-action 'none'; base-uri 'none'; frame-ancestors 'none'";
    static readonly Assembly Bundle = typeof(App).Assembly;
#if SMOKE
    static readonly string Root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "TestProfile");
#else
    static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TokenTally");
#endif

    static byte[] Read(string name)
    {
        using (var file = Bundle.GetManifestResourceStream(name))
        using (var reader = new BinaryReader(file))
            return reader.ReadBytes((int)file.Length);
    }

    [STAThread]
    static void Main()
    {
        try {
            Directory.CreateDirectory(Root);
            using (var gate = File.Open(Path.Combine(Root, "running.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
                Run();
        } catch (IOException) {
            MessageBox.Show("TokenTally is already open or its data folder is unavailable. Check the Windows notification area to restore it.", "TokenTally");
        }
    }

    static readonly string ThemeFile = Path.Combine(Root, "window-theme.txt");

    static void ApplyTheme(Form window, bool light)
    {
        window.BackColor = light ? Color.FromArgb(247,248,252) : Color.FromArgb(16,17,24);
        if (SystemInformation.HighContrast) return;
        int dark = light ? 0 : 1;
        if (DwmSetWindowAttribute(window.Handle, 20, ref dark, sizeof(int)) != 0)
            DwmSetWindowAttribute(window.Handle, 19, ref dark, sizeof(int));
        // Windows 11 caption and text colors. Older versions keep the system caption.
        int caption = ColorTranslator.ToWin32(window.BackColor);
        int text = ColorTranslator.ToWin32(light ? Color.FromArgb(25,27,42) : Color.FromArgb(244,245,252));
        DwmSetWindowAttribute(window.Handle, 35, ref caption, sizeof(int));
        DwmSetWindowAttribute(window.Handle, 36, ref text, sizeof(int));
    }

    static void Run()
    {
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => {
            var name = new AssemblyName(e.Name).Name;
            if (name != "Microsoft.Web.WebView2.Core" && name != "Microsoft.Web.WebView2.WinForms") return null;
            return Assembly.Load(Read(name + ".dll"));
        };
        Application.EnableVisualStyles();
        var bounds = Screen.PrimaryScreen.WorkingArea;
        var window = new Form {
            Text = "TokenTally v" + Bundle.GetName().Version.ToString(3), Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath),
            BackColor = Color.FromArgb(17, 18, 25), StartPosition = FormStartPosition.Manual
        };
        using (var graphics = window.CreateGraphics()) {
            float scale = graphics.DpiX / 96;
            window.MinimumSize = new Size(Math.Min(bounds.Width, (int)(780 * scale)), Math.Min(bounds.Height, (int)(560 * scale)));
            window.Size = new Size(Math.Min(bounds.Width, (int)(1200 * scale)), Math.Min(bounds.Height, (int)(820 * scale)));
            window.Location = new Point(bounds.Left + (bounds.Width - window.Width) / 2, bounds.Top + (bounds.Height - window.Height) / 2);
        }
        bool light = false;
        try { light = File.Exists(ThemeFile) && File.ReadAllText(ThemeFile) == "light"; }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        ApplyTheme(window, light);
        window.Shown += Start;
#if SMOKE
        Application.Run(window);
#else
        RunWithTray(window,light);
#endif
    }

    static NotifyIcon tray;
    static void TrayAction(Form window,string action)
    {
        if(window.IsDisposed) return;
        var view=window.Controls.OfType<WebView2>().FirstOrDefault();
        if(view==null || view.IsDisposed) return;
        try {
            var web=view.CoreWebView2;
            if(web!=null && web.Source==Home)
                web.PostWebMessageAsJson(new JavaScriptSerializer().Serialize(new {trayAction=action}));
        } catch(InvalidOperationException) { }
    }

    static bool closeToTray;

    static void RunWithTray(Form window,bool light)
    {
        using (var icon = new NotifyIcon())
        using (var menu = new TrayMenu(window.Icon,light))
        using (var live = new Timer { Interval = 30000 })
        using (var timer = new Timer { Interval = 6 * 60 * 60 * 1000 }) {
            tray = icon;
            icon.Icon = window.Icon;
            icon.Text = "TokenTally";
            icon.ContextMenuStrip = menu;
            var previous = FormWindowState.Normal;
            EventHandler restore = (s,e) => {
                window.Show();
                window.WindowState = previous;
                window.Activate();
            };
            menu.Items.Add("Show TokenTally", null, restore);
            menu.Items.Add("Account limits",null,(s,e)=>{ restore(s,e); TrayAction(window,"limits"); });
            menu.Items.Add("Open Analytics",null,(s,e)=>{ restore(s,e); TrayAction(window,"analytics"); });
            menu.Items.Add("Refresh usage",null,(s,e)=>TrayAction(window,"refresh"));
            menu.Items.Add("Settings",null,(s,e)=>{ restore(s,e); TrayAction(window,"settings"); });
            menu.Items.Add(new ToolStripSeparator());
            icon.MouseClick += (s,e) => { if (e.Button == MouseButtons.Left) restore(s,e); };
            // The embedded browser can throttle timers while the window is hidden.
            live.Tick += (s,e) => TrayAction(window,"scan");
            window.Resize += (s,e) => {
                live.Enabled=window.WindowState==FormWindowState.Minimized;
                if(live.Enabled) window.Hide();
                else previous=window.WindowState;
            };
            Updater pending = null;
            bool normalExit = false;
            var check = menu.Items.Add("Check for updates");
            EventHandler checkNow = async (sender,e) => {
                if (!check.Enabled) return;
                check.Enabled = false;
                check.Text = "Checking for updates…";
                try {
                    pending = await Updater.Check(Bundle.GetName().Version);
                    if (window.IsDisposed) return;
                    check.Text = pending == null ? "Up to date · Check again" : "Update ready · Quit to install";
                } catch (Exception) {
                    if (!window.IsDisposed) check.Text = "Update check failed · Retry";
                }
                if (!window.IsDisposed) check.Enabled = pending == null;
            };
            check.Click += checkNow;
            timer.Tick += checkNow;
            window.Shown += checkNow;
            window.FormClosed += (s,e) => normalExit = e.CloseReason == CloseReason.UserClosing;
            bool quitting=false;
            window.FormClosing += (s,e) => {
                if(closeToTray && !quitting && e.CloseReason==CloseReason.UserClosing){
                    e.Cancel=true;
                    window.WindowState=FormWindowState.Minimized;
                }
            };
            menu.Items.Add("Quit", null, (s,e) => { quitting=true; window.Close(); });
            icon.Visible = true;
            timer.Start();
            Application.Run(window);
            icon.Visible = false;
            tray = null;
            if (normalExit && pending != null) {
                try { pending.Install(Application.ExecutablePath); }
                catch (Exception) {
                    MessageBox.Show("TokenTally could not install the update. Keep the EXE in a writable folder and try again, or download the latest release from GitHub.", "TokenTally");
                }
            }
        }
    }

    sealed class WindowMessage
    {
        public string action { get; set; }
        public string theme { get; set; }
        public string total { get; set; }
        public string alert { get; set; }
        public string today { get; set; }
        public string session { get; set; }
        public string limits { get; set; }
        public bool hideUsage { get; set; }
        public bool closeToTray { get; set; }
    }

    static void UpdateWindow(Form window, WebView2 view, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (window.IsDisposed || e.Source != Home || view.CoreWebView2.Source != Home) return;
        var json = e.WebMessageAsJson;
        if (json.Length > 2048) return;
        WindowMessage info;
        try { info = new JavaScriptSerializer().Deserialize<WindowMessage>(json); }
        catch (Exception) { return; }
        if (info == null) return;
        if (info.action == "theme" && (info.theme == "light" || info.theme == "dark")) {
            ApplyTheme(window, info.theme == "light");
            if(tray!=null) ((TrayMenu)tray.ContextMenuStrip).SetTheme(info.theme=="light");
            view.DefaultBackgroundColor = window.BackColor;
            try { File.WriteAllText(ThemeFile, info.theme); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return;
        }
        if (tray == null || info.action != "tray") return;
        closeToTray=info.closeToTray;
        ((TrayMenu)tray.ContextMenuStrip).SetUsage(info.total,info.today,info.session,info.limits,info.hideUsage);
        tray.Text = info.hideUsage || String.IsNullOrEmpty(info.total) || info.total.Length>35
            ? "TokenTally" : "TokenTally · " + info.total;
        if (!String.IsNullOrWhiteSpace(info.alert) && info.alert.Length <= 240)
            tray.ShowBalloonTip(8000, "TokenTally", info.alert, ToolTipIcon.Info);
    }

    static async void Start(object sender, EventArgs args)
    {
        var window = (Form)sender;
        try {
            Directory.CreateDirectory(Root);
            foreach (var name in new[] { "WebView2Loader.dll", "WebView2-LICENSE.txt", "WebView2-NOTICE.txt", "Zstd-LICENSE.txt", ModelUsage.ZstdDll }) {
                var path = Path.Combine(Root, name);
                var bytes = Read(name);
                if (File.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("Unexpected linked runtime file.");
                if (!File.Exists(path) || !File.ReadAllBytes(path).SequenceEqual(bytes))
                    File.WriteAllBytes(path, bytes);
                if (name == ModelUsage.ZstdDll) {
                    // Hold the verified file against replacement until Windows loads it for the process lifetime.
                    const int LoadLibrarySearchSystem32 = 0x800;
                    using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read)) {
                        if (!File.ReadAllBytes(path).SequenceEqual(bytes) ||
                            LoadLibraryEx(path, IntPtr.Zero, LoadLibrarySearchSystem32) == IntPtr.Zero)
                            throw new IOException("Unable to load the bundled Zstandard library.");
                    }
                }
            }
            CoreWebView2Environment.SetLoaderDllFolderPath(Root);
            var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(Root, "Profile"));
            if (window.IsDisposed) return;
            var view = new WebView2 { Dock = DockStyle.Fill, AllowExternalDrop = false, DefaultBackgroundColor = window.BackColor };
            window.Controls.Add(view);
            await view.EnsureCoreWebView2Async(env);
            var web = view.CoreWebView2;
            Action memoryTarget = () => {
                try {
                    web.MemoryUsageTargetLevel = window.Visible
                        ? CoreWebView2MemoryUsageTargetLevel.Normal
                        : CoreWebView2MemoryUsageTargetLevel.Low;
                } catch (COMException) { }
                catch (InvalidOperationException) { }
            };
            window.VisibleChanged += (s,e) => memoryTarget();
            memoryTarget();
            web.Settings.AreDevToolsEnabled = false;
            web.Settings.AreDefaultContextMenusEnabled = false;
            web.Settings.AreHostObjectsAllowed = false;
            web.Settings.IsWebMessageEnabled = true;
            web.Settings.AreBrowserAcceleratorKeysEnabled = false;
            web.Settings.IsGeneralAutofillEnabled = false;
            web.Settings.IsPasswordAutosaveEnabled = false;
            web.NewWindowRequested += (s, e) => e.Handled = true;
            web.NavigationStarting += (s, e) => e.Cancel = e.Uri != Home;
            web.PermissionRequested += (s, e) => e.State = CoreWebView2PermissionState.Deny;
            web.DownloadStarting += (s, e) => e.Cancel = true;
            web.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
            web.WebResourceRequested += (s, e) => {
                e.Response = e.Request.Uri == Home
                    ? env.CreateWebResourceResponse(Bundle.GetManifestResourceStream("home"), 200, "OK", Headers)
                    : env.CreateWebResourceResponse(null, 403, "Offline", "");
            };
            var bridge = new Bridge(web, Root);
            web.WebMessageReceived += (s,e) => UpdateWindow(window,view,e);
            window.FormClosing += (s, e) => { if(!e.Cancel) bridge.Close(); };
            web.Navigate(Home);
            view.Focus();
        }
        catch (Exception) {
            if (window.IsDisposed) return;
            var error = "TokenTally couldn't start. Check that Microsoft Edge WebView2 Runtime is installed and local storage is accessible.";
#if SMOKE
            File.WriteAllText(Path.Combine(Root, "error.txt"), error);
#else
            MessageBox.Show(window, error, "TokenTally", MessageBoxButtons.OK, MessageBoxIcon.Error);
#endif
            window.Close();
        }
    }
}
