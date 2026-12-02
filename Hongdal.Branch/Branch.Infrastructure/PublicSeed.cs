using Hongdal.Branch.Domain;

namespace Hongdal.Branch.Infrastructure;

// 운영 서버를 처음 켤 때(빈 DB) 공개 소개 페이지에 필요한 것만 넣는다: 사업자 · 지사 이름 · 놀러오는 방 링크.
// 사람(계정 · 기사님) 자료는 넣지 않는다. 링크는 서버의 App_Data/real-links.txt(저장소 밖)에서 읽는다.
public static class PublicSeed
{
    public static void Run(BranchDbContext db, string? linksFile)
    {
        if (db.Businesses.Any()) return;
        db.Businesses.Add(new Business { Id = 1, Name = "홍달", StopLineKrw = 10_000_000, BufferPerSetKrw = 3_000_000 });
        var names = new[] { (1, "중랑", "중랑구"), (2, "동대문", "동대문구"), (3, "광진", "광진구"), (4, "노원", "노원구"), (5, "구리 · 성북", "성북구") };
        foreach (var (n, name, gu) in names)
            db.Branches.Add(new BranchOffice { Id = n, BusinessId = 1, Number = n, Name = name, Districts = gu, Status = BranchStatus.Preparing });
        DevSeed.SeedLinks(db, linksFile);
        db.SaveChanges();
    }
}
