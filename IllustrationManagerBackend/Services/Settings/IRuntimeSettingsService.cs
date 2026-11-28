using IllustrationManagerBackend.Application.Settings;
using IllustrationManagerBackend.Configuration;

namespace IllustrationManagerBackend.Services.Settings;

public interface IRuntimeSettingsService
{
    Task InitializeAsync(CancellationToken cancellationToken = default);

    AutomationOptions GetEffectiveAutomation();
    (bool AutoTagOnImport, bool AutoPixivSyncOnImport) GetEffectiveStorageRootPolicy(
        string rootName,
        bool defaultAutoTag,
        bool defaultAutoPixiv);
    AutoTaggingOptions GetEffectiveAutoTagging();
    PixivOptions GetEffectivePixiv();

    Task WaitForChangeAsync(CancellationToken cancellationToken = default);
    CancellationToken GetChangeToken();

    Task<RuntimeSettingsDto> GetSettingsDtoAsync(CancellationToken cancellationToken = default);
    Task<RuntimeSettingsDto> UpdateAsync(UpdateRuntimeSettingsRequest request, CancellationToken cancellationToken = default);
    Task<RuntimeSettingsDto> ResetAsync(string section, CancellationToken cancellationToken = default);
}
