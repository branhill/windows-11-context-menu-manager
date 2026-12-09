using Microsoft.Win32;

namespace Windows11ContextMenuManager.Core;

public static class BuiltInMenus
{
    private const string CommandStoreKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\CommandStore\shell";
    private const string ProgrammaticAccessOnlyValue = "ProgrammaticAccessOnly";

    private static readonly BuiltInDefinition[] Definitions =
    [
        new(
            Id: "2F788D0F-1317-441B-86D2-4725301BD49D",
            VerbId: "Windows.SendToMyPhone",
            ResourceString: "@ntshrui.dll,-5184",
            FallbackName: "Send to My Phone",
            DetectHive: RegistryHive.LocalMachine,
            DetectKeyPath: $@"{CommandStoreKey}\Windows.SendToMyPhone",
            Types: ["File: *"],
            ShellVerbKeyPath: null),
        new(
            Id: "9AD244DF-E071-4B65-B741-2A4C5F52BF32",
            VerbId: "Windows.ModernShareFlyout",
            ResourceString: "@ntshrui.dll,-5201",
            FallbackName: "Share with",
            DetectHive: RegistryHive.LocalMachine,
            DetectKeyPath: $@"{CommandStoreKey}\Windows.ModernShareFlyout",
            Types: ["File: *", "Directory"],
            ShellVerbKeyPath: null),
        new(
            Id: "B455F46E-E4AF-4035-B0A4-CF18D2F6F28E",
            VerbId: "pintohomefile",
            ResourceString: "@shell32.dll,-51608",
            FallbackName: "Add to Favorites",
            DetectHive: RegistryHive.ClassesRoot,
            DetectKeyPath: @"*\shell\pintohomefile",
            Types: ["File: *"],
            ShellVerbKeyPath: @"Software\Classes\*\shell\pintohomefile")
    ];

    public static IReadOnlyList<BuiltInMenuItem> GetItems()
    {
        var items = new List<BuiltInMenuItem>(Definitions.Length);
        foreach (var def in Definitions)
        {
            if (!KeyExists(def.DetectHive, def.DetectKeyPath))
                continue;

            var displayName = ShellResources.LoadIndirectString(def.ResourceString) ?? def.FallbackName;
            items.Add(new BuiltInMenuItem(def.Id, displayName, def.VerbId, def.Types, def.ShellVerbKeyPath));
        }

        return items;
    }

    public static bool IsVerbHidden(string verbKeyPath)
    {
        foreach (var scope in GetScopes())
        {
            if (IsVerbHiddenInScope(verbKeyPath, scope))
                return true;
        }

        return false;
    }

    public static void HideVerb(string verbKeyPath, BlockScope scope)
    {
        using var baseKey = RegistryKey.OpenBaseKey((RegistryHive)scope, RegistryView.Default);
        using var subKey = baseKey.OpenSubKey(verbKeyPath, true) ?? baseKey.CreateSubKey(verbKeyPath);
        subKey.SetValue(ProgrammaticAccessOnlyValue, "", RegistryValueKind.String);
    }

    public static void ShowVerb(string verbKeyPath)
    {
        foreach (var scope in GetScopes())
        {
            if (!IsVerbHiddenInScope(verbKeyPath, scope))
                continue;

            ShowVerbInScope(verbKeyPath, scope);
        }
    }

    private static bool IsVerbHiddenInScope(string verbKeyPath, BlockScope scope)
    {
        using var baseKey = RegistryKey.OpenBaseKey((RegistryHive)scope, RegistryView.Default);
        using var subKey = baseKey.OpenSubKey(verbKeyPath);
        return subKey?.GetValue(ProgrammaticAccessOnlyValue) is not null;
    }

    private static void ShowVerbInScope(string verbKeyPath, BlockScope scope)
    {
        using var baseKey = RegistryKey.OpenBaseKey((RegistryHive)scope, RegistryView.Default);

        bool shouldDeleteEmptyKey;
        using (var subKey = baseKey.OpenSubKey(verbKeyPath, true))
        {
            if (subKey is null)
                return;

            subKey.DeleteValue(ProgrammaticAccessOnlyValue, false);
            shouldDeleteEmptyKey = scope == BlockScope.User &&
                                   subKey.ValueCount == 0 &&
                                   subKey.SubKeyCount == 0;
        }

        if (shouldDeleteEmptyKey)
            DeleteEmptySubKey(baseKey, verbKeyPath);
    }

    private static void DeleteEmptySubKey(RegistryKey baseKey, string subKeyPath)
    {
        var separatorIndex = subKeyPath.LastIndexOf('\\');
        if (separatorIndex <= 0)
            return;

        var parentPath = subKeyPath[..separatorIndex];
        var keyName = subKeyPath[(separatorIndex + 1)..];
        using var parentKey = baseKey.OpenSubKey(parentPath, true);
        parentKey?.DeleteSubKey(keyName, false);
    }

    private static IEnumerable<BlockScope> GetScopes()
    {
        yield return BlockScope.User;
        yield return BlockScope.Machine;
    }

    private static bool KeyExists(RegistryHive hive, string subKeyPath)
    {
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Default);
            using var subKey = baseKey.OpenSubKey(subKeyPath);
            return subKey is not null;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private sealed record BuiltInDefinition(
        string Id,
        string VerbId,
        string ResourceString,
        string FallbackName,
        RegistryHive DetectHive,
        string DetectKeyPath,
        IReadOnlyList<string> Types,
        string? ShellVerbKeyPath);
}

public record BuiltInMenuItem(
    string Id,
    string DisplayName,
    string VerbId,
    IReadOnlyList<string> Types,
    string? ShellVerbKeyPath)
{
    public bool CanToggle => ShellVerbKeyPath is not null;
}
