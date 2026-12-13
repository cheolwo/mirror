using System.Security.Claims;
using System.Security.Cryptography;
using Hongdal.Branch.Domain;
using Hongdal.Branch.Infrastructure;
using Hongdal.Branch.Web.Components;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.DataProtection;

// 홍달 배달 지사 운영 웹 — 설계: docs/AI/Handoffs/2026-12-01-Claude-설계-홍달지사웹.md
var korean = new System.Globalization.CultureInfo("ko-KR");                 // 요일 · 숫자를 한국식으로(「수」 · 1,000)
System.Globalization.CultureInfo.DefaultThreadCurrentCulture = korean;
System.Globalization.CultureInfo.DefaultThreadCurrentUICulture = korean;
var builder = WebApplication.CreateBuilder(args);
var appData = Path.Combine(builder.Environment.ContentRootPath, "App_Data");
Directory.CreateDirectory(appData);

builder.Services.AddRazorComponents();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton(TimeProvider.System);
var connection = builder.Configuration.GetConnectionString("Branch") ?? $"Data Source={Path.Combine(appData, "branch-dev.db")}";
// 시험 자료로 여는 단계(Branch:Demo=true, 12-02 사용자 결정): 진짜 DB 옆 demo 폴더의 시험 DB를 켤 때마다 새로 만든다.
// 진짜 branch.db는 건드리지 않는다. 시험 계정 바로 들어가기 · 가입 신청 닫힘 · 디스코드 보내기 끔 · 매일 새벽 4시에 처음으로.
var demo = builder.Configuration.GetValue<bool>("Branch:Demo");
var uploadsDir = Path.Combine(appData, "uploads");
if (demo)
{
    var realDb = Path.GetFullPath(new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder(connection).DataSource);
    var demoDir = Path.Combine(Path.GetDirectoryName(realDb)!, "demo");
    var demoDb = Path.Combine(demoDir, "branch-demo.db");
    Directory.CreateDirectory(demoDir);
    foreach (var f in new[] { demoDb, demoDb + "-wal", demoDb + "-shm" }) if (File.Exists(f)) File.Delete(f);
    uploadsDir = Path.Combine(demoDir, "uploads");
    if (Directory.Exists(uploadsDir)) Directory.Delete(uploadsDir, true);
    connection = $"Data Source={demoDb}";
}
builder.Services.AddDbContext<BranchDbContext>(o => o.UseSqlite(connection));
// 매일 백업 — DB 파일 옆 backups 폴더(Branch:BackupDir로 바꿀 수 있음)
var dbFile = Path.GetFullPath(new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder(connection).DataSource);
builder.Services.AddSingleton(new DbBackup(builder.Configuration["Branch:BackupDir"] ?? Path.Combine(Path.GetDirectoryName(dbFile)!, "backups")));
builder.Services.AddHostedService<Hongdal.Branch.Web.DbBackupWorker>();
// 로그인 쿠키 · 위조 방지 열쇠를 파일로 — 서버를 다시 켜도 기사님이 다시 로그인하지 않게
builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(appData, "dp-keys"))).SetApplicationName("hongdal-branch");
// 서버 앞 https 문지기(Caddy)가 넘겨주는 「원래 https였음」 표시를 믿음
builder.Services.Configure<Microsoft.AspNetCore.Builder.ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor | Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto;
    o.KnownIPNetworks.Clear(); o.KnownProxies.Clear(); o.KnownProxies.Add(System.Net.IPAddress.Loopback);
});

// 개인정보 열쇠: 운영은 설정(Branch:DataKey, base64 32바이트 · 비밀 저장소)에서만. 개발은 App_Data에 만들어 둔다(저장소에 올리지 않음).
var key = builder.Configuration["Branch:DataKey"];
if (string.IsNullOrEmpty(key))
{
    if (!builder.Environment.IsDevelopment()) throw new InvalidOperationException("Branch:DataKey가 없습니다(운영).");
    var keyFile = Path.Combine(appData, "dev-data-key.txt");
    if (!File.Exists(keyFile)) File.WriteAllText(keyFile, Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
    key = File.ReadAllText(keyFile).Trim();
}
builder.Services.AddSingleton(FieldProtector.FromBase64(key));
builder.Services.AddSingleton<IGiftSender, DryRunGiftSender>();      // 카카오 선물하기 for Biz 연결 전
// 계좌 예금주 조회: Popbill:LinkId · Popbill:SecretKey · Popbill:CorpNum(지사 사업자번호)이 설정에 있으면 팝빌,
// 없으면 개발에서는 시험 모드, 운영에서는 끔(지사장이 직접 확인). 열쇠값은 user-secrets · 환경 변수에만 — 저장소에 넣지 않음.
var pb = builder.Configuration.GetSection("Popbill");
IAccountNameChecker accountChecker = !string.IsNullOrWhiteSpace(pb["LinkId"]) && !string.IsNullOrWhiteSpace(pb["SecretKey"]) && !string.IsNullOrWhiteSpace(pb["CorpNum"])
    ? new PopbillAccountChecker(pb["LinkId"]!, pb["SecretKey"]!, new string(pb["CorpNum"]!.Where(char.IsDigit).ToArray()), pb.GetValue("IsTest", true))
    : builder.Environment.IsDevelopment() || demo ? new TestAccountChecker() : new NoAccountChecker();
builder.Services.AddSingleton(accountChecker);
builder.Services.AddScoped<BranchServices>();
builder.Services.AddScoped<RegionMap>();
builder.Services.AddScoped<RiderApplyService>();  // 기사님 신청(12-05)
var alertSettings = builder.Configuration.GetSection("Branch:ApplicationAlimtalk");
var sens = alertSettings.Get<NaverSensAlimtalkSettings>();
if (!demo && !builder.Environment.IsDevelopment()
    && !builder.Configuration.GetValue<bool>("Branch:PublicOnly")
    && builder.Configuration.GetValue<bool>("Branch:ApplyOpen")
    && builder.Configuration.GetValue<bool>("Branch:LoginOpen")
    && alertSettings.GetValue<bool>("Enabled") && sens is { IsReady: true })
{
    builder.Services.AddSingleton(sens);
    builder.Services.AddHttpClient<IRiderApplicationAlimtalk, NaverSensRiderApplicationAlimtalk>(client => client.Timeout = TimeSpan.FromSeconds(15))
        .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
        .RedactLoggedHeaders(_ => true);
    builder.Services.AddScoped<RiderApplicationAlertDispatch>();
    builder.Services.AddHostedService<Hongdal.Branch.Web.RiderApplicationAlertWorker>();
}
builder.Services.AddScoped<BossService>();     // 지사장 신청 · 명함과 스티커 보내기      // 지역 고르기(3D 지도) · 희망 신청
if (demo) builder.Services.AddSingleton<IDiscordPoster, Hongdal.Branch.Web.NoDiscordPoster>();     // 시험 화면에서는 디스코드로 아무것도 안 보냄
else builder.Services.AddHttpClient<IDiscordPoster, DiscordPoster>(c => c.Timeout = TimeSpan.FromSeconds(10));
if (demo) builder.Services.AddHostedService<Hongdal.Branch.Web.DemoResetWorker>();
builder.Services.AddScoped<PeakCheerAdmin>();
builder.Services.AddScoped<ManagerCalendar>();
builder.Services.AddHostedService<Hongdal.Branch.Web.PeakCheerWorker>();
builder.Services.AddHostedService<Hongdal.Branch.Web.NicknameCheckWorker>();
builder.Services.AddSingleton(new UploadStore(uploadsDir));     // 가입 서류(암호화) — 저장소에 올리지 않음
builder.Services.AddScoped<JoinService>();
builder.Services.AddScoped<DeliveryImporter>();
builder.Services.AddScoped<StickerService>();
builder.Services.AddScoped<CheckService>();     // 배달 전 확인 서류(기사님이 올림 → 지사장이 한 번 누름)
builder.Services.AddSingleton(AreaPeople.Load(Path.Combine(AppContext.BaseDirectory, "Data", "seoul-area-people.json")));

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.LoginPath = "/login";
        o.AccessDeniedPath = "/login";
        o.Cookie.Name = "hongdal.branch";
        o.Cookie.HttpOnly = true;
        o.Cookie.SameSite = SameSiteMode.Lax;
        o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        o.ExpireTimeSpan = TimeSpan.FromHours(12);
        // 기사님은 소속이 끝나면(나가기) 들고 있던 로그인도 바로 끊는다 — 요청마다 확인
        o.Events.OnValidatePrincipal = async ctx =>
        {
            if (!int.TryParse(ctx.Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var uid)) { ctx.RejectPrincipal(); return; }
            var svc = ctx.HttpContext.RequestServices.GetRequiredService<BranchServices>();
            if (!await svc.StillAllowedAsync(uid)) { ctx.RejectPrincipal(); await ctx.HttpContext.SignOutAsync(); }
        };
    });
builder.Services.AddAuthorization();
builder.Services.AddAntiforgery();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<BranchDbContext>();
    db.Database.EnsureCreated();                                   // 마이그레이션은 운영 DB를 정한 뒤
    RegionMap.EnsureTable(db);                                     // 12-05 새 표: 운영 DB에도 더함
    var linksFile = Path.Combine(app.Environment.ContentRootPath, "App_Data", "real-links.txt");
    if (app.Environment.IsDevelopment() || demo)
        DevSeed.Run(db, scope.ServiceProvider.GetRequiredService<FieldProtector>(), TimeProvider.System, app.Configuration["Branch:LinksFile"] ?? linksFile);
    else
        PublicSeed.Run(db, app.Configuration["Branch:LinksFile"] ?? linksFile);   // 빈 운영 DB: 지사 이름 · 놀러오는 방 링크만
        // 대표 계정(12-05 사용자가 아이디를 정하고 만들어 달라고 함): 대표가 없을 때만 한 번 만든다. 저장소에는 로그인 코드의 해시만 둔다.
        PublicSeed.EnsureOwner(db, app.Configuration["Branch:OwnerLogin"], app.Configuration["Branch:OwnerCodeHash"]);
}

// 소개만 여는 단계(Branch:PublicOnly=true): 첫 화면 · 개인정보 처리방침 · 공개 지사 페이지 · 파일만 열고, 가입 · 로그인 · 관리 화면은 닫는다.
// 기사님 개인정보를 받기 전 준비(표 구조 · 처리방침 빈칸 · 대표 계정)가 끝나면 이 값을 끈다.
var publicOnly = app.Configuration.GetValue<bool>("Branch:PublicOnly") && !demo;
if (demo)
{
    // 시험 화면: 낯선 사람이 진짜 서류를 올리지 않게 가입 신청은 닫는다
    app.Use(async (ctx, next) =>
    {
        var path = ctx.Request.Path.Value ?? "/";
        if (path == "/join" || path.StartsWith("/join/")) { ctx.Response.Redirect("/login"); return; }
        await next();
    });
}
if (publicOnly)
{
    app.Use(async (ctx, next) =>
    {
        var path = ctx.Request.Path.Value ?? "/";
        var open = path == "/" || path == "/privacy" || path == "/map" || path.StartsWith("/map/") || path == "/boss" || path == "/apply" || path.StartsWith("/b/") || path == "/not-found" || path == "/Error"
                   || path == "/login" || path.StartsWith("/account/")   // 12-05 사용자: 로그인 화면은 연다(가입 /join은 계속 닫음)
                   || path.StartsWith("/_framework/") || path.StartsWith("/_content/") || Path.HasExtension(path);
        if (open) { await next(); return; }
        // 로그인한 사람(대표 · 지사장 · 기사님)은 자기 화면을 쓴다 — 권한은 각 화면 · 서비스가 따로 검사한다
        if (path != "/join" && !path.StartsWith("/join/") && (await ctx.AuthenticateAsync()).Succeeded) { await next(); return; }
        ctx.Response.Redirect("/");
    });
}

app.UseForwardedHeaders();
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
    app.UseHttpsRedirection();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();
app.MapStaticAssets();

// 로그인: 지금은 개발용(시험 계정 고르기)만. 실제 로그인(비밀번호 · 휴대폰 인증)은 ASP.NET Identity로 바꿀 자리.
// 폼을 IFormCollection으로 받으면 위조 방지 토큰(<AntiforgeryToken />)을 미들웨어가 검사한다.
static async Task SignIn(HttpContext http, AppUser user)
{
    var claims = new List<Claim>
    {
        new(ClaimTypes.NameIdentifier, user.Id.ToString()),
        new(ClaimTypes.Name, user.DisplayName),
        new(ClaimTypes.Role, user.Role.ToString()),
    };
    if (user.BranchId is { } b) claims.Add(new Claim("branch", b.ToString()));
    if (user.RiderId is { } r) claims.Add(new Claim("rider", r.ToString()));
    await http.SignInAsync(new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme)));
}

// 알림톡에서 신청 관리를 열다가 로그인한 대표·지사장은 신청 관리로 이어진다.
static string AfterLogin(AppUser user, bool returnToApplicants) =>
    returnToApplicants && user.Role is (Role.Owner or Role.Manager) ? "/applicants" : "/";

// 실제 로그인: 아이디 + 지사장이 발급한 로그인 코드. 기사님은 지금 홍달 지사 소속일 때만 들어올 수 있다.
app.MapPost("/account/login", async (HttpContext http, BranchServices svc, IFormCollection form) =>
{
    if (!demo && !app.Configuration.GetValue<bool>("Branch:LoginOpen")) return Results.Redirect("/login");   // 12-06: 오픈 미정 — 로그인 막아 둠
    var user = await svc.CheckLoginAsync(form["login"], form["code"]);
    var returnToApplicants = form["returnUrl"] == "/applicants";
    if (user is null) return Results.Redirect(returnToApplicants ? "/login?e=1&ReturnUrl=%2Fapplicants" : "/login?e=1");
    await SignIn(http, user);
    return Results.Redirect(AfterLogin(user, returnToApplicants));
});
app.MapPost("/account/dev-login", async (HttpContext http, BranchDbContext db, BranchServices svc, IFormCollection form) =>
{
    if (!app.Environment.IsDevelopment() && !demo) return Results.NotFound();
    var login = form["login"].ToString();
    var user = await db.Users.FirstOrDefaultAsync(u => u.Login == login);
    if (user is null || !await svc.StillAllowedAsync(user.Id)) return Results.Redirect("/login?e=2");
    await SignIn(http, user);
    return Results.Redirect(AfterLogin(user, form["returnUrl"] == "/applicants"));
});
// 가입 서류 보기(지사장 · 대표만, 볼 때마다 감사 기록)
app.MapGet("/manager/join/doc/{id:long}", async (HttpContext http, JoinService join, long id) =>
{
    var actor = Hongdal.Branch.Web.Security.ActorAccessor.From(http.User);
    if (actor is null || actor.Role == Role.Rider) return Results.Forbid();
    try { var (bytes, type) = await join.ReadDocAsync(actor, id); http.Response.Headers.CacheControl = "no-store"; return Results.File(bytes, type); }
    catch (ScopeViolationException) { return Results.Forbid(); }
}).RequireAuthorization();
// 기사님이 올린 확인 서류 보기(지사장 · 대표만, 볼 때마다 감사 기록 · 확인하면 지워짐)
app.MapGet("/manager/check/doc/{id:long}", async (HttpContext http, CheckService checks, long id) =>
{
    var actor = Hongdal.Branch.Web.Security.ActorAccessor.From(http.User);
    if (actor is null || actor.Role == Role.Rider) return Results.Forbid();
    try { var (bytes, type) = await checks.ReadAsync(actor, id); http.Response.Headers.CacheControl = "no-store"; return Results.File(bytes, type); }
    catch (ScopeViolationException) { return Results.NotFound(); }
}).RequireAuthorization();
// 스티커 확인 사진 보기(지사장 · 대표만, 볼 때마다 감사 기록 · 확인하면 지워짐)
app.MapGet("/manager/sticker/photo/{id:long}", async (HttpContext http, StickerService st, long id) =>
{
    var actor = Hongdal.Branch.Web.Security.ActorAccessor.From(http.User);
    if (actor is null || actor.Role == Role.Rider) return Results.Forbid();
    try { var (bytes, type) = await st.ReadPhotoAsync(actor, id); http.Response.Headers.CacheControl = "no-store"; return Results.File(bytes, type); }
    catch (ScopeViolationException) { return Results.NotFound(); }
}).RequireAuthorization();
// 은행 대량이체 파일 내려받기(승인된 주정산만)
app.MapGet("/manager/settlement/transfer.csv", async (HttpContext http, BranchServices svc, int b, string w) =>
{
    var actor = Hongdal.Branch.Web.Security.ActorAccessor.From(http.User);
    if (actor is null || actor.Role == Role.Rider) return Results.Forbid();
    if (!DateTime.TryParse(w, out var weekKst)) return Results.BadRequest();
    try
    {
        var csv = await svc.TransferCsvAsync(actor, b, Kst.ToUtc(weekKst.Date.AddHours(MissionWeek.CutHour)));
        var bytes = System.Text.Encoding.UTF8.GetPreamble().Concat(System.Text.Encoding.UTF8.GetBytes(csv)).ToArray();
        return Results.File(bytes, "text/csv", $"hongdal-transfer-{b}-{weekKst:yyyyMMdd}.csv");
    }
    catch (Exception e) when (e is InvalidOperationException or ScopeViolationException) { return Results.BadRequest(e.Message); }
}).RequireAuthorization();
// 지역 고르기(12-05): 3D 지도가 읽는 상태와 희망 신청. 이름 · 전화 · 위치는 받지 않는다 — 같은 브라우저는 무작위 쿠키로만 구별.
static string WishKey(HttpContext http, bool create)
{
    var k = http.Request.Cookies["hd_wish"];
    if (!string.IsNullOrEmpty(k) && k.Length <= 64) return k;
    if (!create) return "";
    k = Guid.NewGuid().ToString("N");
    http.Response.Cookies.Append("hd_wish", k, new CookieOptions { HttpOnly = true, Secure = http.Request.IsHttps, SameSite = SameSiteMode.Lax, MaxAge = TimeSpan.FromDays(365), IsEssential = true });
    return k;
}
static async Task<object> MapState(HttpContext http, RegionMap map, string key)
{
    var actor = Hongdal.Branch.Web.Security.ActorAccessor.From(http.User);
    var mine = (await map.MineAsync(key)).Select(w => new { w.Id, prov = w.ProvinceCode, gu = w.District, band = w.WeeklyBand, times = w.Times, current = w.Current });
    return new { branches = await map.BranchesAsync(), mine, owner = actor?.IsOwner == true ? await map.OwnerAsync(actor) : null };
}
app.MapGet("/map/people", (AreaPeople people) => Results.Json(new   // 시간대별 사람 수(생활인구) — 서울 행정동, 공개 자료
{
    month = people.Month, source = AreaPeople.SourceLine, url = AreaPeople.SourceUrl,
    dongs = people.Dongs.Select(d => new { c = d.Code, res = d.Residents, wd = d.Weekday, we = d.Weekend }),
}));
app.MapGet("/map/state", async (HttpContext http, RegionMap map) => Results.Json(await MapState(http, map, WishKey(http, false))));
app.MapPost("/map/wish", async (HttpContext http, RegionMap map, IFormCollection form) =>
{
    var key = WishKey(http, true);
    var error = await map.AddAsync(key, form["prov"], form["gu"], form["band"], form["times"].Where(t => t is not null).Select(t => t!), form["current"]);
    return Results.Json(new { error, state = await MapState(http, map, key) });
});
app.MapPost("/map/wish/remove", async (HttpContext http, RegionMap map, IFormCollection form) =>
{
    var key = WishKey(http, false);
    if (long.TryParse(form["id"], out var id)) await map.RemoveAsync(key, id);
    return Results.Json(new { error = (string?)null, state = await MapState(http, map, key) });
});

app.MapPost("/account/logout", async (HttpContext http, IFormCollection form) =>
{
    await http.SignOutAsync();
    return Results.Redirect("/login");
});

app.MapRazorComponents<App>();
app.Run();

public partial class Program;
