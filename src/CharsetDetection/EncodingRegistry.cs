using System.Text;

namespace CharsetDetection;


/// <summary>
/// Process-wide registry of the encodings the detector knows how to score.
/// All initialisation happens in the static constructor (eagerly): the
/// CodePages provider is registered, decoder instances for every supported
/// encoding are cached, and the alias map is populated. The library
/// intentionally does not use <c>ModuleInitializerAttribute</c> (CA2255) to
/// avoid surprising side effects on the host process.
/// </summary>
internal static class EncodingRegistry
{
    private static readonly Dictionary<string, SupportedEncoding> _byAlias =
        new(StringComparer.OrdinalIgnoreCase);

    /// <summary>All encodings supported by the detector, in declaration order.</summary>
    public static IReadOnlyList<SupportedEncoding> All { get; } = BuildTable();

    static EncodingRegistry()
    {
        try
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        }
        catch (InvalidOperationException)
        {
            // Already registered in another module - safe to ignore.
        }

        foreach (SupportedEncoding enc in All)
        {
            ResolveDecoders(enc);
            foreach (string alias in enc.Aliases)
            {
                _byAlias.TryAdd(alias, enc);
            }
        }
    }

    /// <summary>
    /// Looks up an encoding by canonical name or any registered alias. Returns
    /// <c>null</c> if the name is not recognized.
    /// </summary>
    public static SupportedEncoding? Find(string nameOrAlias) =>
        _byAlias.GetValueOrDefault(nameOrAlias);

    /// <summary>True if <paramref name="nameOrAlias"/> resolves to a known encoding.</summary>
    public static bool IsKnownEncoding(string nameOrAlias) => Find(nameOrAlias) is not null;

    /// <summary>
    /// Resolves the <see cref="Encoding"/> instance used to decode bytes for
    /// the given supported encoding. Returns <c>null</c> if the system has no
    /// matching codec.
    /// </summary>
    public static Encoding? GetEncoding(SupportedEncoding enc) => enc.DefaultEncoding;

    private static void ResolveDecoders(SupportedEncoding enc)
    {
        try
        {
            // UTF-16 / UTF-32 have no name lookup in .NET — they require
            // explicit UnicodeEncoding / UTF32Encoding instances. UTF-8 and
            // ASCII look up by name; codepage-based encodings look up by int.
            switch (enc.CanonicalName)
            {
                case "utf-16-le":
                    ResolveUtf16(enc, bigEndian: false);
                    break;
                case "utf-16-be":
                    ResolveUtf16(enc, bigEndian: true);
                    break;
                case "utf-32-le":
                    ResolveUtf32(enc, bigEndian: false);
                    break;
                case "utf-32-be":
                    ResolveUtf32(enc, bigEndian: true);
                    break;
                default:
                    if (enc.CodePage == 0)
                    {
                        ResolveByName(enc, enc.CanonicalName);
                    }
                    else
                    {
                        ResolveByCodePage(enc, enc.CodePage);
                    }
                    break;
            }
        }
        catch (Exception ex)
        {
            if (Interlocked.CompareExchange(ref _firstResolveFailure, 1, 0) == 0)
            {
                _firstResolveFailureMessage = $"{enc.CanonicalName}: {ex.GetType().Name}: {ex.Message}";
            }
        }
    }

    private static void ResolveByName(SupportedEncoding enc, string name)
    {
        enc.DefaultEncoding = Encoding.GetEncoding(name);
        enc.ValidityCounter = new ReplacementCountingFallback();
        enc.LooseEncoding = Encoding.GetEncoding(
            name,
            EncoderFallback.ReplacementFallback,
            enc.ValidityCounter);
        // "Strict" here means: same as loose but with an exception-throwing
        // decoder for the validity probe. UTF-8/ASCII support that path; if
        // a future platform doesn't, we leave StrictEncoding null and the
        // validity stage falls back to comparing replacement counts.
        try
        {
            enc.StrictEncoding = Encoding.GetEncoding(
                name,
                EncoderFallback.ExceptionFallback,
                DecoderFallback.ExceptionFallback);
        }
        catch
        {
            enc.StrictEncoding = null;
        }
    }

    private static void ResolveByCodePage(SupportedEncoding enc, int codepage)
    {
        enc.DefaultEncoding = Encoding.GetEncoding(codepage);
        enc.ValidityCounter = new ReplacementCountingFallback();
        enc.LooseEncoding = Encoding.GetEncoding(
            codepage,
            EncoderFallback.ReplacementFallback,
            enc.ValidityCounter);
        try
        {
            enc.StrictEncoding = Encoding.GetEncoding(
                codepage,
                EncoderFallback.ExceptionFallback,
                DecoderFallback.ExceptionFallback);
        }
        catch
        {
            enc.StrictEncoding = null;
        }
    }

    private static void ResolveUtf16(SupportedEncoding enc, bool bigEndian)
    {
        // UnicodeEncoding.DecoderFallback/EncoderFallback are read-only after
        // construction in the throwOnInvalidBytes overloads. We therefore
        // use a custom Encoding wrapper that delegates to a UnicodeEncoding
        // and counts replacement characters (U+FFFD) emitted by the default
        // fallback.
        enc.DefaultEncoding = new UnicodeEncoding(bigEndian, byteOrderMark: false);
        enc.StrictEncoding = new UnicodeEncoding(bigEndian, byteOrderMark: false, throwOnInvalidBytes: true);
        enc.ValidityCounter = new ReplacementCountingFallback();
        enc.LooseEncoding = new ReplacementCountingEncoding(
            new UnicodeEncoding(bigEndian, byteOrderMark: false, throwOnInvalidBytes: false),
            enc.ValidityCounter);
    }

    private static void ResolveUtf32(SupportedEncoding enc, bool bigEndian)
    {
        enc.DefaultEncoding = new UTF32Encoding(bigEndian, byteOrderMark: false);
        // UTF32Encoding has no throwOnInvalidBytes overload; we approximate
        // strictness via replacement counting.
        enc.StrictEncoding = null;
        enc.ValidityCounter = new ReplacementCountingFallback();
        enc.LooseEncoding = new ReplacementCountingEncoding(
            new UTF32Encoding(bigEndian, byteOrderMark: false),
            enc.ValidityCounter);
    }

    private static int _firstResolveFailure;
    private static string? _firstResolveFailureMessage;

    /// <summary>
    /// First failure (if any) encountered while resolving decoders for
    /// supported encodings. Intended for diagnostics.
    /// </summary>
    public static string? FirstResolveFailureMessage => _firstResolveFailureMessage;

    private static IReadOnlyList<SupportedEncoding> BuildTable() =>
    [
        // --- Universal / built-in ---
        new SupportedEncoding
        {
            CanonicalName = "ascii",
            CodePage = 0,
            Era = EncodingEra.ModernWeb,
            Script = Script.Universal,
            Aliases = ["ascii", "us-ascii", "646"],
            CommonLanguages = ["en"],
        },
        new SupportedEncoding
        {
            CanonicalName = "utf-8",
            CodePage = 0,
            Era = EncodingEra.ModernWeb,
            Script = Script.Universal,
            Aliases = ["utf-8", "utf8", "u8"],
            CommonLanguages = [],
        },
        new SupportedEncoding
        {
            CanonicalName = "utf-16-le",
            CodePage = 0,
            Era = EncodingEra.ModernWeb,
            Script = Script.Universal,
            Aliases = ["utf-16-le", "utf-16le", "utf16-le", "utf16le"],
            CommonLanguages = [],
        },
        new SupportedEncoding
        {
            CanonicalName = "utf-16-be",
            CodePage = 0,
            Era = EncodingEra.ModernWeb,
            Script = Script.Universal,
            Aliases = ["utf-16-be", "utf-16be", "utf16-be", "utf16be"],
            CommonLanguages = [],
        },
        new SupportedEncoding
        {
            CanonicalName = "utf-32-le",
            CodePage = 0,
            Era = EncodingEra.ModernWeb,
            Script = Script.Universal,
            Aliases = ["utf-32-le", "utf-32le", "utf32-le", "utf32le"],
            CommonLanguages = [],
        },
        new SupportedEncoding
        {
            CanonicalName = "utf-32-be",
            CodePage = 0,
            Era = EncodingEra.ModernWeb,
            Script = Script.Universal,
            Aliases = ["utf-32-be", "utf-32be", "utf32-be", "utf32be"],
            CommonLanguages = [],
        },

        // --- Windows code pages ---
        new SupportedEncoding
        {
            CanonicalName = "windows-1252",
            CodePage = 1252,
            Era = EncodingEra.ModernWeb,
            Script = Script.Latin,
            Aliases = ["windows-1252", "cp1252", "windows1252", "latin1-supplement"],
            CommonLanguages = ["en", "fr", "de", "es", "it", "pt", "nl"],
        },
        new SupportedEncoding
        {
            CanonicalName = "windows-1251",
            CodePage = 1251,
            Era = EncodingEra.ModernWeb,
            Script = Script.Cyrillic,
            Aliases = ["windows-1251", "cp1251", "windows1251"],
            CommonLanguages = ["ru", "uk", "bg", "sr", "kk"],
        },
        new SupportedEncoding
        {
            CanonicalName = "windows-1250",
            CodePage = 1250,
            Era = EncodingEra.ModernWeb,
            Script = Script.CentralEuropean,
            Aliases = ["windows-1250", "cp1250", "windows1250"],
            CommonLanguages = ["pl", "cs", "sk", "hu", "hr", "sl", "ro"],
        },
        new SupportedEncoding
        {
            CanonicalName = "windows-1253",
            CodePage = 1253,
            Era = EncodingEra.ModernWeb,
            Script = Script.Greek,
            Aliases = ["windows-1253", "cp1253", "windows1253"],
            CommonLanguages = ["el"],
        },
        new SupportedEncoding
        {
            CanonicalName = "windows-1254",
            CodePage = 1254,
            Era = EncodingEra.ModernWeb,
            Script = Script.Turkish,
            Aliases = ["windows-1254", "cp1254", "windows1254"],
            CommonLanguages = ["tr"],
        },
        new SupportedEncoding
        {
            CanonicalName = "windows-1255",
            CodePage = 1255,
            Era = EncodingEra.ModernWeb,
            Script = Script.Hebrew,
            Aliases = ["windows-1255", "cp1255", "windows1255"],
            CommonLanguages = ["he"],
        },
        new SupportedEncoding
        {
            CanonicalName = "windows-1256",
            CodePage = 1256,
            Era = EncodingEra.ModernWeb,
            Script = Script.Arabic,
            Aliases = ["windows-1256", "cp1256", "windows1256"],
            CommonLanguages = ["ar", "fa", "ur"],
        },

        // --- ISO-8859 family ---
        new SupportedEncoding
        {
            CanonicalName = "iso-8859-1",
            CodePage = 28591,
            Era = EncodingEra.LegacyIso,
            Script = Script.Latin,
            Aliases = ["iso-8859-1", "iso8859-1", "iso8859_1", "latin1", "l1"],
            CommonLanguages = ["en", "de", "fr", "es", "it", "pt", "nl"],
        },
        new SupportedEncoding
        {
            CanonicalName = "iso-8859-2",
            CodePage = 28592,
            Era = EncodingEra.LegacyIso,
            Script = Script.CentralEuropean,
            Aliases = ["iso-8859-2", "iso8859-2", "iso8859_2", "latin2", "l2"],
            CommonLanguages = ["pl", "cs", "sk", "hu", "hr", "sl", "ro"],
        },
        new SupportedEncoding
        {
            CanonicalName = "iso-8859-5",
            CodePage = 28595,
            Era = EncodingEra.LegacyIso,
            Script = Script.Cyrillic,
            Aliases = ["iso-8859-5", "iso8859-5", "iso8859_5", "cyrillic"],
            CommonLanguages = ["ru", "uk", "bg", "sr"],
        },
        new SupportedEncoding
        {
            CanonicalName = "iso-8859-7",
            CodePage = 28597,
            Era = EncodingEra.LegacyIso,
            Script = Script.Greek,
            Aliases = ["iso-8859-7", "iso8859-7", "iso8859_7", "greek"],
            CommonLanguages = ["el"],
        },
        new SupportedEncoding
        {
            CanonicalName = "iso-8859-15",
            CodePage = 28605,
            Era = EncodingEra.LegacyIso,
            Script = Script.Latin,
            Aliases = ["iso-8859-15", "iso8859-15", "iso8859_15", "latin9", "l9"],
            CommonLanguages = ["fr", "de", "es", "fi", "pt"],
        },

        // --- KOI8 / regional ---
        new SupportedEncoding
        {
            CanonicalName = "koi8-r",
            CodePage = 20866,
            Era = EncodingEra.LegacyRegional,
            Script = Script.Cyrillic,
            Aliases = ["koi8-r", "koi8r", "koi8_r"],
            CommonLanguages = ["ru", "uk"],
        },

        // --- Mac classics ---
        new SupportedEncoding
        {
            CanonicalName = "macintosh",
            CodePage = 10000,
            Era = EncodingEra.LegacyMac,
            Script = Script.Latin,
            Aliases = ["macintosh", "macroman", "mac-roman"],
            CommonLanguages = ["en", "fr", "de", "es", "it"],
        },
        new SupportedEncoding
        {
            CanonicalName = "x-mac-cyrillic",
            CodePage = 10007,
            Era = EncodingEra.LegacyMac,
            Script = Script.Cyrillic,
            Aliases = ["x-mac-cyrillic", "mac-cyrillic", "maccyrillic"],
            CommonLanguages = ["ru", "uk", "bg"],
        },

        // --- IBM PC DOS ---
        new SupportedEncoding
        {
            CanonicalName = "ibm855",
            CodePage = 855,
            Era = EncodingEra.Dos,
            Script = Script.Cyrillic,
            Aliases = ["ibm855", "cp855", "855"],
            CommonLanguages = ["ru"],
        },

        // --- CJK ---
        new SupportedEncoding
        {
            CanonicalName = "gb2312",
            CodePage = 936,
            Era = EncodingEra.ModernWeb,
            Script = Script.CjkSimplified,
            Aliases = ["gb2312", "gbk", "gb18030", "chinese", "cn"],
            CommonLanguages = ["zh"],
        },
        new SupportedEncoding
        {
            CanonicalName = "big5",
            CodePage = 950,
            Era = EncodingEra.ModernWeb,
            Script = Script.CjkTraditional,
            Aliases = ["big5", "big-5", "big5hkscs"],
            CommonLanguages = ["zh-Hant", "zh-TW"],
        },
        new SupportedEncoding
        {
            CanonicalName = "shift_jis",
            CodePage = 932,
            Era = EncodingEra.ModernWeb,
            Script = Script.CjkJapanese,
            Aliases = ["shift_jis", "shift-jis", "sjis", "cp932", "ms-kanji"],
            CommonLanguages = ["ja"],
        },
        new SupportedEncoding
        {
            CanonicalName = "euc-jp",
            CodePage = 51932,
            Era = EncodingEra.ModernWeb,
            Script = Script.CjkJapanese,
            Aliases = ["euc-jp", "eucjp", "euc_jp"],
            CommonLanguages = ["ja"],
        },
        new SupportedEncoding
        {
            CanonicalName = "euc-kr",
            CodePage = 51949,
            Era = EncodingEra.ModernWeb,
            Script = Script.CjkKorean,
            Aliases = ["euc-kr", "euckr", "euc_kr", "korean"],
            CommonLanguages = ["ko"],
        },
    ];
}
