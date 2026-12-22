using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace Sdvig;

internal sealed class SqliteSnapshot : IDisposable
{
    const string Library = "sdvig_sqlite";
    static SqliteSnapshot()
    {
        NativeLibrary.SetDllImportResolver(typeof(SqliteSnapshot).Assembly,(name,assembly,search)=>{
            if(name!=Library)return IntPtr.Zero;
            string library=OperatingSystem.IsWindows() ? "winsqlite3.dll" :
                OperatingSystem.IsMacOS() ? "/usr/lib/libsqlite3.dylib" : "libsqlite3.so.0";
            if(NativeLibrary.TryLoad(library,out var handle))return handle;
            throw new IOException($"SQLite library unavailable: {library}");
        });
    }
    const CallingConvention C = CallingConvention.Cdecl;
    [DllImport(Library, CallingConvention=C)]
    static extern int sqlite3_open_v2(byte[] filename,out IntPtr db,int flags,IntPtr vfs);
    [DllImport(Library, CallingConvention=C)]
    static extern int sqlite3_close(IntPtr db);
    [UnmanagedFunctionPointer(C)]
    delegate int Row(IntPtr context,int columns,IntPtr values,IntPtr names);
    [DllImport(Library, CallingConvention=C)]
    static extern int sqlite3_exec(IntPtr db,byte[] sql,Row? callback,IntPtr context,IntPtr error);
    [DllImport(Library, CallingConvention=C)]
    static extern IntPtr sqlite3_errmsg(IntPtr db);
    readonly IntPtr db;

    SqliteSnapshot(string path,bool create)
    {
        if(sqlite3_open_v2(Utf8(path),out db,create ? 6 : 1,IntPtr.Zero)!=0)
        {
            var message=Marshal.PtrToStringUTF8(sqlite3_errmsg(db));
            Dispose();
            throw new IOException(message);
        }
    }
    static byte[] Utf8(string value)=>Encoding.UTF8.GetBytes(value+"\0");
    public void Dispose()=>sqlite3_close(db);
    string? Execute(string sql)
    {
        string? value=null;
        int rc=sqlite3_exec(db,Utf8(sql),(_,_,values,_)=>{
            value=Marshal.PtrToStringUTF8(Marshal.ReadIntPtr(values));return 0;
        },IntPtr.Zero,IntPtr.Zero);
        if(rc!=0)
        {
            var message=Marshal.PtrToStringUTF8(sqlite3_errmsg(db));
            if(rc is 11 or 26)throw new InvalidDataException(message);
            throw new IOException(message);
        }
        return value;
    }
    public static void Create(string path,byte[] data)
    {
        using var file=new SqliteSnapshot(path,true);
        file.Execute("PRAGMA synchronous=FULL; BEGIN; PRAGMA user_version=203; CREATE TABLE snapshot(id INTEGER PRIMARY KEY CHECK(id=1), payload TEXT NOT NULL, digest TEXT NOT NULL);"+
            $"INSERT INTO snapshot VALUES(1,'{Convert.ToBase64String(data)}','{Convert.ToHexString(SHA256.HashData(data))}'); COMMIT;");
    }
    public static bool IsDatabase(string path)
    {
        using var file=File.OpenRead(path);
        Span<byte> header=stackalloc byte[16];
        return file.ReadAtLeast(header,16,false)==16 && header.SequenceEqual("SQLite format 3\0"u8);
    }
    // Only trust the JSON mirror if its bytes match the committed row, even when its payload is damaged.
    public static bool Confirms(string path,byte[] mirror)
    {
        using var file=new SqliteSnapshot(path,false);
        return file.Execute("PRAGMA user_version")=="203" &&
            file.Execute("SELECT digest FROM snapshot WHERE id=1")==Convert.ToHexString(SHA256.HashData(mirror));
    }

    public static byte[] Read(string path)=>Read(path,out _);

    public static byte[] Read(string path,out int version)
    {
        using var file=new SqliteSnapshot(path,false);
        var marker=int.Parse(file.Execute("PRAGMA user_version")!);
        if(file.Execute("PRAGMA integrity_check")!="ok")throw new InvalidDataException("SQLite integrity_check failed.");
        // Empty or unrelated databases can pass integrity_check.
        if(file.Execute("SELECT count(*) FROM pragma_table_info('snapshot') WHERE name IN ('id','payload','digest')")!="3")
            throw new InvalidDataException("Missing snapshot table or columns.");
        // Expose the generation only for a recognised snapshot, even if its payload fails validation.
        version=marker;
        var data=Convert.FromBase64String(file.Execute("SELECT payload FROM snapshot WHERE id=1") ?? throw new InvalidDataException("Missing snapshot."));
        if(file.Execute("SELECT digest FROM snapshot WHERE id=1")!=Convert.ToHexString(SHA256.HashData(data)))
            throw new InvalidDataException("Snapshot checksum mismatch.");
        return data;
    }
}
