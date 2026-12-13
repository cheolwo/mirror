using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;

namespace Hongdal.Branch.Infrastructure;

// EnsureCreated는 이미 있는 DB에 새 표를 만들지 않는다(마이그레이션은 운영 DB를 정한 뒤).
// 그사이 새로 생긴 표만, EF가 만드는 것과 같은 꼴로 「없으면 만들기」 한다.
public static class SchemaAdd
{
    public static readonly string[] NewTables = ["region_wish", "boss_application", "supply_request", "check_submission", "rider_application", "rider_application_alert", "weekly_settlement_detail"];

    public static void EnsureNewTables(BranchDbContext db)
    {
        var script = db.Database.GenerateCreateScript();
        foreach (var raw in script.Split(';'))
        {
            var sql = raw.Trim();
            if (sql.Length == 0) continue;
            var t = Regex.Match(sql, "^CREATE TABLE \"([a-z_]+)\"");
            var i = Regex.Match(sql, "^CREATE (UNIQUE )?INDEX \"[^\"]+\" ON \"([a-z_]+)\"");
            if (t.Success && NewTables.Contains(t.Groups[1].Value))
                db.Database.ExecuteSqlRaw(sql.Replace("CREATE TABLE ", "CREATE TABLE IF NOT EXISTS "));
            else if (i.Success && NewTables.Contains(i.Groups[2].Value))
                db.Database.ExecuteSqlRaw(Regex.Replace(sql, "^CREATE (UNIQUE )?INDEX ", m => m.Value + "IF NOT EXISTS "));
        }
    }
}
