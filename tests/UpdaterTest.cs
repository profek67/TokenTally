using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Web.Script.Serialization;

[assembly: AssemblyVersion("1.0.0.0")]
class UpdaterTest
{
    static void Reject(Action attempt)
    {
        try { attempt(); }
        catch (InvalidDataException) { return; }
        throw new Exception("Accepted invalid update");
    }

    // Run only from UpdaterTest.ps1, which compiles this disposable executable inside build/.
    static void Main(string[] args)
    {
        var old = typeof(UpdaterTest).Assembly;
        var before = old.GetName().Version;
        var version = AssemblyName.GetAssemblyName(args[0]).Version;
        var bytes = File.ReadAllBytes(args[0]);
        var tag = "v" + version.ToString(3);
        const string releases = "https://github.com/profek67/TokenTally/releases/";
        string digest;
        using(var hash = SHA256.Create())
            digest = "sha256:" + BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();
        var json = new JavaScriptSerializer().Serialize(new {
            tag_name=tag, html_url=releases+"tag/"+tag, draft=false, prerelease=false,
            assets=new[]{ new { name="TokenTally.exe", size=bytes.Length, digest,
                browser_download_url=releases+"download/"+tag+"/TokenTally.exe" } }
        });
        if (Updater.Parse(json,version)!=null || Updater.Parse(json,new Version(9999,0,0,0))!=null)
            throw new Exception("Accepted same or older version");
        Reject(()=>Updater.Parse(json.Replace("profek67","another"),before));
        Reject(()=>Updater.Parse(json.Replace("https:","http:"),before));
        Reject(()=>Updater.Parse(json.Replace("false","true"),before));
        var update=Updater.Parse(json,before);
        bytes[0]^=1;
        Reject(()=>update.Verify(bytes));
        bytes[0]^=1;
        update.Verify(bytes);
        update.Install(old.Location);
    }
}
