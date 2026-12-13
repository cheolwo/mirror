using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Hongdal.Branch.Domain;
using Microsoft.EntityFrameworkCore;

namespace Hongdal.Branch.Infrastructure;

// 배달 기록 올리기(12-02) — 배민 협력사에서 받은 엑셀 · CSV를 올리면 「어느 열이 무엇인지」만 맞춰 배달 기록으로 넣는다.
// 실제 파일 양식을 아직 몰라서 열 이름으로 짐작 → 지사장이 고침 → 미리 보기 → 올리기. 지난번 열 맞춤은 지사에 기억.
// 손님 주소 · 전화 · 메뉴 열은 읽지 않는다(고를 수도 없음). 올린 원본은 미리 보기 동안만 암호화해 두고 올리면 지움.
public enum RiderKey { BaeminId = 1, Name = 2 }

public sealed record ImportMapping(int RiderCol, RiderKey Key, int TimeCol, int FeeCol, int StoreCol = -1, int StatusCol = -1, int CountCol = -1, int ExternalCol = -1)
{
    public bool Valid(int columns) => RiderCol >= 0 && TimeCol >= 0 && FeeCol >= 0 && new[] { RiderCol, TimeCol, FeeCol, StoreCol, StatusCol, CountCol, ExternalCol }.All(c => c < columns);
}

public static class TableReader
{
    static TableReader() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    // 첫 줄 = 열 이름(위쪽 빈 줄 · 제목 줄은 건너뜀: 칸이 가장 많이 찬 처음 줄을 머리로)
    public static (string[] Header, List<string[]> Rows) Read(byte[] bytes, string fileName)
    {
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        var all = ext is ".xlsx" or ".xls" ? ReadExcel(bytes) : ReadCsv(bytes);
        all = all.Where(r => r.Any(c => !string.IsNullOrWhiteSpace(c))).ToList();
        if (all.Count == 0) throw new InvalidOperationException("파일에 내용이 없어요.");
        var width = all.Max(r => r.Length);
        var headerAt = all.FindIndex(r => r.Count(c => !string.IsNullOrWhiteSpace(c)) >= Math.Max(2, width - 1));
        if (headerAt < 0) headerAt = 0;
        var header = Pad(all[headerAt], width).Select(h => h.Trim()).ToArray();
        return (header, all.Skip(headerAt + 1).Select(r => Pad(r, width)).ToList());
    }

    private static string[] Pad(string[] r, int w) => r.Length >= w ? r : r.Concat(Enumerable.Repeat("", w - r.Length)).ToArray();

    private static List<string[]> ReadExcel(byte[] bytes)
    {
        using var ms = new MemoryStream(bytes);
        using var reader = ExcelDataReader.ExcelReaderFactory.CreateReader(ms);
        var rows = new List<string[]>();
        while (reader.Read())
        {
            var cells = new string[reader.FieldCount];
            for (var i = 0; i < reader.FieldCount; i++)
                cells[i] = reader.GetValue(i) switch
                {
                    null => "",
                    DateTime d => d.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                    double n => n.ToString(CultureInfo.InvariantCulture),
                    var v => v.ToString() ?? ""
                };
            rows.Add(cells);
        }
        return rows;
    }

    private static List<string[]> ReadCsv(byte[] bytes)
    {
        // UTF-8(BOM 포함)로 읽어 보고 깨지면 한국 엑셀 기본(CP949)
        string text;
        try { text = new UTF8Encoding(false, true).GetString(bytes); }
        catch (DecoderFallbackException) { text = Encoding.GetEncoding(949).GetString(bytes); }
        text = text.TrimStart('﻿');
        var firstLine = text.Split('\n')[0];
        var sep = firstLine.Count(c => c == '\t') > firstLine.Count(c => c == ',') ? '\t' : ',';
        var rows = new List<string[]>(); var cur = new List<string>(); var cell = new StringBuilder(); var quoted = false;
        for (var i = 0; i < text.Length; i++)
        {
            var ch = text[i];
            if (quoted)
            {
                if (ch == '"' && i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
                else if (ch == '"') quoted = false;
                else cell.Append(ch);
            }
            else if (ch == '"') quoted = true;
            else if (ch == sep) { cur.Add(cell.ToString()); cell.Clear(); }
            else if (ch == '\n') { cur.Add(cell.ToString().TrimEnd('\r')); cell.Clear(); rows.Add(cur.ToArray()); cur.Clear(); }
            else cell.Append(ch);
        }
        if (cell.Length > 0 || cur.Count > 0) { cur.Add(cell.ToString().TrimEnd('\r')); rows.Add(cur.ToArray()); }
        return rows;
    }

    // 손님 정보로 보이는 열 — 미리 보기에도 가림
    public static bool IsCustomerColumn(string header) =>
        Regex.IsMatch(header.Replace(" ", ""), "고객|손님|주소|연락처|전화|휴대|메뉴|요청|주문내용");

    public static List<string[]> MaskSample(string[] header, IEnumerable<string[]> rows) =>
        rows.Select(r => r.Select((c, i) => i < header.Length && IsCustomerColumn(header[i]) && c.Length > 0 ? "(가림)" : c).ToArray()).ToList();

    // 열 이름으로 짐작
    public static ImportMapping Guess(string[] header)
    {
        int Find(params string[] words) => Array.FindIndex(header, h => words.Any(w => h.Replace(" ", "").Contains(w, StringComparison.OrdinalIgnoreCase)));
        var idCol = Find("커넥트", "라이더ID", "라이더아이디", "아이디", "ID");
        var nameCol = Find("라이더명", "라이더이름", "기사명", "이름", "성명");
        var useId = idCol >= 0;
        return new ImportMapping(
            useId ? idCol : nameCol, useId ? RiderKey.BaeminId : RiderKey.Name,
            Find("완료일시", "완료시각", "배달완료", "완료", "일시", "시각", "날짜", "일자"),
            Find("배달료", "배달수수료", "수수료", "지급액", "금액"),
            Find("가게", "상호", "매장", "가맹점"),
            Find("상태", "구분"),
            Find("건수", "배달수"),
            Find("주문번호", "배달번호", "주문ID", "배달ID"));
    }

    public static DateTime? ParseKst(string raw)
    {
        var s = raw.Trim();
        if (s.Length == 0) return null;
        if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var oa) && oa is > 30000 and < 80000) return DateTime.FromOADate(oa);
        s = Regex.Replace(s, @"^(\d{4})[./](\d{1,2})[./](\d{1,2})\.?", "$1-$2-$3");
        string[] formats = ["yyyy-M-d H:mm:ss", "yyyy-M-d H:mm", "yyyy-M-d", "yyyyMMddHHmmss", "yyyyMMdd"];
        if (DateTime.TryParseExact(s, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)) return d.TimeOfDay == TimeSpan.Zero && s.Length <= 10 ? d.AddHours(12) : d;
        if (DateTime.TryParse(s, new CultureInfo("ko-KR"), DateTimeStyles.None, out d)) return d;
        return null;
    }

    public static int? ParseWon(string raw)
    {
        var digits = Regex.Replace(raw, @"[^\d\-]", "");
        return int.TryParse(digits, out var n) ? n : null;
    }
}

public sealed class DeliveryImporter(BranchDbContext db, FieldProtector protector, UploadStore store, TimeProvider clock)
{
    public const int MaxBytes = 10 * 1024 * 1024;
    private DateTime NowUtc => clock.GetUtcNow().UtcDateTime;

    public sealed record Staged(string Token, string FileName, string[] Header, List<string[]> Sample, int Rows, ImportMapping Mapping, DateTime? AlreadyAtUtc);
    public sealed record RiderLine(int RiderId, string Label, int Count, int FeeKrw);
    public sealed record Plan(int Rows, int Ready, int Duplicates, List<RiderLine> Riders, List<(string Key, int Rows)> Unmatched, List<(int Line, string Why)> Bad, DateTime? FromKst, DateTime? ToKst, int FeeKrw);

    private string PathOf(string token) => System.IO.Path.Combine(store.Directory, $"import-{token}.bin");
    private static string Hash(byte[] b) => Convert.ToHexString(SHA256.HashData(b));

    public async Task<Staged> StageAsync(Actor actor, int branchId, string fileName, byte[] bytes)
    {
        actor.EnsureCanManageBranch(branchId);
        if (bytes.Length == 0 || bytes.Length > MaxBytes) throw new InvalidOperationException("파일이 비었거나 너무 커요(10MB까지).");
        var ext = System.IO.Path.GetExtension(fileName).ToLowerInvariant();
        if (ext is not (".xlsx" or ".xls" or ".csv" or ".txt")) throw new InvalidOperationException("엑셀(.xlsx · .xls)이나 CSV만 올릴 수 있어요.");
        (string[] header, List<string[]> rows) table;
        try { table = TableReader.Read(bytes, fileName); }
        catch (Exception e) when (e is not InvalidOperationException) { throw new InvalidOperationException("파일을 읽지 못했어요. 엑셀에서 다시 저장해 올려 주세요."); }
        var token = Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(store.Directory);
        await File.WriteAllBytesAsync(PathOf(token), protector.ProtectBytes("delivery.import", bytes));
        await File.WriteAllTextAsync(PathOf(token) + ".name", fileName);
        var hash = Hash(bytes);
        var already = await db.DeliveryImports.Where(i => i.BranchId == branchId && i.FileHash == hash && i.UndoneAtUtc == null).Select(i => (DateTime?)i.AtUtc).FirstOrDefaultAsync();
        var branch = await db.Branches.FirstAsync(b => b.Id == branchId);
        var mapping = TableReader.Guess(table.header);
        if (branch.ImportMappingJson is { } json && JsonSerializer.Deserialize<SavedMapping>(json) is { } saved && saved.Header.SequenceEqual(table.header))
            mapping = saved.Mapping;   // 지난번과 같은 양식이면 그때 맞춘 그대로
        return new Staged(token, fileName, table.header, TableReader.MaskSample(table.header, table.rows.Take(5)), table.rows.Count, mapping, already);
    }

    // 미리 보기 뒤 다시 그릴 때 — 이미 올린 파일의 열 이름 · 앞 다섯 줄
    public async Task<Staged> PeekAsync(Actor actor, int branchId, string token, ImportMapping mapping)
    {
        actor.EnsureCanManageBranch(branchId);
        var (fileName, bytes) = await LoadAsync(token);
        var (header, rows) = TableReader.Read(bytes, fileName);
        return new Staged(token, fileName, header, TableReader.MaskSample(header, rows.Take(5)), rows.Count, mapping, null);
    }

    private sealed record SavedMapping(string[] Header, ImportMapping Mapping);

    private async Task<(string FileName, byte[] Bytes)> LoadAsync(string token)
    {
        if (!Regex.IsMatch(token, "^[0-9a-f]{32}$")) throw new InvalidOperationException("올린 파일을 찾지 못했어요. 다시 올려 주세요.");
        var path = PathOf(token);
        if (!File.Exists(path)) throw new InvalidOperationException("올린 파일을 찾지 못했어요. 다시 올려 주세요.");
        return (await File.ReadAllTextAsync(path + ".name"), protector.UnprotectBytes("delivery.import", await File.ReadAllBytesAsync(path)));
    }

    private sealed record Row(int Line, int RiderId, DateTime Utc, int FeeKrw, string? Store, DeliveryStatus Status, string? External);

    private static DeliveryStatus? ReadStatus(string value) => Regex.Replace(value, @"\s", "").ToLowerInvariant() switch
    {
        "완료" or "배달완료" or "전달완료" or "배송완료" or "completed" or "delivered" => DeliveryStatus.Completed,
        "취소" or "배달취소" or "전달취소" or "배송취소" or "주문취소" or "배차취소" or "취소완료" or "배달취소완료" or "주문취소완료" or "cancelled" or "canceled" => DeliveryStatus.Canceled,
        _ => null
    };

    private async Task<(Plan Plan, List<Row> Ready, string Hash, string FileName, string[] Header)> BuildAsync(Actor actor, int branchId, string token, ImportMapping m)
    {
        actor.EnsureCanManageBranch(branchId);
        var (fileName, bytes) = await LoadAsync(token);
        var (header, rows) = TableReader.Read(bytes, fileName);
        if (!m.Valid(header.Length)) throw new InvalidOperationException("기사 · 완료 시각 · 배달료 열은 꼭 골라 주세요.");
        if (new[] { m.RiderCol, m.TimeCol, m.FeeCol, m.StoreCol, m.StatusCol, m.CountCol, m.ExternalCol }.Any(c => c >= 0 && TableReader.IsCustomerColumn(header[c])))
            throw new InvalidOperationException("손님 정보 열(주소 · 전화 · 메뉴)은 고를 수 없어요.");

        // 이 지사 기사님(지금 소속 · 원래 소속) — 아이디나 실명으로 찾기
        var memberIds = await db.Memberships.Where(x => x.BranchId == branchId).Select(x => x.RiderId).Distinct().ToListAsync();
        var riders = await db.Riders.Where(r => memberIds.Contains(r.Id) || r.HomeBranchId == branchId).ToListAsync();
        string Norm(string s) => Regex.Replace(s, @"\s", "").ToLowerInvariant();
        var byKey = new Dictionary<string, Rider>();
        foreach (var r in riders)
        {
            var key = m.Key == RiderKey.BaeminId ? r.BaeminConnectId : protector.Unprotect("rider.name", r.NameProtected);
            if (!string.IsNullOrWhiteSpace(key)) byKey.TryAdd(Norm(key), r);
        }

        var ready = new List<Row>(); var bad = new List<(int, string)>(); var unmatched = new Dictionary<string, int>(); var line = 1;
        foreach (var cells in rows)
        {
            line++;
            var who = cells[m.RiderCol].Trim();
            if (who.Length == 0) { bad.Add((line, "기사 칸이 비었어요")); continue; }
            if (!byKey.TryGetValue(Norm(who), out var rider)) { unmatched[who] = unmatched.GetValueOrDefault(who) + 1; continue; }
            if (TableReader.ParseKst(cells[m.TimeCol]) is not { } kst) { bad.Add((line, $"시각을 못 읽음: {cells[m.TimeCol]}")); continue; }
            if (TableReader.ParseWon(cells[m.FeeCol]) is not { } fee || fee < 0 || fee > 10_000_000) { bad.Add((line, $"배달료를 못 읽음: {cells[m.FeeCol]}")); continue; }
            // 상태 열을 생략한 파일은 이미 완료 건으로 선별된 합계 또는 목록이다.
            var status = m.StatusCol < 0 ? DeliveryStatus.Completed : ReadStatus(cells[m.StatusCol]);
            if (status is null) { bad.Add((line, "완료나 취소를 확인할 수 없는 상태라 건너뛰었어요.")); continue; }
            var store = m.StoreCol >= 0 && cells[m.StoreCol].Trim() is { Length: > 0 } st ? st[..Math.Min(st.Length, 60)] : null;
            var ext = m.ExternalCol >= 0 && cells[m.ExternalCol].Trim() is { Length: > 0 } ex ? ex[..Math.Min(ex.Length, 60)] : null;
            var count = m.CountCol >= 0 ? TableReader.ParseWon(cells[m.CountCol]) ?? 1 : 1;
            if (count is < 1 or > 500) { bad.Add((line, $"건수를 못 읽음: {cells[m.CountCol]}")); continue; }
            var utc = Kst.ToUtc(kst);
            // 합계 줄(건수 > 1)은 건마다 나눠 넣음 — 나머지 원은 첫 건에
            for (var k = 0; k < count; k++)
                ready.Add(new Row(line, rider.Id, utc.AddSeconds(k), fee / count + (k == 0 ? fee % count : 0), store, status.Value, ext is null ? null : count > 1 ? $"{ext}#{k + 1}" : ext));
        }

        // 겹침: 배달 번호가 있으면 번호로, 없으면 (기사 · 시각 · 배달료)가 같은 기록
        var fromUtc = ready.Count == 0 ? (DateTime?)null : ready.Min(r => r.Utc);
        var toUtc = ready.Count == 0 ? (DateTime?)null : ready.Max(r => r.Utc);
        var dup = 0;
        if (ready.Count > 0)
        {
            var existing = await db.Deliveries.Where(d => d.BranchId == branchId && d.CompletedAtUtc >= fromUtc && d.CompletedAtUtc <= toUtc)
                .Select(d => new { d.RiderId, d.CompletedAtUtc, d.FeeKrw, d.ExternalKey }).ToListAsync();
            var keys = existing.Where(e => e.ExternalKey != null).Select(e => e.ExternalKey!).ToHashSet();
            var triples = existing.Select(e => (e.RiderId, e.CompletedAtUtc, e.FeeKrw)).ToHashSet();
            var seen = new HashSet<string>();
            var kept = new List<Row>();
            foreach (var r in ready)
            {
                var isDup = r.External is { } x ? keys.Contains(x) || !seen.Add(x) : triples.Contains((r.RiderId, r.Utc, r.FeeKrw));
                if (isDup) dup++; else kept.Add(r);
            }
            ready = kept;
        }

        var labels = riders.ToDictionary(r => r.Id, r => r.Nickname is { } n ? $"{n} ({r.DisplayName})" : r.DisplayName);
        var perRider = ready.Where(r => r.Status == DeliveryStatus.Completed).GroupBy(r => r.RiderId)
            .Select(g => new RiderLine(g.Key, labels[g.Key], g.Count(), g.Sum(x => x.FeeKrw))).OrderByDescending(x => x.Count).ToList();
        var plan = new Plan(rows.Count, ready.Count, dup, perRider, unmatched.Select(kv => (kv.Key, kv.Value)).OrderByDescending(x => x.Value).ToList(),
            bad.Take(20).ToList(), fromUtc is { } f ? Kst.ToKst(f) : null, toUtc is { } t ? Kst.ToKst(t) : null, ready.Where(r => r.Status == DeliveryStatus.Completed).Sum(r => r.FeeKrw));
        return (plan, ready, Hash(bytes), fileName, header);
    }

    public async Task<Plan> PreviewAsync(Actor actor, int branchId, string token, ImportMapping m) => (await BuildAsync(actor, branchId, token, m)).Plan;

    public async Task<DeliveryImport> CommitAsync(Actor actor, int branchId, string token, ImportMapping m)
    {
        var (plan, ready, hash, fileName, header) = await BuildAsync(actor, branchId, token, m);
        if (ready.Count == 0) throw new InvalidOperationException("넣을 배달 기록이 없어요. 미리 보기에서 상태와 제외된 줄을 확인해 주세요.");
        var imp = new DeliveryImport { BranchId = branchId, FileName = fileName.Length > 120 ? fileName[..120] : fileName, FileHash = hash, Rows = plan.Rows, Added = ready.Count,
            Skipped = plan.Rows - ready.Select(r => r.Line).Distinct().Count(), FromUtc = ready.Min(r => r.Utc), ToUtc = ready.Max(r => r.Utc), ByUserId = actor.UserId, AtUtc = NowUtc };
        db.DeliveryImports.Add(imp);
        await db.SaveChangesAsync();
        foreach (var r in ready)
            db.Deliveries.Add(new Delivery { BranchId = branchId, RiderId = r.RiderId, CompletedAtUtc = r.Utc, FeeKrw = r.FeeKrw, StoreName = r.Store, Status = r.Status, Source = "import", ImportId = imp.Id, ExternalKey = r.External });
        var branch = await db.Branches.FirstAsync(b => b.Id == branchId);
        branch.ImportMappingJson = JsonSerializer.Serialize(new SavedMapping(header, m));
        db.AuditLogs.Add(new AuditLog { ActorUserId = actor.UserId, Action = "delivery.import", Target = $"import:{imp.Id}", BranchId = branchId, AtUtc = NowUtc });
        await db.SaveChangesAsync();
        TryDelete(token);
        return imp;
    }

    public void Discard(string token) { if (Regex.IsMatch(token, "^[0-9a-f]{32}$")) TryDelete(token); }

    private void TryDelete(string token)
    {
        try { File.Delete(PathOf(token)); File.Delete(PathOf(token) + ".name"); } catch (IOException) { }
    }

    public async Task<List<DeliveryImport>> ImportsAsync(Actor actor, int branchId)
    {
        actor.EnsureCanManageBranch(branchId);
        return await db.DeliveryImports.Where(i => i.BranchId == branchId).OrderByDescending(i => i.Id).Take(20).ToListAsync();
    }

    // 되돌리기 — 그 주 정산을 이미 승인했으면 막음(돈이 나간 셈이라)
    public async Task<int> UndoAsync(Actor actor, long importId)
    {
        var imp = await db.DeliveryImports.FirstOrDefaultAsync(i => i.Id == importId) ?? throw new InvalidOperationException("없는 기록이에요.");
        actor.EnsureCanManageBranch(imp.BranchId);
        if (imp.UndoneAtUtc is not null) return 0;
        if (imp.FromUtc is { } f && imp.ToUtc is { } t)
        {
            var from = MissionWeek.StartUtc(f); var to = MissionWeek.StartUtc(t);
            var locked = await db.Settlements.AnyAsync(s => s.BranchId == imp.BranchId && s.WeekStartUtc >= from && s.WeekStartUtc <= to && s.Status != SettlementStatus.Draft);
            if (locked) throw new InvalidOperationException("이 기록이 들어간 주의 정산을 이미 승인해서 되돌릴 수 없어요.");
        }
        var rows = await db.Deliveries.Where(d => d.ImportId == importId).ToListAsync();
        db.Deliveries.RemoveRange(rows);
        imp.UndoneAtUtc = NowUtc;
        db.AuditLogs.Add(new AuditLog { ActorUserId = actor.UserId, Action = "delivery.import.undo", Target = $"import:{imp.Id}", BranchId = imp.BranchId, AtUtc = NowUtc });
        await db.SaveChangesAsync();
        return rows.Count;
    }
}
