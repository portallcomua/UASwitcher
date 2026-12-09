namespace UASwitcher.Core;

public static class LayoutMapper
{
    private static readonly IReadOnlyDictionary<char, char> EnToUk = new Dictionary<char, char>
    {
        ['q'] = 'й', ['w'] = 'ц', ['e'] = 'у', ['r'] = 'к', ['t'] = 'е', ['y'] = 'н', ['u'] = 'г', ['i'] = 'ш', ['o'] = 'щ', ['p'] = 'з',
        ['['] = 'х', ['{'] = 'Х', [']'] = 'ї', ['}'] = 'Ї',
        ['@'] = '"', ['#'] = '№', ['$'] = ';', ['^'] = ':', ['&'] = '?',
        ['a'] = 'ф', ['s'] = 'і', ['d'] = 'в', ['f'] = 'а', ['g'] = 'п', ['h'] = 'р', ['j'] = 'о', ['k'] = 'л', ['l'] = 'д',
        [';'] = 'ж', [':'] = 'Ж', ['\''] = 'є', ['"'] = 'Є',
        ['z'] = 'я', ['x'] = 'ч', ['c'] = 'с', ['v'] = 'м', ['b'] = 'и', ['n'] = 'т', ['m'] = 'ь',
        [','] = 'б', ['<'] = 'Б', ['.'] = 'ю', ['>'] = 'Ю', ['/'] = '.', ['?'] = ',',
        ['\u0060'] = 'ґ', ['~'] = 'Ґ',
        ['!'] = '!', ['*'] = '*', ['('] = '(', [')'] = ')', ['_'] = '_', ['+'] = '+'
    };

    private static readonly Dictionary<char, char> UkToEn = EnToUk.ToDictionary(x => x.Value, x => x.Key);

    public static string GetLayoutFamily(int layoutId) => (layoutId & 0x03FF) switch
    {
        0x09 => "EN",
        0x22 => "UK",
        0x19 => "RU",
        _ => ""
    };

    public static bool IsEnglishLayout(int layoutId) => (layoutId & 0x03FF) == 0x09;
    public static bool IsUkrainianLayout(int layoutId) => (layoutId & 0x03FF) == 0x22;
    public static bool IsRussianLayout(int layoutId) => (layoutId & 0x03FF) == 0x19;

    public static int DefaultLayoutId(string family) => family switch
    {
        "UK" => 0x0422,
        "EN" => 0x0409,
        "RU" => 0x0419,
        _ => 0
    };

    public static bool IsMappedUkLetterFromEn(char ch) =>
        ch is ';' or ':' or '[' or '{' or ']' or '}' or '\'' or '"' or ',' or '<' or '.' or '>' or '\u0060' or '~';

    public static bool IsSentencePunctuation(char ch) =>
        ch is '.' or ',' or ';' or ':' or '?' or '!';

    public static char ConvertPunctuation(char ch, bool englishToUkrainian)
    {
        var map = englishToUkrainian ? EnToUk : UkToEn;
        return map.TryGetValue(ch, out var mapped) ? mapped : ch;
    }

    public static char ConvertChar(char original, bool englishToUkrainian)
    {
        var map = englishToUkrainian ? EnToUk : UkToEn;
        if (map.TryGetValue(original, out var exact))
            return exact;
        var lower = char.ToLowerInvariant(original);
        if (map.TryGetValue(lower, out var converted))
            return char.IsUpper(original) ? char.ToUpperInvariant(converted) : converted;
        return original;
    }

    public static string Convert(string text, bool englishToUkrainian)
    {
        var map = englishToUkrainian ? EnToUk : UkToEn;
        var result = new System.Text.StringBuilder(text.Length);
        foreach (var original in text)
        {
            if (map.TryGetValue(original, out var exact))
            {
                result.Append(exact);
                continue;
            }
            var lower = char.ToLowerInvariant(original);
            if (map.TryGetValue(lower, out var converted))
                result.Append(char.IsUpper(original) ? char.ToUpperInvariant(converted) : converted);
            else
                result.Append(original);
        }
        return result.ToString();
    }
}
