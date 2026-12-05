using System.Security.Cryptography;
using Hongdal.Branch.Domain;
using Hongdal.Branch.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Hongdal.Branch.Tests;

public class RiderApplyServiceTests
{
    [Fact]
    public async Task Apply_encrypts_and_manager_sees_only_own_districts()
    {
        using var conn = new SqliteConnection("DataSource=:memory:"); conn.Open();
        using var db = new BranchDbContext(new DbContextOptionsBuilder<BranchDbContext>().UseSqlite(conn).Options);
        db.Database.EnsureCreated(); SchemaAdd.EnsureNewTables(db);
        db.Branches.Add(new BranchOffice { Id = 1, Number = 1, Name = "중랑", Districts = "중랑구,동대문구" });
        db.Branches.Add(new BranchOffice { Id = 2, Number = 2, Name = "노원", Districts = "노원구" });
        await db.SaveChangesAsync();
        var a = new RiderApplyService(db, new FieldProtector(RandomNumberGenerator.GetBytes(32)), TimeProvider.System);
        var f = new ApplyForm("홍길동", "010-1234-5678", "11", "중랑구", "100~200건", "배민커넥트", ["저녁", "주말", "아무거나"], RiderApplyService.Vehicles[0], "1월부터", null, true);
        Assert.NotNull(await a.SubmitAsync("k", f with { Privacy = false }));
        Assert.NotNull(await a.SubmitAsync("k", f with { Times = [] }));
        Assert.Null(await a.SubmitAsync("k", f));
        Assert.Null(await a.SubmitAsync("k", f with { District = "동대문구" }));         // 새 신청이면 고치기
        var row = db.RiderApplications.Single();
        Assert.Equal("저녁,주말", row.Times);
        Assert.DoesNotContain("홍길동", row.NameProtected); Assert.Equal("5678", row.PhoneLast4);

        var jungnang = new Actor(2, Role.Manager, 1, null, "중랑 지사장");
        var nowon = new Actor(3, Role.Manager, 2, null, "노원 지사장");
        Assert.Equal("홍길동", (await a.ListAsync(jungnang)).Single().Name);
        Assert.Empty(await a.ListAsync(nowon));
        await Assert.ThrowsAsync<InvalidOperationException>(() => a.SetStatusAsync(nowon, row.Id, ApplyStatus.Invited, null));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => a.ListAsync(new Actor(4, Role.Rider, 1, null, "기사")));
        await a.SetStatusAsync(jungnang, row.Id, ApplyStatus.Talking, "통화함");
        Assert.NotNull(await a.SubmitAsync("k", f));                                      // 이야기 시작 뒤에는 못 고침
        Assert.Single(await a.ListAsync(new Actor(1, Role.Owner, null, null, "대표")));
    }
}
