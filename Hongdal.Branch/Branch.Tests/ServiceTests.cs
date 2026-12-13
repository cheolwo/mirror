using System.Security.Cryptography;
using Hongdal.Branch.Domain;
using Hongdal.Branch.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Hongdal.Branch.Tests;

public sealed class FixedClock(DateTime utc) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => new(utc, TimeSpan.Zero);
}

public sealed class Harness : IDisposable
{
    private readonly SqliteConnection connection = new("DataSource=:memory:");
    public BranchDbContext Db { get; }
    public FieldProtector Protector { get; } = new(RandomNumberGenerator.GetBytes(32));
    public BranchServices Services { get; }
    public static readonly DateTime Now = Kst.ToUtc(new DateTime(2026, 12, 4, 15, 0, 0));      // 금요일 오후

    public Harness()
    {
        connection.Open();
        Db = new BranchDbContext(new DbContextOptionsBuilder<BranchDbContext>().UseSqlite(connection).Options);
        Db.Database.EnsureCreated();
        var clock = new FixedClock(Now);
        DevSeed.Run(Db, Protector, clock);
        // 다른 지사(2호)에 기사 하나 · 지사장 하나
        Db.Branches.Single(b => b.Id == 2).Status = BranchStatus.Open;
        Db.Riders.Add(new Rider { Id = 50, DisplayName = "기사 50", PhoneProtected = Protector.Protect("rider.phone", "010-0000-0050"), PhoneLast4 = "0050" });
        Db.Memberships.Add(new RiderMembership { RiderId = 50, BranchId = 2, FromUtc = Now.AddDays(-30) });
        Db.Consents.Add(new RiderConsent { RiderId = 50, Kind = ConsentKind.GiftReceive, Version = "t", AgreedAtUtc = Now.AddDays(-30) });
        Db.Deliveries.Add(new Delivery { BranchId = 2, RiderId = 50, CompletedAtUtc = Now.AddHours(-2), FeeKrw = 3_500, Status = DeliveryStatus.Completed });
        Db.SaveChanges();
        Services = new BranchServices(Db, Protector, new DryRunGiftSender(), clock);
    }

    public static Actor Owner => new(1, Role.Owner, null, null, "대표");
    public static Actor Manager1 => new(2, Role.Manager, 1, null, "중랑지사장");
    public static Actor Manager2 => new(3, Role.Manager, 2, null, "동대문지사장");
    public static Actor Rider(int id) => new(10 + id, Role.Rider, null, id, $"기사 {id:D2}");

    public void Dispose()
    {
        Db.Dispose();
        connection.Dispose();
    }
}

public class ScopeTests
{
    [Fact]
    public async Task Manager_sees_only_own_branch()
    {
        using var h = new Harness();
        var riders = await h.Services.RidersOfBranchAsync(Harness.Manager1, 1);
        Assert.Equal(6, riders.Count);
        Assert.DoesNotContain(riders, r => r.Id == 50);
        await Assert.ThrowsAsync<ScopeViolationException>(() => h.Services.RidersOfBranchAsync(Harness.Manager1, 2));
        Assert.Single(await h.Services.BranchesAsync(Harness.Manager1));
        Assert.Equal(5, (await h.Services.BranchesAsync(Harness.Owner)).Count);
    }

    [Fact]
    public async Task Rider_cannot_use_manager_functions()
    {
        using var h = new Harness();
        await Assert.ThrowsAsync<ScopeViolationException>(() => h.Services.LinksAsync(Harness.Rider(1), 1));
        await Assert.ThrowsAsync<ScopeViolationException>(() => h.Services.PlanAsync(Harness.Rider(1),
            new BranchServices.GiftDraft(1, GiftRuleKind.DeliveredOnDay, new DateOnly(2026, 12, 4), 1, "")));
    }

    [Fact]
    public async Task Only_owner_sets_budget()
    {
        using var h = new Harness();
        await Assert.ThrowsAsync<ScopeViolationException>(() => h.Services.SetBudgetAsync(Harness.Manager1, 1, "2026-12", 1));
        await h.Services.SetBudgetAsync(Harness.Owner, 1, "2026-12", 50_000);
        Assert.Equal(50_000, (await h.Services.BudgetAsync(Harness.Manager1, 1, "2026-12")).Budget);
    }

    [Fact]
    public async Task Rider_week_counts_from_wednesday_six()
    {
        using var h = new Harness();
        var week = await h.Services.MyWeekAsync(Harness.Rider(1));
        Assert.Equal("12.02(수) ~ 12.08(화)", week.Label);
        var start = MissionWeek.StartUtc(Harness.Now);
        var expected = h.Db.Deliveries.Count(d => d.RiderId == 1 && d.Status == DeliveryStatus.Completed && d.CompletedAtUtc >= start && d.CompletedAtUtc < start.AddDays(7));
        Assert.Equal(expected, week.Completed);
        // 받을 돈(예정) = 배달료 + 보너스 − 원천세(3.3%면) — 보험료는 정산서 오기 전 0
        var (it, lt) = Payroll.Withholding(week.FeeKrw + week.BonusKrw, week.Income);
        Assert.Equal(week.FeeKrw + week.BonusKrw - it - lt, week.PayKrw);
        Assert.Equal(it + lt, week.WithholdingKrw);
    }
}

public class GiftFlowTests
{
    [Fact]
    public async Task Approve_sends_to_consenting_riders_within_budget_once()
    {
        using var h = new Harness();
        var draft = new BranchServices.GiftDraft(1, GiftRuleKind.ThanksThisWeek, new DateOnly(2026, 12, 4), 1, "이번 주도 고맙습니다");
        var (plan, _, month) = await h.Services.PlanAsync(Harness.Manager1, draft);
        Assert.Equal("2026-12", month);
        Assert.Equal(4, plan.Count);                       // 동의한 01 · 02 · 03 · 05
        Assert.DoesNotContain(plan.Candidates, c => c.RiderId == 50);
        var (sent, failed) = await h.Services.ApproveAsync(Harness.Manager1, draft, "");
        Assert.Equal((4, 0), (sent, failed));
        Assert.Equal(4 * 4_500, (await h.Services.BudgetAsync(Harness.Manager1, 1, "2026-12")).Spent);
        var again = await h.Services.PlanAsync(Harness.Manager1, draft);
        Assert.Equal(0, again.Plan.Count);                 // 같은 규칙 · 같은 주에는 두 번 안 보냄
        await Assert.ThrowsAsync<InvalidOperationException>(() => h.Services.ApproveAsync(Harness.Manager1, draft, ""));
        Assert.Contains(h.Db.AuditLogs, a => a.Action == "gift.approve" && a.ActorUserId == 2);
        Assert.All(h.Db.GiftSends, g => Assert.StartsWith("dry-", g.ProviderOrderId));
    }

    [Fact] // 화요일(12/1)에 「이번 주」를 고르면 주는 11/25(수)에 시작하지만 예산은 보내는 달(12월)
    public async Task Budget_month_is_the_sending_month_even_if_week_started_last_month()
    {
        using var h = new Harness();
        var services = new BranchServices(h.Db, h.Protector, new DryRunGiftSender(), new FixedClock(Kst.ToUtc(new DateTime(2026, 12, 1, 12, 0, 0))));
        var (plan, _, month) = await services.PlanAsync(Harness.Manager1, new BranchServices.GiftDraft(1, GiftRuleKind.ThanksThisWeek, new DateOnly(2026, 12, 1), 1, ""));
        Assert.Equal("2026-12", month);
        Assert.Equal(100_000, plan.BudgetKrw);
    }

    [Fact]
    public async Task Manager_cannot_send_for_other_branch()
    {
        using var h = new Harness();
        var draft = new BranchServices.GiftDraft(2, GiftRuleKind.DeliveredOnDay, new DateOnly(2026, 12, 4), 1, "");
        await Assert.ThrowsAsync<ScopeViolationException>(() => h.Services.ApproveAsync(Harness.Manager1, draft, ""));
    }

    [Fact]
    public async Task Over_budget_is_refused_on_the_server()
    {
        using var h = new Harness();
        await h.Services.SetBudgetAsync(Harness.Owner, 1, "2026-12", 9_000);
        var draft = new BranchServices.GiftDraft(1, GiftRuleKind.ThanksThisWeek, new DateOnly(2026, 12, 4), 1, "");
        await Assert.ThrowsAsync<InvalidOperationException>(() => h.Services.ApproveAsync(Harness.Manager1, draft, ""));
    }

    [Fact]
    public async Task Withdrawn_consent_drops_rider()
    {
        using var h = new Harness();
        await h.Services.SetMyGiftConsentAsync(Harness.Rider(1), false);
        var (plan, _, _) = await h.Services.PlanAsync(Harness.Manager1, new BranchServices.GiftDraft(1, GiftRuleKind.ThanksThisWeek, new DateOnly(2026, 12, 4), 1, ""));
        Assert.Equal("응원 선물 받기 동의 안 함", plan.Candidates.Single(c => c.RiderId == 1).ExcludedBecause);
    }
}

public class LinkAndProtectTests
{
    [Fact]
    public async Task Links_are_checked_and_scoped()
    {
        using var h = new Harness();
        Assert.NotNull(await h.Services.AddLinkAsync(Harness.Manager1, 1, LinkKind.YouTube, "https://evil.example", null));
        Assert.Null(await h.Services.AddLinkAsync(Harness.Manager1, 1, LinkKind.Instagram, "instagram.com/hongdal_jungnang", "중랑지사 인스타"));
        await Assert.ThrowsAsync<ScopeViolationException>(() => h.Services.AddLinkAsync(Harness.Manager2, 1, LinkKind.TikTok, "https://tiktok.com/@x", null));
        var links = await h.Services.VisibleLinksAsync(1);
        Assert.Single(links);
        Assert.Equal("https://instagram.com/hongdal_jungnang", links[0].Url);
        await Assert.ThrowsAsync<ScopeViolationException>(() => h.Services.RemoveLinkAsync(Harness.Manager2, links[0].Id));
    }

    [Fact]
    public void Protector_round_trips_and_binds_field()
    {
        var p = new FieldProtector(RandomNumberGenerator.GetBytes(32));
        var a = p.Protect("rider.phone", "010-1234-5678")!;
        Assert.NotEqual(a, p.Protect("rider.phone", "010-1234-5678"));
        Assert.Equal("010-1234-5678", p.Unprotect("rider.phone", a));
        Assert.ThrowsAny<CryptographicException>(() => p.Unprotect("rider.account", a));
        Assert.DoesNotContain("1234", a);
    }
}

public class MoneyTests
{
    [Fact]
    public async Task Owner_changes_mission_from_next_wednesday_only_when_fee_wins()
    {
        using var h = new Harness();
        await Assert.ThrowsAsync<ScopeViolationException>(() => h.Services.ChangeMissionAsync(Harness.Manager1, 100, 1_000));
        await h.Services.SetFeeRuleAsync(Harness.Owner, 1, FeeKind.PerDelivery, 300, 0, false, ownerTopUpKrw: 0);
        var over = await Assert.ThrowsAsync<InvalidOperationException>(() => h.Services.ChangeMissionAsync(Harness.Owner, 100, 1_000));
        Assert.Contains("중랑", over.Message);                                                                          // 자부담 없이 관리비 300원이면 넘음
        await h.Services.SetFeeRuleAsync(Harness.Owner, 1, FeeKind.PerDelivery, 500, 0, false);
        var noFee = await Assert.ThrowsAsync<InvalidOperationException>(() => h.Services.ChangeMissionAsync(Harness.Owner, 100, 1_000));
        Assert.Contains("동대문", noFee.Message);                                                                       // 운영 지사는 모두 수수료가 있어야
        await h.Services.SetFeeRuleAsync(Harness.Owner, 2, FeeKind.PerDelivery, 500, 0, false);
        await Assert.ThrowsAsync<InvalidOperationException>(() => h.Services.ChangeMissionAsync(Harness.Owner, 10, 5_000));   // 보너스가 수수료를 넘음
        var from = await h.Services.ChangeMissionAsync(Harness.Owner, 110, 1_000);
        Assert.Equal(Kst.ToUtc(new DateTime(2026, 12, 9, 6, 0, 0)), from);                                              // 다음 수요일 06:00
        Assert.Equal(100, (await h.Services.CurrentRuleAsync()).Threshold);                                             // 이번 주는 그대로
        Assert.Equal(110, (await h.Services.NextMissionAsync())!.Threshold);
    }

    [Fact]
    public async Task Money_weeks_are_scoped_and_include_projection()
    {
        using var h = new Harness();
        var weeks = await h.Services.MoneyWeeksAsync(Harness.Manager1, 1);
        Assert.Equal(5, weeks.Count);
        Assert.True(weeks[^1].Projected);
        Assert.True(weeks[^2].FeeKrw > 0);
        await Assert.ThrowsAsync<ScopeViolationException>(() => h.Services.MoneyWeeksAsync(Harness.Manager2, 1));
        await Assert.ThrowsAsync<ScopeViolationException>(() => h.Services.SetFeeRuleAsync(Harness.Manager1, 1, FeeKind.PerDelivery, 1, 0, false));
    }
}

public class ComplianceServiceTests
{
    [Fact]
    public async Task Statuses_are_scoped_and_foreign_number_is_encrypted()
    {
        using var h = new Harness();
        var rows = await h.Services.RiderStatusesAsync(Harness.Manager1, 1);
        Assert.Equal(6, rows.Count);
        Assert.Equal(EligibilityLevel.Blocked, rows.Single(r => r.Rider.Id == 6).Overall);            // 면허 확인 기한 지남(시험 자료)
        await Assert.ThrowsAsync<ScopeViolationException>(() => h.Services.RiderStatusesAsync(Harness.Manager2, 1));
        await Assert.ThrowsAsync<ScopeViolationException>(() => h.Services.RecordComplianceAsync(Harness.Manager2, 1, ComplianceKind.LicenseValidity, true, new DateOnly(2026, 12, 4), null, null));
        await h.Services.SetForeignAsync(Harness.Manager1, 2, "f2", new DateOnly(2028, 1, 1), "123456-7890123", true, false);
        var r2 = h.Db.Riders.Single(r => r.Id == 2);
        Assert.Equal("F-2", r2.VisaType);
        Assert.DoesNotContain("7890123", r2.AlienRegNoProtected);
        Assert.Equal("123456-7890123", h.Protector.Unprotect("rider.alien-reg-no", r2.AlienRegNoProtected));
    }
}

public class RiderProfitServiceTests
{
    [Fact]
    public async Task Profit_is_scoped_and_hidden_from_riders()
    {
        using var h = new Harness();
        var w = await h.Services.RiderProfitAsync(Harness.Manager1, 1, 1);
        Assert.Equal(6, w.Rows.Count);
        Assert.Equal(300, w.UnitKrw);
        Assert.Equal(680, w.TargetOrders);
        var dia = await h.Services.RiderProfitAsync(Harness.Manager1, 1, 1, gradeOverride: 350);
        Assert.Equal(650, dia.UnitKrw);
        Assert.True(dia.NetKrw > w.NetKrw);
        await Assert.ThrowsAsync<ScopeViolationException>(() => h.Services.RiderProfitAsync(Harness.Manager2, 1));
        await Assert.ThrowsAsync<ScopeViolationException>(() => h.Services.RiderProfitAsync(Harness.Rider(1), 1));
    }
}

public class AdminServiceTests
{
    [Fact]
    public async Task Capital_is_owner_only_and_week_topup_recorded_once()
    {
        using var h = new Harness();
        await Assert.ThrowsAsync<ScopeViolationException>(() => h.Services.CapitalAsync(Harness.Manager1));
        var (sum, entries) = await h.Services.CapitalAsync(Harness.Owner);
        Assert.Equal(13_550_000, sum.BalanceKrw);
        Assert.Equal(1, sum.SetsAffordable);
        await h.Services.AddCapitalAsync(Harness.Owner, CapitalKind.TopUp, 100_000, new DateOnly(2026, 12, 4), "t", 1, "1:2026-11-25");
        await Assert.ThrowsAsync<InvalidOperationException>(() => h.Services.AddCapitalAsync(Harness.Owner, CapitalKind.TopUp, 100_000, new DateOnly(2026, 12, 4), "t", 1, "1:2026-11-25"));
        Assert.Equal(13_450_000, (await h.Services.CapitalAsync(Harness.Owner)).Summary.BalanceKrw);
    }

    [Fact]
    public async Task Notices_and_chat_are_for_members_only()
    {
        using var h = new Harness();
        Assert.NotEmpty(await h.Services.NoticesAsync(Harness.Rider(1), 1));
        await Assert.ThrowsAsync<ScopeViolationException>(() => h.Services.NoticesAsync(Harness.Rider(1), 2));
        await Assert.ThrowsAsync<ScopeViolationException>(() => h.Services.AddNoticeAsync(Harness.Manager2, 1, "x", "y", false));
        await h.Services.AddNoticeAsync(Harness.Manager1, 1, "비 오는 날 조심", "미끄러워요", true);
        Assert.Equal("비 오는 날 조심", (await h.Services.NoticesAsync(Harness.Rider(2), 1)).First().Title);
        Assert.Contains(await h.Services.MemberLinksAsync(Harness.Rider(1), 1), l => l.Kind == LinkKind.KakaoChat);
        Assert.DoesNotContain(await h.Services.VisibleLinksAsync(1), l => !LinkRules.IsPublic(l.Kind));
        var rooms = await h.Services.DiscordRoomsAsync(Harness.Rider(1));
        Assert.Equal(["중랑방", "광진방", "노원방"], rooms.Select(r => r.Title));
        Assert.True(rooms[0].Mine);
        var cards = await h.Services.AdminCardsAsync(Harness.Manager1);
        Assert.Single(cards);
        Assert.True(cards[0].HasChat);
    }
}

public class TransferTests
{
    [Fact]
    public async Task Move_next_wednesday_then_return_home_right_away()
    {
        using var h = new Harness();                                   // 지금 = 2026-12-04(금) 15:00 KST, 2호(동대문) 운영 중
        var r = await h.Services.RequestMoveAsync(Harness.Rider(1), 2, false);
        Assert.Equal(Kst.ToUtc(new DateTime(2026, 12, 9, 6, 0, 0)), r.EffectiveUtc);
        await Assert.ThrowsAsync<InvalidOperationException>(() => h.Services.RequestMoveAsync(Harness.Rider(1), 2, false));   // 겹치기 막음
        await Assert.ThrowsAsync<InvalidOperationException>(() => h.Services.RequestMoveAsync(Harness.Rider(2), 3, false));   // 준비 중 지사
        await Assert.ThrowsAsync<ScopeViolationException>(() => h.Services.CompleteMoveAsync(Harness.Manager1, r.Id));           // 대상 지사장만
        await h.Services.CompleteMoveAsync(Harness.Manager2, r.Id);
        Assert.Equal(1, await h.Services.BranchOfRiderAsync(1, Harness.Now));                         // 수요일 전엔 그대로
        Assert.Equal(2, await h.Services.BranchOfRiderAsync(1, r.EffectiveUtc.AddMinutes(1)));        // 수요일 06:00부터 동대문

        // 그 뒤 동대문에서 타다가 바로 복귀
        var later = r.EffectiveUtc.AddDays(1);
        Assert.Equal(1, h.Db.Memberships.Count(m => m.RiderId == 1 && m.BranchId == 1));
        var ret = new TransferRequest { RiderId = 1, FromBranchId = 2, ToBranchId = 1, IsReturn = true, RequestedAtUtc = later, EffectiveUtc = later };
        Assert.True(ret.IsReturn);
        var moves = await h.Services.MyMovesAsync(Harness.Rider(1));
        Assert.Equal(1, moves.HomeBranchId);
        Assert.Contains(moves.Branches, b => b.Branch.Id == 2 && !b.IsMine);
    }

    [Fact]
    public async Task Return_home_is_immediate_after_processing()
    {
        using var h = new Harness();
        // 기사 3을 지금 동대문 소속으로 옮겨 둔 상태에서 시작
        foreach (var m in h.Db.Memberships.Where(m => m.RiderId == 3)) m.ToUtc = Harness.Now.AddDays(-1);
        h.Db.Memberships.Add(new RiderMembership { RiderId = 3, BranchId = 2, FromUtc = Harness.Now.AddDays(-1) });
        h.Db.SaveChanges();
        var r = await h.Services.RequestMoveAsync(Harness.Rider(3), 0, true);
        Assert.Equal(1, r.ToBranchId);
        Assert.Equal(Harness.Now, r.EffectiveUtc);
        await h.Services.CompleteMoveAsync(Harness.Manager1, r.Id);
        Assert.Equal(1, await h.Services.BranchOfRiderAsync(3, Harness.Now.AddSeconds(1)));
        var info = await h.Services.MyInfoAsync(Harness.Rider(3));
        Assert.Equal("중랑", info.BranchName);
    }
}

public class LifecycleTests
{
    [Fact]
    public async Task Register_activate_login_leave()
    {
        using var h = new Harness();
        var r = await h.Services.RegisterRiderAsync(Harness.Manager1, 1, "홍길동", "010-1234-5678", IncomeType.Withholding33, "hong01", "시험은행|111-222-333|홍길동");
        Assert.Equal(RiderState.Onboarding, r.State);
        Assert.Equal("홍**(5678)", r.DisplayName);
        Assert.DoesNotContain("111-222-333", r.AccountProtected);
        var (login, code) = await h.Services.IssueCodeAsync(Harness.Manager1, r.Id);
        Assert.Null(await h.Services.CheckLoginAsync(login, code));                       // 운행 전엔 소속 아님 → 못 들어옴
        await Assert.ThrowsAsync<InvalidOperationException>(() => h.Services.ActivateAsync(Harness.Manager1, r.Id));   // 배달 전 확인 안 끝남
        foreach (var k in new[] { ComplianceKind.CriminalRecord, ComplianceKind.LicenseValidity, ComplianceKind.PaidTransportInsurance })
            h.Db.Compliance.Add(new RiderCompliance { RiderId = r.Id, BranchId = 1, Kind = k, Passed = true, CheckedOn = new DateOnly(2026, 12, 3), ValidUntil = new DateOnly(2027, 6, 1), CheckedByUserId = 2 });
        h.Db.SaveChanges();
        await Assert.ThrowsAsync<ScopeViolationException>(() => h.Services.ActivateAsync(Harness.Manager2, r.Id));
        await h.Services.ActivateAsync(Harness.Manager1, r.Id);
        var user = await h.Services.CheckLoginAsync(login, code);
        Assert.NotNull(user);
        Assert.Null(await h.Services.CheckLoginAsync(login, "AAAAAAAA"));

        await h.Services.RequestLeaveAsync(new Actor(user!.Id, Role.Rider, null, r.Id, r.DisplayName));
        Assert.Contains((await h.Services.RosterAsync(Harness.Manager1, 1)), x => x.Rider.Id == r.Id && x.Rider.LeaveRequestedAtUtc != null);
        await h.Services.CompleteLeaveAsync(Harness.Manager1, r.Id, immediate: true);
        Assert.False(await h.Services.StillAllowedAsync(user.Id));                          // 바로 로그인 끊김
        Assert.Null(await h.Services.CheckLoginAsync(login, code));
        await Assert.ThrowsAsync<InvalidOperationException>(() => h.Services.IssueCodeAsync(Harness.Manager1, r.Id));
    }

    [Fact]
    public async Task Weekly_settlement_build_approve_export()
    {
        using var h = new Harness();
        var week = MissionWeek.StartUtc(Harness.Now).AddDays(-7);
        await Assert.ThrowsAsync<InvalidOperationException>(() => h.Services.BuildSettlementAsync(Harness.Manager1, 1, MissionWeek.StartUtc(Harness.Now)));
        var lines = await h.Services.BuildSettlementAsync(Harness.Manager1, 1, week);
        Assert.Equal(6, lines.Count);
        Assert.Equal(0, lines.Single(l => l.RiderId == 6).WithholdingKrw);
        Assert.All(lines, line =>
        {
            Assert.Null(line.Detail);
            Assert.Equal(line.DeliveryFeeKrw + line.MissionBonusKrw - line.InsuranceKrw - line.WithholdingKrw, line.PayKrw);
        });
        await Assert.ThrowsAsync<ScopeViolationException>(() => h.Services.ApproveSettlementAsync(Harness.Manager2, 1, week));
        await Assert.ThrowsAsync<InvalidOperationException>(() => h.Services.ApproveSettlementAsync(Harness.Manager1, 1, week));
        await Assert.ThrowsAsync<InvalidOperationException>(() => h.Services.TransferCsvAsync(Harness.Manager1, 1, week));

        var id = lines.Single(l => l.RiderId == 1).Id;
        var amounts = new SettlementStatementAmounts(
            Deliveries: 21, DeliveryFeeKrw: 100_000, PlatformBonusKrw: 12_000, MissionBonusKrw: 8_000,
            IncomeTaxKrw: 3_300, LocalIncomeTaxKrw: 330, EmploymentInsuranceKrw: 850,
            IndustrialAccidentInsuranceKrw: 1_060, HourlyInsuranceKrw: 2_000, OtherDeductionKrw: 550,
            ExpectedPayKrw: 111_910, OtherDeductionReason: "정산서 조정 금액");
        await Assert.ThrowsAsync<ScopeViolationException>(() => h.Services.RecordSettlementStatementAsync(Harness.Manager2, 1, week, id, amounts));
        await Assert.ThrowsAsync<ScopeViolationException>(() => h.Services.RecordSettlementStatementAsync(Harness.Rider(1), 1, week, id, amounts));
        await Assert.ThrowsAsync<InvalidOperationException>(() => h.Services.RecordSettlementStatementAsync(Harness.Owner, 2, week, id, amounts));
        await Assert.ThrowsAsync<InvalidOperationException>(() => h.Services.RecordSettlementStatementAsync(Harness.Manager1, 1, week.AddDays(-7), id, amounts));
        await Assert.ThrowsAsync<InvalidOperationException>(() => h.Services.RecordSettlementStatementAsync(Harness.Manager1, 1, week, id, amounts with { ExpectedPayKrw = 111_911 }));
        Assert.Null((await h.Services.SettlementWeekAsync(Harness.Manager1, 1, week)).Single(line => line.Id == id).Detail);

        await h.Services.RecordSettlementStatementAsync(Harness.Manager1, 1, week, id, amounts);
        Assert.Empty(await h.Services.MySettlementsAsync(Harness.Rider(1)));
        foreach (var delivery in h.Db.Deliveries.Where(d => d.BranchId == 1 && d.RiderId == 1
            && d.CompletedAtUtc >= week && d.CompletedAtUtc < week.AddDays(7)))
            delivery.Status = DeliveryStatus.Canceled;
        await h.Db.SaveChangesAsync();
        h.Db.ChangeTracker.Clear();
        var rebuilt = (await h.Services.BuildSettlementAsync(Harness.Manager1, 1, week)).Single(line => line.RiderId == 1);
        Assert.Equal(id, rebuilt.Id);
        Assert.NotNull(rebuilt.Detail);
        Assert.Equal(amounts.ExpectedPayKrw, rebuilt.PayKrw);

        await h.Services.ApproveSettlementAsync(Harness.Manager1, 1, week);
        Assert.All((await h.Services.SettlementWeekAsync(Harness.Manager1, 1, week)).Where(line => line.Id != id),
            line => Assert.Equal(SettlementStatus.Draft, line.Status));
        var changed = amounts with { PlatformBonusKrw = 13_000, ExpectedPayKrw = 112_910 };
        await Assert.ThrowsAsync<InvalidOperationException>(() => h.Services.RecordSettlementStatementAsync(Harness.Manager1, 1, week, id, changed));
        await Assert.ThrowsAsync<ScopeViolationException>(() => h.Services.TransferCsvAsync(Harness.Manager2, 1, week));
        var csv = await h.Services.TransferCsvAsync(Harness.Manager1, 1, week);
        Assert.StartsWith("은행,계좌번호,예금주,금액", csv);
        Assert.StartsWith("시험은행,000-0000-0001,시험기사1,111910,", Assert.Single(csv.Split('\n', StringSplitOptions.RemoveEmptyEntries).Skip(1)));

        h.Db.ChangeTracker.Clear();
        var statement = Assert.Single(await h.Services.MySettlementStatementsAsync(Harness.Rider(1)));
        Assert.Equal(h.Db.Branches.Single(b => b.Id == 1).Name, statement.BranchName);
        var mine = statement.Settlement;
        Assert.Equal(id, mine.Id);
        Assert.Equal(SettlementStatus.Exported, mine.Status);
        Assert.Equal(amounts.Deliveries, mine.Deliveries);
        Assert.Equal(amounts.DeliveryFeeKrw, mine.DeliveryFeeKrw);
        Assert.Equal(amounts.MissionBonusKrw, mine.MissionBonusKrw);
        Assert.Equal(amounts.ExpectedPayKrw, mine.PayKrw);
        var detail = Assert.IsType<WeeklySettlementDetail>(mine.Detail);
        Assert.Equal(amounts.PlatformBonusKrw, detail.PlatformBonusKrw);
        Assert.Equal(amounts.IncomeTaxKrw, detail.IncomeTaxKrw);
        Assert.Equal(amounts.LocalIncomeTaxKrw, detail.LocalIncomeTaxKrw);
        Assert.Equal(amounts.EmploymentInsuranceKrw, detail.EmploymentInsuranceKrw);
        Assert.Equal(amounts.IndustrialAccidentInsuranceKrw, detail.IndustrialAccidentInsuranceKrw);
        Assert.Equal(amounts.HourlyInsuranceKrw, detail.HourlyInsuranceKrw);
        Assert.Equal(amounts.OtherDeductionKrw, detail.OtherDeductionKrw);
        Assert.Equal(amounts.OtherDeductionReason, detail.OtherDeductionReason);
        Assert.Empty(await h.Services.MySettlementStatementsAsync(Harness.Rider(2)));
        Assert.Empty(await h.Services.MySettlementsAsync(Harness.Rider(50)));
    }

    [Fact]
    public async Task Weekly_settlement_excludes_canceled_deliveries_and_removes_empty_draft()
    {
        using var h = new Harness();
        var week = MissionWeek.StartUtc(Harness.Now).AddDays(-7);
        h.Db.Deliveries.RemoveRange(h.Db.Deliveries.Where(d => d.RiderId == 1));
        h.Db.MissionRules.Single().Threshold = 1;
        var first = new Delivery { BranchId = 1, RiderId = 1, CompletedAtUtc = week.AddHours(1), FeeKrw = 4_000, Status = DeliveryStatus.Completed };
        var second = new Delivery { BranchId = 1, RiderId = 1, CompletedAtUtc = week.AddHours(2), FeeKrw = 6_000, Status = DeliveryStatus.Completed };
        h.Db.Deliveries.AddRange(first, second,
            new Delivery { BranchId = 1, RiderId = 1, CompletedAtUtc = week.AddHours(3), FeeKrw = 5_410, Status = DeliveryStatus.Canceled },
            new Delivery { BranchId = 2, RiderId = 1, CompletedAtUtc = week.AddHours(4), FeeKrw = 4_770, Status = DeliveryStatus.Canceled });
        await h.Db.SaveChangesAsync();

        var draft = (await h.Services.BuildSettlementAsync(Harness.Manager1, 1, week)).Single(line => line.RiderId == 1);
        Assert.Equal(2, draft.Deliveries);
        Assert.Equal(10_000, draft.DeliveryFeeKrw);
        Assert.Equal(1_000, draft.MissionBonusKrw);
        Assert.Equal(360, draft.WithholdingKrw);
        Assert.Equal(10_640, draft.PayKrw);

        first.Status = DeliveryStatus.Canceled;
        second.Status = DeliveryStatus.Canceled;
        await h.Db.SaveChangesAsync();
        h.Db.ChangeTracker.Clear();

        var rebuilt = await h.Services.BuildSettlementAsync(Harness.Manager1, 1, week);
        Assert.DoesNotContain(rebuilt, line => line.RiderId == 1);
        Assert.NotEmpty(rebuilt);
        Assert.False(await h.Db.Settlements.AnyAsync(line => line.Id == draft.Id));
        Assert.Equal(4, await h.Db.Deliveries.CountAsync(d => d.RiderId == 1 && d.Status == DeliveryStatus.Canceled));
    }

    [Fact]
    public async Task Weekly_settlement_zero_is_verified_and_legacy_approval_remains_visible()
    {
        using var h = new Harness();
        var week = MissionWeek.StartUtc(Harness.Now).AddDays(-7);
        var drafts = await h.Services.BuildSettlementAsync(Harness.Manager1, 1, week);
        var draft = drafts.Single(line => line.RiderId == 6);
        var legacy = Payroll.Line(1, h.Db.Riders.Single(rider => rider.Id == 6), week.AddDays(-7), 10, 60_000, 0);
        legacy.Status = SettlementStatus.Approved;
        h.Db.Settlements.Add(legacy);
        await h.Db.SaveChangesAsync();
        // 상세 테이블을 도입하기 전 DB에 적용해도 기존 승인은 그대로 조회된다.
        await h.Db.Database.ExecuteSqlRawAsync("DROP TABLE weekly_settlement_detail");
        SchemaAdd.EnsureNewTables(h.Db);
        SchemaAdd.EnsureNewTables(h.Db);

        var zero = new SettlementStatementAmounts(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
        await h.Services.RecordSettlementStatementAsync(Harness.Manager1, 1, week, draft.Id, zero);
        await h.Services.ApproveSettlementAsync(Harness.Manager1, 1, week);
        await Assert.ThrowsAsync<InvalidOperationException>(() => h.Services.TransferCsvAsync(Harness.Manager1, 1, week));
        h.Db.ChangeTracker.Clear();

        var mine = await h.Services.MySettlementsAsync(Harness.Rider(6));
        Assert.Collection(mine, current =>
        {
            Assert.Equal(draft.Id, current.Id);
            Assert.Equal(0, current.PayKrw);
            Assert.Equal(0, Assert.IsType<WeeklySettlementDetail>(current.Detail).EmploymentInsuranceKrw);
        }, older =>
        {
            Assert.Equal(legacy.Id, older.Id);
            Assert.Equal(60_000, older.PayKrw);
            Assert.Null(older.Detail);
        });
    }
}

public class TalkTests
{
    [Fact]
    public async Task Talk_board_orders_not_yet_first_and_is_scoped()
    {
        using var h = new Harness();
        var rows = await h.Services.TalkBoardAsync(Harness.Manager1, 1);
        Assert.Equal(6, rows.Count);
        Assert.False(rows[0].ThisMonth);                                  // 아직 안 한 분이 위로
        Assert.Equal(2, rows.Count(r => r.ThisMonth));                    // 기사 01 · 03
        Assert.StartsWith("010", rows[0].Phone);                          // 지사장은 전화 걸 수 있게
        await h.Services.LogTalkAsync(Harness.Manager1, 1, 2, ContactChannel.Meet, "광진 신청 도와드림", false);
        Assert.Equal(3, (await h.Services.TalkBoardAsync(Harness.Manager1, 1)).Count(r => r.ThisMonth));
        await Assert.ThrowsAsync<ScopeViolationException>(() => h.Services.TalkBoardAsync(Harness.Manager2, 1));
        await Assert.ThrowsAsync<ScopeViolationException>(() => h.Services.LogTalkAsync(Harness.Manager1, 1, 50, ContactChannel.Call, "x", false));   // 다른 지사 기사
        await Assert.ThrowsAsync<ScopeViolationException>(() => h.Services.TalkBoardAsync(Harness.Rider(1), 1));
    }
}

public class JoinTests
{
    private static JoinService Make(Harness h, out string dir)
    {
        dir = Path.Combine(Path.GetTempPath(), "hongdal-join-" + Guid.NewGuid().ToString("N"));
        return new JoinService(h.Db, h.Protector, new FixedClock(Harness.Now), h.Services, new UploadStore(dir));
    }

    [Fact]
    public async Task Steps_persist_and_resume_then_manager_accepts()
    {
        using var h = new Harness();
        var j = Make(h, out var dir);
        await Assert.ThrowsAsync<InvalidOperationException>(() => j.Step1Async(null, false, "홍길동", "01012345678"));
        var (app, token) = await j.Step1Async(null, true, "홍길동", "010-1234-5678");
        Assert.NotNull(token);
        Assert.DoesNotContain("홍길동", app.NameProtected);
        var again = await j.FindAsync(token);                                   // 나갔다 다시 와도 이어짐
        Assert.Equal(2, again!.Step);
        Assert.Null(await j.FindAsync("nope"));
        await j.Step2Async(again, 1, null);
        await Assert.ThrowsAsync<InvalidOperationException>(() => j.Step3Async(again, "hong01", false, [], IncomeType.Withholding33, false, null));          // 본인 오토바이
        await Assert.ThrowsAsync<InvalidOperationException>(() => j.Step3Async(again, "hong01", true, [], IncomeType.Withholding33, true, "E-9"));          // 비자
        await j.Step3Async(again, "hong01", true, ["dinner", "night", "x"], IncomeType.Withholding33, false, null);
        Assert.Equal("dinner,night", again.Slots);
        await Assert.ThrowsAsync<InvalidOperationException>(() => j.SubmitAsync(again, true, true));                                                         // 4단계 전
        await Assert.ThrowsAsync<InvalidOperationException>(() => j.Step4Async(again, InsuranceKind.None, null));
        await Assert.ThrowsAsync<InvalidOperationException>(() => j.Step4Async(again, InsuranceKind.OwnPaidTransport, null));
        var png = new byte[] { 1, 2, 3, 4, 5 };
        await Assert.ThrowsAsync<InvalidOperationException>(() => j.AddDocAsync(again, JoinDocKind.Insurance, "text/html", png));
        await j.AddDocAsync(again, JoinDocKind.Insurance, "image/png", png);
        await j.Step4Async(again, InsuranceKind.OwnPaidTransport, new DateOnly(2027, 6, 1));
        var doc = (await j.DocsAsync(again.Id)).Single();
        Assert.NotEqual(png, File.ReadAllBytes(Path.Combine(dir, doc.StoredName)));                                                                          // 디스크엔 암호화
        await j.SubmitAsync(again, true, true);
        await Assert.ThrowsAsync<InvalidOperationException>(() => j.Step2Async(again, 2, null));                                                             // 제출 뒤 못 고침

        await Assert.ThrowsAsync<ScopeViolationException>(() => j.ReadDocAsync(Harness.Manager2, doc.Id));
        await Assert.ThrowsAsync<ScopeViolationException>(() => j.ReadDocAsync(Harness.Rider(1), doc.Id));
        Assert.Equal(png, (await j.ReadDocAsync(Harness.Manager1, doc.Id)).Bytes);
        Assert.Empty(await j.SubmittedAsync(Harness.Manager2));
        await j.ReturnAsync(Harness.Manager1, again.Id, "증권에 유상운송이 안 보여요");
        await j.Step4Async(again, InsuranceKind.BaeminHourly, null);                                                                                         // 고쳐서
        await j.SubmitAsync(again, true, true);                                                                                                              // 다시 보냄
        var (rider, login, code) = await j.AcceptAsync(Harness.Manager1, again.Id);
        Assert.Equal(RiderState.Onboarding, rider.State);
        Assert.Null(await h.Services.CheckLoginAsync(login, code));                                                                                          // 운행 시작 전엔 로그인 안 됨
        Assert.True(await h.Services.HasConsentAsync(rider.Id, ConsentKind.GiftReceive));
        Assert.Equal(1, await j.PurgeDocsAsync(Harness.Manager1, again.Id));
        Assert.Empty(Directory.GetFiles(dir));
        Directory.Delete(dir, true);
    }
}

public class MyProfileTests
{
    [Fact]
    public async Task Rider_edits_profile_and_new_account_waits_for_manager()
    {
        using var h = new Harness();
        var me = Harness.Rider(1);
        await h.Services.UpdateMyProfileAsync(me, "김홍달", "010-2222-3333", PayCycle.Daily);
        var prof = await h.Services.MyProfileAsync(me);
        Assert.Equal(("김홍달", "01022223333", PayCycle.Daily), (prof.Name, prof.Phone, prof.Cycle));
        Assert.Equal("김**(3333)", h.Db.Riders.Single(r => r.Id == 1).DisplayName);
        await Assert.ThrowsAsync<InvalidOperationException>(() => h.Services.UpdateMyProfileAsync(me, "김홍달", "02-123-4567", PayCycle.Weekly));

        var before = h.Db.Riders.Single(r => r.Id == 1).AccountProtected;
        await Assert.ThrowsAsync<InvalidOperationException>(() => h.Services.SubmitMyAccountAsync(me, "없는은행", "123456789012"));
        // 설정 없음(off): 은행 확인 없이 확인 대기로만
        Assert.False(await h.Services.SubmitMyAccountAsync(me, "국민", "1234-5678-9012"));
        var r1 = h.Db.Riders.Single(r => r.Id == 1);
        Assert.Equal(before, r1.AccountProtected);                     // 확인 전엔 이체 계좌 그대로
        Assert.Equal("9012", r1.AccountPendingLast4);
        await Assert.ThrowsAsync<ScopeViolationException>(() => h.Services.ConfirmAccountAsync(me, 1, true));
        await Assert.ThrowsAsync<ScopeViolationException>(() => h.Services.ConfirmAccountAsync(Harness.Manager2, 1, true));
        await h.Services.ConfirmAccountAsync(Harness.Manager1, 1, true);
        prof = await h.Services.MyProfileAsync(me);
        Assert.Equal(("국민", "9012", (string?)null), (prof.Bank, prof.AccountLast4, prof.PendingLast4));
        Assert.Contains(h.Db.AuditLogs, a => a.Action == "rider.account.approve");
    }

    [Fact]
    public async Task Bank_holder_check_blocks_other_names_and_limits_per_day()
    {
        using var h = new Harness();
        var svc = new BranchServices(h.Db, h.Protector, new DryRunGiftSender(), new FixedClock(Harness.Now), new TestAccountChecker());
        var me = Harness.Rider(1);
        var e1 = await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SubmitMyAccountAsync(me, "국민", "12345670000"));   // 없는 계좌
        Assert.Contains("찾지 못했어요", e1.Message);
        var e2 = await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SubmitMyAccountAsync(me, "국민", "99912345678"));   // 다른 사람 계좌
        Assert.Contains("예금주가 내 이름과 달라요", e2.Message);
        Assert.DoesNotContain("김다른", e2.Message);                                                                              // 남의 이름은 안 보여 줌
        Assert.Null(h.Db.Riders.Single(r => r.Id == 1).AccountPendingProtected);
        Assert.True(await svc.SubmitMyAccountAsync(me, "카카오뱅크", "3333-01-2345678"));
        Assert.Equal("test", h.Db.Riders.Single(r => r.Id == 1).AccountPendingCheck);
        Assert.DoesNotContain(h.Db.AuditLogs, a => a.Target.Contains("2345678"));                                                  // 기록에 계좌번호 없음
        await svc.SubmitMyAccountAsync(me, "국민", "1111222233");
        await svc.SubmitMyAccountAsync(me, "국민", "1111222244");
        var e3 = await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SubmitMyAccountAsync(me, "국민", "1111222255"));    // 하루 5번
        Assert.Contains("하루 5번", e3.Message);
    }
}

public class PeakCheerServiceTests
{
    private sealed class FakePoster : IDiscordPoster { public List<string> Sent = []; public Task<bool> PostAsync(string u, string t, CancellationToken ct = default) { Sent.Add(t); return Task.FromResult(true); } }

    [Fact]
    public async Task Sends_once_per_slot_only_for_enabled_branches()
    {
        using var h = new Harness();
        var poster = new FakePoster();
        var admin = new PeakCheerAdmin(h.Db, h.Protector, poster, new FixedClock(Harness.Now));
        await Assert.ThrowsAsync<InvalidOperationException>(() => admin.SetAsync(Harness.Manager1, 1, "https://discord.gg/x", true));
        await Assert.ThrowsAsync<ScopeViolationException>(() => admin.SetAsync(Harness.Manager2, 1, "https://discord.com/api/webhooks/1/a", true));
        await admin.SetAsync(Harness.Manager1, 1, "https://discord.com/api/webhooks/1/a", true);
        Assert.DoesNotContain("webhooks", h.Db.Branches.Single(b => b.Id == 1).PeakWebhookProtected);      // 암호화 저장
        var at = Kst.ToUtc(new DateTime(2026, 12, 4, 10, 56, 0));
        Assert.Equal(1, await PeakCheer.RunOnceAsync(h.Db, h.Protector, poster, at));
        Assert.Equal(0, await PeakCheer.RunOnceAsync(h.Db, h.Protector, poster, at.AddMinutes(1)));        // 같은 슬롯 두 번 안 보냄
        Assert.Equal(0, await PeakCheer.RunOnceAsync(h.Db, h.Protector, poster, at.AddHours(2)));          // 피크 시간 아님
        await admin.SetAsync(Harness.Manager1, 1, null, false);
        Assert.Equal(0, await PeakCheer.RunOnceAsync(h.Db, h.Protector, poster, Kst.ToUtc(new DateTime(2026, 12, 4, 16, 56, 0))));
        Assert.Single(poster.Sent);
    }
}

public class CalendarTests
{
    [Fact]
    public void Date_rules_follow_baemin_week_and_tax_days()
    {
        var wed = ManagerCalendar.Rules(new DateOnly(2026, 12, 2)).Select(r => r.Key).ToList();     // 수요일
        Assert.Contains("week", wed); Assert.Contains("open", wed);
        Assert.Contains("stmt", ManagerCalendar.Rules(new DateOnly(2026, 12, 3)).Select(r => r.Key));   // 목 정산서
        Assert.Contains("set", ManagerCalendar.Rules(new DateOnly(2026, 12, 7)).Select(r => r.Key));    // 월 세트 변경 마감
        Assert.Contains("wht", ManagerCalendar.Rules(new DateOnly(2026, 12, 10)).Select(r => r.Key));   // 10일 원천세
        Assert.Contains("invoice", ManagerCalendar.Rules(new DateOnly(2027, 6, 1)).Select(r => r.Key));        // 배민 세금계산서 승인
        Assert.Contains("invoice-check", ManagerCalendar.Rules(new DateOnly(2027, 6, 8)).Select(r => r.Key));
        Assert.Contains("vat2", ManagerCalendar.Rules(new DateOnly(2027, 1, 25)).Select(r => r.Key));
        Assert.True(ManagerCalendar.Rules(new DateOnly(2026, 12, 4)).Single(r => r.Key == "pay").Check);   // 지급일은 확인 필요
        Assert.Contains("vatgiveup-plan", ManagerCalendar.Rules(new DateOnly(2027, 4, 1)).Select(r => r.Key));   // 일반과세 전환 준비
        Assert.Contains("vatgiveup-last", ManagerCalendar.Rules(new DateOnly(2027, 5, 31)).Select(r => r.Key));
    }

    [Fact]
    public async Task Range_has_compliance_due_and_mine_and_done()
    {
        using var h = new Harness();
        var join = new JoinService(h.Db, h.Protector, new FixedClock(Harness.Now), h.Services, new UploadStore(Path.Combine(Path.GetTempPath(), "hd-cal-" + Guid.NewGuid())));
        var cal = new ManagerCalendar(h.Db, h.Services, join, new FixedClock(Harness.Now));
        var from = new DateOnly(2026, 11, 29); var to = new DateOnly(2027, 3, 31);
        var map = await cal.RangeAsync(Harness.Manager1, 1, from, to);
        Assert.Contains(map.SelectMany(kv => kv.Value), i => i.Key.StartsWith("due:") && i.Title.Contains("면허 효력"));    // 분기 확인 기한
        await Assert.ThrowsAsync<ScopeViolationException>(() => cal.RangeAsync(Harness.Manager2, 1, from, to));
        await Assert.ThrowsAsync<ScopeViolationException>(() => cal.RangeAsync(Harness.Rider(1), 1, from, to));
        var day = new DateOnly(2026, 12, 10);
        await cal.AddAsync(Harness.Manager1, 1, day, "지급보증보험 갱신");
        await cal.ToggleAsync(Harness.Manager1, 1, day, "wht");
        map = await cal.RangeAsync(Harness.Manager1, 1, day, day);
        Assert.True(map[day].Single(i => i.Key == "wht").Done);
        var mine = map[day].Single(i => i.Kind == CalKind.Mine);
        Assert.False(mine.Done);
        await cal.ToggleAsync(Harness.Manager1, 1, day, mine.Key);
        Assert.True((await cal.RangeAsync(Harness.Manager1, 1, day, day))[day].Single(i => i.Kind == CalKind.Mine).Done);
        await Assert.ThrowsAsync<ScopeViolationException>(() => cal.DeleteAsync(Harness.Manager2, 1, mine.TaskId!.Value));
        await cal.DeleteAsync(Harness.Manager1, 1, mine.TaskId!.Value);
        Assert.DoesNotContain((await cal.RangeAsync(Harness.Manager1, 1, day, day))[day], i => i.Kind == CalKind.Mine);
    }
}

public class NicknameTests
{
    [Fact]
    public async Task Nickname_rules_and_manager_card()
    {
        using var h = new Harness();
        Assert.NotNull(BranchServices.NicknameProblem("a"));
        Assert.NotNull(BranchServices.NicknameProblem("면목01012345678"));      // 전화번호 막기
        Assert.NotNull(BranchServices.NicknameProblem("홍달짱"));
        Assert.Null(BranchServices.NicknameProblem("면목동 번개"));
        await h.Services.SetMyNicknameAsync(Harness.Rider(1), "면목동 번개");
        await Assert.ThrowsAsync<InvalidOperationException>(() => h.Services.SetMyNicknameAsync(Harness.Rider(2), "면목동번개"));   // 겹침(띄어쓰기 무시)
        Assert.Equal("면목동 번개", (await h.Services.MyProfileAsync(Harness.Rider(1))).Nickname);

        await Assert.ThrowsAsync<ScopeViolationException>(() => h.Services.RiderCardAsync(Harness.Rider(2), 1));
        await Assert.ThrowsAsync<ScopeViolationException>(() => h.Services.RiderCardAsync(Harness.Manager2, 1));
        var card = await h.Services.RiderCardAsync(Harness.Manager1, 1);
        Assert.Equal("면목동 번개", card.Rider.Nickname);
        Assert.False(string.IsNullOrEmpty(card.Name));
        Assert.Contains(h.Db.AuditLogs, a => a.Action == "rider.card.view" && a.Target == "rider:1");
        await Assert.ThrowsAsync<ScopeViolationException>(() => h.Services.RevealAccountAsync(Harness.Manager2, 1));
    }
}

public class NicknameCheckTests
{
    [Fact]
    public async Task Daily_check_reminds_without_piling_up()
    {
        using var h = new Harness();
        var morning = new DateTime(2026, 12, 2, 0, 30, 0, DateTimeKind.Utc);   // KST 09:30 — 아직
        Assert.Equal(0, await NicknameCheck.RunOnceAsync(h.Db, morning));
        var ten = morning.AddHours(1);                                         // KST 10:30
        var first = await NicknameCheck.RunOnceAsync(h.Db, ten);
        Assert.True(first > 0);
        Assert.Equal(0, await NicknameCheck.RunOnceAsync(h.Db, ten.AddMinutes(10)));   // 같은 날 또 안 띄움
        Assert.Contains(await h.Services.MyNoticesAsync(Harness.Rider(1)), n => n.Key == "nick:none");

        await h.Services.SetMyNicknameAsync(Harness.Rider(1), "면목번개");
        var mine = await h.Services.MyNoticesAsync(Harness.Rider(1));
        Assert.DoesNotContain(mine, n => n.Key == "nick:none");
        Assert.Contains(mine, n => n.Key == "nick:changed");

        // 지사장 권고 → 날마다 다시 뜸 → 「맞췄어요」로 끝
        await Assert.ThrowsAsync<ScopeViolationException>(() => h.Services.FlagNickMismatchAsync(Harness.Manager2, 1, "단톡", true));
        await h.Services.FlagNickMismatchAsync(Harness.Manager1, 1, "단톡", true);
        var mm = (await h.Services.MyNoticesAsync(Harness.Rider(1))).Single(n => n.Key == "nick:mismatch");
        await h.Services.ReadNoticeAsync(Harness.Rider(1), mm.Id, fixedIt: false);
        await NicknameCheck.RunOnceAsync(h.Db, ten.AddDays(1));
        mm = (await h.Services.MyNoticesAsync(Harness.Rider(1))).Single(n => n.Key == "nick:mismatch");
        Assert.Equal(1, h.Db.RiderNotices.Count(n => n.RiderId == 1 && n.Key == "nick:mismatch"));   // 쌓이지 않음
        await h.Services.ReadNoticeAsync(Harness.Rider(1), mm.Id, fixedIt: true);
        Assert.Null(h.Db.Riders.Single(r => r.Id == 1).NickMismatchAtUtc);
        await NicknameCheck.RunOnceAsync(h.Db, ten.AddDays(2));
        Assert.DoesNotContain(await h.Services.MyNoticesAsync(Harness.Rider(1)), n => n.Key == "nick:mismatch");
    }
}


public class ThemeTests
{
    [Fact]
    public async Task Theme_is_saved_per_account_and_checked()
    {
        using var h = new Harness();
        var r = Harness.Rider(1);
        Assert.Equal("t-basic top-navy", (await h.Services.ThemeOfAsync(r.UserId)).Css);
        await h.Services.SetMyThemeAsync(r, "night", true, "green");
        Assert.Equal("t-night top-green f-big", (await h.Services.ThemeOfAsync(r.UserId)).Css);
        await Assert.ThrowsAsync<InvalidOperationException>(() => h.Services.SetMyThemeAsync(r, "x\" onload", false, "navy"));
    }
}

public class BackupTests
{
    [Fact]
    public async Task Daily_backup_once_after_4am_and_keeps_14()
    {
        using var h = new Harness();
        var dir = Path.Combine(Path.GetTempPath(), "hongdal-bk-" + Guid.NewGuid().ToString("N"));
        var bk = new DbBackup(dir);
        var night = new DateTime(2026, 12, 1, 18, 30, 0, DateTimeKind.Utc);    // KST 03:30
        Assert.Null(await bk.RunOnceAsync(h.Db, night));
        var file = await bk.RunOnceAsync(h.Db, night.AddHours(1));            // KST 04:30
        Assert.NotNull(file); Assert.True(new FileInfo(file!).Length > 0);
        Assert.Null(await bk.RunOnceAsync(h.Db, night.AddHours(2)));           // 같은 날 또 안 뜸
        for (var d = 1; d <= 16; d++) await bk.RunOnceAsync(h.Db, night.AddHours(1).AddDays(d));
        var st = bk.Read();
        Assert.Equal(DbBackup.Keep, st.Count);
        Assert.Equal(new DateOnly(2026, 12, 18), st.LastDay);
        Directory.Delete(dir, true);
    }
}

public class DeliveryImportTests
{
    private static (DeliveryImporter imp, string dir) Make(Harness h)
    {
        var dir = Path.Combine(Path.GetTempPath(), "hd-imp-" + Guid.NewGuid().ToString("N"));
        return (new DeliveryImporter(h.Db, h.Protector, new UploadStore(dir), new FixedClock(Harness.Now)), dir);
    }

    [Fact]
    public void Reader_guesses_columns_and_parses_korean_csv()
    {
        var csv = "배민 협력사 배달 내역\n주문번호,라이더ID,라이더명,배달완료일시,가게명,배달료,상태,고객주소\nA1,hong01,시험기사1,2026.12.01 13:05,면목 분식,\"3,500원\",완료,비밀\n";
        System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
        var bytes = System.Text.Encoding.GetEncoding(949).GetBytes(csv);   // 한국 엑셀 CSV(CP949)
        var (header, rows) = TableReader.Read(bytes, "x.csv");
        Assert.Equal("라이더ID", header[1]);
        Assert.Single(rows);
        var m = TableReader.Guess(header);
        Assert.Equal((1, RiderKey.BaeminId, 3, 5, 4, 6, 0), (m.RiderCol, m.Key, m.TimeCol, m.FeeCol, m.StoreCol, m.StatusCol, m.ExternalCol));
        Assert.Equal(new DateTime(2026, 12, 1, 13, 5, 0), TableReader.ParseKst(rows[0][3]));
        Assert.Equal(3500, TableReader.ParseWon(rows[0][5]));
    }


    [Fact]
    public async Task Import_matches_riders_skips_duplicates_and_undo()
    {
        using var h = new Harness();
        h.Db.Riders.Single(r => r.Id == 1).BaeminConnectId = "hong01";
        h.Db.Riders.Single(r => r.Id == 2).BaeminConnectId = "hong02";
        await h.Db.SaveChangesAsync();
        var (imp, dir) = Make(h);
        var m1 = Harness.Manager1;
        var csv = "주문번호,라이더ID,배달완료일시,배달료,상태\n" +
                  "Z1,hong01,2026-11-20 12:00,4000,배달 완료\n" +
                  "Z2,hong01,2026-11-20 12:30,3500,배달취소\n" +
                  "Z3,hong02,2026-11-20 13:00,5000,Delivered\n" +
                  "Z4,nobody,2026-11-20 13:10,3000,완료\n" +
                  "Z5,hong02,모름,3000,완료\n" +
                  "Z6,hong01,2026-11-20 13:10,6000,배달 중\n" +
                  "Z7,hong01,2026-11-20 13:20,6000,픽업완료\n" +
                  "Z8,hong01,2026-11-20 13:30,6000,\n" +
                  "Z9,hong01,2026-11-20 13:40,6000,미확인\n";
        var bytes = System.Text.Encoding.UTF8.GetBytes(csv);
        await Assert.ThrowsAsync<ScopeViolationException>(() => imp.StageAsync(Harness.Manager2, 1, "a.csv", bytes));
        var st = await imp.StageAsync(m1, 1, "a.csv", bytes);
        var plan = await imp.PreviewAsync(m1, 1, st.Token, st.Mapping);
        Assert.Equal(3, plan.Ready);                         // Z1 · Z2(취소로) · Z3
        Assert.Equal(9000, plan.FeeKrw);                     // 완료만
        Assert.Single(plan.Unmatched);                       // nobody
        Assert.Equal(new[] { 6, 7, 8, 9, 10 }, plan.Bad.Select(row => row.Line));
        var done = await imp.CommitAsync(m1, 1, st.Token, st.Mapping);
        Assert.Equal(3, done.Added);
        Assert.Equal(2, h.Db.Deliveries.Count(d => d.ImportId == done.Id && d.Status == DeliveryStatus.Completed));
        Assert.Equal(3_500, h.Db.Deliveries.Single(d => d.ImportId == done.Id && d.Status == DeliveryStatus.Canceled).FeeKrw);

        // 같은 파일 다시 → 겹침으로 0건, 지난 열 맞춤 기억
        var again = await imp.StageAsync(m1, 1, "a.csv", bytes);
        Assert.NotNull(again.AlreadyAtUtc);
        Assert.Equal(0, (await imp.PreviewAsync(m1, 1, again.Token, again.Mapping)).Ready);
        imp.Discard(again.Token);

        Assert.Equal(3, await imp.UndoAsync(m1, done.Id));
        Assert.Equal(0, h.Db.Deliveries.Count(d => d.ImportId == done.Id));
        Directory.Delete(dir, true);
    }

    [Fact]
    public async Task Summary_rows_split_into_deliveries()
    {
        using var h = new Harness();
        h.Db.Riders.Single(r => r.Id == 1).BaeminConnectId = "hong01";
        await h.Db.SaveChangesAsync();
        var (imp, dir) = Make(h);
        var bytes = System.Text.Encoding.UTF8.GetBytes("라이더ID,일자,건수,배달료 합계\nhong01,2026-11-19,3,10001\n");
        var st = await imp.StageAsync(Harness.Manager1, 1, "sum.csv", bytes);
        Assert.Equal(2, st.Mapping.CountCol);
        var done = await imp.CommitAsync(Harness.Manager1, 1, st.Token, st.Mapping);
        var fees = h.Db.Deliveries.Where(d => d.ImportId == done.Id).Select(d => d.FeeKrw).ToList();
        Assert.Equal(3, fees.Count); Assert.Equal(10001, fees.Sum());
        Directory.Delete(dir, true);
    }
}

public class ImportPrivacyTests
{
    [Fact]
    public void Customer_columns_are_masked()
    {
        string[] header = ["라이더ID", "고객 주소", "고객전화", "배달료"];
        var masked = TableReader.MaskSample(header, [["hong01", "면목동 1-2", "010-1111-2222", "3000"]]);
        Assert.Equal(["hong01", "(가림)", "(가림)", "3000"], masked[0]);
    }
}

public class StickerTests
{
    [Fact]
    public async Task Sticker_photo_review_then_monthly_coffee_rule()
    {
        using var h = new Harness();
        var dir = Path.Combine(Path.GetTempPath(), "hd-stk-" + Guid.NewGuid().ToString("N"));
        var st = new StickerService(h.Db, h.Protector, new UploadStore(dir), new FixedClock(Harness.Now));
        var photo = new byte[] { 1, 2, 3, 4 };
        await Assert.ThrowsAsync<InvalidOperationException>(() => st.SubmitAsync(Harness.Rider(1), "application/pdf", photo));
        await st.SubmitAsync(Harness.Rider(1), "image/png", photo);
        var pending = await st.PendingAsync(Harness.Manager1, 1);
        var id = Assert.Single(pending).Check.Id;
        await Assert.ThrowsAsync<ScopeViolationException>(() => st.ReviewAsync(Harness.Manager2, id, true, null));
        await Assert.ThrowsAsync<ScopeViolationException>(() => st.ReadPhotoAsync(Harness.Manager2, id));
        Assert.Equal(photo, (await st.ReadPhotoAsync(Harness.Manager1, id)).Bytes);
        Assert.Single(Directory.GetFiles(dir));

        await st.ReviewAsync(Harness.Manager1, id, true, null);
        Assert.Empty(Directory.GetFiles(dir));                                         // 확인하면 사진 지움
        var state = await st.StateOfAsync(1);
        Assert.True(state.Valid);
        Assert.Equal(Harness.Now.AddDays(StickerService.ValidDays), state.ValidUntilUtc);
        Assert.Contains(h.Db.RiderNotices, n => n.RiderId == 1 && n.Key == "sticker:ok");

        // 응원 선물 규칙 3: 스티커 없는 기사님은 「스티커 확인 없음」
        var (plan, _, _) = await h.Services.PlanAsync(Harness.Manager1, new BranchServices.GiftDraft(1, GiftRuleKind.StickerMonthly, new DateOnly(2026, 12, 4), 1, ""));
        Assert.NotEqual("스티커 확인 없음", plan.Candidates.Single(c => c.RiderId == 1).ExcludedBecause);
        Assert.All(plan.Candidates.Where(c => c.RiderId != 1), c => Assert.Equal("스티커 확인 없음", c.ExcludedBecause));

        // 등급은 대표만 · 마스터면 매주 한 번(같은 주에 또 보내면 「이미 보냄」)
        await Assert.ThrowsAsync<ScopeViolationException>(() => h.Services.SetGradeAsync(Harness.Manager1, 1, BranchGrade.Master));
        await h.Services.SetGradeAsync(Harness.Owner, 1, BranchGrade.Master);
        await h.Services.SetBudgetAsync(Harness.Owner, 1, Kst.MonthOf(Harness.Now), 100_000);
        if (!h.Db.Consents.Any(c => c.RiderId == 1 && c.Kind == ConsentKind.GiftReceive && c.WithdrawnAtUtc == null))
        { h.Db.Consents.Add(new RiderConsent { RiderId = 1, Kind = ConsentKind.GiftReceive, Version = "t", AgreedAtUtc = Harness.Now.AddDays(-1) }); await h.Db.SaveChangesAsync(); }
        var weekly = new BranchServices.GiftDraft(1, GiftRuleKind.StickerMonthly, new DateOnly(2026, 12, 4), 1, "");
        var (wplan, _, _) = await h.Services.PlanAsync(Harness.Manager1, weekly);
        Assert.True(wplan.Candidates.Single(c => c.RiderId == 1).Included, wplan.Candidates.Single(c => c.RiderId == 1).ExcludedBecause);
        {
            await h.Services.ApproveAsync(Harness.Manager1, weekly, "");
            Assert.Equal("이미 보냄", (await h.Services.PlanAsync(Harness.Manager1, weekly with { Date = new DateOnly(2026, 12, 3) })).Plan.Candidates.Single(c => c.RiderId == 1).ExcludedBecause);
        }

        // 끝나기 5일 안 → 아침 10시 뒤 「다시 한 장」 알림 하루 한 번
        var late = Kst.ToUtc(Kst.ToKst(Harness.Now).Date.AddDays(27).AddHours(10.5));
        Assert.Equal(1, await StickerService.RunOnceAsync(h.Db, late));
        Assert.Equal(0, await StickerService.RunOnceAsync(h.Db, late.AddMinutes(10)));
        Directory.Delete(dir, true);
    }
}

public class MonthMoneyServiceTests
{
    [Fact]
    public async Task Owner_sees_months_and_manages_fixed_costs_managers_cannot()
    {
        using var h = new Harness();
        var months = await h.Services.MonthsAsync(Harness.Owner, 3);
        Assert.Equal(3, months.Count);
        var now = months.Last();
        Assert.True(now.InProgress);
        Assert.True(now.FixedKrw > 0);                         // 시험 자료: 서버 · 도메인 · 폰
        var before = now.FixedKrw;
        await h.Services.AddFixedCostAsync(Harness.Owner, "스티커 제작", 60_000, CostCycle.Once, now.Month);
        Assert.Equal(before + 60_000, (await h.Services.MonthsAsync(Harness.Owner, 1)).Last().FixedKrw);
        var id = (await h.Services.FixedCostsAsync(Harness.Owner)).Single(c => c.Name == "스티커 제작").Id;
        await h.Services.EndFixedCostAsync(Harness.Owner, id);
        Assert.Equal(now.Month, (await h.Services.FixedCostsAsync(Harness.Owner)).Single(c => c.Id == id).EndMonth);
        await h.Services.SetInsurancePercentAsync(Harness.Owner, 0.8m);
        Assert.Equal(0.8m, (await h.Services.MonthsAsync(Harness.Owner, 1)).Last().InsurancePercent);
        await Assert.ThrowsAsync<ScopeViolationException>(() => h.Services.MonthsAsync(Harness.Manager1));
        await Assert.ThrowsAsync<ScopeViolationException>(() => h.Services.AddFixedCostAsync(Harness.Manager1, "x", 1, CostCycle.Monthly, now.Month));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => h.Services.SetInsurancePercentAsync(Harness.Owner, 11));
    }
}

// 12-05 지역 고르기: 지역 · 주 건수 구간만 받고, 같은 브라우저의 같은 지역은 한 번만 센다. 대표만 집계를 본다.
public class RegionMapTests
{
    private static (BranchDbContext, Microsoft.Data.Sqlite.SqliteConnection) Db()
    {
        var conn = new Microsoft.Data.Sqlite.SqliteConnection("DataSource=:memory:"); conn.Open();
        var db = new BranchDbContext(new DbContextOptionsBuilder<BranchDbContext>().UseSqlite(conn).Options);
        db.Database.EnsureCreated(); RegionMap.EnsureTable(db);
        db.Branches.Add(new BranchOffice { Id = 1, BusinessId = 1, Number = 1, Name = "중랑", Districts = "중랑구", Status = BranchStatus.Open });
        db.SaveChanges();
        return (db, conn);
    }

    [Fact]
    public async Task Wish_is_validated_and_counted_once_per_place()
    {
        var (db, conn) = Db(); using var _c = conn; using var _d = db;
        var map = new RegionMap(db, TimeProvider.System);
        Assert.Null(await map.AddAsync("k1", "11", "중랑구", "100~200건", ["저녁", "아무거나"], "배민커넥트"));
        Assert.Null(await map.AddAsync("k1", "11", "중랑구", "200건 넘게", ["주말"], "배민커넥트"));   // 같은 곳 → 바꿈
        Assert.NotNull(await map.AddAsync("k1", "31", "중랑구", "100~200건", [], "배민커넥트"));     // 경기에 서울 구 → 안 됨
        Assert.NotNull(await map.AddAsync("k1", "99", null, "100~200건", [], "배민커넥트"));
        Assert.NotNull(await map.AddAsync("k1", "11", null, "300건", [], "배민커넥트"));
        var mine = await map.MineAsync("k1");
        Assert.Single(mine);
        Assert.Equal("200건 넘게", mine[0].WeeklyBand);
        Assert.Equal("주말", mine[0].Times);

        var owner = await map.OwnerAsync(new Actor(1, Role.Owner, null, null, "대표"));
        Assert.Equal(1, owner.Total);
        Assert.Equal(1, owner.Branches.Single().Wishes);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => map.OwnerAsync(new Actor(2, Role.Manager, 1, null, "지사장")));
    }

    [Fact]
    public async Task Ensure_table_adds_to_existing_db_and_limits_per_browser()
    {
        var (db, conn) = Db(); using var _c = conn; using var _d = db;
        db.Database.ExecuteSqlRaw("DROP TABLE region_wish");
        RegionMap.EnsureTable(db); RegionMap.EnsureTable(db);   // 두 번 불러도 괜찮음
        var map = new RegionMap(db, TimeProvider.System);
        var gus = RegionMap.SeoulDistricts.Take(RegionMap.MaxPerClient + 1).ToList();
        for (var i = 0; i < RegionMap.MaxPerClient; i++) Assert.Null(await map.AddAsync("k", "11", gus[i], "100건 아래", [], "처음 해 봐요"));
        Assert.NotNull(await map.AddAsync("k", "11", gus[^1], "100건 아래", [], "처음 해 봐요"));
        var first = (await map.MineAsync("k"))[0];
        await map.RemoveAsync("other", first.Id);                // 남의 것은 못 지움
        Assert.Equal(RegionMap.MaxPerClient, (await map.MineAsync("k")).Count);
        await map.RemoveAsync("k", first.Id);
        Assert.Equal(RegionMap.MaxPerClient - 1, (await map.MineAsync("k")).Count);
    }
}

// 12-05 지사장 신청: 주소까지 암호화해 받고, 같은 브라우저는 고칠 수 있고, 대표만 보고 보낸다.
public class BossServiceTests
{
    [Fact]
    public async Task Apply_encrypts_and_owner_ships_kit()
    {
        using var conn = new SqliteConnection("DataSource=:memory:"); conn.Open();
        using var db = new BranchDbContext(new DbContextOptionsBuilder<BranchDbContext>().UseSqlite(conn).Options);
        db.Database.EnsureCreated(); SchemaAdd.EnsureNewTables(db);
        var p = new FieldProtector(RandomNumberGenerator.GetBytes(32));
        var b = new BossService(db, p, TimeProvider.System);
        var f = new BossForm("홍길동", "010-1234-5678", "11", "중랑구", "100~200건", "배민커넥트로 타요", null, null, null, null, "02000", "서울 중랑구 어딘가로 1", "101호", true);
        Assert.NotNull(await b.SubmitAsync("k", f with { Privacy = false }));
        Assert.NotNull(await b.SubmitAsync("k", f with { Zip = "12" }));
        Assert.Null(await b.SubmitAsync("k", f));
        Assert.Null(await b.SubmitAsync("k", f with { District = "광진구" }));            // 새 신청이면 고치기
        var row = db.BossApplications.Single();
        Assert.Equal("광진구", row.District);
        Assert.DoesNotContain("홍길동", row.NameProtected); Assert.DoesNotContain("어딘가로", row.AddressProtected);
        Assert.Equal("5678", row.PhoneLast4);

        var owner = new Actor(1, Role.Owner, null, null, "대표");
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => b.ListAsync(new Actor(2, Role.Manager, 1, null, "지사장")));
        var list = await b.ListAsync(owner);
        Assert.Equal("홍길동", list.Single().Name); Assert.Equal("홍길동", list.Single().Recipient); Assert.Contains("101호", list.Single().Address);
        await b.SetStatusAsync(owner, row.Id, BossStatus.Approved, "좋아요");
        Assert.NotNull(await b.SubmitAsync("k", f));                                      // 상담 시작 뒤에는 못 고침
        await b.CreateFromApplicationAsync(owner, row.Id, "명함 200 · 기사님 카드 200");
        var sup = (await b.SuppliesAsync(owner)).Single();
        Assert.Contains("어딘가로", sup.Address); Assert.Equal("010-1234-5678", sup.Phone);
        await b.ShipAsync(owner, sup.Id, "1234");
        Assert.Equal(SupplyStatus.Shipped, (await b.SuppliesAsync(owner)).Single().Status);

        var mgr = new Actor(3, Role.Manager, 1, null, "지사장");
        Assert.Null(await b.RequestAsync(mgr, "명함 200", "김지사", "010-2222-3333", "02000", "서울 어딘가 2", null));
        Assert.Single(await b.SuppliesAsync(mgr));                                        // 지사장은 자기 부탁만
        Assert.Equal("김지사", (await b.LastAddressAsync(mgr))!.Value.Recipient);
        Assert.Equal(2, (await b.SuppliesAsync(owner)).Count);
    }
}

public class CheckSubmissionTests
{
    [Fact]
    public async Task Rider_uploads_manager_taps_and_record_appears_at_once()
    {
        using var h = new Harness();
        var dir = Path.Combine(Path.GetTempPath(), "hd-chk-" + Guid.NewGuid().ToString("N"));
        var cs = new CheckService(h.Db, h.Protector, new UploadStore(dir), new FixedClock(Harness.Now));
        var file = new byte[] { 9, 8, 7 };
        // 기사 06은 면허 확인 기한이 지난 시험 자료
        Assert.Equal(EligibilityLevel.Blocked, (await h.Services.RiderStatusesAsync(Harness.Manager1, 1)).Single(r => r.Rider.Id == 6).Overall);
        await Assert.ThrowsAsync<InvalidOperationException>(() => cs.SubmitAsync(Harness.Rider(6), ComplianceKind.CriminalRecord, "image/png", file, null, null));   // 범죄경력은 기사님이 올리지 않음
        await Assert.ThrowsAsync<InvalidOperationException>(() => cs.SubmitAsync(Harness.Rider(6), ComplianceKind.LicenseValidity, "text/html", file, null, null));
        await cs.SubmitAsync(Harness.Rider(6), ComplianceKind.LicenseValidity, "image/png", file, null, null);
        await cs.SubmitAsync(Harness.Rider(6), ComplianceKind.LicenseValidity, "image/png", file, null, null);                                                    // 다시 올리면 바뀜
        var id = Assert.Single(await cs.PendingAsync(Harness.Manager1, 1)).Check.Id;
        Assert.Single(Directory.GetFiles(dir));
        await Assert.ThrowsAsync<ScopeViolationException>(() => cs.PendingAsync(Harness.Manager2, 1));
        await Assert.ThrowsAsync<ScopeViolationException>(() => cs.ReadAsync(Harness.Manager2, id));
        await Assert.ThrowsAsync<ScopeViolationException>(() => cs.ReviewAsync(Harness.Rider(6), id, CheckService.Verdict.Ok, null));
        Assert.Equal(file, (await cs.ReadAsync(Harness.Manager1, id)).Bytes);

        await cs.ReviewAsync(Harness.Manager1, id, CheckService.Verdict.Ok, null);
        Assert.Empty(Directory.GetFiles(dir));                                                                                                                          // 누르는 순간 파일 지움
        Assert.Equal(EligibilityLevel.Ok, (await h.Services.RiderStatusesAsync(Harness.Manager1, 1)).Single(r => r.Rider.Id == 6).Overall);                             // 바로 「확인 끝」
        Assert.Contains(h.Db.RiderNotices, n => n.RiderId == 6 && n.Key == "check:2");
        Assert.Empty(await cs.PendingAsync(Harness.Manager1, 1));

        // 다시 올려 달라 → 기록 없음 · 문제 있음 → 배달 중지
        await cs.SubmitAsync(Harness.Rider(1), ComplianceKind.PaidTransportInsurance, "application/pdf", file, new DateOnly(2027, 6, 1), "개인 유상운송보험");
        var id2 = Assert.Single(await cs.PendingAsync(Harness.Manager1, 1)).Check.Id;
        var before = h.Db.Compliance.Count();
        await cs.ReviewAsync(Harness.Manager1, id2, CheckService.Verdict.Redo, "유상운송이 안 보여요");
        Assert.Equal(before, h.Db.Compliance.Count());
        Assert.Equal(CheckSubmitStatus.Returned, (await cs.MyLatestAsync(Harness.Rider(1)))[ComplianceKind.PaidTransportInsurance].Status);
        await cs.SubmitAsync(Harness.Rider(1), ComplianceKind.PaidTransportInsurance, "application/pdf", file, new DateOnly(2027, 6, 1), null);
        var id3 = Assert.Single(await cs.PendingAsync(Harness.Manager1, 1)).Check.Id;
        await cs.ReviewAsync(Harness.Manager1, id3, CheckService.Verdict.Bad, null);
        Assert.Equal(EligibilityLevel.Blocked, (await h.Services.RiderStatusesAsync(Harness.Manager1, 1)).Single(r => r.Rider.Id == 1).Overall);
        Assert.Empty(Directory.GetFiles(dir));
    }

    [Fact]
    public async Task Accept_with_checks_records_all_three_and_deletes_files_so_rider_can_start()
    {
        using var h = new Harness();
        var dir = Path.Combine(Path.GetTempPath(), "hd-joinchk-" + Guid.NewGuid().ToString("N"));
        var j = new JoinService(h.Db, h.Protector, new FixedClock(Harness.Now), h.Services, new UploadStore(dir));
        var (app, _) = await j.Step1Async(null, true, "김철수", "010-2222-3333");
        await j.Step2Async(app, 1, null);
        await j.Step3Async(app, null, true, ["dinner"], IncomeType.Withholding33, false, null);
        var png = new byte[] { 1, 2, 3 };
        await Assert.ThrowsAsync<InvalidOperationException>(() => j.AddDocAsync(app, JoinDocKind.CriminalRecord, "image/png", png));                  // 동의 먼저
        await j.AddDocAsync(app, JoinDocKind.CriminalRecord, "image/png", png, criminalConsent: true);
        await j.AddDocAsync(app, JoinDocKind.License, "image/png", png);
        await j.AddDocAsync(app, JoinDocKind.Insurance, "image/png", png);
        await j.Step4Async(app, InsuranceKind.OwnPaidTransport, new DateOnly(2027, 3, 1));
        await j.SubmitAsync(app, true, false);
        Assert.Equal(3, Directory.GetFiles(dir).Length);

        // 두 가지만 표시하고 받음 → 그 둘은 기록 + 파일 지움, 하나는 남음 → 운행 시작 못 함
        var (rider, _, _) = await j.AcceptAsync(Harness.Manager1, app.Id, [ComplianceKind.CriminalRecord, ComplianceKind.LicenseValidity]);
        Assert.Single(Directory.GetFiles(dir));
        Assert.Contains(await h.Services.RiderStatusesAsync(Harness.Manager1, 1), r => r.Rider.Id == rider.Id && r.Overall == EligibilityLevel.Blocked);   // 등록 중 기사님도 기사 확인에 보임
        await Assert.ThrowsAsync<InvalidOperationException>(() => h.Services.ActivateAsync(Harness.Manager1, rider.Id));
        var me = await h.Services.MyInfoAsync(new Actor(99, Role.Rider, null, 1, "기사 01"));
        Assert.DoesNotContain(me.Checks, i => i.Kind == ComplianceKind.CriminalRecord);                                                              // 기사님 화면엔 범죄경력 없음
        await Assert.ThrowsAsync<ScopeViolationException>(() => j.ConfirmKeptAsync(Harness.Manager2, app.Id));
        Assert.Equal(1, await j.ConfirmKeptAsync(Harness.Manager1, app.Id));
        Assert.Empty(Directory.GetFiles(dir));
        Assert.Equal(new DateOnly(2027, 3, 1), h.Db.Compliance.Single(c => c.RiderId == rider.Id && c.Kind == ComplianceKind.PaidTransportInsurance).ValidUntil);
        await h.Services.ActivateAsync(Harness.Manager1, rider.Id);                                                                                    // 세 가지 끝 → 운행 시작
        Assert.DoesNotContain(h.Db.Compliance.Where(c => c.RiderId == rider.Id), c => c.Note != null && c.Note.Contains("김철수"));
    }
}
