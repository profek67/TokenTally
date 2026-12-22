using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;

static class Runtime
{
    const string Sha = "A6820F2E507DA17CA63F7D27B0AB1DAE8481895F99F8F3192924C6C0FDDD2213";
    static bool Valid(string file)
    {
        if (!File.Exists(file)) return false;
        using(var hash=SHA256.Create())
        using(var stream=File.OpenRead(file))
            return BitConverter.ToString(hash.ComputeHash(stream)).Replace("-","")==Sha;
    }

    internal static string Prepare(string root)
    {
#if !SMOKE
        var installed=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"Programs\OpenAI\Codex\bin\codex.exe");
        if (File.Exists(installed)) return installed;
#endif
        var dir=Directory.CreateDirectory(Path.Combine(root,"Runtime","0.179.0")).FullName;
        var file=Path.Combine(dir,"codex.exe");
        if(Valid(file)) return file;
        var bundle=typeof(Runtime).Assembly;
        foreach(var name in new[]{"codex-LICENSE.txt","codex-NOTICE.txt"})
            using(var src=bundle.GetManifestResourceStream(name))
            using(var dst=File.Create(Path.Combine(dir,name))) src.CopyTo(dst);
        var tmp=Path.Combine(dir,Path.GetRandomFileName());
        try {
            using(var src=bundle.GetManifestResourceStream("codex.gz"))
            using(var gzip=new GZipStream(src,CompressionMode.Decompress))
            using(var dst=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                gzip.CopyTo(dst);
            if(!Valid(tmp)) throw new InvalidDataException();
            if(File.Exists(file)) File.Replace(tmp,file,null);
            else File.Move(tmp,file);
        } finally { if(File.Exists(tmp)) File.Delete(tmp); }
        return file;
    }
}
