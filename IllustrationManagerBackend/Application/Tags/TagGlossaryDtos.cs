namespace IllustrationManagerBackend.Application.Tags;

public sealed class TagGlossaryFileDto
{
    public string FileName { get; set; } = string.Empty;
    public string DefaultLocale { get; set; } = "zh-CN";
    public long SizeBytes { get; set; }
    public int EntryCount { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class TagGlossaryStatusDto
{
    public string Directory { get; set; } = string.Empty;
    public int TotalLoadedEntries { get; set; }
    public long TotalTags { get; set; }
    public long TranslatedTags { get; set; }
    public long UntranslatedTags { get; set; }
    public List<TagGlossaryFileDto> Files { get; set; } = new();
}

public sealed class TagGlossaryApplyRequest
{
    public bool OverwriteExisting { get; set; }
    public bool OverwriteManual { get; set; }
}

public sealed class TagGlossaryApplyResultDto
{
    public int FilesLoaded { get; set; }
    public int DictionaryEntries { get; set; }
    public int TotalTagsScanned { get; set; }
    public int TagsUpdated { get; set; }
    public int TagsSkippedManual { get; set; }
    public int TagsUnchanged { get; set; }
}
