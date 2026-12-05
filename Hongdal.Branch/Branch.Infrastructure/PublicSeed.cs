using Hongdal.Branch.Domain;

namespace Hongdal.Branch.Infrastructure;

// 운영 서버를 처음 켤 때(빈 DB) 공개 소개 페이지에 필요한 것만 넣는다: 사업자 · 지사 이름 · 놀러오는 방 링크.
// 사람(계정 · 기사님) 자료는 넣지 않는다. 링크는 서버의 real-links.txt(저장소 밖)에서 읽는다.
// 12-02: 링크 파일이 있으면 켤 때마다 카톡방 · 디스코드 링크를 파일에 맞춘다(방을 바꾸면 파일만 고치고 다시 켜면 됨).
public static class PublicSeed
{
    public static void Run(BranchDbContext db, string? linksFile)
    {
        if (!db.Businesses.Any())
        {
            db.Businesses.Add(new Business { Id = 1, Name = "홍달", StopLineKrw = 10_000_000, BufferPerSetKrw = 3_000_000 });
            var names = new[] { (1, "중랑", "중랑구"), (2, "동대문", "동대문구"), (3, "광진", "광진구"), (4, "노원", "노원구"), (5, "구리 · 성북", "성북구") };
            foreach (var (n, name, gu) in names)
                db.Branches.Add(new BranchOffice { Id = n, BusinessId = 1, Number = n, Name = name, Districts = gu, Status = BranchStatus.Preparing });
            db.SaveChanges();
            DevSeed.SeedLinks(db, linksFile);
            db.SaveChanges();
            return;
        }
        SyncRoomLinks(db, linksFile);
    }

    // 대표가 아직 없을 때만 만든다(이미 있으면 아무것도 바꾸지 않음 — 코드는 대표가 로그인해서 바꿀 수 있게 따로)
    public static void EnsureOwner(BranchDbContext db, string? login, string? codeHash)
    {
        login = (login ?? "").Trim().ToLowerInvariant();
        if (login.Length == 0 || string.IsNullOrEmpty(codeHash) || !codeHash.StartsWith("pbkdf2$")) return;
        if (db.Users.Any(u => u.Role == Role.Owner) || db.Users.Any(u => u.Login == login)) return;
        db.Users.Add(new AppUser { Login = login, Role = Role.Owner, DisplayName = "대표", CodeHash = codeHash, CodeIssuedAtUtc = DateTime.UtcNow });
        db.SaveChanges();
    }

    internal static void SyncRoomLinks(BranchDbContext db, string? linksFile)
    {
        if (linksFile is null || !File.Exists(linksFile)) return;   // 파일이 없으면 DB에 있는 것을 그대로 둔다
        var old = db.BranchLinks.Where(l => l.Kind == LinkKind.KakaoChat || l.Kind == LinkKind.Discord).ToList();
        db.BranchLinks.RemoveRange(old);
        db.SaveChanges();
        DevSeed.SeedLinks(db, linksFile);
        db.SaveChanges();
    }
}
