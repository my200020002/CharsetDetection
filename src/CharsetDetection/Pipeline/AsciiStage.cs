namespace CharsetDetection.Pipeline;

/// <summary>
/// Fast path: if every byte is &lt; 0x80 the input is pure ASCII. This is the
/// common case for English source code, configuration files, JSON, CSV and
/// shell scripts.
/// </summary>
internal sealed class AsciiStage : IPipelineStage
{
    public string Name => "ascii";

    public void Run(DetectionContext context)
    {
        ReadOnlySpan<byte> data = context.Data.Span;
        if (data.IsEmpty)
        {
            return;
        }

        foreach (byte b in data)
        {
            if (b >= 0x80)
            {
                return;
            }
        }

        // Pure ASCII - any of the legacy single-byte encodings could in
        // principle be the right answer. We add UTF-8 as the top pick (it's
        // the most useful label for ASCII bytes since it's a strict superset
        // and matches Python chardet 7's behaviour), and surface ASCII as a
        // close runner-up so callers using detect_all see it too.
        SupportedEncoding? utf8 = EncodingRegistry.Find("utf-8");
        if (utf8 is not null && IsAllowed(context, utf8))
        {
            context.Candidates.Add(new DetectionCandidate
            {
                Encoding = utf8,
                Confidence = 1.0,
                Flags = CandidateFlags.Valid,
            });
        }

        SupportedEncoding? ascii = EncodingRegistry.Find("ascii");
        if (ascii is not null && IsAllowed(context, ascii))
        {
            context.Candidates.Add(new DetectionCandidate
            {
                Encoding = ascii,
                Confidence = 0.95,
                Flags = CandidateFlags.Valid,
            });
        }

        context.DecodedText = System.Text.Encoding.ASCII.GetString(data);
    }

    private static bool IsAllowed(DetectionContext context, SupportedEncoding encoding)
    {
        if (context.IncludeEncodings.Count > 0 &&
            !context.IncludeEncodings.Contains(encoding.CanonicalName))
        {
            return false;
        }

        if (context.ExcludeEncodings.Contains(encoding.CanonicalName))
        {
            return false;
        }

        if ((context.Era & encoding.Era) == 0)
        {
            return false;
        }

        return true;
    }
}
