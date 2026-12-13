namespace Hongdal.Branch.Domain;

// 기사님 신청(12-05 사용자): 지사를 열기 전에 함께 탈 기사님을 먼저 모은다. 가입(서류 · 계좌)은 협력사 계약 뒤 따로 안내.
// 이름 · 휴대폰은 암호화해서 두고, 대표와 그 동네 지사장만 풀어 본다.
public enum ApplyStatus { New = 0, Talking = 1, Invited = 2, Declined = 3 }

public sealed class RiderApplication
{
    public long Id { get; set; }
    public string ClientKey { get; set; } = "";       // 같은 브라우저가 이어서 고치기(무작위 쿠키)
    public ApplyStatus Status { get; set; }
    public string? NameProtected { get; set; }
    public string? PhoneProtected { get; set; }
    public string? PhoneLast4 { get; set; }
    public string ProvinceCode { get; set; } = "11";
    public string? District { get; set; }             // 구(서울) 또는 시 · 군 이름
    public string WeeklyBand { get; set; } = "";      // 100건 아래 · 100~200건 · 200건 넘게
    public string Current { get; set; } = "";         // 지금 배달: 배민커넥트 · 다른 협력사 · 처음
    public string Times { get; set; } = "";           // 선택 응답(쉼표): 요일:시간대, varies, 기존 시간대 이름
    public string Vehicle { get; set; } = "";         // 탈 것
    public string StartWhen { get; set; } = "";       // 언제부터
    public string? Note { get; set; }                 // 하고 싶은 말(300자)
    public string? OwnerMemo { get; set; }            // 대표 · 지사장 메모(신청한 분은 못 봄)
    public DateTime PrivacyAgreedAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public RiderApplicationAlert? Alert { get; set; }
}
