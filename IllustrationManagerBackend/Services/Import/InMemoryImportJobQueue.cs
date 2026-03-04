using System.Collections.Concurrent;
using System.Threading.Channels;
using IllustrationManagerBackend.Services.Import.Models;

namespace IllustrationManagerBackend.Services.Import;

public class InMemoryImportJobQueue : IImportJobQueue
{
    private readonly ConcurrentDictionary<Guid, ImportJob> _jobs = new();
    private readonly Channel<ImportJob> _channel = Channel.CreateUnbounded<ImportJob>();

    public ImportJob Enqueue()
    {
        var job = new ImportJob();
        _jobs[job.Id] = job;
        _channel.Writer.TryWrite(job);
        return job;
    }

    public ImportJob? GetJob(Guid id)
        => _jobs.TryGetValue(id, out var job) ? job : null;

    public bool TryDequeue(out ImportJob? job)
    {
        if (_channel.Reader.TryRead(out var j))
        {
            job = j;
            return true;
        }

        job = null;
        return false;
    }
}

