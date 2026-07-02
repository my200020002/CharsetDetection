namespace CharsetDetection;

/// <summary>
/// Bit flags for restricting candidate encodings to specific eras. Mirrors the
/// Python chardet <c>EncodingEra</c> enum so users can target a subset of the
/// 99 supported encodings (e.g. modern web only).
/// </summary>
[Flags]
public enum EncodingEra
{
    /// <summary>UTF-8/16/32, Windows-125x.</summary>
    ModernWeb = 1 << 0,

    /// <summary>ISO-8859 family and KOI8.</summary>
    LegacyIso = 1 << 1,

    /// <summary>Classic Mac encodings (MacRoman, MacCyrillic, ...).</summary>
    LegacyMac = 1 << 2,

    /// <summary>Regional legacy encodings (TIS-620, VISCII, KOI8-R/U, ...).</summary>
    LegacyRegional = 1 << 3,

    /// <summary>IBM PC code pages (cp437, cp850, cp855, cp866, ...).</summary>
    Dos = 1 << 4,

    /// <summary>EBCDIC code pages (cp037, cp500, cp1047).</summary>
    Mainframe = 1 << 5,

    /// <summary>All encoding eras considered.</summary>
    All = ModernWeb | LegacyIso | LegacyMac | LegacyRegional | Dos | Mainframe,
}
