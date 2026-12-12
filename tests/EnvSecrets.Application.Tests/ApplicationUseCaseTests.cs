using System.Text.Json;
using EnvSecrets.Application.DTOs;
using EnvSecrets.Application.Exceptions;
using EnvSecrets.Application.Features;
using EnvSecrets.Application.ImportExport;
using EnvSecrets.Domain.Enums;

namespace EnvSecrets.Application.Tests;

public class ApplicationUseCaseTests
{
    private const string SampleJson = """
        {
          "Logging": { "LogLevel": { "Default": "Information", "Microsoft.AspNetCore": "Warning" } },
          "AllowedHosts": "*",
          "JWT_ISSUER": "https://example.local",
          "REPORT_MAX_RANGE_DAYS": "31",
          "ReportOptions": { "MaxRangeDays": 31 },
          "DATABASE_CONNECTION_STRING": "SYNTHETIC_VALUE",
          "RSA_PRIVATE_KEY": "",
          "FeatureFlags": [true, false]
        }
        """;

    [Fact]
    public async Task ProjectsAndEnvironments_EnforceFavoriteArchiveAndSingleDefault()
    {
        var clock = new FixedClock();
        var factory = new MemoryFactory();
        var projects = new ProjectService(factory, clock);
        var environments = new EnvironmentService(factory, clock);
        var id = await projects.CreateAsync("SIGEST API", "local", "folder-code", "blue", CancellationToken.None);
        await projects.SetFavoriteAsync(id, true, CancellationToken.None);
        var created = await environments.CreateAsync(id, EnvironmentTemplate.Basic, null, CancellationToken.None);
        await environments.UpdateAsync(created[1], "Production", null, "server", "red", true, CancellationToken.None);
        var duplicate = await Assert.ThrowsAsync<AppException>(() => environments.CreateAsync(id, EnvironmentTemplate.Custom, ["production"], CancellationToken.None));
        Assert.Equal("Environment.Name.Duplicate", duplicate.Code);
        var list = await environments.ListAsync(id, CancellationToken.None);
        Assert.Single(list, environment => environment.IsDefault);
        Assert.Equal("Production", Assert.Single(list, environment => environment.IsDefault).Name);
    }

    [Fact]
    public async Task Secret_IsNotStoredAsPlaintext_AndRestoreCreatesNewVersion()
    {
        var (secrets, factory, vault) = CreateSecrets();
        var environmentId = await SeedEnvironment(factory);
        var id = await secrets.CreateAsync(environmentId, "JWT_ISSUER", null, SecretType.Generic, JsonValueType.String, false, "https://example.local", CancellationToken.None);
        await using (var work = factory.Create())
        {
            var stored = await work.Secrets.FindAsync(id, CancellationToken.None);
            Assert.NotNull(stored);
            var plain = "https://example.local"u8.ToArray();
            Assert.NotEqual(plain, stored!.EncryptedValue);
        }

        await secrets.UpdateAsync(id, "JWT_ISSUER", null, SecretType.Generic, false, "https://example.test", true, CancellationToken.None);
        await secrets.RestoreAsync(id, 1, CancellationToken.None);
        var versions = await secrets.ListVersionsAsync(id, CancellationToken.None);
        Assert.Equal([1, 2, 3], versions.Select(version => version.VersionNumber).ToArray());
        Assert.Equal(SecretVersionChangeType.Restored, versions[^1].ChangeType);
        Assert.Equal("https://example.local", await secrets.RevealAsync(id, CancellationToken.None));
        vault.Lock();
        var locked = await Assert.ThrowsAsync<AppException>(() => secrets.RevealAsync(id, CancellationToken.None));
        Assert.Equal("Vault.Locked", locked.Code);
    }

    [Fact]
    public async Task ImportAndExport_PreserveTypes_AndKeepMissingValues()
    {
        var clock = new FixedClock();
        var factory = new MemoryFactory();
        var vault = new FakeVault();
        vault.UnlockForTests();
        var environmentId = await SeedEnvironment(factory);
        var import = new ConfigurationImportService(factory, clock, vault);
        var export = new ConfigurationExportService(factory, clock, vault);
        var preview = await import.PreviewAsync(environmentId, SampleJson, CancellationToken.None);
        Assert.Contains(preview, row => row.Path == "/ReportOptions/MaxRangeDays" && row.ValueType == JsonValueType.Number && row.Change == ImportChangeKind.Added);
        Assert.Contains(preview, row => row.Path == "/FeatureFlags" && row.Kind == ConfigurationNodeKind.Array);
        Assert.Contains(preview, row => row.Path == "/DATABASE_CONNECTION_STRING" && row.IsSensitive && row.NewDisplay is null);
        Assert.DoesNotContain(preview, row => (row.NewDisplay ?? row.CurrentDisplay)?.Contains("SYNTHETIC_VALUE", StringComparison.Ordinal) == true);

        var selected = preview.Where(row => row.Change == ImportChangeKind.Added).Select(row => row.Path).ToArray();
        await import.ApplyAsync(environmentId, SampleJson, new ImportApplyRequest(selected, false, false, null), CancellationToken.None);
        var second = SampleJson.Replace("\"AllowedHosts\": \"*\"", "\"AllowedHosts\": \"example\"", StringComparison.Ordinal);
        var diff = await import.PreviewAsync(environmentId, second, CancellationToken.None);
        Assert.Contains(diff, row => row.Path == "/AllowedHosts" && row.Change == ImportChangeKind.Modified);
        Assert.Contains(diff, row => row.Path == "/JWT_ISSUER" && row.Change == ImportChangeKind.Unchanged);
        var rejected = await Assert.ThrowsAsync<AppException>(() => import.ApplyAsync(environmentId, "{}", new ImportApplyRequest([], true, false, null), CancellationToken.None));
        Assert.Equal("Configuration.Sync.ConfirmationRequired", rejected.Code);

        var sanitized = await export.ExportJsonAsync(environmentId, includeSecrets: false, confirmed: false, null, CancellationToken.None);
        using var document = JsonDocument.Parse(sanitized);
        Assert.Equal("Information", document.RootElement.GetProperty("Logging").GetProperty("LogLevel").GetProperty("Default").GetString());
        Assert.Equal(31, document.RootElement.GetProperty("ReportOptions").GetProperty("MaxRangeDays").GetInt32());
        Assert.True(document.RootElement.GetProperty("FeatureFlags")[0].GetBoolean());
        Assert.Equal(string.Empty, document.RootElement.GetProperty("DATABASE_CONNECTION_STRING").GetString());
        Assert.DoesNotContain("SYNTHETIC_VALUE", sanitized, StringComparison.Ordinal);

        var real = await export.ExportJsonAsync(environmentId, includeSecrets: true, confirmed: true, null, CancellationToken.None);
        Assert.Contains("SYNTHETIC_VALUE", real, StringComparison.Ordinal);
        await using var work = factory.Create();
        var audits = await work.Audit.ListRecentAsync(20, CancellationToken.None);
        Assert.DoesNotContain(audits, audit => audit.Description.Contains("SYNTHETIC_VALUE", StringComparison.Ordinal));
    }

    [Fact]
    public void DotEnv_ParsesQuotesDuplicatesAndEquals()
    {
        var entries = DotEnvCodec.Parse("\n# comment\nNAME=one\nNAME=\"two=parts\"\nEMPTY=\nQUOTE='a b'\n");
        Assert.Equal("two=parts", Assert.Single(entries, entry => entry.Key == "NAME").Value);
        Assert.True(entries.Single(entry => entry.Key == "NAME").Duplicate);
        Assert.Equal(string.Empty, entries.Single(entry => entry.Key == "EMPTY").Value);
        Assert.Equal("a b", entries.Single(entry => entry.Key == "QUOTE").Value);
        var written = DotEnvCodec.Write([new KeyValuePair<string, string>("NAME", "two=parts")]);
        Assert.Equal("NAME=two=parts\n", written);
    }

    [Fact]
    public async Task AuditSearch_DoesNotReturnSecretValues()
    {
        var (secrets, _, _) = CreateSecrets();
        var environmentId = await SeedEnvironment(new MemoryFactory());
        _ = environmentId;
        var factory = new MemoryFactory();
        environmentId = await SeedEnvironment(factory);
        secrets = new SecretService(factory, new FixedClock(), Unlocked());
        var id = await secrets.CreateAsync(environmentId, "DATABASE_CONNECTION_STRING", "primary", SecretType.ConnectionString, JsonValueType.String, true, "SYNTHETIC_VALUE", CancellationToken.None);
        var found = await secrets.SearchAsync("connection", CancellationToken.None);
        var match = Assert.Single(found);
        Assert.Equal(id, match.Id);
        Assert.DoesNotContain("SYNTHETIC_VALUE", match.Description, StringComparison.Ordinal);
        var tree = await secrets.GetTreeAsync(environmentId, CancellationToken.None);
        Assert.Equal("DATABASE_CONNECTION_STRING", tree[0].Name);
    }

    private static (SecretService Secrets, MemoryFactory Factory, FakeVault Vault) CreateSecrets()
    {
        var factory = new MemoryFactory();
        var vault = Unlocked();
        return (new SecretService(factory, new FixedClock(), vault), factory, vault);
    }

    private static FakeVault Unlocked()
    {
        var vault = new FakeVault();
        vault.UnlockForTests();
        return vault;
    }

    private static async Task<Guid> SeedEnvironment(MemoryFactory factory)
    {
        var projects = new ProjectService(factory, new FixedClock());
        var environments = new EnvironmentService(factory, new FixedClock());
        var projectId = await projects.CreateAsync("SIGEST API", null, "folder", "blue", CancellationToken.None);
        var ids = await environments.CreateAsync(projectId, EnvironmentTemplate.Basic, null, CancellationToken.None);
        return ids[0];
    }
}
