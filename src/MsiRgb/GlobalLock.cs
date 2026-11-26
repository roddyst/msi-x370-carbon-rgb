namespace MsiRgb;

/// <summary>
/// Holds the named mutexes MSI / PawnIO / HWiNFO-style tools use to serialise hardware access.
/// </summary>
public sealed class GlobalLock : IDisposable
{
    public const string Smbus = @"Global\Access_SMBUS.HTP.Method";
    public const string SuperIoMsi = @"Global\Access_SUPERIO.HTP.Method";
    public const string IsaBus = @"Global\Access_ISABUS.HTP.Method";

    private readonly List<Mutex> _held = new();

    public GlobalLock(params string[] names)
    {
        try
        {
            foreach (var n in names)
            {
                var m = new Mutex(false, n);
                bool ok;
                try { ok = m.WaitOne(TimeSpan.FromMilliseconds(2000)); }
                catch (AbandonedMutexException) { ok = true; }
                if (!ok)
                {
                    m.Dispose();
                    throw new TimeoutException($"Mutex {n} ist belegt (läuft MSI-Software / HWiNFO / OpenRGB?).");
                }
                _held.Add(m);
            }
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        for (int i = _held.Count - 1; i >= 0; i--)
        {
            try { _held[i].ReleaseMutex(); } catch { }
            _held[i].Dispose();
        }
        _held.Clear();
    }
}
