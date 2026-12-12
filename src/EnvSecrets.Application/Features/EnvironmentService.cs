using EnvSecrets.Application.Abstractions;
using EnvSecrets.Application.DTOs;
using EnvSecrets.Application.Exceptions;
using EnvSecrets.Domain.Entities;

namespace EnvSecrets.Application.Features;

/// <summary>Built-in environment sets. Each project receives its own rows.</summary>
public enum EnvironmentTemplate
{
    /// <summary>No environments.</summary>
    Empty = 0,

    /// <summary>Development and Production.</summary>
    Basic = 1,

    /// <summary>Development, QA, Staging, and Production.</summary>
    Complete = 2,

    /// <summary>Names supplied by the caller.</summary>
    Custom = 3
}

/// <summary>Environment use cases.</summary>
public sealed class EnvironmentService
{
    private readonly IUnitOfWorkFactory _factory;
    private readonly ProjectService _projects;

    /// <summary>Creates the service.</summary>
    public EnvironmentService(IUnitOfWorkFactory factory, IClock clock)
    {
        _factory = factory;
        _projects = new ProjectService(factory, clock);
    }

    /// <summary>Lists environments, optionally limited to one project.</summary>
    public async Task<IReadOnlyList<EnvironmentSummary>> ListAsync(Guid? projectId, CancellationToken cancellationToken)
    {
        await using var work = _factory.Create();
        var projects = await work.Projects.ListAsync(cancellationToken);
        var environments = projectId is null
            ? await work.Environments.ListAllAsync(cancellationToken)
            : await work.Environments.ListByProjectAsync(projectId.Value, cancellationToken);
        var secrets = await work.Secrets.ListAllAsync(cancellationToken);
        var projectNames = projects.ToDictionary(project => project.Id, project => project.Name);
        return environments
            .OrderBy(environment => projectNames.GetValueOrDefault(environment.ProjectId, string.Empty), StringComparer.OrdinalIgnoreCase)
            .ThenBy(environment => environment.Name, StringComparer.OrdinalIgnoreCase)
            .Select(environment => new EnvironmentSummary(
                environment.Id,
                environment.ProjectId,
                projectNames.GetValueOrDefault(environment.ProjectId, string.Empty),
                environment.Name,
                environment.Description,
                environment.IconKey,
                environment.ColorKey,
                environment.IsDefault,
                environment.IsArchived,
                secrets.Count(secret => secret.EnvironmentId == environment.Id),
                environment.UpdatedAtUtc))
            .ToArray();
    }

    /// <summary>Creates one environment or a template set.</summary>
    public async Task<IReadOnlyList<Guid>> CreateAsync(
        Guid projectId,
        EnvironmentTemplate template,
        IReadOnlyList<string>? customNames,
        CancellationToken cancellationToken)
    {
        var specs = template switch
        {
            EnvironmentTemplate.Empty => [],
            EnvironmentTemplate.Basic => new[] { Spec("Development", "code", "green", true), Spec("Production", "server", "red", false) },
            EnvironmentTemplate.Complete => new[]
            {
                Spec("Development", "code", "green", true),
                Spec("QA", "shield", "teal", false),
                Spec("Staging", "layers", "amber", false),
                Spec("Production", "server", "red", false)
            },
            EnvironmentTemplate.Custom => (customNames ?? throw new AppException("Environment.Name.Required"))
                .Select((name, index) => Spec(name, "folder", "slate", index == 0))
                .ToArray(),
            _ => throw new AppException("Environment.Template.Invalid")
        };

        var created = new List<Guid>();
        await using var work = _factory.Create();
        await work.ExecuteAsync(async ct =>
        {
            var project = await ProjectService.RequireProject(work, projectId, ct);
            var existing = await work.Environments.ListByProjectAsync(projectId, ct);
            var hasDefault = existing.Any(environment => environment.IsDefault);
            foreach (var spec in specs)
            {
                if (await work.Environments.NameExistsAsync(projectId, spec.Name, null, ct))
                {
                    throw new AppException("Environment.Name.Duplicate");
                }

                var isDefault = spec.IsDefault && !hasDefault;
                var environment = ProjectEnvironment.Create(projectId, spec.Name, null, spec.IconKey, spec.ColorKey, isDefault);
                if (isDefault)
                {
                    hasDefault = true;
                }

                await work.Environments.AddAsync(environment, ct);
                await work.Audit.AddAsync(_projects.Audit(project.Id, Domain.Enums.AuditedEntityType.Environment, environment.Id, Domain.Enums.AuditAction.EnvironmentCreated, $"Created environment {environment.Name}"), ct);
                created.Add(environment.Id);
            }
        }, cancellationToken);
        return created;
    }

    /// <summary>Updates an environment and enforces a single default inside the project.</summary>
    public async Task UpdateAsync(Guid id, string name, string? description, string iconKey, string colorKey, bool isDefault, CancellationToken cancellationToken)
    {
        await using var work = _factory.Create();
        await work.ExecuteAsync(async ct =>
        {
            var environment = await Require(work, id, ct);
            if (await work.Environments.NameExistsAsync(environment.ProjectId, name.Trim(), environment.Id, ct))
            {
                throw new AppException("Environment.Name.Duplicate");
            }

            environment.UpdateDetails(name, description);
            environment.ChangeIcon(iconKey);
            environment.ChangeColor(colorKey);
            if (isDefault)
            {
                await ClearOtherDefaults(work, environment, ct);
                environment.SetDefault();
            }
            else
            {
                environment.ClearDefault();
            }

            await work.Audit.AddAsync(_projects.Audit(environment.ProjectId, Domain.Enums.AuditedEntityType.Environment, environment.Id, Domain.Enums.AuditAction.EnvironmentUpdated, $"Updated environment {environment.Name}"), ct);
        }, cancellationToken);
    }

    /// <summary>Deletes an environment. Secrets are removed only when <paramref name="deleteSecrets"/> is true.</summary>
    public async Task DeleteAsync(Guid id, bool deleteSecrets, CancellationToken cancellationToken)
    {
        await using var work = _factory.Create();
        await work.ExecuteAsync(async ct =>
        {
            var environment = await Require(work, id, ct);
            var secrets = await work.Secrets.ListByEnvironmentAsync(id, ct);
            if (secrets.Count > 0 && !deleteSecrets)
            {
                throw new AppException("Environment.HasSecrets");
            }

            var name = environment.Name;
            var projectId = environment.ProjectId;
            await ProjectService.DeleteEnvironmentGraph(work, environment, ct);
            await work.Audit.AddAsync(_projects.Audit(projectId, Domain.Enums.AuditedEntityType.Environment, id, Domain.Enums.AuditAction.EnvironmentDeleted, $"Deleted environment {name}"), ct);
        }, cancellationToken);
    }

    private static async Task ClearOtherDefaults(IUnitOfWork work, ProjectEnvironment selected, CancellationToken cancellationToken)
    {
        var environments = await work.Environments.ListByProjectAsync(selected.ProjectId, cancellationToken);
        foreach (var environment in environments)
        {
            if (environment.Id != selected.Id)
            {
                environment.ClearDefault();
            }
        }
    }

    private static async Task<ProjectEnvironment> Require(IUnitOfWork work, Guid id, CancellationToken cancellationToken)
    {
        return await work.Environments.FindAsync(id, cancellationToken) ?? throw new AppException("Environment.NotFound");
    }

    private static (string Name, string IconKey, string ColorKey, bool IsDefault) Spec(string name, string icon, string color, bool isDefault) =>
        (name, icon, color, isDefault);
}
