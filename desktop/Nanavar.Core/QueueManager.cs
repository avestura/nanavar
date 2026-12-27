using System.Diagnostics;
using System.Net;

namespace Nanavar.Core;

// Estimate the payload rate over three seconds of monotonic time. The short
// low-pass filter softens changes when a burst leaves the rolling window.
internal sealed class TransferRate
{
    private readonly Queue<(double Time, long Bytes)> history = new([(0, 0)]);
    private double lastTime;
    private double speed;

    public double Update(double seconds, long bytes)
    {
        double delta = seconds - lastTime;
        if (delta < 0.1) return speed;
        lastTime = seconds;
        history.Enqueue((seconds, bytes));
        while (history.Count > 1 && seconds - history.Peek().Time > 3) history.Dequeue();
        var first = history.Peek();
        if (bytes <= first.Bytes) return speed = 0;
        double average = (bytes - first.Bytes) / (seconds - first.Time);
        speed = speed == 0 ? average : speed + (average - speed) * (1 - Math.Exp(-delta / 0.45));
        return speed;
    }
}

// All library mutations are serialized on the host's dispatcher. A worker only
// publishes an immutable sample, so high throughput cannot flood the UI queue.
public sealed class QueueManager(Library library, ITransferEngine engine)
{
    private sealed class Run(Transfer job)
    {
        public Transfer Job { get; } = job;
        public CancellationTokenSource Stop { get; } = new();
        public Task Work { get; set; } = Task.CompletedTask;
        public volatile ProgressSample? Sample;
        private readonly TransferRate rate = new();
        private readonly Stopwatch clock = Stopwatch.StartNew();

        public void Read()
        {
            if (Sample is not { } s) return;
            Job.Total = s.Total;
            Job.Bytes = s.Bytes;
            Job.ReceivedBytes = s.ReceivedBytes ?? s.Bytes;
            Job.Streaming = s.Streaming;
            Job.Blocks = s.Blocks;
            Job.Retries = s.Retries;
            Job.PeerBytes = s.PeerBytes;
            Job.Speed = rate.Update(clock.Elapsed.TotalSeconds, s.NetworkBytes);
        }
    }

    private readonly Dictionary<Guid, Run> active = [];
    private int cursor;
    private bool stopping;
    public int Active => active.Count;

    public void Pause(Transfer job)
    {
        if (active.TryGetValue(job.Id, out var run))
        {
            job.State = TransferState.Pausing;
            run.Stop.Cancel();
        }
        else if (job.State is TransferState.Queued or TransferState.Scheduled)
            job.State = TransferState.Paused;
    }

    public void Resume(Transfer job, bool startNow = false)
    {
        if (active.ContainsKey(job.Id) || job.State == TransferState.Done) return;
        if (startNow) job.StartAt = null;
        job.Error = null;
        job.State = job.StartAt > DateTimeOffset.UtcNow ? TransferState.Scheduled : TransferState.Queued;
    }

    public void SetRunning(TransferQueue queue, bool running)
    {
        queue.Running = running;
        if (!running)
        {
            foreach (var run in active.Values.Where(r => r.Job.QueueId == queue.Id && r.Job.State == TransferState.InProgress))
            {
                run.Job.State = TransferState.Queued;
                run.Stop.Cancel();
            }
        }
    }

    public bool IsBusy(Transfer job) => active.ContainsKey(job.Id);

    public bool Tick(DateTimeOffset now)
    {
        bool changed = false;
        foreach (var run in active.Values.ToArray())
        {
            run.Read();
            if (!run.Work.IsCompleted) continue;
            changed = true;
            run.Read();
            var job = run.Job;
            job.Speed = 0;
            job.ReceivedBytes = 0;
            if (run.Work.IsCompletedSuccessfully)
            {
                job.Total ??= job.Bytes;
                job.Bytes = job.Total.Value;
                job.State = TransferState.Done;
            }
            else if (run.Stop.IsCancellationRequested)
            {
                job.State = job.State == TransferState.Queued ? TransferState.Queued : TransferState.Paused;
            }
            else
            {
                job.State = TransferState.Error;
                job.Error = Explain(run.Work.Exception);
            }
            run.Stop.Dispose();
            active.Remove(job.Id);
        }
        if (stopping) return changed;
        foreach (var job in library.Transfers.Where(t => t.State == TransferState.Scheduled && t.StartAt <= now))
        {
            job.State = TransferState.Queued;
            changed = true;
        }
        // Rotate the first eligible queue after each start. Count cancelling workers
        // against both caps until all their handles and sockets have closed.
        int skipped = 0;
        while (active.Count < library.GlobalLimit && skipped < library.Queues.Count)
        {
            cursor %= library.Queues.Count;
            var queue = library.Queues[cursor++];
            skipped++;
            if (!queue.Running || active.Values.Count(r => r.Job.QueueId == queue.Id) >= queue.Limit) continue;
            var job = library.Transfers.FirstOrDefault(t => t.QueueId == queue.Id &&
                t.State == TransferState.Queued && !active.ContainsKey(t.Id) &&
                (!t.Options.Share || !active.Values.Any(r => r.Job.Options.Share && r.Job.Options.Port == t.Options.Port)));
            if (job == null) continue;
            skipped = 0;
            changed = true;
            job.State = TransferState.InProgress;
            job.Error = null;
            var run = new Run(job);
            active.Add(job.Id, run);
            run.Work = Task.Run(() => engine.ExecuteAsync(job, sample => run.Sample = sample, run.Stop.Token));
        }
        return changed;
    }

    public async Task StopAsync()
    {
        stopping = true;
        foreach (var run in active.Values.Where(r => r.Job.State == TransferState.InProgress))
            Pause(run.Job);
        await Task.WhenAll(active.Values.Select(r => r.Work)).ConfigureAwait(
            ConfigureAwaitOptions.ContinueOnCapturedContext | ConfigureAwaitOptions.SuppressThrowing);
        Tick(DateTimeOffset.UtcNow);
    }

    // Never retain exception text from a remote server. It can include SAS tokens.
    public static string Explain(Exception? exception) => exception switch
    {
        AggregateException group => Explain(group.Flatten().InnerExceptions.FirstOrDefault(e => e is not OperationCanceledException)
            ?? group.InnerException),
        InputError error => error.Message,
        HttpRequestException { StatusCode: { } code } => $"HTTP {(int)code}",
        HttpRequestException => "NetworkError",
        UnauthorizedAccessException => "AccessDenied",
        InvalidDataException or System.Text.Json.JsonException => "IntegrityError",
        IOException => "DiskError",
        TimeoutException or OperationCanceledException => "TimedOut",
        { InnerException: { } inner } => Explain(inner),
        _ => "TransferError"
    };
}
