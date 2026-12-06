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

    [Fact]
    public void CustomQuickReplacementIsAppliedBeforeDictionaryFallback()
    {
        var root=Path.Combine(Path.GetTempPath(),"UASwitcher-test-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            using var brain=new BrainStore(Path.Combine(root,"brain.db"));
            AppSettingsTransfer.SaveQuickReplacement(brain,"ццц","сквира");
            var result=new CorrectionEngine(brain,new DictionaryMatcher()).Evaluate("ццц",0x0422);
            Assert.Equal("REPLACE",result.Action);
            Assert.Equal("сквира",result.Text);
            Assert.Equal("USER_QUICK_REPLACE",result.Source);
        }
        finally{Directory.Delete(root,true);}
    }

    [Fact]
    public void ProfileBackupRestoresSettingsAndCustomReplacementsWithoutApiSecret()
    {
        var root=Path.Combine(Path.GetTempPath(),"UASwitcher-backup-test-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var sourceSettings=Path.Combine(root,"source-settings.json");
            var targetSettings=Path.Combine(root,"target-settings.json");
            var backup=Path.Combine(root,"profile.uaswitcher.json");
            var settings=new UserSettings{Language="en",AutoCorrectionEnabled=false,CloudAiEnabled=true,CloudDataConsent=true};
            settings.SetGeminiApiKey("test-secret");
            settings.Save(sourceSettings);
            using(var sourceBrain=new BrainStore(Path.Combine(root,"source.db")))
            {
                AppSettingsTransfer.SaveQuickReplacement(sourceBrain,"ццц","сквира");
                AppSettingsTransfer.Export(sourceSettings,sourceBrain,backup);
            }
            using(var targetBrain=new BrainStore(Path.Combine(root,"target.db")))
            {
                AppSettingsTransfer.Import(targetSettings,targetBrain,backup);
                var restored=UserSettings.Load(targetSettings);
                Assert.Equal("en",restored.Language);
                Assert.False(restored.AutoCorrectionEnabled);
                Assert.Empty(restored.GeminiApiKeyProtected);
                Assert.Contains(targetBrain.LoadQuickReplacements(),x=>x.RawToken=="ццц"&&x.CorrectedText=="сквира");
            }
        }
        finally{Directory.Delete(root,true);}
    }

}
