# 지도 선분과 주행영상 연결 인계

2026-12-01 · Codex → Claude · 같은 PC의 기존 자료 확인과 재현 검토

사용자가 찾는 작업은 Windows **길 구간 검토** 앱과 Premiere에 남아 있다. 지도의 도로를 고유 ID가 있는 선분으로 나누고, 영상에서 확인한 부분의 시작·끝을 해당 선분에 연결했다. 여러 날 찍은 영상도 같은 선분 아래 모아 비교할 수 있다. 별도로 이 자료를 디오라마 제작에 참고하는 Unity 시안도 만들어 두었다.

## 먼저 열 것

로컬 배달 작업공간의 기준 경로는 `C:/Users/user/Documents/ChatGPT/배달`이다. 아래 경로는 이 폴더를 기준으로 읽는다. 같은 PC에서 `current-review.json`의 실제 파일 경로와 SHA-256을 확인하면 당시 판본을 찾을 수 있다.

| 보고 싶은 것 | 열 파일 또는 위치 |
| --- | --- |
| 지도에서 선분·관련 영상 찾기 | Windows 바탕 화면의 **길 구간 검토**. 판본은 `edit-kit/private/riding-review-desk/current-review.json`의 `desktopApplication`과 `runtimeConfig`. 2026-12-01 확인 당시 `20261024-r38-ai-number-order-0110`이며 EXE와 바로가기가 있다. |
| 사용자가 저장한 Premiere 작업본 | `검토할_주행영상/06_지도에_연결된_선분모음/확인된_39개부분_선분별모음.lnk`. 실제 대상은 `검토할_주행영상/내가_저장한_작업본/선분모음_내검토.prproj`다. 전체 원본 검토본은 같은 폴더의 `전체339_내검토.prproj`다. |
| 선분과 영상 시간의 연결 JSON | `edit-kit/private/segment-video-collections/current-review.json`의 `catalog`. 현재 `20261023-r3-route-continuation/library-r1/segment-video-collections.private.json`을 가리킨다. 같은 포인터의 `nativeProject`는 생성 당시 별도 보존 작업본이다. |
| SQLite 조회 | 같은 포인터의 `analysisDatabase`. 현재 `20261023-r3-route-continuation/census-r1/segment-video-analysis.sqlite3`. `confirmed_core.segment_id → segment.id`와 `confirmed_core.sha → source.sha`로 연결한다. `candidate_route_group`과 `candidate_membership`은 후보 조회에 쓴다. |
| 도로 선분 도형·코드·갈림점 | `edit-kit/private/jungnang-road-segmentation/current-review.json`의 `topology`, `registry`, `junctionGraph`. 인접 지역은 `edit-kit/private/regional-road-segmentation/current-review.json`의 `catalogManifest`. 앱이 실제 읽는 판본은 앱 포인터의 `runtimeConfig`를 우선 확인한다. |
| 운영 안내 | `edit-kit/riding-vlog/Windows-지도검토앱-사용절차.md`, `지도클릭-프리미어마커-검토절차.md`, `매일-영상접수에서-디오라마까지.md`. 구현은 `premiere-control/road-review-desktop/`, `jungnang_road_segmentation.py`, `regional_road_segmentation.py`, `segment_video_alignment.py`, `segment_video_collection.py`, `road_segment_video_bindings.py`에서 찾는다. |

## 연결 구조와 확인 범위

- 길의 형상은 `segmentId`, 화면용 번호는 `segmentCode`, 선형과 갈림점은 도로 자료의 판본으로 관리한다. 중랑 13,154선분과 동대문구·광진구 군자동 및 중곡동·노원구 공릉동 19,934선분이 지역별 자료에 저장돼 있다. 합계 33,088은 도형 수이며 지역 사이의 연속 연결과 차량 통행 가능성은 별도 확인이 필요하다. 이전 도로 자료의 코드가 새 지도에서도 같은 선형인지 `geometryHash`와 자료 판본을 대조한다.
- 영상은 `sourceSha256`으로 식별한다. 확인 기록은 `confirmedOccurrences`의 `segmentId`, `sourceInTicks`·`sourceOutTicks`, `sourceInFrame`·`sourceOutFrame`을 함께 읽는다. 한 촬영본이 여러 선분에 쓰이고, 한 선분도 여러 촬영본을 가질 수 있다. `candidateRouteGroups`의 시간은 여러 선분을 같이 대조한 관측창이다. 선분마다 시작·끝을 나눠 주려면 원본 장면과 시점을 다시 확인해야 한다.
- 현재 연결 대장에는 원본 339개, 선분 108개, **확인된 부분 구간 39건**(고유 선분 29개·고유 원본 25개), 후보 묶음 98개, Premiere 선분 모음 시퀀스 32개가 있다. 선분 전체 통과와 원본 전체 경로 확정 건수는 각각 0이다. 39건은 이 보존 대장의 집계이며 앱의 새 사용자 승인 저장소를 뜻하지 않는다.
- 연결 JSON·SQLite·생성 Premiere 프로젝트의 포인터 지문이 일치했고, SQLite `quick_check`도 통과했다. 별도로 만들어 둔 부분 영상 9개는 파일과 SHA-256을 모두 확인했다. 연결 대장에 적힌 원본 경로는 고유 25개 중 9개, 부분 기록 기준 39건 중 18건에서 현재 파일이 확인됐다. 다른 경로에 있는 원본을 쓰려면 저장된 원본 SHA-256으로 동일성을 확인한다. Premiere 재생, 전체 원본 디코딩과 앱 실행은 이번 확인 범위 밖이다. `localhost:8791`은 점검 당시 대기 중인 서비스가 없었으며, 앱을 열면 기존 검토 화면을 시작하는 절차를 위 안내에서 볼 수 있다.

## 디오라마에 쓰던 방식

- 기존 결정은 영상을 제작자용 근거로 활용하는 것이다. `edit-kit/디오라마-연결.md`를 따른다. 공유용 방문 데이터 `delivery-visits.v2.json`은 방문·매장 정보를 다루며, 영상 경로와 편집 시각은 배달 작업공간의 비공개 자료가 소유한다.
- 10월 26일 Unity 시안은 원본 코드 `0111`의 실제 시점 84.017~93.026초를 세 선분 **후보**와 대조하고, 같은 화면에서 매장 3곳의 외관을 비교했다. `edit-kit/private/video-diorama-demo/current-review.json`의 `report`·`video`는 HTML과 무음 검토 MP4를 가리킨다. 두 파일의 지문을 이번에 확인했다. 당시에는 Editor의 임시 PreviewScene으로 렌더했다. [r112 변경 기록](../../Changes/2026-10-26-video-segment-diorama-demo-r112.md)
- 그 다음 시도는 `edit-kit/private/video-diorama-integration/current-review.json`이다. 기존 자료 한 묶음으로 대상 3곳의 비공개 표시와 결과 환류를 검증했다. 현재 정본 지도에 반영한 건수는 0이고 게임 내 사용자의 실제 입력과 재생은 검증 대기다. [r118 변경 기록](../../Changes/2026-10-26-video-diorama-integration-r118.md)
- 당시 Unity 코드는 같은 PC의 별도 작업본 `C:/Users/user/ssalddel`(확인 시점 HEAD `67c04fa`)에 있다. `Assets/Ssalddel/Editor/사가정영상선분디오라마DemoCapture.cs`와 `사가정영상건물BindingGate.cs`부터 본다. 별도 `Assets/Ssalddel/RoadReviewGame/` 시제품의 `road-review-game/current-review.json`은 독립 실행판 빌드와 Play Mode 확인을 대기로 기록한다.

## Claude가 이어받아 먼저 확인할 한 건

1. 연결 대장의 원본 코드 `0106`과 선분 `R007-S0018`을 찾는다. 대장·일치하는 선분 도형·원본 경로·파생 영상이 있는 5.005초의 기존 부분 구간이다. 표의 절차대로 앱과 작업본을 읽기 확인하고, `physicalMedia`와 해당 선분의 도형 지문 및 현재 재생 보호 조건을 대조한 뒤 그 영상 부분을 찾을 수 있는지 기록한다. 기존 승인 기록과 Premiere 마커는 그대로 둔다.
2. 비교 사례로 Unity 시안의 `0111`을 열어, 같은 관측창에 연결한 후보가 앱·SQLite에서 확인된 부분과 어떻게 다르게 표기되는지 확인한다. 필요하면 현재 Unity 지도의 도형 판본과 대조한다.
3. 반환에는 앱에서 찾았는지, 원본 또는 파생본이 실제로 재생됐는지, 현행 Unity 지도와 대응하는지를 각각 적는다. 이후 넓힐 경우 기존 대장과 현재 지도 ID를 대조한 뒤 진행한다. 주행 기록은 내부 검토용으로 다루며 영상·개인 경로를 공개 빌드나 공유 자료로 옮기는 일은 별도 범위다.

이번 인계의 기준은 Hongdal `dev/mirror-integration`의 확인 시점 HEAD `5d7b11158`와 위 PC의 로컬 자료다. 이번 작업은 저장 경로·지문·SQLite 대조까지다. 새 디오라마 규칙 후보 없음.
