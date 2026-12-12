using EnvSecrets.Domain.Common;
using EnvSecrets.Domain.Exceptions;
using EnvSecrets.Domain.Rules;

namespace EnvSecrets.Domain.Entities;

/// <summary>
/// A project that owns environments and configuration.
/// </summary>
public sealed class Project : Entity
{
    /// <summary>Display name.</summary>
    public string Name { get; private set; } = string.Empty;

    /// <summary>Optional description.</summary>
    public string Description { get; private set; } = string.Empty;

    /// <summary>Catalog key for the project icon.</summary>
    public string IconKey { get; private set; } = string.Empty;

    /// <summary>Catalog key for the project color.</summary>
    public string ColorKey { get; private set; } = string.Empty;

    /// <summary>Whether the project is marked as a favorite.</summary>
    public bool IsFavorite { get; private set; }

    /// <summary>Whether the project is archived.</summary>
    public bool IsArchived { get; private set; }

    private Project()
    {
    }

    /// <summary>Creates a project. Appearance keys are catalog identifiers, not visual objects.</summary>
    public static Project Create(string name, string? description, string iconKey, string colorKey)
    {
        return new Project
        {
            Name = NamingRules.RequireProjectName(name),
            Description = NamingRules.NormalizeDescription(description),
            IconKey = NamingRules.RequireIconKey(iconKey),
            ColorKey = NamingRules.RequireColorKey(colorKey)
        };
    }

    /// <summary>Renames the project.</summary>
    public void Rename(string name)
    {
        var renamed = NamingRules.RequireProjectName(name);
        if (renamed == Name)
        {
            return;
        }

        Name = renamed;
        MarkUpdated();
    }

    /// <summary>Updates the name and description together.</summary>
    public void UpdateDetails(string name, string? description)
    {
        var renamed = NamingRules.RequireProjectName(name);
        var described = NamingRules.NormalizeDescription(description);
        if (renamed == Name && described == Description)
        {
            return;
        }

        Name = renamed;
        Description = described;
        MarkUpdated();
    }

    /// <summary>Changes the icon catalog key.</summary>
    public void ChangeIcon(string iconKey)
    {
        var key = NamingRules.RequireIconKey(iconKey);
        if (key == IconKey)
        {
            return;
        }

        IconKey = key;
        MarkUpdated();
    }

    /// <summary>Changes the color catalog key.</summary>
    public void ChangeColor(string colorKey)
    {
        var key = NamingRules.RequireColorKey(colorKey);
        if (key == ColorKey)
        {
            return;
        }

        ColorKey = key;
        MarkUpdated();
    }

    /// <summary>Sets the favorite flag.</summary>
    public void SetFavorite(bool isFavorite)
    {
        if (IsFavorite == isFavorite)
        {
            return;
        }

        IsFavorite = isFavorite;
        MarkUpdated();
    }

    /// <summary>Archives the project.</summary>
    public void Archive()
    {
        if (IsArchived)
        {
            return;
        }

        IsArchived = true;
        MarkUpdated();
    }

    /// <summary>Restores an archived project.</summary>
    public void Restore()
    {
        if (!IsArchived)
        {
            return;
        }

        IsArchived = false;
        MarkUpdated();
    }
}
