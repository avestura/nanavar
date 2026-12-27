using System.Net.Http;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nanavar.Core;

namespace Nanavar.Tests;

[TestClass]
public class LibraryTests
{
    [TestMethod]
    public void RateBridgesBriefGapsThenClearsAfterAStall()
    {
        var rate = new TransferRate();
        Assert.AreEqual(0d, rate.Update(0.2, 0));
        Assert.IsTrue(rate.Update(0.4, 4096) > 0);
        Assert.IsTrue(rate.Update(1.5, 4096) > 0);
        Assert.IsTrue(rate.Update(2, 8192) > 0);
        Assert.AreEqual(0d, rate.Update(5.1, 8192));
        Assert.IsTrue(rate.Update(5.3, 9000) > 0);
    }

    [TestMethod]
    public void BatchRejectsInvalidInputAndResolvesNames()
    {
        var links = Batch.Links("https://test.invalid/a.zip https://test.invalid/a.zip#x\nhttps://test.invalid/a.zip?b=1");
        var library = new Library();
        var jobs = Batch.CreateDownloads(links, Path.GetTempPath(), library, library.Queues[0].Id, [], null, new()).ToArray();
        Assert.AreEqual(2, jobs.Length);
        Assert.AreNotEqual(jobs[0].LocalPath, jobs[1].LocalPath);
        Assert.AreEqual("_NUL.txt", Batch.FileName(new Uri("https://test.invalid/NUL.txt")));
        Assert.AreEqual("a_b", Batch.FileName(new Uri("https://test.invalid/a%2Fb")));
        Assert.ThrowsExactly<InputError>(() => Batch.Links("file:///private"));
        Assert.ThrowsExactly<InputError>(() => new TransferOptions { MaxMbps = 1, MinMbps = 2 }.Validate());
    }

    [TestMethod]
    public void RoundTripKeepsSecretsOutOfPlainTextAndRecoversPaused()
    {
        var directory = Directory.CreateTempSubdirectory("NanavarStore");
        try
        {
            var store = new LibraryStore(directory.FullName);
            var library = store.Load();
            library.Proxy = "http://test.invalid:3128";
            var t = Batch.CreateDownloads(Batch.Links("https://test.invalid/file?demo=1"), directory.FullName, library,
                library.Queues[0].Id, ["کار"], null, new()).Single();
            t.State = TransferState.InProgress;
            library.Transfers.Add(t);
            store.Save(library);
            Assert.IsFalse(File.ReadAllText(directory.GetFiles().Single().FullName).Contains("test.invalid"));
            var job = store.Load().Transfers.Single();
            Assert.AreEqual(TransferState.Paused, job.State);
            Assert.AreEqual("کار", job.Tags[0]);
            Assert.AreEqual(t.Remote, job.Remote);
        }
        finally { directory.Delete(true); }
    }

    private sealed class Waiting : ITransferEngine
    {
        public Task ExecuteAsync(Transfer job, Action<ProgressSample> report, CancellationToken token) =>
            Task.Delay(Timeout.Infinite, token);
    }

    [TestMethod]
    public async Task MissedScheduleStartsOnceAfterClockAndOffsetChanges()
    {
        var library = new Library();
        var due = new DateTimeOffset(2026, 11, 1, 1, 45, 0, TimeSpan.FromHours(-4));
        var job = Batch.CreateDownloads(Batch.Links("https://test.invalid/scheduled"), Path.GetTempPath(), library,
            library.Queues[0].Id, [], due.ToUniversalTime(), new()).Single();
        library.Transfers.Add(job);
        var manager = new QueueManager(library, new Waiting());
        manager.Tick(due.AddSeconds(-1).ToOffset(TimeSpan.FromHours(2)));
        Assert.AreEqual(0, manager.Active);
        // The local time at wake-up reads 01:15 after the daylight saving transition.
        manager.Tick(due.AddMinutes(30).ToOffset(TimeSpan.FromHours(-5)));
        Assert.AreEqual(TransferState.InProgress, job.State);
        manager.Tick(due.AddHours(-2));
        manager.Tick(due.AddHours(1));
        Assert.AreEqual(1, manager.Active);
        await manager.StopAsync();
    }

    [TestMethod]
    public async Task EnforcesLimitsWhileSchedulingAndStoppingQueues()
    {
        var library = new Library { GlobalLimit = 3 };
        var a = library.Queues.First();
        var b = new TransferQueue { Limit = 1 };
        a.Limit = 2;
        library.Queues.Add(b);
        var due = DateTimeOffset.UtcNow.AddHours(2);
        foreach (var queue in library.Queues)
            library.Transfers.AddRange(Batch.CreateDownloads(Batch.Links("https://test.invalid/a https://test.invalid/b https://test.invalid/c"),
                Path.GetTempPath(), library, queue.Id, [], queue == a ? null : due, new()));
        var manager = new QueueManager(library, new Waiting());
        manager.Tick(due.AddMinutes(-1));
        Assert.AreEqual(2, manager.Active);
        manager.Tick(due);
        Assert.AreEqual(3, manager.Active);
        Assert.AreEqual(1, library.Transfers.Count(t => manager.IsBusy(t) && t.QueueId == b.Id));
        manager.SetRunning(a, false);
        for (int i = 0; i < 100 && manager.Active > 1; i++)
        {
            await Task.Delay(10);
            manager.Tick(due);
        }
        Assert.AreEqual(1, manager.Active);
        manager.SetRunning(a, true);
        manager.Tick(due);
        Assert.AreEqual(3, manager.Active);
        await manager.StopAsync();
        Assert.AreEqual(0, manager.Active);
    }

    [TestMethod]
    public void ErrorSummariesExcludeSensitiveServerDetails()
    {
        var http = new HttpRequestException("private query", null, System.Net.HttpStatusCode.Forbidden);
        Assert.AreEqual("HTTP 403", QueueManager.Explain(new AggregateException(new InvalidOperationException("wrapper", http))));
        Assert.AreEqual("NetworkError", QueueManager.Explain(new HttpRequestException("private query", new IOException("details"))));
    }

    [TestMethod]
    public void ComparesStableReleaseTags()
    {
        Assert.IsTrue(Releases.IsNewer("v1.0.10", new Version(1, 0, 2)));
        Assert.IsFalse(Releases.IsNewer("v1.0.10-beta", new Version(1, 0, 2)));
    }
}
