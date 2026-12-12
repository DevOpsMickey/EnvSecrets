using EnvSecrets.Application.Abstractions;
using EnvSecrets.Application.DTOs;
using EnvSecrets.Application.Exceptions;
using EnvSecrets.Domain.Entities;
using EnvSecrets.Domain.Enums;

namespace EnvSecrets.Application.Features;

/// <summary>Project use cases.</summary>
public sealed class ProjectService
{
    private readonly IUnitOfWorkFactory _factory;
    private readonly IClock _clock;

    /// <summary>Creates the service.</summary>
    public ProjectService(IUnitOfWorkFactory factory, IClock clock)
    {
        _factory = factory;
        _clock = clock;
    }

    /// <summary>Lists projects with environment and secret counts.</summary>
    public async Task<IReadOnlyList<ProjectSummary>> ListAsync(bool includeArchived, CancellationToken cancellationToken)
    {
        await using var work = _factory.Create();
        var projects = await work.Projects.ListAsync(cancellationToken);
        var environments = await work.Environments.ListAllAsync(cancellationToken);
        var secrets = await work.Secrets.ListAllAsync(cancellationToken);
        return projects
            .Where(project => includeArchived || !project.IsArchived)
            .OrderByDescending(project => project.IsFavorite)
            .ThenBy(project => project.Name, StringComparer.OrdinalIgnoreCase)
            .Select(project => ToSummary(project, environments, secrets))
            .ToArray();
    }

    /// <summary>Creates a project.</summary>
    public async Task<Guid> CreateAsync(string name, string? description, string iconKey, string colorKey, CancellationToken cancellationToken)
    {
        var project = Project.Create(name, description, iconKey, colorKey);
        await using var work = _factory.Create();
        await work.ExecuteAsync(async ct =>
        {
            await work.Projects.AddAsync(project, ct);
            await work.Audit.AddAsync(Audit(project.Id, AuditedEntityType.Project, project.Id, AuditAction.ProjectCreated, "project.created|" + project.Name), ct);
        }, cancellationToken);
        return project.Id;
    }

    /// <summary>Updates project details and appearance.</summary>
    public async Task UpdateAsync(Guid id, string name, string? description, string iconKey, string colorKey, bool isFavorite, CancellationToken cancellationToken)
    {
        await using var work = _factory.Create();
        await work.ExecuteAsync(async ct =>
        {
            var project = await RequireProject(work, id, ct);
            project.UpdateDetails(name, description);
            project.ChangeIcon(iconKey);
            project.ChangeColor(colorKey);
            project.SetFavorite(isFavorite);
            await work.Audit.AddAsync(Audit(project.Id, AuditedEntityType.Project, project.Id, AuditAction.ProjectUpdated, "project.updated|" + project.Name), ct);
        }, cancellationToken);
    }

    /// <summary>Sets the favorite flag.</summary>
    public async Task SetFavoriteAsync(Guid id, bool isFavorite, CancellationToken cancellationToken)
    {
        await using var work = _factory.Create();
        await work.ExecuteAsync(async ct =>
        {
            var project = await RequireProject(work, id, ct);
            project.SetFavorite(isFavorite);
            await work.Audit.AddAsync(Audit(project.Id, AuditedEntityType.Project, project.Id, AuditAction.ProjectUpdated, "project.favorite|" + project.Name), ct);
        }, cancellationToken);
    }

    /// <summary>Archives or restores a project.</summary>
    public async Task SetArchivedAsync(Guid id, bool archived, CancellationToken cancellationToken)
    {
        await using var work = _factory.Create();
        await work.ExecuteAsync(async ct =>
        {
            var project = await RequireProject(work, id, ct);
            if (archived)
            {
                project.Archive();
            }
            else
            {
                project.Restore();
            }

            var action = archived ? AuditAction.ProjectArchived : AuditAction.ProjectRestored;
            await work.Audit.AddAsync(Audit(project.Id, AuditedEntityType.Project, project.Id, action, (archived ? "project.archived|" : "project.restored|") + project.Name), ct);
        }, cancellationToken);
    }

    /// <summary>Deletes a project and its environments, nodes, secrets, and versions.</summary>
    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var work = _factory.Create();
        await work.ExecuteAsync(async ct =>
        {
            var project = await RequireProject(work, id, ct);
            var environments = await work.Environments.ListByProjectAsync(id, ct);
            foreach (var environment in environments)
            {
                await DeleteEnvironmentGraph(work, environment, ct);
            }

            await work.Audit.AddAsync(Audit(project.Id, AuditedEntityType.Project, project.Id, AuditAction.ProjectDeleted, "project.deleted|" + project.Name), ct);
            work.Projects.Remove(project);
        }, cancellationToken);
    }

    internal static async Task DeleteEnvironmentGraph(IUnitOfWork work, ProjectEnvironment environment, CancellationToken cancellationToken)
    {
        var secrets = await work.Secrets.ListByEnvironmentAsync(environment.Id, cancellationToken);
        foreach (var secret in secrets)
        {
            await work.SecretVersions.RemoveForSecretAsync(secret.Id, cancellationToken);
            work.Secrets.Remove(secret);
        }

        var nodes = await work.Nodes.ListByEnvironmentAsync(environment.Id, cancellationToken);
        foreach (var node in nodes.OrderByDescending(node => node.Path.Length))
        {
            work.Nodes.Remove(node);
        }

        work.Environments.Remove(environment);
    }

    internal static async Task<Project> RequireProject(IUnitOfWork work, Guid id, CancellationToken cancellationToken)
    {
        return await work.Projects.FindAsync(id, cancellationToken) ?? throw new AppException("Project.NotFound");
    }

    internal AuditEvent Audit(Guid? projectId, AuditedEntityType entityType, Guid entityId, AuditAction action, string description)
    {
        return AuditEvent.Create(projectId, entityType, entityId, action, description, null, _clock.UtcNow);
    }

    private static ProjectSummary ToSummary(Project project, IReadOnlyList<ProjectEnvironment> environments, IReadOnlyList<Secret> secrets)
    {
        var environmentIds = environments.Where(environment => environment.ProjectId == project.Id).Select(environment => environment.Id).ToHashSet();
        return new ProjectSummary(
            project.Id,
            project.Name,
            project.Description,
            project.IconKey,
            project.ColorKey,
            project.IsFavorite,
            project.IsArchived,
            environmentIds.Count,
            secrets.Count(secret => environmentIds.Contains(secret.EnvironmentId)),
            project.UpdatedAtUtc);
    }
}
