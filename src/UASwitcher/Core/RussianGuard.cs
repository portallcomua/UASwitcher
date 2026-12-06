namespace UASwitcher.Core;
public static class RussianGuard
{
    private static readonly HashSet<string> StrongRussian = new(StringComparer.OrdinalIgnoreCase)
    {
        "привет","человек","хорошо","почему","спасибо","здравствуйте","пожалуйста","сейчас","конечно","работать","говорить","россия","русский","российский","как","дела","что","это","меня","тебя","потому","пока","где","когда","зачем","сегодня","вчера"
    };
    private static readonly HashSet<string> EnglishLayoutRussian = new(StringComparer.OrdinalIgnoreCase)
    {
        "ghbdtn","rfr","ltkf","gjxtve","tcnm","xtkjdtr","cgjcb,j","gj;fkeqcnf"
    };
    public static bool IsStrongRussian(string text,int layoutId)
    {
        var tokens=text.Split(new[]{' ','\t','\r','\n',',','.','!','?',';',':'},StringSplitOptions.RemoveEmptyEntries);
        if(tokens.Any(t=>t.Any(c=>"ёыэъЁЫЭЪ".Contains(c))))return true;
        var hits=tokens.Count(t=>StrongRussian.Contains(t));
        if(hits>=1)return true;
        if(layoutId==0x0409 && tokens.Any(t=>EnglishLayoutRussian.Contains(t)))return true;
        return false;
    }
}
