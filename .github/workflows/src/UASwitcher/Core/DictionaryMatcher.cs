namespace UASwitcher.Core;

public sealed class DictionaryMatcher
{
    private readonly HashSet<string> _uk;
    private readonly HashSet<string> _en;
    private readonly HashSet<string> _ukPrefixes;
    private readonly HashSet<string> _enPrefixes;
    public int UkWordCount => _uk.Count;
    public int EnWordCount => _en.Count;

    public DictionaryMatcher(IEnumerable<string>? ukrainian = null, IEnumerable<string>? english = null)
    {
        var ukList = ukrainian as ICollection<string>;
        var enList = english as ICollection<string>;
        _uk = new HashSet<string>(ukList?.Count ?? 270_000, StringComparer.OrdinalIgnoreCase);
        _ukPrefixes = new HashSet<string>(ukList is not null ? Math.Min(ukList.Count * 2, 500_000) : 450_000, StringComparer.OrdinalIgnoreCase);
        if (ukrainian is not null)
        {
            foreach (var item in ukrainian)
            {
                var w = NormalizeWord(item);
                if (w.Length == 0) continue;
                _uk.Add(w);
                AddPrefixes(_ukPrefixes, w);
            }
        }

        _en = new HashSet<string>(enList?.Count ?? 380_000, StringComparer.OrdinalIgnoreCase);
        _enPrefixes = new HashSet<string>(enList is not null ? Math.Min(enList.Count * 2, 550_000) : 500_000, StringComparer.OrdinalIgnoreCase);
        if (english is not null)
        {
            foreach (var item in english)
            {
                var w = NormalizeWord(item);
                if (w.Length == 0) continue;
                _en.Add(w);
                AddPrefixes(_enPrefixes, w);
            }
        }
    }

    public static DictionaryMatcher LoadBundled(string? baseDirectory = null)
    {
        var root = baseDirectory ?? AppContext.BaseDirectory;
        var data = Path.Combine(root, "Data");
        var uk = LoadLinesOrEmbedded(Path.Combine(data, "uk_words.txt"), "uk_words.txt");
        var en = LoadLinesOrEmbedded(Path.Combine(data, "en_words.txt"), "en_words.txt");
        return new DictionaryMatcher(uk, en);
    }

    private static IEnumerable<string> LoadLinesOrEmbedded(string filePath, string resourceSuffix)
    {
        if (File.Exists(filePath))
            return File.ReadLines(filePath);

        var asm = typeof(DictionaryMatcher).Assembly;
        var resName = asm.GetManifestResourceNames()
            .FirstOrDefault(n => n.EndsWith("." + resourceSuffix, StringComparison.OrdinalIgnoreCase));
        if (resName is null) return Array.Empty<string>();

        using var stream = asm.GetManifestResourceStream(resName);
        if (stream is null) return Array.Empty<string>();
        using var reader = new StreamReader(stream);
        var list = new List<string>(260_000);
        while (reader.ReadLine() is string line)
            list.Add(line);
        return list;
    }

    private static string NormalizeWord(string word)
    {
        if (word.Length == 0) return "";
        var s = (char.IsWhiteSpace(word[0]) || char.IsWhiteSpace(word[^1])) ? word.Trim() : word;
        return s.IndexOf('’') >= 0 ? s.Replace('’', '\'') : s;
    }

    private static void AddPrefixes(HashSet<string> prefixes, string word)
    {
        var max = Math.Min(word.Length, 6);
        for (var len = 2; len <= max; len++)
            prefixes.Add(word[..len]);
    }

    public bool IsKnown(string word, bool ukrainian)
    {
        var normalized = NormalizeWord(word);
        return (ukrainian ? _uk : _en).Contains(normalized);
    }

    public bool IsPrefix(string token, bool ukrainian)
    {
        var normalized = NormalizeWord(token);
        if (normalized.Length < 2) return true;
        var table = ukrainian ? _uk : _en;
        if (table.Contains(normalized)) return true;
        if (normalized.Length <= 6)
            return (ukrainian ? _ukPrefixes : _enPrefixes).Contains(normalized);

        foreach (var word in table)
        {
            if (word.StartsWith(normalized, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    public bool ShouldConvert(string word, bool currentEnglish, out string converted)
    {
        converted = LayoutMapper.Convert(word, currentEnglish);
        if (word.Length < 2 || string.Equals(word, converted, StringComparison.Ordinal)) return false;

        var sourceKnown = IsKnown(word, !currentEnglish);
        if (sourceKnown) return false;

        var targetKnown = IsKnown(converted, currentEnglish);
        if (targetKnown) return true;

        return NgramScorer.ShouldConvertByNgrams(word, currentEnglish, out converted);
    }

    public bool ShouldConvertMidWord(string buffer, bool currentEnglish, out string converted)
    {
        converted = LayoutMapper.Convert(buffer, currentEnglish);
        if (buffer.Length < 3 || string.Equals(buffer, converted, StringComparison.Ordinal))
            return false;

        if (buffer.Contains('.') || buffer.Contains('/') || buffer.Contains('\\') || buffer.Contains('@'))
            return false;

        var sourceDict = !currentEnglish ? _uk : _en;
        var targetDict = currentEnglish ? _uk : _en;
        if (sourceDict.Count == 0 || targetDict.Count == 0)
            return false;

        if (IsPrefix(buffer, !currentEnglish))
            return false;

        if (!IsPrefix(converted, currentEnglish))
            return buffer.Length >= 4 && NgramScorer.ShouldConvertPrefixByLm(buffer, currentEnglish, out converted);

        if (buffer.Length >= 4)
            return true;

        var hasEnPunctClue = currentEnglish && buffer.Any(LayoutMapper.IsMappedUkLetterFromEn);
        if (hasEnPunctClue)
            return true;

        var sourceScore = currentEnglish ? NgramScorer.ScoreEnglish(buffer) : NgramScorer.ScoreUkrainian(buffer);
        var targetScore = currentEnglish ? NgramScorer.ScoreUkrainian(converted) : NgramScorer.ScoreEnglish(converted);
        return targetScore >= sourceScore + 2.5;
    }
}
