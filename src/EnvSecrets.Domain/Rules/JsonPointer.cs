namespace EnvSecrets.Domain.Rules;

/// <summary>
/// Builds and splits JSON Pointer paths (RFC 6901) used as secret paths.
/// </summary>
public static class JsonPointer
{
    /// <summary>
    /// Appends one segment to a parent pointer. An empty parent produces a root pointer.
    /// </summary>
    public static string Combine(string? parent, string segment)
    {
        var escaped = Escape(segment);
        if (string.IsNullOrEmpty(parent))
        {
            return "/" + escaped;
        }

        return parent + "/" + escaped;
    }

    /// <summary>
    /// Returns the parent pointer, or an empty string for a root segment.
    /// </summary>
    public static string Parent(string path)
    {
        var slash = path.LastIndexOf('/');
        if (slash <= 0)
        {
            return string.Empty;
        }

        return path[..slash];
    }

    /// <summary>
    /// Returns the unescaped final segment of a pointer.
    /// </summary>
    public static string Leaf(string path)
    {
        var slash = path.LastIndexOf('/');
        var segment = slash < 0 ? path : path[(slash + 1)..];
        return Unescape(segment);
    }

    /// <summary>Escapes '~' and '/' in one pointer segment.</summary>
    public static string Escape(string segment) =>
        segment.Replace("~", "~0", StringComparison.Ordinal).Replace("/", "~1", StringComparison.Ordinal);

    /// <summary>Reverses <see cref="Escape"/>.</summary>
    public static string Unescape(string segment) =>
        segment.Replace("~1", "/", StringComparison.Ordinal).Replace("~0", "~", StringComparison.Ordinal);
}
