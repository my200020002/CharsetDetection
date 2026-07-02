using System.Text;

namespace CharsetDetection;

/// <summary>
/// An <see cref="Encoding"/> wrapper that delegates every call to an inner
/// encoding and increments a counter every time the inner decoder emits the
/// replacement character (U+FFFD). Used for the loose decoder on encodings
/// whose built-in <see cref="Encoding.DecoderFallback"/> property is
/// read-only (notably the UnicodeEncoding / UTF32Encoding
/// <c>throwOnInvalidBytes</c> overloads).
/// </summary>
internal sealed class ReplacementCountingEncoding : Encoding
{
    private readonly Encoding _inner;
    private readonly ReplacementCountingFallback _counter;
    private readonly char _replacementChar;

    public ReplacementCountingEncoding(Encoding inner, ReplacementCountingFallback counter)
    {
        _inner = inner;
        _counter = counter;
        _replacementChar = inner.DecoderFallback is DecoderReplacementFallback d
            ? d.DefaultString[0]
            : '\uFFFD';
    }

    public override int CodePage => _inner.CodePage;
    public override string WebName => _inner.WebName;
    public override string EncodingName => _inner.EncodingName;

    public override int GetMaxByteCount(int charCount) => _inner.GetMaxByteCount(charCount);

    public override int GetMaxCharCount(int byteCount) => _inner.GetMaxCharCount(byteCount);

    public override int GetByteCount(char[] chars, int index, int count) =>
        _inner.GetByteCount(chars, index, count);

    public override int GetByteCount(string s) => _inner.GetByteCount(s);

    public override byte[] GetBytes(char[] chars, int index, int count) =>
        _inner.GetBytes(chars, index, count);

    public override int GetBytes(char[] chars, int charIndex, int charCount, byte[] bytes, int byteIndex) =>
        _inner.GetBytes(chars, charIndex, charCount, bytes, byteIndex);

    public override byte[] GetBytes(string s) => _inner.GetBytes(s);

    public override int GetCharCount(byte[] bytes, int index, int count) =>
        _inner.GetCharCount(bytes, index, count);

    public override int GetChars(byte[] bytes, int index, int count, char[] chars, int charIndex)
    {
        _counter.Reset();
        int written = _inner.GetChars(bytes, index, count, chars, charIndex);
        CountReplacements(chars, charIndex, written);
        return written;
    }

    public override string GetString(byte[] bytes, int index, int count)
    {
        _counter.Reset();
        string s = _inner.GetString(bytes, index, count);
        CountReplacements(s);
        return s;
    }

    public override string GetString(byte[] bytes)
    {
        _counter.Reset();
        string s = _inner.GetString(bytes);
        CountReplacements(s);
        return s;
    }

    private void CountReplacements(ReadOnlySpan<char> text)
    {
        int count = 0;
        foreach (char c in text)
        {
            if (c == _replacementChar)
            {
                count++;
            }
        }
        if (count > 0)
        {
            _counter.Record(count);
        }
    }

    private void CountReplacements(char[] buffer, int index, int count) =>
        CountReplacements(buffer.AsSpan(index, count));
}
