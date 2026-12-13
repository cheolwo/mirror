using System.Security.Cryptography;
using Hongdal.Branch.Domain;
using Hongdal.Branch.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Hongdal.Branch.Tests;

public class RiderApplicationAlertTests
{
    [Fact]
    public async Task Provider_acceptance_is_checked_and_ambiguous_send_is_not_repeated()
    {
        using var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();
        using var db = new BranchDbContext(new DbContextOptionsBuilder<BranchDbContext>().UseSqlite(conn).Options);
        db.Database.EnsureCreated();
        var accepted = new RiderApplicationAlert();
        var timeout = new RiderApplicationAlert();
        db.RiderApplications.AddRange(new RiderApplication { Alert = accepted }, new RiderApplication { Alert = timeout });
        await db.SaveChangesAsync();

        var clock = new TestClock();
        var gateway = new TestAlimtalk();
        var dispatch = new RiderApplicationAlertDispatch(db, gateway, clock, NullLogger<RiderApplicationAlertDispatch>.Instance);
        await dispatch.RunOnceAsync(default);
        await dispatch.RunOnceAsync(default);
        Assert.Equal(2, gateway.SendCount);
        var queued = await db.RiderApplicationAlerts.AsNoTracking().ToListAsync();
        Assert.All(queued, a => Assert.Equal(RiderApplicationAlertStatus.Checking, a.Status));
        Assert.Equal("test-receipt", queued.Single(a => a.RequestNumber == accepted.RequestNumber).ProviderReceipt);
        Assert.Null(queued.Single(a => a.RequestNumber == timeout.RequestNumber).ProviderReceipt);

        clock.Now += TimeSpan.FromMinutes(1);
        await dispatch.RunOnceAsync(default);
        Assert.Equal(new[] { "test-receipt" }, gateway.Checks);
        clock.Now += TimeSpan.FromHours(1);
        await dispatch.RunOnceAsync(default);
        var finished = await db.RiderApplicationAlerts.AsNoTracking().ToDictionaryAsync(a => a.RequestNumber, a => a.Status);
        Assert.Equal(RiderApplicationAlertStatus.Delivered, finished[accepted.RequestNumber]);
        Assert.Equal(RiderApplicationAlertStatus.Unconfirmed, finished[timeout.RequestNumber]);
        Assert.Equal(2, gateway.SendCount);
    }

    [Fact]
    public async Task New_alert_table_keeps_existing_applications_without_backfill()
    {
        using var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();
        using var db = new BranchDbContext(new DbContextOptionsBuilder<BranchDbContext>().UseSqlite(conn).Options);
        db.Database.EnsureCreated();
        db.RiderApplications.Add(new RiderApplication());
        await db.SaveChangesAsync();
        await db.Database.ExecuteSqlRawAsync("DROP TABLE rider_application_alert");
        SchemaAdd.EnsureNewTables(db);
        SchemaAdd.EnsureNewTables(db);

        Assert.Single(db.RiderApplications);
        Assert.Empty(db.RiderApplicationAlerts);
    }

    [Fact]
    public async Task Two_concurrent_submissions_for_one_browser_create_one_notification()
    {
        var database = Path.Combine(Path.GetTempPath(), $"hongdal-apply-{Guid.NewGuid():N}.db");
        var connection = new SqliteConnectionStringBuilder { DataSource = database, Pooling = false };
        var options = new DbContextOptionsBuilder<BranchDbContext>().UseSqlite(connection.ToString()).Options;
        var protector = new FieldProtector(RandomNumberGenerator.GetBytes(32));
        var form = new ApplyForm("시험기사", "010-0000-0000", "11", "중랑구", "100~200건", "배민커넥트", [],
            RiderApplyService.Vehicles[0], RiderApplyService.Starts[0], null, true);
        try
        {
            await using var setup = new BranchDbContext(options);
            await setup.Database.EnsureCreatedAsync();
            using var barrier = new Barrier(2);
            Task<string?> SubmitAsync() => Task.Run(async () =>
            {
                await using var context = new BranchDbContext(options);
                var apply = new RiderApplyService(context, protector, TimeProvider.System);
                Assert.True(barrier.SignalAndWait(TimeSpan.FromSeconds(10)));
                return await apply.SubmitAsync("same-browser", form);
            });

            Assert.All(await Task.WhenAll(SubmitAsync(), SubmitAsync()), Assert.Null);
            Assert.Single(setup.RiderApplications);
            Assert.Single(setup.RiderApplicationAlerts);
        }
        finally
        {
            File.Delete(database);
        }
    }

    private sealed class TestClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 13, 10, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class TestAlimtalk : IRiderApplicationAlimtalk
    {
        public int SendCount { get; private set; }
        public List<string> Checks { get; } = [];

        public Task<string?> SendAsync(CancellationToken stop)
        {
            SendCount++;
            if (SendCount == 2) throw new TaskCanceledException();
            return Task.FromResult<string?>("test-receipt");
        }

        public Task<RiderApplicationAlertStatus> CheckAsync(string messageId, CancellationToken stop)
        {
            Checks.Add(messageId);
            return Task.FromResult(RiderApplicationAlertStatus.Delivered);
        }
    }
}
