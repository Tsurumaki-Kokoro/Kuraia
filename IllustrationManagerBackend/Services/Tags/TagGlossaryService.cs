using System.Text;
using System.Text.Json;
using IllustrationManagerBackend.Application.Tags;
using IllustrationManagerBackend.Configuration;
using IllustrationManagerBackend.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace IllustrationManagerBackend.Services.Tags;

public sealed class TagGlossaryService : ITagGlossaryService
{
    private readonly StorageOptions _storageOptions;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<TagGlossaryService> _logger;
    private readonly Lock _indexLock = new();

    private Dictionary<string, GlossaryEntry> _index = new(StringComparer.Ordinal);
    private List<TagGlossaryFileDto> _loadedFiles = new();
    private bool _isLoaded;

    public TagGlossaryService(
        IOptions<StorageOptions> storageOptions,
        IServiceScopeFactory scopeFactory,
        ILogger<TagGlossaryService> logger)
    {
        _storageOptions = storageOptions.Value;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public string? EnrichDisplayNamesJson(string tagName, string? existingJson = null)
    {
        EnsureLoaded();

        if (string.IsNullOrWhiteSpace(tagName))
        {
            return existingJson;
        }

        var entry = LookupEntry(tagName);
        if (entry == null)
        {
            return existingJson;
        }

        var (updated, _) = TagDisplayNameCodec.Merge(
            existingJson,
            entry.Locales,
            entry.Aliases,
            overwriteExisting: false,
            overwriteManual: false);

        return updated;
    }

    public async Task<TagGlossaryStatusDto> GetStatusAsync(CancellationToken cancellationToken = default)
    {
        EnsureLoaded();

        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var totalTags = await db.Tags.LongCountAsync(cancellationToken);
        var translatedTags = await db.Tags.LongCountAsync(t => t.DisplayNamesJson != null, cancellationToken);

        List<TagGlossaryFileDto> files;
        int entryCount;
        lock (_indexLock)
        {
            files = _loadedFiles.ToList();
            entryCount = _index.Count;
        }

        return new TagGlossaryStatusDto
        {
            Directory = ResolveGlossaryDirectory() ?? string.Empty,
            TotalLoadedEntries = entryCount,
            TotalTags = totalTags,
            TranslatedTags = translatedTags,
            UntranslatedTags = Math.Max(0, totalTags - translatedTags),
            Files = files
        };
    }

    public async Task<TagGlossaryApplyResultDto> UploadAndOptionallyApplyAsync(
        string originalFileName,
        Stream fileStream,
        string defaultLocale,
        bool applyImmediately,
        bool overwriteExisting,
        bool overwriteManual,
        CancellationToken cancellationToken = default)
    {
        var ext = Path.GetExtension(originalFileName).ToLowerInvariant();
        if (ext is not (".csv" or ".json"))
        {
            throw new ArgumentException("Only .csv and .json glossary files are supported.");
        }

        var directory = ResolveGlossaryDirectory()
            ?? throw new InvalidOperationException("Storage:DataRoot is not configured.");
        Directory.CreateDirectory(directory);

        var normalizedLocale = TagDisplayNameCodec.NormalizeLocaleKey(defaultLocale);
        var safeFileName = BuildStoredFileName(originalFileName, normalizedLocale, ext);
        var targetPath = Path.Combine(directory, safeFileName);
        var tempPath = $"{targetPath}.{Guid.NewGuid():N}.tmp";

        await using (var fs = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            await fileStream.CopyToAsync(fs, cancellationToken);
        }

        File.Move(tempPath, targetPath, overwrite: true);

        if (applyImmediately)
        {
            return await ReloadAndApplyAsync(overwriteExisting, overwriteManual, cancellationToken);
        }

        ReloadIndexFromDisk();
        lock (_indexLock)
        {
            return new TagGlossaryApplyResultDto
            {
                FilesLoaded = _loadedFiles.Count,
                DictionaryEntries = _index.Count
            };
        }
    }

    public async Task<TagGlossaryApplyResultDto> ReloadAndApplyAsync(
        bool overwriteExisting,
        bool overwriteManual,
        CancellationToken cancellationToken = default)
    {
        ReloadIndexFromDisk();

        Dictionary<string, GlossaryEntry> snapshot;
        int filesLoaded;
        lock (_indexLock)
        {
            snapshot = new Dictionary<string, GlossaryEntry>(_index, StringComparer.Ordinal);
            filesLoaded = _loadedFiles.Count;
        }

        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var result = new TagGlossaryApplyResultDto
        {
            FilesLoaded = filesLoaded,
            DictionaryEntries = snapshot.Count
        };

        var tags = await db.Tags.OrderBy(t => t.Id).ToListAsync(cancellationToken);
        result.TotalTagsScanned = tags.Count;

        foreach (var tag in tags)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var entry = LookupEntryInSnapshot(snapshot, tag.Name);
            if (entry == null)
            {
                result.TagsUnchanged++;
                continue;
            }

            var parsed = TagDisplayNameCodec.Parse(tag.DisplayNamesJson);
            if (parsed.IsManual && !overwriteManual)
            {
                result.TagsSkippedManual++;
                continue;
            }

            var (updatedJson, changed) = TagDisplayNameCodec.Merge(
                tag.DisplayNamesJson,
                entry.Locales,
                entry.Aliases,
                overwriteExisting: overwriteExisting,
                overwriteManual: overwriteManual);

            if (changed)
            {
                tag.DisplayNamesJson = updatedJson;
                result.TagsUpdated++;
            }
            else
            {
                result.TagsUnchanged++;
            }
        }

        if (result.TagsUpdated > 0)
        {
            await db.SaveChangesAsync(cancellationToken);
        }

        db.ChangeTracker.Clear();
        return result;
    }

    public Task<bool> DeleteFileAsync(string fileName, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(fileName) || Path.GetFileName(fileName) != fileName)
        {
            return Task.FromResult(false);
        }

        var directory = ResolveGlossaryDirectory();
        if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
        {
            return Task.FromResult(false);
        }

        var dirFull = Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var targetFull = Path.GetFullPath(Path.Combine(directory, fileName));
        var comparison = OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;

        if (!targetFull.StartsWith(dirFull, comparison) || !File.Exists(targetFull))
        {
            return Task.FromResult(false);
        }

        File.Delete(targetFull);
        ReloadIndexFromDisk();
        return Task.FromResult(true);
    }

    public async Task<(string Content, string ContentType, string FileName)> ExportUntranslatedAsync(
        string locale,
        string format,
        CancellationToken cancellationToken = default)
    {
        var normalizedLocale = TagDisplayNameCodec.NormalizeLocaleKey(locale);

        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var rows = await db.Tags
            .AsNoTracking()
            .Select(t => new
            {
                t.Name,
                t.Category,
                t.DisplayNamesJson,
                UsageCount = t.IllustrationTags.Count(it => !it.IsRejected && !it.Illustration.IsDeleted)
            })
            .OrderByDescending(t => t.UsageCount)
            .ThenBy(t => t.Name)
            .ToListAsync(cancellationToken);

        var untranslated = rows
            .Where(r => !TagDisplayNameCodec.Parse(r.DisplayNamesJson).Locales.ContainsKey(normalizedLocale))
            .ToList();

        if (string.Equals(format, "json", StringComparison.OrdinalIgnoreCase))
        {
            var dict = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var item in untranslated)
            {
                dict[item.Name] = string.Empty;
            }
            var json = JsonSerializer.Serialize(dict, new JsonSerializerOptions { WriteIndented = true });
            return (json, "application/json; charset=utf-8", $"untranslated-tags-{normalizedLocale}.json");
        }

        var sb = new StringBuilder();
        sb.Append("tag,").Append(normalizedLocale).AppendLine(",category,usage_count");
        foreach (var item in untranslated)
        {
            sb.Append(EscapeCsv(item.Name)).Append(',')
              .Append(',')
              .Append(EscapeCsv(item.Category ?? string.Empty)).Append(',')
              .Append(item.UsageCount)
              .AppendLine();
        }

        return (sb.ToString(), "text/csv; charset=utf-8", $"untranslated-tags-{normalizedLocale}.csv");
    }

    private void EnsureLoaded()
    {
        lock (_indexLock)
        {
            if (_isLoaded)
            {
                return;
            }
        }
        ReloadIndexFromDisk();
    }

    private void ReloadIndexFromDisk()
    {
        var directory = ResolveGlossaryDirectory();
        var nextIndex = new Dictionary<string, GlossaryEntry>(StringComparer.Ordinal);
        var nextFiles = new List<TagGlossaryFileDto>();

        if (!string.IsNullOrWhiteSpace(directory) && Directory.Exists(directory))
        {
            var filePaths = Directory.EnumerateFiles(directory, "*.*", SearchOption.TopDirectoryOnly)
                .Where(p => !Path.GetFileName(p).StartsWith('.') &&
                            (p.EndsWith(".csv", StringComparison.OrdinalIgnoreCase) || p.EndsWith(".json", StringComparison.OrdinalIgnoreCase)))
                .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
                .ToList();

            foreach (var filePath in filePaths)
            {
                try
                {
                    var fileInfo = new FileInfo(filePath);
                    var defaultLocale = InferDefaultLocaleFromFileName(fileInfo.Name);
                    var count = fileInfo.Extension.Equals(".json", StringComparison.OrdinalIgnoreCase)
                        ? LoadJsonFile(filePath, defaultLocale, nextIndex)
                        : LoadCsvFile(filePath, defaultLocale, nextIndex);

                    nextFiles.Add(new TagGlossaryFileDto
                    {
                        FileName = fileInfo.Name,
                        DefaultLocale = defaultLocale,
                        SizeBytes = fileInfo.Length,
                        EntryCount = count,
                        UpdatedAt = new DateTimeOffset(fileInfo.LastWriteTimeUtc, TimeSpan.Zero)
                    });
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to parse tag glossary file {FilePath}.", filePath);
                }
            }
        }

        lock (_indexLock)
        {
            _index = nextIndex;
            _loadedFiles = nextFiles;
            _isLoaded = true;
        }
    }

    private GlossaryEntry? LookupEntry(string tagName)
    {
        EnsureLoaded();
        lock (_indexLock)
        {
            return LookupEntryInSnapshot(_index, tagName);
        }
    }

    private static GlossaryEntry? LookupEntryInSnapshot(Dictionary<string, GlossaryEntry> snapshot, string tagName)
    {
        var key = NormalizeLookupKey(tagName);
        if (snapshot.TryGetValue(key, out var entry))
        {
            return entry;
        }

        var spaceKey = key.Replace('_', ' ');
        if (!string.Equals(spaceKey, key, StringComparison.Ordinal) && snapshot.TryGetValue(spaceKey, out entry))
        {
            return entry;
        }

        var underscoreKey = key.Replace(' ', '_');
        if (!string.Equals(underscoreKey, key, StringComparison.Ordinal) && snapshot.TryGetValue(underscoreKey, out entry))
        {
            return entry;
        }

        return null;
    }

    private static void AddToIndex(
        Dictionary<string, GlossaryEntry> index,
        string rawTag,
        IReadOnlyDictionary<string, string>? locales,
        IReadOnlyCollection<string>? aliases)
    {
        var key = NormalizeLookupKey(rawTag);
        if (string.IsNullOrEmpty(key))
        {
            return;
        }

        if (!index.TryGetValue(key, out var entry))
        {
            entry = new GlossaryEntry();
            index[key] = entry;
        }

        if (locales != null)
        {
            foreach (var (loc, val) in locales)
            {
                var trimmed = val?.Trim();
                if (!string.IsNullOrEmpty(trimmed))
                {
                    entry.Locales[TagDisplayNameCodec.NormalizeLocaleKey(loc)] = trimmed;
                }
            }
        }

        if (aliases != null)
        {
            foreach (var alias in aliases)
            {
                var trimmed = alias?.Trim();
                if (!string.IsNullOrEmpty(trimmed))
                {
                    entry.Aliases.Add(trimmed);
                }
            }
        }
    }

    private static int LoadJsonFile(string filePath, string defaultLocale, Dictionary<string, GlossaryEntry> index)
    {
        using var stream = File.OpenRead(filePath);
        using var doc = JsonDocument.Parse(stream);
        var count = 0;

        if (doc.RootElement.ValueKind == JsonValueKind.Object)
        {
            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                if (prop.Value.ValueKind == JsonValueKind.String)
                {
                    var (primary, extras) = TagDisplayNameCodec.SplitMultiValueText(prop.Value.GetString());
                    if (string.IsNullOrEmpty(primary)) continue;

                    AddToIndex(index, prop.Name, new Dictionary<string, string> { [defaultLocale] = primary }, extras);
                    count++;
                }
                else if (prop.Value.ValueKind == JsonValueKind.Object)
                {
                    if (TryExtractFromJsonObject(prop.Value, defaultLocale, out var locales, out var aliases))
                    {
                        AddToIndex(index, prop.Name, locales, aliases);
                        count++;
                    }
                }
            }
        }
        else if (doc.RootElement.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in doc.RootElement.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object) continue;
                var tagName = GetFirstStringProp(item, "tag", "name", "en_tag", "original");
                if (string.IsNullOrWhiteSpace(tagName)) continue;

                if (TryExtractFromJsonObject(item, defaultLocale, out var locales, out var aliases))
                {
                    AddToIndex(index, tagName, locales, aliases);
                    count++;
                }
            }
        }

        return count;
    }

    private static readonly HashSet<string> RecognizedJsonLocaleKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "zh", "zh-cn", "zh_cn", "zh-hans", "zh-tw", "zh-hk", "zh-hant", "cn", "chs", "cht",
        "ja", "ja-jp", "ja_jp", "jp",
        "en", "en-us", "en-gb",
        "translation", "translated", "display", "label"
    };

    private static bool TryExtractFromJsonObject(
        JsonElement obj,
        string defaultLocale,
        out Dictionary<string, string> locales,
        out List<string> aliases)
    {
        locales = new Dictionary<string, string>(StringComparer.Ordinal);
        aliases = new List<string>();

        foreach (var prop in obj.EnumerateObject())
        {
            var key = prop.Name.Trim().ToLowerInvariant();
            if (key is "aliases" or "_aliases" or "zh_aliases" or "jp_aliases" or "zh_synonyms" or "en_aliases" or "other_aliases" or "synonyms")
            {
                if (prop.Value.ValueKind == JsonValueKind.Array)
                {
                    foreach (var el in prop.Value.EnumerateArray())
                    {
                        if (el.ValueKind == JsonValueKind.String)
                        {
                            var (_, parts) = SplitAll(el.GetString());
                            aliases.AddRange(parts);
                        }
                    }
                }
                else if (prop.Value.ValueKind == JsonValueKind.String)
                {
                    var (_, parts) = SplitAll(prop.Value.GetString());
                    aliases.AddRange(parts);
                }
                continue;
            }

            if (prop.Value.ValueKind == JsonValueKind.String && RecognizedJsonLocaleKeys.Contains(key))
            {
                var targetLocale = key is "translation" or "translated" or "display" or "label"
                    ? defaultLocale
                    : TagDisplayNameCodec.NormalizeLocaleKey(prop.Name);

                var (primary, extras) = TagDisplayNameCodec.SplitMultiValueText(prop.Value.GetString());
                if (!string.IsNullOrEmpty(primary))
                {
                    locales[targetLocale] = primary;
                    aliases.AddRange(extras);
                }
            }
        }

        return locales.Count > 0 || aliases.Count > 0;
    }

    private static int LoadCsvFile(string filePath, string defaultLocale, Dictionary<string, GlossaryEntry> index)
    {
        using var reader = new StreamReader(filePath, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        var rows = ParseCsvRows(reader);
        if (rows.Count == 0)
        {
            return 0;
        }

        var count = 0;
        var firstRow = rows[0];
        var hasHeader = LooksLikeCsvHeader(firstRow);

        if (hasHeader)
        {
            var tagIdx = FindHeaderIndex(firstRow, "tag", "name", "en_tag", "danbooru", "key", "标签");
            if (tagIdx < 0) tagIdx = 0;
            var zhIdx = FindHeaderIndex(firstRow, "zh-cn", "zh_cn", "zh", "cn", "chinese", "translation", "translated", "zh-hans", "中文名", "简体中文");
            var jaIdx = FindHeaderIndex(firstRow, "ja", "ja-jp", "ja_jp", "jp", "japanese", "日文名", "日语名");
            var enIdx = FindHeaderIndex(firstRow, "en", "en-us", "english", "英文名");
            var aliasIndices = FindHeaderIndices(
                firstRow,
                "aliases", "alias", "zh_aliases", "zh_synonyms", "en_aliases", "other_aliases", "synonyms",
                "中文同义词", "英文别名", "日文/其他别名", "别名", "同义词");

            for (var i = 1; i < rows.Count; i++)
            {
                var row = rows[i];
                if (tagIdx >= row.Count || string.IsNullOrWhiteSpace(row[tagIdx])) continue;

                var locales = new Dictionary<string, string>(StringComparer.Ordinal);
                var aliases = new List<string>();

                if (zhIdx >= 0 && zhIdx < row.Count)
                {
                    var (p, ex) = TagDisplayNameCodec.SplitMultiValueText(row[zhIdx]);
                    if (!string.IsNullOrEmpty(p)) locales["zh-CN"] = p;
                    aliases.AddRange(ex);
                }
                if (jaIdx >= 0 && jaIdx < row.Count)
                {
                    var (p, ex) = TagDisplayNameCodec.SplitMultiValueText(row[jaIdx]);
                    if (!string.IsNullOrEmpty(p)) locales["ja"] = p;
                    aliases.AddRange(ex);
                }
                if (enIdx >= 0 && enIdx < row.Count && enIdx != tagIdx)
                {
                    var (p, ex) = TagDisplayNameCodec.SplitMultiValueText(row[enIdx]);
                    if (!string.IsNullOrEmpty(p)) locales["en"] = p;
                    aliases.AddRange(ex);
                }
                foreach (var aliasIdx in aliasIndices)
                {
                    if (aliasIdx < row.Count)
                    {
                        var (_, parts) = SplitAll(row[aliasIdx]);
                        aliases.AddRange(parts);
                    }
                }

                if (locales.Count > 0 || aliases.Count > 0)
                {
                    AddToIndex(index, row[tagIdx], locales, aliases);
                    count++;
                }
            }

            return count;
        }

        // Headerless CSV: supports 2-col (tag, translation), 3-col (tag, category/translation, ...),
        // and 4-col a1111-sd-webui-tagcomplete (tag, category, post_count, "alias1,alias2").
        foreach (var row in rows)
        {
            if (row.Count < 2 || string.IsNullOrWhiteSpace(row[0])) continue;

            string? rawValue = null;
            var extraAliases = new List<string>();

            if (row.Count >= 4 && int.TryParse(row[1].Trim(), out _))
            {
                rawValue = row[3];
            }
            else if (row.Count == 3 && int.TryParse(row[1].Trim(), out _))
            {
                rawValue = row[2];
            }
            else
            {
                rawValue = row[1];
                if (row.Count >= 3 && !string.IsNullOrWhiteSpace(row[2]))
                {
                    var (_, parts) = SplitAll(row[2]);
                    extraAliases.AddRange(parts);
                }
            }

            var (primary, extras) = PickPrimaryAndAliases(rawValue, defaultLocale);
            extraAliases.AddRange(extras);

            if (!string.IsNullOrEmpty(primary) || extraAliases.Count > 0)
            {
                var locales = string.IsNullOrEmpty(primary)
                    ? null
                    : new Dictionary<string, string> { [defaultLocale] = primary };
                AddToIndex(index, row[0], locales, extraAliases);
                count++;
            }
        }

        return count;
    }

    private static (string? Primary, List<string> Extras) PickPrimaryAndAliases(string? rawValue, string defaultLocale)
    {
        var (first, rest) = TagDisplayNameCodec.SplitMultiValueText(rawValue);
        if (string.IsNullOrEmpty(first))
        {
            return (null, new List<string>());
        }

        if (defaultLocale is "zh-CN" or "zh-TW" or "ja")
        {
            var all = new List<string>(1 + rest.Count) { first };
            all.AddRange(rest);
            var nonAscii = all.FirstOrDefault(s => s.Any(ch => ch > 127));
            if (nonAscii != null && !string.Equals(nonAscii, first, StringComparison.Ordinal))
            {
                all.Remove(nonAscii);
                return (nonAscii, all);
            }
        }

        return (first, rest);
    }

    private static (string? First, List<string> All) SplitAll(string? raw)
    {
        var (p, extras) = TagDisplayNameCodec.SplitMultiValueText(raw);
        if (string.IsNullOrEmpty(p))
        {
            return (null, new List<string>());
        }
        var all = new List<string>(1 + extras.Count) { p };
        all.AddRange(extras);
        return (p, all);
    }

    private static bool LooksLikeCsvHeader(List<string> row)
    {
        if (row.Count < 2) return false;
        var first = row[0].Trim().ToLowerInvariant();
        if (first is "tag" or "name" or "en_tag" or "danbooru" or "key" or "标签")
        {
            return true;
        }
        return row.Any(c => c.Trim().ToLowerInvariant() is
            "zh" or "zh-cn" or "zh_cn" or "ja" or "translation" or "aliases" or
            "中文名" or "中文同义词");
    }

    private static int FindHeaderIndex(List<string> headerRow, params string[] candidates)
    {
        for (var i = 0; i < headerRow.Count; i++)
        {
            var col = headerRow[i].Trim().ToLowerInvariant();
            if (candidates.Contains(col))
            {
                return i;
            }
        }
        return -1;
    }

    private static List<int> FindHeaderIndices(List<string> headerRow, params string[] candidates)
    {
        var indices = new List<int>();
        for (var i = 0; i < headerRow.Count; i++)
        {
            var col = headerRow[i].Trim().ToLowerInvariant();
            if (candidates.Contains(col))
            {
                indices.Add(i);
            }
        }
        return indices;
    }

    private static string? GetFirstStringProp(JsonElement obj, params string[] names)
    {
        foreach (var name in names)
        {
            if (obj.TryGetProperty(name, out var prop) && prop.ValueKind == JsonValueKind.String)
            {
                var val = prop.GetString();
                if (!string.IsNullOrWhiteSpace(val)) return val;
            }
        }
        return null;
    }

    private static List<List<string>> ParseCsvRows(TextReader reader)
    {
        var rows = new List<List<string>>();
        var currentRow = new List<string>();
        var currentField = new StringBuilder();
        var inQuotes = false;

        int ch;
        while ((ch = reader.Read()) != -1)
        {
            var c = (char)ch;
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (reader.Peek() == '"')
                    {
                        reader.Read();
                        currentField.Append('"');
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    currentField.Append(c);
                }
                continue;
            }

            if (c == '"')
            {
                inQuotes = true;
            }
            else if (c == ',')
            {
                currentRow.Add(currentField.ToString());
                currentField.Clear();
            }
            else if (c == '\r' || c == '\n')
            {
                if (c == '\r' && reader.Peek() == '\n')
                {
                    reader.Read();
                }

                currentRow.Add(currentField.ToString());
                currentField.Clear();
                if (currentRow.Any(f => !string.IsNullOrWhiteSpace(f)))
                {
                    rows.Add(currentRow);
                }
                currentRow = new List<string>();
            }
            else
            {
                currentField.Append(c);
            }
        }

        if (currentField.Length > 0 || currentRow.Count > 0)
        {
            currentRow.Add(currentField.ToString());
            if (currentRow.Any(f => !string.IsNullOrWhiteSpace(f)))
            {
                rows.Add(currentRow);
            }
        }

        return rows;
    }

    private static string NormalizeLookupKey(string raw)
    {
        return raw
            .Trim()
            .Replace("\\(", "(")
            .Replace("\\)", ")")
            .Replace("\\[", "[")
            .Replace("\\]", "]")
            .ToLowerInvariant();
    }

    private static string InferDefaultLocaleFromFileName(string fileName)
    {
        if (fileName.StartsWith("zh-CN__", StringComparison.OrdinalIgnoreCase)) return "zh-CN";
        if (fileName.StartsWith("zh-TW__", StringComparison.OrdinalIgnoreCase)) return "zh-TW";
        if (fileName.StartsWith("ja__", StringComparison.OrdinalIgnoreCase)) return "ja";
        if (fileName.StartsWith("en__", StringComparison.OrdinalIgnoreCase)) return "en";

        var lower = fileName.ToLowerInvariant();
        if (lower.Contains(".ja.") || lower.Contains("_ja.") || lower.Contains("jptag")) return "ja";
        if (lower.Contains(".en.") || lower.Contains("_en.")) return "en";
        return "zh-CN";
    }

    private static string BuildStoredFileName(string originalFileName, string normalizedLocale, string ext)
    {
        var stem = Path.GetFileNameWithoutExtension(originalFileName);
        var sanitized = new StringBuilder();
        foreach (var ch in stem)
        {
            if (char.IsLetterOrDigit(ch) || ch is '-' or '_' or '.')
            {
                sanitized.Append(ch);
            }
            else
            {
                sanitized.Append('_');
            }
        }

        var cleanStem = sanitized.ToString().Trim('_');
        if (string.IsNullOrWhiteSpace(cleanStem))
        {
            cleanStem = $"glossary_{DateTimeOffset.UtcNow:yyyyMMddHHmmss}";
        }

        var prefix = $"{normalizedLocale}__";
        if (!cleanStem.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            cleanStem = prefix + cleanStem;
        }

        return cleanStem + ext;
    }

    private string? ResolveGlossaryDirectory()
    {
        var dataRoot = _storageOptions.ResolveDataRoot();
        if (string.IsNullOrWhiteSpace(dataRoot))
        {
            return null;
        }

        return Path.Combine(dataRoot, "dictionaries");
    }

    private static string EscapeCsv(string value)
    {
        if (value.Contains('"') || value.Contains(',') || value.Contains('\n') || value.Contains('\r'))
        {
            return $"\"{value.Replace("\"", "\"\"")}\"";
        }
        return value;
    }

    private sealed class GlossaryEntry
    {
        public Dictionary<string, string> Locales { get; } = new(StringComparer.Ordinal);
        public HashSet<string> Aliases { get; } = new(StringComparer.OrdinalIgnoreCase);
    }
}
