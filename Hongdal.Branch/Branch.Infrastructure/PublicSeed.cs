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
