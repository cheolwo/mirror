using Hongdal.Branch.Domain;
using Microsoft.EntityFrameworkCore;

namespace Hongdal.Branch.Infrastructure;

// 지사 전용 DB(Mirror의 SsalddelContext와 섞지 않는다). 개발은 SQLite, 운영은 MySQL(Pomelo)로 바꿀 자리.
public sealed class BranchDbContext(DbContextOptions<BranchDbContext> options) : DbContext(options)
{
    public DbSet<Business> Businesses => Set<Business>();
    public DbSet<BranchOffice> Branches => Set<BranchOffice>();
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<Rider> Riders => Set<Rider>();
    public DbSet<RiderMembership> Memberships => Set<RiderMembership>();
    public DbSet<RiderConsent> Consents => Set<RiderConsent>();
    public DbSet<Delivery> Deliveries => Set<Delivery>();
    public DbSet<MissionRule> MissionRules => Set<MissionRule>();
    public DbSet<BranchLink> BranchLinks => Set<BranchLink>();
    public DbSet<GiftBudget> GiftBudgets => Set<GiftBudget>();
    public DbSet<GiftProduct> GiftProducts => Set<GiftProduct>();
    public DbSet<GiftSend> GiftSends => Set<GiftSend>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<BranchFeeRule> FeeRules => Set<BranchFeeRule>();
    public DbSet<RiderCompliance> Compliance => Set<RiderCompliance>();
    public DbSet<CapitalEntry> CapitalEntries => Set<CapitalEntry>();
    public DbSet<BranchNotice> Notices => Set<BranchNotice>();
    public DbSet<TransferRequest> Transfers => Set<TransferRequest>();
    public DbSet<WeeklySettlement> Settlements => Set<WeeklySettlement>();
    public DbSet<ContactLog> Contacts => Set<ContactLog>();
    public DbSet<JoinApplication> JoinApplications => Set<JoinApplication>();
    public DbSet<JoinDocument> JoinDocuments => Set<JoinDocument>();
    public DbSet<CalendarTask> CalendarTasks => Set<CalendarTask>();
    public DbSet<CalendarDone> CalendarDones => Set<CalendarDone>();
    public DbSet<RiderNotice> RiderNotices => Set<RiderNotice>();
    public DbSet<DeliveryImport> DeliveryImports => Set<DeliveryImport>();
    public DbSet<StickerCheck> StickerChecks => Set<StickerCheck>();
    public DbSet<CheckSubmission> CheckSubmissions => Set<CheckSubmission>();
    public DbSet<FixedCost> FixedCosts => Set<FixedCost>();
    public DbSet<RegionWish> RegionWishes => Set<RegionWish>();
    public DbSet<BossApplication> BossApplications => Set<BossApplication>();
    public DbSet<RiderApplication> RiderApplications => Set<RiderApplication>();   // 기사님 신청(12-05)
    public DbSet<RiderApplicationAlert> RiderApplicationAlerts => Set<RiderApplicationAlert>();
    public DbSet<SupplyRequest> SupplyRequests => Set<SupplyRequest>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<BranchOffice>().ToTable("branch").HasIndex(x => x.Number).IsUnique();
        b.Entity<BossApplication>().ToTable("boss_application").HasIndex(x => x.ClientKey);
        b.Entity<RiderApplication>().ToTable("rider_application").HasIndex(x => x.ClientKey);
        var alert = b.Entity<RiderApplicationAlert>().ToTable("rider_application_alert");
        alert.HasKey(x => x.RiderApplicationId);
        alert.HasOne(x => x.Application).WithOne(x => x.Alert).HasForeignKey<RiderApplicationAlert>(x => x.RiderApplicationId);
        alert.HasIndex(x => x.RequestNumber).IsUnique();
        alert.HasIndex(x => new { x.Status, x.CheckAfterUtc });
        b.Entity<CheckSubmission>().ToTable("check_submission").HasIndex(x => new { x.BranchId, x.Status });
        b.Entity<SupplyRequest>().ToTable("supply_request").HasIndex(x => new { x.BranchId, x.Status });
        b.Entity<RegionWish>().ToTable("region_wish").HasIndex(x => new { x.ClientKey, x.ProvinceCode, x.District });
        b.Entity<CalendarTask>().ToTable("calendar_task").HasIndex(x => new { x.BranchId, x.Day });
        b.Entity<CalendarDone>().ToTable("calendar_done").HasIndex(x => new { x.BranchId, x.Key }).IsUnique();
        b.Entity<DeliveryImport>().ToTable("delivery_import");
        b.Entity<StickerCheck>().ToTable("sticker_check").HasIndex(x => new { x.BranchId, x.RiderId, x.Status });
        b.Entity<Delivery>().HasIndex(x => new { x.BranchId, x.ExternalKey });
        b.Entity<RiderNotice>().ToTable("rider_notice").HasIndex(x => new { x.RiderId, x.Key }).IsUnique();
        b.Entity<AppUser>().ToTable("app_user").HasIndex(x => x.Login).IsUnique();
        b.Entity<Rider>().ToTable("rider");
        b.Entity<RiderMembership>().ToTable("rider_membership").HasIndex(x => new { x.BranchId, x.RiderId });
        b.Entity<RiderConsent>().ToTable("rider_consent").HasIndex(x => new { x.RiderId, x.Kind });
        b.Entity<Delivery>().ToTable("delivery").HasIndex(x => new { x.BranchId, x.RiderId, x.CompletedAtUtc });
        b.Entity<MissionRule>().ToTable("mission_rule");
        b.Entity<BranchLink>().ToTable("branch_link").HasIndex(x => x.BranchId);
        b.Entity<GiftBudget>().ToTable("gift_budget").HasIndex(x => new { x.BranchId, x.Month }).IsUnique();
        b.Entity<GiftProduct>().ToTable("gift_product");
        b.Entity<GiftSend>().ToTable("gift_send").HasIndex(x => new { x.BranchId, x.Month });
        b.Entity<GiftSend>().HasIndex(x => new { x.RiderId, x.RuleKind, x.RuleDate });
        b.Entity<AuditLog>().ToTable("audit_log");
        b.Entity<Business>().ToTable("business");
        b.Entity<BranchFeeRule>().ToTable("branch_fee_rule").HasIndex(x => new { x.BranchId, x.EffectiveFromUtc });
        b.Entity<BranchFeeRule>().Property(x => x.Percent).HasPrecision(6, 3);
        b.Entity<FixedCost>().ToTable("fixed_cost").HasIndex(x => new { x.BusinessId, x.StartMonth });
        b.Entity<Business>().Property(x => x.EmployerInsurancePercent).HasPrecision(5, 2);
        b.Entity<CapitalEntry>().ToTable("capital_entry").HasIndex(x => new { x.BusinessId, x.OnDate });
        b.Entity<CapitalEntry>().HasIndex(x => x.WeekKey).IsUnique();
        b.Entity<JoinApplication>().ToTable("join_application").HasIndex(x => x.TokenHash).IsUnique();
        b.Entity<JoinDocument>().ToTable("join_document").HasIndex(x => x.ApplicationId);
        b.Entity<ContactLog>().ToTable("contact_log").HasIndex(x => new { x.BranchId, x.RiderId, x.AtUtc });
        b.Entity<WeeklySettlement>().ToTable("weekly_settlement").HasIndex(x => new { x.BranchId, x.WeekStartUtc, x.RiderId }).IsUnique();
        b.Entity<WeeklySettlementDetail>().ToTable("weekly_settlement_detail").HasKey(x => x.WeeklySettlementId);
        b.Entity<WeeklySettlement>().HasOne(x => x.Detail).WithOne().HasForeignKey<WeeklySettlementDetail>(x => x.WeeklySettlementId);
        b.Entity<TransferRequest>().ToTable("transfer_request").HasIndex(x => new { x.RiderId, x.Status });
        b.Entity<BranchNotice>().ToTable("branch_notice").HasIndex(x => new { x.BranchId, x.CreatedAtUtc });
        b.Entity<RiderCompliance>().ToTable("rider_compliance").HasIndex(x => new { x.RiderId, x.Kind, x.CheckedOn });
    }
}
