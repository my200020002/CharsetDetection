using System.Text;

namespace CharsetDetection.Pipeline;

/// <summary>
/// For every candidate encoding, attempts a strict decode (throws on invalid
/// bytes) of the input. Survivors are added to the candidate pool at a
/// baseline confidence; failures are dropped. This is the broad-coverage
/// sweep: any single-byte encoding that decodes cleanly is in scope.
/// </summary>
internal sealed class ValidityStage : IPipelineStage
{
    public string Name => "validity";

    /// <summary>
    /// Maximum bytes to test for validity. Larger inputs are sampled at the
    /// head, which is enough to confirm byte hygiene for almost all real
    /// encodings.
    /// </summary>
    private const int SampleLimit = 16 * 1024;

    public void Run(DetectionContext context)
    {
        ReadOnlySpan<byte> data = context.Data.Span;
        if (data.IsEmpty)
        {
            return;
        }

        ReadOnlySpan<byte> sample = data[..Math.Min(data.Length, SampleLimit)];

        foreach (SupportedEncoding enc in EncodingRegistry.All)
        {
            if (!IsAllowed(context, enc.CanonicalName, enc.Era))
            {
                continue;
            }

            if (HasCandidate(context, enc.CanonicalName))
            {
                continue;
            }

            Encoding? strict = enc.StrictEncoding;
            if (strict is null)
            {
                continue;
            }

            if (TryStrictDecode(strict, sample, out string? decoded))
            {
                context.Candidates.Add(new DetectionCandidate
                {
                    Encoding = enc,
                    Confidence = 0.40,           // baseline; stats will adjust
                    Flags = CandidateFlags.Valid,
                });

                // Stash a sample decode for downstream stages (used by
                // StatisticalStage and language inference).
                if (context.DecodedText is null && decoded is not null && enc.LooseEncoding is not null)
                {
                    context.DecodedText = decoded;
                }
            }
        }
    }

    private static bool TryStrictDecode(Encoding strict, ReadOnlySpan<byte> sample, out string? decoded)
    {
        try
        {
            decoded = strict.GetString(sample);
            return true;
        }
        catch (DecoderFallbackException)
        {
            decoded = null;
            return false;
        }
    }

    private static bool HasCandidate(DetectionContext context, string canonicalName)
    {
        foreach (DetectionCandidate c in context.Candidates)
        {
            if (c.Encoding.CanonicalName == canonicalName)
            {
                return true;
            }
        }
        return false;
    }

    private static bool IsAllowed(DetectionContext context, string canonicalName, EncodingEra era)
    {
        if (context.IncludeEncodings.Count > 0 &&
            !context.IncludeEncodings.Contains(canonicalName))
        {
            return false;
        }

        if (context.ExcludeEncodings.Contains(canonicalName))
        {
            return false;
        }

        if ((context.Era & era) == 0)
        {
            return false;
        }

        return true;
    }
}
