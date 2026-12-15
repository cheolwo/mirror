# Claude 인계 · 홍달 정밀 디오라마 r2로 배달 기록 영상 잇기

2026-12-15 · 같은 PC · **대기** · 기획·자료와 반환 검토는 Codex, 영상 제작·연결 개발은 Claude가 맡는다.

> **첫 작업**　기존 12월 5일 주행판에서 정차 4 → 5(0부터 셈)를 골라 동을 건널 때에도 정밀한 건물과 간판이 이어지는지 Unity에서 확인한다. 다음은 첫 정차의 묶음 배달 2건을 확인한다. 이 두 검사가 맞으면 같은 날 22건을 한 카메라로 이어 보는 순서다. 이 날짜는 기존 판과 비교하기 위한 제안이며, 현재 작업 중인 편을 중단하거나 일괄 제작을 시작하라는 뜻은 아니다.

[일일 쇼츠 인계와 12/13 Claude 반환](2026-12-12-Codex-홍달일일배달쇼츠-Claude.md) · [정밀판 실행·자료·이용 조건](2026-12-15-Codex-주행권역-디오라마-PC시안-r2-반환.md) · [시안 r2](../Planning/시스템/PLAN-SYSTEM-STATION-AREA-DIORAMA-MODULES/public-dong-daily-life.preview.r2.md) · [공용 대기열](CODEX-대기열.md)

## 지금 되는 일과 연결할 일

- **검증한 것**　중랑·동대문·광진·노원·구리 73개 행정동을 별도 Unity 6000.5.6f1 프로젝트에서 재생했다. 679개 조건, 보도 304곳, 건물 138,864동, 가상 점포 14,828곳이다. 기존 12/05 영상도 따로 있다. **정밀판으로 이 영상을 다시 녹화한 결과는 아직 없다.**
- **제작 기준**　완료 건은 전부 원래 순서로 살린다. 한 카메라가 가게 사이를 이동해 도착할 때 배달료를 누적한다. 실사 클립으로 잘라 넘기지 않는다. 취소·미션·프로모션·공제·음식값은 넣지 않는다. 이전 방문 사진은 가게 외관 참고로만 구별하고, 당일 실제 촬영이나 실주행 GPS로 표시하지 않는다. 일반 쇼츠의 편집 규칙은 `배달/premiere-control/daily-edit-policy.json`, 이 주행판 전용 선택은 위 12/13 반환을 함께 참조한다.
- **시안 확인**　[Unity 검토 프로젝트](D:/Hongdal-data/artifacts-local/diorama-routes-pc-r2/project)에서 **홍달 → 동네 산책 → 다섯 권역 재생** 또는 HongdalWindows 장면의 ▶. 1~5로 권역, M으로 동, G로 거리, K로 눈높이, B로 보도, L로 풍경, Home으로 전경을 고른다. 구리 → 교문2동 → B 네 번 → 낮과 밤에서 가상 ‘공인중개’ 끝 글자와 돌출 간판 간격을 볼 수 있다. 이 예시는 외형 기준이며 배달 위치로 대입하지 않는다. [조작 안내](D:/Hongdal-data/artifacts-local/diorama-routes-pc-r2/project/LocalReview/읽기.md)
- **범위**　`PLAN-SYSTEM-STATION-AREA-DIORAMA-MODULES` 시안 r2는 `IsolatedPreview / VisualReviewPending / NotReadyToDispatch`다. 이번 인계로 제품 구현·녹화 일괄 실행·공개가 승인되지는 않는다. 진행하던 영상 작업의 승인 범위와 잠금을 먼저 확인한다.

## 같은 PC에서 먼저 대조할 파일

아래 읽기 전용 검사에서 경로 약자를 정의한다. A는 Claude의 `~/mnt/hongdal-batch/auto`, B는 기존 `~/mnt/hongdal-windows-build-20261112/shorts-auto`에 대응한다. 실제 마운트와 지문이 일치하는지 먼저 확인한다. Claude 환경에서 D 드라이브가 안 보이면 Windows 측에서 확인할 경로와 필요한 결과만 반환한다. 프로젝트나 비공개 자료를 클라우드로 옮기지 않는다.

| 위치 | 역할 |
| --- | --- |
| [A/읽어보기.md](C:/Users/user/Documents/ChatGPT/배달/edit-kit/hongdal-batch/auto/읽어보기.md), `day_data.py`, `drive_plan.py`, `make_day.py`, `daily_render.py` | 완료 기록 → 정차 묶음 → Unity 요청 → 도착 프레임 → 배달료 표시. `fetch_clips.py`는 Windows에서 이전 방문 소재를 다룬다. |
| A의 `days/2026-12-05.json`, `days/2026-12-05-drive-plan.json`, `out/2026-12-05/만든-기록.json` | 비공개 원장 사본·정차 순서·기존 영상 결과. 파일을 그대로 읽고 주소·주문 정보·개별 위치는 문서나 공용 로그에 복사하지 않는다. |
| V의 `shorts-intro-request.json`, `shorts-drive-request.json`과 F의 `drive-marks.json`, `f-*.jpg` | 기존 요청은 `hongdal-shorts-drive.v1`, 프레임은 0부터 시작. 기존 주행 영상과 비교할 입력이다. |
| R의 `areas.tsv`, `verified.tsv`, `streets/index.json`, `buildings/`, `height-check/apply/`, `streets/`, `sign-types.tsv`, `signboard.png`, `motion-data/`, `curbs/` | 행정동 코드 10자리를 문자열로 유지한다. P만 복사하면 상위 자료가 끊긴다. 인접 동 배경은 P의 `LocalReview/인접동벽.bin`, 보도 시점은 `LocalReview/보도시점.tsv`다. |
| T의 `동네검토환경.cs`, `SagajeongDispatchBaseProof.cs`, `SagajeongDispatchPublicDong.cs`, `SagajeongDispatch거리검토.cs`, `SagajeongDispatch입면.cs`, `동네원경.cs` | 기존 산책 화면이 자료를 읽고 배치하는 경로. E의 `검산.json`과 `재생.tsv`는 해당 PC의 에디터 캐시다. 삭제됐으면 이전 결과를 새 검증으로 취급하지 않는다. |

## 12월 5일 기존 판을 다시 대조한 결과

| 항목 | 확인값과 다음 검사 |
| --- | --- |
| 건수·배달료 | 완료 22건, 취소 1건 제외, 98,930원. 정차 21회에 `idx` 0~21이 순서대로 한 번씩 들어간다. 첫 정차 2건의 합계를 한 번만 올린다. |
| 공간 | 정차 21회가 10개 행정동에 들어간다. 두 정차 사이를 기존 방식대로 약 300m 간격으로 나눈 중간 표본 63곳을 더하면 총 18개 행정동이다. 84점 전부 각 1개 경계에 포함됐다. 이는 점 대조 결과이며 경로 전체나 건물 일치의 증거는 아니다. |
| 첫 비교 | `stop=4 → 5`는 서로 다른 행정동이고 앞은 사진 파일 있음, 뒤는 없음. 구판의 `stop=5`는 777에서 시작, 903 도착, 939 직전 종료. 사진이 없는 쪽도 자연스럽게 이어지는지 본다. `stop=0`은 행정동 경계에서 약 10m 이내라 두 건의 묶음과 위치를 함께 검토한다. |
| 소재·시간 | 사진 파일이 있는 정차 11회. 파일 존재만 확인했다. 현재의 소재 사용 허용·외관·가림 확인은 별도다. 기존 주행 프레임 3,463장과 표식 21개가 연속이다. 완성 파일은 H.264, 1080×1920, 30fps, **129.93초**로 읽혔다. 12/13 반환의 71.2초는 당시 값이다. 제작 기록은 129.9초다. 이 길이를 새 판의 필수 조건으로 삼지 않는다. |

**좌표 대조 방법**　`day_data.gu_xy`가 만든 구 지도 미터를 역산해 경도 `126.94 + x / 88224`, 위도 `37.523 + y / 111320`을 얻었다. R의 `streets/index.json`과 지문이 일치한 Hongdal `artifacts/local/admin-dong-diorama-precision-r3/boundary/sources/derived-20261001.gz`의 `adm_cd2` 폴리곤에 대조했다. 실제 Unity는 `CapitalHexAt → CapitalHexDongOf`를 쓰므로 경계 부근을 포함해 선택된 코드와 대조한다. 법정동 자막·도착 동·매장 주소를 행정동 코드로 대신 쓰지 않는다. `SiGuLon/SiGuLat → SiReadOrigin/SiLocal`의 기준 원점과 위도별 축척을 확인한다. 좌표가 없거나 모호하면 미확인으로 남기며 0,0·대표 동·가장 가까운 가게로 대신하지 않는다.

## Claude가 연결할 순서

1. **편집기 입구를 분리한다.** 기존 `make_day.py prep`은 다운로드의 CMD와 요청을 다시 쓰고, CMD는 `player-base/HongdalSimulation.exe`와 `--hongdal-proof-focus=intro`를 사용한다. 반대로 T의 `동네검토환경.cs`는 에디터 인자를 교체하고 `auditlifeexplore`와 9/23 기준일을 넣는다. 기존 명령을 다시 실행하거나 `--route-root`만 붙여서는 r2가 촬영되지 않는다. 제안은 산책 ▶와 분리된 로컬 에디터 전용 주행 진입점이다. 기존 날짜·시각을 요청에서 읽고 `SagajeongDispatchShortsIntro.cs → SdDrive`에 같은 날의 요청 한 쌍을 전달한다. 산책 UI·자동 회전·고정 시각·기존 창 종료 처리는 촬영 카메라로 넘어오지 않게 한다.
2. **정밀 표현과 촬영 제어를 분리한다.** `SagajeongDispatchPublicDong.cs`의 `동시안활성`은 `!pdShorts && !siOn` 등을 요구하며 `OpenPublicDong` 안의 높이·입면·연석 준비는 `!siOn`일 때만 실행된다. `SagajeongDispatchShortsDrive.cs`는 `SetPublicDongShorts(true)`로 전환한다. 전체 조건을 풀면 카메라·시간·UI가 서로 간섭한다. 별도 촬영 경로에서 필요한 정밀 자료와 렌더링만 재사용하고, 카메라·픽업 시계·도착 강조는 주행기가 맡게 한다.
3. **기준 동과 붙인 동을 따로 확인한다.** `SiAttachDong`은 추가 동의 기본 메시를 옮긴다. 최대 40동을 읽더라도 추가 동에 r2 입면·조명·간판이 준비됐다는 뜻은 아니다. 전역 한 동 상태를 덮지 말고 동 코드별 원점·높이·입면·조명·해제 상태를 관리한다. 가까운 두 동에서 먼저 시험하고, 실제 메시를 붙인 동은 원경 벽과 중복 표시하지 않는다. 앞뒤 동의 가게를 볼 때 활성 렌더러·간판 수·빛·실제 프레임을 남긴다. 구리시 보행량은 모의값이다.
4. **실제 점포와 연출을 구별한다.** 정밀판 간판은 가상이다. 검증된 공개 매장과 보호된 이전 방문 사진만 기존 사진 판에 연결한다. 외관 제한·일치 여부·얼굴·전표·번호판을 재확인하고, 사진이 없으면 해당 매장을 지어내지 말고 확인된 위치 강조와 이름표만 쓴다. 다른 가상 상호와 겹쳐 실제 지점처럼 보이지 않는지도 본다. 주소·좌표·고객 식별자·사진의 로컬 경로는 화면과 공유 문서에 넣지 않는다.
5. **구판 재사용을 막는다.** 기존 CMD는 `drive-marks.json`이 있으면 주행을 건너뛴다. `daily_render.py`는 표식이 없으면 옛 실사 컷으로 전환하고 프레임 부족 시 반복을 끝낸다. 새 판에서는 요청·사진 목록·프레임·표식·렌더 입력·출력을 같은 비공개 판본 폴더로 묶고, 누락·구판 지문·좌표 탈락이면 결과를 보류한다. `drive_plan.py`는 좌표 없는 정차를 걸러 내므로 완료 건부터 역대조한다. `marks.stop → plan[stop].idx → deliveries[i].fee`를 사용하고 `[legStart, holdEnd)`에서 `arrive`를 기준으로 표시한다. 구판 프레임 번호는 새 판에 복사하지 않는다.

## 검산과 소유 경계

- Hongdal `C:/Users/user/source/repos/Hongdal` · `dev/mirror-integration` · `c40f229ae15d4a48a5a912d631504897c7b08373`. Unity 원본 `C:/Users/user/ssalddel` · `unity/workstream-transition` · `a57e3029ec1e52e203939d1e35e656adb4b3b0e6`. 양쪽 모두 선행 변경이 있다. Unity 원본의 `Assets/Ssalddel/WindowsGame/Runtime`에서 Intro는 수정 중, Drive는 미추적이다. 두 파일은 이번 확인 시 T의 해당 파일과 지문이 같았다. 이 사실은 전체 빌드 일치를 보장하지 않는다.
- 인계 당시 P는 에디터가 열려 있고 재생은 정지 상태다. 편집·빌드 소유와 `git status --short --branch`를 다시 확인한다. 실행 중인 Unity를 닫거나 같은 프로젝트를 동시에 열지 않는다. 감시기·예약·기존 CMD·원본·이전 영상·공유 폴더는 보존한다. `LocalReview/시안대조.patch`는 r1 검토판 기준이므로 제품에 적용하지 않는다.
- **이번 쓰기 범위**는 아래 반환 절과 대기열 상태다. 제작 시 기존 허용 범위 안에서 A의 `review-r2/<운행일>/<새 판본>/`을 비공개 작업 위치로 제안한다. 새 연결 코드가 필요하면 승인된 별도 쓰기 경로·담당과 적용 범위를 먼저 대조한다. 이 문서는 게임 본판 수정이나 외부 반출, MYBOX·틱톡 게시 지시를 포함하지 않는다. 결과물과 구매 자산의 이용 조건은 정밀판 반환을 따른다.
- 다음 PowerShell은 지금 있는 시안과 구판 기록을 읽기만 한다. 12/05 기준으로 실행해 정차 21회·완료 22건·98,930원·주행 3,463프레임을 확인했다. 새 판의 프레임 검증은 새 요청과 실제 파일로 다시 한다.

```powershell
$R = 'D:/Hongdal-data/artifacts-local/diorama-routes-pc-r2'
$A = 'C:/Users/user/Documents/ChatGPT/배달/edit-kit/hongdal-batch/auto'
$B = 'C:/Users/user/source/repos/Hongdal/artifacts/local/hongdal-windows-build-20261112/shorts-auto'
$P = "$R/project"
$T = "$P/Assets/HongdalWindows/Runtime"
$V = "$B/2026-12-05-drive"
$F = "$V/shorts-intro/2026-12-05-drive"
$E = "$P/Library/동네검토/20261215-211112-933"
$ErrorActionPreference = 'Stop'
$manifest = "$P/LocalReview/검토지문.json"
if ((Get-FileHash -LiteralPath $manifest).Hash -ne '42f33754d1d9ed72d1c2fc5cf4f8d1a680294eb48234cd821d091ad6380c8000') { throw '시안 판본 확인' }
$changes = (Get-Content -Raw -Encoding UTF8 -LiteralPath $manifest | ConvertFrom-Json).changed
foreach ($entry in $changes.PSObject.Properties) {
  $file = Join-Path $P $entry.Name
  if ($null -eq $entry.Value[1]) { if (Test-Path -LiteralPath $file) { throw $entry.Name } }
  elseif ((Get-FileHash -LiteralPath $file).Hash -ne $entry.Value[1]) { throw $entry.Name }
}
$checks = Get-Content -Raw -Encoding UTF8 -LiteralPath "$E/검산.json" | ConvertFrom-Json
if (!$checks.passed -or $checks.viewpoints -ne 679) { throw '재생 검산 확인' }
$marks = Get-Content -Raw -Encoding UTF8 -LiteralPath "$F/drive-marks.json" | ConvertFrom-Json
$plan = Get-Content -Raw -Encoding UTF8 -LiteralPath "$A/days/2026-12-05-drive-plan.json" | ConvertFrom-Json
$del = (Get-Content -Raw -Encoding UTF8 -LiteralPath "$A/days/2026-12-05.json" | ConvertFrom-Json).deliveries
$seen = @()
$fee = 0
$frame = 0
$i = 0
foreach ($m in $marks.marks) {
  if ($m.stop -ne $i -or $m.legStart -ne $frame -or $m.arrive -lt $frame -or $m.arrive -ge $m.holdEnd) { throw '정차 또는 구간 불일치' }
  foreach ($n in $plan[$i].idx) { $seen += $n; $fee += $del[$n].fee }
  $frame = $m.holdEnd
  $i++
}
if ($i -ne 21 -or $plan.Count -ne 21 -or $del.Count -ne 22 -or ($seen -join ',') -ne (0..21 -join ',') -or $fee -ne 98930 -or $frame -ne $marks.frames -or $frame -ne 3463) { throw '기존 판본과 다름' }
"기존 주행판 정차 $i / 완료 $($seen.Count) / 배달료 $fee / 프레임 $frame"
```

<details>
<summary>같은 PC의 기준 SHA-256 · 이름은 위 경로표와 대응</summary>

```text
2026-12-05.json 045766e3b9626f8045ccae2563e54e54d144e544a8ae2014e8e7f7ae81228a46
2026-12-05-drive-plan.json 2daf7a15fd972703acb5e284ac7af2692f40bceed91c4629cc8cb9c2a6b78b81
shorts-drive-request.json 819c30c9760c491aa86329a8c3062e4476d43ba964c727e6b21651df5d632219
shorts-intro-request.json be2205e1aabeadfa879db414845e10b298121f78567c38050b061a2020506eee
drive-marks.json 2ed0b9135c23bf7e202212c0d727cfaa6e182ecf890f63c9c692f0cc782008bf
만든-기록.json 33388f2578dffcbf4b8d7a4b640e6451965e04d781dff3199f5e4bba27056567
홍달-2026-12-05-배달기록.mp4 cd5f046a979c56a9d72eaf79e736aed7124c3ef21d926f0fd6080b971d95630a
검토지문.json 42f33754d1d9ed72d1c2fc5cf4f8d1a680294eb48234cd821d091ad6380c8000
verified.tsv c9cfa323f3cdbcef6a1874ddca5f0f27615a90ab8a89e250589d76174e610793
동네검토환경.cs 013ecce474beeb6296847d07e8a44d0ff864def91fa140a40ddd8f2c143070bd
SagajeongDispatchPublicDong.cs abc0a0317dbfc4836d89adf259b6e5a09a80d69c7e169c84530d9c1f8ee9285b
make_day.py ff3167241e51bebd01f182699ee1d27bd55a9cca66f3f1af6a04f745f2ca1430
daily_render.py 0e9d5a36649c4b3d4b2cf7d6a80d6dc8e0c3c470e56419c3a82c0a4e6713e45d
day_data.py 43fe4f66c5ab1dc3785899f5100b4926a1cec72d2b0836bd0f80ec926ee45c53
drive_plan.py 045d3e6d43446e9482dfc77a9c59330f62c1847a703a8d45affcf0160d50bfb8
SagajeongDispatchShortsDrive.cs c736ecd9f99bb5ce850738932f39ccf08206e2faa48e142e1d1f12f5d9cfe0b6
SagajeongDispatchShortsIntro.cs ab635a37d1c63b281b9e39af11d863462575cf3f09f0a5c6f516d5d0da142033
```

</details>

## Claude 반환 대기

이 절에 새 반환 문서 링크를 걸고 [공용 대기열](CODEX-대기열.md)의 이 행만 갱신한다. 다음을 구분해 기록한다.

- 작업일·판본·수용한 쓰기 경로와 변경 파일, 입력·출력 지문, Unity 버전과 실제 사용 장면.
- 비교한 두 정차와 묶음 정차, 기초 메시만 나온 동·누락·경계 불일치, 간판 및 조명 전후 확인, 상점 사진 사용·제외 수. 원자료는 비공개 폴더에 둔다.
- 전체 제작까지 진행한 경우 완료 인덱스 누락·중복 0, 마지막 누계 일치, `mode=drive`, 한 카메라의 전환·가림·야간 판독, 프레임 연속성·전체 디코딩·1080×1920·30fps와 소리 확인 결과. 초안·검토·공개를 구분한다.
- 중단 시 마지막 정상 정차, 최초 실패 구간과 재개 방법. 입력 확인만 한 경우 녹화·영상 제작 완료로 표시하지 않는다.
