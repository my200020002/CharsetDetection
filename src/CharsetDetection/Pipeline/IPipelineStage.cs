namespace CharsetDetection.Pipeline;

/// <summary>
/// One stage of the detection pipeline. Stages mutate
/// <see cref="DetectionContext"/> in place: they add candidates, raise/lower
/// confidences, mark <see cref="DetectionContext.IsComplete"/> when the
/// pipeline should short-circuit, or compute supporting statistics.
/// </summary>
internal interface IPipelineStage
{
    /// <summary>Stable name used in logging and diagnostics.</summary>
    string Name { get; }

    /// <summary>Runs this stage against <paramref name="context"/>.</summary>
    void Run(DetectionContext context);
}
