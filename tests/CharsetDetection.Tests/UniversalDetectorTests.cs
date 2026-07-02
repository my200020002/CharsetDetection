using System.Text;

namespace CharsetDetection.Tests;

/// <summary>
/// Tests for the streaming <see cref="UniversalDetector"/> API.
/// </summary>
public sealed class UniversalDetectorTests
{
    [Fact]
    public void Empty_Stream_ReturnsDefault()
    {
        using var detector = new UniversalDetector();
        EncodingResult result = detector.Close();
        Assert.Equal("utf-8", result.Encoding);
        Assert.Equal(1.0, result.Confidence);
    }

    [Fact]
    public void Single_Feed_ReturnsResult()
    {
        byte[] bytes = Encoding.UTF8.GetBytes("Hello, world! café résumé.");
        using var detector = new UniversalDetector();
        detector.Feed(bytes);
        EncodingResult result = detector.Close();
        Assert.Equal("utf-8", result.Encoding);
        Assert.True(result.Confidence > 0.50);
    }

    [Fact]
    public void Multiple_Feeds_ReturnsResult()
    {
        const string text = "The quick brown fox jumps over the lazy dog. " +
                            "Pack my box with five dozen liquor jugs.";
        byte[] bytes = Encoding.UTF8.GetBytes(text);

        using var detector = new UniversalDetector();
        // Feed in small chunks.
        for (int i = 0; i < bytes.Length; i += 7)
        {
            detector.Feed(bytes.AsSpan(i, Math.Min(7, bytes.Length - i)).ToArray());
        }
        EncodingResult result = detector.Close();
        Assert.Equal("utf-8", result.Encoding);
    }

    [Fact]
    public void Utf8_Bom_FlipsDone()
    {
        byte[] bytes = new byte[] { 0xEF, 0xBB, 0xBF }
            .Concat(Encoding.UTF8.GetBytes("hello"))
            .ToArray();

        using var detector = new UniversalDetector();
        detector.Feed(bytes);

        Assert.True(detector.Done, "Detector should flip Done on BOM match.");
        EncodingResult result = detector.Close();
        Assert.Equal("utf-8", result.Encoding);
        Assert.Equal(1.0, result.Confidence);
    }

    [Fact]
    public void Feed_After_Done_IsNoOp()
    {
        byte[] bytes = new byte[] { 0xEF, 0xBB, 0xBF }
            .Concat(Encoding.UTF8.GetBytes("hi"))
            .ToArray();

        using var detector = new UniversalDetector();
        detector.Feed(bytes);
        Assert.True(detector.Done);

        detector.Feed(new byte[] { 0x00, 0x01, 0x02 });
        // Should still close cleanly without throwing.
        EncodingResult result = detector.Close();
        Assert.Equal("utf-8", result.Encoding);
    }

    [Fact]
    public void Reset_ClearsState()
    {
        using var detector = new UniversalDetector();
        detector.Feed(new byte[] { 0xEF, 0xBB, 0xBF });
        Assert.True(detector.Done);

        detector.Reset();
        Assert.False(detector.Done);
        EncodingResult result = detector.Close();
        Assert.Equal("utf-8", result.Encoding); // empty buffer fallback
    }

    [Fact]
    public void MaxBytes_CapsBuffer()
    {
        using var detector = new UniversalDetector(maxBytes: 16);
        detector.Feed(new byte[100]);
        Assert.True(detector.Done);
        EncodingResult result = detector.Close();
        Assert.NotNull(result);
    }
}
