using System.Globalization;
using System.Xml.Linq;
using EnvSecrets.Application.DTOs;
using EnvSecrets.Desktop.Localization;
using EnvSecrets.Domain.Enums;

namespace EnvSecrets.Desktop.Tests;

/// <summary>Localization coverage and readable audit sentences.</summary>
public class UiBehaviorTests
{
    /// <summary>Spanish and English resource files expose the same keys.</summary>
    [Fact]
    public void Resource_files_have_the_same_keys()
    {
        var root = FindRepositoryRoot();
        var english = LoadKeys(Path.Combine(root, "src", "EnvSecrets.Desktop", "Localization", "Messages.resx"));
        var spanish = LoadKeys(Path.Combine(root, "src", "EnvSecrets.Desktop", "Localization", "Messages.es-MX.resx"));
        Assert.Equal(english.OrderBy(key => key), spanish.OrderBy(key => key));
    }

    /// <summary>Both languages resolve navigation, secret types, and shortcuts.</summary>
    [Fact]
    public void Both_languages_resolve_shell_copy()
    {
        var localization = new LocalizationService();
        localization.SetLanguage("es-MX");
        Assert.Equal("Proyectos", localization.Translate("Nav.Projects"));
        Assert.Equal("Clave de API", localization.Translate("SecretType.ApiKey"));
        Assert.Contains("Ctrl+F", localization.Translate("Help.Shortcuts"), StringComparison.Ordinal);
        localization.SetLanguage("en-US");
        Assert.Equal("Projects", localization.Translate("Nav.Projects"));
        Assert.Equal("API key", localization.Translate("SecretType.ApiKey"));
        Assert.NotEqual("Nav.Projects", localization.Translate("Nav.Projects"));
    }

    /// <summary>Older English audit sentences become localized text and keep the name.</summary>
    [Fact]
    public void Legacy_audit_sentences_are_localized()
    {
        Loc.Current.SetLanguage("es-MX");
        var line = AuditText.Format(new AuditEntry(
            Guid.NewGuid(),
            Guid.NewGuid(),
            AuditedEntityType.Project,
            Guid.NewGuid(),
            AuditAction.ProjectCreated,
            "Created project Billing",
            DateTime.UtcNow));
        Assert.Contains("proyecto", line.Text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Billing", line.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("Created project", line.Text, StringComparison.Ordinal);
    }

    private static HashSet<string> LoadKeys(string path)
    {
        var document = XDocument.Load(path);
        return document.Root!.Elements("data").Select(element => element.Attribute("name")!.Value).ToHashSet();
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "EnvSecrets.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new DirectoryNotFoundException("Repository root was not found.");
    }
}
