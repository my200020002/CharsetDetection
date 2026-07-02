using System.Diagnostics.CodeAnalysis;

namespace CharsetDetection.Pipeline;

/// <summary>
/// Mutable per-call state shared by all pipeline stages. The orchestrator
/// creates one of these for each
/// <see cref="CharsetDetector.Detect(byte[], EncodingEra, int, IEnumerable{string}?, IEnumerable{string}?, string, string)"/>
/// call and threads it through every stage.
/// </summary>
internal sealed class DetectionContext
{
    /// <summary>Bytes being analysed (sliced to <c>max_bytes</c> upstream).</summary>
    public required ReadOnlyMemory<byte> Data { get; init; }

    /// <summary>Era filter applied to candidate set.</summary>
    public required EncodingEra Era { get; init; }

    /// <summary>Canonical names of encodings the caller wants to consider.</summary>
    public required IReadOnlySet<string> IncludeEncodings { get; init; }

    /// <summary>Canonical names of encodings the caller wants to skip.</summary>
    public required IReadOnlySet<string> ExcludeEncodings { get; init; }

    /// <summary>Fallback name when no candidate survives the pipeline.</summary>
    public required string NoMatchEncoding { get; init; }

    /// <summary>Fallback name when the input buffer is empty.</summary>
    public required string EmptyInputEncoding { get; init; }

    /// <summary>All candidate encodings produced so far.</summary>
    public List<DetectionCandidate> Candidates { get; } = new();

    /// <summary>Set when a stage has produced a definitive answer (e.g. BOM).</summary>
    public bool IsComplete { get; set; }

    /// <summary>Best-guess language for the decoded text (computed late).</summary>
    public string? DetectedLanguage { get; set; }

    /// <summary>Decoded text from the top candidate, used for language inference.</summary>
    public string? DecodedText { get; set; }
}

/// <summary>
/// A single encoding candidate produced by the pipeline. Confidence is the
/// additive raw score from each stage; the orchestrator normalises it into
/// [0.0, 1.0] before returning results.
/// </summary>
internal sealed class DetectionCandidate
{
    public required SupportedEncoding Encoding { get; init; }
    public double Confidence { get; set; }
    public string? Language { get; set; }
    public CandidateFlags Flags { get; set; }

    public bool IsValid
    {
        get => (Flags & CandidateFlags.Valid) != 0;
        set => Flags = value ? Flags | CandidateFlags.Valid : Flags & ~CandidateFlags.Valid;
    }

    public bool HasBom
    {
        get => (Flags & CandidateFlags.HasBom) != 0;
        set => Flags = value ? Flags | CandidateFlags.HasBom : Flags & ~CandidateFlags.HasBom;
    }

    public bool HasEscape
    {
        get => (Flags & CandidateFlags.HasEscape) != 0;
        set => Flags = value ? Flags | CandidateFlags.HasEscape : Flags & ~CandidateFlags.HasEscape;
    }

    public bool Scored
    {
        get => (Flags & CandidateFlags.Scored) != 0;
        set => Flags = value ? Flags | CandidateFlags.Scored : Flags & ~CandidateFlags.Scored;
    }

    [ExcludeFromCodeCoverage]
    public override string ToString() =>
        $"{Encoding.CanonicalName} conf={Confidence:F3} lang={Language ?? "<none>"} flags={Flags}";
}

[Flags]
internal enum CandidateFlags
{
    None = 0,
    Valid = 1 << 0,
    HasBom = 1 << 1,
    HasEscape = 1 << 2,
    Scored = 1 << 3,
}
