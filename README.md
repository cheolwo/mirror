# Mirror (거울)

**배달 기사 · 음식점 · 주문자 · 화주 · 창고 · 운영자처럼 배달과 물류에 얽힌 사람들의 일을 앱과 게임으로 만드는 프로젝트**입니다. 지금도 기획과 개발을 고쳐 가며 진행 중입니다.

> **이 프로젝트는 AI로 만들었습니다.** 코드 · 기획 문서 · 자료 수집과 가공 · 지도와 그림 · 이 README까지 모두 AI(Anthropic Claude, OpenAI Codex)가 만들었고, 사람은 방향을 정하고 결과를 확인합니다.

이 저장소에는 크게 세 가지가 있습니다.

1. **역할 앱** — 역할마다 쓰는 휴대폰 · 웹 앱과 그 뒤의 서버(.NET)
2. **홍달 경영 시뮬레이션** — 실제 지도 위에서 가게와 배달을 운영하는 게임의 기획 · 자료 · 문서. 게임 코드 자체는 [Unity 저장소](https://github.com/cheolwo/unity)에 있습니다.
3. **홍달 지사 웹(베이스라인)** — 실제 배달 지사를 운영하려고 만드는 기사님 · 지사장용 휴대폰 웹([아래](#홍달-지사-웹--베이스라인))

## 홍달 경영 시뮬레이션

| 수도권 지도 | 동 디오라마(공개판) | 서울 25구 비교 |
| --- | --- | --- |
| [![수도권 전체를 한 화면에 본 지도](docs/assets/readme/capital-map.png)](docs/assets/readme/capital-map.png) | [![수원 행궁동을 공개 자료로 만든 입체 동네](docs/assets/readme/public-dong-diorama.png)](docs/assets/readme/public-dong-diorama.png) | [![서울 25개 구를 일반음식점 수로 칠한 지도](docs/assets/readme/seoul-gu-compare.png)](docs/assets/readme/seoul-gu-compare.png) |

- 플레이어는 동네 가게(카페 · 음식점)와 배달 기사, 물류를 맡아 하루하루 운영합니다.
- 지도는 **전국 → 수도권 → 구 → 타일(300 m 육각형 칸) → 동(입체 디오라마)** 순서로 가까워집니다.
- 건물 · 길 · 지하철 승하차 · 날씨 · 생활 시설 · 구별 통계 같은 **실제 공개 자료**를 지도에 보여 주고, 가게 · 기사 · 주문 · 돈은 **가상**입니다.
- **휴대폰에서 바로 해 보기**: [안드로이드 시험판 내려받기 (최신판 APK)](https://github.com/cheolwo/unity/releases/latest/download/hongdal-android.apk) · [설치 방법](https://github.com/cheolwo/unity/releases/latest)
- 자세한 진행은 [Windows판 구현 현황](docs/AI/Handoffs/Unity-Windows-구현현황.md)과 [인계 · 반환 문서](docs/AI/Handoffs/)에 있습니다.

### 원방각 카드 — ○ 철학 · △ 사람 · □ 과학

[![원방각 카드: 위 동그라미는 철학, 가운데 세모는 사람, 아래 네모는 과학](docs/assets/readme/wonbanggak-card.png)](docs/assets/readme/wonbanggak-card.png)

게임에서 일을 고를 때 보는 카드 한 장은 세 도형이 조금씩 겹쳐 있습니다. 아직 기획 시안 단계라 게임에는 일부만 들어가 있고, 그림 속 숫자는 예시입니다.

- **○ 동그라미 = 철학** — 맨 위. 이 일을 어떤 마음으로 보는가. 접속 → 인가 → 맡김 세 마디가 돌고, 가운데 작은 구멍은 「몰라」(텅 비었으나 알아차림)입니다.
- **△ 세모 = 사람(입장)** — 가운데. 배달 기사 · 지사장 · 플랫폼처럼 내가 선 자리와 그 사람의 기분 관리. 사람은 위로 철학, 아래로 과학을 함께 딛고 섭니다.
- **□ 네모 = 과학** — 아래. 그 입장이 쓰는 연구 칸(운행 기록 · 정산 · 배차 조정 …)과 숫자.
- **두 이음매** — ○와 △ 사이는 「선인가 악인가」, △와 □ 사이는 「이익인가 손해인가」입니다. 무엇을 고르든 두 눈금이 함께 뜨고, 판단은 사용자가 합니다. 이익 · 손해는 입장마다 들어오는 돈 · 나가는 돈(현금 흐름표)으로 보이고, 줄을 누르면 지도에서 그 돈이 오가는 자리로 갑니다.

### 배달 판 — 기사로 시작해 한 자리씩 오른다

[![배달 판: 배달은 늘 기본이고 자리가 오를 때마다 하는 일이 하나씩 더해진다](docs/assets/readme/delivery-board-ladder.png)](docs/assets/readme/delivery-board-ladder.png)

[![배달 판 실제 게임 화면: 자리 고르기와 기사 자리의 구 지도 · 콜 기록 · 카드](docs/assets/readme/delivery-board-rider-seat.png)](docs/assets/readme/delivery-board-rider-seat.png)

- 배달 쪽 입장(**기사 → 팀장 → 지사장 → 지사 대표 → 배달 플랫폼**, 그리고 어느 자리에나 겹쳐 보는 철학자)을 「배달 판」으로 따로 떼어 다듬고 있습니다.
- **배달은 늘 기본**입니다. 자리가 올라도 달리는 것은 같고, 오를 때마다 하는 일(소통 · 사람 · 베이스라인 · 조절판)과 몫이 하나씩 더해집니다.
- 구 지도의 육각형 칸에서 기다릴 칸을 고르면 콜이 들어옵니다. 주소를 특정하지 않고 **픽업 칸과 전달 칸을 칸으로 이어** 기사가 달리는 모습을 그립니다. 칸을 두 번 누르면 동 디오라마로 내려가고, 거기서는 기사들이 빛으로 달립니다.
- 가게 입점을 늘리는 일은 배달 플랫폼 자리의 몫이고(입점이 늘면 콜이 늘어납니다), 가게를 열고 운영하는 일은 음식점 판에서 따로 다룹니다.
- 지금 되는 것: 시작 화면 · 자리 고르기 · 기사 자리 · 지사장 자리(먼저 보기). 나머지 자리는 다음 조각입니다.
- 자세한 기준: [배달 판 기준](docs/AI/Handoffs/2026-11-27-Claude-배달판-기준.md) · [입장 잇기 · 원방각 기획 기록](docs/AI/Handoffs/2026-11-27-Claude-기획-입장잇기-스트레스.md)

## 홍달 지사 웹 — 베이스라인

실제로 열 배달 지사 「홍달」을 운영하려고 만드는 휴대폰용 웹입니다. 기사님이 **자기 배달 내역 · 받을 돈 · 정산을 직접 정밀하게 보고**, 지사장은 정산 · 소통 · 확인 일을 한곳에서 하도록 돕습니다(배달 대행 업계의 「베이스라인」 같은 도구를 참고한 이름). 코드는 [`Hongdal.Branch/`](Hongdal.Branch/)에 있습니다(.NET 10 Blazor · SQLite).

> 아직 **시험판**입니다. 아래 화면의 이름 · 전화번호 · 계좌 · 금액은 모두 꾸민 시험 자료이고, 실제 배달 플랫폼 · 은행과 연결돼 있지 않습니다.

**지키는 원칙**

- 기사님은 직원이 아니라 각자 사장님(위탁)입니다. **출근 체크 · 결근 연락 · 제재 기능은 만들지 않고, 위치는 모으지 않습니다.** 접속 상태 · 건수도 기사님이 켠 것만 지사에 보입니다.
- 권한은 서버에서 검사합니다: 기사(본인) · 지사장(자기 지사) · 대표(전체).
- 계좌 · 주민번호는 암호화해 저장하고 화면에서는 가립니다. 지사장이 전체 번호를 볼 때는 누가 언제 봤는지 기록이 남습니다.
- 돈이 나가는 일(정산 이체 · 커피 선물)은 사람이 확인하고 승인해야만 진행됩니다. 이체 비밀번호 · OTP는 사람이 직접 넣습니다.
- 세무사 · 노무사 확인 전인 값은 화면에 「확인 필요」로 표시합니다.

**기사님 화면** — 아래 메뉴가 원방각(○ 홍달 원칙 · △ 내 정보 · □ 내 동네 · 지사)입니다.

| 내 정보 · 지사 옮기기 | 받을 돈 먼저 | 내 테마 |
| --- | --- | --- |
| [![기사님 내 정보와 지사 고르기 화면](docs/assets/readme/branch-rider-me-branch.png)](docs/assets/readme/branch-rider-me-branch.png) | [![이번 주 받을 돈과 미션 진행을 먼저 보여 주는 화면](docs/assets/readme/branch-rider-pay.png)](docs/assets/readme/branch-rider-pay.png) | [![밤 운행 · 햇빛 화면 · 큰 글씨 · 윗줄 색을 고르는 내 테마](docs/assets/readme/branch-my-theme.png)](docs/assets/readme/branch-my-theme.png) |

- **받을 돈 먼저**: 이번 주 예상 정산(배달료 + 홍달 미션 보너스 − 원천세 3.3%)이 맨 위에 크게 보입니다. 미션 주는 수요일 06:00부터 다음 수요일 06:00까지이고, 주 100건을 넘기면 넘긴 건마다 보너스가 붙습니다.
- **내 정보**: 소속 지사, 배달 전 확인(범죄경력 · 면허 효력 · 유상운송보험)을 언제 했는지, 동의 상태를 봅니다. 서류 원본은 보관하지 않고 확인한 날만 남깁니다.
- **닉네임 · 소통**: 단톡 · 디스코드에서 쓸 닉네임을 정합니다. 이름이 서로 다르면 매일 아침 앱 알림으로 *권고*만 합니다(막지 않습니다).
- **내 테마**: 밤 운행 · 햇빛 화면 · 큰 글씨 · 윗줄 색을 기사님이 고릅니다.
- **홍달 스티커**: 배달통에 홍달 스티커를 붙이고 사진을 올리면 지사장이 확인하고, 확인된 기사님께 주기적으로 커피를 보냅니다(지사 등급이 오를수록 자주: 브론즈 한 달 · 다이아 2주 · 마스터 1주).

**지사장 · 대표 화면**

| 주정산 | 지사장 달력 | 배달 기록 올리기 |
| --- | --- | --- |
| [![기사별 건수 · 배달료 · 미션 보너스 · 원천세 · 지급액을 한 표로 보는 주정산](docs/assets/readme/branch-weekly-settlement.png)](docs/assets/readme/branch-weekly-settlement.png) | [![정산 · 신고 · 확인 기한을 달력과 오늘 할 일로 보는 화면](docs/assets/readme/branch-manager-calendar.png)](docs/assets/readme/branch-manager-calendar.png) | [![플랫폼 정산 파일을 올려 칸을 맞추고 미리 본 뒤 반영하는 화면](docs/assets/readme/branch-delivery-import.png)](docs/assets/readme/branch-delivery-import.png) |

| 기사 카드 | 스티커 확인 · 커피 |
| --- | --- |
| [![닉네임으로 기사님을 찾고 실명 · 연락처를 보는 기사 카드](docs/assets/readme/branch-rider-card.png)](docs/assets/readme/branch-rider-card.png) | [![스티커 사진을 확인하고 커피 선물 후보를 승인하는 화면](docs/assets/readme/branch-sticker-check.png)](docs/assets/readme/branch-sticker-check.png) |

- **주정산**: 기사별 건수 · 배달료 · 미션 보너스 · 원천세를 한 표로 셈합니다. 정산을 만든 뒤 지사장이 확인하고 승인해야 지급 단계로 넘어갑니다.
- **배달 기록 올리기**: 플랫폼에서 받은 정산 파일(xlsx · xls · csv)을 올리면 칸을 짐작해 맞추고, 고객 정보로 보이는 칸은 가려서 미리 보여 준 뒤 반영합니다. 같은 건은 두 번 들어가지 않고, 정산이 확정되기 전이면 되돌릴 수 있습니다.
- **지사장 달력**: 정산 날 · 원천세 신고 · 보험 만기 · 확인 기한 · 스티커 커피 날을 달력과 「오늘 할 일」로 모아 봅니다.
- **기사 카드**: 지사장은 닉네임으로 기사님을 찾고, 정산 · 연락에 필요한 실명 · 연락처 · 계좌를 봅니다(계좌 전체 보기는 기록이 남음).
- 그 밖에 기사 명부 · 지사 링크(단톡 · 디스코드 · 공개 지사 페이지 QR) · 지사 셈(관리수수료 ↔ 미션 보너스) · 자본금 장부 · 매일 DB 백업이 있습니다.

### 홍달 로고 · 스티커

<img src="docs/assets/readme/hongdal-logo.png" alt="홍달 로고: 위 동그라미(하늘), 가운데 세모 안의 배달 기사님, 아래 네모 안의 동네" width="180" align="right">

홍달 로고는 원방각 세 도형을 세로로 쌓은 것입니다. **○ 하늘(둥근 마음) · △ 사람(배달하는 기사님) · □ 땅(우리 동네)**. 지사 웹의 아이콘과 기사님 앱 아래 메뉴도 같은 세 도형을 씁니다.

기사님이 배달통에 붙이는 **홍달 스티커**도 여러 가지로 그려 보고 있습니다. 스티커를 붙이고 다니는 기사님께는 지사가 주기적으로 커피를 보내는 방식을 생각하고 있습니다. 아래는 모두 시안이고, 실제 인쇄할 것은 아직 고르는 중입니다.

| 원방각 부적 | 홍달 스타일 세 갈래(신시 · 한반도 · 천부인) |
| --- | --- |
| [![노란 부적 바탕에 원방각과 인의예지, 천부경 구절, 오토바이를 촘촘히 그린 스티커](docs/assets/readme/hongdal-sticker-wonbanggak.png)](docs/assets/readme/hongdal-sticker-wonbanggak.png) | [![남색 신시, 한지 한반도, 노란 천부인 세 가지 스티커 시안](docs/assets/readme/hongdal-sticker-styles.png)](docs/assets/readme/hongdal-sticker-styles.png) |

| 배달을 엮은 두 안(신시 · 천부인) | 천부경 구절 다섯 가지 |
| --- | --- |
| [![하늘의 빛 아래 동네를 달리는 기사님을 그린 남색 · 노란 스티커 두 안](docs/assets/readme/hongdal-bujeok-stickers.png)](docs/assets/readme/hongdal-bujeok-stickers.png) | [![일시무시일 · 석삼극무진본 · 일묘연만왕만래 · 용변부동본 구절을 넣은 부적 스티커 다섯 가지](docs/assets/readme/hongdal-sticker-cheonbugyeong.png)](docs/assets/readme/hongdal-sticker-cheonbugyeong.png) |

- 로고 · 스티커에 쓰인 글꼴은 공개 글꼴(OFL)입니다. 배달 플랫폼의 로고나 상표는 넣지 않습니다.

### 앞으로 — 영상으로 모이고, 모인 사람들과 지사를 하나씩

이 웹은 연습용이 아니라 실제 지사 운영에 쓰려고 만들고 있습니다. 다만 날짜를 정해 두고 지사를 여는 대신, 이런 순서로 천천히 가려고 합니다.

1. **공개 영상** — 틱톡 · 유튜브에 배달하는 모습과 홍달 이야기를 담은 영상을 올립니다.
2. **놀러오는 방** — 영상을 보고 온 기사님들이 동네별 카카오톡 오픈채팅 · 디스코드 방에 모여, 길 막힘 · 날씨 · 가게 대기 같은 이야기를 편하게 나눕니다.
3. **지사를 하나씩** — 모인 사람들끼리 이야기하다가 지사장을 해 보고 싶은 분이 생기면, 그 동네에 지사를 하나씩 엽니다. 홍달 쪽은 대표로서 지사장들과 소통하며 이 웹(정산 · 소통 · 확인 도구)과 스티커 · 커피 같은 운영 방식을 함께 깔아 줍니다.

- 기사님은 직원이 아니라 각자 사장님(위탁)으로 함께합니다.
- 같은 사람들과 퀵 · 작은 창고(물류 대행)까지 넓혀 보는 것도 생각하고 있지만, 아직 구상 단계입니다.

**직접 돌려 보기**

```
dotnet test Hongdal.Branch/Branch.Tests
cd Hongdal.Branch/Branch.Web && dotnet run --environment Development
```

개발 모드에서는 시험 계정(기사 · 지사장 · 대표)을 골라 들어갑니다. 실제 단톡 · 디스코드 초대 주소는 공개 저장소에 두지 않고, `Branch.Web/App_Data/real-links.txt`(저장소에서 빠짐)가 있을 때만 그것을 씁니다. 배포 · 열쇠 관리는 [`Hongdal.Branch/DEPLOY.md`](Hongdal.Branch/DEPLOY.md)에 있습니다.

## 역할 앱 한눈에 보기

| 역할 | 앱에서 하는 일 |
| --- | --- |
| 주문자 | 음식을 주문하고, 주문이 어디쯤인지 봅니다 |
| 음식점 | 주문을 받고, 메뉴 가격 · 판매 상태와 조리 · 픽업 준비를 관리합니다 |
| 음식 기사 | 음식점 도착부터 픽업 · 배달 완료까지 진행합니다 |
| 화주 | 화물 운송을 맡기고(의뢰), 진행 상황과 비용을 확인합니다 |
| 화물 기사 | 추천된 운송을 보고 수락 · 거절하고, 상 · 하차 증빙을 남깁니다 |
| 판매자 · 창고 | 출고할 주문을 찾고, 입고 검수 · 보관 · 출고 인계를 처리합니다 |
| 운영자 | 주문 · 배차 · 사건 처리 이력을 살펴봅니다 |

역할마다 실제 화면과 「무엇을 보고 · 무엇을 누르는지」는 **[역할별 화면 둘러보기](docs/ProjectOverview/역할별-화면-둘러보기.md)**에 모아 두었습니다. 화면의 「살뜰」은 예전 앱 이름입니다.

<a href="docs/assets/changes/2026-10-24-cargo-single-recommendation/driver-single.png"><img src="docs/assets/changes/2026-10-24-cargo-single-recommendation/driver-single.png" alt="화물 기사가 한 건의 운송 추천을 보는 화면" width="260"></a>
<a href="docs/assets/changes/2026-10-26-cargo-android-recovery-r124/shipper-summary.png"><img src="docs/assets/changes/2026-10-26-cargo-android-recovery-r124/shipper-summary.png" alt="화주가 진행 중인 의뢰를 보는 화면" width="260"></a>

## 처음 보는 분을 위한 낱말

| 낱말 | 뜻 |
| --- | --- |
| 화주 | 화물을 보내는 사람(운송을 맡기는 쪽) |
| 배차 | 주문이나 화물에 기사를 정해 보내는 일 |
| 디오라마 | 동네 하나를 건물 · 길까지 입체로 만든 작은 모형 화면 |
| 원방각 카드 | ○ 철학 · △ 사람(입장) · □ 과학을 한 장에 겹쳐 그린 카드. 일을 고를 때 선 · 악과 이익 · 손해를 함께 봅니다 |
| 배달 판 | 기사 · 팀장 · 지사장 · 지사 대표 · 배달 플랫폼의 자리를 따로 떼어 만든 판. 기사로 시작해 한 자리씩 오릅니다 |
| 동(행정동) | 주민센터 단위의 동네. 홍달 지도의 가장 작은 지역 단위 |
| Simulation | 실제 서비스와 떨어진, 게임 · 검증용 계산. 게임 상태와 실제 운영 상태는 섞지 않습니다 |
| Ssalddel(살뜰) | 이 프로젝트의 예전 이름. 코드 · 저장 형식과의 호환을 위해 이름이 남아 있습니다 |

## 폴더 안내

| 위치 | 들어 있는 것 |
| --- | --- |
| `Ssalddel/` | 서버(ASP.NET Core) — 주문 · 배차 · 인력 · 운송 API |
| `Ssalddel.Contracts/` · `Ssalddel.Domain/` · `Ssalddel.Infrastructure/` | 서버와 앱이 함께 쓰는 약속(계약) · 업무 규칙 · 저장 |
| `DriverApp/` · `FDriverApp/` · `OrdererApp/` · `RestaurantDeskApp/` · `SellerApp/` · `WarehouseManagerApp/` · `SsalddelApp/` | 역할별 휴대폰 · 데스크톱 앱(.NET MAUI) |
| `Ssalddel.WebApp/` · `Ssalddel.Ui.Common/` | 웹 앱(Blazor)과 공통 화면 부품 |
| `Ssalddel.Simulation.*` | 게임 · 검증용 시뮬레이션 서버 |
| `Ssalddel.Tests/` | 자동 테스트 |
| `docs/` | 문서. 처음이면 [문서 안내](docs/README.md)부터 |
| `docs/AI/` | 홍달 게임 기획(`Planning/`), 인계 · 반환(`Handoffs/`), 자료 조사(`DataCollection/`) |
| `eng/` · `tools/` | 검증 도구 · 미리보기 · 배치 감시기 |

## 직접 실행해 보기

1. **.NET SDK 10**(`global.json` 기준 10.0.301 이상)을 설치합니다. 휴대폰 앱까지 빌드하려면 .NET MAUI 워크로드도 필요합니다.
2. 저장소를 받습니다: `git clone https://github.com/cheolwo/mirror.git`
3. 데이터베이스(MySQL · MongoDB)는 Docker로 띄웁니다. `docker-compose.env.example`을 `.env`로 복사해 비밀번호와 키를 채운 뒤 `docker compose up -d mysql mongo`. 자세한 순서와 주의할 점은 [Docker Compose 실행 준비](docs/Deployment/DockerCompose.md)에 있습니다.
4. 서버: `dotnet run --project Ssalddel` · 웹 앱: `dotnet run --project Ssalddel.WebApp`
5. 테스트: `dotnet test Ssalddel.Tests`

> 비밀값(`.env`, `appsettings.Local.json`, `secrets/`)은 저장소에 없습니다. 각자 만들어 넣어야 서버가 뜹니다.

## 문서 더 보기

- [문서 안내](docs/README.md) · [화면 카탈로그](docs/ProjectOverview/app-page-catalog.md) · [변경 기록](docs/Changes/README.md)
- [개발 통합 상태판](docs/AI/개발통합상태판.md) · [현재 작업](docs/AI/CURRENT_WORK.md) · [개발 지침](AGENTS.md)
- [AI 협업 방식](docs/AI/ai-collaboration/README.md) · [운영 · Simulation · Unity 책임 구분](docs/Architecture/OperationsSimulationUnity작업흐름분리.md)

<details>
<summary>기획과 구조 문서 목록 펼치기</summary>

### 기획과 구조 문서

- [관찰 중심 개인 세계 · 리팩토링 단계](docs/AI/Planning/시스템/PLAN-SYSTEM-OBSERVER-WORLD/README.md)
- [이야기와 플레이 기획](docs/AI/PLANNING.md)
  - [게임의 상위 목적](docs/AI/게임상위목적-오행순환과광복기-기획-2026-09-02.md)
  - [64괘·384효 기획 트리](docs/AI/generated/hexagram-story-tree.md)
    - [수뢰둔 — 한스 농장](docs/AI/generated/hexagram-story-tree.md#hex-03-zhun)
    - [산수몽 — 이데아 맵과 학습](docs/AI/Planning/스토리/PLAN-STORY-IDEA-MAP-LEARNING-001/README.md)
    - [효사별 기획·WI·H 연결](docs/AI/generated/hexagram-line-planning-requirements.md)
    - [효사 기획의 H 공간 참조](docs/AI/generated/hexagram-h-reference-index.md)
  - [괘·효는 진행 규칙이 아닌 영감 자료](docs/Architecture/스토리영감과플레이진행분리.md)
- [주체와 상호작용(WI)](docs/Architecture/주체상호작용중심개발체계.md)
- 세계와 공간
  - [H1 행동 공간 → H2 블록 → H3 경관 → H4 지역 → H5 세계 배치](docs/Architecture/H1-H5공간포함계층조사.md)
  - [관계 지도(Graph Map)와 배치 맵](docs/Architecture/GraphMap기획인계순환체계.md)
- 실행과 표현
  - [웹·MAUI에서 Unity로 — 코드 연결과 음식점 예제](docs/Architecture/UnityClientLayeredArchitecture.md)
  - [Simulation·Unity 코드 지도](docs/AI/generated/simulation-unity-code-map.md)
  - [Unity 프로젝트](https://github.com/cheolwo/unity)
- 개발과 검증
  - [E1~E7 기능 검증 / E8~E10 반복 안정·영역 조화·제한 운영](docs/Architecture/E1-E7수직폐루프와E8-E10수평증거체계.md)
  - [논리와 표현의 검증 구분](docs/Architecture/플레이폐루프논리시각이중순환체계.md)
- 현실 자료와 기존 업무 기반
  - [커뮤니티·운영 서버·웹 도구](docs/ProjectOverview/README.md)
  - [운영 업무에서 Unity로의 이관](docs/AI/Planning/시스템/PLAN-ARCH-OPERATIONS-UNITY-TRANSFER-001/README.md)
  - [현실 자료의 수집·검토·저장](docs/AI/현실자료-서버MySQL축적-기획과개발인계-2026-08-31.md)

</details>

## 배달 영상과 촬영·편집 안내

[MYBOX 배달 영상·공유자료 폴더](https://naver.me/GP2n94w4)에서 날짜별 배달 영상과 다른 배달기사도 참고할 수 있는 촬영·쇼츠 편집 자료를 내려받을 수 있습니다.

- **촬영·편집 안내서(PDF)**: DJI Osmo Nano·Osmo Action 6 촬영 목적, 촬영 중 기록할 말, Premiere Pro 편집 순서와 개인정보 가림 기준을 설명합니다.
- **공유자료 ZIP**: 안내서, 배달 기록 빈양식, 공통 편집 설정, UXP 연결 확인용 예제 패널을 포함합니다. 예제 패널은 연결 확인용이며 자동 편집 기능은 아닙니다.

폴더에서 `배달기사_촬영과_쇼츠_편집_안내서_v1.pdf`와 `배달기사_쇼츠_촬영편집_공유자료_v1.zip`을 찾으세요. 위 링크는 읽기 전용 공유 링크입니다.

## 지금 상태

개발 중입니다. 화면 캡처는 날짜 · 판본이 서로 다르고, 많은 화면이 가상 자료로 찍혔습니다. 실제 결제 · 배차와 연결된 운영 서비스가 아닙니다. 공개 저장소이므로 이용 조건을 확인하지 못한 지도 원본 · 가공 자료는 올리지 않습니다.
