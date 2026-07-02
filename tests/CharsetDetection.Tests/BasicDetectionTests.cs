using System.Text;

namespace CharsetDetection.Tests;

/// <summary>
/// Smoke tests that exercise <see cref="CharsetDetector.Detect(byte[], EncodingEra, int, IEnumerable{string}?, IEnumerable{string}?, string, string)"/>
/// across the major encoding families. They mirror the README examples from
/// the original Python chardet project.
/// </summary>
public sealed class BasicDetectionTests
{
    [Fact]
    public void Pure_Ascii_English_IsDetectedAsUtf8()
    {
        byte[] bytes = Encoding.ASCII.GetBytes(
            "Python is a great programming language for beginners and experts alike.");
        EncodingResult result = CharsetDetector.Detect(bytes);
        // UTF-8 is a strict superset of ASCII, so ASCII bytes are valid UTF-8
        // and we surface that as the primary result. ASCII still appears in
        // DetectAll as a high-confidence alternative.
        Assert.Equal("utf-8", result.Encoding);
        Assert.True(result.Confidence >= 0.95, $"Expected >=0.95, got {result.Confidence}");
    }

    [Fact]
    public void Pure_Ascii_Surfaces_Ascii_As_Alternative()
    {
        byte[] bytes = Encoding.ASCII.GetBytes("short ascii string");
        IReadOnlyList<EncodingResult> all = CharsetDetector.DetectAll(bytes);
        Assert.Contains(all, r => r.Encoding == "ascii");
    }

    [Fact]
    public void Utf8_With_Accents_IsDetectedAsUtf8()
    {
        byte[] bytes = Encoding.UTF8.GetBytes(
            "The naïve approach doesn't always work in complex systems.");
        EncodingResult result = CharsetDetector.Detect(bytes);
        Assert.Equal("utf-8", result.Encoding);
        Assert.True(result.Confidence >= 0.80, $"Expected >=0.80, got {result.Confidence}");
        Assert.Equal("en", result.Language);
    }

    [Fact]
    public void EucJp_JapaneseText_IsDetectedAsEucJp()
    {
        // Code page 51932 (EUC-JP)
        Encoding eucjp;
        try
        {
            eucjp = Encoding.GetEncoding(51932);
        }
        catch (NotSupportedException)
        {
            return; // CI environment without EUC-JP codepage - skip.
        }

        const string text = "日本語の文字コード検出テストです。このテキストはEUC-JPでエンコードされています。正しく検出できるか確認します。";
        byte[] bytes = eucjp.GetBytes(text);
        EncodingResult result = CharsetDetector.Detect(bytes);

        Assert.Contains(result.Encoding, new[] { "euc-jp", "shift_jis" });
        Assert.True(result.Confidence >= 0.50, $"Expected >=0.50, got {result.Confidence}");
    }

    [Fact]
    public void Windows1252_FrenchText_IsDetectedAsWindows1252()
    {
        Encoding cp1252;
        try
        {
            cp1252 = Encoding.GetEncoding(1252);
        }
        catch (NotSupportedException)
        {
            return;
        }

        const string text = "Le café est une boisson très populaire en France et dans le monde entier.";
        byte[] bytes = cp1252.GetBytes(text);
        IReadOnlyList<EncodingResult> results = CharsetDetector.DetectAll(bytes);
        Assert.NotEmpty(results);

        // Should surface either windows-1252 or iso-8859-* in the top results.
        bool hasCandidate = results.Take(4).Any(r =>
            r.Encoding.StartsWith("windows-1252", StringComparison.Ordinal) ||
            r.Encoding.StartsWith("iso-8859", StringComparison.Ordinal));
        Assert.True(hasCandidate, $"Top results: {string.Join(", ", results.Take(4).Select(r => r.Encoding))}");
    }

    [Fact]
    public void Empty_Input_ReturnsUtf8()
    {
        EncodingResult result = CharsetDetector.Detect(Array.Empty<byte>());
        Assert.Equal("utf-8", result.Encoding);
        Assert.Equal(1.0, result.Confidence);
    }

    [Fact]
    public void Empty_Input_HonorsEmptyEncodingParameter()
    {
        EncodingResult result = CharsetDetector.Detect(
            Array.Empty<byte>(),
            emptyInputEncoding: "ascii");
        Assert.Equal("ascii", result.Encoding);
    }

    [Fact]
    public void SingleByte_ReturnsFallback()
    {
        // 0xFF is invalid in nearly every legacy encoding; should still
        // return the configured fallback.
        EncodingResult result = CharsetDetector.Detect(new byte[] { 0xFF });
        Assert.NotNull(result);
        Assert.NotEmpty(result.Encoding);
    }

    [Fact]
    public void DetectAll_ReturnsSortedByConfidence()
    {
        byte[] bytes = Encoding.UTF8.GetBytes(
            "The naïve approach doesn't always work in complex systems.");
        IReadOnlyList<EncodingResult> results = CharsetDetector.DetectAll(bytes);
        Assert.NotEmpty(results);
        for (int i = 1; i < results.Count; i++)
        {
            Assert.True(results[i - 1].Confidence >= results[i].Confidence,
                $"Results not sorted: [{i - 1}]={results[i - 1].Confidence} < [{i}]={results[i].Confidence}");
        }
    }

    [Fact]
    public void DetectAll_RespectsIgnoreThreshold()
    {
        byte[] bytes = Encoding.ASCII.GetBytes("hello world");
        int filteredCount = CharsetDetector.DetectAll(bytes).Count;
        int ignoredCount = CharsetDetector.DetectAll(bytes, ignoreThreshold: true).Count;
        Assert.True(ignoredCount >= filteredCount,
            $"ignoreThreshold=true returned fewer ({ignoredCount}) than default ({filteredCount})");
    }
}
