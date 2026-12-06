namespace UASwitcher.Core;
public static class LayoutMapper
{
    private static readonly IReadOnlyDictionary<char,char> EnToUk = new Dictionary<char,char>
    {
        ['q']='й',['w']='ц',['e']='у',['r']='к',['t']='е',['y']='н',['u']='г',['i']='ш',['o']='щ',['p']='з',
        ['[']='х',['{']='Х',[']']='ї',['}']='Ї',['@']='\"',['#']='№',[',['s']='і',['d']='в',['f']='а',['g']='п',['h']='р',['j']='о',['k']='л',['l']='д',
        [';']='ж',[':']='Ж',['\'']='є',['"']='Є',['z']='я',['x']='ч',['c']='с',['v']='м',['b']='и',['n']='т',['m']='ь',
        [',']='б',['<']='Б',['.']='ю',['>']='Ю',['/']='.',['?']=',',['`']='ґ',['~']='Ґ',['!']='!',['*']='*',['(']='(',[')']=')',['_']='_',['+']='+'
    };
    private static readonly Dictionary<char,char> UkToEn=EnToUk.ToDictionary(x=>x.Value,x=>x.Key);
    public static string Convert(string text,bool englishToUkrainian)
    {
        var map=englishToUkrainian?EnToUk:UkToEn;
        var result=new System.Text.StringBuilder(text.Length);
        foreach(var original in text)
        {
            if(map.TryGetValue(original,out var exact)){result.Append(exact);continue;}
            var lower=char.ToLowerInvariant(original);
            if(map.TryGetValue(lower,out var converted))
                result.Append(char.IsUpper(original)?char.ToUpperInvariant(converted):converted);
            else result.Append(original);
        }
        return result.ToString();
    }
}
]=';',['^']=':',['&']='?',['a']='ф',['s']='і',['d']='в',['f']='а',['g']='п',['h']='р',['j']='о',['k']='л',['l']='д',
        [';']='ж',[':']='Ж',['\'']='є',['"']='Є',['z']='я',['x']='ч',['c']='с',['v']='м',['b']='и',['n']='т',['m']='ь',
        [',']='б',['<']='Б',['.']='ю',['>']='Ю',['/']='.',['?']=',',['`']='ґ',['~']='Ґ'
    };
    private static readonly Dictionary<char,char> UkToEn=EnToUk.ToDictionary(x=>x.Value,x=>x.Key);
    public static string Convert(string text,bool englishToUkrainian)
    {
        var map=englishToUkrainian?EnToUk:UkToEn;
        var result=new System.Text.StringBuilder(text.Length);
        foreach(var original in text)
        {
            if(map.TryGetValue(original,out var exact)){result.Append(exact);continue;}
            var lower=char.ToLowerInvariant(original);
            if(map.TryGetValue(lower,out var converted))
                result.Append(char.IsUpper(original)?char.ToUpperInvariant(converted):converted);
            else result.Append(original);
        }
        return result.ToString();
    }
}
