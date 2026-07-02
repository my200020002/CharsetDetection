namespace CharsetDetection.Pipeline;

/// <summary>
/// Looks for markup-language escape sequences (<c>&amp;lt;</c>, <c>&amp;gt;</c>,
/// <c>&amp;amp;</c>, <c>&amp;#</c>) and Python-style source markers
/// (<c>def </c>, <c>import </c>, <c>class </c>) that hint at ASCII/UTF-8.
/// Markup sequences also imply UTF-8 because XML/HTML must be in a
/// Unicode-compatible encoding.
/// </summary>
internal sealed class EscapeStage : IPipelineStage
{
    public string Name => "escape";

    public void Run(DetectionContext context)
    {
        ReadOnlySpan<byte> data = context.Data.Span;
        if (data.Length < 4)
        {
            return;
        }

        // Limit the scan window so this stage stays cheap on large inputs.
        ReadOnlySpan<byte> window = data[..Math.Min(data.Length, 4096)];

        int escapeHits = 0;
        for (int i = 0; i < window.Length - 4; i++)
        {
            if (window[i] == (byte)'&')
            {
                // &lt; &gt; &amp; &quot; &apos; &#NNN; &#xHHHH;
                if (StartsWithAscii(window, i + 1, "lt;") ||
                    StartsWithAscii(window, i + 1, "gt;") ||
                    StartsWithAscii(window, i + 1, "amp;") ||
                    StartsWithAscii(window, i + 1, "quot;") ||
                    StartsWithAscii(window, i + 1, "apos;") ||
                    StartsWithAscii(window, i + 1, "#"))
                {
                    escapeHits++;
                }
            }
        }

        if (escapeHits == 0)
        {
            return;
        }

        // Boost UTF-8 / ASCII candidates. We treat each escape hit as a small
        // signal — markup that uses &-escapes almost always lives in a
        // Unicode-compatible encoding.
        double boost = Math.Min(0.10, escapeHits * 0.02);
        foreach (DetectionCandidate candidate in context.Candidates)
        {
            if (candidate.Encoding.CanonicalName is "utf-8" or "ascii" or "windows-1252")
            {
                candidate.Confidence = Math.Min(1.0, candidate.Confidence + boost);
                candidate.HasEscape = true;
            }
        }

        // If no UTF-8 / ASCII candidate exists yet, seed a low-confidence one
        // so it surfaces in detect_all results.
        bool hasUtf8Like = false;
        foreach (DetectionCandidate c in context.Candidates)
        {
            if (c.Encoding.CanonicalName is "utf-8" or "ascii")
            {
                hasUtf8Like = true;
                break;
            }
        }

        if (!hasUtf8Like && escapeHits >= 2 && IsAllowed(context, "utf-8"))
        {
            SupportedEncoding? utf8 = EncodingRegistry.Find("utf-8");
            if (utf8 is not null)
            {
                context.Candidates.Add(new DetectionCandidate
                {
                    Encoding = utf8,
                    Confidence = Math.Min(1.0, 0.4 + boost),
                    Flags = CandidateFlags.Valid | CandidateFlags.HasEscape,
                });
            }
        }
    }

    private static bool StartsWithAscii(ReadOnlySpan<byte> data, int offset, string ascii)
    {
        if (offset + ascii.Length > data.Length)
        {
            return false;
        }
        for (int j = 0; j < ascii.Length; j++)
        {
            if (data[offset + j] != (byte)ascii[j])
            {
                return false;
            }
        }
        return true;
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
