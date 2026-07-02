namespace CharsetDetection.Pipeline;

/// <summary>
/// Detects byte order marks at the start of the input. A BOM is treated as a
/// definitive signal: when one is matched the pipeline short-circuits with a
/// confidence of 1.0.
/// </summary>
internal sealed class BomStage : IPipelineStage
{
    public string Name => "bom";

    public void Run(DetectionContext context)
    {
        ReadOnlySpan<byte> data = context.Data.Span;
        if (data.Length < 2)
        {
            return;
        }

        SupportedEncoding? encoding = null;
        double confidence = 1.0;
        int bomLength = 0;

        if (data.Length >= 3 && data[0] == 0xEF && data[1] == 0xBB && data[2] == 0xBF)
        {
            encoding = EncodingRegistry.Find("utf-8");
            bomLength = 3;
        }
        else if (data.Length >= 4 && data[0] == 0xFF && data[1] == 0xFE &&
                 data[2] == 0x00 && data[3] == 0x00)
        {
            encoding = EncodingRegistry.Find("utf-32-le");
            bomLength = 4;
        }
        else if (data.Length >= 4 && data[0] == 0x00 && data[1] == 0x00 &&
                 data[2] == 0xFE && data[3] == 0xFF)
        {
            encoding = EncodingRegistry.Find("utf-32-be");
            bomLength = 4;
        }
        else if (data[0] == 0xFF && data[1] == 0xFE)
        {
            encoding = EncodingRegistry.Find("utf-16-le");
            bomLength = 2;
        }
        else if (data[0] == 0xFE && data[1] == 0xFF)
        {
            encoding = EncodingRegistry.Find("utf-16-be");
            bomLength = 2;
        }
        else if (data.Length >= 4 && data[0] == 0x84 && data[1] == 0x31 &&
                 data[2] == 0x95 && data[3] == 0x33)
        {
            // GB18030 — alias to gb2312 in our registry.
            encoding = EncodingRegistry.Find("gb2312");
            bomLength = 4;
        }

        if (encoding is null)
        {
            return;
        }

        if (!IsAllowed(context, encoding))
        {
            return;
        }

        var candidate = new DetectionCandidate
        {
            Encoding = encoding,
            Confidence = confidence,
            Flags = CandidateFlags.Valid | CandidateFlags.HasBom,
        };

        // Decode the post-BOM bytes for language inference.
        if (encoding.LooseEncoding is not null && data.Length > bomLength)
        {
            try
            {
                context.DecodedText = encoding.LooseEncoding.GetString(data[bomLength..]);
            }
            catch (Exception)
            {
                // Ignore - language inference will fall back to null.
            }
        }

        context.Candidates.Add(candidate);
        context.IsComplete = true;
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
