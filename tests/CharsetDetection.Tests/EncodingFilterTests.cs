using System.Text;

namespace CharsetDetection.Tests;

/// <summary>
/// Tests for the include/exclude encoding filter API.
/// </summary>
public sealed class EncodingFilterTests
{
    [Fact]
    public void IncludeEncodings_RestrictsCandidates()
    {
        byte[] bytes = Encoding.UTF8.GetBytes("Hello world café.");
        IReadOnlyList<EncodingResult> results = CharsetDetector.DetectAll(
            bytes,
            includeEncodings: new[] { "utf-8", "ascii" });

        Assert.NotEmpty(results);
        Assert.All(results, r => Assert.True(
            r.Encoding is "utf-8" or "ascii",
            $"Unexpected encoding in include-filtered results: {r.Encoding}"));
    }

    [Fact]
    public void ExcludeEncodings_RemovesCandidates()
    {
        byte[] bytes = Encoding.ASCII.GetBytes("plain ascii text");
        IReadOnlyList<EncodingResult> results = CharsetDetector.DetectAll(
            bytes,
            excludeEncodings: new[] { "ascii", "utf-8" });

        Assert.DoesNotContain(results, r => r.Encoding == "ascii");
        Assert.DoesNotContain(results, r => r.Encoding == "utf-8");
    }

    [Fact]
    public void Unknown_IncludeEncoding_IsSilentlyIgnored()
    {
        byte[] bytes = Encoding.UTF8.GetBytes("Hello world");
        // Should not throw; unknown names are dropped.
        IReadOnlyList<EncodingResult> results = CharsetDetector.DetectAll(
            bytes,
            includeEncodings: new[] { "totally-not-a-real-encoding", "utf-8" });

        Assert.NotEmpty(results);
        Assert.Contains(results, r => r.Encoding == "utf-8");
    }

    [Fact]
    public void EraFilter_RestrictsCandidates()
    {
        byte[] bytes = Encoding.ASCII.GetBytes("Hello world");
        IReadOnlyList<EncodingResult> results = CharsetDetector.DetectAll(
            bytes,
            encodingEra: EncodingEra.ModernWeb);

        Assert.NotEmpty(results);
        // Latin-only eras should not appear in ModernWeb-only results.
        Assert.DoesNotContain(results, r => r.Encoding.StartsWith("iso-8859", StringComparison.Ordinal));
    }

    [Fact]
    public void EraFilter_AllowsAllByDefault()
    {
        byte[] bytes = Encoding.ASCII.GetBytes("Hello world");
        IReadOnlyList<EncodingResult> results = CharsetDetector.DetectAll(bytes);

        Assert.NotEmpty(results);
        // At minimum, the ASCII/UTF-8 candidates should be present.
        Assert.Contains(results, r => r.Encoding is "ascii" or "utf-8");
    }

    [Fact]
    public void NoMatchEncoding_IsUsedWhenNothingMatches()
    {
        // Unpaired surrogate in both endiannesses:
        //   UTF-16-LE sees (0x00, 0xD8) -> U+D800 (unpaired high surrogate)
        //   UTF-16-BE sees (0x00, 0xD8) -> U+00D8 valid; then
        //                          (0xDC, 0x00) -> U+DC00 (unpaired low)
        //   UTF-8 rejects because 0xD8 expects a continuation byte but 0xDC
        //                          is not a valid continuation.
        byte[] bytes = { 0x00, 0xD8, 0xDC, 0x00 };
        EncodingResult result = CharsetDetector.Detect(
            bytes,
            includeEncodings: new[] { "utf-8", "utf-16-le", "utf-16-be" },
            noMatchEncoding: "ascii");

        Assert.Equal("ascii", result.Encoding);
    }
}
