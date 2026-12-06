namespace UASwitcher.Core;
public sealed class DictionaryMatcher
{
    private readonly HashSet<string> _uk;
    private readonly HashSet<string> _en;
    public DictionaryMatcher(IEnumerable<string>? ukrainian=null,IEnumerable<string>? english=null)
    {
        _uk=new HashSet<string>(ukrainian??Array.Empty<string>(),StringComparer.OrdinalIgnoreCase);
        _en=new HashSet<string>(english??Array.Empty<string>(),StringComparer.OrdinalIgnoreCase);
    }
    public bool IsKnown(string word,bool ukrainian)=> (ukrainian?_uk:_en).Contains(word);
    public bool ShouldConvert(string word,bool currentEnglish,out string converted)
    {
        converted=LayoutMapper.Convert(word,currentEnglish);
        if(string.Equals(word,converted,StringComparison.Ordinal))return false;
        var sourceKnown=IsKnown(word,!currentEnglish);
        var targetKnown=IsKnown(converted,currentEnglish);
        return targetKnown&&!sourceKnown;
    }
}
