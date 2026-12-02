using System.Text.Json;
using System.Text.Json.Serialization;

namespace Hongdal.Branch.Infrastructure;

// 시간대별 동네 사람 수(생활인구) — 기사님이 어디서 · 몇 시에 배달하면 유리한지 가늠하라고 (사용자 12-01 12:36).
//  자료: 서울시 열린데이터광장 「행정동 단위 서울 생활인구(내국인)」 OA-14991(KT 통신 자료 기반 추정), 한 달 평일 · 주말 시각별 평균.
//  게임(홍달 Unity)의 hongdal-data-floating.json과 같은 파일을 그대로 쓴다. 서울 밖(구리 등)은 자료 없음.
//  생활인구는 「그 시각 그 동에 머문 사람 수」이지 주문 수가 아니다 — 화면에 그대로 적는다.
public sealed class AreaPeople
{
    public sealed class Dong
    {
        [JsonPropertyName("code")] public string Code { get; set; } = "";
        [JsonPropertyName("name")] public string Name { get; set; } = "";
        [JsonPropertyName("gu")] public string Gu { get; set; } = "";
        [JsonPropertyName("res")] public int Residents { get; set; }
        [JsonPropertyName("wd")] public int[] Weekday { get; set; } = [];
        [JsonPropertyName("we")] public int[] Weekend { get; set; } = [];
        public int[] Of(bool weekend) => weekend ? Weekend : Weekday;
    }

    private sealed class Pack
    {
        [JsonPropertyName("month")] public string Month { get; set; } = "";
        [JsonPropertyName("source")] public string Source { get; set; } = "";
        [JsonPropertyName("dongs")] public List<Dong> Dongs { get; set; } = [];
    }

    public string Month { get; }
    public string Source { get; }
    public IReadOnlyList<Dong> Dongs { get; }
    public const string SourceLine = "서울시 열린데이터광장 · 행정동 단위 서울 생활인구(내국인) OA-14991 · KT 통신 자료 기반 추정";
    public const string SourceUrl = "https://data.seoul.go.kr/dataList/OA-14991/S/1/datasetView.do";

    private AreaPeople(string month, string source, List<Dong> dongs)
    {
        Month = month;
        Source = source;
        Dongs = dongs.Where(d => d.Weekday.Length == 24 && d.Weekend.Length == 24).ToList();
    }

    public static AreaPeople Empty { get; } = new("", "", []);

    public static AreaPeople Load(string path)
    {
        if (!File.Exists(path)) return Empty;
        using var stream = File.OpenRead(path);
        var pack = JsonSerializer.Deserialize<Pack>(stream) ?? new Pack();
        return new AreaPeople(pack.Month, pack.Source, pack.Dongs);
    }

    public sealed record Row(Dong Dong, int People, double VsResidents, int Rank, int Peak, int PeakHour);

    // 그 구들의 동을 그 시각 사람 수 차례로. VsResidents = 그 시각 사람 수 ÷ 주민등록 인구(1보다 크면 사람이 몰려드는 동).
    public List<Row> At(IEnumerable<string> gus, bool weekend, int hour)
    {
        var set = gus.Select(g => g.Trim()).Where(g => g.Length > 0).ToHashSet();
        hour = Math.Clamp(hour, 0, 23);
        return Dongs.Where(d => set.Contains(d.Gu))
            .Select(d =>
            {
                var series = d.Of(weekend);
                var peak = series.Max();
                return (d, people: series[hour], vs: d.Residents > 0 ? series[hour] / (double)d.Residents : 0, peak, peakHour: Array.IndexOf(series, peak));
            })
            .OrderByDescending(x => x.people)
            .Select((x, i) => new Row(x.d, x.people, x.vs, i + 1, x.peak, x.peakHour))
            .ToList();
    }

    // 그 구들을 합친 시각별 사람 수
    public int[] Total(IEnumerable<string> gus, bool weekend)
    {
        var set = gus.Select(g => g.Trim()).ToHashSet();
        var total = new int[24];
        foreach (var d in Dongs.Where(d => set.Contains(d.Gu)))
            for (var h = 0; h < 24; h++) total[h] += d.Of(weekend)[h];
        return total;
    }
}
