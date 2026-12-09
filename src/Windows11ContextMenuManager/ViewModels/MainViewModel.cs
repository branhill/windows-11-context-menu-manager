using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Windows11ContextMenuManager.Core;
using Windows11ContextMenuManager.Helpers;

namespace Windows11ContextMenuManager.ViewModels;

public partial class MainViewModel : ObservableRecipient, IRecipient<ReloadMessage>, IRecipient<ItemEnabledChangedMessage>
{
    private readonly MenuSectionViewModel _appsSection = new("Applications");
    private readonly MenuSectionViewModel _builtInSection = new("System Built-in");

    [ObservableProperty]
    private string? _search;

    [ObservableProperty]
    private BlockScope? _scope = Blocks.WriteScope;

    [ObservableProperty]
    private long _loadElapsed;

    public MenuSectionViewModel[] Sections { get; }

    public bool IsEmpty => Sections.All(x => !x.HasItems);

    public BlockScopeItem[] Scopes { get; } = Blocks.GetScopes()
        .Select(x => new BlockScopeItem(x.Scope, x.Scope.ToString(), !x.IsReadOnly))
        .ToArray();

    [UnconditionalSuppressMessage("Trimming", "IL2026")]
    public MainViewModel()
    {
        Sections = [_appsSection, _builtInSection];
        Dispatcher.UIThread.InvokeAsync(() => LoadCommand.ExecuteAsync(null));
        IsActive = true;
    }

    [RelayCommand]
    private async Task Load()
    {
        var stopwatch = Stopwatch.StartNew();

        await Try.Run(async () =>
        {
            Blocks.LoadAll();
            var extensionsTask = Packages.GetExtensions();
            var builtInTask = Task.Run(BuiltInMenus.GetItems);

            var extensions = await extensionsTask;
            var builtInItems = await builtInTask;

            _appsSection.SetItems(extensions.Select(x => new ItemViewModel(x)).ToList(), Search);
            _builtInSection.SetItems(builtInItems.Select(x => new ItemViewModel(x)).ToList(), Search);
            OnPropertyChanged(nameof(IsEmpty));
        });

        stopwatch.Stop();
        LoadElapsed = stopwatch.ElapsedMilliseconds;
    }

    [RelayCommand]
    private void ExpandAll()
    {
        foreach (var section in Sections)
            section.SetAllItemsExpanded(true);
    }

    [RelayCommand]
    private void CollapseAll()
    {
        foreach (var section in Sections)
            section.SetAllItemsExpanded(false);
    }

    partial void OnSearchChanged(string? value)
    {
        ApplyFilters();
    }

    partial void OnScopeChanged(BlockScope? value)
    {
        if (value is { } val)
            Blocks.WriteScope = val;
    }

    public void Receive(ReloadMessage message)
    {
        Dispatcher.UIThread.InvokeAsync(() => LoadCommand.ExecuteAsync(null));
    }

    public void Receive(ItemEnabledChangedMessage message)
    {
        Dispatcher.UIThread.Post(ApplyFilters);
    }

    private void ApplyFilters()
    {
        foreach (var section in Sections)
            section.ApplyFilter(Search);
        OnPropertyChanged(nameof(IsEmpty));
    }
}

public record BlockScopeItem(
    BlockScope Value,
    string Name,
    bool IsEnabled);

public record ReloadMessage();

public record ItemEnabledChangedMessage();
