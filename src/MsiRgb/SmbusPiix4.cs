using System.Text;

namespace MsiRgb;

/// <summary>
/// AMD FCH SMBus via PawnIO module SmbusPIIX4. Addresses are 7-bit (the module shifts them).
/// Never touches the port mux: port is only read with ioctl_piix4_port_sel(-1).
/// </summary>
public sealed class SmbusPiix4 : IDisposable
{
    private const ulong ReadFlag = 1, WriteFlag = 0;
    private const ulong ProtoQuick = 0, ProtoByte = 1, ProtoByteData = 2;

    private readonly PawnIO _io;

    public ushort Base { get; }
    public string Identity { get; }
    public uint PciIds { get; }

    public SmbusPiix4(string? moduleDir)
    {
        _io = new PawnIO(PawnIO.FindModule("SmbusPIIX4", moduleDir));
        var id = _io.Execute("ioctl_identity", Array.Empty<ulong>(), 3);
        Identity = Encoding.ASCII.GetString(BitConverter.GetBytes(id[0])).TrimEnd('\0');
        Base = (ushort)id[1];
        PciIds = (uint)id[2];
    }

    /// <summary>Current FCH SMBus port without changing it (-1 = no change).</summary>
    public int CurrentPort() => (int)(long)_io.Execute("ioctl_piix4_port_sel", new[] { unchecked((ulong)-1L) }, 1)[0];

    /// <summary>Read Byte Data. Returns null on NAK / error.</summary>
    public byte? ReadByteData(byte addr7, byte reg)
    {
        AddressGuard.CheckRead(addr7);
        int hr = _io.TryExecute("ioctl_smbus_xfer", new ulong[] { addr7, ReadFlag, reg, ProtoByteData }, 1, out var o);
        return hr < 0 ? null : (byte)o[0];
    }

    /// <summary>
    /// ACK/NACK detection without writing. SmbusPIIX4.p evaluates SMBHSTSTS (0xB00) itself and maps
    /// bit 2 (DEV_ERR) to STATUS_NO_SUCH_DEVICE, bits 3/4 to STATUS_IO_DEVICE_ERROR, timeout to STATUS_IO_TIMEOUT.
    /// The raw status register is not exposed by the module, so it is reconstructed from the NTSTATUS.
    /// Only read-direction transactions are used (Receive Byte, Quick Read); never Quick Write.
    /// </summary>
    public AckResult Detect(byte addr7, bool quickRead)
    {
        AddressGuard.CheckRead(addr7);
        int hr = quickRead
            ? _io.TryExecute("ioctl_smbus_xfer", new ulong[] { addr7, ReadFlag, 0, ProtoQuick }, 0, out _)
            : _io.TryExecute("ioctl_smbus_xfer", new ulong[] { addr7, ReadFlag, 0, ProtoByte }, 1, out _);
        return AckResult.FromHResult(hr);
    }

    /// <summary>Write Byte Data. Only reachable through WriteGate (see MysticV2).</summary>
    internal void WriteByteData(byte addr7, byte reg, byte val)
    {
        AddressGuard.CheckWrite(addr7);
        _io.Execute("ioctl_smbus_xfer", new ulong[] { addr7, WriteFlag, reg, ProtoByteData, val }, 0);
    }

    public void Dispose() => _io.Dispose();
}

public enum AckKind { Ack, Nack, BusError, Timeout, Busy, Other }

/// <summary>Maps the pawnio_execute HRESULT back to the SMBus host status meaning.</summary>
public readonly record struct AckResult(AckKind Kind, int HResult)
{
    [System.Runtime.InteropServices.DllImport("ntdll.dll")]
    private static extern uint RtlNtStatusToDosError(uint status);

    // NTSTATUS values from PawnIO.Modules include/ntstatus.inc, as returned by piix4_transaction / busy_check
    private const uint StatusNoSuchDevice = 0xC000000E;   // SMBHSTSTS bit 2 (DEV_ERR)
    private const uint StatusIoDeviceError = 0xC0000185;  // bit 3 (BUS_ERR) / bit 4 (FAILED)
    private const uint StatusIoTimeout = 0xC00000B5;      // no INTR within 64 ms
    private const uint StatusDeviceBusy = 0x80000011;     // status not clearable before start

    // pawnio_execute returns HRESULT_FROM_WIN32(RtlNtStatusToDosError(status)); compute the same at runtime
    private static int Hr(uint nt)
    {
        uint w = RtlNtStatusToDosError(nt);
        return w == 0 ? 0 : unchecked((int)(0x80070000 | (w & 0xFFFF)));
    }

    public static AckResult FromHResult(int hr)
    {
        if (hr >= 0) return new(AckKind.Ack, hr);
        if (hr == Hr(StatusNoSuchDevice)) return new(AckKind.Nack, hr);
        if (hr == Hr(StatusIoDeviceError)) return new(AckKind.BusError, hr);
        if (hr == Hr(StatusIoTimeout)) return new(AckKind.Timeout, hr);
        if (hr == Hr(StatusDeviceBusy)) return new(AckKind.Busy, hr);
        return new(AckKind.Other, hr);
    }

    public override string ToString() => Kind switch
    {
        AckKind.Ack => "ACK",
        AckKind.Nack => "NACK",
        AckKind.BusError => $"FEHLER (Bus-Fehler/FAILED, HRESULT 0x{HResult:X8})",
        AckKind.Timeout => $"FEHLER (Timeout, HRESULT 0x{HResult:X8})",
        AckKind.Busy => $"FEHLER (Host busy, HRESULT 0x{HResult:X8})",
        _ => $"FEHLER (HRESULT 0x{HResult:X8})",
    };
}

/// <summary>Hard-coded address policy, independent of any CLI input.</summary>
public static class AddressGuard
{
    /// <summary>MSI MBAPI uses 8-bit 0x52 (PROTOCOL.md 7.2) = 7-bit 0x29.</summary>
    public const byte MysticAddr7 = 0x29;

    public static bool IsSpdRange(byte a7) => a7 is >= 0x50 and <= 0x57 || a7 is >= 0x30 and <= 0x37;

    public static void CheckRead(byte a7)
    {
        if (a7 > 0x7F) throw new ArgumentOutOfRangeException(nameof(a7));
    }

    public static void CheckWrite(byte a7)
    {
        if (IsSpdRange(a7))
            throw new InvalidOperationException($"Write auf 0x{a7:X2} verweigert: SPD/SPA-Bereich.");
        if (a7 != MysticAddr7)
            throw new InvalidOperationException($"Write nur auf 0x{MysticAddr7:X2} erlaubt, nicht 0x{a7:X2}.");
    }
}
