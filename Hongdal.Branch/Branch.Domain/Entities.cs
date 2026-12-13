namespace Hongdal.Branch.Domain;

// 홍달 배달 지사 운영 — 자료 모양 (docs/AI/Handoffs/2026-12-01-Claude-설계-홍달지사웹.md 3절)
// 기사님은 직원이 아니라 각자 사장님(위탁). 출근 · 결근 · 제재 · 위치 칸은 두지 않는다.

public enum Role { Rider = 1, Manager = 2, Owner = 3 }
public enum BranchStatus { Preparing = 0, Open = 1 }
public enum IncomeType { NeedsCheck = 0, Withholding33 = 1, BusinessInvoice = 2 }
public enum ConsentKind { PersonalData = 1, UniqueId = 2, LiveShare = 3, GiftReceive = 4 }
public enum DeliveryStatus { Completed = 1, Canceled = 2 }
public enum GiftStatus { Approved = 1, Sent = 2, Failed = 3, Canceled = 4 }
public enum GiftRuleKind { DeliveredOnDay = 1, ThanksThisWeek = 2, StickerMonthly = 3 }
public enum StickerStatus { Pending = 1, Approved = 2, Rejected = 3 }
public enum LinkKind { YouTube = 1, Instagram = 2, TikTok = 3, KakaoChat = 4, Discord = 5, Other = 9 }   // Discord = 동네(지역)별 디스코드 방 — □ 내 동네에만, 공개 페이지엔 안 보임   // KakaoChat = 소속 기사님 단톡(오픈채팅) — 공개 페이지엔 안 보임
// 기사님 한 분의 흐름(사용자 12-01 18:53 「등록 → 정산 → 나가기까지 앱 하나로, 내 소속이어야만 로그인」)
public enum RiderState { Onboarding = 2, Active = 3, Left = 4 }
public enum ContactChannel { Meet = 1, Call = 2, Kakao = 3, Other = 9 }
public enum SettlementStatus { Draft = 1, Approved = 2, Exported = 3 }
public enum TransferStatus { Requested = 1, Done = 2, Canceled = 3 }
public enum CapitalKind { Deposit = 1, Withdraw = 2, TopUp = 3, Expense = 4 }   // 투입 · 회수 · 자부담(보너스 메우기) · 비용
public enum FeeKind { PerDelivery = 1, PercentOfStatement = 2 }
public enum Nationality { Korean = 1, Foreign = 2 }
// 협력사 의무 확인(배민커넥트비즈 운영 가이드 「협력사 사장님 의무사항」): 범죄경력 · 운전자격 효력 · 유상운송보험 · 외국인 체류자격
public enum ComplianceKind { CriminalRecord = 1, LicenseValidity = 2, PaidTransportInsurance = 3, ForeignStatus = 4 }

public sealed class Business
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public long StopLineKrw { get; set; }            // 지사 자본이 이 아래로 내려가면 증설 멈추고 다시 본다(사용자 12-01 「2천만 원」 기준 제안 1,000만)
    public long BufferPerSetKrw { get; set; } = 3_000_000;   // 세트 하나를 버티는 정산 완충금(1주치 배달료 가정)
    public decimal EmployerInsurancePercent { get; set; }     // 고용 · 산재 사업주 부담(배달료 대비 %, 확인 필요 — 노무사 확인 전엔 0 또는 추정)
}

// 지사 자본금 장부(대표만) — 대표가 넣고 뺀 현금, 보너스를 메운 자부담, 운영 비용.
public sealed class CapitalEntry
{
    public long Id { get; set; }
    public int BusinessId { get; set; } = 1;
    public int? BranchId { get; set; }
    public DateOnly OnDate { get; set; }
    public CapitalKind Kind { get; set; }
    public long AmountKrw { get; set; }              // 늘 양수, 방향은 Kind
    public string Memo { get; set; } = "";
    public string? WeekKey { get; set; }             // 지사 셈에서 옮긴 자부담이면 「branch:주시작」 — 두 번 넣지 않게
    public int CreatedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

// 지사 공지 — 기사님 화면 · 앱 첫 화면에 보인다. 카카오톡 단톡 자체는 API로 다룰 수 없어 공지는 앱에, 대화는 단톡 링크로.
public sealed class BranchNotice
{
    public long Id { get; set; }
    public int BranchId { get; set; }
    public string Title { get; set; } = "";
    public string Body { get; set; } = "";
    public bool Pinned { get; set; }
    public int CreatedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

public sealed class BranchOffice
{
    public int Id { get; set; }
    public int BusinessId { get; set; }
    public int Number { get; set; }                 // 1호 · 2호 …
    public string Name { get; set; } = "";          // 중랑
    public string Areas { get; set; } = "";         // 배민 권역 이름들(쉼표)
    public string Districts { get; set; } = "";     // 구 이름들(쉼표) — 시간대별 동네 사람 수를 고를 때
    public string? Phone { get; set; }              // 지사 번호(공개)
    public string? Intro { get; set; }              // 공개 페이지 한 줄
    public BranchStatus Status { get; set; }
    // 피크 응원(사용자 12-01): 디스코드 웹훅으로 10:55 · 16:55에 동네 방에 응원 한 줄. 웹훅 주소는 비밀값 → 암호화.
    public string? PeakWebhookProtected { get; set; }
    public bool PeakCheerOn { get; set; }
    public string? PeakLastSlot { get; set; }       // "2026-12-01-11" — 같은 시간에 두 번 안 보냄
    public string? ImportMappingJson { get; set; }
    public BranchGrade Grade { get; set; } = BranchGrade.Bronze;   // 배민커넥트비즈클럽 등급 — 스티커 커피 주기를 정함(12-02 10:27)  // 배달 기록 파일 열 맞춤(지난번 것) — 같은 양식이면 그대로 씀
}

public sealed class AppUser
{
    public int Id { get; set; }
    public string Login { get; set; } = "";
    public Role Role { get; set; }
    public int? BranchId { get; set; }              // 지사장
    public int? RiderId { get; set; }               // 기사
    public string DisplayName { get; set; } = "";
    public string? CodeHash { get; set; }           // 로그인 코드(지사장이 발급 · 한 번만 보여 줌) — pbkdf2 해시만 저장
    public DateTime? CodeIssuedAtUtc { get; set; }
    // 내 테마(사용자 12-01 22:39 「기사님 … 내 테마 같은 거 … 본인이 개인적으로 설정」) — 계정에 붙어 폰을 바꿔도 따라감
    public string Theme { get; set; } = "basic";     // basic(기본) · night(밤 운행 — 어둡게) · sun(햇빛 — 또렷하게)
    public bool BigText { get; set; }                // 글씨 크게
    public string TopColor { get; set; } = "navy";   // 윗줄 색: navy · red · green · purple
}

public sealed class Rider
{
    public int Id { get; set; }
    public string DisplayName { get; set; } = "";   // 기사 01
    public string? NameProtected { get; set; }      // 암호화
    public string? PhoneProtected { get; set; }     // 암호화(응원 선물 · 연락)
    public string? PhoneLast4 { get; set; }
    public IncomeType IncomeType { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public string? BaeminConnectId { get; set; }
    public int? HomeBranchId { get; set; }          // 원래 지사(등록한 지사) — 다른 지사에서 타다가 「바로 복귀」할 곳
    public RiderState State { get; set; } = RiderState.Active;
    public DateTime? JoinedAtUtc { get; set; }      // 운행 시작(소속 시작)
    public DateTime? LeaveRequestedAtUtc { get; set; }
    public DateTime? LeftAtUtc { get; set; }        // 소속 끝(이때부터 로그인 안 됨)
    public string? AccountProtected { get; set; }   // 「은행 · 계좌번호 · 예금주」 암호화 — 지급 파일 만들 때만 풂
    public string? AccountLast4 { get; set; }
    // 기사님이 앱에서 넣은 새 계좌 — 지사장이 확인해야 이체에 쓰임(남이 코드로 들어와 계좌를 바꾸는 사고 막기)
    public string? AccountPendingProtected { get; set; }
    public string? AccountPendingLast4 { get; set; }
    public DateTime? AccountPendingAtUtc { get; set; }
    public string? AccountPendingCheck { get; set; }   // 은행 예금주 조회 결과: "popbill" · "test"(이름 일치) · null(조회 안 함 — 지사장이 직접 확인)
    public PayCycle PayCycle { get; set; } = PayCycle.Weekly;
    // 단톡 · 디스코드에서 쓰는 이름(사용자 12-01 21:48) — 기사님이 앱에서 정함. 지사장 · 대표는 닉네임으로 실명 · 연락처 · 계좌를 확인.
    public string? Nickname { get; set; }
    public DateTime? NicknameChangedAtUtc { get; set; }
    // 지사장이 「단톡 · 디스코드에서 다른 이름을 쓰는 것 같아요」로 표시한 때 — 통제가 아니라 권고(사용자 12-01 21:49). 기사님이 「맞췄어요」 누르면 지워짐.
    public DateTime? NickMismatchAtUtc { get; set; }
    public string? NickMismatchWhere { get; set; }   // "단톡" · "디스코드" · "단톡 · 디스코드"
    // 외국인 라이더(2026-12-01 사용자 「외국인 라이더 또한 관리할 수 있도록」): 배민커넥트비즈 협력사 라이더는 F-2(거주) · F-5(영주) · F-6(결혼) 비자만.
    public Nationality Nationality { get; set; } = Nationality.Korean;
    public string? VisaType { get; set; }           // "F-2" · "F-5" · "F-6" …
    public DateOnly? StayUntil { get; set; }        // 체류기간 만료일(외국인등록증)
    public string? AlienRegNoProtected { get; set; }   // 외국인등록번호(암호화 · 원천세 신고용)
    public DateTime? BaeminForeignVerifiedAtUtc { get; set; }   // 배민커넥트 외국인 서류 「정상 등록 완료」 메일 받은 날
    public DateTime? BaeminIdSentAtUtc { get; set; }            // 배민커넥트비즈 사장님 채널로 외국인 등록 요청 · ID 전달한 날(+1영업일 뒤 운행)
}

// 의무 확인 기록 — 서류 원본(범죄경력회보서 등)은 보관하지 않고 「누가 언제 무엇을 확인했고 결과가 어땠는지」만 남긴다.
public sealed class RiderCompliance
{
    public long Id { get; set; }
    public int RiderId { get; set; }
    public int BranchId { get; set; }
    public ComplianceKind Kind { get; set; }
    public bool Passed { get; set; }
    public DateOnly CheckedOn { get; set; }
    public DateOnly? ValidUntil { get; set; }       // 보험 만기 · 체류 만료 등(있으면)
    public string? Note { get; set; }               // 예: 보험사 · 시간제보험(배민커넥트) · 조회처
    public int CheckedByUserId { get; set; }
}

// 기사님이 앱에서 올린 확인 서류(12-05 사용자 「라이더님이 확인하면 전산으로 바로바로」) — 분기마다 다시 확인하는 면허 효력 · 유상운송보험, 한 번 하는 범죄경력.
// 지사장이 보고 한 번 누르면 RiderCompliance 기록이 생기고 파일은 그 자리에서 지운다(확인한 날 · 결과만 남김).
public enum CheckSubmitStatus { Pending = 1, Confirmed = 2, Returned = 3, Failed = 4 }
public sealed class CheckSubmission
{
    public long Id { get; set; }
    public int RiderId { get; set; }
    public int BranchId { get; set; }
    public ComplianceKind Kind { get; set; }
    public CheckSubmitStatus Status { get; set; } = CheckSubmitStatus.Pending;
    public string? StoredName { get; set; }          // 암호화한 파일(확인하면 null)
    public string ContentType { get; set; } = "";
    public DateOnly? ValidUntil { get; set; }        // 보험 만기(기사님이 넣음)
    public string? Note { get; set; }                // 「시간제보험(배민커넥트)」 · 「개인 유상운송보험」
    public DateTime SubmittedAtUtc { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }
    public int? ReviewedByUserId { get; set; }
    public string? ReturnReason { get; set; }
}

// 기사 = 사람 하나, 소속 = 기간 줄. 옮기기는 화요일이 지나기 전 신청 → 수요일 06:00(미션 주 경계)에 바뀐다.
// 지사 옮기기(사용자 12-01 「이번 주 여기 동네에서 배달하고 싶다 → 일주일 단위로 이동, 별로면 원래 지사로 바로 복귀」).
//  옮기기: 화요일이 지나기 전 신청 → 다음 수요일 06:00. 복귀: 가능한 바로(지사장이 파트너센터 처리하는 대로).
//  배민 쪽은 협력사(DP)마다 라이더 등록이 따로라, 지사장이 파트너센터에서 계약 종료 · 등록을 해야 실제로 옮겨진다 → 「처리 완료」를 누르면 소속이 바뀜.
//  홍달 미션(주 100건)은 기사님 기준으로 홍달 지사 전체를 합쳐 센다 — 주 중간에 옮겨도 건수는 이어진다.
public sealed class TransferRequest
{
    public long Id { get; set; }
    public int RiderId { get; set; }
    public int FromBranchId { get; set; }
    public int ToBranchId { get; set; }
    public bool IsReturn { get; set; }
    public TransferStatus Status { get; set; } = TransferStatus.Requested;
    public DateTime RequestedAtUtc { get; set; }
    public DateTime EffectiveUtc { get; set; }       // 이때부터(옮기기) · 처리되는 대로(복귀 = 신청 시각)
    public DateTime? DoneAtUtc { get; set; }
    public int? DoneByUserId { get; set; }
}

public sealed class RiderMembership
{
    public int Id { get; set; }
    public int RiderId { get; set; }
    public int BranchId { get; set; }
    public DateTime FromUtc { get; set; }
    public DateTime? ToUtc { get; set; }
    public bool ActiveAt(DateTime utc) => FromUtc <= utc && (ToUtc is null || utc < ToUtc);
}

public sealed class RiderConsent
{
    public int Id { get; set; }
    public int RiderId { get; set; }
    public ConsentKind Kind { get; set; }
    public string Version { get; set; } = "";
    public DateTime AgreedAtUtc { get; set; }
    public DateTime? WithdrawnAtUtc { get; set; }
    public bool Active => WithdrawnAtUtc is null;
}

public sealed class Delivery
{
    public long Id { get; set; }
    public int BranchId { get; set; }
    public int RiderId { get; set; }
    public string Platform { get; set; } = "baemin";
    public DateTime CompletedAtUtc { get; set; }
    public string? StoreName { get; set; }          // 손님 주소 · 메뉴는 두지 않는다
    public int FeeKrw { get; set; }
    public DeliveryStatus Status { get; set; }
    public string Source { get; set; } = "seed";   // statement / observed / api / seed / import
    public long? ImportId { get; set; }             // 파일로 올린 배달(되돌리기용)
    public string? ExternalKey { get; set; }        // 배민 주문 · 배달 번호(있으면 겹침 막기)
}

// 배달 기록 파일 올리기 한 번(12-02 「할 수 있는 것부터」) — 배민 협력사 파일 양식이 오면 열만 맞추면 되게
public sealed class DeliveryImport
{
    public long Id { get; set; }
    public int BranchId { get; set; }
    public string FileName { get; set; } = "";
    public string FileHash { get; set; } = "";      // 같은 파일 두 번 막기
    public int Rows { get; set; }
    public int Added { get; set; }
    public int Skipped { get; set; }
    public DateTime? FromUtc { get; set; }
    public DateTime? ToUtc { get; set; }
    public int ByUserId { get; set; }
    public DateTime AtUtc { get; set; }
    public DateTime? UndoneAtUtc { get; set; }
}

public sealed class MissionRule
{
    public int Id { get; set; }
    public int Threshold { get; set; } = 100;
    public int BonusPerDeliveryKrw { get; set; } = 1_000;
    public int CapCompleted { get; set; }            // 0 = 상한 없음(사용자 12-01 14:26 「1천원은 무한으로」). 값을 넣으면 그 건수까지만 셈
    public DateTime EffectiveFromUtc { get; set; }
    public DateTime? EffectiveToUtc { get; set; }
}

// 지사 링크(유튜브 · 인스타그램 · 틱톡) — 기사 화면과 공개 지사 페이지에 보인다 (사용자 12-01 12:31)
public sealed class BranchLink
{
    public int Id { get; set; }
    public int BranchId { get; set; }
    public LinkKind Kind { get; set; }
    public string Url { get; set; } = "";
    public string Title { get; set; } = "";
    public int SortOrder { get; set; }
    public bool Visible { get; set; } = true;
}

// 응원 선물(커피 쏘기) — 대표가 달마다 지사 예산을 정하고, 지사장이 승인해야 보낸다 (설계 11절)
// 홍달 스티커 확인(12-02 10:13 「스티커를 붙이고 다니시는 분이랑 그렇지 않은 분 … 분별 … 커피 같은 것들을 주기적으로」)
// 기사님이 배달통 사진 한 장 → 지사장 확인 → 30일 동안 「스티커 기사님」. 사진은 확인하면 바로 지우고 기록만 남긴다.
public sealed class StickerCheck
{
    public long Id { get; set; }
    public int RiderId { get; set; }
    public int BranchId { get; set; }
    public StickerStatus Status { get; set; }
    public string? StoredName { get; set; }          // 암호화한 사진 파일(확인 뒤 null)
    public string ContentType { get; set; } = "";
    public DateTime SubmittedAtUtc { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }
    public int? ReviewedByUserId { get; set; }
    public DateTime? ValidUntilUtc { get; set; }     // 승인 + 30일
    public string? RejectReason { get; set; }
}

public sealed class GiftBudget
{
    public int Id { get; set; }
    public int BranchId { get; set; }
    public string Month { get; set; } = "";        // 2026-12
    public int AmountKrw { get; set; }
}

public sealed class GiftProduct
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public int PriceKrw { get; set; }
    public string? ProviderTemplateId { get; set; } // 선물하기 for Biz API 템플릿(가입 뒤)
    public bool Active { get; set; } = true;
}

// 주정산(수 06:00 ~ 다음 수 06:00) — 지사·기사·주차별 한 줄. 증빙을 대조한 항목은 Detail에 보존한다.
public sealed class WeeklySettlement
{
    public long Id { get; set; }
    public int BranchId { get; set; }
    public int RiderId { get; set; }
    public DateTime WeekStartUtc { get; set; }
    public int Deliveries { get; set; }
    public int DeliveryFeeKrw { get; set; }          // 배달료(정산서 A)
    public int MissionBonusKrw { get; set; }         // 홍달 미션 보너스(지사 부담)
    public int InsuranceKrw { get; set; }            // 기사 부담 보험료 합계. 배달 기록 초안에서는 미확인.
    public int WithholdingKrw { get; set; }          // 소득세와 지방소득세 합계. 배달 기록 초안에서는 계산값.
    public int PayKrw { get; set; }
    public SettlementStatus Status { get; set; } = SettlementStatus.Draft;
    public string Source { get; set; } = "deliveries";   // deliveries(시험 · 관찰) / statement(배민 정산서)
    public int? ApprovedByUserId { get; set; }
    public DateTime? ApprovedAtUtc { get; set; }
    public WeeklySettlementDetail? Detail { get; set; }
}

// 가입 신청(사용자 12-01 19:30 「회원가입을 단계별로, 중간에 나가도 입력이 남게, 보험 증권 확인, 배달할 지역 고르기」)
public enum JoinStatus { Draft = 1, Submitted = 2, Accepted = 3, Returned = 4 }
// 정산 방식(기사님이 고름). 일정산은 지사가 먼저 내 드리는 방식이라 시작 전 확인 필요 — 시작 전까지는 주정산으로 지급.
public enum PayCycle { Weekly = 1, Daily = 2 }
public enum JoinDocKind { Insurance = 1, License = 2, CriminalRecord = 3 }   // 3 = 범죄경력회보서 — 지사장이 「이상 없음」만 확인하고 바로 지운다(12-05 운영 가이드 「협력사 사장님 의무사항」 1번)
public enum InsuranceKind { None = 0, BaeminHourly = 1, OwnPaidTransport = 2 }

public sealed class JoinApplication
{
    public long Id { get; set; }
    public string TokenHash { get; set; } = "";      // 이 폰의 쿠키 열쇠(sha256) — 이어 쓰기
    public JoinStatus Status { get; set; } = JoinStatus.Draft;
    public int Step { get; set; } = 1;               // 다음에 할 단계(1~5)
    public DateTime PrivacyAgreedAtUtc { get; set; }
    public string? NameProtected { get; set; }
    public string? PhoneProtected { get; set; }
    public string? PhoneLast4 { get; set; }
    public int? BranchId { get; set; }               // 배달할 지역(홍달 지사)
    public string? OtherArea { get; set; }           // 목록에 없는 지역
    public string? BaeminConnectId { get; set; }
    public bool OwnMotorcycle { get; set; }
    public string Slots { get; set; } = "";          // 주로 탈 시간대(자유 · 강제 아님): lunch,afternoon,dinner,night
    public IncomeType IncomeType { get; set; } = IncomeType.Withholding33;
    public bool Foreign { get; set; }
    public string? VisaType { get; set; }
    public InsuranceKind Insurance { get; set; }
    public DateOnly? InsuranceUntil { get; set; }
    public bool GiftConsent { get; set; }
    public bool PrinciplesRead { get; set; }
    public string? ReturnNote { get; set; }
    public int? RiderId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public DateTime? SubmittedAtUtc { get; set; }
}

// 지사장 달력(사용자 12-01 21:18): 직접 넣은 할 일 · 끝낸 표시. 자동 할 일은 저장하지 않고 규칙으로 매번 만든다.
// 기사님 앱 알림(권고) — 종류(Key)마다 하나만 두고, 날마다 점검 때 다시 띄움(쌓이지 않게).
public sealed class RiderNotice
{
    public int Id { get; set; }
    public int RiderId { get; set; }
    public string Key { get; set; } = "";       // "nick:none" · "nick:changed" · "nick:mismatch"
    public string Title { get; set; } = "";
    public string Body { get; set; } = "";
    public string? Href { get; set; }
    public DateOnly Day { get; set; }           // 마지막으로 띄운 날(KST)
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? ReadAtUtc { get; set; }
}

public sealed class CalendarTask
{
    public long Id { get; set; }
    public int BranchId { get; set; }
    public DateOnly Day { get; set; }
    public string Title { get; set; } = "";
    public bool Done { get; set; }
    public int ByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
public sealed class CalendarDone           // 자동 할 일을 「끝냄」으로 표시한 것(키 = 날짜:규칙)
{
    public long Id { get; set; }
    public int BranchId { get; set; }
    public string Key { get; set; } = "";
    public int ByUserId { get; set; }
    public DateTime AtUtc { get; set; }
}

// 가입 때 올린 서류(보험 증권 등) — 암호화해 따로 두고, 지사장이 확인하면(운행 시작 · 돌려보냄) 지운다.
public sealed class JoinDocument
{
    public long Id { get; set; }
    public long ApplicationId { get; set; }
    public JoinDocKind Kind { get; set; }
    public string ContentType { get; set; } = "";
    public string StoredName { get; set; } = "";
    public int Bytes { get; set; }
    public DateTime UploadedAtUtc { get; set; }
}

// 기사님과의 소통 기록(사용자 12-01 19:02 「한 달에 한 번은 기사님 한 명 한 명이랑 소통」). 메모엔 건강 · 가족 같은 민감한 이야기는 적지 않는다.
public sealed class ContactLog
{
    public long Id { get; set; }
    public int BranchId { get; set; }
    public int RiderId { get; set; }
    public DateTime AtUtc { get; set; }
    public ContactChannel Channel { get; set; }
    public string Note { get; set; } = "";           // 짧게(120자) — 요청 · 불편 · 약속한 것
    public bool FollowUp { get; set; }               // 다음에 챙길 것 있음
    public int ByUserId { get; set; }
}

public sealed class GiftSend
{
    public long Id { get; set; }
    public int BranchId { get; set; }
    public int RiderId { get; set; }
    public int ProductId { get; set; }
    public string ProductName { get; set; } = "";
    public int PriceKrw { get; set; }
    public GiftRuleKind RuleKind { get; set; }
    public DateOnly RuleDate { get; set; }          // 그날 · 그 주 시작
    public string Reason { get; set; } = "";       // 비 오는 날 고맙습니다
    public string Month { get; set; } = "";
    public GiftStatus Status { get; set; }
    public int ApprovedByUserId { get; set; }
    public DateTime ApprovedAtUtc { get; set; }
    public DateTime? SentAtUtc { get; set; }
    public string? ProviderOrderId { get; set; }
    public string? Note { get; set; }
}

public sealed class AuditLog
{
    public long Id { get; set; }
    public DateTime AtUtc { get; set; }
    public int ActorUserId { get; set; }
    public string Action { get; set; } = "";
    public string Target { get; set; } = "";
    public int? BranchId { get; set; }
}

// 관리수수료(배민 → 지사) — 계약 전에는 대표가 넣은 예상값. 홍달 미션 보너스가 이보다 많아지면 안 된다 (사용자 12-01 13:08).
public sealed class BranchFeeRule
{
    public int Id { get; set; }
    public int BranchId { get; set; }
    public FeeKind Kind { get; set; } = FeeKind.PerDelivery;
    public int PerDeliveryKrw { get; set; }          // 건당 원
    public decimal Percent { get; set; }             // 정산서 금액의 %
    public bool Confirmed { get; set; }              // false = 계약 전 예상값(확인 필요)
    public int OwnerTopUpKrw { get; set; }
    public int GradeBonusKrw { get; set; }           // 배민커넥트비즈클럽 등급 보너스 관리비(건당, 브론즈 0) — 권역 단가 확인 전엔 가정
    public int WeeklyTargetOrders { get; set; }      // 세트 수 × 세트 물량(주). 0 = 목표 모름(깎지 않음)           // 대표가 주마다 더 낼 수 있는 돈(사용자 12-01 13:44 「주 20만~30만 원은 공부 셈 치고」) — 보너스가 수수료 + 이 돈을 넘으면 막음
    public DateTime EffectiveFromUtc { get; set; }
}

// 지역 고르기(12-05): 기사님이 3D 지도에서 「여기서 타고 싶어요」를 남긴 것. 이름 · 전화 · 위치는 받지 않는다 —
// 시도 · 구 · 주 건수 구간 · 타는 때 · 지금 소속만. ClientKey는 같은 브라우저가 같은 지역을 두 번 세지 않게 하는 무작위 쿠키 값.
public sealed class RegionWish
{
    public long Id { get; set; }
    public string ProvinceCode { get; set; } = "";   // 통계청 시도 코드(11 = 서울)
    public string? District { get; set; }            // 구 이름(서울만, 예: 중랑구)
    public string WeeklyBand { get; set; } = "";     // 100건 아래 · 100~200건 · 200건 넘게
    public string Times { get; set; } = "";          // 점심 · 저녁 · 심야 · 주말(쉼표)
    public string Current { get; set; } = "";        // 배민커넥트 · 다른 협력사 · 처음 해 봐요
    public string ClientKey { get; set; } = "";
    public DateTime CreatedAtUtc { get; set; }
}

// 지사장 신청(12-05 사용자): 「이 동네 지사장 해 보고 싶다」 + 명함 · 스티커 받을 주소. 이름 · 휴대폰 · 주소는 암호화해서 둔다.
public enum BossStatus { New = 0, Talking = 1, Approved = 2, Declined = 3 }
public sealed class BossApplication
{
    public long Id { get; set; }
    public string ClientKey { get; set; } = "";       // 같은 브라우저가 이어서 고치기(무작위 쿠키)
    public BossStatus Status { get; set; }
    public string? NameProtected { get; set; }
    public string? PhoneProtected { get; set; }
    public string? PhoneLast4 { get; set; }
    public string ProvinceCode { get; set; } = "11";
    public string? District { get; set; }             // 구(서울) 또는 시 · 군 이름
    public string WeeklyBand { get; set; } = "";
    public string Experience { get; set; } = "";      // 배민커넥트 · 다른 협력사 · 처음
    public string? Note { get; set; }                 // 하고 싶은 말(300자)
    public string? CardNameProtected { get; set; }    // 명함에 넣을 이름
    public string? RecipientProtected { get; set; }   // 받는 분
    public string? ShipPhoneProtected { get; set; }   // 받는 분 연락처
    public string? ZipCode { get; set; }
    public string? AddressProtected { get; set; }     // 주소 + 상세주소
    public string? OwnerMemo { get; set; }
    public DateTime PrivacyAgreedAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}

// 명함 · 스티커 보내기(지사장 신청을 받아들였을 때, 또는 지사장이 더 필요해서 부탁할 때)
public enum SupplyStatus { Requested = 0, Shipped = 1, Canceled = 2 }
public sealed class SupplyRequest
{
    public long Id { get; set; }
    public int? BranchId { get; set; }
    public long? BossApplicationId { get; set; }
    public int? RequestedByUserId { get; set; }
    public string Items { get; set; } = "";           // 「명함 200 · 기사님 카드 200 · …」
    public string? RecipientProtected { get; set; }
    public string? PhoneProtected { get; set; }
    public string? ZipCode { get; set; }
    public string? AddressProtected { get; set; }
    public SupplyStatus Status { get; set; }
    public string? TrackingNo { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? ShippedAtUtc { get; set; }
}
