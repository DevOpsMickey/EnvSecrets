using EnvSecrets.Domain.Enums;
using EnvSecrets.Domain.Exceptions;
using EnvSecrets.Domain.Rules;

namespace EnvSecrets.Domain.Entities;

/// <summary>
/// One recorded action inside EnvSecrets. Event text must never include secret values.
/// </summary>
public sealed class AuditEvent
{
    /// <summary>Event identifier.</summary>
    public Guid Id { get; private set; }

    /// <summary>Related project, when the action belongs to one.</summary>
    public Guid? ProjectId { get; private set; }

    /// <summary>Kind of record the action targeted.</summary>
    public AuditedEntityType EntityType { get; private set; }

    /// <summary>Target identifier.</summary>
    public Guid EntityId { get; private set; }

    /// <summary>Action code.</summary>
    public AuditAction Action { get; private set; }

    /// <summary>Short description that does not contain secret values.</summary>
    public string Description { get; private set; } = string.Empty;

    /// <summary>Optional actor identifier.</summary>
    public string? ActorId { get; private set; }

    /// <summary>UTC time of the action.</summary>
    public DateTime OccurredAtUtc { get; private set; }

    private AuditEvent()
    {
    }

    /// <summary>Creates an audit event.</summary>
    public static AuditEvent Create(
        Guid? projectId,
        AuditedEntityType entityType,
        Guid entityId,
        AuditAction action,
        string description,
        string? actorId,
        DateTime occurredAtUtc)
    {
        if (projectId == Guid.Empty)
        {
            throw new DomainException("Audit.Project.Invalid");
        }

        if (entityId == Guid.Empty)
        {
            throw new DomainException("Audit.Entity.Required");
        }

        if (!Enum.IsDefined(entityType))
        {
            throw new DomainException("Audit.EntityType.Invalid");
        }

        if (!Enum.IsDefined(action))
        {
            throw new DomainException("Audit.Action.Invalid");
        }

        if (occurredAtUtc.Kind != DateTimeKind.Utc)
        {
            throw new DomainException("Audit.Timestamp.Invalid");
        }

        return new AuditEvent
        {
            Id = Guid.NewGuid(),
            ProjectId = projectId,
            EntityType = entityType,
            EntityId = entityId,
            Action = action,
            Description = NamingRules.RequireNote(description, "Audit.Description.Required"),
            ActorId = string.IsNullOrWhiteSpace(actorId) ? null : actorId.Trim(),
            OccurredAtUtc = occurredAtUtc
        };
    }
}
