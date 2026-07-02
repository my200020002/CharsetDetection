namespace CharsetDetection.Pipeline;

/// <summary>
/// Runs the fixed sequence of detection stages in order, short-circuiting
/// when a stage marks <see cref="DetectionContext.IsComplete"/>. Returns the
/// accumulated candidates from <see cref="DetectionContext.Candidates"/>.
/// </summary>
internal static class PipelineOrchestrator
{
    /// <summary>Minimum confidence threshold below which results are filtered.</summary>
    public const double MinimumThreshold = 0.20;

    /// <summary>
    /// Builds the default stage list. Exposed so callers (and tests) can
    /// inspect or reorder it.
    /// </summary>
    public static IReadOnlyList<IPipelineStage> BuildStages() =>
    [
        new BomStage(),
        new AsciiStage(),
        new Utf8Stage(),
        new Utf1632Stage(),
        new EscapeStage(),
        new ValidityStage(),
        new StatisticalStage(),
    ];

    /// <summary>
    /// Runs the full pipeline against <paramref name="context"/>. The stages
    /// mutate the context in place; the returned list is the same instance
    /// as <see cref="DetectionContext.Candidates"/> for caller convenience.
    /// </summary>
    public static IReadOnlyList<DetectionCandidate> Run(DetectionContext context)
    {
        foreach (IPipelineStage stage in BuildStages())
        {
            if (context.IsComplete)
            {
                break;
            }
            stage.Run(context);
        }

        // Ensure at least one candidate is returned. Pick the no-match fallback
        // so callers always have something to work with.
        if (context.Candidates.Count == 0)
        {
            SupportedEncoding? fallback = EncodingRegistry.Find(context.NoMatchEncoding)
                ?? EncodingRegistry.Find("cp1252");
            if (fallback is not null)
            {
                context.Candidates.Add(new DetectionCandidate
                {
                    Encoding = fallback,
                    Confidence = 0.0,
                });
            }
        }

        // Normalise confidences to [0, 1].
        double max = 0;
        foreach (DetectionCandidate c in context.Candidates)
        {
            if (c.Confidence > max)
            {
                max = c.Confidence;
            }
        }

        if (max > 0)
        {
            foreach (DetectionCandidate c in context.Candidates)
            {
                c.Confidence = Math.Min(1.0, c.Confidence / max);
            }
        }

        // Sort descending by confidence so [0] is the top pick.
        context.Candidates.Sort((a, b) => b.Confidence.CompareTo(a.Confidence));
        return context.Candidates;
    }
}
