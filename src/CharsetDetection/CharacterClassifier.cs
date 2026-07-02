using System.Globalization;
using System.Text;

namespace CharsetDetection;

/// <summary>
/// Assigns a "naturalness" score to each decoded character and infers the
/// most likely language from a character histogram. This is a pragmatic
/// substitute for the full bigram statistical model used by chardet: it
/// rewards characters that are typical for a script family (Latin letters,
/// CJK ideographs, common punctuation) and penalises unusual or control
/// characters. The score is in [0.0, 1.0].
/// </summary>
internal static class CharacterClassifier
{
    /// <summary>
    /// Computes the average naturalness score across all decoded characters.
    /// Returns <see cref="double.NaN"/> if the buffer contains no characters
    /// (caller should treat that as "no signal").
    /// </summary>
    public static double AverageNaturalness(ReadOnlySpan<char> text)
    {
        if (text.IsEmpty)
        {
            return double.NaN;
        }

        double total = 0;
        int counted = 0;
        foreach (char rune in text)
        {
            total += ClassifyRune(rune);
            counted++;
        }

        return counted == 0 ? double.NaN : total / counted;
    }

    /// <summary>
    /// Returns the BCP-47 tag with the highest share in the text, or
    /// <c>null</c> if no clear winner emerges. The heuristic is intentionally
    /// simple: count Latin-only vs Latin+accented vs CJK vs Cyrillic vs Greek
    /// vs Hebrew vs Arabic characters and pick the strongest bucket.
    /// </summary>
    public static string? InferLanguage(ReadOnlySpan<char> text)
    {
        if (text.IsEmpty)
        {
            return null;
        }

        Span<int> buckets = stackalloc int[(int)Bucket.Count];
        int printable = 0;

        foreach (char rune in text)
        {
            Bucket bucket = ClassifyForLanguage(rune);
            if (bucket != Bucket.Other)
            {
                buckets[(int)bucket]++;
                printable++;
            }
        }

        if (printable == 0)
        {
            return null;
        }

        int bestBucket = 0;
        int bestCount = 0;
        for (int i = 0; i < buckets.Length; i++)
        {
            if (buckets[i] > bestCount)
            {
                bestCount = buckets[i];
                bestBucket = i;
            }
        }

        double share = (double)bestCount / printable;
        if (share < 0.60)
        {
            // Latin without enough accented chars -> assume English.
            if (buckets[(int)Bucket.AsciiLetter] + buckets[(int)Bucket.AsciiExtended] > printable / 2)
            {
                return "en";
            }
            return null;
        }

        return BucketLanguage((Bucket)bestBucket);
    }

    private static int ClassifyRune(char rune)
    {
        // Reference: Unicode 15+ general categories, condensed into a 0-100
        // "naturalness" score. The mapping is a heuristic, not data-driven.
        if (rune < 0x80)
        {
            return ClassifyAscii((byte)rune);
        }

        // Common whitespace and punctuation used across scripts.
        if (IsCommonAsciiPunctuation(rune))
        {
            return 80;
        }

        // Letter-like characters by Unicode block.
        if (rune >= 0x00C0 && rune <= 0x024F)            // Latin-1 Supplement + Extended-A
        {
            return rune <= 0x017F ? 75 : 65;
        }

        if (rune >= 0x0370 && rune <= 0x03FF)            return 80;  // Greek
        if (rune >= 0x0400 && rune <= 0x04FF)            return 85;  // Cyrillic
        if (rune >= 0x0500 && rune <= 0x052F)            return 70;  // Cyrillic Supplement
        if (rune >= 0x0590 && rune <= 0x05FF)            return 80;  // Hebrew
        if (rune >= 0x0600 && rune <= 0x06FF)            return 75;  // Arabic
        if (rune >= 0x0900 && rune <= 0x097F)            return 80;  // Devanagari
        if (rune >= 0x3040 && rune <= 0x309F)            return 85;  // Hiragana
        if (rune >= 0x30A0 && rune <= 0x30FF)            return 90;  // Katakana
        if (rune >= 0x3100 && rune <= 0x312F)            return 80;  // Bopomofo
        if (rune >= 0x3130 && rune <= 0x318F)            return 80;  // Hangul Compatibility
        if (rune >= 0x3400 && rune <= 0x4DBF)            return 95;  // CJK Extension A
        if (rune >= 0x4E00 && rune <= 0x9FFF)            return 95;  // CJK Unified Ideographs
        if (rune >= 0xAC00 && rune <= 0xD7AF)            return 90;  // Hangul Syllables
        if (rune >= 0xF900 && rune <= 0xFAFF)            return 85;  // CJK Compatibility Ideographs
        if (rune >= 0xFF00 && rune <= 0xFFEF)            return 70;  // Halfwidth/Fullwidth Forms

        // Punctuation and symbols in higher planes.
        if (rune >= 0x2000 && rune <= 0x206F)            return 75;  // General Punctuation
        if (rune >= 0x2070 && rune <= 0x209F)            return 60;  // Superscripts/Subscripts
        if (rune >= 0x20A0 && rune <= 0x20CF)            return 65;  // Currency Symbols
        if (rune >= 0x2100 && rune <= 0x214F)            return 55;  // Letterlike Symbols
        if (rune >= 0x2150 && rune <= 0x218F)            return 55;  // Number Forms
        if (rune >= 0x2190 && rune <= 0x21FF)            return 50;  // Arrows
        if (rune >= 0x2200 && rune <= 0x22FF)            return 60;  // Mathematical Operators
        if (rune >= 0x2300 && rune <= 0x23FF)            return 50;  // Miscellaneous Technical
        if (rune >= 0x2500 && rune <= 0x257F)            return 45;  // Box Drawing
        if (rune >= 0x2580 && rune <= 0x259F)            return 45;  // Block Elements
        if (rune >= 0x25A0 && rune <= 0x25FF)            return 50;  // Geometric Shapes
        if (rune >= 0x2600 && rune <= 0x26FF)            return 55;  // Miscellaneous Symbols
        if (rune >= 0x2700 && rune <= 0x27BF)            return 55;  // Dingbats
        if (rune >= 0xE000 && rune <= 0xF8FF)            return 5;   // Private Use Area

        if (rune == 0xFFFD)                              return 0;

        return 40;
    }

    private static int ClassifyAscii(byte b) => b switch
    {
        (byte)' ' or (byte)'\t' or (byte)'\n' or (byte)'\r' => 80,
        >= (byte)'a' and <= (byte)'z' => 95,
        >= (byte)'A' and <= (byte)'Z' => 95,
        >= (byte)'0' and <= (byte)'9' => 75,
        (byte)'.' or (byte)',' or (byte)';' or (byte)':' or (byte)'!' or (byte)'?' or
        (byte)'-' or (byte)'_' or (byte)'\'' or (byte)'"' or (byte)'(' or (byte)')' or
        (byte)'[' or (byte)']' or (byte)'{' or (byte)'}' or (byte)'/' or (byte)'\\' or
        (byte)'@' or (byte)'#' or (byte)'$' or (byte)'%' or (byte)'&' or (byte)'*' or
        (byte)'+' or (byte)'=' or (byte)'<' or (byte)'>' or (byte)'`' or (byte)'~' or
        (byte)'^' or (byte)'|' => 80,
        (byte)'\x7F' => 0,                              // DEL
        _ when b < 0x20 => 10,                          // C0 controls
        _ => 60,
    };

    private static bool IsCommonAsciiPunctuation(char rune) =>
        rune is '.' or ',' or ';' or ':' or '!' or '?' or '-' or '_' or '\'' or '"' or
            '(' or ')' or '[' or ']' or '{' or '}' or '/' or '\\' or '@' or '#' or '$' or
            '%' or '&' or '*' or '+' or '=' or '<' or '>' or '`' or '~' or '^' or '|';

    private enum Bucket
    {
        AsciiLetter,
        AsciiExtended,
        Greek,
        Cyrillic,
        Hebrew,
        Arabic,
        HiraganaKatakana,
        CjkHan,
        Hangul,
        Other,
        Count,
    }

    private static Bucket ClassifyForLanguage(char rune)
    {
        if (rune >= 'a' && rune <= 'z') return Bucket.AsciiLetter;
        if (rune >= 'A' && rune <= 'Z') return Bucket.AsciiLetter;
        if (rune is >= '0' and <= '9') return Bucket.AsciiLetter;
        if (rune is ' ' or '\t' or '\n' or '\r') return Bucket.AsciiLetter;
        if (rune >= 0x00C0 && rune <= 0x024F) return Bucket.AsciiExtended;
        if (rune >= 0x0370 && rune <= 0x03FF) return Bucket.Greek;
        if (rune >= 0x0400 && rune <= 0x052F) return Bucket.Cyrillic;
        if (rune >= 0x0590 && rune <= 0x05FF) return Bucket.Hebrew;
        if (rune >= 0x0600 && rune <= 0x06FF) return Bucket.Arabic;
        if ((rune >= 0x3040 && rune <= 0x30FF) ||
            (rune >= 0x31F0 && rune <= 0x31FF)) return Bucket.HiraganaKatakana;
        if (rune >= 0x4E00 && rune <= 0x9FFF) return Bucket.CjkHan;
        if (rune >= 0x3400 && rune <= 0x4DBF) return Bucket.CjkHan;
        if (rune >= 0xAC00 && rune <= 0xD7AF) return Bucket.Hangul;
        return Bucket.Other;
    }

    private static string? BucketLanguage(Bucket bucket) => bucket switch
    {
        Bucket.AsciiLetter => "en",
        Bucket.AsciiExtended => "fr",
        Bucket.Greek => "el",
        Bucket.Cyrillic => "ru",
        Bucket.Hebrew => "he",
        Bucket.Arabic => "ar",
        Bucket.HiraganaKatakana => "ja",
        Bucket.CjkHan => "zh",
        Bucket.Hangul => "ko",
        _ => null,
    };
}

/// <summary>
/// A <see cref="DecoderFallback"/> that counts the number of invalid bytes
/// encountered during decoding. Each invalid byte sequence emits one
/// replacement char and bumps the counter by the number of bad bytes.
/// </summary>
internal sealed class ReplacementCountingFallback : DecoderFallback
{
    private readonly List<CountingBuffer> _buffers = new();

    public long TotalReplacements { get; private set; }

    /// <summary>Resets the counter for reuse across multiple decodes.</summary>
    public void Reset() => TotalReplacements = 0;

    public override int MaxCharCount => 1;

    public override DecoderFallbackBuffer CreateFallbackBuffer()
    {
        var buffer = new CountingBuffer(this);
        lock (_buffers)
        {
            _buffers.Add(buffer);
        }
        return buffer;
    }

    internal void Record(int badByteCount) => TotalReplacements += badByteCount;

    private void Return(CountingBuffer buffer)
    {
        lock (_buffers)
        {
            _buffers.Remove(buffer);
        }
    }

    internal sealed class CountingBuffer : DecoderFallbackBuffer
    {
        private readonly ReplacementCountingFallback _owner;
        private bool _haveChar;

        public CountingBuffer(ReplacementCountingFallback owner) => _owner = owner;

        public override bool MovePrevious() => false;

        public override int Remaining => _haveChar ? 1 : 0;

        public override char GetNextChar()
        {
            if (!_haveChar)
            {
                return '\0';
            }
            _haveChar = false;
            return '?';
        }

        public override bool Fallback(byte[] bytesUnknown, int index)
        {
            _owner.Record(bytesUnknown.Length);
            _haveChar = true;
            return true;
        }
    }
}
