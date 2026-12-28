using REModManager.Core.Mods;

namespace REModManager.Core.Tests;

public sealed class IniBooleanDocumentTests
{
    [Fact]
    public void ParsesStrictBooleansAcrossSectionsIgnoringCommentsAndNumbers()
    {
        var ini = """
            ; comment with enabled = true
            # another comment = false
            [General]
            enabled = true
            hot_reload = FALSE ; inline comment
            tuner_web_port = 7766
            flag_numeric = 1
            mode = auto
            array_val = [120,250,0.25]

            [Extra]
            Verbose = True
            """;

        var entries = IniBooleanDocument.ParseBooleans(ini);

        Assert.Collection(entries,
            first =>
            {
                Assert.Equal("General", first.Section);
                Assert.Equal("enabled", first.Key);
                Assert.True(first.Value);
            },
            second =>
            {
                Assert.Equal("General", second.Section);
                Assert.Equal("hot_reload", second.Key);
                Assert.False(second.Value);
            },
            third =>
            {
                Assert.Equal("Extra", third.Section);
                Assert.Equal("Verbose", third.Key);
                Assert.True(third.Value);
            });
    }

    [Fact]
    public void AppliesBooleanChangesWhilePreservingCommentsFormattingAndOtherKeys()
    {
        const string ini = "; header\r\n[General]\r\nenabled = true ; keep comment\r\ntuner_web_port = 7766\r\nhot_reload = FALSE\r\n";
        var entries = IniBooleanDocument.ParseBooleans(ini);

        var updated = IniBooleanDocument.ApplyBooleanChanges(ini, new Dictionary<int, bool>
        {
            [entries[0].LineIndex] = false,
            [entries[1].LineIndex] = true,
        });

        const string expected = "; header\r\n[General]\r\nenabled = false ; keep comment\r\ntuner_web_port = 7766\r\nhot_reload = TRUE\r\n";
        Assert.Equal(expected, updated);
    }

    [Fact]
    public void MergeIniPreservesUserValuesAndAppendsNewKeysAndSections()
    {
        const string userIni = """
            ; user comment
            [General]
            enabled = false
            tuner_web_port = 8888
            """;
        const string defaultIni = """
            [General]
            enabled = true
            tuner_web_port = 7766
            new_option = true

            [Audio]
            mute = false
            """;

        var merged = IniBooleanDocument.MergeIni(defaultIni, userIni);

        Assert.Contains("; user comment", merged);
        Assert.Contains("enabled = false", merged);
        Assert.Contains("tuner_web_port = 8888", merged);
        Assert.Contains("new_option = true", merged);
        Assert.Contains("[Audio]", merged);
        Assert.Contains("mute = false", merged);
    }
}
