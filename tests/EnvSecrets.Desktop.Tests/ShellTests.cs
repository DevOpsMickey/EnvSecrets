using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using EnvSecrets.Application.Abstractions;
using EnvSecrets.Application.Features;
using EnvSecrets.Desktop.Localization;
using EnvSecrets.Desktop.Services;
using EnvSecrets.Desktop.ViewModels;
using EnvSecrets.Desktop.Views;
using EnvSecrets.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

[assembly: AvaloniaTestApplication(typeof(EnvSecrets.Desktop.Tests.HeadlessApp))]

namespace EnvSecrets.Desktop.Tests;

/// <summary>Headless application builder.</summary>
public static class HeadlessApp
{
    /// <summary>Builds the desktop application without a window lifetime.</summary>
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions());
}

/// <summary>Shell, localization, and vault gate.</summary>
public class ShellTests
{
    /// <summary>Language changes apply to the same service.</summary>
    [AvaloniaFact]
    public void Language_switches_without_restart()
    {
        var localization = new LocalizationService();
        Assert.Equal("Proyectos", localization.Translate("Nav.Projects"));
        localization.SetLanguage("en-US");
        Assert.Equal("Projects", localization.Translate("Nav.Projects"));
        localization.SetLanguage("es-MX");
        Assert.Equal("Proyectos", localization.Translate("Nav.Projects"));
    }

    /// <summary>A failure code is translated and an ownerless confirm does not proceed.</summary>
    [AvaloniaFact]
    public async Task Dialogs_translate_codes_and_decline_without_owner()
    {
        var interaction = new UserInteraction(new LocalizationService());
        Assert.False(await interaction.ConfirmAsync("Delete"));
        Assert.Equal("La contraseña o la clave de recuperación no fue aceptada.", interaction.Describe(new Application.Exceptions.AppException("Vault.Unlock.Failed")));
    }

    /// <summary>The locked window renders the password field.</summary>
    [AvaloniaFact]
    public void Locked_window_renders_password_field()
    {
        var window = new MainWindow();
        window.Show();
        Assert.Contains(window.GetVisualDescendants(), visual => visual is TextBox);
        window.Close();
    }

    /// <summary>Create, unlock, navigate, and persist a project through the shell.</summary>
    [AvaloniaFact]
    public async Task Shell_creates_vault_and_project()
    {
        var directory = Path.Combine(Path.GetTempPath(), "envsecrets-ui-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var services = new ServiceCollection();
            services.AddEnvSecretsInfrastructure(Path.Combine(directory, "vault.db"));
            services.AddSingleton<ProjectService>();
            services.AddSingleton<EnvironmentService>();
            services.AddSingleton<SecretService>();
            services.AddSingleton<ConfigurationImportService>();
            services.AddSingleton<ConfigurationExportService>();
            services.AddSingleton<PreferencesService>();
            services.AddSingleton<InsightService>();
            services.AddSingleton<VaultService>();
            services.AddSingleton<IUserInteraction>(new UserInteraction(Loc.Current));
            services.AddSingleton<ClipboardGuard>();
            services.AddSingleton<WorkspaceViewModel>();
            services.AddSingleton<EnvironmentListViewModel>();
            await using var provider = services.BuildServiceProvider();
            await provider.InitializeDatabaseAsync(CancellationToken.None);
            var interaction = provider.GetRequiredService<IUserInteraction>();
            var projects = provider.GetRequiredService<ProjectService>();
            var preferences = provider.GetRequiredService<PreferencesService>();
            var all = new ProjectListViewModel(projects, preferences, interaction, "all");
            var favorites = new ProjectListViewModel(projects, preferences, interaction, "favorites");
            var recent = new ProjectListViewModel(projects, preferences, interaction, "recent");
            var shell = new MainWindowViewModel(
                provider.GetRequiredService<IUnitOfWorkFactory>(),
                provider.GetRequiredService<VaultService>(),
                preferences,
                provider.GetRequiredService<InsightService>(),
                provider.GetRequiredService<IVaultMaintenance>(),
                all,
                favorites,
                recent,
                provider.GetRequiredService<EnvironmentListViewModel>(),
                provider.GetRequiredService<WorkspaceViewModel>(),
                new ClipboardGuard(interaction),
                interaction);
            all.OpenProject = shell.OpenProjectAsync;

            await shell.InitializeCommand.ExecuteAsync(null);
            Assert.True(shell.IsCreatingVault);
            Assert.False(shell.IsUnlocked);

            shell.Password = "correct-horse-battery";
            shell.ConfirmPassword = "wrong-horse-battery";
            await shell.CreateVaultCommand.ExecuteAsync(null);
            Assert.Null(shell.RecoveryKey);
            Assert.False(string.IsNullOrEmpty(shell.Error));

            shell.Password = "correct-horse-battery";
            shell.ConfirmPassword = "correct-horse-battery";
            await shell.CreateVaultCommand.ExecuteAsync(null);
            Assert.False(string.IsNullOrWhiteSpace(shell.RecoveryKey));
            await shell.AcknowledgeRecoveryCommand.ExecuteAsync(null);
            Assert.True(shell.IsUnlocked);
            Assert.Equal("Dashboard", shell.Section);

            await shell.NavigateCommand.ExecuteAsync("Projects");
            Assert.Equal("Projects", shell.Section);
            shell.Projects.BeginCreateCommand.Execute(null);
            shell.Projects.EditName = "Billing";
            shell.Projects.EditDescription = "Invoices";
            await shell.Projects.SaveCommand.ExecuteAsync(null);
            Assert.Contains(shell.Projects.Items, project => project.Name == "Billing");

            var projectId = shell.Projects.Items.Single(project => project.Name == "Billing").Id;
            await provider.GetRequiredService<EnvironmentService>().CreateAsync(projectId, EnvironmentTemplate.Basic, null, CancellationToken.None);
            await shell.OpenProjectAsync(projectId);
            Assert.Equal("Workspace", shell.Section);
            Assert.Equal(2, shell.Workspace.Environments.Count);
            shell.Workspace.NewName = "ApiUrl";
            shell.Workspace.NewValue = "https://example.test";
            shell.Workspace.NewSensitive = false;
            await shell.Workspace.CreateSecretCommand.ExecuteAsync(null);
            Assert.Contains(shell.Workspace.Roots, node => node.Name == "ApiUrl");

            var saved = await preferences.GetAsync(CancellationToken.None);
            saved.Apply(Domain.Enums.AppLanguage.EnUs, saved.Theme, saved.AccentColor, saved.FontSize, saved.UiDensity, saved.StartMinimized, saved.MinimizeToTray, saved.ConfirmBeforeDelete, saved.AutoLockMinutes, saved.ClearClipboardAfterCopy, saved.ClipboardClearDelaySeconds, saved.HideSecretValues, saved.StartupSection, saved.RestoreLastProject, saved.DateFormat, saved.TimeFormat, saved.AnimationsEnabled);
            Appearance.Apply(saved, Loc.Current);
            Assert.Equal("Projects", Loc.Current.Translate("Nav.Projects"));

            await shell.LockCommand.ExecuteAsync(null);
            Assert.False(shell.IsUnlocked);
            Assert.Null(shell.Workspace.RevealedValue);
        }
        finally
        {
            try
            {
                Directory.Delete(directory, true);
            }
            catch (IOException)
            {
            }
        }
    }
}
