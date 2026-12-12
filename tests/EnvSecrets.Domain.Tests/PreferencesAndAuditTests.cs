using EnvSecrets.Domain.Entities;
using EnvSecrets.Domain.Enums;
using EnvSecrets.Domain.Exceptions;

namespace EnvSecrets.Domain.Tests;

public class PreferencesAndAuditTests
{
    [Fact]
    public void Preferences_DefaultToSpanishAndHiddenSecrets()
    {
        var preferences = UserPreferences.CreateDefault();
        Assert.Equal(AppLanguage.EsMx, preferences.Language);
        Assert.Equal(ThemeMode.System, preferences.Theme);
        Assert.True(preferences.HideSecretValues);
        Assert.Equal(15, preferences.AutoLockMinutes);
    }

    [Fact]
    public void Preferences_RejectInvalidLockTimeout()
    {
        var preferences = UserPreferences.CreateDefault();
        var error = Assert.Throws<DomainException>(() => preferences.Apply(
            AppLanguage.EnUs,
            ThemeMode.Dark,
            "teal",
            FontSizeOption.Large,
            UiDensity.Compact,
            false,
            false,
            true,
            5000,
            true,
            30,
            true,
            "settings",
            true,
            "yyyy-MM-dd",
            "HH:mm",
            true));
        Assert.Equal("Preferences.AutoLock.Invalid", error.Code);
    }

    [Fact]
    public void Audit_StoresActionWithoutAcceptingEmptyDescription()
    {
        var error = Assert.Throws<DomainException>(() => AuditEvent.Create(
            Guid.NewGuid(),
            AuditedEntityType.Project,
            Guid.NewGuid(),
            AuditAction.ProjectCreated,
            "  ",
            null,
            DateTime.UnixEpoch));
        Assert.Equal("Audit.Description.Required", error.Code);
    }

    [Fact]
    public void Audit_IncludesImportAction()
    {
        var audit = AuditEvent.Create(
            Guid.NewGuid(),
            AuditedEntityType.Configuration,
            Guid.NewGuid(),
            AuditAction.ConfigurationImported,
            "Imported appsettings.json",
            null,
            DateTime.UnixEpoch);
        Assert.Equal(AuditAction.ConfigurationImported, audit.Action);
        Assert.DoesNotContain("password", audit.Description, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void VaultMetadata_RejectsWeakKdfMemory()
    {
        var error = Assert.Throws<DomainException>(() => VaultMetadata.Create(
            1024,
            3,
            1,
            new byte[16],
            new byte[32],
            new byte[12],
            new byte[16],
            new byte[32],
            new byte[12],
            new byte[16],
            [1],
            new byte[12],
            new byte[16]));
        Assert.Equal("Vault.Kdf.Invalid", error.Code);
    }

    [Fact]
    public void ConfigurationNode_ValueRequiresSecret()
    {
        var error = Assert.Throws<DomainException>(() => ConfigurationNode.CreateValue(
            Guid.NewGuid(),
            null,
            Guid.Empty,
            "Default",
            "/Default",
            0,
            JsonValueType.String));
        Assert.Equal("Secret.NotFound", error.Code);
    }
}
