using EnvSecrets.Domain.Common;
using EnvSecrets.Domain.Exceptions;
using EnvSecrets.Domain.Rules;

namespace EnvSecrets.Domain.Entities;

/// <summary>
/// An environment that belongs to one project, such as Development or Production.
/// Uniqueness of the name and the single default flag are enforced by the application with the repository.
/// </summary>
public sealed class ProjectEnvironment : Entity
{
    /// <summary>Owning project.</summary>
    public Guid ProjectId { get; private set; }

    /// <summary>Display name, unique within the project ignoring case.</summary>
    public string Name { get; private set; } = string.Empty;

    /// <summary>Optional description.</summary>
    public string Description { get; private set; } = string.Empty;

    /// <summary>Catalog key for the environment icon.</summary>
    public string IconKey { get; private set; } = string.Empty;

    /// <summary>Catalog key for the environment color.</summary>
    public string ColorKey { get; private set; } = string.Empty;

    /// <summary>Whether this is the project's default environment.</summary>
    public bool IsDefault { get; private set; }

    /// <summary>Whether the environment is archived.</summary>
    public bool IsArchived { get; private set; }

    private ProjectEnvironment()
    {
    }

    /// <summary>Creates an environment for a project.</summary>
    public static ProjectEnvironment Create(
        Guid projectId,
        string name,
        string? description,
        string iconKey,
        string colorKey,
        bool isDefault)
    {
        if (projectId == Guid.Empty)
        {
            throw new DomainException("Environment.Project.Required");
        }

        return new ProjectEnvironment
        {
            ProjectId = projectId,
            Name = NamingRules.RequireEnvironmentName(name),
            Description = NamingRules.NormalizeDescription(description),
            IconKey = NamingRules.RequireIconKey(iconKey),
            ColorKey = NamingRules.RequireColorKey(colorKey),
            IsDefault = isDefault
        };
    }

    /// <summary>Renames the environment. The application must still reject duplicates.</summary>
    public void Rename(string name)
    {
        var renamed = NamingRules.RequireEnvironmentName(name);
        if (renamed == Name)
        {
            return;
        }

        Name = renamed;
        MarkUpdated();
    }

    /// <summary>Updates the name and description.</summary>
    public void UpdateDetails(string name, string? description)
    {
        var renamed = NamingRules.RequireEnvironmentName(name);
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

    /// <summary>Marks this environment as the default. The application clears the previous default.</summary>
    public void SetDefault()
    {
        if (IsDefault)
        {
            return;
        }

        IsDefault = true;
        MarkUpdated();
    }

    /// <summary>Clears the default flag.</summary>
    public void ClearDefault()
    {
        if (!IsDefault)
        {
            return;
        }

        IsDefault = false;
        MarkUpdated();
    }

    /// <summary>Archives the environment.</summary>
    public void Archive()
    {
        if (IsArchived)
        {
            return;
        }

        IsArchived = true;
        MarkUpdated();
    }

    /// <summary>Restores an archived environment.</summary>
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
