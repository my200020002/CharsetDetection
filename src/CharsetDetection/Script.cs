namespace CharsetDetection;

/// <summary>
/// Coarse script classification used to drive language inference and
/// statistical scoring. Each supported encoding is tagged with the script
/// family it most commonly carries.
/// </summary>
internal enum Script
{
    /// <summary>ASCII, UTF-8, UTF-16, UTF-32 — script-agnostic.</summary>
    Universal,

    /// <summary>Western European Latin (Windows-1252, ISO-8859-1/15, MacRoman).</summary>
    Latin,

    /// <summary>Central European Latin (Windows-1250, ISO-8859-2).</summary>
    CentralEuropean,

    /// <summary>Cyrillic (Windows-1251, ISO-8859-5, KOI8-R, MacCyrillic).</summary>
    Cyrillic,

    /// <summary>Greek (Windows-1253, ISO-8859-7).</summary>
    Greek,

    /// <summary>Turkish (Windows-1254).</summary>
    Turkish,

    /// <summary>Hebrew (Windows-1255).</summary>
    Hebrew,

    /// <summary>Arabic (Windows-1256).</summary>
    Arabic,

    /// <summary>Simplified Chinese (GB2312/GBK).</summary>
    CjkSimplified,

    /// <summary>Traditional Chinese (Big5).</summary>
    CjkTraditional,

    /// <summary>Japanese (Shift_JIS, EUC-JP).</summary>
    CjkJapanese,

    /// <summary>Korean (EUC-KR).</summary>
    CjkKorean,
}
