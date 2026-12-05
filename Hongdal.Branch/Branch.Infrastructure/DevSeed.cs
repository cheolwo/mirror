using Hongdal.Branch.Domain;

namespace Hongdal.Branch.Infrastructure;

// 개발용 시험 자료 — 모두 꾸민 값이다(실제 기사님 · 전화번호 · 계좌 없음). 기사 01 실제 기록은 나중에 PC 안에서만 옮긴다.
public static class DevSeed
{
    public static void Run(BranchDbContext db, FieldProtector protector, TimeProvider clock, string? linksFile = null)
    {
        if (db.Businesses.Any()) return;
        var now = clock.GetUtcNow().UtcDateTime;
        db.Businesses.Add(new Business { Id = 1, Name = "홍달", StopLineKrw = 10_000_000, BufferPerSetKrw = 3_000_000 });
        // 자본금 장부 시험 자료(꾸민 값): 지사 자본 1,400만 투입 · 시작 비용
        var thisMonth = Kst.MonthOf(now); var monthsAgo = DateTime.ParseExact(thisMonth + "-01", "yyyy-MM-dd", null).AddMonths(-2).ToString("yyyy-MM");
        db.FixedCosts.Add(new FixedCost { Name = "서버(네이버 클라우드 Micro)", AmountKrw = 16_370, Cycle = CostCycle.Monthly, StartMonth = monthsAgo, Memo = "월 14,882원 + 부가세", CreatedAtUtc = now });
        db.FixedCosts.Add(new FixedCost { Name = "도메인 hongdal.kr", AmountKrw = 17_600, Cycle = CostCycle.Yearly, StartMonth = thisMonth, Memo = "첫해 · 다음 해부터 24,200원", CreatedAtUtc = now });
        db.FixedCosts.Add(new FixedCost { Name = "지사 폰 요금(시험)", AmountKrw = 11_000, Cycle = CostCycle.Monthly, StartMonth = thisMonth, CreatedAtUtc = now });
        // 지역 고르기 시험 자료(꾸민 값, 12-05): 대표 지도에 색이 보이게 희망 신청 몇 건
        var wishSeed = new (string Prov, string? Gu, string Band, int N)[] { ("11", "중랑구", "100~200건", 9), ("11", "동대문구", "100~200건", 5), ("11", "광진구", "100건 아래", 4),
            ("11", "노원구", "100~200건", 4), ("11", "성북구", "200건 넘게", 2), ("11", "강남구", "100~200건", 2), ("11", "관악구", "100건 아래", 2), ("31", null, "100~200건", 7), ("23", null, "100건 아래", 3), ("21", null, "100~200건", 2) };
        var wn = 0;
        foreach (var (prov, gu, band, n) in wishSeed)
            for (var i = 0; i < n; i++)
                db.RegionWishes.Add(new RegionWish { ProvinceCode = prov, District = gu, WeeklyBand = band, Times = i % 2 == 0 ? "저녁,주말" : "점심,저녁", Current = "배민커넥트", ClientKey = $"seed-{wn++}", CreatedAtUtc = now });
        // 지사장 신청 시험 자료(꾸민 값, 12-05): 새 신청 하나 · 지사장이 된 신청 하나(보낼 꾸러미 있음)
        BossApplication Boss(string name, string phone, string gu, BossStatus st, string zip, string addr) => new()
        {
            ClientKey = "seed-boss-" + gu, Status = st, NameProtected = protector.Protect("boss.name", name), PhoneProtected = protector.Protect("boss.phone", phone), PhoneLast4 = phone[^4..],
            ProvinceCode = "11", District = gu, WeeklyBand = "100~200건", Experience = "배민커넥트로 타요", Note = "시험 자료 — 꾸민 신청이에요",
            CardNameProtected = protector.Protect("boss.card", name), RecipientProtected = protector.Protect("boss.recipient", name), ShipPhoneProtected = protector.Protect("boss.shipphone", phone),
            ZipCode = zip, AddressProtected = protector.Protect("boss.address", addr), PrivacyAgreedAtUtc = now, CreatedAtUtc = now.AddDays(-2), UpdatedAtUtc = now,
        };
        var b1 = Boss("시험 지사장 가", "010-0000-0001", "광진구", BossStatus.New, "00000", "서울 시험구 시험로 1\n101호");
        var b2 = Boss("시험 지사장 나", "010-0000-0002", "동대문구", BossStatus.Approved, "00000", "서울 시험구 시험로 2\n202호");
        db.BossApplications.AddRange(b1, b2); db.SaveChanges();
        db.SupplyRequests.Add(new SupplyRequest { BossApplicationId = b2.Id, Items = "명함 200 · 기사님 카드 200 · 배달통 원방각 스티커 50 · 홀로그램 큰 스티커 20 · 홀로그램 작은 스티커 50",
            RecipientProtected = b2.RecipientProtected, PhoneProtected = b2.ShipPhoneProtected, ZipCode = b2.ZipCode, AddressProtected = b2.AddressProtected, CreatedAtUtc = now });
        db.CapitalEntries.Add(new CapitalEntry { OnDate = DateOnly.FromDateTime(Kst.ToKst(now)).AddDays(-30), Kind = CapitalKind.Deposit, AmountKrw = 14_000_000, Memo = "지사 자본 투입(시험)", CreatedByUserId = 1, CreatedAtUtc = now.AddDays(-30) });
        db.CapitalEntries.Add(new CapitalEntry { OnDate = DateOnly.FromDateTime(Kst.ToKst(now)).AddDays(-20), Kind = CapitalKind.Expense, AmountKrw = 450_000, Memo = "지급보증보험 · 스티커(시험)", CreatedByUserId = 1, CreatedAtUtc = now.AddDays(-20) });
        var names = new[] { (1, "중랑", "표준서울중랑A, 표준서울중랑B", "중랑구", BranchStatus.Open), (2, "동대문", "", "동대문구", BranchStatus.Preparing),
            (3, "광진", "", "광진구", BranchStatus.Preparing), (4, "노원", "", "노원구", BranchStatus.Preparing), (5, "구리 · 성북", "", "성북구", BranchStatus.Preparing) };
        foreach (var (n, name, areas, gus, status) in names)
            db.Branches.Add(new BranchOffice { Id = n, BusinessId = 1, Number = n, Name = name, Areas = areas, Districts = gus, Status = status,
                Intro = n == 1 ? "중랑구 일대 배달 지사 · 배달의민족" : null });
        db.MissionRules.Add(new MissionRule { Id = 1, Threshold = 100, BonusPerDeliveryKrw = 1_000, CapCompleted = 200, EffectiveFromUtc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc) });

        db.Users.Add(new AppUser { Id = 1, Login = "owner", Role = Role.Owner, DisplayName = "대표" });
        db.Users.Add(new AppUser { Id = 2, Login = "manager1", Role = Role.Manager, BranchId = 1, DisplayName = "중랑지사장" });
        var weekStart = MissionWeek.StartUtc(now);
        var random = new Random(20261201);
        for (var i = 1; i <= 6; i++)
        {
            var phone = $"010-0000-00{i:D2}";
            db.Riders.Add(new Rider { Id = i, DisplayName = $"기사 {i:D2}", NameProtected = protector.Protect("rider.name", $"시험기사{i}"),
                PhoneProtected = protector.Protect("rider.phone", phone), PhoneLast4 = phone[^4..], IncomeType = i == 6 ? IncomeType.BusinessInvoice : IncomeType.Withholding33,
                CreatedAtUtc = now.AddDays(-60), HomeBranchId = 1, State = RiderState.Active, JoinedAtUtc = now.AddDays(-60),
                AccountProtected = protector.Protect("rider.account", $"시험은행|000-0000-00{i:D2}|시험기사{i}"), AccountLast4 = $"00{i:D2}" });
            db.Memberships.Add(new RiderMembership { RiderId = i, BranchId = 1, FromUtc = now.AddDays(-60) });
            if (i == 5)
            {
                var r5 = db.Riders.Local.First(r => r.Id == 5);
                r5.Nationality = Nationality.Foreign; r5.VisaType = "F-6"; r5.StayUntil = DateOnly.FromDateTime(Kst.ToKst(now)).AddDays(400);
                r5.AlienRegNoProtected = protector.Protect("rider.alien-reg-no", "000000-0000000");      // 꾸민 값
                r5.BaeminForeignVerifiedAtUtc = now.AddDays(-40); r5.BaeminIdSentAtUtc = now.AddDays(-39);
            }
            db.Users.Add(new AppUser { Id = 10 + i, Login = $"rider{i:D2}", Role = Role.Rider, RiderId = i, DisplayName = $"기사 {i:D2}" });
            db.Consents.Add(new RiderConsent { RiderId = i, Kind = ConsentKind.PersonalData, Version = "privacy-2026-12-01-draft", AgreedAtUtc = now.AddDays(-60) });
            if (i is 1 or 2 or 3 or 5)
                db.Consents.Add(new RiderConsent { RiderId = i, Kind = ConsentKind.GiftReceive, Version = BranchServices.GiftConsentVersion, AgreedAtUtc = now.AddDays(-30) });
            // 이번 미션 주(수 06:00~)와 지난 주의 배달 — 1세트(680건) 연습용, 실제 권역 분포를 닮게: 주 약 255 · 180 · 130 · 95 · 60 · 35건
            var perDay = new[] { 24, 17, 12, 9, 6, 3 }[i - 1];
            for (var t = weekStart.AddDays(-7); t < now; t = t.AddHours(1))
            {
                var hour = Kst.ToKst(t).Hour;
                var busy = hour is >= 11 and <= 13 or >= 17 and <= 21 ? 2.2 : hour is >= 1 and <= 8 ? 0.1 : 0.7;
                var expected = perDay / 16.0 * busy;
                var count = random.NextDouble() < expected % 1 ? (int)expected + 1 : (int)expected;
                for (var k = 0; k < count; k++)
                    db.Deliveries.Add(new Delivery { BranchId = 1, RiderId = i, CompletedAtUtc = t.AddMinutes(random.Next(60)), FeeKrw = 3_000 + random.Next(0, 9) * 500,
                        StoreName = "시험 가게", Status = random.NextDouble() < 0.02 ? DeliveryStatus.Canceled : DeliveryStatus.Completed });
            }
        }
        // 관리수수료: 운영 가이드 기준 건당 300원(유효 처리 물량 · 수락률 80% 이상 + 28슬롯 중 25 달성일 때만) — 권역 · 금액은 계약서로 확인
        db.FeeRules.Add(new BranchFeeRule { BranchId = 1, Kind = FeeKind.PerDelivery, PerDeliveryKrw = 300, OwnerTopUpKrw = 300_000, WeeklyTargetOrders = 680, Confirmed = false, EffectiveFromUtc = now.AddDays(-60) });
        // 의무 확인 시험 자료: 기사 01~04 · 06은 확인 끝, 기사 05는 외국인(F-6) · 보험 만기 다가옴, 기사 06은 면허 확인 기한 지남
        var today = DateOnly.FromDateTime(Kst.ToKst(now));
        for (var i = 1; i <= 6; i++)
        {
            if (false) db.Compliance.Add(new RiderCompliance { RiderId = i, BranchId = 1, Kind = ComplianceKind.CriminalRecord, Passed = true, CheckedOn = today.AddDays(-60), CheckedByUserId = 2, Note = "범죄경력회보서(원본 보관 안 함)" });
            db.Compliance.Add(new RiderCompliance { RiderId = i, BranchId = 1, Kind = ComplianceKind.LicenseValidity, Passed = true, CheckedOn = today.AddDays(i == 6 ? -100 : -20), CheckedByUserId = 2, Note = "경찰청 안전운전 통합민원" });
            db.Compliance.Add(new RiderCompliance { RiderId = i, BranchId = 1, Kind = ComplianceKind.PaidTransportInsurance, Passed = true, CheckedOn = today.AddDays(-20), ValidUntil = i == 5 ? today.AddDays(9) : today.AddDays(200), CheckedByUserId = 2, Note = i % 2 == 0 ? "시간제보험(배민커넥트)" : "개인 유상운송보험 증권" });
        }
        db.Notices.Add(new BranchNotice { BranchId = 1, Title = "이번 주 홍달 미션", Body = "주 100건을 넘기면 넘긴 건마다 +1,000원(200건까지, 최대 10만 원). 수요일 06:00 기준으로 셉니다.", Pinned = true, CreatedByUserId = 2, CreatedAtUtc = now.AddDays(-2) });
        // 실제 단톡 · 디스코드 초대 주소는 공개 저장소에 두지 않는다: App_Data/real-links.txt(무시됨)가 있으면 그것을, 없으면 꾸민 예시 주소를 쓴다.
        SeedLinks(db, linksFile);
        // 소통 기록 시험 자료: 기사 01 · 03은 이번 달 이야기함, 02는 지난달, 나머지는 아직
        db.Contacts.Add(new ContactLog { BranchId = 1, RiderId = 1, AtUtc = now.AddHours(-5), Channel = ContactChannel.Meet, Note = "심야 오래 타서 피곤하다 함 · 주 1회 쉬기로", FollowUp = true, ByUserId = 2 });
        db.Contacts.Add(new ContactLog { BranchId = 1, RiderId = 3, AtUtc = now.AddHours(-2), Channel = ContactChannel.Kakao, Note = "보험 갱신 안내 — 다음 주 증권 보내 주기로", ByUserId = 2 });
        db.Contacts.Add(new ContactLog { BranchId = 1, RiderId = 2, AtUtc = now.AddDays(-40), Channel = ContactChannel.Call, Note = "광진 쪽도 타 보고 싶다 함", ByUserId = 2 });
        db.GiftProducts.Add(new GiftProduct { Id = 1, Name = "아메리카노 한 잔(시험 상품)", PriceKrw = 4_500 });
        db.GiftProducts.Add(new GiftProduct { Id = 2, Name = "카페라테 한 잔(시험 상품)", PriceKrw = 5_000 });
        db.GiftBudgets.Add(new GiftBudget { BranchId = 1, Month = Kst.MonthOf(now), AmountKrw = 100_000 });
        db.SaveChanges();
    }

    // 줄 꼴: 지사번호|KakaoChat 또는 Discord|제목|순서|주소
    internal static void SeedLinks(BranchDbContext db, string? linksFile)
    {
        var rows = linksFile is not null && File.Exists(linksFile)
            ? File.ReadAllLines(linksFile).Where(l => l.Contains('|') && !l.TrimStart().StartsWith('#')).ToArray()
            : new[] {
                "1|KakaoChat|홍달 중랑 기사님 단톡|99|https://open.kakao.com/o/EXAMPLE1",
                "4|KakaoChat|홍달 노원 기사님 단톡|99|https://open.kakao.com/o/EXAMPLE4",
                "3|KakaoChat|홍달 광진 기사님 단톡|99|https://open.kakao.com/o/EXAMPLE3",
                "4|KakaoChat|홍달 도봉 기사님 단톡|100|https://open.kakao.com/o/EXAMPLE4B",
                "3|KakaoChat|홍달 성동 기사님 단톡|100|https://open.kakao.com/o/EXAMPLE3B",
                "1|Discord|중랑방|100|https://discord.gg/EXAMPLE",
                "3|Discord|광진방|100|https://discord.com/channels/1/3",
                "4|Discord|노원방|100|https://discord.com/channels/1/4" };
        foreach (var row in rows)
        {
            var f = row.Split('|', 5);
            if (f.Length < 5 || !int.TryParse(f[0], out var branch) || !Enum.TryParse<LinkKind>(f[1], out var kind)) continue;
            db.BranchLinks.Add(new BranchLink { BranchId = branch, Kind = kind, Title = f[2], SortOrder = int.TryParse(f[3], out var o) ? o : 100, Url = f[4].Trim() });
        }
    }
}
