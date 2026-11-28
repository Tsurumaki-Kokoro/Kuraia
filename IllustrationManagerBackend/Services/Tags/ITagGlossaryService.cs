using IllustrationManagerBackend.Application.Tags;

namespace IllustrationManagerBackend.Services.Tags;

public interface ITagGlossaryService
{
    string? EnrichDisplayNamesJson(string tagName, string? existingJson = null);

    Task<TagGlossaryStatusDto> GetStatusAsync(CancellationToken cancellationToken = default);

    Task<TagGlossaryApplyResultDto> UploadAndOptionallyApplyAsync(
        string originalFileName,
        Stream fileStream,
        string defaultLocale,
        bool applyImmediately,
        bool overwriteExisting,
        bool overwriteManual,
        CancellationToken cancellationToken = default);

    Task<TagGlossaryApplyResultDto> ReloadAndApplyAsync(
        bool overwriteExisting,
        bool overwriteManual,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteFileAsync(string fileName, CancellationToken cancellationToken = default);

    Task<(string Content, string ContentType, string FileName)> ExportUntranslatedAsync(
        string locale,
        string format,
        CancellationToken cancellationToken = default);
}
