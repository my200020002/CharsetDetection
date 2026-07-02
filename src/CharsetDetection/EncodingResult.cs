namespace CharsetDetection;

/// <summary>
/// A single detection result returned by <see cref="CharsetDetector.Detect"/>
/// and <see cref="CharsetDetector.DetectAll"/>.
/// </summary>
/// <param name="Encoding">
/// Canonical encoding name (e.g. <c>utf-8</c>, <c>windows-1252</c>,
/// <c>gb2312</c>). Matches the names returned by Python chardet 7.
/// </param>
/// <param name="Confidence">
/// Confidence score in the range [0.0, 1.0]. Values close to 1.0 indicate a
/// strong signal (BOM match, perfect structural validity). Values below 0.20
/// are filtered out by <see cref="CharsetDetector.DetectAll"/> by default.
/// </param>
/// <param name="Language">
/// Best-guess BCP-47 language tag for the decoded text (e.g. <c>en</c>,
/// <c>zh</c>, <c>ja</c>), or <c>null</c> if no language could be inferred.
/// </param>
public sealed record EncodingResult(
    string Encoding,
    double Confidence,
    string? Language);
