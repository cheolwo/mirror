using Hongdal.Branch.Infrastructure;
using Hongdal.Branch.Domain;

namespace Hongdal.Branch.Tests;

public class MissionWeekTests
{
    private static DateTime K(int y, int m, int d, int h, int min = 0) => Kst.ToUtc(new DateTime(y, m, d, h, min, 0));

    [Fact] // 2026-12-02는 수요일
    public void Wednesday_six_am_starts_a_new_week()
    {
        Assert.Equal(K(2026, 12, 2, 6), MissionWeek.StartUtc(K(2026, 12, 2, 6)));
        Assert.Equal(K(2026, 12, 2, 6), MissionWeek.StartUtc(K(2026, 12, 8, 23, 59)));   // 화요일 밤
    }

    [Fact]
    public void Wednesday_before_six_belongs_to_last_week()
    {
        Assert.Equal(K(2026, 11, 25, 6), MissionWeek.StartUtc(K(2026, 12, 2, 5, 59)));
        Assert.Equal(K(2026, 11, 25, 6), MissionWeek.StartUtc(K(2026, 12, 2, 0, 30)));
    }

    [Fact]
    public void Label_shows_wednesday_to_tuesday()
    {
        Assert.Equal("12.02(수) ~ 12.08(화)", MissionWeek.Label(K(2026, 12, 5, 12)));
    }

    [Theory]
    [InlineData(99, 0, 0)]
    [InlineData(100, 0, 0)]
    [InlineData(101, 1, 1_000)]
    [InlineData(274, 174, 174_000)]
    public void Bonus_counts_only_over_one_hundred(int completed, int over, int bonus)
    {
        Assert.Equal((over, bonus), MissionWeek.Bonus(completed, new MissionRule()));
    }

    [Fact] // 화요일이 지나기 전 신청 → 수요일 06:00, 지난 뒤 → 그다음 주 수요일 06:00
    public void Transfer_takes_effect_on_wednesday_six()
    {
        Assert.Equal(K(2026, 12, 2, 6), MissionWeek.TransferEffectiveUtc(K(2026, 12, 1, 23, 59)));
        Assert.Equal(K(2026, 12, 2, 6), MissionWeek.TransferEffectiveUtc(K(2026, 11, 30, 9)));
        Assert.Equal(K(2026, 12, 9, 6), MissionWeek.TransferEffectiveUtc(K(2026, 12, 2, 0, 1)));
    }
}

public class GiftPlannerTests
{
    [Fact]
    public void Excludes_without_consent_without_delivery_and_already_sent()
    {
        var plan = GiftPlanner.Plan([
            new(1, "기사 01", 5, true, true, false),
            new(2, "기사 02", 0, true, true, false),
            new(3, "기사 03", 3, false, true, false),
            new(4, "기사 04", 3, true, true, true),
            new(5, "기사 05", 3, true, false, false),
        ], 4_500, 100_000, 0);
        Assert.Equal(1, plan.Count);
        Assert.Equal("그날 배달 없음", plan.Candidates[1].ExcludedBecause);
        Assert.Equal("응원 선물 받기 동의 안 함", plan.Candidates[2].ExcludedBecause);
        Assert.Equal("이미 보냄", plan.Candidates[3].ExcludedBecause);
        Assert.Equal("전화번호 없음", plan.Candidates[4].ExcludedBecause);
        Assert.True(plan.CanApprove);
    }

    [Fact]
    public void Cannot_approve_over_budget()
    {
        var plan = GiftPlanner.Plan([new(1, "기사 01", 5, true, true, false), new(2, "기사 02", 5, true, true, false)], 5_000, 12_000, 3_000);
        Assert.Equal(10_000, plan.TotalKrw);
        Assert.Equal(9_000, plan.RemainingKrw);
        Assert.False(plan.CanApprove);
    }
}

public class LinkRulesTests
{
    [Theory]
    [InlineData(LinkKind.YouTube, "https://www.youtube.com/@hongdal", true)]
    [InlineData(LinkKind.YouTube, "youtu.be/abc", true)]
    [InlineData(LinkKind.Instagram, "instagram.com/hongdal", true)]
    [InlineData(LinkKind.TikTok, "https://www.tiktok.com/@hongdal", true)]
    [InlineData(LinkKind.YouTube, "https://evil.example/youtube.com", false)]
    [InlineData(LinkKind.Instagram, "https://instagram.com.evil.example/x", false)]
    [InlineData(LinkKind.Other, "http://example.com", false)]
    [InlineData(LinkKind.Other, "javascript:alert(1)", false)]
    [InlineData(LinkKind.Other, "https://user:pw@example.com", false)]
    public void Only_https_and_the_right_service(LinkKind kind, string url, bool ok)
    {
        Assert.Equal(ok, LinkRules.TryNormalize(kind, url, out _, out _));
    }
}

public class EconomicsTests
{
    private static readonly BranchFeeRule Fee500 = new() { Kind = FeeKind.PerDelivery, PerDeliveryKrw = 500 };

    [Fact]
    public void Fee_must_beat_bonus()
    {
        Assert.Equal(WeekHealth.Safe, Economics.HealthOf(100_000, 50_000));
        Assert.Equal(WeekHealth.Caution, Economics.HealthOf(100_000, 81_000));
        Assert.Equal(WeekHealth.Over, Economics.HealthOf(100_000, 100_000));
        Assert.Equal(WeekHealth.Over, Economics.HealthOf(0, 1_000));
    }

    [Fact]
    public void Week_sums_fee_and_bonus()
    {
        // 기사 셋: 150건(보너스 50) · 120건(20) · 80건(0) → 수수료 350 × 500 = 175,000 · 보너스 70,000
        var w = Economics.Week(DateTime.UtcNow, [(150, 600_000), (120, 480_000), (80, 320_000)], Fee500, new MissionRule(), 9_000);
        Assert.Equal(175_000, w.FeeKrw);
        Assert.Equal(70_000, w.BonusKrw);
        Assert.Equal(2, w.RidersOver);
        Assert.Equal(175_000 - 79_000, w.MarginKrw);
        Assert.Equal(WeekHealth.Safe, w.Health);
    }

    [Fact]
    public void Simulation_blocks_a_rule_that_beats_the_fee()
    {
        var past = new[] { (DateTime.UtcNow.AddDays(-7), (IReadOnlyCollection<(int, int)>)[(200, 0), (180, 0)], 0) };
        // 수수료 380 × 500 = 190,000. 50건 넘기면 건당 2,000원 → (150 + 130) × 2,000 = 560,000 → 막힘
        Assert.False(Economics.Simulate(past, Fee500, new MissionRule { Threshold = 50, BonusPerDeliveryKrw = 2_000 }).Allowed);
        Assert.True(Economics.Simulate(past, Fee500, new MissionRule { Threshold = 100, BonusPerDeliveryKrw = 1_000 }).Allowed);
        Assert.False(Economics.Simulate(past, null, new MissionRule()).Allowed);         // 수수료를 모르면 바꿀 수 없음
    }

    [Fact]
    public void Projection_scales_to_the_whole_week()
    {
        var p = Economics.Project([(30, 120_000)], 42);       // 42시간에 30건 → 168시간에 120건
        Assert.Equal(120, p.First().Item1);
    }
}

public class EligibilityTests
{
    private static readonly DateOnly Today = new(2026, 12, 1);
    private static RiderCompliance C(ComplianceKind k, int daysAgo, bool ok = true, int? validDays = null) =>
        new() { RiderId = 1, Kind = k, Passed = ok, CheckedOn = Today.AddDays(-daysAgo), ValidUntil = validDays is { } v ? Today.AddDays(v) : null };

    private static readonly RiderCompliance[] AllGood = [C(ComplianceKind.CriminalRecord, 60), C(ComplianceKind.LicenseValidity, 10), C(ComplianceKind.PaidTransportInsurance, 10, validDays: 300)];

    [Fact]
    public void Korean_rider_with_all_checks_is_ok()
    {
        Assert.Equal(EligibilityLevel.Ok, RiderEligibility.Overall(RiderEligibility.Check(new Rider { Id = 1 }, AllGood, Today)));
    }

    [Fact]
    public void Quarterly_recheck_and_insurance_expiry()
    {
        var stale = new[] { C(ComplianceKind.CriminalRecord, 60), C(ComplianceKind.LicenseValidity, 100), C(ComplianceKind.PaidTransportInsurance, 10, validDays: 7) };
        var items = RiderEligibility.Check(new Rider { Id = 1 }, stale, Today);
        Assert.Equal(EligibilityLevel.Blocked, items.Single(i => i.Kind == ComplianceKind.LicenseValidity).Level);       // 분기 넘김
        Assert.Equal(EligibilityLevel.Soon, items.Single(i => i.Kind == ComplianceKind.PaidTransportInsurance).Level);   // 보험 만기 7일 남음
        Assert.Equal(EligibilityLevel.Blocked, RiderEligibility.Check(new Rider { Id = 1 }, [], Today).Select(i => i.Level).Max());
        Assert.Contains(RiderEligibility.Check(new Rider { Id = 1 }, [], Today), i => i.Kind == ComplianceKind.CriminalRecord && i.Level == EligibilityLevel.Blocked);   // 범죄경력도 협력사 의무(12-05 운영 가이드)
    }

    [Theory]
    [InlineData("F-2", true)]
    [InlineData("f5", true)]
    [InlineData("F-6", true)]
    [InlineData("E-9", false)]
    [InlineData("H-2", false)]
    [InlineData("", false)]
    public void Only_f2_f5_f6_visas(string visa, bool ok) => Assert.Equal(ok, RiderEligibility.VisaAllowed(visa));

    [Fact]
    public void Foreign_rider_needs_baemin_registration_steps()
    {
        var r = new Rider { Id = 1, Nationality = Nationality.Foreign, VisaType = "F-6", StayUntil = Today.AddDays(300) };
        Assert.Contains(RiderEligibility.Check(r, AllGood, Today), i => i.Kind == ComplianceKind.ForeignStatus && i.Level == EligibilityLevel.Blocked);
        r.BaeminForeignVerifiedAtUtc = DateTime.UtcNow; r.BaeminIdSentAtUtc = DateTime.UtcNow;
        Assert.Equal(EligibilityLevel.Ok, RiderEligibility.Overall(RiderEligibility.Check(r, AllGood, Today)));
        r.StayUntil = Today.AddDays(20);
        Assert.Equal(EligibilityLevel.Soon, RiderEligibility.Overall(RiderEligibility.Check(r, AllGood, Today)));
        r.VisaType = "E-9";
        Assert.Equal(EligibilityLevel.Blocked, RiderEligibility.Overall(RiderEligibility.Check(r, AllGood, Today)));
    }
}

public class MissionCapTests
{
    [Theory]
    [InlineData(100, 0)]
    [InlineData(210, 110_000)]
    [InlineData(300, 200_000)]
    [InlineData(350, 200_000)]          // 상한을 넣으면(300) 그 건수까지만 셈
    public void Bonus_counts_up_to_cap(int completed, int bonus) =>
        Assert.Equal(bonus, MissionWeek.Bonus(completed, new MissionRule { CapCompleted = 300 }).BonusKrw);

    [Fact]
    public void Default_rule_has_no_cap() => Assert.Equal(407_000, MissionWeek.Bonus(507, new MissionRule()).BonusKrw);

    [Fact]
    public void Owner_top_up_widens_the_limit()
    {
        Assert.Equal(WeekHealth.Over, Economics.HealthOf(204_000, 240_000));                 // 자부담 없으면 넘음
        Assert.Equal(WeekHealth.Caution, Economics.HealthOf(204_000, 240_000, 200_000));     // 자부담 20만 안 → 주의(자부담 쓰는 중)
        Assert.Equal(WeekHealth.Over, Economics.HealthOf(0, 390_000, 200_000));              // 칸 놓쳐 관리비 0 · 보너스 39만 → 한도 넘음
        var w = Economics.Week(DateTime.UtcNow, [(300, 0), (210, 0), (140, 0), (140, 0), (70, 0), (70, 0)],
            new BranchFeeRule { PerDeliveryKrw = 300, OwnerTopUpKrw = 200_000 }, new MissionRule(), 0);
        Assert.Equal(930 * 300, w.FeeKrw);
        Assert.Equal(390_000, w.BonusKrw);
        Assert.Equal(390_000 - 279_000, w.SelfPayKrw);
    }
}

public class RiderProfitTests
{
    [Theory]
    [InlineData(300, 142)]
    [InlineData(450, 181)]
    [InlineData(650, 285)]
    public void Break_even_by_unit(int unit, int be) => Assert.Equal(be, RiderProfit.BreakEven(unit, new MissionRule()));

    [Fact]
    public void Unit_at_or_above_bonus_has_no_break_even() => Assert.Null(RiderProfit.BreakEven(1_000, new MissionRule()));

    [Fact]
    public void Over_target_scales_fee_for_everyone()
    {
        // 680 목표, 850 처리 → 80%만 관리비. 255건: 255 × 300 × 0.8 = 61,200 · 보너스 155,000
        var w = RiderProfit.Week(DateTime.UtcNow, [(1, "기사 01", 255), (2, "기사 02", 180), (3, "기사 03", 130), (4, "기사 04", 95), (5, "기사 05", 60), (6, "기사 06", 130)], 300, 680, new MissionRule());
        Assert.Equal(850, w.TotalOrders);
        Assert.Equal(170, w.OverTargetOrders);
        var top = w.Rows.Single(r => r.RiderId == 1);
        Assert.Equal(61_200, top.FeeKrw);
        Assert.Equal(ProfitBand.Loss, top.Band);
        Assert.Equal(ProfitBand.Gain, w.Rows.Single(r => r.RiderId == 4).Band);   // 95건: 22,800 − 0
        Assert.Equal(w.Rows.First().RiderId, w.Rows.MaxBy(r => r.NetKrw)!.RiderId);
    }
}

public class CapitalTests
{
    [Fact]
    public void Balance_and_sets_affordable()
    {
        var e = new[]
        {
            new CapitalEntry { Kind = CapitalKind.Deposit, AmountKrw = 20_000_000 },
            new CapitalEntry { Kind = CapitalKind.TopUp, AmountKrw = 600_000 },
            new CapitalEntry { Kind = CapitalKind.Expense, AmountKrw = 400_000 },
            new CapitalEntry { Kind = CapitalKind.Withdraw, AmountKrw = 6_000_000 },
        };
        var s = Capital.Summarize(e, 10_000_000, 3_000_000);
        Assert.Equal(13_000_000, s.BalanceKrw);
        Assert.Equal(1, s.SetsAffordable);                      // (1,300만 − 1,000만) ÷ 300만
        Assert.False(s.BelowStop);
        Assert.Equal(0, Capital.Summarize(e, 15_000_000, 3_000_000).SetsAffordable);
        Assert.True(Capital.Summarize(e, 15_000_000, 3_000_000).BelowStop);
    }

    [Fact]
    public void Kakao_chat_link_only_open_kakao_and_not_public()
    {
        Assert.True(LinkRules.TryNormalize(LinkKind.KakaoChat, "open.kakao.com/o/abc", out _, out _));
        Assert.False(LinkRules.TryNormalize(LinkKind.KakaoChat, "https://evil.example/o/abc", out _, out _));
        Assert.False(LinkRules.IsPublic(LinkKind.KakaoChat));
    }
}

public class DiscordLinkTests
{
    [Fact]
    public void Discord_only_invites_and_not_public()
    {
        Assert.True(LinkRules.TryNormalize(LinkKind.Discord, "discord.gg/abc", out _, out _));
        Assert.True(LinkRules.TryNormalize(LinkKind.Discord, "https://discord.com/invite/abc", out _, out _));
        Assert.False(LinkRules.TryNormalize(LinkKind.Discord, "https://discord.evil.example/abc", out _, out _));
        Assert.False(LinkRules.IsPublic(LinkKind.Discord));
    }
}

public class PayrollTests
{
    [Fact]
    public void Withholding_is_3_percent_plus_local_in_10_won_units()
    {
        Assert.Equal((24_000, 2_400), Payroll.Withholding(800_000, IncomeType.Withholding33));
        Assert.Equal((18_370, 1_830), Payroll.Withholding(612_345, IncomeType.Withholding33));   // 18,370.35 → 18,370 · 1,837 → 1,830
        Assert.Equal((0, 0), Payroll.Withholding(800_000, IncomeType.BusinessInvoice));
        var line = Payroll.Line(1, new Rider { Id = 7, IncomeType = IncomeType.Withholding33 }, DateTime.UtcNow, 130, 470_000, 30_000);
        Assert.Equal(15_000 + 1_500, line.WithholdingKrw);
        Assert.Equal(500_000 - 16_500, line.PayKrw);
    }

    [Fact]
    public void Login_code_hash_round_trip()
    {
        var code = LoginCode.New();
        Assert.Equal(8, code.Length);
        Assert.DoesNotContain('0', code); Assert.DoesNotContain('O', code); Assert.DoesNotContain('1', code);
        var h = LoginCode.Hash(code);
        Assert.DoesNotContain(code, h);
        Assert.True(LoginCode.Verify(code.ToLowerInvariant(), h));
        Assert.False(LoginCode.Verify("WRONG123", h));
    }
}

public class PrincipleTests
{
    [Fact]
    public void Keys_unique_and_mission_matches_rule()
    {
        Assert.Equal(RiderPrinciples.All.Length, RiderPrinciples.All.Select(p => p.Key).Distinct().Count());
        Assert.All(RiderPrinciples.All, p => Assert.NotEmpty(p.Detail));
        var m = RiderPrinciples.Find("mission")!;
        var rule = new MissionRule { Threshold = 100, BonusPerDeliveryKrw = 1_000 };
        Assert.Equal(20_000, MissionWeek.Bonus(120, rule).BonusKrw);      // 카드 예시와 같은 셈
        Assert.Equal(200_000, MissionWeek.Bonus(300, rule).BonusKrw);
        Assert.Contains(m.Detail.SelectMany(s => s.Lines), l => l.Contains("300건 → 200건 × 1,000원 = 20만 원"));
        Assert.Null(RiderPrinciples.Find("nope"));
    }
}

public class PeakCheerTests
{
    [Fact]
    public void Due_slots_and_webhook_check()
    {
        Assert.Equal("2026-12-01-11", PeakCheer.DueSlot(Kst.ToUtc(new DateTime(2026, 12, 1, 10, 56, 0))));
        Assert.Equal("2026-12-01-17", PeakCheer.DueSlot(Kst.ToUtc(new DateTime(2026, 12, 1, 16, 55, 0))));
        Assert.Null(PeakCheer.DueSlot(Kst.ToUtc(new DateTime(2026, 12, 1, 11, 10, 0))));
        Assert.True(PeakCheer.IsWebhook("https://discord.com/api/webhooks/123/abc"));
        Assert.False(PeakCheer.IsWebhook("https://discord.gg/abc"));
        Assert.False(PeakCheer.IsWebhook("http://discord.com/api/webhooks/123/abc"));
        Assert.DoesNotContain("출근", PeakCheer.Text("11", "중랑") + PeakCheer.Text("17", "중랑"));     // 압박 문구 없음
    }
}


public class StickerCadenceTests
{
    [Fact]
    public void Grade_sets_how_often_sticker_coffee_goes()
    {
        Assert.Equal(StickerPeriod.Monthly, StickerCadence.PeriodOf(BranchGrade.Bronze));
        Assert.Equal(StickerPeriod.Biweekly, StickerCadence.PeriodOf(BranchGrade.Diamond));
        Assert.Equal(StickerPeriod.Weekly, StickerCadence.PeriodOf(BranchGrade.Master));

        // 매주 = 미션 주(수 06:00 ~)
        var (wf, wt) = StickerCadence.Window(StickerPeriod.Weekly, new DateOnly(2026, 12, 4));
        Assert.Equal(new DateTime(2026, 12, 2, 6, 0, 0), Kst.ToKst(wf));
        Assert.Equal(7, (wt - wf).TotalDays);
        // 2주 = 11-25 주부터 두 주씩: 12-04는 11-25 ~ 12-09 묶음의 둘째 주, 12-10은 새 묶음
        Assert.Equal(new DateTime(2026, 11, 25, 6, 0, 0), Kst.ToKst(StickerCadence.Window(StickerPeriod.Biweekly, new DateOnly(2026, 12, 4)).FromUtc));
        Assert.Equal(new DateTime(2026, 12, 9, 6, 0, 0), Kst.ToKst(StickerCadence.Window(StickerPeriod.Biweekly, new DateOnly(2026, 12, 10)).FromUtc));
        // 보내는 날
        Assert.True(StickerCadence.IsSendDay(StickerPeriod.Monthly, new DateOnly(2026, 12, 25)));
        Assert.True(StickerCadence.IsSendDay(StickerPeriod.Weekly, new DateOnly(2026, 12, 4)));       // 금요일
        Assert.True(StickerCadence.IsSendDay(StickerPeriod.Biweekly, new DateOnly(2026, 12, 4)));     // 묶음 둘째 주 금요일
        Assert.False(StickerCadence.IsSendDay(StickerPeriod.Biweekly, new DateOnly(2026, 11, 27)));   // 첫째 주 금요일
    }
}

// 월 손익(12-03)
public class MonthProfitTests
{
    [Fact]
    public void Fixed_cost_share_by_cycle_and_period()
    {
        var server = new FixedCost { AmountKrw = 16_370, Cycle = CostCycle.Monthly, StartMonth = "2026-11" };
        var domain = new FixedCost { AmountKrw = 17_600, Cycle = CostCycle.Yearly, StartMonth = "2026-12" };
        var sticker = new FixedCost { AmountKrw = 60_000, Cycle = CostCycle.Once, StartMonth = "2026-12", EndMonth = "2026-12" };
        Assert.Equal(0, MonthProfit.MonthlyShare(server, "2026-10"));
        Assert.Equal(16_370, MonthProfit.MonthlyShare(server, "2027-03"));
        Assert.Equal(1_467, MonthProfit.MonthlyShare(domain, "2026-12"));
        Assert.Equal(60_000, MonthProfit.MonthlyShare(sticker, "2026-12"));
        Assert.Equal(0, MonthProfit.MonthlyShare(sticker, "2027-01"));
        server.EndMonth = "2027-01";
        Assert.Equal(0, MonthProfit.MonthlyShare(server, "2027-02"));
    }

    [Fact]
    public void Month_money_totals_and_pass_through()
    {
        var m = new MonthMoney("2026-12", false,
            [new MonthBranchLine(1, "1호 중랑", 420, 1_470_000, 126_000, 70_000, 4_500)],
            [new MonthCostLine("서버", CostCycle.Monthly, 16_370)], 0, 0.8m);
        Assert.Equal(11_760, m.InsuranceKrw);                 // 1,470,000 × 0.8%
        Assert.Equal(70_000 + 4_500 + 11_760, m.CostKrw);
        Assert.Equal(126_000 - 86_260 - 16_370, m.NetKrw);
        Assert.Equal(12_600, m.VatOnFeeKrw);
        Assert.Equal(44_100 + 4_410, m.WithholdingKrw);       // 3% + 지방세 10%
    }

    [Fact]
    public void Weeks_belong_to_month_of_their_wednesday()
    {
        var weeks = MonthProfit.WeekStartsIn("2026-12");      // 12월 수요일: 2, 9, 16, 23, 30
        Assert.Equal(5, weeks.Count);
        Assert.All(weeks, w => Assert.Equal("2026-12", MonthProfit.MonthOf(w)));
        Assert.Equal(["2026-07", "2026-08", "2026-09", "2026-10", "2026-11", "2026-12"], MonthProfit.LastMonths("2026-12", 6));
    }
}
