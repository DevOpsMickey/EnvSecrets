using System.Text;
using EnvSecrets.Application.DTOs;
using EnvSecrets.Application.Exceptions;

namespace EnvSecrets.Application.ImportExport;

/// <summary>
/// Reads and writes dotenv files. Comments and blank lines are accepted on import and are not preserved, because the vault stores entries rather than the original text.
/// Unquoted values are trimmed. Quoted values keep their decoded contents. A value may contain '='.
/// </summary>
public static class DotEnvCodec
{
    /// <summary>Parses dotenv text. The last duplicate key wins and earlier copies are flagged.</summary>
    public static IReadOnlyList<DotEnvEntry> Parse(string content)
    {
        var lines = content.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n');
        var entries = new List<DotEnvEntry>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        for (var index = 0; index < lines.Length; index++)
        {
            var line = lines[index];
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            var trimmed = line.Trim();
            if (trimmed.StartsWith('#'))
            {
                continue;
            }

            if (trimmed.StartsWith("export ", StringComparison.Ordinal))
            {
                trimmed = trimmed[7..].TrimStart();
            }

            var separator = trimmed.IndexOf('=');
            if (separator <= 0)
            {
                throw new AppException("Configuration.InvalidDotEnv");
            }

            var key = trimmed[..separator].Trim();
            if (key.Length == 0 || key.Any(char.IsWhiteSpace))
            {
                throw new AppException("Configuration.InvalidDotEnv");
            }

            var rawValue = trimmed[(separator + 1)..];
            var value = Decode(rawValue);
            var duplicate = !seen.Add(key);
            if (duplicate)
            {
                entries.RemoveAll(entry => string.Equals(entry.Key, key, StringComparison.Ordinal));
            }

            entries.Add(new DotEnvEntry(key, value, Sensitivity.IsSensitiveName(key, value), duplicate, index + 1));
        }

        return entries;
    }

    /// <summary>Writes dotenv entries. Values that need quoting are wrapped in double quotes.</summary>
    public static string Write(IEnumerable<KeyValuePair<string, string>> entries)
    {
        var builder = new StringBuilder();
        foreach (var entry in entries)
        {
            builder.Append(entry.Key);
            builder.Append('=');
            builder.Append(Encode(entry.Value));
            builder.Append('\n');
        }

        return builder.ToString();
    }

    private static string Decode(string raw)
    {
        var trimmed = raw.Trim();
        if (trimmed.Length >= 2 && trimmed[0] == '"' && trimmed[^1] == '"')
        {
            return Unescape(trimmed[1..^1]);
        }

        if (trimmed.Length >= 2 && trimmed[0] == '\'' && trimmed[^1] == '\'')
        {
            return trimmed[1..^1].Replace("\\'", "'", StringComparison.Ordinal);
        }

        var comment = IndexOfUnquotedComment(trimmed);
        if (comment >= 0)
        {
            trimmed = trimmed[..comment].TrimEnd();
        }

        return trimmed;
    }

    private static int IndexOfUnquotedComment(string value)
    {
        var quoted = false;
        for (var index = 0; index < value.Length; index++)
        {
            if (value[index] == '"')
            {
                quoted = !quoted;
            }

            if (!quoted && value[index] == '#')
            {
                return index;
            }
        }

        return -1;
    }

    private static string Unescape(string value)
    {
        var builder = new StringBuilder(value.Length);
        for (var index = 0; index < value.Length; index++)
        {
            if (value[index] == '\\' && index + 1 < value.Length)
            {
                builder.Append(value[++index] switch
                {
                    'n' => '\n',
                    'r' => '\r',
                    't' => '\t',
                    '"' => '"',
                    '\\' => '\\',
                    _ => value[index]
                });
                continue;
            }

            builder.Append(value[index]);
        }

        return builder.ToString();
    }

    private static string Encode(string value)
    {
        var needsQuotes = value.Length == 0
            || value.Any(character => char.IsWhiteSpace(character) || character is '"' or '\'' or '#' or '\\');
        if (!needsQuotes)
        {
            return value;
        }

        var escaped = value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\"", "\\\"", StringComparison.Ordinal)
            .Replace("\r", "\\r", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal)
            .Replace("\t", "\\t", StringComparison.Ordinal);
        return "\"" + escaped + "\"";
    }
}
