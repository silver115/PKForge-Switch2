using System.Runtime.InteropServices;
using System.Text;

namespace PKForge.Switch2.Platform;

/// <summary>The console's TLS connection to port 443 of a host (switch2/pkfhost/pkf_tls.c); one at a time.</summary>
public sealed unsafe class NativeTlsStream : Stream
{
    private const string Lib = "pkfhost";
    private const int TimeoutMs = 15000;

    [DllImport(Lib)] private static extern long pkf_tls_open(byte* host, byte* rootsPem, long rootsLength, int timeoutMs);
    [DllImport(Lib)] private static extern long pkf_tls_write(byte* buffer, long length);
    [DllImport(Lib)] private static extern long pkf_tls_read(byte* buffer, long length);
    [DllImport(Lib)] private static extern void pkf_tls_close();
    [DllImport(Lib)] private static extern void pkf_tls_cancel();

    private bool _closed;

    private NativeTlsStream() { }

    /// <param name="rootsPem">The trusted root certificates as PEM text.</param>
    public static Stream Connect(string host, byte[] rootsPem)
    {
        byte[] terminated = [.. rootsPem, 0];  // mbedTLS reads PEM only with its terminating NUL
        fixed (byte* name = Encoding.ASCII.GetBytes(host + "\0"), roots = terminated)
            Check(pkf_tls_open(name, roots, terminated.Length, TimeoutMs), $"connect to {host}");
        return new NativeTlsStream();
    }

    /// <summary>Ends the open connection's waits and refuses new ones, for when the app exits.</summary>
    public static void Cancel() => pkf_tls_cancel();

    private static long Check(long result, string what) =>
        result >= 0 ? result : throw new IOException($"Could not {what} (-0x{-result:X4})");

    public override int Read(byte[] buffer, int offset, int count)
    {
        ValidateBufferArguments(buffer, offset, count);
        if (count == 0)
            return 0;
        fixed (byte* start = &buffer[offset])
            return (int)Check(pkf_tls_read(start, count), "read");
    }

    public override void Write(byte[] buffer, int offset, int count)
    {
        ValidateBufferArguments(buffer, offset, count);
        fixed (byte* start = buffer)
            for (var end = offset + count; offset < end;)
                offset += (int)Check(pkf_tls_write(start + offset, end - offset), "write");
    }

    protected override void Dispose(bool disposing)
    {
        if (!_closed)
            pkf_tls_close();
        _closed = true;
        base.Dispose(disposing);
    }

    public override void Flush() { }
    public override bool CanRead => true;
    public override bool CanWrite => true;
    public override bool CanSeek => false;
    public override long Length => throw new NotSupportedException();
    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
}
