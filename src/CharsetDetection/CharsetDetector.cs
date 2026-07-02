using System.Collections.Generic;
using System.Text;
using CharsetDetection.Pipeline;

namespace CharsetDetection;

/// <summary>
/// Universal character-encoding detector. Mirrors the public API of Python
/// chardet 7: <see cref="Detect(byte[], EncodingEra, int, IEnumerable{string}?, IEnumerable{string}?, string, string)"/>
/// returns the best guess and
/// <see cref="DetectAll(byte[], bool, EncodingEra, int, IEnumerable{string}?, IEnumerable{string}?, string, string)"/>
/// returns every viable candidate ranked by confidence. All methods are
/// thread-safe.
/// </summary>
public static class CharsetDetector
{
    /// <summary>Default maximum bytes examined per call. Mirrors chardet's 1 MiB cap.</summary>
    public const int DefaultMaxBytes = 1 << 20;

    /// <summary>
    /// Minimum confidence threshold (<see cref="Pipeline.PipelineOrchestrator.MinimumThreshold"/>).
    /// Candidates below this are filtered out of
    /// <see cref="DetectAll(byte[], bool, EncodingEra, int, IEnumerable{string}?, IEnumerable{string}?, string, string)"/>
    /// unless <c>ignoreThreshold</c> is set.
    /// </summary>
    public const double MinimumThreshold = PipelineOrchestrator.MinimumThreshold;

    /// <summary>
    /// Detects the encoding of the supplied byte buffer and returns the
    /// single best candidate.
    /// </summary>
    /// <param name="byteStr">Bytes to analyse.</param>
    /// <param name="encodingEra">Restrict candidate set to one or more eras.</param>
    /// <param name="maxBytes">Maximum bytes to examine.</param>
    /// <param name="includeEncodings">
    /// If supplied, only these encodings (canonical name or alias) are
    /// considered. Unknown names are silently dropped.
    /// </param>
    /// <param name="excludeEncodings">
    /// Canonical names or aliases to remove from the candidate set.
    /// </param>
    /// <param name="noMatchEncoding">
    /// Fallback encoding name returned when no candidate survives the
    /// pipeline. Defaults to <c>windows-1252</c>.
    /// </param>
    /// <param name="emptyInputEncoding">
    /// Fallback encoding name returned for empty input. Defaults to
    /// <c>utf-8</c>.
    /// </param>
    public static EncodingResult Detect(
        byte[] byteStr,
        EncodingEra encodingEra = EncodingEra.All,
        int maxBytes = DefaultMaxBytes,
        IEnumerable<string>? includeEncodings = null,
        IEnumerable<string>? excludeEncodings = null,
        string noMatchEncoding = "windows-1252",
        string emptyInputEncoding = "utf-8")
    {
        ArgumentNullException.ThrowIfNull(byteStr);

        IReadOnlyList<EncodingResult> results = DetectAll(
            byteStr,
            ignoreThreshold: false,
            encodingEra: encodingEra,
            maxBytes: maxBytes,
            includeEncodings: includeEncodings,
            excludeEncodings: excludeEncodings,
            noMatchEncoding: noMatchEncoding,
            emptyInputEncoding: emptyInputEncoding);

        return results[0];
    }

    /// <summary>
    /// Detects every plausible encoding of <paramref name="byteStr"/> ranked
    /// by descending confidence. Results with confidence &lt;= <see cref="MinimumThreshold"/>
    /// are dropped unless <paramref name="ignoreThreshold"/> is set.
    /// </summary>
    public static IReadOnlyList<EncodingResult> DetectAll(
        byte[] byteStr,
        bool ignoreThreshold = false,
        EncodingEra encodingEra = EncodingEra.All,
        int maxBytes = DefaultMaxBytes,
        IEnumerable<string>? includeEncodings = null,
        IEnumerable<string>? excludeEncodings = null,
        string noMatchEncoding = "windows-1252",
        string emptyInputEncoding = "utf-8")
    {
        ArgumentNullException.ThrowIfNull(byteStr);
        if (maxBytes <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxBytes), "maxBytes must be positive.");
        }

        if (byteStr.Length == 0)
        {
            return [new EncodingResult(emptyInputEncoding, 1.0, null)];
        }

        // Normalise include/exclude filters to canonical names.
        HashSet<string> include = NormalizeFilter(includeEncodings, nameof(includeEncodings));
        HashSet<string> exclude = NormalizeFilter(excludeEncodings, nameof(excludeEncodings));

        // Validate the fallback names so callers get a clear error early.
        SupportedEncoding? fallback = ResolveRequiredEncoding(noMatchEncoding, nameof(noMatchEncoding));
        SupportedEncoding? empty = ResolveRequiredEncoding(emptyInputEncoding, nameof(emptyInputEncoding));

        // Build the per-call context and run the pipeline.
        int sample = Math.Min(byteStr.Length, maxBytes);
        var context = new DetectionContext
        {
            Data = new ReadOnlyMemory<byte>(byteStr, 0, sample),
            Era = encodingEra,
            IncludeEncodings = include,
            ExcludeEncodings = exclude,
            NoMatchEncoding = fallback.CanonicalName,
            EmptyInputEncoding = empty.CanonicalName,
        };

        IReadOnlyList<DetectionCandidate> candidates = PipelineOrchestrator.Run(context);

        // Materialise results.
        var results = new List<EncodingResult>(candidates.Count);
        foreach (DetectionCandidate c in candidates)
        {
            string? language = c.Language ?? context.DetectedLanguage;
            results.Add(new EncodingResult(c.Encoding.CanonicalName, c.Confidence, language));
        }

        if (!ignoreThreshold)
        {
            List<EncodingResult> filtered = results.FindAll(r => r.Confidence > MinimumThreshold);
            if (filtered.Count > 0)
            {
                results = filtered;
            }
        }

        return results;
    }

    private static HashSet<string> NormalizeFilter(IEnumerable<string>? names, string paramName)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (names is null)
        {
            return set;
        }

        foreach (string name in names)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ArgumentException($"{paramName} contains a null or empty entry.", paramName);
            }

            SupportedEncoding? enc = EncodingRegistry.Find(name);
            if (enc is null)
            {
                // Skip unknown names silently, matching Python chardet which
                // also tolerates typos in include_encodings.
                continue;
            }
            set.Add(enc.CanonicalName);
        }
        return set;
    }

    private static SupportedEncoding ResolveRequiredEncoding(string name, string paramName)
    {
        SupportedEncoding? enc = EncodingRegistry.Find(name);
        if (enc is null)
        {
            throw new ArgumentException($"'{name}' is not a supported encoding.", paramName);
        }
        return enc;
    }
}
