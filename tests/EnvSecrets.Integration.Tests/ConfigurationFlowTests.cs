using System.Text.Json;
using EnvSecrets.Application.DTOs;
using EnvSecrets.Application.Features;
using EnvSecrets.Domain.Enums;
using EnvSecrets.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace EnvSecrets.Integration.Tests;

public class ConfigurationFlowTests
{
    [Fact]
    public async Task JsonAndDotEnv_RoundTrip_AndHistorySurvivesReopen()
    {
        var root = Path.Combine(Path.GetTempPath(), "envsecrets-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var database = Path.Combine(root, "vault.db");
        const string json = """
            {
              "Logging": { "LogLevel": { "Default": "Information" } },
              "AllowedHosts": "*",
              "ReportOptions": { "MaxRangeDays": 31, "Enabled": true, "Note": null },
              "Tags": ["a", "b"],
              "DATABASE_CONNECTION_STRING": "SYNTHETIC_VALUE"
            }
            """;

        Guid environmentId;
        Guid secretId;
        await using (var provider = await Host(database))
        {
            await provider.GetRequiredService<VaultService>().CreateAsync("correct-horse-battery", CancellationToken.None);
            var projectId = await provider.GetRequiredService<ProjectService>().CreateAsync("SIGEST API", null, "folder-code", "blue", CancellationToken.None);
            environmentId = (await provider.GetRequiredService<EnvironmentService>().CreateAsync(projectId, EnvironmentTemplate.Complete, null, CancellationToken.None))[0];
            var import = provider.GetRequiredService<ConfigurationImportService>();
            var preview = await import.PreviewAsync(environmentId, json, CancellationToken.None);
            await import.ApplyAsync(environmentId, json, new ImportApplyRequest(preview.Select(row => row.Path).ToArray(), false, false, null), CancellationToken.None);
            var exported = await provider.GetRequiredService<ConfigurationExportService>().ExportJsonAsync(environmentId, true, true, null, CancellationToken.None);
            using var document = JsonDocument.Parse(exported);
            Assert.Equal(31, document.RootElement.GetProperty("ReportOptions").GetProperty("MaxRangeDays").GetInt32());
            Assert.True(document.RootElement.GetProperty("ReportOptions").GetProperty("Enabled").GetBoolean());
            Assert.Equal(JsonValueKind.Null, document.RootElement.GetProperty("ReportOptions").GetProperty("Note").ValueKind);
            Assert.Equal("b", document.RootElement.GetProperty("Tags")[1].GetString());
            Assert.Equal("SYNTHETIC_VALUE", document.RootElement.GetProperty("DATABASE_CONNECTION_STRING").GetString());

            var dotenv = "API_TOKEN=\"abc=def\"\nEMPTY=\n# note\n";
            var parsed = Application.ImportExport.DotEnvCodec.Parse(dotenv);
            await import.ApplyDotEnvAsync(environmentId, dotenv, new ImportApplyRequest(parsed.Select(entry => "/" + entry.Key).ToArray(), false, false, null), CancellationToken.None);
            var secrets = provider.GetRequiredService<SecretService>();
            var tree = await secrets.GetTreeAsync(environmentId, CancellationToken.None);
            var token = Find(tree, "API_TOKEN");
            secretId = token.SecretId!.Value;
            Assert.Equal("abc=def", await secrets.RevealAsync(secretId, CancellationToken.None));
            await secrets.UpdateAsync(secretId, "API_TOKEN", null, SecretType.AccessToken, true, "rotated", true, CancellationToken.None);
        }

        await using (var reopened = await Host(database))
        {
            await reopened.GetRequiredService<VaultService>().UnlockAsync("correct-horse-battery", CancellationToken.None);
            var secrets = reopened.GetRequiredService<SecretService>();
            Assert.Equal("rotated", await secrets.RevealAsync(secretId, CancellationToken.None));
            var versions = await secrets.ListVersionsAsync(secretId, CancellationToken.None);
            Assert.Equal(2, versions.Count);
            await secrets.RestoreAsync(secretId, 1, CancellationToken.None);
            Assert.Equal("abc=def", await secrets.RevealAsync(secretId, CancellationToken.None));
            Assert.Equal(3, (await secrets.ListVersionsAsync(secretId, CancellationToken.None)).Count);
            var audits = await reopened.GetRequiredService<InsightService>().ListAuditAsync(50, CancellationToken.None);
            Assert.DoesNotContain(audits, audit => audit.Description.Contains("SYNTHETIC_VALUE", StringComparison.Ordinal) || audit.Description.Contains("rotated", StringComparison.Ordinal) || audit.Description.Contains("abc=def", StringComparison.Ordinal));
        }
    }

    private static ConfigurationTreeNode Find(IEnumerable<ConfigurationTreeNode> nodes, string name)
    {
        foreach (var node in nodes)
        {
            if (node.Name == name)
            {
                return node;
            }

            var child = Find(node.Children, name);
            if (child.Name == name && child.Id != Guid.Empty)
            {
                return child;
            }
        }

        return new ConfigurationTreeNode { Id = Guid.Empty, Name = string.Empty, Path = string.Empty };
    }

    private static async Task<ServiceProvider> Host(string database)
    {
        var services = new ServiceCollection();
        services.AddEnvSecretsInfrastructure(database);
        services.AddSingleton<ProjectService>();
        services.AddSingleton<EnvironmentService>();
        services.AddSingleton<SecretService>();
        services.AddSingleton<VaultService>();
        services.AddSingleton<ConfigurationImportService>();
        services.AddSingleton<ConfigurationExportService>();
        services.AddSingleton<InsightService>();
        var provider = services.BuildServiceProvider();
        await provider.InitializeDatabaseAsync(CancellationToken.None);
        return provider;
    }
}
