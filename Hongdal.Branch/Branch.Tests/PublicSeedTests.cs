using System.Security.Cryptography;
using Hongdal.Branch.Domain;
using Hongdal.Branch.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Hongdal.Branch.Tests;

// 12-02: 공개 소개 페이지는 통합 놀러오는 방(카톡 1 · 디스코드 1)만 보이고, 링크 파일을 고치면 다시 켤 때 바뀐다.
public class PublicSeedTests
{
    [Fact]
    public async Task Links_file_replaces_rooms_on_restart()
    {
        using var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();
        using var db = new BranchDbContext(new DbContextOptionsBuilder<BranchDbContext>().UseSqlite(conn).Options);
        db.Database.EnsureCreated();
        var file = Path.GetTempFileName();
        try
        {
            File.WriteAllLines(file, ["1|KakaoChat|중랑방|99|https://open.kakao.com/o/OLD1", "3|KakaoChat|광진방|99|https://open.kakao.com/o/OLD3"]);
            PublicSeed.Run(db, file);
            var svc = new BranchServices(db, new FieldProtector(RandomNumberGenerator.GetBytes(32)), new DryRunGiftSender(), TimeProvider.System);
            Assert.Equal(2, (await svc.HangoutRoomsAsync()).Count);

            File.WriteAllLines(file, ["# 통합방", "1|KakaoChat|홍달 놀러오는 방|1|https://open.kakao.com/o/ONE", "1|Discord|홍달 놀러오는 방|2|https://discord.gg/ONE"]);
            PublicSeed.Run(db, file);   // 다시 켬
            var rooms = await svc.HangoutRoomsAsync();
            Assert.Equal(2, rooms.Count);
            Assert.Equal([LinkKind.KakaoChat, LinkKind.Discord], rooms.Select(r => r.Kind));
            Assert.All(rooms, r => Assert.EndsWith("/ONE", r.Url));
            Assert.Equal(5, db.Branches.Count());
        }
        finally { File.Delete(file); }
    }
}
