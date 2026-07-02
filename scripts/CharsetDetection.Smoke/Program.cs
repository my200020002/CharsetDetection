using System.Text;
using CharsetDetection;

Console.OutputEncoding = Encoding.UTF8;
Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

void Show(string label, byte[] bytes)
{
    EncodingResult result = CharsetDetector.Detect(bytes);
    string lang = result.Language ?? "-";
    Console.WriteLine($"{label,-30} -> {result.Encoding,-15} conf={result.Confidence:F3} lang={lang}");
}

// README example 1: pure ASCII
Show("ASCII English",
    Encoding.ASCII.GetBytes("Python is a great programming language for beginners and experts alike."));

// README example 2: UTF-8 with accented characters
Show("UTF-8 accents",
    Encoding.UTF8.GetBytes("The naïve approach doesn't always work in complex systems."));

// README example 3: EUC-JP Japanese
try
{
    Encoding eucjp = Encoding.GetEncoding(51932);
    Show("EUC-JP Japanese", eucjp.GetBytes(
        "日本語の文字コード検出テストです。このテキストはEUC-JPでエンコードされています。正しく検出できるか確認します。"));
}
catch (NotSupportedException) { Console.WriteLine("EUC-JP codepage not available"); }

// README example 4: Windows-1252 French (top 4 candidates)
try
{
    Encoding cp1252 = Encoding.GetEncoding(1252);
    byte[] fr = cp1252.GetBytes("Le café est une boisson très populaire en France et dans le monde entier.");
    Console.WriteLine("\nWindows-1252 French (top 4):");
    foreach (EncodingResult r in CharsetDetector.DetectAll(fr).Take(4))
    {
        Console.WriteLine($"  {r.Encoding,-15} conf={r.Confidence:F2} lang={r.Language ?? "-"}");
    }
}
catch (NotSupportedException) { Console.WriteLine("Windows-1252 not available"); }

// Empty input
Show("Empty", Array.Empty<byte>());

// Encoding era filter
try
{
    Encoding gb = Encoding.GetEncoding(936);
    byte[] zh = gb.GetBytes("这是一个简体中文的测试样本,用于验证编码检测器能正确识别 GB2312 / GBK 编码的字节流。");
    Console.WriteLine("\nGB2312 with ModernWeb era (top 3):");
    foreach (EncodingResult r in CharsetDetector.DetectAll(zh, encodingEra: EncodingEra.ModernWeb).Take(3))
    {
        Console.WriteLine($"  {r.Encoding,-15} conf={r.Confidence:F2} lang={r.Language ?? "-"}");
    }
}
catch (NotSupportedException) { Console.WriteLine("GB2312 codepage not available"); }

// Include filter
byte[] utf8 = Encoding.UTF8.GetBytes("Hello world café résumé.");
Console.WriteLine("\nUTF-8 accented, include=[utf-8, ascii] (top 3):");
foreach (EncodingResult r in CharsetDetector.DetectAll(utf8, includeEncodings: new[] { "utf-8", "ascii" }).Take(3))
{
    Console.WriteLine($"  {r.Encoding,-15} conf={r.Confidence:F2} lang={r.Language ?? "-"}");
}

// UniversalDetector streaming
Console.WriteLine("\nUniversalDetector (BOM chunk-by-chunk):");
using var detector = new UniversalDetector();
detector.Feed(new byte[] { 0xEF, 0xBB, 0xBF });
detector.Feed(Encoding.UTF8.GetBytes("Hello streamed world!"));
EncodingResult streaming = detector.Close();
Console.WriteLine($"  -> {streaming.Encoding} conf={streaming.Confidence:F3} done={detector.Done}");
