# Mirror (거울)

**배달 기사 · 음식점 · 주문자 · 화주 · 창고 · 운영자처럼 배달과 물류에 얽힌 사람들의 일을 앱과 게임으로 만드는 프로젝트**입니다. 지금도 기획과 개발을 고쳐 가며 진행 중입니다.

> **이 프로젝트는 AI로 만들었습니다.** 코드 · 기획 문서 · 자료 수집과 가공 · 지도와 그림 · 이 README까지 모두 AI(Anthropic Claude, OpenAI Codex)가 만들었고, 사람은 방향을 정하고 결과를 확인합니다.

이 저장소에는 크게 세 가지가 있습니다. 그림을 누르거나 「자세히」를 누르면 따로 정리한 페이지로 갑니다.

| [홍달 경영 시뮬레이션](docs/readme/hongdal-game.md) | [홍달 지사 웹 — 베이스라인](docs/readme/hongdal-branch-web.md) | [역할 앱](docs/readme/role-apps.md) |
| --- | --- | --- |
| [![수도권 전체를 한 화면에 본 지도](docs/assets/readme/capital-map.png)](docs/readme/hongdal-game.md) | [![기사님 앱의 받을 돈 먼저 화면](docs/assets/readme/branch-rider-pay.png)](docs/readme/hongdal-branch-web.md) | [![화물 기사가 한 건의 운송 추천을 보는 화면](docs/assets/changes/2026-10-24-cargo-single-recommendation/driver-single.png)](docs/readme/role-apps.md) |
| 실제 지도 위에서 가게 · 배달 · 물류를 운영하는 게임. 전국 → 구 → 타일 → 동 디오라마로 가까워지고, 원방각 카드와 배달 판이 있습니다. 게임 코드는 [Unity 저장소](https://github.com/cheolwo/unity). [자세히 →](docs/readme/hongdal-game.md) | 실제로 열 배달 지사 「홍달」에서 쓰는 기사님 · 지사장용 휴대폰 웹. 받을 돈 · 주정산 · 배달 기록 올리기, 홍달 로고 · 스티커, 앞으로의 계획. [자세히 →](docs/readme/hongdal-branch-web.md) | 주문자 · 음식점 · 기사 · 화주 · 창고 · 운영자가 쓰는 휴대폰 · 웹 앱과 그 뒤의 서버(.NET). [자세히 →](docs/readme/role-apps.md) |

> **바로 해 보기:** 안드로이드 게임 시험판은 [Unity 저장소 Releases](https://github.com/cheolwo/unity/releases/latest)에 있습니다. 홍달 소개 페이지(동네별 놀러오는 방 링크)는 주소를 준비하고 있습니다.

## 더 알아보기

<details>
<summary><b>처음 보는 분을 위한 낱말</b></summary>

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

</details>

<details>
<summary><b>폴더 안내</b></summary>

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

</details>

<details>
<summary><b>직접 실행해 보기</b></summary>

1. **.NET SDK 10**(`global.json` 기준 10.0.301 이상)을 설치합니다. 휴대폰 앱까지 빌드하려면 .NET MAUI 워크로드도 필요합니다.
2. 저장소를 받습니다: `git clone https://github.com/cheolwo/mirror.git`
3. 데이터베이스(MySQL · MongoDB)는 Docker로 띄웁니다. `docker-compose.env.example`을 `.env`로 복사해 비밀번호와 키를 채운 뒤 `docker compose up -d mysql mongo`. 자세한 순서와 주의할 점은 [Docker Compose 실행 준비](docs/Deployment/DockerCompose.md)에 있습니다.
4. 서버: `dotnet run --project Ssalddel` · 웹 앱: `dotnet run --project Ssalddel.WebApp`
5. 테스트: `dotnet test Ssalddel.Tests`

> 비밀값(`.env`, `appsettings.Local.json`, `secrets/`)은 저장소에 없습니다. 각자 만들어 넣어야 서버가 뜹니다.

</details>

<details>
<summary><b>문서 더 보기</b></summary>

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

</details>

<details>
<summary><b>배달 영상과 촬영·편집 안내</b></summary>

[MYBOX 배달 영상·공유자료 폴더](https://naver.me/GP2n94w4)에서 날짜별 배달 영상과 다른 배달기사도 참고할 수 있는 촬영·쇼츠 편집 자료를 내려받을 수 있습니다.

- **촬영·편집 안내서(PDF)**: DJI Osmo Nano·Osmo Action 6 촬영 목적, 촬영 중 기록할 말, Premiere Pro 편집 순서와 개인정보 가림 기준을 설명합니다.
- **공유자료 ZIP**: 안내서, 배달 기록 빈양식, 공통 편집 설정, UXP 연결 확인용 예제 패널을 포함합니다. 예제 패널은 연결 확인용이며 자동 편집 기능은 아닙니다.

폴더에서 `배달기사_촬영과_쇼츠_편집_안내서_v1.pdf`와 `배달기사_쇼츠_촬영편집_공유자료_v1.zip`을 찾으세요. 위 링크는 읽기 전용 공유 링크입니다.

</details>

## 지금 상태

개발 중입니다. 화면 캡처는 날짜 · 판본이 서로 다르고, 많은 화면이 가상 자료로 찍혔습니다. 실제 결제 · 배차와 연결된 운영 서비스가 아닙니다. 공개 저장소이므로 이용 조건을 확인하지 못한 지도 원본 · 가공 자료는 올리지 않습니다.
