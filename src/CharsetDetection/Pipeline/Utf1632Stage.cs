namespace CharsetDetection.Pipeline;

/// <summary>
/// Probes for UTF-16 or UTF-32 without a BOM. The probe is intentionally
/// conservative: it only emits a candidate when the byte pattern is
/// overwhelming evidence (e.g., a UTF-16 stream padded with a high fraction
/// of ASCII-Latin pairs). Without a BOM, UTF-16 is hard to distinguish from
/// coincidence; false positives here were the main regression in v0.1, so
/// the heuristics here are strict.
/// </summary>
internal sealed class Utf1632Stage : IPipelineStage
{
    public string Name => "utf1632";

    public void Run(DetectionContext context)
    {
        ReadOnlySpan<byte> data = context.Data.Span;
        if (data.Length < 16)
        {
            return;
        }

        // Skip if a higher-priority stage already declared a UTF-16 BOM.
        foreach (DetectionCandidate c in context.Candidates)
        {
            if (c.HasBom && c.Encoding.CanonicalName.StartsWith("utf-16", StringComparison.Ordinal))
            {
                return;
            }
        }

        int pairs = data.Length / 2;

        // Score LE and BE by the fraction of pairs where the high byte is 0x00
        // and the low byte is printable ASCII (0x20-0x7E). This catches the
        // common case of "ASCII stored as UTF-16".
        int leAsciiPairs = 0;
        int beAsciiPairs = 0;
        for (int i = 0; i < pairs; i++)
        {
            byte b0 = data[i * 2];
            byte b1 = data[i * 2 + 1];
            if (b1 == 0x00 && b0 is >= 0x20 and <= 0x7E) leAsciiPairs++;
            if (b0 == 0x00 && b1 is >= 0x20 and <= 0x7E) beAsciiPairs++;
        }

        double leShare = (double)leAsciiPairs / pairs;
        double beShare = (double)beAsciiPairs / pairs;

        // 80%+ of pairs look like ASCII stored as UTF-16 -> strong signal.
        const double strictThreshold = 0.80;
        if (leShare >= strictThreshold && IsAllowed(context, "utf-16-le"))
        {
            SupportedEncoding? enc = EncodingRegistry.Find("utf-16-le");
            if (enc is not null)
            {
                context.Candidates.Add(new DetectionCandidate
                {
                    Encoding = enc,
                    Confidence = Math.Min(1.0, 0.6 + 0.4 * leShare),
                    Flags = CandidateFlags.Valid,
                });
            }
        }

        if (beShare >= strictThreshold && beShare > leShare && IsAllowed(context, "utf-16-be"))
        {
            SupportedEncoding? enc = EncodingRegistry.Find("utf-16-be");
            if (enc is not null)
            {
                context.Candidates.Add(new DetectionCandidate
                {
                    Encoding = enc,
                    Confidence = Math.Min(1.0, 0.6 + 0.4 * beShare),
                    Flags = CandidateFlags.Valid,
                });
            }
        }

        // UTF-32 without BOM is vanishingly rare in practice. We only flag it
        // when at least 75% of 4-byte words have exactly one non-zero byte
        // that looks like an ASCII codepoint.
        int leAsciiWords = 0, beAsciiWords = 0;
        int words = data.Length / 4;
        for (int i = 0; i < words; i++)
        {
            byte b0 = data[i * 4];
            byte b1 = data[i * 4 + 1];
            byte b2 = data[i * 4 + 2];
            byte b3 = data[i * 4 + 3];
            if (b1 == 0x00 && b2 == 0x00 && b3 == 0x00 && b0 is >= 0x20 and <= 0x7E) leAsciiWords++;
            if (b2 == 0x00 && b1 == 0x00 && b0 == 0x00 && b3 is >= 0x20 and <= 0x7E) beAsciiWords++;
        }
        double leWordShare = words == 0 ? 0 : (double)leAsciiWords / words;
        double beWordShare = words == 0 ? 0 : (double)beAsciiWords / words;
        if (leWordShare >= 0.75 && IsAllowed(context, "utf-32-le"))
        {
            SupportedEncoding? enc = EncodingRegistry.Find("utf-32-le");
            if (enc is not null)
            {
                context.Candidates.Add(new DetectionCandidate
                {
                    Encoding = enc,
                    Confidence = Math.Min(1.0, 0.6 + 0.4 * leWordShare),
                    Flags = CandidateFlags.Valid,
                });
            }
        }
        if (beWordShare >= 0.75 && beWordShare > leWordShare && IsAllowed(context, "utf-32-be"))
        {
            SupportedEncoding? enc = EncodingRegistry.Find("utf-32-be");
            if (enc is not null)
            {
                context.Candidates.Add(new DetectionCandidate
                {
                    Encoding = enc,
                    Confidence = Math.Min(1.0, 0.6 + 0.4 * beWordShare),
                    Flags = CandidateFlags.Valid,
                });
            }
        }
    }

    private static bool IsAllowed(DetectionContext context, string canonicalName)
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
        return true;
    }
}
