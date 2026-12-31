using REModManager.Core.Mods;

namespace REModManager.Core.Tests;

public sealed class IniDocumentTests
{
    [Fact]
    public void ParsesBooleansNumbersAndTextAcrossSections()
    {
        var ini = """
            ; comment with ignored = 123
            # another comment = true
            [General]
            enabled = true
            port = 7766
            scale = 1.25
            title = "a;b" ; inline note
            mode = auto
            empty = ; keep spacing
            special = NaN
            """;

        var entries = IniDocument.ParseEntries(ini);

        Assert.Collection(entries,
            e => Assert.Equal((IniValueKind.Boolean, "enabled", "true"), (e.Kind, e.Key, e.Value)),
            e => Assert.Equal((IniValueKind.Number, "port", "7766"), (e.Kind, e.Key, e.Value)),
            e => Assert.Equal((IniValueKind.Number, "scale", "1.25"), (e.Kind, e.Key, e.Value)),
            e => Assert.Equal((IniValueKind.Text, "title", "\"a;b\""), (e.Kind, e.Key, e.Value)),
            e => Assert.Equal((IniValueKind.Text, "mode", "auto"), (e.Kind, e.Key, e.Value)),
            e => Assert.Equal((IniValueKind.Text, "empty", string.Empty), (e.Kind, e.Key, e.Value)),
            e => Assert.Equal((IniValueKind.Text, "special", "NaN"), (e.Kind, e.Key, e.Value)));
    }

    [Fact]
    public void AppliesTypedChangesWhilePreservingCommentsAndLineEndings()
    {
        const string ini =
            "; header\r\n" +
            "[General]\r\n" +
            "enabled = FALSE ; flag\r\n" +
            "port = 7766 ; web\r\n" +
            "title = \"old;value\" ; note\r\n" +
            "empty = ; note\r\n" +
            "keep = unchanged\r\n";

        var entries = IniDocument.ParseEntries(ini);
        var updated = IniDocument.ApplyChanges(ini, new Dictionary<int, string>
        {
            [entries[0].LineIndex] = "true",
            [entries[1].LineIndex] = "8080",
            [entries[2].LineIndex] = "\"new;value\"",
            [entries[3].LineIndex] = "filled",
        });

        const string expected =
            "; header\r\n" +
            "[General]\r\n" +
            "enabled = TRUE ; flag\r\n" +
            "port = 8080 ; web\r\n" +
            "title = \"new;value\" ; note\r\n" +
            "empty = filled ; note\r\n" +
            "keep = unchanged\r\n";
        Assert.Equal(expected, updated);
    }

    [Fact]
    public void ValidatesNumbersRejectingNonFiniteAndText()
    {
        Assert.True(IniDocument.IsValidNumber("0"));
        Assert.True(IniDocument.IsValidNumber("-42"));
        Assert.True(IniDocument.IsValidNumber("3.14"));
        Assert.False(IniDocument.IsValidNumber(""));
        Assert.False(IniDocument.IsValidNumber("abc"));
        Assert.False(IniDocument.IsValidNumber("NaN"));
        Assert.False(IniDocument.IsValidNumber("Infinity"));
    }
}
