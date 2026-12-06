using UASwitcher.Core;
using Xunit;
namespace UASwitcher.Tests;
public sealed class CoreTests
{
    [Fact]
    public void ConvertsTheSpecifiedPhraseEnglishToUkrainian()
        => Assert.Equal("привіт друже мій",LayoutMapper.Convert("ghbdsn lhe;t vsq",true));
    [Fact]
    public void ConvertsTheSpecifiedPhraseUkrainianToEnglish()
        => Assert.Equal("ghbdsn lhe;t vsq",LayoutMapper.Convert("привіт друже мій",false));
    [Theory]
    [InlineData("?",",")]
    [InlineData("/",".")]
    [InlineData(":", "Ж")]
    [InlineData(";", "ж")]
    public void MapsPunctuation(string source,string expected)
        => Assert.Equal(expected,LayoutMapper.Convert(source,true));
    [Theory]
    [InlineData("ghbdtn",0x0409)]
    [InlineData("привет",0x0422)]
    [InlineData("как дела",0x0422)]
    public void DetectsHighConfidenceRussian(string text,int layout)
        => Assert.True(RussianGuard.IsStrongRussian(text,layout));
    [Fact]
    public void DoesNotFlagCommonUkrainianGreeting()
        => Assert.False(RussianGuard.IsStrongRussian("привіт друже",0x0422));
    [Theory]
    [InlineData("https://example.com")]
    [InlineData("user@example.com")]
    [InlineData("foo.bar")]
    [InlineData("camelCase")]
    [InlineData("snake_case")]
    [InlineData("v2")]
    public void BypassesTechnicalTokens(string text)
        => Assert.True(TechnicalTokenFilter.ShouldBypass(text));
    [Fact]
    public void AllowsSentenceEndingPeriod()
        => Assert.False(TechnicalTokenFilter.ShouldBypass("hello."));
    [Fact]
    public void DictionaryMatcherUsesTheCorrectSourceAndTargetLists()
    {
        var matcher=new DictionaryMatcher(new[]{"привіт"},new[]{"hello"});
        Assert.True(matcher.ShouldConvert("ghbdsn",true,out var converted));
        Assert.Equal("привіт",converted);
        Assert.False(matcher.ShouldConvert("hello",true,out _));
    }

}
