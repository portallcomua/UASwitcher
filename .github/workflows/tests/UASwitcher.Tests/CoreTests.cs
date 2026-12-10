using UASwitcher.Core;
using Xunit;

namespace UASwitcher.Tests;

public sealed class CoreTests
{
    [Fact]
    public void ConvertsTheSpecifiedPhraseEnglishToUkrainian()
        => Assert.Equal("привіт друже мій", LayoutMapper.Convert("ghbdsn lhe;t vsq", true));

    [Fact]
    public void ConvertsTheSpecifiedPhraseWithCommaEnglishToUkrainian()
        => Assert.Equal("привіт, друже мій", LayoutMapper.Convert("ghbdsn? lhe;t vsq", true));

    [Fact]
    public void ConvertsTheSpecifiedPhraseUkrainianToEnglish()
        => Assert.Equal("ghbdsn lhe;t vsq", LayoutMapper.Convert("привіт друже мій", false));

    [Theory]
    [InlineData("?", ",")]
    [InlineData("/", ".")]
    [InlineData(":", "Ж")]
    [InlineData(";", "ж")]
    public void MapsPunctuation(string source, string expected)
        => Assert.Equal(expected, LayoutMapper.Convert(source, true));

    [Theory]
    [InlineData("ghbdtn", 0x0409)]
    [InlineData("cgfcb,j", 0x0409)]
    [InlineData("привет", 0x0422)]
    [InlineData("как дела", 0x0422)]
    public void DetectsHighConfidenceRussian(string text, int layout)
        => Assert.True(RussianGuard.IsStrongRussian(text, layout));

    [Theory]
    [InlineData("привіт друже")]
    [InlineData("Він говорить українською")]
    public void DoesNotFlagValidUkrainianText(string text)
        => Assert.False(RussianGuard.IsStrongRussian(text, 0x0422));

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
        var matcher = new DictionaryMatcher(new[] { "привіт" }, new[] { "hello" });
        Assert.True(matcher.ShouldConvert("ghbdsn", true, out var converted));
        Assert.Equal("привіт", converted);
        Assert.False(matcher.ShouldConvert("hello", true, out _));
    }

    [Theory]
    [InlineData("lhe;t", true, "друже")]
    [InlineData("k.,k.", true, "люблю")]
    [InlineData("руддщ", false, "hello")]
    public void NgramFallbackConvertsInflectedAndPunctuationEmbeddedWords(string input, bool fromEn, string expected)
    {
        var matcher = new DictionaryMatcher();
        Assert.True(matcher.ShouldConvert(input, fromEn, out var converted));
        Assert.Equal(expected, converted);
    }

    [Fact]
    public void CustomQuickReplacementIsAppliedBeforeDictionaryFallback()
    {
        var root = Path.Combine(Path.GetTempPath(), "UASwitcher-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        using var brain = new BrainStore(Path.Combine(root, "brain.db"));
        AppSettingsTransfer.SaveQuickReplacement(brain, "ццц", "сквира");
        var result = new CorrectionEngine(brain, new DictionaryMatcher()).Evaluate("ццц", 0x0422);
        Assert.Equal("REPLACE", result.Action);
        Assert.Equal("сквира", result.Text);
        Assert.Equal("USER_QUICK_REPLACE", result.Source);
    }

    [Fact]
    public void ProfileBackupRestoresSettingsAndCustomReplacementsWithoutApiSecret()
    {
        var root = Path.Combine(Path.GetTempPath(), "UASwitcher-backup-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var sourceSettings = Path.Combine(root, "source-settings.json");
        var targetSettings = Path.Combine(root, "target-settings.json");
        var backup = Path.Combine(root, "profile.uaswitcher.json");
        var settings = new UserSettings { Language = "en", AutoCorrectionEnabled = false, CloudAiEnabled = true, CloudDataConsent = true };
        settings.SetGeminiApiKey("test-secret");
        settings.Save(sourceSettings);
        using (var sourceBrain = new BrainStore(Path.Combine(root, "source.db")))
        {
            AppSettingsTransfer.SaveQuickReplacement(sourceBrain, "ццц", "сквира");
            AppSettingsTransfer.Export(sourceSettings, sourceBrain, backup);
        }
        using (var targetBrain = new BrainStore(Path.Combine(root, "target.db")))
        {
            AppSettingsTransfer.Import(targetSettings, targetBrain, backup);
            var restored = UserSettings.Load(targetSettings);
            Assert.Equal("en", restored.Language);
            Assert.False(restored.AutoCorrectionEnabled);
            Assert.Empty(restored.GeminiApiKeyProtected);
            Assert.Contains(targetBrain.LoadQuickReplacements(), x => x.RawToken == "ццц" && x.CorrectedText == "сквира");
        }
    }

    [Theory]
    [InlineData("кув", false, "red")]
    [InlineData("идфсл", false, "black")]
    public void ConvertsUkrainianLayoutToEnglishPhraseWords(string input, bool fromEn, string expected)
    {
        var matcher = DictionaryMatcher.LoadBundled(Path.Combine(AppContext.BaseDirectory));
        Assert.True(matcher.ShouldConvert(input, fromEn, out var converted));
        Assert.Equal(expected, converted);
    }

    [Fact]
    public void CanMapToKnownTargetResolvesAmbiguousPreviousWordDuringPhraseBackfill()
    {
        var root = Path.Combine(Path.GetTempPath(), "UASwitcher-backfill-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        using var brain = new BrainStore(Path.Combine(root, "brain.db"));
        var matcher = new DictionaryMatcher(new[] { "дув" }, new[] { "led", "light" });
        var engine = new CorrectionEngine(brain, matcher);
        Assert.True(engine.CanMapToKnownTarget("дув", 0x0422, "EN", out var converted));
        Assert.Equal("led", converted);
    }

    [Theory]
    [InlineData("ghbd", 0x0409, "прив", "UK")]
    [InlineData("lhe;", 0x0409, "друж", "UK")]
    [InlineData("рудд", 0x0422, "hell", "EN")]
    [InlineData("идфс", 0x0422, "blac", "EN")]
    [InlineData("дшпр", 0x0422, "ligh", "EN")]
    public void ConvertsFromFirstLettersMidWordUsingBundledDictionary(
        string buffer, int layoutId, string expectedText, string expectedTarget)
    {
        var root = Path.Combine(Path.GetTempPath(), "UASwitcher-midword-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        using var brain = new BrainStore(Path.Combine(root, "brain.db"));
        var matcher = DictionaryMatcher.LoadBundled(Path.Combine(AppContext.BaseDirectory));
        var engine = new CorrectionEngine(brain, matcher);
        var result = engine.EvaluateMidWord(buffer, layoutId);
        Assert.Equal("REPLACE", result.Action);
        Assert.Equal(expectedText, result.Text);
        Assert.Equal(expectedTarget, result.TargetLayout);
    }

    [Theory]
    [InlineData("github", 0x0409)]
    [InlineData("google.com", 0x0409)]
    [InlineData("frined", 0x0409)]
    [InlineData("кув", 0x0422)]
    [InlineData("кувати", 0x0422)]
    public void MidWordEngineDoesNotFalseTriggerValidOrAmbiguousWords(string buffer, int layoutId)
    {
        var root = Path.Combine(Path.GetTempPath(), "UASwitcher-nomidword-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        using var brain = new BrainStore(Path.Combine(root, "brain.db"));
        var matcher = DictionaryMatcher.LoadBundled(Path.Combine(AppContext.BaseDirectory));
        var engine = new CorrectionEngine(brain, matcher);
        var result = engine.EvaluateMidWord(buffer, layoutId);
        Assert.Equal("KEEP", result.Action);
    }

    [Fact]
    public void CorrectionEngineConvertsUkrainianWordsWithDotMappedAsYu()
    {
        var root = Path.Combine(Path.GetTempPath(), "UASwitcher-yudot-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        using var brain = new BrainStore(Path.Combine(root, "brain.db"));
        var matcher = DictionaryMatcher.LoadBundled(Path.Combine(AppContext.BaseDirectory));
        var engine = new CorrectionEngine(brain, matcher);

        var ljublju = engine.Evaluate("k.,k.", 0x0409);
        Assert.Equal("REPLACE", ljublju.Action);
        Assert.Equal("люблю", ljublju.Text);

        var domain = engine.Evaluate("foo.bar", 0x0409);
        Assert.Equal("KEEP", domain.Action);
    }

    [Theory]
    [InlineData("ujgfr", true, "гопак")]
    [InlineData("rfhnrf", true, "картка")]
    [InlineData("ujgdr", true, "гопвк")]
    [InlineData("rfhnjrf", true, "картока")]
    [InlineData("pfkfqrfd", true, "залайкав")]
    public void ConvertsOutOfVocabularyAndTypoWordsByCharacterLm(string input, bool fromEn, string expected)
    {
        var matcher = DictionaryMatcher.LoadBundled(Path.Combine(AppContext.BaseDirectory));
        Assert.True(NgramScorer.ShouldConvertByNgrams(input, fromEn, out var converted));
        Assert.Equal(expected, converted);
        Assert.True(matcher.ShouldConvert(input, fromEn, out var matchConv));
        Assert.Equal(expected, matchConv);
    }

    [Theory]
    [InlineData("ujgf", true, "гопа")]
    [InlineData("rfhn", true, "карт")]
    [InlineData("pfkf", true, "зала")]
    public void ConvertsMidWordOutOfVocabularyPrefixByCharacterLm(string prefix, bool fromEn, string expected)
    {
        Assert.True(NgramScorer.ShouldConvertPrefixByLm(prefix, fromEn, out var converted));
        Assert.Equal(expected, converted);
    }

    [Theory]
    [InlineData("monobank", true)]
    [InlineData("deepseek", true)]
    [InlineData("tailwind", true)]
    [InlineData("ukrposhta", true)]
    public void DoesNotFalseConvertRealBrandNamesInLm(string input, bool fromEn)
        => Assert.False(NgramScorer.ShouldConvertByNgrams(input, fromEn, out _));

    [Theory]
    [InlineData(0x0409, "EN")]
    [InlineData(0x0809, "EN")]
    [InlineData(0x1009, "EN")]
    [InlineData(0x0422, "UK")]
    [InlineData(0x0419, "RU")]
    public void NormalizesWindowsLayoutVariantsByPrimaryLanguage(int layoutId, string expectedFamily)
        => Assert.Equal(expectedFamily, LayoutMapper.GetLayoutFamily(layoutId));

    [Theory]
    [InlineData("ghbdsn", 0x0809, "привіт", "UK")]
    [InlineData("ghbdsn", 0x0409, "привіт", "UK")]
    public void ConvertsStandardAndRegionalEnglishLayoutsToUkrainian(string input, int layoutId, string expectedText, string expectedTarget)
    {
        var root = Path.Combine(Path.GetTempPath(), "UASwitcher-langvar-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        using var brain = new BrainStore(Path.Combine(root, "brain.db"));
        var matcher = DictionaryMatcher.LoadBundled(Path.Combine(AppContext.BaseDirectory));
        var engine = new CorrectionEngine(brain, matcher);
        var result = engine.Evaluate(input, layoutId);
        Assert.Equal("REPLACE", result.Action);
        Assert.Equal(expectedText, result.Text);
        Assert.Equal(expectedTarget, result.TargetLayout);
    }

    [Fact]
    public void EnqueueUpsertUpdatesInMemoryCacheImmediatelyWithoutBlocking()
    {
        var root = Path.Combine(Path.GetTempPath(), "UASwitcher-asyncbrain-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        using var brain = new BrainStore(Path.Combine(root, "brain.db"));
        brain.EnqueueUpsert(new BrainRule("ghbdsn", "EN", "UK", "привіт", "REPLACE", 1, "MIDWORD_PREFIX", false));
        var cached = brain.Find("ghbdsn", "EN", "UK");
        Assert.NotNull(cached);
        Assert.Equal("привіт", cached!.CorrectedText);
    }

    [Fact]
    public void AllWin32PInvokeSignaturesMarshalCleanlyOnWindows()
    {
        if (!OperatingSystem.IsWindows()) return;
        System.Runtime.InteropServices.Marshal.PrelinkAll(typeof(UASwitcher.Native.Win32Keyboard));
        System.Runtime.InteropServices.Marshal.PrelinkAll(typeof(UASwitcher.Native.Win32Input));
        System.Runtime.InteropServices.Marshal.PrelinkAll(typeof(PrivacyGuard));
        System.Runtime.InteropServices.Marshal.PrelinkAll(typeof(MouseHook));
    }
}
