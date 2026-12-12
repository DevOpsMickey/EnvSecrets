using EnvSecrets.Domain.Common;
using EnvSecrets.Domain.Enums;
using EnvSecrets.Domain.Exceptions;
using EnvSecrets.Domain.Rules;

namespace EnvSecrets.Domain.Entities;

/// <summary>
/// One node in the configuration tree of an environment.
/// Objects and arrays have no secret. Value nodes point at a <see cref="Secret"/>.
/// </summary>
public sealed class ConfigurationNode : Entity
{
    /// <summary>Owning environment.</summary>
    public Guid EnvironmentId { get; private set; }

    /// <summary>Parent node. Null for nodes directly under the environment root.</summary>
    public Guid? ParentId { get; private set; }

    /// <summary>Secret that stores the protected scalar. Null for objects and arrays.</summary>
    public Guid? SecretId { get; private set; }

    /// <summary>Property name or array index.</summary>
    public string Name { get; private set; } = string.Empty;

    /// <summary>Full JSON pointer of this node.</summary>
    public string Path { get; private set; } = string.Empty;

    /// <summary>Order among siblings.</summary>
    public int SortOrder { get; private set; }

    /// <summary>Object, array, or value.</summary>
    public ConfigurationNodeKind Kind { get; private set; }

    /// <summary>Scalar type. <see cref="JsonValueType.None"/> for structural nodes.</summary>
    public JsonValueType ValueType { get; private set; }

    private ConfigurationNode()
    {
    }

    /// <summary>Creates an object or array node.</summary>
    public static ConfigurationNode CreateStructure(
        Guid environmentId,
        Guid? parentId,
        string name,
        string path,
        int sortOrder,
        ConfigurationNodeKind kind)
    {
        if (kind == ConfigurationNodeKind.Value)
        {
            throw new DomainException("Configuration.Node.KindInvalid");
        }

        return CreateCore(environmentId, parentId, null, name, path, sortOrder, kind, JsonValueType.None);
    }

    /// <summary>Creates a value node linked to a secret.</summary>
    public static ConfigurationNode CreateValue(
        Guid environmentId,
        Guid? parentId,
        Guid secretId,
        string name,
        string path,
        int sortOrder,
        JsonValueType valueType)
    {
        if (secretId == Guid.Empty)
        {
            throw new DomainException("Secret.NotFound");
        }

        if (valueType is JsonValueType.None || !Enum.IsDefined(valueType))
        {
            throw new DomainException("Secret.ValueType.Invalid");
        }

        return CreateCore(environmentId, parentId, secretId, name, path, sortOrder, ConfigurationNodeKind.Value, valueType);
    }

    /// <summary>Updates the scalar type of a value node.</summary>
    public void SetValueType(JsonValueType valueType)
    {
        if (Kind != ConfigurationNodeKind.Value)
        {
            throw new DomainException("Configuration.Node.KindInvalid");
        }

        if (valueType is JsonValueType.None || !Enum.IsDefined(valueType))
        {
            throw new DomainException("Secret.ValueType.Invalid");
        }

        if (ValueType == valueType)
        {
            return;
        }

        ValueType = valueType;
        MarkUpdated();
    }

    /// <summary>Updates sibling order.</summary>
    public void Move(Guid? parentId, int sortOrder)
    {
        if (sortOrder < 0)
        {
            throw new DomainException("Configuration.Node.SortInvalid");
        }

        if (ParentId == parentId && SortOrder == sortOrder)
        {
            return;
        }

        ParentId = parentId;
        SortOrder = sortOrder;
        MarkUpdated();
    }

    private static ConfigurationNode CreateCore(
        Guid environmentId,
        Guid? parentId,
        Guid? secretId,
        string name,
        string path,
        int sortOrder,
        ConfigurationNodeKind kind,
        JsonValueType valueType)
    {
        if (environmentId == Guid.Empty)
        {
            throw new DomainException("Environment.NotFound");
        }

        if (parentId == Guid.Empty)
        {
            throw new DomainException("Configuration.Node.ParentInvalid");
        }

        if (sortOrder < 0)
        {
            throw new DomainException("Configuration.Node.SortInvalid");
        }

        if (!Enum.IsDefined(kind))
        {
            throw new DomainException("Configuration.Node.KindInvalid");
        }

        return new ConfigurationNode
        {
            EnvironmentId = environmentId,
            ParentId = parentId,
            SecretId = secretId,
            Name = NamingRules.RequireSecretName(name),
            Path = NamingRules.RequirePath(path),
            SortOrder = sortOrder,
            Kind = kind,
            ValueType = valueType
        };
    }
}
