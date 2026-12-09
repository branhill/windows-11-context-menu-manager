using CommunityToolkit.Mvvm.ComponentModel;

namespace Windows11ContextMenuManager.ViewModels;

public partial class MenuSectionViewModel : ObservableObject
{
    private List<ItemViewModel> _allItems = [];

    public string Title { get; }

    [ObservableProperty]
    private bool _isExpanded = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Count), nameof(HasItems))]
    private IReadOnlyList<ItemViewModel> _displayItems = [];

    public int Count => DisplayItems.Count;

    public bool HasItems => DisplayItems.Count > 0;

    public MenuSectionViewModel(string title)
    {
        Title = title;
    }

    public void SetItems(List<ItemViewModel> items, string? search)
    {
        _allItems = items;
        ApplyFilter(search);
    }

    public void ApplyFilter(string? search)
    {
        IEnumerable<ItemViewModel> query = _allItems
            .OrderByDescending(x => x.IsEnabled)
            .ThenBy(x => x.DisplayName);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.MatchesSearch(term));
        }

        DisplayItems = query.ToArray();
    }

    public void SetAllItemsExpanded(bool isExpanded)
    {
        if (isExpanded)
            IsExpanded = true;

        foreach (var item in _allItems)
            item.IsExpanded = isExpanded;
    }
}
