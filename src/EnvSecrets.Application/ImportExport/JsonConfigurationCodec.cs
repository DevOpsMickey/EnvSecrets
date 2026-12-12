using System.Text.Json;
using EnvSecrets.Application.Exceptions;
using EnvSecrets.Domain.Enums;
using EnvSecrets.Domain.Rules;

namespace EnvSecrets.Application.ImportExport;

/// <summary>
/// A node parsed from JSON. <see cref="CanonicalValue"/> is plaintext and must not be logged.
/// </summary>
public sealed record ParsedNode(
    string Path,
    string? ParentPath,
    string Name,
    int SortOrder,
    ConfigurationNodeKind Kind,
    JsonValueType ValueType,
    string? CanonicalValue);

/// <summary>
/// Parses and rebuilds JSON configuration trees without changing scalar types.
/// </summary>
public static class JsonConfigurationCodec
{
    /// <summary>Parses a JSON object into a flat node list. Parents are emitted before children.</summary>
    public static IReadOnlyList<ParsedNode> Parse(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new AppException("Configuration.InvalidJson");
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException)
        {
            throw new AppException("Configuration.InvalidJson");
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw new AppException("Configuration.Root.Unsupported");
            }

            var nodes = new List<ParsedNode>();
            var order = 0;
            foreach (var property in document.RootElement.EnumerateObject())
            {
                Walk(property.Value, parentPath: null, property.Name, order, nodes);
                order++;
            }

            return nodes;
        }
    }

    /// <summary>Rebuilds a JSON object from stored nodes and resolved scalar values.</summary>
    public static string Write(IReadOnlyList<ExportNode> nodes)
    {
        var root = new Dictionary<string, object?>(StringComparer.Ordinal);
        var objects = new Dictionary<string, Dictionary<string, object?>>(StringComparer.Ordinal);
        var arrays = new Dictionary<string, SortedDictionary<int, object?>>(StringComparer.Ordinal);

        foreach (var node in nodes.OrderBy(node => node.Path.Count(character => character == '/')).ThenBy(node => node.SortOrder))
        {
            object? container = node.ParentPath is null
                ? root
                : ResolveContainer(node.ParentPath, objects, arrays);

            switch (node.Kind)
            {
                case ConfigurationNodeKind.Object:
                    var childObject = new Dictionary<string, object?>(StringComparer.Ordinal);
                    objects[node.Path] = childObject;
                    Assign(container, node, childObject);
                    break;
                case ConfigurationNodeKind.Array:
                    var childArray = new SortedDictionary<int, object?>();
                    arrays[node.Path] = childArray;
                    Assign(container, node, childArray);
                    break;
                default:
                    Assign(container, node, Scalar(node));
                    break;
            }
        }

        return JsonSerializer.Serialize(Normalize(root), new JsonSerializerOptions { WriteIndented = true });
    }

    private static void Walk(JsonElement element, string? parentPath, string name, int sortOrder, List<ParsedNode> nodes)
    {
        var path = JsonPointer.Combine(parentPath, name);
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                nodes.Add(new ParsedNode(path, parentPath, name, sortOrder, ConfigurationNodeKind.Object, JsonValueType.None, null));
                var propertyOrder = 0;
                foreach (var property in element.EnumerateObject())
                {
                    Walk(property.Value, path, property.Name, propertyOrder, nodes);
                    propertyOrder++;
                }

                break;
            case JsonValueKind.Array:
                nodes.Add(new ParsedNode(path, parentPath, name, sortOrder, ConfigurationNodeKind.Array, JsonValueType.None, null));
                var index = 0;
                foreach (var item in element.EnumerateArray())
                {
                    Walk(item, path, index.ToString(System.Globalization.CultureInfo.InvariantCulture), index, nodes);
                    index++;
                }

                break;
            case JsonValueKind.String:
                nodes.Add(new ParsedNode(path, parentPath, name, sortOrder, ConfigurationNodeKind.Value, JsonValueType.String, element.GetString() ?? string.Empty));
                break;
            case JsonValueKind.Number:
                nodes.Add(new ParsedNode(path, parentPath, name, sortOrder, ConfigurationNodeKind.Value, JsonValueType.Number, element.GetRawText()));
                break;
            case JsonValueKind.True:
            case JsonValueKind.False:
                nodes.Add(new ParsedNode(path, parentPath, name, sortOrder, ConfigurationNodeKind.Value, JsonValueType.Boolean, element.GetBoolean() ? "true" : "false"));
                break;
            case JsonValueKind.Null:
                nodes.Add(new ParsedNode(path, parentPath, name, sortOrder, ConfigurationNodeKind.Value, JsonValueType.Null, null));
                break;
            default:
                throw new AppException("Configuration.InvalidJson");
        }
    }

    private static object? ResolveContainer(
        string parentPath,
        Dictionary<string, Dictionary<string, object?>> objects,
        Dictionary<string, SortedDictionary<int, object?>> arrays)
    {
        if (objects.TryGetValue(parentPath, out var obj))
        {
            return obj;
        }

        if (arrays.TryGetValue(parentPath, out var array))
        {
            return array;
        }

        throw new AppException("Configuration.ExportFailed");
    }

    private static void Assign(object? container, ExportNode node, object? value)
    {
        switch (container)
        {
            case Dictionary<string, object?> obj:
                obj[node.Name] = value;
                break;
            case SortedDictionary<int, object?> array:
                array[node.SortOrder] = value;
                break;
            default:
                throw new AppException("Configuration.ExportFailed");
        }
    }

    private static object? Scalar(ExportNode node) => node.ValueType switch
    {
        JsonValueType.String => node.CanonicalValue ?? string.Empty,
        JsonValueType.Number => JsonSerializer.Deserialize<JsonElement>(node.CanonicalValue ?? "0"),
        JsonValueType.Boolean => string.Equals(node.CanonicalValue, "true", StringComparison.Ordinal),
        JsonValueType.Null => null,
        _ => throw new AppException("Configuration.ExportFailed")
    };

    private static object? Normalize(object? value) => value switch
    {
        Dictionary<string, object?> obj => obj.ToDictionary(pair => pair.Key, pair => Normalize(pair.Value)),
        SortedDictionary<int, object?> array => array.Values.Select(Normalize).ToList(),
        _ => value
    };
}

/// <summary>Scalar or structure ready to be written back to JSON.</summary>
public sealed record ExportNode(
    string Path,
    string? ParentPath,
    string Name,
    int SortOrder,
    ConfigurationNodeKind Kind,
    JsonValueType ValueType,
    string? CanonicalValue);
