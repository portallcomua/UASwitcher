namespace UASwitcher.Core;

public static class RussianGuard
{
    private static readonly HashSet<string> StrongRussian = new(StringComparer.OrdinalIgnoreCase)
    {
        "привет", "человек", "хорошо", "почему", "спасибо", "здравствуйте", "пожалуйста",
        "сейчас", "конечно", "работать", "россия", "русский", "российский", "москва",
        "как", "дела", "что", "это", "меня", "тебя", "потому", "где", "когда", "зачем",
        "сегодня", "вчера", "вообще", "который", "ничего", "очень", "может", "можно",
        "нельзя", "нужно", "извините", "простите", "понятно", "всегда", "никогда",
        "кстати", "наверное", "кажется", "увидеть", "сделать", "сказать", "большой"
    };

    private static readonly HashSet<string> EnglishLayoutRussian = new(StringComparer.OrdinalIgnoreCase)
    {
        "ghbdtn", "rfr", "ltkf", "gjxtve", "xtkjdtr", "cgfcb,j", "gj;fkeqcnf",
        "plhfdcndeqnt", "[jhjij", "ctqxfc", "rjytxyj", "hf,jnfnm", "hjccbz",
        "heccrbq", "vtyz", "nt,z", "gjnjve", "rulf", "pfxtv", "ctujlyz", "dxthf",
        "djj,ot", "ybxtuj", "jxtym", "vj;tn", "vj;yj", "ytkmpt", "ye;yj", "gjyznmj"
    };

    private static readonly HashSet<string> UkrainianLayoutRussian = new(StringComparer.OrdinalIgnoreCase)
    {
        "прівет", "спасіба", "спасібо", "пожалуйста", "харашо", "канешно", "сєйчас"
    };

    public static bool IsStrongRussian(string text, int layoutId)
    {
        if (string.IsNullOrWhiteSpace(text)) return false;

        if (LayoutMapper.IsEnglishLayout(layoutId))
        {
            var rawTokens = text.Split(
                new[] { ' ', '\t', '\r', '\n', '!', '?' },
                StringSplitOptions.RemoveEmptyEntries);
            if (rawTokens.Any(t => EnglishLayoutRussian.Contains(t) || EnglishLayoutRussian.Contains(t.TrimEnd('.', ',', ';', ':'))))
                return true;
        }

        var tokens = text.Split(
            new[] { ' ', '\t', '\r', '\n', ',', '.', '!', '?', ';', ':' },
            StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Any(t => t.Any(c => "ёыэъЁЫЭЪ".Contains(c)))) return true;
        if (tokens.Any(t => StrongRussian.Contains(t))) return true;
        if (LayoutMapper.IsUkrainianLayout(layoutId) && tokens.Any(t => UkrainianLayoutRussian.Contains(t))) return true;
        return false;
    }
}
