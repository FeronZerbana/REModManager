using Avalonia.Controls;
using REModManager.Core.Mods;

namespace REModManager.App.Views;

public sealed class ConfigBooleanItem(int lineIndex, string key, bool value)
{
    public int LineIndex { get; } = lineIndex;

    public string Key { get; } = key;

    public bool Value { get; set; } = value;
}

public sealed record ConfigSectionGroup(string Header, IReadOnlyList<ConfigBooleanItem> Entries);

public partial class ConfigWindow : Window
{
    private readonly string _filePath = string.Empty;
    private readonly string _originalContent = string.Empty;
    private readonly List<ConfigBooleanItem> _items = [];

    public ConfigWindow() => InitializeComponent();

    public ConfigWindow(string title, string filePath, Action<string>? openExternal = null) : this()
    {
        Title = title;
        _filePath = filePath;
        _originalContent = File.ReadAllText(filePath);
        var entries = IniBooleanDocument.ParseBooleans(_originalContent);

        var groups = new List<ConfigSectionGroup>();
        foreach (var group in entries.GroupBy(entry => entry.Section, StringComparer.OrdinalIgnoreCase))
        {
            var items = group.Select(entry => new ConfigBooleanItem(entry.LineIndex, entry.Key, entry.Value)).ToList();
            _items.AddRange(items);
            var header = string.IsNullOrWhiteSpace(group.Key) ? "[General]" : $"[{group.Key}]";
            groups.Add(new ConfigSectionGroup(header, items));
        }

        SectionsList.ItemsSource = groups;
        var hasEntries = _items.Count > 0;
        EntriesScroll.IsVisible = hasEntries;
        EmptyText.IsVisible = !hasEntries;
        SaveButton.IsEnabled = hasEntries;

        OpenExternalButton.IsVisible = openExternal is not null;
        OpenExternalButton.Click += (_, _) => openExternal?.Invoke(_filePath);
        CancelButton.Click += (_, _) => Close(false);
        SaveButton.Click += (_, _) => SaveAndClose();
    }

    private void SaveAndClose()
    {
        try
        {
            var changes = _items.ToDictionary(item => item.LineIndex, item => item.Value);
            var updated = IniBooleanDocument.ApplyBooleanChanges(_originalContent, changes);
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
