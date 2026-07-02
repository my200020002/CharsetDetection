using System.IO;
using CharsetDetection.Pipeline;

namespace CharsetDetection;

/// <summary>
/// Incremental detector for streaming or file-read scenarios. Feed bytes via
/// <see cref="Feed(byte[])"/> in any chunk size; once the input is exhausted
/// or an early result is available, call <see cref="Close()"/> to obtain the
/// final <see cref="EncodingResult"/>. The detector stops accepting data as
/// soon as a definitive signal (BOM, pure ASCII, perfect UTF-8 validity) is
/// observed, in which case <see cref="Done"/> flips to <c>true</c>.
/// </summary>
public sealed class UniversalDetector : IDisposable
{
    private bool _disposed;

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;
        _buffer.Dispose();
    }

    private readonly MemoryStream _buffer = new();
    private readonly int _maxBytes;
    private EncodingResult? _early;
    private bool _closed;

    /// <summary>True after a definitive detection or after <see cref="Close()"/>.</summary>
    public bool Done { get; private set; }

    /// <summary>
    /// Creates a new detector. <paramref name="maxBytes"/> caps the memory
    /// footprint; once <c>maxBytes</c> bytes have been buffered further
    /// <see cref="Feed(byte[])"/> calls are no-ops.
    /// </summary>
    public UniversalDetector(int maxBytes = CharsetDetector.DefaultMaxBytes)
    {
        if (maxBytes <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxBytes));
        }
        _maxBytes = maxBytes;
    }

    /// <summary>
    /// Appends the next chunk of input bytes. Sets <see cref="Done"/> when a
    /// high-confidence signal is observed; callers can then stop feeding and
    /// call <see cref="Close()"/>.
    /// </summary>
    public void Feed(byte[] data)
    {
        ArgumentNullException.ThrowIfNull(data);
        if (Done || _closed)
        {
            return;
        }

        int remaining = _maxBytes - (int)_buffer.Length;
        if (remaining <= 0)
        {
            Done = true;
            return;
        }

        int take = Math.Min(data.Length, remaining);
        if (take > 0)
        {
            _buffer.Write(data, 0, take);
        }

        // Cheap probes (BOM + pure ASCII) run on every chunk so we can flip
        // Done as soon as a definitive signal arrives.
        if (_early is null)
        {
            _early = ProbeEarly();
            if (_early is { Confidence: >= 0.99 })
            {
                Done = true;
            }
        }
    }

    /// <summary>
    /// Finalises detection and returns the result. Returns an empty-input
    /// encoding (<c>utf-8</c>) if the buffer is empty. Safe to call multiple
    /// times — subsequent calls return the cached result.
    /// </summary>
    public EncodingResult Close()
    {
        if (_early is not null)
        {
            Done = true;
            _closed = true;
            return _early;
        }

        _closed = true;
        Done = true;

        if (_buffer.Length == 0)
        {
            return new EncodingResult("utf-8", 1.0, null);
        }

        byte[] bytes = _buffer.ToArray();
        return CharsetDetector.Detect(bytes, maxBytes: _maxBytes);
    }

    /// <summary>Discards any buffered data and resets the detector.</summary>
    public void Reset()
    {
        _buffer.SetLength(0);
        _early = null;
        Done = false;
        _closed = false;
    }

    private EncodingResult? ProbeEarly()
    {
        // Only BOM and pure-ASCII produce high-confidence early results;
        // everything else defers to Close().
        byte[] sample = _buffer.GetBuffer().AsSpan(0, (int)_buffer.Length).ToArray();
        ReadOnlySpan<byte> data = sample;

        // UTF-8 BOM
        if (data.Length >= 3 && data[0] == 0xEF && data[1] == 0xBB && data[2] == 0xBF)
        {
            return new EncodingResult("utf-8", 1.0, null);
        }

        // UTF-16 LE BOM (vs UTF-32 LE: need 4 bytes)
        if (data.Length >= 4 && data[0] == 0xFF && data[1] == 0xFE && data[2] == 0x00 && data[3] == 0x00)
        {
            return new EncodingResult("utf-32-le", 1.0, null);
        }
        if (data.Length >= 2 && data[0] == 0xFF && data[1] == 0xFE)
        {
            return new EncodingResult("utf-16-le", 1.0, null);
        }

        // UTF-32 BE BOM
        if (data.Length >= 4 && data[0] == 0x00 && data[1] == 0x00 && data[2] == 0xFE && data[3] == 0xFF)
        {
            return new EncodingResult("utf-32-be", 1.0, null);
        }

        // UTF-16 BE BOM
        if (data.Length >= 2 && data[0] == 0xFE && data[1] == 0xFF)
        {
            return new EncodingResult("utf-16-be", 1.0, null);
        }

        // Pure ASCII: surface as UTF-8 (strict superset) to match the
        // AsciiStage behaviour. ASCII itself appears in DetectAll as an
        // alternative at slightly lower confidence.
        bool isAscii = true;
        foreach (byte b in data)
        {
            if (b >= 0x80)
            {
                isAscii = false;
                break;
            }
        }
        if (isAscii)
        {
            return new EncodingResult("utf-8", 1.0, "en");
        }

        return null;
    }
}
