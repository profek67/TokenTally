using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Json = System.Collections.Generic.Dictionary<string,object>;

// Account identifiers stay in the native process. Only linked row IDs reach the UI.
sealed class ModelUsage
{
    internal sealed class Bucket
    {
        public string profile, date, model;
        public long input, cached, output;
        public bool longContext;
    }

    internal sealed class Session
    {
        public string profile, model;
        public long sessionTokens, lastActive;
    }
    internal Session[] Live { get; private set; }

    sealed class Rollout
    {
        public long offset, total, compressedSize;
        public DateTime modified;
        public string model, id, lastModel;
        public long lastActive;
        public bool subagent;
        public Tuple<string,string> creator;
        public readonly Dictionary<string,Bucket> buckets = new Dictionary<string,Bucket>();
    }
    readonly Dictionary<string,Rollout> files = new Dictionary<string,Rollout>(StringComparer.OrdinalIgnoreCase);
    readonly JavaScriptSerializer parser = new JavaScriptSerializer();
    readonly byte[] buffer = new byte[65536], line = new byte[65536];

    internal Bucket[] Read(string[] homes,Dictionary<Tuple<string,string>,string> owners)
    {
        Live=new Session[0];
        if(owners.Count==0) { files.Clear(); return new Bucket[0]; }
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var sessions=new Dictionary<string,Rollout>(StringComparer.OrdinalIgnoreCase);
        foreach(var home in homes) {
            var dir=new DirectoryInfo(home);
            if(!dir.Exists || (dir.Attributes & FileAttributes.ReparsePoint)!=0) continue;
            foreach(var folder in new[]{"sessions","archived_sessions"})
                foreach(var file in Find(new DirectoryInfo(Path.Combine(home,folder)),4)) {
                    seen.Add(file.FullName);
                    Rollout state,previous;
                    bool compressed=file.Extension.Equals(".zst",StringComparison.OrdinalIgnoreCase);
                    if(!files.TryGetValue(file.FullName,out state) || (compressed
                        ? file.Length!=state.compressedSize || file.LastWriteTimeUtc!=state.modified
                        : file.Length<state.offset || (file.Length==state.offset && file.LastWriteTimeUtc!=state.modified)))
                        files[file.FullName]=state=new Rollout {id=compressed?Path.GetFileNameWithoutExtension(file.Name):file.Name};
                    if(state.creator!=null && !owners.ContainsKey(state.creator)) {
                        files.Remove(file.FullName);
                        continue;
                    }
                    try {
                        if(compressed ? state.compressedSize==0 : file.Length>state.offset) Scan(file,state,owners,compressed);
                    } catch(InvalidDataException) { files.Remove(file.FullName); continue; }
                    catch(IOException) { continue; }
                    catch(UnauthorizedAccessException) { continue; }
                    if(state.offset>0 && (!sessions.TryGetValue(state.id,out previous) || state.offset>previous.offset))
                        sessions[state.id]=state;
                }
        }
        foreach(var path in files.Keys.Where(path=>!seen.Contains(path)).ToArray()) files.Remove(path);
        var results=new Dictionary<string,Bucket>();
        var latest=new Dictionary<string,Session>();
        foreach(var state in sessions.Values) {
            string profile=owners[state.creator];
            foreach(var b in state.buckets.Values) Add(results,b,profile);
            Session prior;
            if(state.lastModel!=null && (!latest.TryGetValue(profile,out prior) || state.lastActive>prior.lastActive))
                latest[profile]=new Session { profile=profile, model=state.lastModel, lastActive=state.lastActive,
                    sessionTokens=state.buckets.Values.Sum(b=>b.input+b.output) };
        }
        Live=latest.Values.OrderByDescending(s=>s.lastActive).ToArray();
        return results.Values.OrderBy(b=>b.date).ThenBy(b=>b.model).ToArray();
    }

    static IEnumerable<FileInfo> Find(DirectoryInfo dir,int depth)
    {
        if(!dir.Exists || (dir.Attributes & FileAttributes.ReparsePoint)!=0) yield break;
        foreach(var f in dir.GetFiles("rollout-*.jsonl*"))
            if((f.Attributes & FileAttributes.ReparsePoint)==0 &&
                (f.Name.EndsWith(".jsonl",StringComparison.OrdinalIgnoreCase) ||
                 f.Name.EndsWith(".jsonl.zst",StringComparison.OrdinalIgnoreCase))) yield return f;
        if(depth>0) foreach(var child in dir.GetDirectories())
            foreach(var f in Find(child,depth-1)) yield return f;
    }

    void Scan(FileInfo file,Rollout state,Dictionary<Tuple<string,string>,string> owners,bool compressed)
    {
        using(var stream=new FileStream(file.FullName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete,4096,FileOptions.SequentialScan)) {
            stream.Position=state.offset;
            int len=0;
            long position=state.offset;
            foreach(int n in Blocks(stream,compressed)) {
                int from=0;
                while(from<n) {
                    int end=Array.IndexOf(buffer,(byte)'\n',from,n-from);
                    int size=(end<0?n:end)-from;
                    // Skip oversized lines and incomplete tails. Resume from the last complete event on refresh.
                    if(len+size<=line.Length) Buffer.BlockCopy(buffer,from,line,len,size);
                    len+=size;
                    if(end<0) break;
                    if(len<=line.Length) Parse(state,len);
                    if(state.offset==0 && (state.creator==null || !owners.ContainsKey(state.creator))) {
                        files.Remove(file.FullName);
                        return;
                    }
                    state.offset=position+end+1;
                    len=0;
                    from=end+1;
                }
                position+=n;
            }
            if(compressed) state.compressedSize=file.Length;
            state.modified=file.LastWriteTimeUtc;
        }
    }

    // Decode archived sessions in bounded blocks. Never write decompressed history to disk.
    IEnumerable<int> Blocks(Stream stream,bool compressed)
    {
        int n;
        if(!compressed) {
            while((n=stream.Read(buffer,0,buffer.Length))>0) yield return n;
            yield break;
        }
        var source=new byte[65536];
        var decoder=ZSTD_createDStream();
        if(decoder==IntPtr.Zero) throw new InvalidDataException();
        try {
            ulong remaining=ZSTD_initDStream(decoder);
            if(ZSTD_isError(remaining)!=0) throw new InvalidDataException();
            long decoded=0;
            while((n=stream.Read(source,0,source.Length))>0) {
                ulong consumed=0,written;
                do {
                    written=0;
                    remaining=ZSTD_decompressStream_simpleArgs(decoder,buffer,(ulong)buffer.Length,ref written,source,(ulong)n,ref consumed);
                    decoded+=(long)written;
                    if(ZSTD_isError(remaining)!=0 || decoded>4L*1024*1024*1024) throw new InvalidDataException();
                    if(written>0) yield return (int)written;
                } while(consumed<(ulong)n || (remaining!=0 && written==(ulong)buffer.Length));
            }
            if(remaining!=0) throw new InvalidDataException();
        } finally {
            ZSTD_freeDStream(decoder);
        }
    }

    // Windows x64 size_t is 64-bit.
    internal const string ZstdDll="TokenTally.Zstd.1.6.0.dll";
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    [DllImport(ZstdDll,CallingConvention=CallingConvention.Cdecl)] static extern IntPtr ZSTD_createDStream();
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    [DllImport(ZstdDll,CallingConvention=CallingConvention.Cdecl)] static extern ulong ZSTD_initDStream(IntPtr decoder);
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    [DllImport(ZstdDll,CallingConvention=CallingConvention.Cdecl)] static extern ulong ZSTD_decompressStream_simpleArgs(
        IntPtr decoder,[Out] byte[] dst,ulong capacity,ref ulong written,byte[] src,ulong size,ref ulong consumed);
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    [DllImport(ZstdDll,CallingConvention=CallingConvention.Cdecl)] static extern uint ZSTD_isError(ulong result);
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    [DllImport(ZstdDll,CallingConvention=CallingConvention.Cdecl)] static extern ulong ZSTD_freeDStream(IntPtr decoder);

    static long Count(Json obj,string key)
    {
        object value;
        if(obj==null || !obj.TryGetValue(key,out value)) return -1;
        return value is int || value is long ? Convert.ToInt64(value) : -1;
    }

    void Parse(Rollout state,int length)
    {
        string prefix=Encoding.UTF8.GetString(line,0,Math.Min(180,length));
        if(state.offset==0 ? !prefix.Contains("\"session_meta\"") :
            !prefix.Contains("\"turn_context\"") && !prefix.Contains("\"token_count\"")) return;
        Json item;
        try { item=parser.Deserialize<Json>(Encoding.UTF8.GetString(line,0,length)); }
        catch(ArgumentException) { return; }
        catch(InvalidOperationException) { return; }
        if(item==null) return;
        object type,payload,value;
        if(!item.TryGetValue("type",out type) || !item.TryGetValue("payload",out payload) || !(payload is Json)) return;
        var data=(Json)payload;
        // A fork can replay its parent's metadata. Only the file header identifies its creator.
        if(state.offset==0) {
            object user,account;
            if(Equals(type,"session_meta") && data.TryGetValue("account_scoped",out value) && Equals(value,true)
                && data.TryGetValue("creator_user_id",out user) && user is string
                && data.TryGetValue("creator_account_id",out account) && account is string) {
                state.creator=Tuple.Create((string)user,(string)account);
                state.subagent=data.TryGetValue("source",out value) && value is Json && ((Json)value).ContainsKey("subagent");
                Guid id;
                if(data.TryGetValue("id",out value) && Guid.TryParse(value as string,out id)) state.id=id.ToString("N");
            }
            return;
        }
        if(Equals(type,"turn_context")) {
            state.model=data.TryGetValue("model",out value)?value as string:null;
            if(state.model!=null && !Regex.IsMatch(state.model,@"\A[A-Za-z0-9_.:-]{1,96}\z")) state.model=null;
            return;
        }
        if(!Equals(type,"event_msg") || !data.TryGetValue("type",out value) || !Equals(value,"token_count")
            || !data.TryGetValue("info",out value) || !(value is Json)) return;
        var info=(Json)value;
        if(!info.TryGetValue("total_token_usage",out value)) return;
        long total=Count(value as Json,"total_tokens");
        // A replay of an older snapshot must never reset the session's cumulative counter.
        if(total<=state.total) return;
        long delta=total-state.total;
        state.total=total;
        if(state.model==null || !info.TryGetValue("last_token_usage",out value)) return;
        var usage=value as Json;
        long input=Count(usage,"input_tokens"),cached=Count(usage,"cached_input_tokens"),output=Count(usage,"output_tokens");
        // Replayed snapshots and discontinuities cannot reliably be priced as a new request.
        if(delta!=Count(usage,"total_tokens") || input<0 || cached<0 || cached>input || output<0
            || input>100000000 || output>100000000 || input+output!=delta) return;
        DateTimeOffset stamp;
        if(!item.TryGetValue("timestamp",out value) || !DateTimeOffset.TryParse(value as string,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal,out stamp)) return;
        Add(state.buckets,new Bucket {date=stamp.UtcDateTime.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture),
            model=state.model,input=input,cached=cached,output=output,longContext=input>272000});
        // Background review and delegated sessions contribute to daily totals but are not the user's active session.
        if(!state.subagent && state.model!="codex-auto-review" && stamp.ToUnixTimeMilliseconds()>=state.lastActive) {
            state.lastActive=stamp.ToUnixTimeMilliseconds();
            state.lastModel=state.model;
        }
    }

    static void Add(Dictionary<string,Bucket> map,Bucket row,string profile=null)
    {
        string key=profile+"/"+row.date+"/"+row.model+"/"+row.longContext;
        Bucket bucket;
        if(!map.TryGetValue(key,out bucket))
            map[key]=bucket=new Bucket {profile=profile,date=row.date,model=row.model,longContext=row.longContext};
        bucket.input+=row.input;
        bucket.cached+=row.cached;
        bucket.output+=row.output;
    }
}
