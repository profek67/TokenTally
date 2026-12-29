using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

// The trust boundary is the public repository and its authenticated HTTPS release metadata.
sealed class Updater
{
    const string Repo = "profek67/TokenTally";
    const string Latest = "https://api.github.com/repos/" + Repo + "/releases/latest";
    const string Releases = "https://github.com/" + Repo + "/releases/";
    const int MaxSize = 32 * 1024 * 1024;

    sealed class Release
    {
        public string tag_name { get; set; }
        public string html_url { get; set; }
        public bool? draft { get; set; }
        public bool? prerelease { get; set; }
        public Asset[] assets { get; set; }
    }

    sealed class Asset
    {
        public string name { get; set; }
        public string digest { get; set; }
        public string browser_download_url { get; set; }
        public int size { get; set; }
    }

    readonly Asset asset;
    readonly Version version;
    byte[] payload;

    Updater(Asset asset, Version version)
    {
        this.asset = asset;
        this.version = version;
    }

    internal static Updater Parse(string json, Version installed)
    {
        var release = new JavaScriptSerializer().Deserialize<Release>(json);
        Version next;
        if (release == null || release.draft != false || release.prerelease != false ||
            String.IsNullOrEmpty(release.tag_name) ||
            !Version.TryParse(release.tag_name.Substring(1) + ".0", out next) ||
            next.Revision != 0 || release.tag_name != "v" + next.ToString(3) ||
            release.html_url != Releases + "tag/" + release.tag_name)
            throw new InvalidDataException();
        if (next <= installed) return null;
        var exe = release.assets.Single(x => x.name == "TokenTally.exe");
        if (exe.size < 1 || exe.size > MaxSize || String.IsNullOrEmpty(exe.digest) ||
            exe.browser_download_url != Releases + "download/" + release.tag_name + "/TokenTally.exe")
            throw new InvalidDataException();
        return new Updater(exe, next);
    }

    internal static async Task<Updater> Check(Version installed)
    {
        // The desktop Framework compiler can select legacy TLS defaults without an app.config.
        ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
        using (var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })) {
            client.DefaultRequestHeaders.UserAgent.ParseAdd("TokenTally/" + installed.ToString(3));
            client.Timeout = TimeSpan.FromSeconds(45);
            client.MaxResponseContentBufferSize = MaxSize;
            var next = Parse(await client.GetStringAsync(Latest).ConfigureAwait(false), installed);
            if (next == null) return null;
            byte[] bytes;
            using (var response = await client.GetAsync(next.asset.browser_download_url).ConfigureAwait(false)) {
                if (response.StatusCode == HttpStatusCode.Found) {
                    var url = response.Headers.Location;
                    if (url == null || !url.IsAbsoluteUri || url.Scheme != "https" || !url.IsDefaultPort ||
                        url.UserInfo.Length != 0 || url.Host != "release-assets.githubusercontent.com")
                        throw new InvalidDataException();
                    bytes = await client.GetByteArrayAsync(url).ConfigureAwait(false);
                } else {
                    response.EnsureSuccessStatusCode();
                    bytes = await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                }
            }
            next.Verify(bytes);
            return next;
        }
    }

    internal void Verify(byte[] bytes)
    {
        using (var hash = SHA256.Create()) {
            if (bytes.Length != asset.size ||
                "sha256:" + BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant() != asset.digest)
                throw new InvalidDataException();
        }
        payload = bytes;
    }

    internal void Install(string target)
    {
        // Keep the verified bytes in memory until normal exit. Stage on the same volume for atomic replacement.
        var temp = Path.Combine(Path.GetDirectoryName(target), Path.GetRandomFileName());
        var backup = target + ".previous";
        var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try {
            using (file) {
                file.Write(payload, 0, payload.Length);
                file.Flush(true);
            }
            var candidate = AssemblyName.GetAssemblyName(temp);
            var current = AssemblyName.GetAssemblyName(target);
            if (candidate.Name != "TokenTally" || current.Name != candidate.Name ||
                candidate.Version != version || current.Version >= version)
                throw new InvalidDataException();
            if (File.Exists(backup) && AssemblyName.GetAssemblyName(backup).Name != current.Name)
                throw new InvalidDataException();
            File.Replace(temp, target, backup);
        } finally {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }
}
