using System.Globalization;

namespace UASwitcher.Core;

public static class NgramScorer
{
    private const string EnVowels = "aeiouyAEIOUY";
    private const string UkVowels = "аеєиіїоуюяАЕЄИІЇОУЮЯ";

    private static readonly Lazy<LmTables> TrainedLm = new(LoadTrainedLm);
    public static bool IsModelLoaded => TrainedLm.Value.HasFullTables;

    private static readonly Dictionary<string, double> FallbackEnBigrams = new(StringComparer.OrdinalIgnoreCase)
    {
        ["th"] = 1.6, ["he"] = 1.5, ["in"] = 1.5, ["er"] = 1.5, ["an"] = 1.4, ["re"] = 1.4, ["on"] = 1.4, ["at"] = 1.3,
        ["en"] = 1.3, ["nd"] = 1.3, ["ti"] = 1.3, ["es"] = 1.3, ["or"] = 1.2, ["te"] = 1.2, ["of"] = 1.2, ["ed"] = 1.2,
        ["is"] = 1.2, ["it"] = 1.2, ["al"] = 1.2, ["ar"] = 1.2, ["st"] = 1.2, ["to"] = 1.2, ["nt"] = 1.2, ["ng"] = 1.2,
        ["se"] = 1.1, ["ha"] = 1.1, ["as"] = 1.1, ["ou"] = 1.1, ["io"] = 1.1, ["le"] = 1.1, ["ve"] = 1.1, ["co"] = 1.1,
        ["me"] = 1.1, ["de"] = 1.1, ["hi"] = 1.1, ["ri"] = 1.1, ["ro"] = 1.1, ["ic"] = 1.1, ["ne"] = 1.1, ["ea"] = 1.1,
        ["ra"] = 1.1, ["ce"] = 1.1, ["li"] = 1.1, ["ch"] = 1.1, ["ll"] = 1.1, ["be"] = 1.1, ["ma"] = 1.1, ["si"] = 1.1,
        ["wh"] = 1.1, ["ee"] = 1.1, ["wi"] = 1.1, ["lo"] = 1.1, ["bl"] = 1.1, ["ck"] = 1.1, ["gh"] = 1.1, ["ht"] = 1.1
    };

    private static readonly Dictionary<string, double> FallbackUkBigrams = new(StringComparer.OrdinalIgnoreCase)
    {
        ["на"] = 1.5, ["но"] = 1.4, ["пр"] = 1.5, ["по"] = 1.5, ["ст"] = 1.5, ["та"] = 1.4, ["ра"] = 1.4, ["ен"] = 1.4,
        ["ов"] = 1.4, ["ні"] = 1.4, ["ко"] = 1.4, ["ро"] = 1.4, ["ри"] = 1.4, ["ли"] = 1.4, ["ти"] = 1.5, ["ви"] = 1.4,
        ["то"] = 1.3, ["ре"] = 1.3, ["не"] = 1.3, ["ня"] = 1.4, ["ва"] = 1.3, ["ла"] = 1.3, ["ан"] = 1.3, ["ор"] = 1.3,
        ["ка"] = 1.4, ["ар"] = 1.3, ["рт"] = 1.2, ["тк"] = 1.2, ["го"] = 1.3, ["оп"] = 1.2, ["па"] = 1.3, ["ак"] = 1.3,
        ["при"] = 1.5, ["кар"] = 1.5, ["тка"] = 1.5, ["лю"] = 1.4, ["бл"] = 1.3, ["ві"] = 1.3, ["ся"] = 1.4
    };

    private static readonly HashSet<string> ImpossibleUkClusters = new(StringComparer.OrdinalIgnoreCase)
    {
        "ддщ", "щщ", "її", "єє", "ґґ", "йй", "ьь", "цц", "чч", "шш", "щц", "ьа", "ьоу", "иї",
        "аь", "еь", "єь", "иь", "іь", "їь", "оь", "уь", "юь", "яь",
        "іі", "ии", "ы", "э", "ъ", "ё"
    };

    public static bool ShouldConvertByNgrams(string token, bool currentEnglish, out string converted)
    {
        converted = LayoutMapper.Convert(token, currentEnglish);
        if (string.IsNullOrWhiteSpace(token) || token.Length < 3 || string.Equals(token, converted, StringComparison.Ordinal))
            return false;

        if (HasRussianMarker(token) || HasRussianMarker(converted))
            return false;

        var lm = TrainedLm.Value;
        if (lm.HasFullTables)
        {
            var srcLm = ScoreLm(token, !currentEnglish, closed: true, lm);
            var dstLm = ScoreLm(converted, currentEnglish, closed: true, lm);
            return dstLm >= -3.5 && (dstLm - srcLm) >= 1.8;
        }

        if (currentEnglish)
        {
            var enScore = ScoreEnglish(token);
            var ukScore = ScoreUkrainian(converted);
            var hasEmbeddedEnPunct = token.Any(LayoutMapper.IsMappedUkLetterFromEn);
            var minUk = hasEmbeddedEnPunct || token[^1] is 'q' or 'Q' ? 3.2 : 3.6;
            return ukScore >= minUk && (ukScore - enScore) >= 2.2;
        }
        else
        {
            var ukScore = ScoreUkrainian(token);
            var enScore = ScoreEnglish(converted);
            return enScore >= 3.2 && (enScore - ukScore) >= 2.2;
        }
    }

    public static bool ShouldConvertPrefixByLm(string prefix, bool currentEnglish, out string converted)
    {
        converted = LayoutMapper.Convert(prefix, currentEnglish);
        if (string.IsNullOrWhiteSpace(prefix) || prefix.Length < 4 || string.Equals(prefix, converted, StringComparison.Ordinal))
            return false;

        var lm = TrainedLm.Value;
        if (!lm.HasFullTables) return false;

        var srcLm = ScoreLm(prefix, !currentEnglish, closed: false, lm);
        var dstLm = ScoreLm(converted, currentEnglish, closed: false, lm);
        return dstLm >= 0.0 && (dstLm - srcLm) >= 3.0;
    }

    public static double ScoreEnglish(string token)
    {
        var lm = TrainedLm.Value;
        if (lm.HasFullTables) return ScoreLm(token, isUk: false, closed: true, lm);

        double score = 0;
        int vowels = 0, letters = 0;
        for (int i = 0; i < token.Length; i++)
        {
            char c = token[i];
            if (c is >= 'a' and <= 'z' or >= 'A' and <= 'Z')
            {
                letters++;
                if (EnVowels.IndexOf(c) >= 0) vowels++;
            }
            else if (LayoutMapper.IsMappedUkLetterFromEn(c) && i > 0 && i < token.Length - 1)
                score -= 10.0;
            else if (c is ';' or '[' or ']' or '\u0060')
                score -= 6.0;
        }
        if (letters == 0) return -10.0;
        if (vowels == 0 && letters >= 3) score -= 5.0;
        else if (vowels > 0) score += 1.5;
        for (int i = 0; i < token.Length - 1; i++)
            if (FallbackEnBigrams.TryGetValue(token.Substring(i, 2), out var v)) score += v;
        return score;
    }

    public static double ScoreUkrainian(string token)
    {
        var lm = TrainedLm.Value;
        if (lm.HasFullTables) return ScoreLm(token, isUk: true, closed: true, lm);

        double score = 0;
        int vowels = 0, cyrillic = 0;
        if (token.Length > 0 && (token[0] is 'ь' or 'Ь' or 'ы' or 'Ы')) return -20.0;
        if (token.StartsWith("ій", StringComparison.OrdinalIgnoreCase)) score -= 8.0;
        foreach (char c in token)
        {
            if (c is >= 'а' and <= 'я' or >= 'А' and <= 'Я' or 'і' or 'І' or 'ї' or 'Ї' or 'є' or 'Є' or 'ґ' or 'Ґ')
            {
                cyrillic++;
                if (UkVowels.IndexOf(c) >= 0) vowels++;
            }
            else if (c is 'ы' or 'э' or 'ъ' or 'ё' or 'Ы' or 'Э' or 'Ъ' or 'Ё')
                return -20.0;
            else if (c is not ('\'' or '’' or '-'))
                score -= 4.0;
        }
        if (cyrillic == 0) return -10.0;
        if (vowels == 0 && cyrillic >= 3) score -= 4.0;
        else if (vowels > 0) score += 1.5;
        for (int i = 0; i < token.Length - 1; i++)
        {
            var bg = token.Substring(i, 2);
            if (FallbackUkBigrams.TryGetValue(bg, out var v)) score += v;
            if (ImpossibleUkClusters.Contains(bg)) score -= 6.0;
        }
        return score;
    }

    private static double ScoreLm(string token, bool isUk, bool closed, LmTables lm)
    {
        var lower = token.ToLowerInvariant().Replace('’', '\'');
        if (isUk)
        {
            if (lower.Length > 0 && (lower[0] == 'ь' || HasRussianMarker(lower))) return -20.0;
            for (int i = 0; i < lower.Length - 1; i++)
                if (ImpossibleUkClusters.Contains(lower.Substring(i, 2))) return -12.0;
            for (int i = 0; i < lower.Length - 2; i++)
                if (ImpossibleUkClusters.Contains(lower.Substring(i, 3))) return -12.0;
        }

        var padded = "^" + lower + (closed ? "$" : "");
        var bi = isUk ? lm.UkBi : lm.EnBi;
        var tri = isUk ? lm.UkTri : lm.EnTri;

        double total = 0;
        for (int i = 0; i < padded.Length - 1; i++)
        {
            var bg = padded.Substring(i, 2);
            total += bi.TryGetValue(bg, out var bv) ? bv : -2.5;
        }
        for (int i = 0; i < padded.Length - 2; i++)
        {
            var tg = padded.Substring(i, 3);
            total += 1.5 * (tri.TryGetValue(tg, out var tv) ? tv : -3.0);
        }
        return total / Math.Max(1, token.Length);
    }

    private static bool HasRussianMarker(string s)
    {
        foreach (char c in s)
            if (c is 'ы' or 'э' or 'ъ' or 'ё' or 'Ы' or 'Э' or 'Ъ' or 'Ё')
                return true;
        return false;
    }

    private static LmTables LoadTrainedLm()
    {
        var ukBi = new Dictionary<string, double>(StringComparer.Ordinal);
        var ukTri = new Dictionary<string, double>(StringComparer.Ordinal);
        var enBi = new Dictionary<string, double>(StringComparer.Ordinal);
        var enTri = new Dictionary<string, double>(StringComparer.Ordinal);

        IEnumerable<string>? lines = null;
        var path = Path.Combine(AppContext.BaseDirectory, "Data", "ngram_model.txt");
        if (File.Exists(path))
        {
            lines = File.ReadLines(path);
        }
        else
        {
            var asm = typeof(NgramScorer).Assembly;
            var resName = asm.GetManifestResourceNames()
                .FirstOrDefault(n => n.EndsWith(".ngram_model.txt", StringComparison.OrdinalIgnoreCase));
            if (resName is not null)
            {
                using var stream = asm.GetManifestResourceStream(resName);
                if (stream is not null)
                {
                    using var reader = new StreamReader(stream);
                    var embedded = new List<string>();
                    while (reader.ReadLine() is string l) embedded.Add(l);
                    lines = embedded;
                }
            }
        }
        if (lines is null)
            return new LmTables(ukBi, ukTri, enBi, enTri, false);

        foreach (var line in lines)
        {
            var parts = line.Split('\t');
            if (parts.Length != 3) continue;
            if (!double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var score))
                continue;
            switch (parts[0])
            {
                case "UK2": ukBi[parts[1]] = score; break;
                case "UK3": ukTri[parts[1]] = score; break;
                case "EN2": enBi[parts[1]] = score; break;
                case "EN3": enTri[parts[1]] = score; break;
            }
        }

        var ok = ukTri.Count > 100 && enTri.Count > 100;
        return new LmTables(ukBi, ukTri, enBi, enTri, ok);
    }

    private sealed record LmTables(
        Dictionary<string, double> UkBi,
        Dictionary<string, double> UkTri,
        Dictionary<string, double> EnBi,
        Dictionary<string, double> EnTri,
        bool HasFullTables);
}
