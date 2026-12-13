using Hongdal.Branch.Domain;
using Microsoft.EntityFrameworkCore;

namespace Hongdal.Branch.Infrastructure;

// 화면은 DB를 직접 만지지 않고 이 서비스만 쓴다. 모든 질의가 Actor의 범위(기사 = 본인, 지사장 = 자기 지사, 대표 = 전체)를 거친다.
public sealed class BranchServices(BranchDbContext db, FieldProtector protector, IGiftSender sender, TimeProvider clock, IAccountNameChecker? accountChecker = null)
{
    public IGiftSender Sender => sender;
    private DateTime NowUtc => clock.GetUtcNow().UtcDateTime;

    // ── 지사 · 기사 ─────────────────────────────────────────────
    public Task<List<BranchOffice>> BranchesAsync(Actor actor) =>
        db.Branches.Where(b => actor.IsOwner || b.Id == actor.BranchId).OrderBy(b => b.Number).ToListAsync();

    // 내 지사: 기사 = 지금 소속, 지사장 = 맡은 지사, 대표 = 1호(첫 지사)
    public async Task<BranchOffice?> MyBranchAsync(Actor actor)
    {
        int? id = actor.Role switch
        {
            Role.Rider => actor.RiderId is { } rid ? await BranchOfRiderAsync(rid, NowUtc) : null,
            Role.Manager => actor.BranchId,
            _ => await db.Branches.OrderBy(b => b.Number).Select(b => (int?)b.Id).FirstOrDefaultAsync(),
        };
        return id is null ? null : await db.Branches.FirstOrDefaultAsync(b => b.Id == id);
    }

    public Task<BranchOffice?> PublicBranchAsync(int number) =>
        db.Branches.FirstOrDefaultAsync(b => b.Number == number && b.Status == BranchStatus.Open);

    public async Task<List<Rider>> RidersOfBranchAsync(Actor actor, int branchId, DateTime? atUtc = null)
    {
        actor.EnsureCanManageBranch(branchId);
        var at = atUtc ?? NowUtc;
        var ids = await db.Memberships.Where(m => m.BranchId == branchId && m.FromUtc <= at && (m.ToUtc == null || at < m.ToUtc))
            .Select(m => m.RiderId).ToListAsync();
        return await db.Riders.Where(r => ids.Contains(r.Id)).OrderBy(r => r.DisplayName).ToListAsync();
    }

    public async Task<int?> BranchOfRiderAsync(int riderId, DateTime atUtc) =>
        await db.Memberships.Where(m => m.RiderId == riderId && m.FromUtc <= atUtc && (m.ToUtc == null || atUtc < m.ToUtc))
            .Select(m => (int?)m.BranchId).FirstOrDefaultAsync();

    // ── 기사 본인 ─────────────────────────────────────────────
    public sealed record RiderWeek(string Label, int Completed, int Threshold, int Over, int BonusKrw, int FeeKrw, int Cap = 0, int BonusPerDeliveryKrw = 1_000,
        int WithholdingKrw = 0, int PayKrw = 0, IncomeType Income = IncomeType.NeedsCheck, DateTime EndUtc = default);

    public async Task<RiderWeek> MyWeekAsync(Actor actor)
    {
        var riderId = actor.RiderId ?? throw new ScopeViolationException("기사 계정이 아닙니다.");
        var start = MissionWeek.StartUtc(NowUtc);
        var end = start.AddDays(7);
        var rule = await CurrentRuleAsync();
        var rows = await db.Deliveries.Where(d => d.RiderId == riderId && d.Status == DeliveryStatus.Completed
                && d.CompletedAtUtc >= start && d.CompletedAtUtc < end).Select(d => d.FeeKrw).ToListAsync();
        var (over, bonus) = MissionWeek.Bonus(rows.Count, rule);
        var rider = await db.Riders.FirstAsync(r => r.Id == riderId);
        var line = Payroll.Line(0, rider, start, rows.Count, rows.Sum(), bonus);          // 예정 — 보험료는 배민 정산서가 와야 앎(지금 0)
        return new RiderWeek(MissionWeek.Label(NowUtc), rows.Count, rule.Threshold, over, bonus, rows.Sum(), rule.CapCompleted, rule.BonusPerDeliveryKrw,
            line.WithholdingKrw, line.PayKrw, rider.IncomeType, end);
    }

    public Task<List<GiftSend>> MyGiftsAsync(Actor actor)
    {
        var riderId = actor.RiderId ?? throw new ScopeViolationException("기사 계정이 아닙니다.");
        return db.GiftSends.Where(g => g.RiderId == riderId && g.Status != GiftStatus.Canceled)
            .OrderByDescending(g => g.ApprovedAtUtc).Take(20).ToListAsync();
    }

    public Task<bool> HasConsentAsync(int riderId, ConsentKind kind) =>
        db.Consents.AnyAsync(c => c.RiderId == riderId && c.Kind == kind && c.WithdrawnAtUtc == null);

    public async Task SetMyGiftConsentAsync(Actor actor, bool agree)
    {
        var riderId = actor.RiderId ?? throw new ScopeViolationException("기사 계정이 아닙니다.");
        var current = await db.Consents.Where(c => c.RiderId == riderId && c.Kind == ConsentKind.GiftReceive && c.WithdrawnAtUtc == null).ToListAsync();
        if (agree && current.Count == 0)
            db.Consents.Add(new RiderConsent { RiderId = riderId, Kind = ConsentKind.GiftReceive, Version = GiftConsentVersion, AgreedAtUtc = NowUtc });
        if (!agree) foreach (var c in current) c.WithdrawnAtUtc = NowUtc;
        Audit(actor, agree ? "consent.gift.agree" : "consent.gift.withdraw", $"rider:{riderId}", await BranchOfRiderAsync(riderId, NowUtc));
        await db.SaveChangesAsync();
    }

    public const string GiftConsentVersion = "gift-2026-12-01-draft";      // 문구 확인 필요

    // ── 지사 링크 ─────────────────────────────────────────────
    // 공개 지사 페이지용 — 기사님 단톡은 빼고
    public Task<List<BranchLink>> VisibleLinksAsync(int branchId) =>
        db.BranchLinks.Where(l => l.BranchId == branchId && l.Visible && l.Kind != LinkKind.KakaoChat && l.Kind != LinkKind.Discord).OrderBy(l => l.SortOrder).ThenBy(l => l.Id).ToListAsync();

    // 공개 첫 화면: 동네별 「놀러오는 방」(카톡 오픈채팅 · 디스코드 초대 주소만). 디스코드 채널 주소는 서버 가입이 필요해 빼고 초대 주소만.
    public sealed record HangoutRoom(string Branch, LinkKind Kind, string Title, string Url);
    public async Task<List<HangoutRoom>> HangoutRoomsAsync()
    {
        var rows = await (from l in db.BranchLinks
                          join b in db.Branches on l.BranchId equals b.Id
                          where l.Visible && (l.Kind == LinkKind.KakaoChat || l.Kind == LinkKind.Discord)
                          orderby b.Number, l.Kind, l.SortOrder, l.Id
                          select new { b.Name, l.Kind, l.Title, l.Url }).ToListAsync();
        return rows.Where(r => r.Kind == LinkKind.KakaoChat || r.Url.Contains("discord.gg/"))
                   .Select(r => new HangoutRoom(r.Name, r.Kind, r.Title, r.Url)).ToList();
    }

    // 소속 기사님 · 지사장용 — 단톡 포함
    public async Task<List<BranchLink>> MemberLinksAsync(Actor actor, int branchId)
    {
        if (actor.Role == Role.Rider)
        {
            if (actor.RiderId is not { } rid || await BranchOfRiderAsync(rid, NowUtc) != branchId) throw new ScopeViolationException("소속 지사가 아닙니다.");
        }
        else actor.EnsureCanManageBranch(branchId);
        return await db.BranchLinks.Where(l => l.BranchId == branchId && l.Visible).OrderBy(l => l.SortOrder).ThenBy(l => l.Id).ToListAsync();
    }

    public async Task<List<BranchLink>> LinksAsync(Actor actor, int branchId)
    {
        actor.EnsureCanManageBranch(branchId);
        return await db.BranchLinks.Where(l => l.BranchId == branchId).OrderBy(l => l.SortOrder).ThenBy(l => l.Id).ToListAsync();
    }

    public async Task<string?> AddLinkAsync(Actor actor, int branchId, LinkKind kind, string? url, string? title)
    {
        actor.EnsureCanManageBranch(branchId);
        if (!LinkRules.TryNormalize(kind, url, out var normalized, out var error)) return error;
        var count = await db.BranchLinks.CountAsync(l => l.BranchId == branchId);
        if (count >= 12) return "링크는 지사마다 12개까지예요.";
        var name = string.IsNullOrWhiteSpace(title) ? LinkRules.KindName(kind) : title.Trim();
        if (name.Length > 40) name = name[..40];
        db.BranchLinks.Add(new BranchLink { BranchId = branchId, Kind = kind, Url = normalized, Title = name, SortOrder = count + 1 });
        Audit(actor, "link.add", normalized, branchId);
        await db.SaveChangesAsync();
        return null;
    }

    public async Task RemoveLinkAsync(Actor actor, int linkId)
    {
        var link = await db.BranchLinks.FirstOrDefaultAsync(l => l.Id == linkId) ?? throw new ScopeViolationException("없는 링크입니다.");
        actor.EnsureCanManageBranch(link.BranchId);
        db.BranchLinks.Remove(link);
        Audit(actor, "link.remove", link.Url, link.BranchId);
        await db.SaveChangesAsync();
    }

    // ── 응원 선물 ─────────────────────────────────────────────
    public Task<List<GiftProduct>> ProductsAsync() => db.GiftProducts.Where(p => p.Active).OrderBy(p => p.PriceKrw).ToListAsync();

    public async Task<(int Budget, int Spent)> BudgetAsync(Actor actor, int branchId, string month)
    {
        actor.EnsureCanManageBranch(branchId);
        var budget = await db.GiftBudgets.Where(g => g.BranchId == branchId && g.Month == month).Select(g => g.AmountKrw).FirstOrDefaultAsync();
        var spent = await db.GiftSends.Where(g => g.BranchId == branchId && g.Month == month && g.Status != GiftStatus.Canceled && g.Status != GiftStatus.Failed)
            .SumAsync(g => (int?)g.PriceKrw) ?? 0;
        return (budget, spent);
    }

    // 지사 등급(대표만) — 스티커 기사님 커피 주기가 바뀜(브론즈~골드 달마다 · 다이아 2주 · 마스터 매주)
    public async Task SetGradeAsync(Actor actor, int branchId, BranchGrade grade)
    {
        if (!actor.IsOwner) throw new ScopeViolationException("지사 등급은 대표만 바꿉니다.");
        if (!Enum.IsDefined(grade)) throw new ArgumentOutOfRangeException(nameof(grade));
        var b = await db.Branches.FirstAsync(x => x.Id == branchId);
        b.Grade = grade;
        Audit(actor, "branch.grade", StickerCadence.GradeName(grade), branchId);
        await db.SaveChangesAsync();
    }

    public async Task SetBudgetAsync(Actor actor, int branchId, string month, int amountKrw)
    {
        if (!actor.IsOwner) throw new ScopeViolationException("응원 예산은 대표만 정합니다.");
        if (amountKrw < 0 || amountKrw > 10_000_000) throw new ArgumentOutOfRangeException(nameof(amountKrw));
        var row = await db.GiftBudgets.FirstOrDefaultAsync(g => g.BranchId == branchId && g.Month == month);
        if (row is null) db.GiftBudgets.Add(new GiftBudget { BranchId = branchId, Month = month, AmountKrw = amountKrw });
        else row.AmountKrw = amountKrw;
        Audit(actor, "gift.budget", $"{month}:{amountKrw}", branchId);
        await db.SaveChangesAsync();
    }

    public sealed record GiftDraft(int BranchId, GiftRuleKind Kind, DateOnly Date, int ProductId, string Reason);

    // 그 규칙 그 날짜의 후보. Kind = DeliveredOnDay → 그날(KST 0~24시) 배달 1건 이상, ThanksThisWeek → 이번 미션 주 1건 이상.
    public async Task<(GiftPlan Plan, GiftProduct Product, string Month)> PlanAsync(Actor actor, GiftDraft draft)
    {
        actor.EnsureCanManageBranch(draft.BranchId);
        var product = await db.GiftProducts.FirstOrDefaultAsync(p => p.Id == draft.ProductId && p.Active) ?? throw new ArgumentException("없는 상품입니다.");
        var grade = (await db.Branches.Where(b => b.Id == draft.BranchId).Select(b => (BranchGrade?)b.Grade).FirstOrDefaultAsync()) ?? BranchGrade.Bronze;
        var (fromUtc, toUtc, ruleDate) = RuleWindow(draft.Kind, draft.Date, grade);
        var riders = await RidersOfBranchAsync(actor, draft.BranchId, fromUtc);
        var ids = riders.Select(r => r.Id).ToList();
        var counts = await db.Deliveries.Where(d => d.BranchId == draft.BranchId && ids.Contains(d.RiderId) && d.Status == DeliveryStatus.Completed
                && d.CompletedAtUtc >= fromUtc && d.CompletedAtUtc < toUtc)
            .GroupBy(d => d.RiderId).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);
        var consents = await db.Consents.Where(c => ids.Contains(c.RiderId) && c.Kind == ConsentKind.GiftReceive && c.WithdrawnAtUtc == null)
            .Select(c => c.RiderId).ToListAsync();
        var sent = await db.GiftSends.Where(g => ids.Contains(g.RiderId) && g.RuleKind == draft.Kind && g.RuleDate == ruleDate
                && g.Status != GiftStatus.Canceled && g.Status != GiftStatus.Failed).Select(g => g.RiderId).ToListAsync();
        var month = Kst.MonthOf(NowUtc);                                    // 예산은 보내는(승인하는) 달 기준 — 주가 달을 걸쳐도
        var (budget, spent) = await BudgetAsync(actor, draft.BranchId, month);
        // 스티커 규칙: 지금 「스티커 기사님」(확인 30일 안)이고 그달 배달 1건 이상
        var sticker = draft.Kind == GiftRuleKind.StickerMonthly
            ? (await db.StickerChecks.Where(c => c.BranchId == draft.BranchId && c.Status == StickerStatus.Approved && c.ValidUntilUtc >= NowUtc).Select(c => c.RiderId).ToListAsync()).ToHashSet()
            : null;
        var plan = GiftPlanner.Plan(riders.Select(r => new GiftCandidateInput(r.Id, r.DisplayName, counts.GetValueOrDefault(r.Id),
            consents.Contains(r.Id), !string.IsNullOrEmpty(r.PhoneProtected), sent.Contains(r.Id), sticker is null ? null : sticker.Contains(r.Id))),
            product.PriceKrw, budget, spent, draft.Kind switch { GiftRuleKind.StickerMonthly => StickerCadence.PeriodOf(grade) switch { StickerPeriod.Weekly => "이번 주 배달 없음", StickerPeriod.Biweekly => "이 2주 배달 없음", _ => "이달 배달 없음" }, GiftRuleKind.ThanksThisWeek => "이번 주 배달 없음", _ => "그날 배달 없음" });
        return (plan, product, month);
    }

    private static (DateTime From, DateTime To, DateOnly RuleDate) RuleWindow(GiftRuleKind kind, DateOnly date, BranchGrade grade = BranchGrade.Bronze)
    {
        var dayStartUtc = Kst.ToUtc(date.ToDateTime(TimeOnly.MinValue));
        if (kind == GiftRuleKind.DeliveredOnDay) return (dayStartUtc, dayStartUtc.AddDays(1), date);
        if (kind == GiftRuleKind.StickerMonthly)
        {
            var (f, t) = StickerCadence.Window(StickerCadence.PeriodOf(grade), date);
            return (f, t, DateOnly.FromDateTime(Kst.ToKst(f)));
        }
        var start = MissionWeek.StartUtc(dayStartUtc.AddHours(12));
        return (start, start.AddDays(7), DateOnly.FromDateTime(Kst.ToKst(start)));
    }

    // 승인 → 보내기. 돈이 나가는 일이라 승인한 사람 · 시각을 남기고, 예산을 넘으면 거절한다(화면이 막아도 서버에서 다시 검사).
    public async Task<(int Sent, int Failed)> ApproveAsync(Actor actor, GiftDraft draft, string message, CancellationToken cancellationToken = default)
    {
        if (actor.Role is not (Role.Manager or Role.Owner)) throw new ScopeViolationException("지사장 · 대표만 승인합니다.");
        var (plan, product, month) = await PlanAsync(actor, draft);
        if (!plan.CanApprove) throw new InvalidOperationException(plan.Count == 0 ? "보낼 기사님이 없습니다." : "예산을 넘습니다.");
        var reason = string.IsNullOrWhiteSpace(draft.Reason) ? "고맙습니다" : draft.Reason.Trim()[..Math.Min(40, draft.Reason.Trim().Length)];
        var grade = (await db.Branches.Where(b => b.Id == draft.BranchId).Select(b => (BranchGrade?)b.Grade).FirstOrDefaultAsync(cancellationToken)) ?? BranchGrade.Bronze;
        var ruleDate = RuleWindow(draft.Kind, draft.Date, grade).RuleDate;
        var rows = new List<(GiftSend Row, Rider Rider)>();
        foreach (var c in plan.Candidates.Where(c => c.Included))
        {
            var rider = await db.Riders.FirstAsync(r => r.Id == c.RiderId, cancellationToken);
            var row = new GiftSend
            {
                BranchId = draft.BranchId, RiderId = c.RiderId, ProductId = product.Id, ProductName = product.Name, PriceKrw = product.PriceKrw,
                RuleKind = draft.Kind, RuleDate = ruleDate, Reason = reason, Month = month, Status = GiftStatus.Approved,
                ApprovedByUserId = actor.UserId, ApprovedAtUtc = NowUtc,
            };
            db.GiftSends.Add(row);
            rows.Add((row, rider));
        }
        Audit(actor, "gift.approve", $"{draft.Kind}:{ruleDate:yyyy-MM-dd}:{product.Name}×{rows.Count}", draft.BranchId);
        await db.SaveChangesAsync(cancellationToken);

        int ok = 0, failed = 0;
        foreach (var (row, rider) in rows)
        {
            var phone = protector.Unprotect("rider.phone", rider.PhoneProtected) ?? "";      // 서버 안에서만 풀어 발송 업체에 넘김
            var result = await sender.SendAsync(new GiftSendRequest(row.Id, phone, product.ProviderTemplateId, $"{reason} · 홍달"), cancellationToken);
            row.Status = result.Ok ? GiftStatus.Sent : GiftStatus.Failed;
            row.SentAtUtc = result.Ok ? NowUtc : null;
            row.ProviderOrderId = result.ProviderOrderId;
            row.Note = result.Note;
            if (result.Ok) ok++; else failed++;
        }
        Audit(actor, "gift.send", $"{sender.Name}: ok {ok} · failed {failed}", draft.BranchId);
        await db.SaveChangesAsync(cancellationToken);
        return (ok, failed);
    }

    public async Task<List<(GiftSend Gift, string Rider)>> GiftHistoryAsync(Actor actor, int branchId, string month)
    {
        actor.EnsureCanManageBranch(branchId);
        var gifts = await db.GiftSends.Where(g => g.BranchId == branchId && g.Month == month).OrderByDescending(g => g.Id).ToListAsync();
        var names = await db.Riders.Where(r => gifts.Select(g => g.RiderId).Contains(r.Id)).ToDictionaryAsync(r => r.Id, r => r.DisplayName);
        return gifts.Select(g => (g, names.GetValueOrDefault(g.RiderId, "?"))).ToList();
    }

    // ── 시간대별 배달(지사 합계 · 개인 정보 없음) ─────────────────────────────
    // 지난 4주 그 지사의 시각별 완료 건수(평일 · 주말 하루 평균). 기사 · 지사장 모두 자기 지사만.
    public async Task<double[]> BranchHourlyAsync(Actor actor, int branchId, bool weekend)
    {
        if (actor.Role == Role.Rider)
        {
            var mine = actor.RiderId is { } rid ? await BranchOfRiderAsync(rid, NowUtc) : null;
            if (mine != branchId) throw new ScopeViolationException("자기 지사만 볼 수 있습니다.");
        }
        else actor.EnsureCanManageBranch(branchId);
        var from = NowUtc.AddDays(-28);
        var times = await db.Deliveries.Where(d => d.BranchId == branchId && d.Status == DeliveryStatus.Completed && d.CompletedAtUtc >= from)
            .Select(d => d.CompletedAtUtc).ToListAsync();
        var sums = new double[24];
        var days = new HashSet<DateOnly>();
        foreach (var t in times)
        {
            var k = Kst.ToKst(t);
            var isWeekend = k.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
            if (isWeekend != weekend) continue;
            sums[k.Hour]++;
            days.Add(DateOnly.FromDateTime(k));
        }
        var n = Math.Max(1, days.Count);
        return sums.Select(v => Math.Round(v / n, 1)).ToArray();
    }

    // ── 지사 셈: 관리수수료 ↔ 미션 보너스 ─────────────────────────────
    public async Task<BranchFeeRule?> FeeRuleAsync(int branchId, DateTime? atUtc = null)
    {
        var at = atUtc ?? NowUtc;
        return await db.FeeRules.Where(f => f.BranchId == branchId && f.EffectiveFromUtc <= at).OrderByDescending(f => f.EffectiveFromUtc).FirstOrDefaultAsync();
    }

    public async Task SetFeeRuleAsync(Actor actor, int branchId, FeeKind kind, int perDeliveryKrw, decimal percent, bool confirmed, int ownerTopUpKrw = 0, int gradeBonusKrw = 0, int weeklyTargetOrders = 0)
    {
        if (!actor.IsOwner) throw new ScopeViolationException("관리수수료는 대표만 정합니다.");
        if (perDeliveryKrw is < 0 or > 100_000 || percent is < 0 or > 100 || ownerTopUpKrw is < 0 or > 1_000_000
            || gradeBonusKrw is < 0 or > 10_000 || weeklyTargetOrders is < 0 or > 100_000) throw new ArgumentOutOfRangeException(nameof(perDeliveryKrw));
        db.FeeRules.Add(new BranchFeeRule { BranchId = branchId, Kind = kind, PerDeliveryKrw = perDeliveryKrw, Percent = percent, Confirmed = confirmed, OwnerTopUpKrw = ownerTopUpKrw,
            GradeBonusKrw = gradeBonusKrw, WeeklyTargetOrders = weeklyTargetOrders, EffectiveFromUtc = NowUtc });
        Audit(actor, "fee.set", $"{kind}:{perDeliveryKrw}:{percent}:{(confirmed ? "확정" : "예상")}:자부담{ownerTopUpKrw}", branchId);
        await db.SaveChangesAsync();
    }

    private async Task<(IReadOnlyCollection<(int Completed, int FeeKrw)> Riders, int GiftKrw)> WeekRowsAsync(int branchId, DateTime startUtc, DateTime endUtc)
    {
        var rows = await db.Deliveries.Where(d => d.BranchId == branchId && d.Status == DeliveryStatus.Completed && d.CompletedAtUtc >= startUtc && d.CompletedAtUtc < endUtc)
            .GroupBy(d => d.RiderId).Select(g => new { N = g.Count(), Fee = g.Sum(x => x.FeeKrw) }).ToListAsync();
        var gifts = await db.GiftSends.Where(g => g.BranchId == branchId && g.ApprovedAtUtc >= startUtc && g.ApprovedAtUtc < endUtc
            && g.Status != GiftStatus.Canceled && g.Status != GiftStatus.Failed).SumAsync(g => (int?)g.PriceKrw) ?? 0;
        return (rows.Select(r => (r.N, r.Fee)).ToList(), gifts);
    }

    // 지난 n주(끝난 주) + 이번 주(지금 속도로 늘려 본 예상)
    public async Task<List<WeekMoney>> MoneyWeeksAsync(Actor actor, int branchId, int pastWeeks = 4)
    {
        actor.EnsureCanManageBranch(branchId);
        var mission = await CurrentRuleAsync();
        var current = MissionWeek.StartUtc(NowUtc);
        var list = new List<WeekMoney>();
        for (var k = pastWeeks; k >= 1; k--)
        {
            var start = current.AddDays(-7 * k);
            var (riders, gifts) = await WeekRowsAsync(branchId, start, start.AddDays(7));
            list.Add(Economics.Week(start, riders, await FeeRuleAsync(branchId, start.AddDays(7).AddSeconds(-1)), mission, gifts));
        }
        var (now, nowGifts) = await WeekRowsAsync(branchId, current, NowUtc);
        var projected = Economics.Project(now, (NowUtc - current).TotalHours);
        list.Add(Economics.Week(current, projected, await FeeRuleAsync(branchId), mission, nowGifts, projected: true));
        return list;
    }

    public async Task<(bool Allowed, List<WeekMoney> Weeks, string? Why)> SimulateMissionAsync(Actor actor, int threshold, int bonusPerDeliveryKrw, int cap = 0, int pastWeeks = 4)
    {
        if (!actor.IsOwner) throw new ScopeViolationException("미션 규칙은 대표만 바꿉니다.");
        var candidate = new MissionRule { Threshold = threshold, BonusPerDeliveryKrw = bonusPerDeliveryKrw, CapCompleted = cap };
        var current = MissionWeek.StartUtc(NowUtc);
        var all = new List<WeekMoney>();
        string? why = null;
        foreach (var branch in await db.Branches.Where(b => b.Status == BranchStatus.Open).ToListAsync())
        {
            var past = new List<(DateTime, IReadOnlyCollection<(int, int)>, int)>();
            for (var k = pastWeeks; k >= 1; k--)
            {
                var start = current.AddDays(-7 * k);
                var (riders, gifts) = await WeekRowsAsync(branch.Id, start, start.AddDays(7));
                past.Add((start, riders, gifts));
            }
            var fee = await FeeRuleAsync(branch.Id);
            var (ok, weeks) = Economics.Simulate(past, fee, candidate);
            all.AddRange(weeks);
            if (!ok) why ??= fee is null ? $"{branch.Name} 지사의 관리수수료가 없습니다." : (fee.OwnerTopUpKrw > 0 ? $"{branch.Name} 지사에서 보너스가 관리수수료 + 자부담 한도({fee.OwnerTopUpKrw:N0}원)를 넘는 주가 있습니다." : $"{branch.Name} 지사에서 보너스가 관리수수료를 넘는 주가 있습니다.");
        }
        return (why is null, all, why);
    }

    // 미션 규칙 바꾸기: 지난 주들로 셈해 보아 넘으면 막고, 통과하면 다음 수요일 06:00부터.
    public async Task<DateTime> ChangeMissionAsync(Actor actor, int threshold, int bonusPerDeliveryKrw, int cap = 0)
    {
        if (threshold is < 1 or > 1_000 || bonusPerDeliveryKrw is < 0 or > 10_000 || cap < 0 || (cap > 0 && cap <= threshold) || cap > 2_000) throw new ArgumentOutOfRangeException(nameof(threshold), "상한은 기준 건수보다 커야 합니다.");
        var (allowed, _, why) = await SimulateMissionAsync(actor, threshold, bonusPerDeliveryKrw, cap);
        if (!allowed) throw new InvalidOperationException(why ?? "보너스가 관리수수료를 넘습니다.");
        var from = MissionWeek.EndUtc(NowUtc);
        foreach (var open in await db.MissionRules.Where(r => r.EffectiveToUtc == null || r.EffectiveToUtc > from).ToListAsync())
        {
            if (open.EffectiveFromUtc >= from) db.MissionRules.Remove(open);   // 아직 시작 안 한 예약은 바꿈
            else open.EffectiveToUtc = from;
        }
        db.MissionRules.Add(new MissionRule { Threshold = threshold, BonusPerDeliveryKrw = bonusPerDeliveryKrw, CapCompleted = cap, EffectiveFromUtc = from });
        Audit(actor, "mission.change", $"{threshold}건 · {bonusPerDeliveryKrw}원 · {(cap > 0 ? $"{cap}건까지" : "상한 없음")} · {Kst.ToKst(from):yyyy-MM-dd HH:mm}부터", null);
        await db.SaveChangesAsync();
        return from;
    }

    public async Task<MissionRule?> NextMissionAsync() =>
        await db.MissionRules.Where(r => r.EffectiveFromUtc > NowUtc).OrderBy(r => r.EffectiveFromUtc).FirstOrDefaultAsync();

    // ── 지사 옮기기 · 복귀 ───────────────────────────────────────
    public sealed record BranchChoice(BranchOffice Branch, int Riders, bool IsMine, bool IsHome);
    public sealed record MyMoves(int? CurrentBranchId, int? HomeBranchId, List<BranchChoice> Branches, TransferRequest? Pending, DateTime NextMoveUtc);

    public async Task<MyMoves> MyMovesAsync(Actor actor)
    {
        var rid = actor.RiderId ?? throw new ScopeViolationException("기사 계정이 아닙니다.");
        var rider = await db.Riders.FirstAsync(r => r.Id == rid);
        var current = await BranchOfRiderAsync(rid, NowUtc);
        var counts = await db.Memberships.Where(m => m.FromUtc <= NowUtc && (m.ToUtc == null || NowUtc < m.ToUtc)).GroupBy(m => m.BranchId)
            .Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);
        var list = (await db.Branches.OrderBy(b => b.Number).ToListAsync())
            .Select(b => new BranchChoice(b, counts.GetValueOrDefault(b.Id), b.Id == current, b.Id == rider.HomeBranchId)).ToList();
        var pending = await db.Transfers.Where(t => t.RiderId == rid && t.Status == TransferStatus.Requested).OrderByDescending(t => t.Id).FirstOrDefaultAsync();
        return new MyMoves(current, rider.HomeBranchId, list, pending, MissionWeek.TransferEffectiveUtc(NowUtc));
    }

    public async Task<TransferRequest> RequestMoveAsync(Actor actor, int toBranchId, bool returnHome)
    {
        var rid = actor.RiderId ?? throw new ScopeViolationException("기사 계정이 아닙니다.");
        var rider = await db.Riders.FirstAsync(r => r.Id == rid);
        var from = await BranchOfRiderAsync(rid, NowUtc) ?? throw new InvalidOperationException("지금 소속 지사가 없어요.");
        if (returnHome) toBranchId = rider.HomeBranchId ?? throw new InvalidOperationException("원래 지사가 정해져 있지 않아요.");
        var to = await db.Branches.FirstOrDefaultAsync(b => b.Id == toBranchId) ?? throw new InvalidOperationException("없는 지사예요.");
        if (to.Status != BranchStatus.Open) throw new InvalidOperationException($"{to.Name} 지사는 아직 준비 중이에요.");
        if (to.Id == from) throw new InvalidOperationException("이미 그 지사 소속이에요.");
        if (await db.Transfers.AnyAsync(t => t.RiderId == rid && t.Status == TransferStatus.Requested)) throw new InvalidOperationException("이미 신청한 옮기기가 있어요. 취소하고 다시 신청해 주세요.");
        var req = new TransferRequest { RiderId = rid, FromBranchId = from, ToBranchId = to.Id, IsReturn = returnHome, RequestedAtUtc = NowUtc,
            EffectiveUtc = returnHome ? NowUtc : MissionWeek.TransferEffectiveUtc(NowUtc) };
        db.Transfers.Add(req);
        Audit(actor, returnHome ? "transfer.return" : "transfer.request", $"rider:{rid}:{from}->{to.Id}", to.Id);
        await db.SaveChangesAsync();
        return req;
    }

    public async Task CancelMoveAsync(Actor actor)
    {
        var rid = actor.RiderId ?? throw new ScopeViolationException("기사 계정이 아닙니다.");
        var req = await db.Transfers.FirstOrDefaultAsync(t => t.RiderId == rid && t.Status == TransferStatus.Requested) ?? throw new InvalidOperationException("취소할 신청이 없어요.");
        req.Status = TransferStatus.Canceled;
        Audit(actor, "transfer.cancel", $"rider:{rid}", req.ToBranchId);
        await db.SaveChangesAsync();
    }

    public sealed record TransferRow(TransferRequest Request, string RiderName, string FromName, string ToName, bool CanComplete);

    // 지사장: 우리 지사로 오는 · 우리 지사에서 나가는 신청. 대상 지사장(또는 대표)이 파트너센터 처리를 마치고 「처리 완료」.
    public async Task<List<TransferRow>> TransfersForManagerAsync(Actor actor)
    {
        if (actor.Role == Role.Rider) throw new ScopeViolationException("지사장 · 대표만 봅니다.");
        var q = db.Transfers.Where(t => t.Status == TransferStatus.Requested);
        if (!actor.IsOwner) q = q.Where(t => t.ToBranchId == actor.BranchId || t.FromBranchId == actor.BranchId);
        var list = await q.OrderBy(t => t.EffectiveUtc).ToListAsync();
        var names = await db.Branches.ToDictionaryAsync(b => b.Id, b => b.Name);
        var riderIds = list.Select(t => t.RiderId).ToList();
        var riders = await db.Riders.Where(r => riderIds.Contains(r.Id)).ToDictionaryAsync(r => r.Id, r => r.DisplayName);
        return list.Select(t => new TransferRow(t, riders.GetValueOrDefault(t.RiderId, "?"), names.GetValueOrDefault(t.FromBranchId, "?"), names.GetValueOrDefault(t.ToBranchId, "?"),
            actor.IsOwner || actor.BranchId == t.ToBranchId)).ToList();
    }

    public async Task CompleteMoveAsync(Actor actor, long requestId)
    {
        var req = await db.Transfers.FirstOrDefaultAsync(t => t.Id == requestId && t.Status == TransferStatus.Requested) ?? throw new InvalidOperationException("처리할 신청이 없어요.");
        actor.EnsureCanManageBranch(req.ToBranchId);
        if (actor.Role == Role.Rider) throw new ScopeViolationException("지사장이 처리합니다.");
        var at = req.EffectiveUtc > NowUtc ? req.EffectiveUtc : NowUtc;
        foreach (var m in await db.Memberships.Where(m => m.RiderId == req.RiderId && (m.ToUtc == null || m.ToUtc > at)).ToListAsync())
        {
            if (m.FromUtc >= at) db.Memberships.Remove(m); else m.ToUtc = at;
        }
        db.Memberships.Add(new RiderMembership { RiderId = req.RiderId, BranchId = req.ToBranchId, FromUtc = at });
        req.Status = TransferStatus.Done; req.DoneAtUtc = NowUtc; req.DoneByUserId = actor.UserId;
        Audit(actor, "transfer.done", $"rider:{req.RiderId}:{req.FromBranchId}->{req.ToBranchId}@{Kst.ToKst(at):MM-dd HH:mm}", req.ToBranchId);
        await db.SaveChangesAsync();
    }

    // 기사 본인 정보(△)
    public sealed record MyInfo(Rider Rider, string? BranchName, string? HomeBranchName, List<EligibilityItem> Checks, List<RiderConsent> Consents);

    public async Task<MyInfo> MyInfoAsync(Actor actor)
    {
        var rid = actor.RiderId ?? throw new ScopeViolationException("기사 계정이 아닙니다.");
        var rider = await db.Riders.FirstAsync(r => r.Id == rid);
        var bid = await BranchOfRiderAsync(rid, NowUtc);
        var names = await db.Branches.ToDictionaryAsync(b => b.Id, b => b.Name);
        var records = await db.Compliance.Where(c => c.RiderId == rid).ToListAsync();
        var consents = await db.Consents.Where(c => c.RiderId == rid && c.WithdrawnAtUtc == null).ToListAsync();
        return new MyInfo(rider, bid is { } b ? names.GetValueOrDefault(b) : null, rider.HomeBranchId is { } h ? names.GetValueOrDefault(h) : null,
            RiderEligibility.Check(rider, records, DateOnly.FromDateTime(Kst.ToKst(NowUtc))).Where(i => i.Kind != ComplianceKind.CriminalRecord).ToList(), consents);   // 범죄경력은 기사님 화면에 안 보임(12-05)
    }

    // ── 기사님이 직접 고치는 내 정보(사용자 12-01 20:35) ─────────────────
    public static IEnumerable<string> Banks => BankCodes.ByName.Keys;
    public const int AccountChecksPerDay = 5;      // 예금주 조회는 건마다 요금 — 하루 5번까지
    private readonly IAccountNameChecker checker = accountChecker ?? new NoAccountChecker();
    public string AccountCheckMode => checker.Mode;
    public sealed record MyProfile(string Name, string Phone, PayCycle Cycle, IncomeType Income, string? Bank, string? AccountLast4, string? PendingBank, string? PendingLast4, DateTime? PendingAtUtc, string? PendingCheck = null, string? Nickname = null);

    // 닉네임: 2~12자, 한글 · 영문 · 숫자 · 띄어쓰기 · _ - 만, 숫자 4자리 넘게 이어지면 안 됨(전화번호 막기), 홍달 안에서 겹치지 않게
    public static string? NicknameProblem(string? raw)
    {
        var n = (raw ?? "").Trim();
        if (n.Length is < 2 or > 12) return "닉네임은 2~12자로 정해 주세요.";
        if (!n.All(c => char.IsLetterOrDigit(c) || c is ' ' or '_' or '-')) return "닉네임에는 한글 · 영문 · 숫자 · 띄어쓰기 · _ - 만 쓸 수 있어요.";
        if (System.Text.RegularExpressions.Regex.IsMatch(n, @"\d{4,}")) return "전화번호처럼 보이는 숫자(4자리 넘게)는 넣을 수 없어요.";
        if (n.Contains("홍달") || n.Contains("지사장") || n.Contains("대표")) return "「홍달 · 지사장 · 대표」가 들어간 닉네임은 쓸 수 없어요(헷갈리지 않게).";
        return null;
    }

    public async Task SetMyNicknameAsync(Actor actor, string? raw)
    {
        var rid = actor.RiderId ?? throw new ScopeViolationException("기사 계정이 아닙니다.");
        if (NicknameProblem(raw) is { } why) throw new InvalidOperationException(why);
        var n = raw!.Trim();
        var all = await db.Riders.Where(r => r.Id != rid && r.Nickname != null).Select(r => r.Nickname!).ToListAsync();
        if (all.Any(x => string.Equals(x.Replace(" ", ""), n.Replace(" ", ""), StringComparison.OrdinalIgnoreCase))) throw new InvalidOperationException("이미 다른 기사님이 쓰는 닉네임이에요.");
        var r = await db.Riders.FirstAsync(x => x.Id == rid);
        if (r.Nickname == n) return;
        var first = r.Nickname is null;
        r.Nickname = n;
        r.NicknameChangedAtUtc = NowUtc;
        await NicknameCheck.ClearAsync(db, rid, "nick:none");
        await NicknameCheck.PutAsync(db, rid, "nick:changed", first ? $"닉네임 「{n}」로 정했어요" : $"닉네임을 「{n}」로 바꿨어요",
            "단톡 · 디스코드 프로필 이름도 같은 닉네임으로 맞춰 주세요. 지사장이 누가 누구인지 알아보기 쉬워져요.", "/talk", NowUtc);
        Audit(actor, "rider.nickname", $"rider:{rid}", await BranchOfRiderAsync(rid, NowUtc));
        await db.SaveChangesAsync();
    }

    // ── 지사장 · 대표: 닉네임 → 실명 · 연락처 · 계좌(사용자 12-01 21:48) ──
    public sealed record RiderCard(Rider Rider, string Name, string Phone, string? Bank, string? AccountLast4, string? CurrentBranch, string? HomeBranch);

    private async Task<int> EnsureRiderInScopeAsync(Actor actor, int riderId)
    {
        if (actor.Role == Role.Rider) throw new ScopeViolationException("지사장 · 대표만 봅니다.");
        var r = await db.Riders.FirstOrDefaultAsync(x => x.Id == riderId) ?? throw new InvalidOperationException("없는 기사님이에요.");
        var branchId = await BranchOfRiderAsync(riderId, NowUtc) ?? r.HomeBranchId ?? throw new ScopeViolationException("소속이 없는 기사님이에요.");
        actor.EnsureCanManageBranch(branchId);
        return branchId;
    }

    public async Task<RiderCard> RiderCardAsync(Actor actor, int riderId)
    {
        var branchId = await EnsureRiderInScopeAsync(actor, riderId);
        var r = await db.Riders.FirstAsync(x => x.Id == riderId);
        var names = await db.Branches.ToDictionaryAsync(b => b.Id, b => b.Name);
        Audit(actor, "rider.card.view", $"rider:{riderId}", branchId);         // 실명 · 전화 본 기록
        await db.SaveChangesAsync();
        return new RiderCard(r, protector.Unprotect("rider.name", r.NameProtected) ?? "", protector.Unprotect("rider.phone", r.PhoneProtected) ?? "",
            protector.Unprotect("rider.account", r.AccountProtected)?.Split('|').ElementAtOrDefault(0), r.AccountLast4,
            names.GetValueOrDefault(branchId), r.HomeBranchId is { } h ? names.GetValueOrDefault(h) : null);
    }

    // 계좌번호 전체는 「보기」를 눌렀을 때만 — 누가 언제 봤는지 남김
    public async Task<string> RevealAccountAsync(Actor actor, int riderId)
    {
        var branchId = await EnsureRiderInScopeAsync(actor, riderId);
        var r = await db.Riders.FirstAsync(x => x.Id == riderId);
        var parts = protector.Unprotect("rider.account", r.AccountProtected)?.Split('|') ?? throw new InvalidOperationException("등록된 계좌가 없어요.");
        Audit(actor, "rider.account.view", $"rider:{riderId}", branchId);
        await db.SaveChangesAsync();
        return $"{parts.ElementAtOrDefault(0)} {parts.ElementAtOrDefault(1)} (예금주 {parts.ElementAtOrDefault(2)})";
    }

    // ── 내 테마 ──
    public sealed record MyTheme(string Theme, bool BigText, string TopColor)
    {
        public string Css => $"t-{Theme} top-{TopColor}" + (BigText ? " f-big" : "");
    }
    public static readonly string[] Themes = ["basic", "night", "sun"];
    public static readonly string[] TopColors = ["navy", "red", "green", "purple"];

    public async Task<MyTheme> ThemeOfAsync(int userId)
    {
        var u = await db.Users.AsNoTracking().Where(x => x.Id == userId).Select(x => new { x.Theme, x.BigText, x.TopColor }).FirstOrDefaultAsync();
        return u is null ? new("basic", false, "navy") : new(u.Theme, u.BigText, u.TopColor);
    }

    public async Task SetMyThemeAsync(Actor actor, string? theme, bool bigText, string? topColor)
    {
        if (!Themes.Contains(theme) || !TopColors.Contains(topColor)) throw new InvalidOperationException("없는 테마예요.");
        var u = await db.Users.FirstAsync(x => x.Id == actor.UserId);
        u.Theme = theme!; u.BigText = bigText; u.TopColor = topColor!;
        await db.SaveChangesAsync();
    }

    // ── 앱 알림(권고) ──
    public async Task<List<RiderNotice>> MyNoticesAsync(Actor actor)
    {
        var rid = actor.RiderId ?? throw new ScopeViolationException("기사 계정이 아닙니다.");
        return (await db.RiderNotices.Where(x => x.RiderId == rid && x.ReadAtUtc == null).ToListAsync()).OrderByDescending(x => x.Day).ThenByDescending(x => x.Id).ToList();
    }

    // fixedIt = 「맞췄어요」(이름 다름 권고를 받고 단톡 · 디스코드 이름을 바꿈)
    public async Task ReadNoticeAsync(Actor actor, int noticeId, bool fixedIt)
    {
        var rid = actor.RiderId ?? throw new ScopeViolationException("기사 계정이 아닙니다.");
        var n = await db.RiderNotices.FirstOrDefaultAsync(x => x.Id == noticeId && x.RiderId == rid) ?? throw new InvalidOperationException("없는 알림이에요.");
        n.ReadAtUtc = NowUtc;
        if (fixedIt && n.Key == "nick:mismatch")
        {
            var r = await db.Riders.FirstAsync(x => x.Id == rid);
            r.NickMismatchAtUtc = null; r.NickMismatchWhere = null;
            Audit(actor, "rider.nickname.fixed", $"rider:{rid}", await BranchOfRiderAsync(rid, NowUtc));
        }
        await db.SaveChangesAsync();
    }

    // 지사장: 「단톡 · 디스코드에서 다른 이름을 쓰는 것 같아요」 권고 켜기/끄기 — 막지는 않고 앱 알림만.
    public async Task FlagNickMismatchAsync(Actor actor, int riderId, string? where, bool on)
    {
        var branchId = await EnsureRiderInScopeAsync(actor, riderId);
        var r = await db.Riders.FirstAsync(x => x.Id == riderId);
        if (on)
        {
            if (r.Nickname is null) throw new InvalidOperationException("기사님이 아직 앱 닉네임을 안 정했어요 — 닉네임 알림이 먼저 가요.");
            r.NickMismatchAtUtc = NowUtc;
            r.NickMismatchWhere = where is "단톡" or "디스코드" ? where : "단톡 · 디스코드";
            await NicknameCheck.PutAsync(db, riderId, "nick:mismatch", NicknameCheck.MismatchTitle(r), NicknameCheck.MismatchBody(r), "/talk", NowUtc);
        }
        else
        {
            r.NickMismatchAtUtc = null; r.NickMismatchWhere = null;
            await NicknameCheck.ClearAsync(db, riderId, "nick:mismatch");
        }
        Audit(actor, on ? "rider.nickname.flag" : "rider.nickname.unflag", $"rider:{riderId}", branchId);
        await db.SaveChangesAsync();
    }

    public async Task<MyProfile> MyProfileAsync(Actor actor)
    {
        var rid = actor.RiderId ?? throw new ScopeViolationException("기사 계정이 아닙니다.");
        var r = await db.Riders.FirstAsync(x => x.Id == rid);
        string? BankOf(string? prot, string field) => protector.Unprotect(field, prot)?.Split('|').ElementAtOrDefault(0);
        return new MyProfile(protector.Unprotect("rider.name", r.NameProtected) ?? "", protector.Unprotect("rider.phone", r.PhoneProtected) ?? "", r.PayCycle, r.IncomeType,
            BankOf(r.AccountProtected, "rider.account"), r.AccountLast4, BankOf(r.AccountPendingProtected, "rider.account"), r.AccountPendingLast4, r.AccountPendingAtUtc, r.AccountPendingCheck, r.Nickname);
    }

    public async Task UpdateMyProfileAsync(Actor actor, string? name, string? phone, PayCycle cycle)
    {
        var rid = actor.RiderId ?? throw new ScopeViolationException("기사 계정이 아닙니다.");
        var n = (name ?? "").Trim(); var p = new string((phone ?? "").Where(char.IsDigit).ToArray());
        if (n.Length is 0 or > 30) throw new InvalidOperationException("이름을 확인해 주세요.");
        if (p.Length is < 10 or > 11 || !p.StartsWith("01")) throw new InvalidOperationException("휴대폰 번호를 확인해 주세요(010으로 시작하는 번호).");
        var r = await db.Riders.FirstAsync(x => x.Id == rid);
        var changed = new List<string>();
        if (protector.Unprotect("rider.name", r.NameProtected) != n) { r.NameProtected = protector.Protect("rider.name", n); changed.Add("name"); }
        if (protector.Unprotect("rider.phone", r.PhoneProtected) != p) { r.PhoneProtected = protector.Protect("rider.phone", p); r.PhoneLast4 = p[^4..]; changed.Add("phone"); }
        if (r.PayCycle != cycle) { r.PayCycle = cycle; changed.Add("cycle"); }
        if (changed.Count == 0) return;
        r.DisplayName = $"{n[..1]}{new string('*', Math.Max(1, n.Length - 1))}({p[^4..]})";
        foreach (var u in await db.Users.Where(u => u.RiderId == rid).ToListAsync()) u.DisplayName = r.DisplayName;
        Audit(actor, "rider.profile", $"rider:{rid}:{string.Join('+', changed)}", await BranchOfRiderAsync(rid, NowUtc));
        await db.SaveChangesAsync();
    }

    // 새 계좌: 은행에 예금주를 물어 본인 이름과 같을 때만 「확인 대기」로 저장 → 지사장이 확인해야 이체에 쓰임.
    // 다른 사람 이름이 나와도 그 이름은 화면에 보여 주지 않는다(남의 개인정보).
    public async Task<bool> SubmitMyAccountAsync(Actor actor, string? bank, string? number)
    {
        var rid = actor.RiderId ?? throw new ScopeViolationException("기사 계정이 아닙니다.");
        var b = (bank ?? "").Trim(); var d = new string((number ?? "").Where(char.IsDigit).ToArray());
        if (!BankCodes.ByName.TryGetValue(b, out var code)) throw new InvalidOperationException("은행을 골라 주세요.");
        if (d.Length is < 8 or > 16) throw new InvalidOperationException("계좌번호를 확인해 주세요(숫자 8~16자리).");
        var r = await db.Riders.FirstAsync(x => x.Id == rid);
        var name = protector.Unprotect("rider.name", r.NameProtected) ?? "";
        var branchId = await BranchOfRiderAsync(rid, NowUtc);
        var dayStart = Kst.ToUtc(Kst.ToKst(NowUtc).Date);
        var target = $"rider:{rid}";
        if (await db.AuditLogs.CountAsync(l => l.Action.StartsWith("rider.account.check") && l.Target == target && l.AtUtc >= dayStart) >= AccountChecksPerDay)
            throw new InvalidOperationException($"계좌 확인은 하루 {AccountChecksPerDay}번까지예요. 내일 다시 해 주세요.");

        var res = await checker.CheckAsync(code, d, name);
        Audit(actor, $"rider.account.check.{res.Outcome.ToString().ToLowerInvariant()}", target, branchId);   // 계좌번호 · 조회된 이름은 남기지 않음
        await db.SaveChangesAsync();
        static string Norm(string v) => new string(v.Where(c => !char.IsWhiteSpace(c)).ToArray()).ToUpperInvariant();
        string? verified = null;
        switch (res.Outcome)
        {
            case AccountCheckOutcome.NotFound: throw new InvalidOperationException("은행에서 이 계좌를 찾지 못했어요. 은행과 계좌번호를 다시 확인해 주세요.");
            case AccountCheckOutcome.Found when Norm(res.HolderName ?? "") != Norm(name):
                throw new InvalidOperationException("은행에 등록된 예금주가 내 이름과 달라요. 본인 이름의 계좌만 넣을 수 있어요(이름이 바뀌었다면 「이름」부터 고쳐 주세요).");
            case AccountCheckOutcome.Found: verified = checker.Mode; break;
            case AccountCheckOutcome.Unavailable when checker.Mode != "off":
                throw new InvalidOperationException("지금은 은행 확인이 안 돼요. 잠시 뒤에 다시 해 주세요.");
        }
        r.AccountPendingProtected = protector.Protect("rider.account", $"{b}|{d}|{name}");
        r.AccountPendingLast4 = d[^4..]; r.AccountPendingAtUtc = NowUtc; r.AccountPendingCheck = verified;
        Audit(actor, "rider.account.request", target, branchId);
        await db.SaveChangesAsync();
        return verified is not null;
    }

    public async Task ConfirmAccountAsync(Actor actor, int riderId, bool approve)
    {
        if (actor.Role == Role.Rider) throw new ScopeViolationException("지사장이 확인합니다.");
        var branchId = await BranchOfRiderAsync(riderId, NowUtc) ?? (await db.Riders.Where(r => r.Id == riderId).Select(r => r.HomeBranchId).FirstOrDefaultAsync())
            ?? throw new ScopeViolationException("소속이 없는 기사님이에요.");
        actor.EnsureCanManageBranch(branchId);
        var r = await db.Riders.FirstAsync(x => x.Id == riderId);
        if (r.AccountPendingProtected is null) throw new InvalidOperationException("확인할 새 계좌가 없어요.");
        if (approve) { r.AccountProtected = r.AccountPendingProtected; r.AccountLast4 = r.AccountPendingLast4; }
        r.AccountPendingProtected = null; r.AccountPendingLast4 = null; r.AccountPendingAtUtc = null; r.AccountPendingCheck = null;
        Audit(actor, approve ? "rider.account.approve" : "rider.account.reject", $"rider:{riderId}", branchId);
        await db.SaveChangesAsync();
    }

    public string? PendingBankOf(Rider r) => protector.Unprotect("rider.account", r.AccountPendingProtected)?.Split('|').ElementAtOrDefault(0);

    // 지역 디스코드 방(중랑방 · 광진방 · 노원방) — 홍달 소속 기사님이면 세 방 모두 보이고, 내 지사 방이 먼저.
    public sealed record DiscordRoom(int BranchId, string BranchName, string Title, string Url, bool Mine);

    public async Task<List<DiscordRoom>> DiscordRoomsAsync(Actor actor)
    {
        int? mine;
        if (actor.Role == Role.Rider)
        {
            mine = actor.RiderId is { } rid ? await BranchOfRiderAsync(rid, NowUtc) : null;
            if (mine is null) throw new ScopeViolationException("홍달 소속 기사님만 봅니다.");
        }
        else mine = actor.BranchId;
        var names = await db.Branches.ToDictionaryAsync(b => b.Id, b => (b.Number, b.Name));
        var links = await db.BranchLinks.Where(l => l.Kind == LinkKind.Discord && l.Visible).ToListAsync();
        return links.OrderByDescending(l => l.BranchId == mine).ThenBy(l => names.GetValueOrDefault(l.BranchId).Number).ThenBy(l => l.SortOrder)
            .Select(l => new DiscordRoom(l.BranchId, names.GetValueOrDefault(l.BranchId).Name ?? "", l.Title, l.Url, l.BranchId == mine)).ToList();
    }

    // ── 로그인 · 소속 확인 ────────────────────────────────────────
    // 기사님은 지금 홍달 지사 소속(소속 기간 안)일 때만 로그인 · 사용. 지사장 · 대표는 코드만 맞으면.
    public async Task<AppUser?> CheckLoginAsync(string? login, string? code)
    {
        var l = (login ?? "").Trim().ToLowerInvariant();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Login == l);
        if (user is null || !LoginCode.Verify(code, user.CodeHash)) return null;
        return await StillAllowedAsync(user.Id) ? user : null;
    }

    public async Task<bool> StillAllowedAsync(int userId)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId);
        if (user is null) return false;
        if (user.Role != Role.Rider) return true;
        return user.RiderId is { } rid && await BranchOfRiderAsync(rid, NowUtc) is not null;
    }

    // ── 기사 명부: 등록 → 운행 시작 → 나가기 ─────────────────────────
    public sealed record RosterRow(Rider Rider, string Login, bool HasCode, EligibilityLevel Eligibility, int? CurrentBranchId);

    public async Task<List<RosterRow>> RosterAsync(Actor actor, int branchId)
    {
        actor.EnsureCanManageBranch(branchId);
        if (actor.Role == Role.Rider) throw new ScopeViolationException("지사장 · 대표만 봅니다.");
        var since = NowUtc.AddDays(-90);
        var memberIds = await db.Memberships.Where(m => m.BranchId == branchId && (m.ToUtc == null || m.ToUtc > since)).Select(m => m.RiderId).Distinct().ToListAsync();
        var riders = await db.Riders.Where(r => memberIds.Contains(r.Id) || (r.State == RiderState.Onboarding && r.HomeBranchId == branchId)).ToListAsync();
        var ids = riders.Select(r => r.Id).ToList();
        var users = await db.Users.Where(u => u.RiderId != null && ids.Contains(u.RiderId.Value)).ToDictionaryAsync(u => u.RiderId!.Value);
        var records = await db.Compliance.Where(c => ids.Contains(c.RiderId)).ToListAsync();
        var today = DateOnly.FromDateTime(Kst.ToKst(NowUtc));
        var rows = new List<RosterRow>();
        foreach (var r in riders)
        {
            var u = users.GetValueOrDefault(r.Id);
            rows.Add(new RosterRow(r, u?.Login ?? "-", u?.CodeHash is not null, RiderEligibility.Overall(RiderEligibility.Check(r, records, today)), await BranchOfRiderAsync(r.Id, NowUtc)));
        }
        return rows.OrderBy(x => x.Rider.State == RiderState.Left).ThenBy(x => x.Rider.State).ThenBy(x => x.Rider.DisplayName).ToList();
    }

    public async Task<Rider> RegisterRiderAsync(Actor actor, int branchId, string? name, string? phone, IncomeType income, string? baeminId, string? account)
    {
        actor.EnsureCanManageBranch(branchId);
        if (actor.Role == Role.Rider) throw new ScopeViolationException("지사장이 등록합니다.");
        var n = (name ?? "").Trim(); var p = new string((phone ?? "").Where(char.IsDigit).ToArray());
        if (n.Length is 0 or > 30) throw new InvalidOperationException("이름을 확인해 주세요.");
        if (p.Length is < 10 or > 11) throw new InvalidOperationException("휴대폰 번호를 확인해 주세요.");
        var branch = await db.Branches.FirstAsync(b => b.Id == branchId);
        var count = await db.Riders.CountAsync(r => r.HomeBranchId == branchId) + 1;
        var rider = new Rider
        {
            DisplayName = $"{n[..1]}{new string('*', Math.Max(1, n.Length - 1))}({p[^4..]})",
            NameProtected = protector.Protect("rider.name", n), PhoneProtected = protector.Protect("rider.phone", p), PhoneLast4 = p[^4..],
            IncomeType = income, BaeminConnectId = string.IsNullOrWhiteSpace(baeminId) ? null : baeminId.Trim(),
            HomeBranchId = branchId, State = RiderState.Onboarding, CreatedAtUtc = NowUtc,
        };
        if (!string.IsNullOrWhiteSpace(account))
        {
            var digits = new string(account.Where(char.IsDigit).ToArray());
            rider.AccountProtected = protector.Protect("rider.account", account.Trim());
            rider.AccountLast4 = digits.Length >= 4 ? digits[^4..] : null;
        }
        db.Riders.Add(rider);
        await db.SaveChangesAsync();
        db.Users.Add(new AppUser { Login = $"h{branch.Number}-{count:D3}", Role = Role.Rider, RiderId = rider.Id, DisplayName = rider.DisplayName });
        db.Consents.Add(new RiderConsent { RiderId = rider.Id, Kind = ConsentKind.PersonalData, Version = "privacy-2026-12-01-draft", AgreedAtUtc = NowUtc });
        Audit(actor, "rider.register", $"rider:{rider.Id}", branchId);
        await db.SaveChangesAsync();
        return rider;
    }

    // 로그인 코드 새로 발급(잃어버렸을 때도) — 평문은 이 결과로 한 번만
    public async Task<(string Login, string Code)> IssueCodeAsync(Actor actor, int riderId)
    {
        var rider = await db.Riders.FirstAsync(r => r.Id == riderId);
        var branchId = await BranchOfRiderAsync(riderId, NowUtc) ?? rider.HomeBranchId ?? throw new ScopeViolationException("지사가 없는 기사입니다.");
        actor.EnsureCanManageBranch(branchId);
        if (actor.Role == Role.Rider) throw new ScopeViolationException("지사장이 발급합니다.");
        if (rider.State == RiderState.Left) throw new InvalidOperationException("나간 기사님께는 코드를 발급하지 않아요.");
        var user = await db.Users.FirstAsync(u => u.RiderId == riderId);
        var code = LoginCode.New();
        user.CodeHash = LoginCode.Hash(code); user.CodeIssuedAtUtc = NowUtc;
        Audit(actor, "rider.code", $"rider:{riderId}", branchId);
        await db.SaveChangesAsync();
        return (user.Login, code);
    }

    // 운행 시작 — 의무 확인이 막혀 있으면 못 함. 배민 파트너센터 라이더 등록은 지사장이 먼저.
    public async Task ActivateAsync(Actor actor, int riderId)
    {
        var rider = await db.Riders.FirstAsync(r => r.Id == riderId);
        var branchId = rider.HomeBranchId ?? throw new InvalidOperationException("등록 지사가 없어요.");
        actor.EnsureCanManageBranch(branchId);
        if (actor.Role == Role.Rider) throw new ScopeViolationException("지사장이 합니다.");
        if (rider.State != RiderState.Onboarding) throw new InvalidOperationException("등록 중인 기사님만 운행을 시작할 수 있어요.");
        var records = await db.Compliance.Where(c => c.RiderId == riderId).ToListAsync();
        var items = RiderEligibility.Check(rider, records, DateOnly.FromDateTime(Kst.ToKst(NowUtc)));
        if (RiderEligibility.Overall(items) == EligibilityLevel.Blocked)
            throw new InvalidOperationException("배달 전 확인이 끝나지 않았어요: " + string.Join(" · ", items.Where(i => i.Level == EligibilityLevel.Blocked).Select(i => i.Text)));
        db.Memberships.Add(new RiderMembership { RiderId = riderId, BranchId = branchId, FromUtc = NowUtc });
        rider.State = RiderState.Active; rider.JoinedAtUtc = NowUtc;
        Audit(actor, "rider.activate", $"rider:{riderId}", branchId);
        await db.SaveChangesAsync();
    }

    // 나가기 신청(기사) → 지사장 처리. 이번 주 끝(다음 수 06:00) 또는 바로.
    public async Task RequestLeaveAsync(Actor actor, bool cancel = false)
    {
        var rid = actor.RiderId ?? throw new ScopeViolationException("기사 계정이 아닙니다.");
        var rider = await db.Riders.FirstAsync(r => r.Id == rid);
        rider.LeaveRequestedAtUtc = cancel ? null : NowUtc;
        Audit(actor, cancel ? "rider.leave.cancel" : "rider.leave.request", $"rider:{rid}", await BranchOfRiderAsync(rid, NowUtc));
        await db.SaveChangesAsync();
    }

    public async Task<DateTime> CompleteLeaveAsync(Actor actor, int riderId, bool immediate)
    {
        var rider = await db.Riders.FirstAsync(r => r.Id == riderId);
        var branchId = await BranchOfRiderAsync(riderId, NowUtc) ?? throw new InvalidOperationException("지금 소속이 없어요.");
        actor.EnsureCanManageBranch(branchId);
        if (actor.Role == Role.Rider) throw new ScopeViolationException("지사장이 처리합니다.");
        var at = immediate ? NowUtc : MissionWeek.EndUtc(NowUtc);
        foreach (var m in await db.Memberships.Where(m => m.RiderId == riderId && (m.ToUtc == null || m.ToUtc > at)).ToListAsync())
        {
            if (m.FromUtc >= at) db.Memberships.Remove(m); else m.ToUtc = at;
        }
        foreach (var t in await db.Transfers.Where(t => t.RiderId == riderId && t.Status == TransferStatus.Requested).ToListAsync()) t.Status = TransferStatus.Canceled;
        rider.State = RiderState.Left; rider.LeftAtUtc = at; rider.LeaveRequestedAtUtc = null;
        Audit(actor, "rider.leave", $"rider:{riderId}@{Kst.ToKst(at):MM-dd HH:mm}", branchId);
        await db.SaveChangesAsync();
        return at;
    }

    // ── 주정산 ───────────────────────────────────────────────
    public async Task<List<WeeklySettlement>> BuildSettlementAsync(Actor actor, int branchId, DateTime weekStartUtc)
    {
        actor.EnsureCanManageBranch(branchId);
        if (actor.Role == Role.Rider) throw new ScopeViolationException("지사장이 만듭니다.");
        var end = weekStartUtc.AddDays(7);
        if (end > NowUtc) throw new InvalidOperationException("끝난 주만 정산할 수 있어요(수요일 06:00 지나서).");
        await using var transaction = await db.Database.BeginTransactionAsync();
        var mission = await db.MissionRules.Where(r => r.EffectiveFromUtc <= weekStartUtc).OrderByDescending(r => r.EffectiveFromUtc).FirstOrDefaultAsync() ?? await CurrentRuleAsync();
        var rows = await db.Deliveries.Where(d => d.BranchId == branchId && d.Status == DeliveryStatus.Completed && d.CompletedAtUtc >= weekStartUtc && d.CompletedAtUtc < end)
            .GroupBy(d => d.RiderId).Select(g => new { g.Key, N = g.Count(), Fee = g.Sum(x => x.FeeKrw) }).ToListAsync();
        // 미션은 홍달 지사 전체 건수로 — 주 중간에 옮긴 기사님은 건수 비율만큼 이 지사가 나눠 낸다
        var ids = rows.Select(r => r.Key).ToList();
        var allCounts = await db.Deliveries.Where(d => ids.Contains(d.RiderId) && d.Status == DeliveryStatus.Completed && d.CompletedAtUtc >= weekStartUtc && d.CompletedAtUtc < end)
            .GroupBy(d => d.RiderId).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);
        var riders = await db.Riders.Where(r => ids.Contains(r.Id)).ToDictionaryAsync(r => r.Id);
        var existing = await db.Settlements.Where(s => s.BranchId == branchId && s.WeekStartUtc == weekStartUtc).ToDictionaryAsync(s => s.RiderId);
        var currentRiders = ids.ToHashSet();
        db.Settlements.RemoveRange(existing.Values.Where(s => s.Status == SettlementStatus.Draft
            && s.Source == "deliveries" && !currentRiders.Contains(s.RiderId)));
        foreach (var r in rows)
        {
            var total = allCounts.GetValueOrDefault(r.Key, r.N);
            var bonus = (int)Math.Round(MissionWeek.Bonus(total, mission).BonusKrw * (total == 0 ? 0 : r.N / (double)total));
            var line = Payroll.Line(branchId, riders[r.Key], weekStartUtc, r.N, r.Fee, bonus);
            if (existing.TryGetValue(r.Key, out var old))
            {
                if (old.Status != SettlementStatus.Draft || old.Source != "deliveries") continue;
                old.Deliveries = line.Deliveries;
                old.DeliveryFeeKrw = line.DeliveryFeeKrw;
                old.MissionBonusKrw = line.MissionBonusKrw;
                old.InsuranceKrw = line.InsuranceKrw;
                old.WithholdingKrw = line.WithholdingKrw;
                old.PayKrw = line.PayKrw;
            }
            else db.Settlements.Add(line);
        }
        Audit(actor, "settlement.build", $"{Kst.ToKst(weekStartUtc):yyyy-MM-dd}", branchId);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return await SettlementWeekAsync(actor, branchId, weekStartUtc);
    }

    public async Task<List<WeeklySettlement>> SettlementWeekAsync(Actor actor, int branchId, DateTime weekStartUtc)
    {
        actor.EnsureCanManageBranch(branchId);
        if (actor.Role == Role.Rider) throw new ScopeViolationException("지사장 · 대표만 봅니다.");
        return await db.Settlements.Include(s => s.Detail).Where(s => s.BranchId == branchId && s.WeekStartUtc == weekStartUtc)
            .OrderByDescending(s => s.PayKrw).ToListAsync();
    }

    public async Task RecordSettlementStatementAsync(Actor actor, int branchId, DateTime weekStartUtc, long settlementId, SettlementStatementAmounts amounts)
    {
        actor.EnsureCanManageBranch(branchId);
        if (actor.Role == Role.Rider) throw new ScopeViolationException("지사장 · 대표만 정산서 금액을 입력합니다.");
        if (weekStartUtc != MissionWeek.StartUtc(weekStartUtc) || weekStartUtc.AddDays(7) > NowUtc)
            throw new InvalidOperationException("끝난 주의 정산만 입력할 수 있어요.");
        amounts.Validate();

        await using var transaction = await db.Database.BeginTransactionAsync();
        var line = await db.Settlements.Include(s => s.Detail)
            .SingleOrDefaultAsync(s => s.Id == settlementId && s.BranchId == branchId && s.WeekStartUtc == weekStartUtc)
            ?? throw new InvalidOperationException("이 지사와 주차에 해당하는 정산을 찾을 수 없어요.");
        if (line.Status != SettlementStatus.Draft) throw new InvalidOperationException("승인 전 정산만 수정할 수 있어요.");

        line.Deliveries = amounts.Deliveries;
        line.DeliveryFeeKrw = amounts.DeliveryFeeKrw;
        line.MissionBonusKrw = amounts.MissionBonusKrw;
        line.InsuranceKrw = amounts.EmploymentInsuranceKrw + amounts.IndustrialAccidentInsuranceKrw + amounts.HourlyInsuranceKrw;
        line.WithholdingKrw = amounts.IncomeTaxKrw + amounts.LocalIncomeTaxKrw;
        line.PayKrw = amounts.ExpectedPayKrw;
        line.Source = "statement";
        var detail = line.Detail ?? new WeeklySettlementDetail { WeeklySettlementId = line.Id };
        detail.PlatformBonusKrw = amounts.PlatformBonusKrw;
        detail.IncomeTaxKrw = amounts.IncomeTaxKrw;
        detail.LocalIncomeTaxKrw = amounts.LocalIncomeTaxKrw;
        detail.EmploymentInsuranceKrw = amounts.EmploymentInsuranceKrw;
        detail.IndustrialAccidentInsuranceKrw = amounts.IndustrialAccidentInsuranceKrw;
        detail.HourlyInsuranceKrw = amounts.HourlyInsuranceKrw;
        detail.OtherDeductionKrw = amounts.OtherDeductionKrw;
        detail.OtherDeductionReason = amounts.OtherDeductionKrw > 0 ? amounts.OtherDeductionReason!.Trim() : null;
        detail.VerifiedByUserId = actor.UserId;
        detail.VerifiedAtUtc = NowUtc;
        if (line.Detail is null) db.Add(detail);
        Audit(actor, "settlement.statement", $"settlement:{line.Id}", branchId);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    public async Task ApproveSettlementAsync(Actor actor, int branchId, DateTime weekStartUtc)
    {
        actor.EnsureCanManageBranch(branchId);
        if (actor.Role == Role.Rider) throw new ScopeViolationException("지사장이 승인합니다.");
        await using var transaction = await db.Database.BeginTransactionAsync();
        var lines = await db.Settlements.Where(s => s.BranchId == branchId && s.WeekStartUtc == weekStartUtc
            && s.Status == SettlementStatus.Draft && s.Detail != null).ToListAsync();
        if (lines.Count == 0) throw new InvalidOperationException("정산서 금액을 대조한 기사만 승인할 수 있어요.");
        foreach (var s in lines) { s.Status = SettlementStatus.Approved; s.ApprovedByUserId = actor.UserId; s.ApprovedAtUtc = NowUtc; }
        Audit(actor, "settlement.approve", $"{Kst.ToKst(weekStartUtc):yyyy-MM-dd}:{lines.Count}", branchId);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    // 은행 대량이체 파일(CSV) — 승인된 줄만. 계좌는 여기서만 풀고, 받은 파일은 이체 뒤 지운다(비밀번호 · OTP는 사람이 은행에서 직접).
    public async Task<string> TransferCsvAsync(Actor actor, int branchId, DateTime weekStartUtc)
    {
        actor.EnsureCanManageBranch(branchId);
        if (actor.Role == Role.Rider) throw new ScopeViolationException("지사장이 만듭니다.");
        var lines = await db.Settlements.Where(s => s.BranchId == branchId && s.WeekStartUtc == weekStartUtc && s.Status != SettlementStatus.Draft && s.PayKrw > 0).ToListAsync();
        if (lines.Count == 0) throw new InvalidOperationException("승인된 정산이 없어요.");
        var ids = lines.Select(l => l.RiderId).ToList();
        var riders = await db.Riders.Where(r => ids.Contains(r.Id)).ToDictionaryAsync(r => r.Id);
        var sb = new System.Text.StringBuilder("은행,계좌번호,예금주,금액,받는분 통장 표시\n");
        string Esc(string v) => v.Contains(',') || v.Contains('"') ? $"\"{v.Replace("\"", "\"\"")}\"" : v;
        foreach (var l in lines)
        {
            var acct = protector.Unprotect("rider.account", riders[l.RiderId].AccountProtected)?.Split('|');
            sb.Append(Esc(acct?.ElementAtOrDefault(0) ?? "계좌 없음")).Append(',').Append(Esc(acct?.ElementAtOrDefault(1) ?? "")).Append(',')
              .Append(Esc(acct?.ElementAtOrDefault(2) ?? "")).Append(',').Append(l.PayKrw).Append(',').Append($"홍달{Kst.ToKst(weekStartUtc):MMdd}").Append('\n');
            l.Status = SettlementStatus.Exported;
        }
        Audit(actor, "settlement.export", $"{Kst.ToKst(weekStartUtc):yyyy-MM-dd}:{lines.Count}", branchId);
        await db.SaveChangesAsync();
        return sb.ToString();
    }

    public async Task<List<WeeklySettlement>> MySettlementsAsync(Actor actor, int take = 8)
    {
        if (actor.Role != Role.Rider || actor.RiderId is not int rid) throw new ScopeViolationException("기사 계정이 아닙니다.");
        return await db.Settlements.Include(s => s.Detail).Where(s => s.RiderId == rid && s.Status != SettlementStatus.Draft)
            .OrderByDescending(s => s.WeekStartUtc).ThenBy(s => s.BranchId).Take(take).ToListAsync();
    }

    public sealed record RiderSettlementStatement(WeeklySettlement Settlement, string BranchName);

    public async Task<List<RiderSettlementStatement>> MySettlementStatementsAsync(Actor actor)
    {
        var settlements = await MySettlementsAsync(actor);
        var ids = settlements.Select(s => s.BranchId).Distinct().ToList();
        var branches = await db.Branches.Where(b => ids.Contains(b.Id)).ToDictionaryAsync(b => b.Id, b => b.Name);
        return settlements.Select(s => new RiderSettlementStatement(s, branches.GetValueOrDefault(s.BranchId, $"지사 {s.BranchId}"))).ToList();
    }

    // ── 기사님 소통(한 달에 한 번) ─────────────────────────────────
    public sealed record TalkRow(Rider Rider, string? Phone, ContactLog? Last, bool ThisMonth, int FollowUps);

    public async Task<List<TalkRow>> TalkBoardAsync(Actor actor, int branchId)
    {
        actor.EnsureCanManageBranch(branchId);
        if (actor.Role == Role.Rider) throw new ScopeViolationException("지사장 · 대표만 봅니다.");
        var riders = await RidersOfBranchAsync(actor, branchId);
        var ids = riders.Select(r => r.Id).ToList();
        var logs = await db.Contacts.Where(c => c.BranchId == branchId && ids.Contains(c.RiderId)).ToListAsync();
        var monthStart = Kst.ToUtc(new DateTime(Kst.ToKst(NowUtc).Year, Kst.ToKst(NowUtc).Month, 1));
        return riders.Select(r =>
        {
            var mine = logs.Where(l => l.RiderId == r.Id).OrderByDescending(l => l.AtUtc).ToList();
            var last = mine.FirstOrDefault();
            return new TalkRow(r, protector.Unprotect("rider.phone", r.PhoneProtected), last, last is not null && last.AtUtc >= monthStart, mine.Count(l => l.FollowUp));
        }).OrderBy(t => t.ThisMonth).ThenBy(t => t.Last?.AtUtc ?? DateTime.MinValue).ToList();
    }

    public async Task<List<ContactLog>> TalkHistoryAsync(Actor actor, int branchId, int riderId, int take = 10)
    {
        actor.EnsureCanManageBranch(branchId);
        if (actor.Role == Role.Rider) throw new ScopeViolationException("지사장 · 대표만 봅니다.");
        return await db.Contacts.Where(c => c.BranchId == branchId && c.RiderId == riderId).OrderByDescending(c => c.AtUtc).Take(take).ToListAsync();
    }

    public async Task LogTalkAsync(Actor actor, int branchId, int riderId, ContactChannel channel, string? note, bool followUp)
    {
        actor.EnsureCanManageBranch(branchId);
        if (actor.Role == Role.Rider) throw new ScopeViolationException("지사장이 적습니다.");
        if (await BranchOfRiderAsync(riderId, NowUtc) != branchId) throw new ScopeViolationException("우리 지사 기사님이 아니에요.");
        var n = (note ?? "").Trim();
        db.Contacts.Add(new ContactLog { BranchId = branchId, RiderId = riderId, AtUtc = NowUtc, Channel = channel, Note = n.Length > 120 ? n[..120] : n, FollowUp = followUp, ByUserId = actor.UserId });
        Audit(actor, "talk.log", $"rider:{riderId}:{channel}", branchId);
        await db.SaveChangesAsync();
    }

    // ── 공지 ───────────────────────────────────────────────
    public async Task<List<BranchNotice>> NoticesAsync(Actor actor, int branchId, int take = 10)
    {
        if (actor.Role == Role.Rider)
        {
            if (actor.RiderId is not { } rid || await BranchOfRiderAsync(rid, NowUtc) != branchId) throw new ScopeViolationException("소속 지사가 아닙니다.");
        }
        else actor.EnsureCanManageBranch(branchId);
        return await db.Notices.Where(n => n.BranchId == branchId).OrderByDescending(n => n.Pinned).ThenByDescending(n => n.CreatedAtUtc).Take(take).ToListAsync();
    }

    public async Task AddNoticeAsync(Actor actor, int branchId, string? title, string? body, bool pinned)
    {
        actor.EnsureCanManageBranch(branchId);
        if (actor.Role == Role.Rider) throw new ScopeViolationException("공지는 지사장이 씁니다.");
        var t = (title ?? "").Trim(); var b = (body ?? "").Trim();
        if (t.Length is 0 or > 60 || b.Length > 1_000) throw new InvalidOperationException("제목(60자) · 내용(1,000자)을 확인해 주세요.");
        db.Notices.Add(new BranchNotice { BranchId = branchId, Title = t, Body = b, Pinned = pinned, CreatedByUserId = actor.UserId, CreatedAtUtc = NowUtc });
        Audit(actor, "notice.add", t, branchId);
        await db.SaveChangesAsync();
    }

    public async Task DeleteNoticeAsync(Actor actor, long noticeId)
    {
        var n = await db.Notices.FirstOrDefaultAsync(x => x.Id == noticeId) ?? throw new ScopeViolationException("없는 공지입니다.");
        actor.EnsureCanManageBranch(n.BranchId);
        if (actor.Role == Role.Rider) throw new ScopeViolationException("공지는 지사장이 지웁니다.");
        db.Notices.Remove(n);
        Audit(actor, "notice.delete", n.Title, n.BranchId);
        await db.SaveChangesAsync();
    }

    // ── 월 손익 · 고정비(대표만, 12-03) ─────────────────────────
    public async Task<List<FixedCost>> FixedCostsAsync(Actor actor)
    {
        if (!actor.IsOwner) throw new ScopeViolationException("고정비는 대표만 봅니다.");
        return await db.FixedCosts.OrderBy(c => c.EndMonth != null).ThenBy(c => c.StartMonth).ThenBy(c => c.Id).ToListAsync();
    }

    public async Task AddFixedCostAsync(Actor actor, string name, int amountKrw, CostCycle cycle, string startMonth, int? branchId = null, string? memo = null)
    {
        if (!actor.IsOwner) throw new ScopeViolationException("고정비는 대표만 적습니다.");
        var n = (name ?? "").Trim();
        if (n.Length is 0 or > 40) throw new InvalidOperationException("이름을 1~40자로 적어 주세요.");
        if (amountKrw is <= 0 or > 100_000_000) throw new ArgumentOutOfRangeException(nameof(amountKrw), "금액을 확인해 주세요.");
        if (!Enum.IsDefined(cycle) || !MonthProfit.IsMonth(startMonth)) throw new InvalidOperationException("주기와 시작 달을 확인해 주세요.");
        var m = (memo ?? "").Trim();
        db.FixedCosts.Add(new FixedCost { Name = n, AmountKrw = amountKrw, Cycle = cycle, StartMonth = startMonth, BranchId = branchId, Memo = m.Length > 80 ? m[..80] : m, CreatedAtUtc = NowUtc });
        Audit(actor, "fixedcost.add", $"{n}:{amountKrw:N0}:{cycle}:{startMonth}", branchId);
        await db.SaveChangesAsync();
    }

    // 지우지 않고 「이번 달까지」로 끝낸다(지난 달 셈은 그대로 남게)
    public async Task EndFixedCostAsync(Actor actor, int id)
    {
        if (!actor.IsOwner) throw new ScopeViolationException("고정비는 대표만 바꿉니다.");
        var c = await db.FixedCosts.FirstOrDefaultAsync(x => x.Id == id) ?? throw new InvalidOperationException("고정비를 찾지 못했어요.");
        var month = MonthProfit.MonthOf(NowUtc);
        c.EndMonth = string.CompareOrdinal(month, c.StartMonth) < 0 ? c.StartMonth : month;
        Audit(actor, "fixedcost.end", $"{c.Name}:{c.EndMonth}", c.BranchId);
        await db.SaveChangesAsync();
    }

    public async Task SetInsurancePercentAsync(Actor actor, decimal percent)
    {
        if (!actor.IsOwner) throw new ScopeViolationException("보험 부담률은 대표만 정합니다.");
        if (percent is < 0 or > 10) throw new ArgumentOutOfRangeException(nameof(percent), "0~10% 사이로 적어 주세요.");
        var biz = await db.Businesses.FirstAsync();
        biz.EmployerInsurancePercent = Math.Round(percent, 2);
        Audit(actor, "insurance.percent", $"{biz.EmployerInsurancePercent}%", null);
        await db.SaveChangesAsync();
    }

    public async Task<List<MonthMoney>> MonthsAsync(Actor actor, int months = 6)
    {
        if (!actor.IsOwner) throw new ScopeViolationException("월 손익은 대표만 봅니다.");
        months = Math.Clamp(months, 1, 24);
        var biz = await db.Businesses.FirstAsync();
        var mission = await CurrentRuleAsync();
        var branches = await db.Branches.OrderBy(b => b.Number).ToListAsync();
        var costs = await db.FixedCosts.ToListAsync();
        var now = NowUtc;
        var current = MonthProfit.MonthOf(now);
        var list = new List<MonthMoney>();
        foreach (var month in MonthProfit.LastMonths(current, months))
        {
            var weeks = MonthProfit.WeekStartsIn(month).Where(s => s <= now).ToList();
            var lines = new List<MonthBranchLine>();
            foreach (var b in branches)
            {
                int n = 0, st = 0, fee = 0, bonus = 0, gift = 0;
                foreach (var s in weeks)
                {
                    var end = s.AddDays(7) < now ? s.AddDays(7) : now;
                    var (riders, gifts) = await WeekRowsAsync(b.Id, s, end);
                    var w = Economics.Week(s, riders, await FeeRuleAsync(b.Id, end.AddSeconds(-1)), mission, gifts);
                    n += w.Deliveries; st += w.StatementKrw; fee += w.FeeKrw; bonus += w.BonusKrw; gift += w.GiftKrw;
                }
                if (n > 0 || gift > 0) lines.Add(new MonthBranchLine(b.Id, $"{b.Number}호 {b.Name}", n, st, fee, bonus, gift));
            }
            var fixedLines = costs.Select(c => new MonthCostLine(c.Name, c.Cycle, MonthProfit.MonthlyShare(c, month))).Where(l => l.Krw > 0).ToList();
            var first = DateOnly.ParseExact(month + "-01", "yyyy-MM-dd");
            var expense = await db.CapitalEntries.Where(e => e.Kind == CapitalKind.Expense && e.OnDate >= first && e.OnDate < first.AddMonths(1)).SumAsync(e => (long?)e.AmountKrw) ?? 0;
            list.Add(new MonthMoney(month, month == current, lines, fixedLines, (int)Math.Min(int.MaxValue, expense), biz.EmployerInsurancePercent));
        }
        return list;
    }

    // ── 자본금 장부(대표만) ─────────────────────────────────────
    public async Task<(CapitalSummary Summary, List<CapitalEntry> Entries)> CapitalAsync(Actor actor)
    {
        if (!actor.IsOwner) throw new ScopeViolationException("자본금은 대표만 봅니다.");
        var biz = await db.Businesses.FirstAsync();
        var entries = await db.CapitalEntries.Where(e => e.BusinessId == biz.Id).OrderByDescending(e => e.OnDate).ThenByDescending(e => e.Id).ToListAsync();
        return (Capital.Summarize(entries, biz.StopLineKrw, biz.BufferPerSetKrw), entries);
    }

    public async Task AddCapitalAsync(Actor actor, CapitalKind kind, long amountKrw, DateOnly onDate, string? memo, int? branchId = null, string? weekKey = null)
    {
        if (!actor.IsOwner) throw new ScopeViolationException("자본금은 대표만 적습니다.");
        if (amountKrw is <= 0 or > 1_000_000_000) throw new ArgumentOutOfRangeException(nameof(amountKrw), "금액을 확인해 주세요.");
        if (weekKey is not null && await db.CapitalEntries.AnyAsync(e => e.WeekKey == weekKey)) throw new InvalidOperationException("이 주 자부담은 이미 장부에 있어요.");
        var m = (memo ?? "").Trim();
        db.CapitalEntries.Add(new CapitalEntry { Kind = kind, AmountKrw = amountKrw, OnDate = onDate, Memo = m.Length > 80 ? m[..80] : m, BranchId = branchId, WeekKey = weekKey,
            CreatedByUserId = actor.UserId, CreatedAtUtc = NowUtc });
        Audit(actor, "capital." + kind, $"{amountKrw:N0}", branchId);
        await db.SaveChangesAsync();
    }

    public async Task SetCapitalSettingsAsync(Actor actor, long stopLineKrw, long bufferPerSetKrw)
    {
        if (!actor.IsOwner) throw new ScopeViolationException("대표만 정합니다.");
        if (stopLineKrw is < 0 or > 10_000_000_000 || bufferPerSetKrw is < 100_000 or > 100_000_000) throw new ArgumentOutOfRangeException(nameof(stopLineKrw));
        var biz = await db.Businesses.FirstAsync();
        biz.StopLineKrw = stopLineKrw; biz.BufferPerSetKrw = bufferPerSetKrw;
        Audit(actor, "capital.settings", $"{stopLineKrw:N0}/{bufferPerSetKrw:N0}", null);
        await db.SaveChangesAsync();
    }

    // 지사 셈에서 나온 끝난 주 자부담(보너스 + 선물 − 관리비 > 0) — 장부에 옮겼는지와 함께
    public sealed record SelfPayWeek(int BranchId, string BranchName, DateTime WeekStartUtc, int SelfPayKrw, string WeekKey, bool Recorded);

    public async Task<List<SelfPayWeek>> SelfPayWeeksAsync(Actor actor, int pastWeeks = 4)
    {
        if (!actor.IsOwner) throw new ScopeViolationException("대표만 봅니다.");
        var list = new List<SelfPayWeek>();
        foreach (var b in await db.Branches.Where(b => b.Status == BranchStatus.Open).OrderBy(b => b.Number).ToListAsync())
            foreach (var w in (await MoneyWeeksAsync(actor, b.Id, pastWeeks)).Where(w => !w.Projected && w.SelfPayKrw > 0))
            {
                var key = $"{b.Id}:{Kst.ToKst(w.WeekStartUtc):yyyy-MM-dd}";
                list.Add(new SelfPayWeek(b.Id, b.Name, w.WeekStartUtc, w.SelfPayKrw, key, await db.CapitalEntries.AnyAsync(e => e.WeekKey == key)));
            }
        return list;
    }

    // ── 관리 첫 화면 요약 ────────────────────────────────────────
    public sealed record AdminBranchCard(BranchOffice Branch, WeekMoney ThisWeek, int GiftCandidates, int GiftRemainingKrw, int RidersBlocked, int RidersSoon, int Notices, bool HasChat, int TalkedThisMonth = 0, int Riders = 0);

    public async Task<List<AdminBranchCard>> AdminCardsAsync(Actor actor)
    {
        var cards = new List<AdminBranchCard>();
        var branches = actor.IsOwner ? (await BranchesAsync(actor)).Where(b => b.Status == BranchStatus.Open).ToList()
            : (await MyBranchAsync(actor) is { } mine ? [mine] : []);
        foreach (var b in branches)
        {
            var week = (await MoneyWeeksAsync(actor, b.Id, 0)).Last();
            var plan = (await PlanAsync(actor, new GiftDraft(b.Id, GiftRuleKind.ThanksThisWeek, DateOnly.FromDateTime(Kst.ToKst(NowUtc)), 1, "감사"))).Plan;
            var statuses = await RiderStatusesAsync(actor, b.Id);
            var talk = await TalkBoardAsync(actor, b.Id);
            cards.Add(new AdminBranchCard(b, week, plan.Count, plan.RemainingKrw, statuses.Count(s => s.Overall == EligibilityLevel.Blocked), statuses.Count(s => s.Overall == EligibilityLevel.Soon),
                await db.Notices.CountAsync(n => n.BranchId == b.Id), await db.BranchLinks.AnyAsync(l => l.BranchId == b.Id && l.Kind == LinkKind.KakaoChat && l.Visible),
                talk.Count(t => t.ThisMonth), talk.Count));
        }
        return cards;
    }

    // ── 기사별 수수료 셈(경영 판단용) ─────────────────────────────────
    // weeksAgo 0 = 이번 주(지금까지), 1 = 지난주 … gradeOverride가 있으면 등급 보너스를 그 값으로 바꿔 「만약」을 셈한다.
    public async Task<RiderProfitWeek> RiderProfitAsync(Actor actor, int branchId, int weeksAgo = 1, int? gradeOverride = null)
    {
        actor.EnsureCanManageBranch(branchId);
        if (actor.Role == Role.Rider) throw new ScopeViolationException("지사장 · 대표만 봅니다.");
        if (weeksAgo is < 0 or > 26) throw new ArgumentOutOfRangeException(nameof(weeksAgo));
        var start = MissionWeek.StartUtc(NowUtc).AddDays(-7 * weeksAgo);
        var end = weeksAgo == 0 ? NowUtc : start.AddDays(7);
        var fee = await FeeRuleAsync(branchId, end.AddSeconds(-1));
        var mission = await db.MissionRules.Where(r => r.EffectiveFromUtc <= start).OrderByDescending(r => r.EffectiveFromUtc).FirstOrDefaultAsync() ?? await CurrentRuleAsync();
        var counts = await db.Deliveries.Where(d => d.BranchId == branchId && d.Status == DeliveryStatus.Completed && d.CompletedAtUtc >= start && d.CompletedAtUtc < end)
            .GroupBy(d => d.RiderId).Select(g => new { g.Key, N = g.Count() }).ToListAsync();
        var ids = counts.Select(c => c.Key).ToList();
        var names = await db.Riders.Where(r => ids.Contains(r.Id)).ToDictionaryAsync(r => r.Id, r => r.DisplayName);
        var unit = (fee?.Kind == FeeKind.PerDelivery ? fee.PerDeliveryKrw : 0) + (gradeOverride ?? fee?.GradeBonusKrw ?? 0);
        return RiderProfit.Week(start, counts.Select(c => (c.Key, names.GetValueOrDefault(c.Key, $"기사 {c.Key}"), c.N)), unit, fee?.WeeklyTargetOrders ?? 0, mission);
    }

    // ── 기사 의무 확인 · 외국인 ─────────────────────────────────────
    public sealed record RiderStatus(Rider Rider, List<EligibilityItem> Items, EligibilityLevel Overall);

    public async Task<List<RiderStatus>> RiderStatusesAsync(Actor actor, int branchId)
    {
        var riders = await RidersOfBranchAsync(actor, branchId);
        // 등록 중(운행 전)인 기사님도 함께 — 배달 전 확인을 여기서 끝내야 운행을 시작할 수 있다
        riders.AddRange(await db.Riders.Where(r => r.State == RiderState.Onboarding && r.HomeBranchId == branchId).OrderBy(r => r.DisplayName).ToListAsync());
        riders = riders.DistinctBy(r => r.Id).ToList();
        var ids = riders.Select(r => r.Id).ToList();
        var records = await db.Compliance.Where(c => ids.Contains(c.RiderId)).ToListAsync();
        var today = DateOnly.FromDateTime(Kst.ToKst(NowUtc));
        return riders.Select(r => { var items = RiderEligibility.Check(r, records, today); return new RiderStatus(r, items, RiderEligibility.Overall(items)); })
            .OrderByDescending(s => s.Overall).ThenBy(s => s.Rider.DisplayName).ToList();
    }

    public async Task RecordComplianceAsync(Actor actor, int riderId, ComplianceKind kind, bool passed, DateOnly checkedOn, DateOnly? validUntil, string? note)
    {
        var branchId = await BranchOfRiderAsync(riderId, NowUtc)
            ?? await db.Riders.Where(r => r.Id == riderId && r.State == RiderState.Onboarding).Select(r => r.HomeBranchId).FirstOrDefaultAsync()   // 등록 중이면 등록한 지사
            ?? throw new ScopeViolationException("소속 지사가 없는 기사입니다.");
        actor.EnsureCanManageBranch(branchId);
        if (actor.Role == Role.Rider) throw new ScopeViolationException("확인은 지사장이 합니다.");
        db.Compliance.Add(new RiderCompliance { RiderId = riderId, BranchId = branchId, Kind = kind, Passed = passed, CheckedOn = checkedOn, ValidUntil = validUntil,
            Note = note?.Trim() is { Length: > 0 } n ? n[..Math.Min(80, n.Length)] : null, CheckedByUserId = actor.UserId });
        Audit(actor, "compliance." + kind, $"rider:{riderId}:{(passed ? "통과" : "문제")}", branchId);
        await db.SaveChangesAsync();
    }

    public async Task SetForeignAsync(Actor actor, int riderId, string? visa, DateOnly? stayUntil, string? alienRegNo, bool baeminVerified, bool idSent)
    {
        var branchId = await BranchOfRiderAsync(riderId, NowUtc) ?? throw new ScopeViolationException("소속 지사가 없는 기사입니다.");
        actor.EnsureCanManageBranch(branchId);
        var rider = await db.Riders.FirstAsync(r => r.Id == riderId);
        rider.Nationality = Nationality.Foreign;
        rider.VisaType = RiderEligibility.NormalizeVisa(visa);
        rider.StayUntil = stayUntil;
        if (!string.IsNullOrWhiteSpace(alienRegNo)) rider.AlienRegNoProtected = protector.Protect("rider.alien-reg-no", alienRegNo.Trim());
        rider.BaeminForeignVerifiedAtUtc = baeminVerified ? rider.BaeminForeignVerifiedAtUtc ?? NowUtc : null;
        rider.BaeminIdSentAtUtc = idSent ? rider.BaeminIdSentAtUtc ?? NowUtc : null;
        Audit(actor, "rider.foreign", $"rider:{riderId}:{rider.VisaType}", branchId);
        await db.SaveChangesAsync();
    }

    // ── 공통 ─────────────────────────────────────────────
    public async Task<MissionRule> CurrentRuleAsync()
    {
        var now = NowUtc;
        return await db.MissionRules.Where(r => r.EffectiveFromUtc <= now && (r.EffectiveToUtc == null || now < r.EffectiveToUtc))
            .OrderByDescending(r => r.EffectiveFromUtc).FirstOrDefaultAsync() ?? new MissionRule();
    }

    private void Audit(Actor actor, string action, string target, int? branchId) =>
        db.AuditLogs.Add(new AuditLog { AtUtc = NowUtc, ActorUserId = actor.UserId, Action = action, Target = target, BranchId = branchId });
}
