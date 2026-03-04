using IllustrationManagerBackend.Services.Import.Models;

namespace IllustrationManagerBackend.Services.Import;

public interface IImportJobQueue
{
    ImportJob Enqueue();
    ImportJob? GetJob(Guid id);
    bool TryDequeue(out ImportJob? job);
}

