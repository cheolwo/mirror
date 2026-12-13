namespace Hongdal.Branch.Infrastructure;

public static class RiderAvailability
{
    public const string Varies = "varies";

    public static readonly (string Key, string Label)[] Days =
    [
        ("mon", "월"), ("tue", "화"), ("wed", "수"), ("thu", "목"),
        ("fri", "금"), ("sat", "토"), ("sun", "일")
    ];

    public static readonly (string Key, string Label, string? MapLabel)[] Slots =
    [
        ("morning-lunch-peak", "아침·점심 피크", "점심"),
        ("afternoon-off-peak", "오후 논피크", null),
        ("dinner-peak", "저녁 피크", "저녁"),
        ("late-off-peak", "심야 논피크", "심야")
    ];

    // 예전 응답을 새 슬롯에 넣으면 기사님이 선택했던 범위가 달라진다.
    private static readonly (string Key, string Label, string? MapLabel)[] PriorSlots =
    [
        ("morning", "오전 06:00~11:00", null),
        ("lunch", "점심 11:00~14:00", "점심"),
        ("afternoon", "오후 14:00~17:00", null),
        ("dinner", "저녁 17:00~21:00", "저녁"),
        ("overnight", "밤·심야 21:00~다음 날 06:00", "심야")
    ];

    public static string Key(string day, string slot) => $"{day}:{slot}";

    public static string[] Normalize(IEnumerable<string> values)
    {
        var selected = values.ToHashSet(StringComparer.Ordinal);
        var weekly = Days.SelectMany(day => Slots.Concat(PriorSlots).Select(slot => Key(day.Key, slot.Key)));
        return weekly.Append(Varies).Concat(RegionMap.TimeSlots).Where(selected.Contains).ToArray();
    }

    public static IEnumerable<string> Describe(string[] values)
    {
        foreach (var day in Days)
        {
            var slots = Slots.Where(slot => values.Contains(Key(day.Key, slot.Key))).Select(slot => slot.Label);
            var label = string.Join("·", slots);
            if (label.Length > 0) yield return $"{day.Label} {label}";
        }

        if (values.Contains(Varies)) yield return "매주 달라요";
        var prior = PreviousChoices(values).Select(choice => choice.Label).ToArray();
        if (prior.Length > 0) yield return $"이전 응답 ({string.Join(", ", prior)})";
    }

    public static IEnumerable<(string Key, string Label)> PreviousChoices(string[] values)
    {
        foreach (var day in Days)
        {
            foreach (var slot in PriorSlots)
            {
                var key = Key(day.Key, slot.Key);
                if (values.Contains(key)) yield return (key, $"{day.Label} {slot.Label}");
            }
        }
        foreach (var legacy in RegionMap.TimeSlots.Where(values.Contains)) yield return (legacy, legacy);
    }

    public static IEnumerable<string> ForRegionMap(string[] values)
    {
        foreach (var legacy in RegionMap.TimeSlots.Where(values.Contains)) yield return legacy;
        var slots = Slots.Concat(PriorSlots).ToArray();
        foreach (var day in Days)
        {
            foreach (var slot in slots)
            {
                if (slot.MapLabel is not null && values.Contains(Key(day.Key, slot.Key))) yield return slot.MapLabel;
            }
        }
        if (slots.Any(slot => values.Contains(Key("sat", slot.Key)) || values.Contains(Key("sun", slot.Key))))
            yield return "주말";
    }
}
