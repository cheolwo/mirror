using Hongdal.Branch.Domain;
using Microsoft.EntityFrameworkCore;

namespace Hongdal.Branch.Infrastructure;

// 지사장 달력 — 날마다 할 일(사용자 12-01 21:18 「달력에 일자별로 해야 할 일 · 확인할 것」).
// 자동 할 일 = 배민 운영 가이드 · 세금 일정 · 우리 앱 자료(기사 확인 기한 · 대기 중인 신청)에서 규칙으로 만든다.
// 날짜가 계약 · 세무사 확인 전인 것은 Check = true(「확인 필요」 칩).
public enum CalKind { Baemin = 1, Pay = 2, Tax = 3, Rider = 4, Talk = 5, Mine = 9 }

public sealed record CalItem(string Key, string Title, CalKind Kind, string? Href, bool Done, bool Checkable = true, bool Check = false, long? TaskId = null, string? Note = null);

public sealed class ManagerCalendar(BranchDbContext db, BranchServices s, JoinService join, TimeProvider clock)
{
    private DateTime NowUtc => clock.GetUtcNow().UtcDateTime;
    public DateOnly Today => DateOnly.FromDateTime(Kst.ToKst(NowUtc));

    public static string KindName(CalKind k) => k switch { CalKind.Baemin => "배민", CalKind.Pay => "정산", CalKind.Tax => "세금", CalKind.Rider => "기사", CalKind.Talk => "소통", _ => "내 일" };

    // 한 달 치(앞뒤로 화면에 보이는 날까지) — from ~ to 포함
    public async Task<Dictionary<DateOnly, List<CalItem>>> RangeAsync(Actor actor, int branchId, DateOnly from, DateOnly to)
    {
        actor.EnsureCanManageBranch(branchId);
        if (actor.Role == Role.Rider) throw new ScopeViolationException("지사장 · 대표만 봅니다.");
        var map = new Dictionary<DateOnly, List<CalItem>>();
        void Add(DateOnly d, CalItem it) { if (d < from || d > to) return; (map.TryGetValue(d, out var l) ? l : map[d] = []).Add(it); }

        var period = StickerCadence.PeriodOf((await db.Branches.Where(b => b.Id == branchId).Select(b => (BranchGrade?)b.Grade).FirstOrDefaultAsync()) ?? BranchGrade.Bronze);
        for (var d = from; d <= to; d = d.AddDays(1))
        {
            foreach (var it in Rules(d)) Add(d, it);
            if (StickerCadence.IsSendDay(period, d))
                Add(d, new("sticker-coffee", $"홍달 스티커 기사님께 커피({StickerCadence.PeriodName(period)}) — 응원 선물 「스티커 기사님」 규칙", CalKind.Talk, $"/manager/gifts?kind=3&date={d:yyyy-MM-dd}", false));
        }

        // 기사 확인 기한(면허 효력 · 유상운송보험 — 분기 1회, 보험 만기가 더 이르면 그날) · 체류 만료
        var roster = await s.RosterAsync(actor, branchId);
        var riders = roster.Where(r => r.Rider.State != RiderState.Left).Select(r => r.Rider).ToList();
        var ids = riders.Select(r => r.Id).ToList();
        var recs = await db.Compliance.Where(c => ids.Contains(c.RiderId) && (c.Kind == ComplianceKind.LicenseValidity || c.Kind == ComplianceKind.PaidTransportInsurance)).ToListAsync();
        foreach (var r in riders)
        {
            foreach (var kind in new[] { ComplianceKind.LicenseValidity, ComplianceKind.PaidTransportInsurance })
            {
                var last = recs.Where(c => c.RiderId == r.Id && c.Kind == kind).OrderByDescending(c => c.CheckedOn).FirstOrDefault();
                if (last is null) continue;
                var due = last.CheckedOn.AddDays(RiderEligibility.QuarterDays);
                if (last.ValidUntil is { } v && v < due) due = v;
                var name = kind == ComplianceKind.LicenseValidity ? "면허 효력" : "유상운송보험";
                Add(due, new($"due:{r.Id}:{(int)kind}:{due:yyyyMMdd}", $"{r.DisplayName} {name} 다시 확인 — 오늘까지(지나면 배달 중지)", CalKind.Rider, "/manager/riders", false, Checkable: false));
                Add(due.AddDays(-RiderEligibility.SoonDays), new($"soon:{r.Id}:{(int)kind}:{due:yyyyMMdd}", $"{r.DisplayName} {name} 확인 2주 남음({due:MM.dd}) — 미리 연락", CalKind.Rider, "/manager/riders", false));
            }
            if (r.StayUntil is { } stay) Add(stay.AddDays(-30), new($"stay:{r.Id}:{stay:yyyyMMdd}", $"{r.DisplayName} 체류 만료 30일 전({stay:yy.MM.dd}) — 갱신 확인", CalKind.Rider, "/manager/riders", false));
        }

        // 오늘 남은 일(대기 중인 신청) — 처리하면 저절로 사라짐
        var today = Today;
        if (today >= from && today <= to)
        {
            var joins = (await join.SubmittedAsync(actor)).Count(a => a.BranchId == branchId);
            if (joins > 0) Add(today, new("now:join", $"가입 신청 {joins}건 — 서류 보고 받기 · 돌려보내기", CalKind.Rider, "/manager/join", false, Checkable: false));
            var acct = riders.Count(r => r.AccountPendingAtUtc is not null);
            if (acct > 0) Add(today, new("now:acct", $"새 계좌 확인 {acct}건", CalKind.Pay, "/manager/roster", false, Checkable: false));
            var leave = riders.Count(r => r.LeaveRequestedAtUtc is not null && r.State == RiderState.Active);
            if (leave > 0) Add(today, new("now:leave", $"나가기 신청 {leave}건 — 파트너센터 정리 뒤 명부에서 처리", CalKind.Rider, "/manager/roster", false, Checkable: false));
            var moves = (await s.TransfersForManagerAsync(actor)).Count(t => t.Request.ToBranchId == branchId || t.Request.FromBranchId == branchId);
            if (moves > 0) Add(today, new("now:move", $"지사 옮기기 신청 {moves}건 — 파트너센터 처리", CalKind.Rider, "/admin", false, Checkable: false));
            var noNick = riders.Count(r => r.Nickname is null);
            var diffNick = riders.Count(r => r.NickMismatchAtUtc is not null);
            if (noNick + diffNick > 0) Add(today, new("now:nick", $"닉네임 점검 — 안 정함 {noNick}명 · 이름 다름 {diffNick}명(아침 10시 앱 알림 보냄)", CalKind.Talk, "/manager/roster", false, Checkable: false));
            var stickers = await db.StickerChecks.CountAsync(c => c.BranchId == branchId && c.Status == StickerStatus.Pending);
            if (stickers > 0) Add(today, new("now:sticker", $"스티커 사진 확인 {stickers}건 — 보고 확인 · 다시 찍기", CalKind.Rider, "/manager/gifts", false, Checkable: false));
            var checkDocs = await db.CheckSubmissions.CountAsync(c => c.BranchId == branchId && c.Status == CheckSubmitStatus.Pending);
            if (checkDocs > 0) Add(today, new("now:checkdoc", $"기사님이 올린 확인 서류 {checkDocs}건 — 보고 한 번 누르면 기록", CalKind.Rider, "/manager/riders", false, Checkable: false));
            var block = roster.Count(r => r.Rider.State != RiderState.Left && r.Eligibility == EligibilityLevel.Blocked);
            if (block > 0) Add(today, new("now:block", $"배달 전 확인 안 끝난 기사님 {block}명", CalKind.Rider, "/manager/riders", false, Checkable: false));
        }
        // 이달 소통(25일부터) — 한 달에 한 번 기사님 한 명 한 명
        var monthTalk = new DateOnly(today.Year, today.Month, Math.Min(25, DateTime.DaysInMonth(today.Year, today.Month)));
        if (monthTalk >= from && monthTalk <= to)
        {
            var notYet = (await s.TalkBoardAsync(actor, branchId)).Count(t => !t.ThisMonth);
            if (notYet > 0) Add(monthTalk, new($"talk:{today:yyyyMM}", $"이달 아직 소통 못 한 기사님 {notYet}명 — 월말 전에 안부", CalKind.Talk, "/manager/talk", false));
        }

        // 직접 넣은 일 · 끝냄 표시
        foreach (var t in await db.CalendarTasks.Where(t => t.BranchId == branchId && t.Day >= from && t.Day <= to).ToListAsync())
            Add(t.Day, new($"mine:{t.Id}", t.Title, CalKind.Mine, null, t.Done, TaskId: t.Id));
        var done = (await db.CalendarDones.Where(x => x.BranchId == branchId).Select(x => x.Key).ToListAsync()).ToHashSet();
        foreach (var (d, list) in map)
            for (var i = 0; i < list.Count; i++)
                if (list[i].Kind != CalKind.Mine && done.Contains($"{d:yyyyMMdd}:{list[i].Key}")) list[i] = list[i] with { Done = true };
        foreach (var l in map.Values) l.Sort((a, b) => (a.Done, a.Kind).CompareTo((b.Done, b.Kind)));
        return map;
    }

    // 날짜만으로 정해지는 일 — 배민 운영 가이드(2026-12-01 읽음) · 세금 일정
    public static IEnumerable<CalItem> Rules(DateOnly d)
    {
        switch (d.DayOfWeek)
        {
            case DayOfWeek.Monday:
                yield return new("set", "세트 변경 신청 마감 13:00 — 다음 주 세트를 늘리거나 줄일 때(파트너센터)", CalKind.Baemin, null, false); break;
            case DayOfWeek.Tuesday:
                yield return new("move", "지사 옮기기 신청 마감 — 수요일 06:00 전에 파트너센터 처리", CalKind.Rider, "/admin", false); break;
            case DayOfWeek.Wednesday:
                yield return new("upload", "배민 배달 내역 파일 받아 「배달 기록 올리기」 — 지난주 건수 · 배달료 넣기", CalKind.Pay, "/manager/deliveries", false);
                yield return new("week", "주 마감 06:00 — 홍달 미션 집계 끝 · 지난주 주정산 만들기", CalKind.Pay, "/manager/settlement", false);
                yield return new("open", "09:00 세트 · 운영 전환(배민) — 이번 주 세트 확인", CalKind.Baemin, null, false); break;
            case DayOfWeek.Thursday:
                yield return new("stmt", "배민 정산서 도착(17시쯤) — 주정산과 맞춰 보고 승인", CalKind.Pay, "/manager/settlement", false); break;
            case DayOfWeek.Friday:
                yield return new("pay", "기사님 이체 — 이체 파일 받아 은행에서 이체(비밀번호 · OTP는 직접)", CalKind.Pay, "/manager/settlement", false, Check: true, Note: "지급일은 계약 뒤 정함"); break;
        }
        if (d.Day == 1)
        {
            yield return new("guide", "배민 운영 가이드 바뀐 것 확인(매달 1일 자동 점검 결과)", CalKind.Baemin, null, false);
            // 사용자 12-01 21:35: 배민 역발행은 배민이 쓰는 사이트(유니포스트로 보임)에서 승인만 — 팝빌 필요 없음. 달력에서 할 일로 확인.
            yield return new("invoice", "배민 세금계산서 승인 — 요청 메일 오면 10일 안에(배민이 쓰는 사이트에서 「승인」만)", CalKind.Tax, "/manager/settlement", false, Check: true,
                Note: "① 사이트 로그인(공동인증서) ② 금액이 배민 정산서와 같은지 보기 ③ 승인 ④ 여기서 체크 · 사이트 이름(유니포스트?)은 계약 때 확인");
        }
        if (d.Day == 8) yield return new("invoice-check", "배민 세금계산서 승인했나요? — 아직이면 오늘 승인(10일 기한)", CalKind.Tax, null, false, Check: true);
        if (d.Day == 10) yield return new("wht", "원천세 신고 · 납부(지난달 기사님 지급분 3.3%) — 홈택스 · 위택스(주말이면 다음 평일)", CalKind.Tax, null, false);
        if (d.Day == DateTime.DaysInMonth(d.Year, d.Month)) yield return new("simple", "간이지급명세서(사업소득) 제출 — 지난달 지급분", CalKind.Tax, null, false, Check: true);
        foreach (var o in OneTime.Where(o => o.Day == d)) yield return o.Item;
        switch ((d.Month, d.Day))
        {
            case (1, 25): yield return new("vat2", "부가세 확정 신고 · 납부(지난해 7~12월)", CalKind.Tax, null, false, Check: true); break;
            case (7, 25): yield return new("vat1", "부가세 확정 신고 · 납부(1~6월)", CalKind.Tax, null, false, Check: true); break;
            case (4, 25): case (10, 25): yield return new("vatpre", "부가세 예정고지 납부(고지서 오면)", CalKind.Tax, null, false, Check: true); break;
            case (5, 31): yield return new("income", "종합소득세 신고 · 납부(지난해)", CalKind.Tax, null, false, Check: true); break;
        }
    }

    // 한 번만 있는 일(사용자가 정한 것) — 날짜와 함께
    public static readonly (DateOnly Day, CalItem Item)[] OneTime =
    [
        // 사용자 12-01 21:25: 일반과세자로 가기로 함. 지금은 간이(로 보임) — 포기신고는 오픈 직전에. 적용 원하는 달의 전달 말일까지 내야 함, 포기 뒤 원칙 3년 간이 재적용 불가.
        (new DateOnly(2027, 4, 1), new("vatgiveup-plan", "간이과세 포기신고 준비 — 배민 협력사 계약하는 달부터 일반과세자로(그 전달 말일까지 홈택스 신고)", CalKind.Tax, null, false, Check: true,
            Note: "홈택스 [증명·등록·신청] → 일반세무서류 신청 → 「간이과세포기신고」 · 포기 뒤 원칙 3년 간이 불가")),
        (new DateOnly(2027, 5, 31), new("vatgiveup-last", "간이과세 포기신고 마감(6월 오픈이면 오늘까지) — 일반과세자 사업자등록증으로 협력사 가입", CalKind.Tax, null, false)),
    ];

    public async Task AddAsync(Actor actor, int branchId, DateOnly day, string? title)
    {
        actor.EnsureCanManageBranch(branchId);
        if (actor.Role == Role.Rider) throw new ScopeViolationException("지사장 · 대표만 씁니다.");
        var t = (title ?? "").Trim();
        if (t.Length is 0 or > 80) throw new InvalidOperationException("할 일을 80자 안으로 적어 주세요.");
        db.CalendarTasks.Add(new CalendarTask { BranchId = branchId, Day = day, Title = t, ByUserId = actor.UserId, CreatedAtUtc = NowUtc });
        await db.SaveChangesAsync();
    }

    public async Task ToggleAsync(Actor actor, int branchId, DateOnly day, string key)
    {
        actor.EnsureCanManageBranch(branchId);
        if (actor.Role == Role.Rider) throw new ScopeViolationException("지사장 · 대표만 씁니다.");
        if (key.StartsWith("mine:") && long.TryParse(key[5..], out var id))
        {
            var t = await db.CalendarTasks.FirstOrDefaultAsync(x => x.Id == id && x.BranchId == branchId) ?? throw new InvalidOperationException("없는 할 일이에요.");
            t.Done = !t.Done;
        }
        else
        {
            var k = $"{day:yyyyMMdd}:{key}";
            var hit = await db.CalendarDones.FirstOrDefaultAsync(x => x.BranchId == branchId && x.Key == k);
            if (hit is null) db.CalendarDones.Add(new CalendarDone { BranchId = branchId, Key = k, ByUserId = actor.UserId, AtUtc = NowUtc });
            else db.CalendarDones.Remove(hit);
        }
        await db.SaveChangesAsync();
    }

    public async Task DeleteAsync(Actor actor, int branchId, long id)
    {
        actor.EnsureCanManageBranch(branchId);
        if (actor.Role == Role.Rider) throw new ScopeViolationException("지사장 · 대표만 씁니다.");
        var t = await db.CalendarTasks.FirstOrDefaultAsync(x => x.Id == id && x.BranchId == branchId) ?? throw new InvalidOperationException("없는 할 일이에요.");
        db.CalendarTasks.Remove(t);
        await db.SaveChangesAsync();
    }
}
