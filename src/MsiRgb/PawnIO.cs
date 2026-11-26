using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace MsiRgb;

/// <summary>
/// Thin wrapper around PawnIOLib.dll (https://pawnio.eu).
/// API (PawnIOLib.h): HRESULT pawnio_open(PHANDLE), pawnio_load(HANDLE, const UCHAR*, SIZE_T bytes),
/// pawnio_execute(HANDLE, PCSTR name, const ULONG64* in, SIZE_T inCount, PULONG64 out, SIZE_T outCount, PSIZE_T written),
/// pawnio_close(HANDLE). Counts are ULONG64 elements, not bytes.
/// </summary>
public sealed class PawnIO : IDisposable
{
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int OpenFn(out IntPtr handle);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int LoadFn(IntPtr handle, byte[] blob, UIntPtr size);
    [UnmanagedFunctionPointer(CallingConvention.StdCall, CharSet = CharSet.Ansi)]
    private delegate int ExecuteFn(IntPtr handle, string name, ulong[] input, UIntPtr inCount,
                                   ulong[] output, UIntPtr outCount, out UIntPtr written);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int CloseFn(IntPtr handle);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int VersionFn(out uint version);

    private static IntPtr s_lib;
    private static OpenFn? s_open;
    private static LoadFn? s_load;
    private static ExecuteFn? s_exec;
    private static CloseFn? s_close;
    private static VersionFn? s_version;

    private IntPtr _handle;

    public string ModuleName { get; }

    private static void EnsureLibrary()
    {
        if (s_lib != IntPtr.Zero) return;

        string? dir = null;
        using (var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO"))
            dir = key?.GetValue("InstallLocation") as string;
        if (string.IsNullOrEmpty(dir))
            dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "PawnIO");

        string path = Path.Combine(dir, "PawnIOLib.dll");
        if (!File.Exists(path))
            throw new InvalidOperationException(
                $"PawnIOLib.dll nicht gefunden ({path}). PawnIO installieren: https://pawnio.eu");

        s_lib = NativeLibrary.Load(path);
        T Get<T>(string n) where T : Delegate =>
            Marshal.GetDelegateForFunctionPointer<T>(NativeLibrary.GetExport(s_lib, n));
        s_open = Get<OpenFn>("pawnio_open");
        s_load = Get<LoadFn>("pawnio_load");
        s_exec = Get<ExecuteFn>("pawnio_execute");
        s_close = Get<CloseFn>("pawnio_close");
        s_version = Get<VersionFn>("pawnio_version");
    }

    public static string Version()
    {
        EnsureLibrary();
        Check(s_version!(out uint v), "pawnio_version");
        return $"{v >> 16}.{(v >> 8) & 0xFF}.{v & 0xFF}";
    }

    /// <summary>Opens PawnIO and loads a signed module blob (e.g. SmbusPIIX4.bin / LpcIO.bin).</summary>
    public PawnIO(string modulePath)
    {
        EnsureLibrary();
        ModuleName = Path.GetFileName(modulePath);
        byte[] blob = File.ReadAllBytes(modulePath);
        Check(s_open!(out _handle), "pawnio_open");
        try
        {
            Check(s_load!(_handle, blob, (UIntPtr)blob.Length), $"pawnio_load({ModuleName})");
        }
        catch
        {
            s_close!(_handle);
            _handle = IntPtr.Zero;
            throw;
        }
    }

    /// <summary>Executes an ioctl; returns HRESULT (0 = OK) without throwing.</summary>
    public int TryExecute(string name, ulong[] input, int outCount, out ulong[] output)
    {
        output = new ulong[Math.Max(outCount, 0)];
        int hr = s_exec!(_handle, name, input, (UIntPtr)input.Length, output, (UIntPtr)output.Length, out _);
        return hr;
    }

    public ulong[] Execute(string name, ulong[] input, int outCount)
    {
        Check(TryExecute(name, input, outCount, out var o), name);
        return o;
    }

    private static void Check(int hr, string what)
    {
        if (hr < 0) throw new PawnIOException(what, hr);
    }

    public void Dispose()
    {
        if (_handle != IntPtr.Zero)
        {
            s_close!(_handle);
            _handle = IntPtr.Zero;
        }
    }

    /// <summary>Find a module binary next to the EXE, in ./modules or in an explicit directory.</summary>
    public static string FindModule(string baseName, string? moduleDir)
    {
        var dirs = new List<string>();
        if (!string.IsNullOrEmpty(moduleDir)) dirs.Add(moduleDir);
        dirs.Add(AppContext.BaseDirectory);
        dirs.Add(Path.Combine(AppContext.BaseDirectory, "modules"));
        foreach (var d in dirs)
            foreach (var ext in new[] { ".bin", ".amx" })
            {
                var p = Path.Combine(d, baseName + ext);
                if (File.Exists(p)) return p;
            }
        throw new FileNotFoundException(
            $"PawnIO-Modul {baseName}.bin nicht gefunden. Aus https://github.com/namazso/PawnIO.Modules/releases " +
            $"herunterladen und neben die EXE oder nach ./modules legen (oder --module-dir angeben).");
    }
}

public sealed class PawnIOException : Exception
{
    public int HResult32 { get; }
    public PawnIOException(string what, int hr)
        : base($"{what} fehlgeschlagen: HRESULT 0x{hr:X8}") => HResult32 = hr;
}
