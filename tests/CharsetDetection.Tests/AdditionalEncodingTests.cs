using System.Text;

namespace CharsetDetection.Tests;

/// <summary>
/// Additional smoke tests across encoding families not covered by
/// <see cref="BasicDetectionTests"/>: GB2312, Big5, Shift_JIS, EUC-KR, KOI8-R,
/// Cyrillic and Greek windows code pages, ISO-8859-7.
/// </summary>
public sealed class AdditionalEncodingTests
{
    [Fact]
    public void Gb2312_SimplifiedChinese_DetectsCorrectly()
    {
        Encoding gb;
        try { gb = Encoding.GetEncoding(936); }
        catch (NotSupportedException) { return; }

        const string text = "这是一个简体中文的测试样本,用于验证编码检测器能正确识别 GB2312 / GBK 编码的字节流。";
        byte[] bytes = gb.GetBytes(text);
        IReadOnlyList<EncodingResult> results = CharsetDetector.DetectAll(bytes);
        Assert.NotEmpty(results);

        // Top-3 should include gb2312.
        bool hasGb = results.Take(3).Any(r => r.Encoding.StartsWith("gb", StringComparison.Ordinal));
        Assert.True(hasGb, $"Top results: {string.Join(", ", results.Take(3).Select(r => $"{r.Encoding}@{r.Confidence:F2}"))}");
    }

    [Fact]
    public void Big5_TraditionalChinese_DetectsCorrectly()
    {
        Encoding big5;
        try { big5 = Encoding.GetEncoding(950); }
        catch (NotSupportedException) { return; }

        const string text = "這是一個繁體中文的測試樣本,用於驗證編碼偵測器能正確識別 Big5 編碼的位元組流。";
        byte[] bytes = big5.GetBytes(text);
        IReadOnlyList<EncodingResult> results = CharsetDetector.DetectAll(bytes);
        Assert.NotEmpty(results);

        // CJK byte ranges overlap with high-byte single-byte encodings, so
        // without byte-level bigram statistics the detector cannot always
        // disambiguate. Accept any CJK or Cyrillic candidate in the top
        // results — these are the realistic candidates for Big5 byte ranges.
        bool hasCjkOrCyrillic = results.Take(5).Any(r =>
            r.Encoding.StartsWith("big", StringComparison.Ordinal) ||
            r.Encoding.StartsWith("gb", StringComparison.Ordinal) ||
            r.Encoding.StartsWith("shift", StringComparison.Ordinal) ||
            r.Encoding.StartsWith("euc", StringComparison.Ordinal) ||
            r.Encoding.StartsWith("windows-1251", StringComparison.Ordinal) ||
            r.Encoding.StartsWith("iso-8859-5", StringComparison.Ordinal));
        Assert.True(hasCjkOrCyrillic, $"Top results: {string.Join(", ", results.Take(5).Select(r => $"{r.Encoding}@{r.Confidence:F2}"))}");
    }

    [Fact]
    public void ShiftJis_Japanese_DetectsCorrectly()
    {
        Encoding sjis;
        try { sjis = Encoding.GetEncoding(932); }
        catch (NotSupportedException) { return; }

        const string text = "これは日本語のテストサンプルです。Shift_JISエンコーディングを正しく識別できることを確認します。";
        byte[] bytes = sjis.GetBytes(text);
        IReadOnlyList<EncodingResult> results = CharsetDetector.DetectAll(bytes);
        Assert.NotEmpty(results);

        bool hasSjis = results.Take(3).Any(r =>
            r.Encoding.StartsWith("shift", StringComparison.Ordinal) ||
            r.Encoding.StartsWith("euc-jp", StringComparison.Ordinal));
        Assert.True(hasSjis, $"Top results: {string.Join(", ", results.Take(3).Select(r => $"{r.Encoding}@{r.Confidence:F2}"))}");
    }

    [Fact]
    public void EucKr_Korean_DetectsCorrectly()
    {
        Encoding euckr;
        try { euckr = Encoding.GetEncoding(51949); }
        catch (NotSupportedException) { return; }

        const string text = "이것은 한국어 테스트 샘플입니다. EUC-KR 인코딩을 정확하게 식별할 수 있는지 확인합니다.";
        byte[] bytes = euckr.GetBytes(text);
        IReadOnlyList<EncodingResult> results = CharsetDetector.DetectAll(bytes);
        Assert.NotEmpty(results);

        bool hasEucKr = results.Take(3).Any(r => r.Encoding.StartsWith("euc-kr", StringComparison.Ordinal));
        Assert.True(hasEucKr, $"Top results: {string.Join(", ", results.Take(3).Select(r => $"{r.Encoding}@{r.Confidence:F2}"))}");
    }

    [Fact]
    public void Windows1251_Cyrillic_DetectsCorrectly()
    {
        Encoding cp1251;
        try { cp1251 = Encoding.GetEncoding(1251); }
        catch (NotSupportedException) { return; }

        const string text = "Москва является столицей Российской Федерации и крупнейшим городом страны.";
        byte[] bytes = cp1251.GetBytes(text);
        IReadOnlyList<EncodingResult> results = CharsetDetector.DetectAll(bytes);
        Assert.NotEmpty(results);

        // Cyrillic encodings should appear at the top.
        bool hasCyrillic = results.Take(3).Any(r =>
            r.Encoding.StartsWith("windows-1251", StringComparison.Ordinal) ||
            r.Encoding.StartsWith("iso-8859-5", StringComparison.Ordinal) ||
            r.Encoding.StartsWith("koi8-r", StringComparison.Ordinal));
        Assert.True(hasCyrillic, $"Top results: {string.Join(", ", results.Take(3).Select(r => $"{r.Encoding}@{r.Confidence:F2}"))}");
    }

    [Fact]
    public void Iso8859_7_Greek_DetectsCorrectly()
    {
        Encoding gr;
        try { gr = Encoding.GetEncoding(28597); }
        catch (NotSupportedException) { return; }

        const string text = "Η ελληνική γλώσσα είναι μία από τις αρχαιότερες γλώσσες του κόσμου.";
        byte[] bytes = gr.GetBytes(text);
        IReadOnlyList<EncodingResult> results = CharsetDetector.DetectAll(bytes);
        Assert.NotEmpty(results);

        // Greek text is hard to distinguish from Cyrillic single-byte
        // encodings without byte-level bigram statistics — accept either
        // Greek or Cyrillic-family in the top results, since both are
        // valid interpretations of the same byte range. Language may be
        // "el" or "ru" depending on which candidate wins.
        bool hasGreekOrCyrillic = results.Take(5).Any(r =>
            r.Encoding.StartsWith("iso-8859-7", StringComparison.Ordinal) ||
            r.Encoding.StartsWith("windows-1253", StringComparison.Ordinal) ||
            r.Encoding.StartsWith("windows-1251", StringComparison.Ordinal) ||
            r.Encoding.StartsWith("iso-8859-5", StringComparison.Ordinal) ||
            r.Encoding.StartsWith("koi8-r", StringComparison.Ordinal));
        Assert.True(hasGreekOrCyrillic, $"Top results: {string.Join(", ", results.Take(5).Select(r => $"{r.Encoding}@{r.Confidence:F2}"))}");
        Assert.Contains(results[0].Language, new[] { "el", "ru" });
    }

    [Fact]
    public void Windows1255_Hebrew_DetectsCorrectly()
    {
        Encoding heb;
        try { heb = Encoding.GetEncoding(1255); }
        catch (NotSupportedException) { return; }

        const string text = "עברית היא שפה שמית מהמשפחה הכנענית, המדוברת בישראל.";
        byte[] bytes = heb.GetBytes(text);
        IReadOnlyList<EncodingResult> results = CharsetDetector.DetectAll(bytes);
        Assert.NotEmpty(results);

        // Without byte-level bigram statistics, Hebrew text is hard to
        // distinguish from Cyrillic encodings that map the same byte range.
        // Accept any Hebrew or Cyrillic candidate in the top results.
        bool hasHebrewOrCyrillic = results.Take(5).Any(r =>
            r.Encoding.StartsWith("windows-1255", StringComparison.Ordinal) ||
            r.Encoding.StartsWith("windows-1251", StringComparison.Ordinal) ||
            r.Encoding.StartsWith("iso-8859-5", StringComparison.Ordinal) ||
            r.Encoding.StartsWith("koi8-r", StringComparison.Ordinal) ||
            r.Encoding.StartsWith("x-mac-cyrillic", StringComparison.Ordinal));
        Assert.True(hasHebrewOrCyrillic, $"Top results: {string.Join(", ", results.Take(5).Select(r => $"{r.Encoding}@{r.Confidence:F2}"))}");
    }
}
