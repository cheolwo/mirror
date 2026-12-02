using Hongdal.Branch.Domain;
using Microsoft.EntityFrameworkCore;

namespace Hongdal.Branch.Infrastructure;

// 매일 백업(12-01 23:51 「백업 · 열쇠 보관 준비」) — 새벽 4시(KST)가 지나면 하루 한 번 DB 전체를 한 파일로 떠 둔다.
// SQLite VACUUM INTO: 쓰는 중에도 일관된 사본이 나온다. 14일치만 남기고 지움.
// 계좌 · 실명은 DB 안에서 이미 암호화돼 있어 백업 파일만으로는 못 읽는다(열쇠는 서버 밖에 따로 보관 — DEPLOY.md).
public sealed class DbBackup(string dir)
{
    public const int Hour = 4;
    public const int Keep = 14;
    public string Dir { get; } = dir;

    public sealed record Status(DateOnly? LastDay, int Count);

    public async Task<string?> RunOnceAsync(BranchDbContext db, DateTime nowUtc, CancellationToken ct = default)
    {
        var local = Kst.ToKst(nowUtc);
        if (local.Hour < Hour) return null;
        Directory.CreateDirectory(Dir);
        var file = Path.Combine(Dir, $"branch-{local:yyyyMMdd}.db");
        if (File.Exists(file)) return null;
        var tmp = file + ".tmp";
        if (File.Exists(tmp)) File.Delete(tmp);
        await db.Database.ExecuteSqlRawAsync("VACUUM INTO {0}", [tmp], ct);
        File.Move(tmp, file);
        foreach (var old in Files().Skip(Keep)) File.Delete(old);
        return file;
    }

    public Status Read()
    {
        var files = Files().ToList();
        if (files.Count == 0) return new(null, 0);
        var name = Path.GetFileNameWithoutExtension(files[0]);   // branch-20261202
        return new(DateOnly.TryParseExact(name[7..], "yyyyMMdd", out var d) ? d : null, files.Count);
    }

    private IEnumerable<string> Files() =>
        Directory.Exists(Dir) ? Directory.GetFiles(Dir, "branch-*.db").OrderByDescending(f => f, StringComparer.Ordinal) : [];
}
