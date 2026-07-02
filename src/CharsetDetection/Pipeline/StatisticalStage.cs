using System.Text;

namespace CharsetDetection.Pipeline;

/// <summary>
/// Final ranking stage. For every valid candidate, decodes the input and
/// computes a per-character "naturalness" score using
/// <see cref="CharacterClassifier"/>. Candidates that decoded into a script
/// appropriate for their declared family (e.g. Cyrillic codepoints under
/// Windows-1251) are boosted; candidates whose decoded text is dominated by
/// replacement chars are penalised.
/// </summary>
internal sealed class StatisticalStage : IPipelineStage
{
    public string Name => "statistical";

    /// <summary>Maximum bytes to feed into the naturalness scorer.</summary>
    private const int SampleLimit = 32 * 1024;

    public void Run(DetectionContext context)
    {
        ReadOnlySpan<byte> data = context.Data.Span;
        if (data.IsEmpty || context.Candidates.Count == 0)
        {
            return;
        }

        ReadOnlySpan<byte> sample = data[..Math.Min(data.Length, SampleLimit)];

        string? bestLanguage = null;
        double bestScore = double.NegativeInfinity;
        DetectionCandidate? bestCandidate = null;

        foreach (DetectionCandidate candidate in context.Candidates)
        {
            if (candidate.Scored)
            {
                continue;
            }

            Encoding? loose = candidate.Encoding.LooseEncoding;
            ReplacementCountingFallback? counter = candidate.Encoding.ValidityCounter;
            if (loose is null || counter is null)
            {
                continue;
            }

            counter.Reset();
            string decoded;
            try
            {
                decoded = loose.GetString(sample);
            }
            catch (Exception)
            {
                continue;
            }

            double naturalness = CharacterClassifier.AverageNaturalness(decoded);
            if (double.IsNaN(naturalness))
            {
                continue;
            }

            // Replacement chars are a strong negative signal.
            // naturalness is on a 0-100 scale; normalise to 0-1.
            double nat01 = naturalness / 100.0;
            double penalty = Math.Min(0.5, counter.TotalReplacements / 200.0);
            double score = nat01 - penalty;

            // Reward script-family alignment.
            score += ScriptAffinity(candidate.Encoding.Script, decoded);

            // Penalise language mismatch: if the encoding declares a fixed set
            // of common languages (e.g. Windows-1251 -> Russian) and the
            // decoded text looks like a different script family, treat that as
            // strong evidence the encoding is wrong.
            string? detectedLang = CharacterClassifier.InferLanguage(decoded);
            candidate.Language = detectedLang;
            if (detectedLang is not null
                && candidate.Encoding.CommonLanguages.Count > 0
                && !candidate.Encoding.CommonLanguages.Contains(detectedLang))
            {
                score -= 0.30;
            }

            // Score is in roughly [0, 1.2]. Map to a base confidence bump.
            double bumped = Math.Clamp(0.5 + (score - 0.5) * 0.8, 0.0, 1.0);
            candidate.Confidence = Math.Max(candidate.Confidence, bumped);
            candidate.Scored = true;

            string? language = CharacterClassifier.InferLanguage(decoded);
            candidate.Language = language;

            if (score > bestScore)
            {
                bestScore = score;
                bestLanguage = language;
                bestCandidate = candidate;
            }
        }

        if (bestCandidate is not null)
        {
            bestCandidate.Confidence = Math.Min(1.0, bestCandidate.Confidence + 0.05);
        }
        context.DetectedLanguage = bestLanguage;
        if (context.DecodedText is null && bestCandidate is not null && bestCandidate.Encoding.LooseEncoding is not null)
        {
            try
            {
                context.DecodedText = bestCandidate.Encoding.LooseEncoding.GetString(sample);
            }
            catch (Exception)
            {
                // best effort
            }
        }
    }

    /// <summary>
    /// Returns a bonus in [0, 0.15] when the decoded text's dominant script
    /// matches the encoding's declared script family; a small penalty when it
    /// does not.
    /// </summary>
    private static double ScriptAffinity(Script script, string decoded)
    {
        if (decoded.Length == 0)
        {
            return 0;
        }

        int cyrillic = 0, latin = 0, cjk = 0, greek = 0, hebrew = 0, arabic = 0, hiragana = 0;
        foreach (char ch in decoded)
        {
            if (ch >= 0x0400 && ch <= 0x052F) cyrillic++;
            else if ((ch >= 0x41 && ch <= 0x5A) || (ch >= 0x61 && ch <= 0x7A) ||
                     (ch >= 0x00C0 && ch <= 0x024F)) latin++;
            else if (ch >= 0x4E00 && ch <= 0x9FFF) cjk++;
            else if (ch >= 0x0370 && ch <= 0x03FF) greek++;
            else if (ch >= 0x0590 && ch <= 0x05FF) hebrew++;
            else if (ch >= 0x0600 && ch <= 0x06FF) arabic++;
            else if (ch >= 0x3040 && ch <= 0x30FF) hiragana++;
        }

        int total = cyrillic + latin + cjk + greek + hebrew + arabic + hiragana;
        if (total == 0)
        {
            return 0;
        }

        double match = script switch
        {
            Script.Cyrillic => (double)cyrillic / total,
            Script.Latin => (double)latin / total,
            Script.CentralEuropean => (double)latin / total,
            Script.CjkSimplified or Script.CjkTraditional or Script.CjkJapanese => (double)(cjk + hiragana) / total,
            Script.CjkKorean => (double)(cjk + (cjk > 0 ? 0 : latin)) / total,
            Script.Greek => (double)greek / total,
            Script.Hebrew => (double)hebrew / total,
            Script.Arabic => (double)arabic / total,
            Script.Universal => 1.0,
            _ => 0,
        };

        return (match - 0.5) * 0.30; // [-0.15, +0.15]
    }
}
