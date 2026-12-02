# 홍달 배달쇼츠 제작 — Codex 인계 (2026-12-02 13:15, Claude)

이 문서는 12-01 ~ 12-02에 Claude가 만든 **홍달 배달쇼츠 제작 흐름**(Unity 녹화 + 실제 배달 영상 + 정산 카드 → 1분 세로 영상 → 틱톡 비공개 업로드)을 Codex가 이어받도록 정리한 것이다. 작업 배정이 아니라 **이해(인지)용 인계**다. 실행은 사용자가 정해 준 다음 차례부터 한다.

- 앞 기록(차수별 상세): [쇼츠 첫머리 Unity 녹화 1~6차](2026-12-01-Claude-쇼츠첫머리-Unity녹화.md)
- 주제 · 형식 기준: `edit-kit\홍달\홍달-쇼츠-주제순환-기준.md`(00절 두 형식 · 0절 알리기 단계)
- 결과 예: `edit-kit\홍달\날짜별쇼츠\하루정산판\홍달-20261016-하루정산-v2-깃발첫머리.mp4`(53.4초 · 틱톡 「나만 보기」로 올라감)

---

## 0. 사용자 방향(꼭 지킬 것)

| 때 | 사용자 말(요지) | 뜻 |
|---|---|---|
| 12-02 01:14 · 01:24 | 「지사장」 · 건당 +1,000원 · 기사 모집 · 배달료 강조는 **지사 오픈 한 달 전**부터 | 지금은 **알리기 단계**. 모집판 15편은 `날짜별쇼츠\오픈한달전-모집판`에 보관만 |
| 12-02 01:35 · 01:37 | 배달 내역 근거로 다녀온 매장 홍보, 실제 상호는 댓글 · 여러 매장을 메뉴 갈래로 묶기 | 매장 하나만 단독으로 띄우지 않는다 |
| 12-02 01:46 | 1분 안팎, **두 형식**: (가) 하루 배달 기록 · MYBOX 「배달 정산」 카드 (나) 주 단위 메뉴 갈래 묶음 | |
| 12-02 10:47 | 틱톡 「그냥 배달」 채널을 「홍달」로, 하루 하나씩, 편 번호 이어서(38편~) · **오토바이 · 배달통의 「살뜰」 스티커가 안 나오게** | 10/16 18:35 장면은 스티커 때문에 뺐다 |
| 12-02 11:09 | 기존 편집을 홍달 느낌(○△□ 원방각) + Unity로 리팩토링, 픽업 · 배달료 누적은 유지 | |
| 12-02 11:18 | **편집 전에 시안(정지 그림 몇 장)을 먼저** — 사용량 아낌 | 늘 시안 → 확인 → 완성 |
| 12-02 12:28 · 12:34 | 첫머리: 구 지도에서 배달한 행정동이 드러남 → 동 디오라마로 전환 → **깃발이 위에서 한 번에 꽂힘, 깃발 숫자 = 배달 순서** | 픽업 수가 아님 |
| 12-02 12:44 | 픽업 가게 주소를 디오라마에 맞춰 **픽업지 → 다음 픽업지**로 카메라가 위에서 내려앉듯 이동 · 저녁엔 창 · 간판 불 | 주소 글자는 화면에 안 씀(업종만) |
| 12-02 13:04 | 업로드는 **비공개(나만 보기)로 먼저**, 사용자가 보고 공개 전환 | 공개 전환은 사용자 확인 뒤에만 |

지킬 것(공통): 키 · .env 출력 금지 / 사용자 폴더에서 지우지 않음(`mv -n`, `_보관`) / 주소 원문은 PC 밖으로 안 냄(구운 좌표 · 영상은 괜찮음) / `docs/AI/Planning/**` 고치지 않음 / `ssalddel`에서 git 쓰지 않음 / 돈 드는 일(AI 영상 생성)은 항목 · 최대 금액 승인 뒤 / 로그인 · 인증 · 약관은 사용자.

---

## 1. 전체 흐름(하루 정산판 기준)

```
배달 기록(delivery-records) ──► intro_request.py ──► shorts-intro-request.json
픽업 주소 → 좌표(pickup_points.py → pickup-points.json)        │
                                                             ▼
                                  Unity 빌드 감시기(base 요청, proof-focus=intro)
                                  SagajeongDispatchShortsIntro.cs 가 프레임 녹화
                                  → shorts-intro\<날>\ · <날>-plant\ · <날>-f1~f3\
                                                             │ ffmpeg → mp4
                                                             ▼
실제 배달 영상(배달영상\02-재사용소재\매장별픽업) ──► days_daily.py(PIL 장면 + ffmpeg)
정산 자료(settle\oct-daily-settlement.json)        → out6\홍달-<날>-하루정산-….mp4
                                                             │
                                                             ▼
                                  edit-kit\홍달\날짜별쇼츠\하루정산판\  → 틱톡 「나만 보기」
```

### 1-1. 장면 순서(10/16 v2, 53.4초)
1. **첫머리 7.1초**(`plant_intro`): 구 지도에서 그날 배달한 행정동이 차례로 밝아지고 경계 · 동 이름(2.6초) → 하얗게 넘어가 동 디오라마 25곳을 이어 붙인 화면 → 배달 순서 깃발 36개가 한 번에 떨어져 꽂힘(같은 가게는 「15·18·29」).
2. **시간 순 사건**: 실제 매장 장면(`foot`, 1.8초, 「실제 배달 장면」 표시 · 업종/메뉴 · 동 · 배달료 · 누적 n/46건 · 누적 금액) 사이사이 **픽업지 이동**(`fly`, 3.6초 — Unity `<날>-f1~f3`, 낮 · 해 질 녘 · 밤 하나씩).
3. `kinds`: 오늘 배달한 업종 상위 6.
4. `ai`: AI 상상 장면(메뉴조리, 「실제 주문자 아님」 표시).
5. `settle`: MYBOX 「배달 정산」 카드 꼴.
6. `end`: 인사.

---

## 2. 파일 · 자리

| 무엇 | 자리 |
|---|---|
| Unity 녹화 코드 | `C:\Users\user\ssalddel\Assets\Ssalddel\WindowsGame\Runtime\SagajeongDispatchShortsIntro.cs`(partial `SagajeongDispatchView`) |
| 셰이더 간판 값 | `…\WindowsGame\Resources\HongdalDioramaCore.cginc`의 `_HongdalSign`(기본 0 = 게임 화면 전과 같음). 원본 사본 `edit-kit\hongdal-batch\code\HongdalDioramaCore.cginc.before-sign-20261202.txt` |
| 편집 코드 사본(이 인계 시점) | `edit-kit\hongdal-batch\code\2026-12-02\`(아래 2-1) |
| 녹화 요청 | `Hongdal\artifacts\local\hongdal-windows-build-20261112\shorts-intro-request.json` |
| 녹화 결과 | 같은 폴더 `shorts-intro\`(`<날>\f-0000.jpg…`, `<날>-plant\`, `<날>-f1~f3\`, `<날>-tour\`, `shorts-intro-receipt.json`) |
| 빌드 감시기 | 같은 폴더 `watch-request.txt` ← `base <꼬리표>` · 상태 `watcher-status.txt` · `latest-base.txt` · 로그 `build-base.log` |
| 픽업 좌표 | `edit-kit\hongdal-batch\pickup-points.json`({배달 id: [x, y]} 구 지도 미터) · 만든 것 `pickup_points.py`(배달 기록 store_address + 도로명주소 내비게이션용DB) |
| 정산 | `edit-kit\hongdal-batch\settle\oct-daily-settlement.json` |
| 실제 매장 영상 | `N:\개인\배달영상\02-재사용소재\매장별픽업\` |
| AI 메뉴조리 컷 | `C:\Users\user\Documents\AI영상생성\02-작업\메뉴조리\완성\` |
| 결과 | `edit-kit\홍달\날짜별쇼츠\`(`하루정산판` · `주간묶음판` · `알리기판` · `오픈한달전-모집판`) |
| 시안 | 이 대화에서 보낸 `시안-*.jpg/mp4`(클라우드). 필요하면 결과 폴더로 옮김 |

클라우드 편집 코드는 경로를 `/mnt/user-data/uploads/<연결 폴더 이름>/…`로 읽는다. PC에서는 `hd.py`의 `U`(= 연결 폴더들의 부모)와 `B`(작업 폴더)만 바꾸면 된다: `uploads/배달영상` = `N:\개인\배달영상`, `uploads/edit-kit` = `C:\Users\user\Documents\ChatGPT\배달\edit-kit`, `uploads/Hongdal` = `C:\Users\user\source\repos\Hongdal`, `uploads/AI영상생성` = `C:\Users\user\Documents\AI영상생성`.

### 2-1. 편집 코드(파이썬 · PIL · ffmpeg)

| 파일 | 하는 일 |
|---|---|
| `hd.py` | 공용: 화면 1080×1920 · 30fps, 글꼴 `F()`, `fit` · `pill` · `header`, 프레임 읽기 `frames_of`, 인코더 `Enc`, `scene_footage`(실제 영상 + 아래 글 판 · `real_pill`), `scene_unity_intro`(구 지도 녹화 위 글) |
| `days_make.py` | `DAYS`(날짜별 배달 기록), `Plan`(장면 쌓기 · 이미 있는 장면 파일은 다시 안 그림 · 효과음 · 소리 -14 LUFS · concat), `cum`/`where`/`won` |
| `days_w3.py` | `UI`(녹화 결과 폴더), `INTRO_REQ`, `unity_intro` |
| `days_order.py` | 주문 이야기판(`scene_choose` 등) · 끝 인사 `hello_end` · 고정 댓글 파일 |
| `days_store.py` | 매장 묶음판(`scene_still` · `scene_cat_end` · 댓글) |
| `days_daily.py` | **하루 정산판**: `daily(day, …, intro='plant', skip=(…))`, `plant_intro`/`scene_plant_intro`, `scene_flight`, `scene_kinds`, `scene_settle`. 장보기 · B마트 장면 자동 제외. 실행 `python3 days_daily.py 1016p` |
| `days_week.py` | 주간 메뉴 갈래 묶음(피자 예) |
| `days_record.py` · `mockup_record.py` | 하루 기록 다른 틀(시안 A/B/C) — 사용자 고르기 전, 아직 안 씀 |
| `intro_request.py` | 녹화 요청 만들기: `req_day(day)` → flags(배달마다 도착 동 · 도로명 후보 점 · 픽업 좌표 · 업종), `flights`(픽업지 → 다음 픽업지 3개: 300~3500 m · 낮/해 질 녘/밤), `tour`, `plantSeconds` 4.5 |

장면을 다시 그리려면 `out6\<날>-NN-<이름>.mp4`를 `_보관`으로 옮기고 다시 돌린다(Plan이 있는 파일은 건너뜀).

---

## 3. Unity 녹화(`SagajeongDispatchShortsIntro.cs`) 핵심

- 빌드 인자로 요청 JSON을 읽고 날짜마다: 구 지도 깃발(`flagSeconds`) → 동으로 확대 → 동 디오라마(`dioramaSeconds`) → `SiPlant` → `SiTour`(요청에 있으면) → `SiFly`(flights마다). 프레임은 `SiShoot`로 jpg 저장, 요약은 `shorts-intro-receipt.json`.
- **`SiPlant`**(12-02 12:28 · 12:34): `plantGuSeconds` 동안 구 지도(`siNoFlags` — 깃발 없이 `SiDrawRegions` + `SiDrawRegionNames`) → 하얗게 → 그날 동(도착 동 + 픽업 동, 최대 28)을 `OpenPublicDong` + `SiAttachDong`으로 붙여 위에서 내려다봄 → `siPlantAge`로 깃발이 한 번에 낙하(0.3초, 먼지 고리). 깃발 글자 `siPlantText` = 배달 순서(같은 칸은 「a·b·c」, 4개 넘으면 「…」). 칸 = 픽업 가게 칸(없으면 도착 칸).
- **`SiFly`**(`fromStore` = true, 12:44): 출발 · 도착을 가게 건물 좌표(`flags[i].sx, sy`)로. 위(80°)에서 시작 → 뒤 55%에 다음 가게로 내려앉음(50° · 420 m), `_HongdalPick`으로 도착 건물 강조, 이름표 「n번 픽업 · 업종」. 길 따라 이동은 아니고 직선 + 금빛 자취.
- **밤**: `SiSetClock(date, hour)` → 하늘 · 해 · `_HongdalNight` + 밤에 `pdongMaterial._Lit`을 0.62까지 올리고 `_HongdalSign`(가게 벽 1층 위 간판 띠 · 앞 유리 빛, **표현**이지 실제 간판 아님)을 켬. `SiClearClock`이 되돌림.
- 좌표: 구 지도 미터 ↔ 경위도 `SiGuLon/SiGuLat`, 동 디오라마 로컬 `SiLocal(lon, lat)`(HDIO 머리 lat0 · lon0 기준). 구워 둔 동 = 광진 · 동대문 · 중랑(노원 없음 → 노원 배달은 디오라마에 안 나옴).
- 빌드 순서: 고친 뒤 PC 파일을 grep으로 확인 → 감시기가 `running`이 아닐 때 `proof-focus.txt`를 `intro`로(다른 세션 값 `audit,clip4` 적어 두고 끝나면 되돌림) → `printf 'base <꼬리표>\n' > watch-request.txt` → `done … exit 0` · `latest-base.txt ok` → `shorts-intro\<날>-*\f-%04d.jpg`를 ffmpeg로 mp4. 약 4분.
- 새 이름은 다른 partial과 겹치지 않게(`grep -lw <이름> Runtime/*.cs`). 이 파일은 `si`/`Si`/`pl` 앞머리.

---

## 4. 틱톡

- 채널: `https://www.tiktok.com/@usern8kdhsww55`(지금 이름 「그냥 배달」 — 「홍달」 변경이 저장 안 된 듯. 닉네임은 7일에 한 번, 사용자가 직접 바꾸기로).
- 업로드: TikTok Studio `https://www.tiktok.com/tiktokstudio/upload`. 파일 고르기 창은 사람이 고름. **개인 정보 = 「나만」으로 올리고** 사용자가 보고 「모두」로 바꿈.
- 올라간 것: 10/16 v2(53초, 「나만」, 12-02 13:0x · 검토 중, 설명 글은 파일 이름 그대로). 설명 초안: 「38편 · 10월 16일 금요일, 배달 46건의 하루. 깃발 숫자는 배달한 순서입니다. #홍달 #배달 #배달기록 #중랑구 #배달라이더」.

---

## 5. 남은 것(사용자 확인 뒤)

1. 10/16 v2 사용자 검토 → 공개 전환 · 설명 글 바꾸기.
2. 같은 틀로 다른 날짜 하루 정산판(편 번호 39~) — 날마다 Unity 녹화(plant · f1~f3) 한 번 + `daily()` 한 줄.
3. 주간 메뉴 갈래 묶음판에도 깃발 첫머리 · 픽업지 이동 넣기.
4. 「살뜰」 스티커: 지금은 장면을 빼는 방식. 가리기(마스크)가 필요하면 스티커 자리(배달통 뒤 · 옆 · 앞) 확인부터.
5. 노원 디오라마 굽기(`hongdal-dong-bake`) — 노원 배달이 있는 날을 위해.
6. 깃발 몰린 곳의 가림(3 · 36번 등) — 겹침 밀어내기.
7. 반복 절차를 스킬로(사용자 기본 선호): 「하루 정산판 한 편 만들기」.

## 6. Codex에게 맞을 만한 일(제안, 배정 아님)

- 날짜별 배달 기록 → `req_day` 결과 점검(픽업 좌표 없는 배달 · 도착 동 코드 빈 배달 수 표).
- `pickup-points.json`을 다른 달 기록까지 넓히기(PC 안에서만, 주소 원문 반출 금지).
- 편 번호 · 날짜 · 올린 상태(나만/모두) 대장 `날짜별쇼츠\업로드-대장.csv`.
- 매장 영상 라이브러리에서 「살뜰」 스티커가 보이는 클립 목록(눈으로 확인한 결과만 적기).
