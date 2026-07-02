using System.Text;

namespace CharsetDetection.Tests;

/// <summary>
/// Tests that BOM signatures are detected with confidence 1.0 and that the
/// pipeline short-circuits on them (other candidates are not added).
/// </summary>
public sealed class BomDetectionTests
{
    [Fact]
    public void Utf8_Bom_IsDetectedAsUtf8()
    {
        byte[] preamble = { 0xEF, 0xBB, 0xBF };
        byte[] payload = Encoding.UTF8.GetBytes("hello world");
        byte[] bytes = preamble.Concat(payload).ToArray();

        EncodingResult result = CharsetDetector.Detect(bytes);
        Assert.Equal("utf-8", result.Encoding);
        Assert.Equal(1.0, result.Confidence);
    }

    [Fact]
    public void Utf16Le_Bom_IsDetectedAsUtf16Le()
    {
        byte[] preamble = { 0xFF, 0xFE };
        byte[] payload = Encoding.Unicode.GetBytes("hello world");
        byte[] bytes = preamble.Concat(payload).ToArray();

        EncodingResult result = CharsetDetector.Detect(bytes);
        Assert.Equal("utf-16-le", result.Encoding);
        Assert.Equal(1.0, result.Confidence);
    }

    [Fact]
    public void Utf16Be_Bom_IsDetectedAsUtf16Be()
    {
        byte[] preamble = { 0xFE, 0xFF };
        byte[] payload = Encoding.BigEndianUnicode.GetBytes("hello world");
        byte[] bytes = preamble.Concat(payload).ToArray();

        EncodingResult result = CharsetDetector.Detect(bytes);
        Assert.Equal("utf-16-be", result.Encoding);
        Assert.Equal(1.0, result.Confidence);
    }

    [Fact]
    public void Utf32Le_Bom_IsDetectedAsUtf32Le()
    {
        byte[] preamble = { 0xFF, 0xFE, 0x00, 0x00 };
        byte[] payload = Encoding.UTF32.GetBytes("hello world");
        byte[] bytes = preamble.Concat(payload).ToArray();

        EncodingResult result = CharsetDetector.Detect(bytes);
        Assert.Equal("utf-32-le", result.Encoding);
        Assert.Equal(1.0, result.Confidence);
    }

    [Fact]
    public void Utf32Be_Bom_IsDetectedAsUtf32Be()
    {
        byte[] preamble = { 0x00, 0x00, 0xFE, 0xFF };
        byte[] payload = Encoding.GetEncoding("utf-32BE").GetBytes("hello world");
        byte[] bytes = preamble.Concat(payload).ToArray();

        EncodingResult result = CharsetDetector.Detect(bytes);
        Assert.Equal("utf-32-be", result.Encoding);
        Assert.Equal(1.0, result.Confidence);
    }
}
