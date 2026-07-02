namespace CharsetDetection.Pipeline;

/// <summary>
/// Validates the input as a UTF-8 byte sequence and, on success, seeds a
/// UTF-8 candidate. The score scales with the share of multi-byte sequences
/// actually observed (pure-ASCII content gets the same score as the
/// <see cref="AsciiStage"/> so that UTF-8 doesn't outscore plain ASCII).
/// </summary>
internal sealed class Utf8Stage : IPipelineStage
{
    public string Name => "utf8";

    public void Run(DetectionContext context)
    {
        ReadOnlySpan<byte> data = context.Data.Span;
        if (data.IsEmpty)
        {
            return;
        }

        SupportedEncoding? utf8 = EncodingRegistry.Find("utf-8");
        if (utf8 is null || !IsAllowed(context, utf8))
        {
            return;
        }

        // Skip if a higher-priority stage already declared the encoding.
        if (HasExistingCandidate(context, "utf-8"))
        {
            return;
        }

        int multibyteCount = 0;
        int i = 0;
        while (i < data.Length)
        {
            byte b = data[i];
            int expected;
            int code;

            if (b < 0x80)
            {
                i++;
                continue;
            }

            if ((b & 0xE0) == 0xC0)
            {
                expected = 2;
                code = b & 0x1F;
            }
            else if ((b & 0xF0) == 0xE0)
            {
                expected = 3;
                code = b & 0x0F;
            }
            else if ((b & 0xF8) == 0xF0)
            {
                expected = 4;
                code = b & 0x07;
            }
            else
            {
                return; // invalid lead byte
            }

            if (i + expected > data.Length)
            {
                return; // truncated sequence
            }

            for (int j = 1; j < expected; j++)
            {
                if ((data[i + j] & 0xC0) != 0x80)
                {
                    return;
                }
                code = (code << 6) | (data[i + j] & 0x3F);
            }

            // Reject overlong encodings.
            if (expected == 2 && code < 0x80)
            {
                return;
            }
            if (expected == 3 && code < 0x800)
            {
                return;
            }
            if (expected == 4 && code < 0x10000)
            {
                return;
            }

            // Reject surrogate halves and out-of-range scalars.
            if (code is >= 0xD800 and <= 0xDFFF || code > 0x10FFFF)
            {
                return;
            }

            multibyteCount++;
            i += expected;
        }

        // Pure ASCII content was already handled; don't double-add.
        if (multibyteCount == 0)
        {
            return;
        }

        // Score: base 0.85, scaled up to 1.0 based on multibyte density.
        double density = (double)multibyteCount / data.Length;
        double score = Math.Min(1.0, 0.85 + 0.15 * Math.Min(1.0, density * 4));

        var candidate = new DetectionCandidate
        {
            Encoding = utf8,
            Confidence = score,
            Flags = CandidateFlags.Valid,
        };
        context.Candidates.Add(candidate);

        // Stash decoded text for language inference.
        if (utf8.LooseEncoding is not null)
        {
            try
            {
                context.DecodedText = utf8.LooseEncoding.GetString(data);
            }
            catch (Exception)
            {
                // best effort
            }
        }
    }

    private static bool HasExistingCandidate(DetectionContext context, string canonicalName)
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
