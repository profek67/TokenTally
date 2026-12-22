using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

[assembly: AssemblyTitle("TokenTally")]
[assembly: AssemblyProduct("TokenTally")]
[assembly: AssemblyVersion("3.0.1.0")]

static class App
{
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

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
            MessageBox.Show("TokenTally is already open or its data folder is unavailable.", "TokenTally");
        }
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
            Text = "TokenTally", Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath),
            BackColor = Color.FromArgb(17, 18, 25), StartPosition = FormStartPosition.Manual
        };
        using (var graphics = window.CreateGraphics()) {
            float scale = graphics.DpiX / 96;
            window.MinimumSize = new Size(Math.Min(bounds.Width, (int)(780 * scale)), Math.Min(bounds.Height, (int)(560 * scale)));
            window.Size = new Size(Math.Min(bounds.Width, (int)(1200 * scale)), Math.Min(bounds.Height, (int)(820 * scale)));
            window.Location = new Point(bounds.Left + (bounds.Width - window.Width) / 2, bounds.Top + (bounds.Height - window.Height) / 2);
        }
        int darkTitle = 1;
        if (DwmSetWindowAttribute(window.Handle, 20, ref darkTitle, sizeof(int)) != 0)
            DwmSetWindowAttribute(window.Handle, 19, ref darkTitle, sizeof(int));
        window.Shown += Start;
        Application.Run(window);
    }

    static async void Start(object sender, EventArgs args)
    {
        var window = (Form)sender;
        try {
            window.Text="TokenTally · Preparing Codex…";
            try {
                Profiles.Prepared=await System.Threading.Tasks.Task.Run(()=>Runtime.Prepare(Root));
            } catch(Exception) {
                if(!window.IsDisposed) {
                    MessageBox.Show(window,"Couldn’t prepare the bundled Codex runtime. Check for 500 MB of free space and write access to Local AppData, then reopen TokenTally.","TokenTally");
                    window.Close();
                }
                return;
            }
            if(window.IsDisposed) return;
            window.Text="TokenTally";
            foreach (var name in new[] { "WebView2Loader.dll", "WebView2-LICENSE.txt", "WebView2-NOTICE.txt" }) {
                var path = Path.Combine(Root, name);
                var bytes = Read(name);
                if (!File.Exists(path) || !File.ReadAllBytes(path).SequenceEqual(bytes))
                    File.WriteAllBytes(path, bytes);
            }
            CoreWebView2Environment.SetLoaderDllFolderPath(Root);
            var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(Root, "Profile"));
            if (window.IsDisposed) return;
            var view = new WebView2 { Dock = DockStyle.Fill, AllowExternalDrop = false, DefaultBackgroundColor = window.BackColor };
            window.Controls.Add(view);
            await view.EnsureCoreWebView2Async(env);
            var web = view.CoreWebView2;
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
            window.FormClosing += (s, e) => bridge.Close();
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
