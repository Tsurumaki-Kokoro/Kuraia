using System.Text.Json;

namespace IllustrationManagerBackend.Services.Tags;

public sealed class TagDisplayNameData
{
    public Dictionary<string, string> Locales { get; } = new(StringComparer.OrdinalIgnoreCase);
    public List<string> Aliases { get; } = new();
    public bool IsManual { get; set; }
}

/// <summary>
/// Canonical codec for <c>Tags.DisplayNamesJson</c>, preserving backward compatibility
/// with simple locale maps while supporting search aliases and manual edit protection.
/// </summary>
public static class TagDisplayNameCodec
{
    private static readonly char[] SplitSeparators = [',', '，', '、', ';', '；', '|'];

    public static TagDisplayNameData Parse(string? json)
    {
        var data = new TagDisplayNameData();
        if (string.IsNullOrWhiteSpace(json))
        {
            return data;
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                return data;
            }

            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                if (prop.Name == "_manual" && prop.Value.ValueKind is JsonValueKind.True or JsonValueKind.False)
                {
                    data.IsManual = prop.Value.GetBoolean();
                    continue;
                }

                if (prop.Name == "_aliases" && prop.Value.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in prop.Value.EnumerateArray())
                    {
                        if (item.ValueKind != JsonValueKind.String) continue;
                        var val = item.GetString()?.Trim();
                        if (!string.IsNullOrEmpty(val))
                        {
                            data.Aliases.Add(val);
                        }
                    }
                    continue;
                }

                if (prop.Name.StartsWith('_'))
                {
                    continue;
                }

                if (prop.Value.ValueKind == JsonValueKind.String)
                {
                    var text = prop.Value.GetString()?.Trim();
                    if (!string.IsNullOrEmpty(text))
                    {
                        var locale = NormalizeLocaleKey(prop.Name);
                        data.Locales[locale] = text;
                    }
                }
            }
        }
        catch (JsonException)
        {
            // Return empty on malformed json
        }

        return data;
    }

    public static string? Serialize(TagDisplayNameData data)
    {
        var cleanedLocales = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (key, value) in data.Locales)
        {
            var trimmedVal = value?.Trim();
            if (string.IsNullOrEmpty(trimmedVal)) continue;
            cleanedLocales[NormalizeLocaleKey(key)] = trimmedVal;
        }

        var primarySet = new HashSet<string>(cleanedLocales.Values, StringComparer.OrdinalIgnoreCase);
        var seenAliases = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var cleanedAliases = new List<string>();
        foreach (var alias in data.Aliases)
        {
            var trimmed = alias?.Trim();
            if (string.IsNullOrEmpty(trimmed) || primarySet.Contains(trimmed) || !seenAliases.Add(trimmed))
            {
                continue;
            }
            cleanedAliases.Add(trimmed);
        }

        if (cleanedLocales.Count == 0 && cleanedAliases.Count == 0)
        {
            return null;
        }

        var output = new Dictionary<string, object>();
        foreach (var key in cleanedLocales.Keys.OrderBy(k => k, StringComparer.Ordinal))
        {
            output[key] = cleanedLocales[key];
        }

        if (cleanedAliases.Count > 0)
        {
            output["_aliases"] = cleanedAliases;
        }

        if (data.IsManual)
        {
            output["_manual"] = true;
        }

        return JsonSerializer.Serialize(output);
    }

    public static (string? UpdatedJson, bool Changed) Merge(
        string? existingJson,
        IReadOnlyDictionary<string, string>? incomingLocales,
        IReadOnlyCollection<string>? incomingAliases,
        bool overwriteExisting = false,
        bool overwriteManual = false,
        bool markManual = false)
    {
        var data = Parse(existingJson);
        if (data.IsManual && !overwriteManual && !markManual)
        {
            return (existingJson, false);
        }

        if (incomingLocales != null)
        {
            foreach (var (rawLocale, rawText) in incomingLocales)
            {
                var trimmed = rawText?.Trim();
                if (string.IsNullOrEmpty(trimmed)) continue;

                var locale = NormalizeLocaleKey(rawLocale);
                if (overwriteExisting || !data.Locales.ContainsKey(locale))
                {
                    data.Locales[locale] = trimmed;
                }
            }
        }

        if (incomingAliases != null)
        {
            foreach (var rawAlias in incomingAliases)
            {
                var trimmed = rawAlias?.Trim();
                if (!string.IsNullOrEmpty(trimmed))
                {
                    data.Aliases.Add(trimmed);
                }
            }
        }

        if (markManual)
        {
            data.IsManual = true;
        }

        var updated = Serialize(data);
        var changed = !string.Equals(existingJson, updated, StringComparison.Ordinal);
        return (updated, changed);
    }

    public static string NormalizeLocaleKey(string? locale)
    {
        if (string.IsNullOrWhiteSpace(locale))
        {
            return "zh-CN";
        }

        var normalized = locale.Trim().Replace('_', '-').ToLowerInvariant();
        if (normalized is "zh" or "zh-cn" or "zh-hans" or "cn" or "chs")
        {
            return "zh-CN";
        }
        if (normalized is "zh-tw" or "zh-hk" or "zh-hant" or "cht")
        {
            return "zh-TW";
        }
        if (normalized is "ja" or "ja-jp" or "jp")
        {
            return "ja";
        }
        if (normalized is "en" or "en-us" or "en-gb")
        {
            return "en";
        }

        return locale.Trim();
    }

    public static (string? Primary, List<string> Extras) SplitMultiValueText(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return (null, new List<string>());
        }

        var parts = raw.Split(SplitSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0)
        {
            return (null, new List<string>());
        }

        var primary = parts[0];
        var extras = parts.Length > 1 ? parts.Skip(1).ToList() : new List<string>();
        return (primary, extras);
    }
}
