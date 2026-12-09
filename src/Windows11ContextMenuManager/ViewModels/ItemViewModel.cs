using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Notifications;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Windows11ContextMenuManager.Core;
using Windows11ContextMenuManager.Helpers;

namespace Windows11ContextMenuManager.ViewModels;

public partial class ItemViewModel : ObservableRecipient
{
    private readonly Extension? _packageExtension;
    private readonly BuiltInMenuItem? _builtInItem;
    private readonly Lazy<Task<Bitmap?>> _logo;

    [ObservableProperty]
    private bool _isEnabled;

    [ObservableProperty]
    private bool _isExpanded;

    public string Id { get; }

    public string DisplayName { get; }

    public string? FamilyName { get; }

    public bool HasFamilyName => !string.IsNullOrWhiteSpace(FamilyName);

    public string? ActionTitle { get; }

    public string? HeaderSuffix { get; }

    public bool HasHeaderSuffix => !string.IsNullOrWhiteSpace(HeaderSuffix);

    public string SecondaryText { get; }

    public IReadOnlyList<string> ContextMenuTypes { get; }

    public bool CanToggle { get; }

    public bool HasPackageActions { get; }

    public bool HasLogo { get; }

    public Task<Bitmap?> Logo => _logo.Value;

    public ItemViewModel(Extension info)
    {
        _packageExtension = info;
        Id = info.Id;
        DisplayName = info.Package.DisplayName;
        FamilyName = info.Package.FamilyName;
        ActionTitle = info.LocalizedTitle ?? info.ContextMenus.FirstOrDefault()?.Id;
        HeaderSuffix = ActionTitle;
        SecondaryText = FormatSecondaryText(info.ComServer.DisplayName, info.Package.FamilyName);
        ContextMenuTypes = info.ContextMenus
            .Select(x => x.Type)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x!)
            .ToArray();
        CanToggle = true;
        HasPackageActions = true;
        HasLogo = true;
        IsEnabled = GetIsEnabled();
        _logo = new Lazy<Task<Bitmap?>>(() => Task.Run(() => LoadLogo(info.Package.Logo)));
    }

    public ItemViewModel(BuiltInMenuItem item)
    {
        _builtInItem = item;
        Id = item.Id;
        DisplayName = item.DisplayName;
        ActionTitle = item.VerbId;
        SecondaryText = item.VerbId;
        ContextMenuTypes = item.Types;
        CanToggle = item.CanToggle;
        HasPackageActions = false;
        HasLogo = false;
        IsEnabled = GetIsEnabled();
        _logo = new Lazy<Task<Bitmap?>>(() => Task.FromResult<Bitmap?>(null));
    }

    public bool MatchesSearch(string search)
    {
        if (Contains(DisplayName) ||
            Contains(FamilyName) ||
            Contains(ActionTitle) ||
            Contains(SecondaryText) ||
            Contains(Id) ||
            ContextMenuTypes.Any(Contains))
        {
            return true;
        }

        if (_packageExtension is { } ext)
        {
            return Contains(ext.Package.InstallPath) ||
                   Contains(ext.ComServer.Id) ||
                   Contains(ext.ComServer.DisplayName) ||
                   Contains(ext.ComServer.Path) ||
                   ext.ContextMenus.Any(m => Contains(m.Id) || Contains(m.Type));
        }

        return false;

        bool Contains(string? val) => val?.Contains(search, StringComparison.OrdinalIgnoreCase) == true;
    }

    [RelayCommand]
    private void UpdateIsEnabled()
    {
        if (!CanToggle)
            return;

        Try.Run(() =>
        {
            ApplyEnabledState();

            Messenger.Send(new Notification(
                "Success",
                $"{DisplayName} context menu {(IsEnabled ? "enabled" : "disabled")}",
                NotificationType.Success));
        });
        IsEnabled = GetIsEnabled();
        Messenger.Send(new ItemEnabledChangedMessage());
    }

    [RelayCommand]
    private async Task CopyDisplayName(Visual sender)
    {
        await Copy(sender, DisplayName);
    }

    [RelayCommand]
    private async Task CopyFamilyName(Visual sender)
    {
        if (FamilyName is not null)
            await Copy(sender, FamilyName);
    }

    [RelayCommand]
    private void OpenFileLocation()
    {
        if (_packageExtension is { Package.InstallPath: var path })
            Start(path);
    }

    [RelayCommand]
    private void AppSettings()
    {
        if (HasPackageActions)
            Start("ms-settings:appsfeatures-app");
    }

    [RelayCommand]
    private void MicrosoftStore()
    {
        if (_packageExtension is { Package.FamilyName: var familyName })
            Start($"ms-windows-store://pdp?PFN={familyName}");
    }

    [RelayCommand]
    private async Task Uninstall()
    {
        if (_packageExtension is not { Package.FullName: var fullName })
            return;

        await Try.Run(async () =>
        {
            var info = new ProcessStartInfo
            {
                FileName = "powershell",
                UseShellExecute = true
            };
            info.ArgumentList.Add("-c");
            info.ArgumentList.Add($"Remove-AppxPackage {fullName} -Confirm");
            using var process = Process.Start(info);
            await (process?.WaitForExitAsync() ?? Task.CompletedTask);
            Messenger.Send(new ReloadMessage());
        });
    }

    private void ApplyEnabledState()
    {
        if (_builtInItem is { ShellVerbKeyPath: string verbKeyPath })
        {
            if (IsEnabled)
                BuiltInMenus.ShowVerb(verbKeyPath);
            else
                BuiltInMenus.HideVerb(verbKeyPath, Blocks.WriteScope);

            return;
        }

        if (IsEnabled)
            foreach (var blocks in Blocks.GetScopes())
                blocks.Remove(Id);
        else
            Blocks.GetScope(Blocks.WriteScope).Add(Id);
    }

    private bool GetIsEnabled()
    {
        if (_builtInItem is { ShellVerbKeyPath: string verbKeyPath })
            return !BuiltInMenus.IsVerbHidden(verbKeyPath);

        if (_builtInItem is not null)
            return true;

        return !Blocks.GetScopes().Any(x => x.Contains(Id));
    }

    private static Bitmap? LoadLogo(string logoPath)
    {
        try
        {
            return new Bitmap(logoPath);
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static string FormatSecondaryText(string? serverDisplayName, string? actionTitle)
    {
        var hasServer = !string.IsNullOrWhiteSpace(serverDisplayName);
        var hasAction = !string.IsNullOrWhiteSpace(actionTitle);

        if (hasServer && hasAction)
            return $"{serverDisplayName} ∣ {actionTitle}";
        if (hasAction)
            return actionTitle!;
        if (hasServer)
            return serverDisplayName!;
        return string.Empty;
    }

    private async Task Copy(Visual sender, string text)
    {
        if (TopLevel.GetTopLevel(sender)?.Clipboard is { } clipboard)
        {
            await clipboard.SetTextAsync(text);
            Messenger.Send(
                new Notification("Success", "Copied to clipboard", NotificationType.Success));
        }
    }

    private static void Start(string cmd)
    {
        Try.Run(() =>
        {
            using var _ = Process.Start(new ProcessStartInfo { FileName = cmd, UseShellExecute = true });
        });
    }
}
