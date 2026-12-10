namespace UASwitcher.Core;

public sealed class CorrectionEngine
{
    private readonly BrainStore _brain;
    private volatile DictionaryMatcher _dictionary;

    public CorrectionEngine(BrainStore brain, DictionaryMatcher dictionary)
    {
        _brain = brain;
        _dictionary = dictionary;
    }

    public void SetDictionary(DictionaryMatcher dictionary) => _dictionary = dictionary;

    public bool CanMapToKnownTarget(string word, int sourceLayoutId, string targetLayout, out string converted)
    {
        converted = "";
        if (string.IsNullOrWhiteSpace(word) || word.Length < 2)
            return false;
        var current = LayoutMapper.GetLayoutFamily(sourceLayoutId);
        if (current is not ("EN" or "UK") || current == targetLayout) return false;

        converted = LayoutMapper.Convert(word, current == "EN");
        if (string.Equals(word, converted, StringComparison.Ordinal)) return false;
        if (TechnicalTokenFilter.ShouldBypass(word) && !(current == "EN" && word.Contains('.') && _dictionary.IsKnown(converted, true)))
            return false;

        var learned = _brain.Find(word, current, targetLayout);
        if (learned is not null && (learned.LockedByUser || learned.Verdict == "KEEP"))
            return false;

        return _dictionary.IsKnown(converted, targetLayout == "UK");
    }

    public CorrectionResult EvaluateMidWord(string token, int layoutId)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length < 3 || TechnicalTokenFilter.ShouldBypass(token))
            return CorrectionResult.Keep(token, "TECHNICAL_OR_SHORT");

        if (LayoutMapper.IsRussianLayout(layoutId) || RussianGuard.IsStrongRussian(token, layoutId))
            return new CorrectionResult("BLOCK_RU", token, "UK", "RU_GUARD");

        var current = LayoutMapper.GetLayoutFamily(layoutId);
        if (current is not ("EN" or "UK")) return CorrectionResult.Keep(token, "UNSUPPORTED_LAYOUT");

        var target = current == "EN" ? "UK" : "EN";
        var learned = _brain.Find(token, current, target);
        if (learned is not null && (learned.LockedByUser || learned.Verdict == "KEEP"))
            return CorrectionResult.Keep(token, "PERSONAL_KEEP");

        if (_dictionary.ShouldConvertMidWord(token, current == "EN", out var converted))
            return new CorrectionResult("REPLACE", converted, target, "MIDWORD_PREFIX");

        return CorrectionResult.Keep(token, "NO_MIDWORD_MATCH");
    }

    public CorrectionResult Evaluate(string token, int layoutId)
    {
        if (string.IsNullOrWhiteSpace(token))
            return CorrectionResult.Keep(token, "TECHNICAL_OR_EMPTY");

        var isEnglish = LayoutMapper.IsEnglishLayout(layoutId);
        var allowUkDotWord = isEnglish
            && token.Contains('.')
            && !token.Contains("://", StringComparison.Ordinal)
            && !token.Contains('@')
            && !token.Contains('/')
            && !token.Contains('\\')
            && !token.Any(char.IsDigit)
            && _dictionary.IsKnown(LayoutMapper.Convert(token, true), ukrainian: true);

        if (!allowUkDotWord && TechnicalTokenFilter.ShouldBypass(token))
            return CorrectionResult.Keep(token, "TECHNICAL_OR_EMPTY");

        if (LayoutMapper.IsRussianLayout(layoutId) || RussianGuard.IsStrongRussian(token, layoutId))
            return new CorrectionResult("BLOCK_RU", token, "UK", "RU_GUARD");

        var current = LayoutMapper.GetLayoutFamily(layoutId);
        if (current is not ("EN" or "UK")) return CorrectionResult.Keep(token, "UNSUPPORTED_LAYOUT");

        var target = current == "EN" ? "UK" : "EN";
        var learned = _brain.Find(token, current, target);
        if (learned is not null)
        {
            if (learned.LockedByUser || learned.Verdict == "KEEP") return CorrectionResult.Keep(token, "PERSONAL_KEEP");
            if (learned.Verdict == "BLOCK_RU") return new CorrectionResult("BLOCK_RU", token, target, "PERSONAL_RU_RULE");
            if (learned.Verdict == "REPLACE")
                return new CorrectionResult("REPLACE", learned.CorrectedText, target,
                    learned.Source == "USER_QUICK_REPLACE" ? "USER_QUICK_REPLACE" : "PERSONAL_BRAIN");
        }

        var currentEnglish = current == "EN";
        if (_dictionary.ShouldConvert(token, currentEnglish, out var converted))
            return new CorrectionResult("REPLACE", converted, target, "BASE_DICT");

        return CorrectionResult.Keep(token, "NO_CONFIDENT_MATCH");
    }
}

public sealed record CorrectionResult(string Action, string Text, string TargetLayout, string Source)
{
    public static CorrectionResult Keep(string text, string source) => new("KEEP", text, "", source);
}

public static class TechnicalTokenFilter
{
    public static bool ShouldBypass(string token)
    {
        if (token.Length > 160) return true;
        if (token.Contains("://", StringComparison.Ordinal) || token.Contains('@') || token.Contains('/') || token.Contains('\\')) return true;
        if (token.Contains("::", StringComparison.Ordinal) || token.Contains("->", StringComparison.Ordinal) || token.Contains("=>", StringComparison.Ordinal)) return true;
        if (token.Contains('_') || token.Contains('#') || token.Contains('$')) return true;
        if (token.Any(char.IsDigit)) return true;
        if (token.Any(char.IsUpper) && token.Skip(1).Any(char.IsUpper)) return true;
        var core = token.TrimEnd('.', ',', '!', '?', ':', ';');
        if (core.Contains('.') && core.Any(char.IsLetter)) return true;
        return false;
    }
}
