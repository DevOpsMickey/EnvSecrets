using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Data.Core.Plugins;
using Avalonia.Markup.Xaml;
using EnvSecrets.Application.Features;
using EnvSecrets.Desktop.Localization;
using EnvSecrets.Desktop.Services;
using EnvSecrets.Desktop.ViewModels;
using EnvSecrets.Desktop.Views;
using EnvSecrets.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace EnvSecrets.Desktop;

/// <summary>Composition root for the desktop application.</summary>
public partial class App : Avalonia.Application
{
    private ServiceProvider? _services;
    private ILogger? _logger;

    /// <inheritdoc />
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    /// <inheritdoc />
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            DisableAvaloniaDataAnnotationValidation();
            var database = Environment.GetEnvironmentVariable("ENVSECRETS_DATABASE");
            if (string.IsNullOrWhiteSpace(database))
            {
                var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EnvSecrets");
                database = Path.Combine(root, "vault.db");
            }

            var folder = Path.GetDirectoryName(database)!;
            var logging = new RedactingFileLoggerProvider(Path.Combine(folder, "logs", "desktop.log"));
            _logger = logging.CreateLogger("EnvSecrets.Desktop");
            var collection = new ServiceCollection();
            collection.AddEnvSecretsInfrastructure(database);
            collection.AddSingleton(Loc.Current);
            collection.AddSingleton<IUserInteraction, UserInteraction>();
            collection.AddSingleton<ClipboardGuard>();
            collection.AddSingleton<ProjectService>();
            collection.AddSingleton<EnvironmentService>();
            collection.AddSingleton<SecretService>();
            collection.AddSingleton<ConfigurationImportService>();
            collection.AddSingleton<ConfigurationExportService>();
            collection.AddSingleton<PreferencesService>();
            collection.AddSingleton<InsightService>();
            collection.AddSingleton<VaultService>();
            collection.AddSingleton<WorkspaceViewModel>();
            collection.AddSingleton<EnvironmentListViewModel>();
            _services = collection.BuildServiceProvider();
            var interaction = _services.GetRequiredService<IUserInteraction>();
            var projects = _services.GetRequiredService<ProjectService>();
            var preferences = _services.GetRequiredService<PreferencesService>();
            var all = new ProjectListViewModel(projects, preferences, interaction, "all");
            var favorites = new ProjectListViewModel(projects, preferences, interaction, "favorites");
            var recent = new ProjectListViewModel(projects, preferences, interaction, "recent");
            var shell = new MainWindowViewModel(
                _services.GetRequiredService<Application.Abstractions.IUnitOfWorkFactory>(),
                _services.GetRequiredService<VaultService>(),
                preferences,
                _services.GetRequiredService<InsightService>(),
                _services.GetRequiredService<Application.Abstractions.IVaultMaintenance>(),
                all,
                favorites,
                recent,
                _services.GetRequiredService<EnvironmentListViewModel>(),
                _services.GetRequiredService<WorkspaceViewModel>(),
                _services.GetRequiredService<ClipboardGuard>(),
                interaction);
            all.OpenProject = shell.OpenProjectAsync;
            favorites.OpenProject = shell.OpenProjectAsync;
            recent.OpenProject = shell.OpenProjectAsync;
            shell.Environments.OpenEnvironment = shell.OpenEnvironmentAsync;
            desktop.ShutdownRequested += (_, _) => _services.Dispose();
            var window = new MainWindow { DataContext = shell };
            interaction.Owner = window;
            desktop.MainWindow = window;
            window.Opened += async (_, _) =>
            {
                try
                {
                    await _services.InitializeDatabaseAsync(CancellationToken.None);
                    await shell.InitializeCommand.ExecuteAsync(null);
                    if (shell.ShouldStartMinimized)
                    {
                        window.WindowState = Avalonia.Controls.WindowState.Minimized;
                    }
                }
                catch (Exception exception)
                {
                    _logger.LogError(exception, "Startup failed");
                    shell.Error = interaction.Describe(exception);
                }
            };
        }

        base.OnFrameworkInitializationCompleted();
    }

    private static void DisableAvaloniaDataAnnotationValidation()
    {
        var dataValidationPluginsToRemove =
            BindingPlugins.DataValidators.OfType<DataAnnotationsValidationPlugin>().ToArray();
        foreach (var plugin in dataValidationPluginsToRemove)
        {
            BindingPlugins.DataValidators.Remove(plugin);
        }
    }
}
