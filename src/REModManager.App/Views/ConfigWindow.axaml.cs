using Avalonia.Controls;
using REModManager.Core.Mods;

namespace REModManager.App.Views;

public abstract class ConfigSettingItem(int lineIndex, string key)
{
    public int LineIndex { get; } = lineIndex;

    public string Key { get; } = key;

    public abstract string SerializedValue { get; }
}

public sealed class ConfigBooleanItem(int lineIndex, string key, bool value) : ConfigSettingItem(lineIndex, key)
{
    public bool Value { get; set; } = value;

    public override string SerializedValue => Value ? "true" : "false";
}

public sealed class ConfigNumberItem(int lineIndex, string key, string value) : ConfigSettingItem(lineIndex, key)
{
    private string _value = value;

    public string Value
    {
        get => _value;
        set => _value = value ?? string.Empty;
    }

    public override string SerializedValue => _value;
}

public sealed class ConfigTextItem(int lineIndex, string key, string value) : ConfigSettingItem(lineIndex, key)
{
    private string _value = value;

    public string Value
    {
        get => _value;
        set => _value = value ?? string.Empty;
    }

    public override string SerializedValue => _value;
}

public sealed record ConfigSectionGroup(string Header, IReadOnlyList<ConfigSettingItem> Entries);

public partial class ConfigWindow : Window
{
    private readonly string _filePath = string.Empty;
    private readonly string _originalContent = string.Empty;
    private readonly List<ConfigSettingItem> _items = [];
    private readonly List<ConfigSectionGroup> _allGroups = [];

    public ConfigWindow() => InitializeComponent();

    public ConfigWindow(string title, string filePath, Action<string>? openExternal = null) : this()
    {
        Title = title;
        _filePath = filePath;
        _originalContent = File.ReadAllText(filePath);
        var entries = IniDocument.ParseEntries(_originalContent);

        foreach (var group in entries.GroupBy(entry => entry.Section, StringComparer.OrdinalIgnoreCase))
        {
            var items = group.Select(CreateItem).ToList();
            _items.AddRange(items);
            var header = string.IsNullOrWhiteSpace(group.Key) ? "[General]" : $"[{group.Key}]";
            _allGroups.Add(new ConfigSectionGroup(header, items));
        }

        var hasEntries = _items.Count > 0;
        FilterBox.IsVisible = hasEntries;
        SaveButton.IsEnabled = hasEntries;
        FilterBox.TextChanged += (_, _) => ApplyFilter();
        ApplyFilter();

        OpenExternalButton.IsVisible = openExternal is not null;
        OpenExternalButton.Click += (_, _) => openExternal?.Invoke(_filePath);
        CancelButton.Click += (_, _) => Close(false);
        SaveButton.Click += (_, _) => SaveAndClose();
    }

    private static ConfigSettingItem CreateItem(IniEntry entry) => entry.Kind switch
    {
        IniValueKind.Boolean => new ConfigBooleanItem(entry.LineIndex, entry.Key, entry.Value.Equals("true", StringComparison.OrdinalIgnoreCase)),
        IniValueKind.Number => new ConfigNumberItem(entry.LineIndex, entry.Key, entry.Value),
        _ => new ConfigTextItem(entry.LineIndex, entry.Key, entry.Value),
    };

    private void ApplyFilter()
    {
        if (_items.Count == 0)
        {
            EntriesScroll.IsVisible = false;
            EmptyText.Text = "No editable settings were found in this file. Use Open externally to edit it.";
            EmptyText.IsVisible = true;
            return;
        }

        var query = (FilterBox.Text ?? string.Empty).Trim();
        var filtered = query.Length == 0
            ? _allGroups
            : _allGroups
                .Select(group => group.Header.Contains(query, StringComparison.OrdinalIgnoreCase)
                    ? group
                    : new ConfigSectionGroup(
                        group.Header,
                        group.Entries.Where(entry => entry.Key.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList()))
                .Where(group => group.Entries.Count > 0)
                .ToList();

        SectionsList.ItemsSource = filtered;
        var hasMatches = filtered.Count > 0;
        EntriesScroll.IsVisible = hasMatches;
        EmptyText.Text = "No settings match the filter.";
        EmptyText.IsVisible = !hasMatches;
    }

    private void SaveAndClose()
    {
        var invalid = _items.OfType<ConfigNumberItem>().FirstOrDefault(item => !IniDocument.IsValidNumber(item.Value));
        if (invalid is not null)
        {
            ErrorText.Text = $"Invalid number for \"{invalid.Key}\": \"{invalid.Value}\".";
            ErrorText.IsVisible = true;
            return;
        }

        ErrorText.IsVisible = false;
        try
        {
            var changes = _items.ToDictionary(item => item.LineIndex, item => item.SerializedValue);
            var updated = IniDocument.ApplyChanges(_originalContent, changes);
            File.WriteAllText(_filePath, updated);
            Close(true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            ErrorText.Text = exception.Message;
            ErrorText.IsVisible = true;
        }
    }
}
