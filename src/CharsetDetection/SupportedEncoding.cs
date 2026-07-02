using System.Text;

namespace CharsetDetection;

/// <summary>
/// Metadata for an encoding supported by the detector. Built at module load
/// and looked up by canonical name or alias when callers supply encoding
/// filters.
/// </summary>
internal sealed class SupportedEncoding
{
    /// <summary>Canonical name returned in detection results (e.g. <c>utf-8</c>).</summary>
    public required string CanonicalName { get; init; }

    /// <summary>Windows code page used by <see cref="Encoding.GetEncoding(int)"/>.</summary>
    /// <remarks>0 means the encoding is built into .NET (UTF-8/16/32 or ASCII).</remarks>
    public required int CodePage { get; init; }

    /// <summary>Era bucket used for include/exclude filtering.</summary>
    public required EncodingEra Era { get; init; }

    /// <summary>Coarse script family for statistical scoring and language hinting.</summary>
    public required Script Script { get; init; }

    /// <summary>
    /// Pre-resolved <see cref="Encoding"/> instance. Built lazily on first
    /// access; cached for the lifetime of the process.
    /// </summary>
    public Encoding? DefaultEncoding { get; internal set; }

    /// <summary>
    /// Strict decoder that throws <see cref="DecoderFallbackException"/> on
    /// any invalid byte. Used by the validity stage to check byte hygiene.
    /// </summary>
    public Encoding? StrictEncoding { get; internal set; }

    /// <summary>
    /// Loose decoder that replaces invalid byte sequences with
    /// <c>?</c> while counting them via <see cref="ValidityCounter"/>.
    /// Used by the statistical stage so we still get a usable decoded text.
    /// </summary>
    public Encoding? LooseEncoding { get; internal set; }

    /// <summary>Counter paired with <see cref="LooseEncoding"/>.</summary>
    public ReplacementCountingFallback? ValidityCounter { get; internal set; }

    /// <summary>
    /// All known aliases (lowercase). Includes the canonical name itself and
    /// common variants like <c>"utf8"</c>, <c>"utf-8"</c>, <c>"UTF-8"</c>.
    /// </summary>
    public required IReadOnlyList<string> Aliases { get; init; }

    /// <summary>BCP-47 language tags this encoding is commonly used for.</summary>
    public required IReadOnlyList<string> CommonLanguages { get; init; }
}
