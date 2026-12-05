using Hongdal.Branch.Domain;
using Hongdal.Branch.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Hongdal.Branch.Tests;

public class OwnerSeedTests
{
    [Fact]
    public void EnsureOwner_creates_once_and_code_verifies()
    {
        using var conn = new SqliteConnection("DataSource=:memory:"); conn.Open();
        using var db = new BranchDbContext(new DbContextOptionsBuilder<BranchDbContext>().UseSqlite(conn).Options);
        db.Database.EnsureCreated();
        var code = LoginCode.New(16);
        PublicSeed.EnsureOwner(db, "QkrCJ", LoginCode.Hash(code));
        var u = db.Users.Single();
        Assert.Equal(("qkrcj", Role.Owner), (u.Login, u.Role));
        Assert.True(LoginCode.Verify(code.Insert(4, "-"), u.CodeHash));
        PublicSeed.EnsureOwner(db, "other", LoginCode.Hash("X"));      // 이미 대표가 있으면 바꾸지 않음
        Assert.Single(db.Users);
    }

    // 저장소에 둔 해시가 대표에게 알려 준 코드와 맞는지(코드는 환경 변수로만 넣어 돌린다 — 저장소에 코드 없음)
    [Fact]
    public void Configured_hash_matches_given_code_when_provided()
    {
        var code = Environment.GetEnvironmentVariable("HONGDAL_OWNER_CODE_CHECK");
        if (string.IsNullOrEmpty(code)) return;
        var json = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "Branch.Web", "appsettings.json")));
        Assert.True(LoginCode.Verify(code, json.RootElement.GetProperty("Branch").GetProperty("OwnerCodeHash").GetString()));
    }
}
