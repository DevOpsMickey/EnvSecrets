using Lucide.Avalonia;

namespace EnvSecrets.Desktop.Controls;

/// <summary>
/// Maps domain icon keys to Lucide icons. Domain stores the key, not a visual object.
/// </summary>
public static class IconMap
{
    /// <summary>Catalog entries shown in the project editor.</summary>
    public static IReadOnlyList<string> Keys { get; } =
    [
        "folder",
        "folder-code",
        "code",
        "database",
        "cloud",
        "server",
        "shield",
        "key-round",
        "terminal",
        "globe",
        "smartphone",
        "layers",
        "file-json",
        "git-branch"
    ];

    /// <summary>Returns the Lucide icon for a catalog key.</summary>
    public static LucideIconKind ToKind(string? key) => key switch
    {
        "folder-code" => LucideIconKind.FolderCode,
        "code" => LucideIconKind.Code,
        "database" => LucideIconKind.Database,
        "cloud" => LucideIconKind.Cloud,
        "server" => LucideIconKind.Server,
        "shield" => LucideIconKind.Shield,
        "key-round" => LucideIconKind.KeyRound,
        "terminal" => LucideIconKind.Terminal,
        "globe" => LucideIconKind.Globe,
        "smartphone" => LucideIconKind.Smartphone,
        "layers" => LucideIconKind.Layers,
        "file-json" => LucideIconKind.FileBraces,
        "git-branch" => LucideIconKind.GitBranch,
        "star" => LucideIconKind.Star,
        "clock" => LucideIconKind.Clock,
        "settings" => LucideIconKind.Settings,
        "lock" => LucideIconKind.Lock,
        "copy" => LucideIconKind.Copy,
        "file" => LucideIconKind.FileText,
        _ => LucideIconKind.Folder
    };
}

/// <summary>Project color catalog. Values are display colors, not domain state.</summary>
public static class ColorMap
{
    /// <summary>Selectable color keys.</summary>
    public static IReadOnlyList<string> Keys { get; } = ["blue", "teal", "slate", "green", "amber", "red"];

    /// <summary>Hex color for a catalog key. Values stay readable as tile backgrounds in both themes.</summary>
    public static string Hex(string? key) => key switch
    {
        "teal" => "#0F766E",
        "slate" => "#475569",
        "green" => "#15803D",
        "amber" => "#B45309",
        "red" => "#B91C1C",
        _ => "#2563EB"
    };

    /// <summary>Color that belongs with a navigation or catalog icon.</summary>
    public static string ForIcon(string? iconKey) => iconKey switch
    {
        "folder" or "folder-code" or "terminal" or "code" => "teal",
        "star" or "smartphone" => "amber",
        "clock" or "settings" or "file" or "file-json" => "slate",
        "server" or "database" or "git-branch" => "green",
        "shield" or "key-round" or "lock" => "red",
        _ => "blue"
    };
}
