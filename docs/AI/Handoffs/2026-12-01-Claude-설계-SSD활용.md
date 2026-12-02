# 설계 — 새 SSD(D:) 활용 전략 (2026-12-01 10:43 · Claude)

> 사용자(10:28): SSD 새롭게 연결했는데 어떻게 이용할지 전략을 … 디오라마 관련한 이쪽은 다 SSD 쪽으로 넘겨도 괜찮을 것 같기도 하고.

## 지금
- **C:** 929 GB 중 888 GB 사용 · **여유 42 GB(96%)**. 전국 굽기는 15 GB 아래에서 멈춘다.
- **D:** 932 GB · 비어 있음.
- 전국 굽기 P5: 137곳 중 109곳 끝 · 남은 27곳(약 394동). 시군구당 약 0.6 GB → 끝나면 C 여유 약 28 GB 예상(아슬아슬하지만 멈추지는 않음).
- 폴더 크기 재기(`D:\_claude-scan`)는 연결 폴더를 통해 느려 아직 도는 중 — 옮길 때 Windows 쪽에서 다시 잰다.

## 나누는 기준
| 두는 곳 | 무엇 | 까닭 |
|---|---|---|
| **C** (작고 자주 바뀜) | 코드 저장소(Hongdal · ssalddel), Unity 프로젝트 · Library, Unity 편집기, 빌드 감시기와 **마지막** 빌드, 게임 Resources 팩 | 빌드 속도 · git · 경로가 코드에 박혀 있음 |
| **D** (크고 다시 만들 수 있거나 보관) | 동 디오라마 굽기 결과 전부(`dong-bake-*` · 농촌 땅 층 · 미리보기), 공공자료 원본(public-data의 큰 zip · sqlite), 지난 빌드 · 릴리스 · 촬영, 다운로드 폴더의 큰 zip · 배달 영상 | 용량 대부분 · 거의 읽기만 |

## 옮기는 법 — 옮긴 뒤 원래 자리에 「바로 가기 폴더」(Windows 디렉터리 정션)
- 옮긴 폴더를 D로 보내고 C의 같은 경로에 정션을 둔다 → 굽기 실행기 · 도구 · 문서 링크가 경로를 바꾸지 않고 그대로 돈다(예: 실행기가 쓰는 `dong-bake-gyeonggi-20261118-r1\codex-python`).
- 옮기기는 Windows 쪽 스크립트(robocopy로 복사 → 파일 수 · 크기 대조 → 원본 정리 → `mklink /J`)로 한다. 연결 폴더를 거치면 너무 느리다. 폴더마다 기록(`D:\Hongdal-data\move-log\`).
- 지우는 일은 복사 대조가 맞은 뒤에만.

## 차례
1. **지금 바로(안전)**: 끝난 옛 굽기 폴더(`dong-bake-seoul-*` · `jungnang-*` · `sajik` · `gyeonggi-r1` 등, 전국 굽기가 지금 쓰지 않는 것)와 지난 빌드 · 릴리스 · 촬영 → D + 정션.
2. **다운로드 정리**: 큰 zip(건축물대장 · 강원 · 상가 등)과 영상 → `D:\Hongdal-data\downloads-archive`(정션 없음, 목록만).
3. **public-data 큰 원본** → D + 정션.
4. **전국 굽기가 P5를 마친 뒤**(약 하루): `dong-bake-national-20261120-r1` 전체 → D + 정션, P6 · P7은 D에서.
5. **앞으로의 굽기**(목적별 굽기 · 농촌 판 보정 · 정밀화)는 처음부터 D에 쓴다(`D:\Hongdal-data\bake\…`).
6. 바깥 보관(MYBOX)은 그대로 — 같은 PC 안의 D는 백업이 아니다.

## 지킬 것
- 도로명주소 · 내비게이션DB · 굽기 입력(modules · extras)은 「PC 밖 반출 금지」. **D가 PC 안 SSD면 그대로 옮겨도 되고, 들고 다니는 외장 SSD면 이 자료는 C에 남기거나 D를 PC에 붙여 둔 채로만 쓴다.**
- OpenDART · Codex 조사 폴더는 범위 밖(손대지 않음).

## 정할 것
1. D는 PC 안 SSD인가, 들고 다니는 외장 SSD인가? (보안각서 자료를 옮길지가 갈린다)
2. 1단계(끝난 옛 굽기 · 지난 빌드)를 지금 시작할까? (가안: 예 — 전국 굽기가 쓰는 폴더는 건드리지 않음)

## 1단계 결과 (11:01)
> 사용자(10:48): D가 PC 안에 SSD라서 옮겨서 C에 용량을 확보를 더 했으면 좋겠어.

- 크기 재기(Windows 스크립트) → 이 저장소 둘레 후보 790개 · 187 GB. C의 나머지 약 700 GB는 이 범위 밖(시스템 · 프로그램 · 사용자 폴더).
- 옮김: `artifacts/local/ssd-move-20261201/`(`ssd-move.ps1` scan · move, `move-list.txt`), 기록 `D:\Hongdal-data\move-log\`(move-status.txt · robocopy 로그).
- **41개 중 40개 끝**: 폴더 37개는 D(`D:\Hongdal-data\artifacts-local\…` · `home\…` · `downloads-archive\…`)로 옮기고 원래 자리에 정션, 다운로드의 큰 파일 3개(DJI 영상 둘 · 건축물대장 zip)는 `D:\Hongdal-data\downloads-archive`로만.
- **C 여유 44.7 GB → 118.5 GB** · D 여유 844 GB.
- 실패 1: `artifacts/local/validation` — 사본이 원본보다 파일 2개 적음(정션 같은 연결 파일로 보임) → 원본을 지우지 않고 C에 그대로 둠. D에 사본(10.7 GB)이 남아 있음 — 원인 확인 뒤 정리.
- 알아 둘 것: Windows 프로그램(Unity · 파이썬 · 탐색기)은 정션을 그대로 따라가지만, Claude의 연결 폴더(리눅스 쪽)에서는 정션 너머가 열리지 않는다 → 옮긴 폴더는 `D:\Hongdal-data\…`로 직접 연다.

## 다음
- 2단계(전국 굽기 P5가 끝난 뒤): `dong-bake-national-20261120-r1`(33 GB) · `hongdal-unity-claude-20261112/dong-bake-gyeonggi-20261118-r1`(10.5 GB, 실행기의 파이썬이 들어 있음) · 굽기가 읽는 public-data(약 7 GB) · juso · 다운로드의 내비게이션DB(4 GB) → 약 55 GB 더.
- 3단계(사용자 허락 뒤): 저장소 밖 큰 폴더 크기 재기(Documents · AppData · .cache · Videos 등) — 읽기만 하고 목록을 보인다.
- 새 굽기는 처음부터 `D:\Hongdal-data\bake\`에.

## 2 · 3단계 결과 (11:45)
> 사용자(11:13): 진행해줘봐. 3단계도.

- 굽기는 이미 12-01 01:20 PC 로그오프로 멈춰 있었다(「실패 28」, 종료 코드 3221226091 · P5 109/137). 그래서 기다림 없이 바로 옮김(`ssd-move.ps1 -Mode chain`).
- 1b(1단계에서 `$list` · `-List` 이름 겹침으로 건너뛴 것) + 2단계 전부 끝: 전국 굽기 · 경기 굽기(파이썬 포함) · 굽기용 public-data 11개 · juso · 다운로드 내비게이션DB(폴더 정션 + 7z). `fail` 줄 없음. chain-done 11:37.
- **C 여유 118.5 → 180 GB** · D 여유 782 GB.
- 굽기 다시 띄움(11:40, `Downloads\hongdal-bake-restart-20261201.cmd`):
  - 설정의 상대 경로 `../../../../../../../../ssalddel`가 D 쪽에서는 `D:\ssalddel`이 되므로 `D:\ssalddel` → `C:\Users\user\ssalddel` 정션을 만듦.
  - `tools-r2/prepare_official.py`: 입력이 C · D로 갈리면 `os.path.relpath`가 ValueError → 그때만 절대 경로로 적는 `_rel_or_abs` 추가(원본 `claude-runner/bak-20261201/`). 고치기 전 3개 시군구(12130 여수 · 12860 진도 · 12850 완도)가 입력 준비에서 실패 — 이번 차례가 끝난 뒤 한 번 더 띄우면 「대기」로 남은 것을 다시 굽는다.
  - 48880 거창군부터 입력 준비 통과.
- 3단계(저장소 밖, 읽기만): `sizes2.csv`. 큰 것 — `.codex` 395 GB · `AppData\Local\Docker` 136 GB · `Documents\ChatGPT` 112 GB · `.android` 49 GB · Adobe 31 GB · Unity 에디터 25 GB · `AppData\Local\Claude-Data` 18.5 GB · Temp 18 GB · `Documents\학당영상` 14 GB. 옮기기 전에 사용자에게 묻는다.

## C · D 쓰임 나누기 (12:05)
> 사용자(11:57): 가장 큰 거부터 진행해줘도 괜찮지. 근데 마냥 옮기기만 하는 게 아니라 효율적으로 C랑 D를 이용을 할 생각이라서 그런 것들에 대해서 좀 고려를 해줬으면 좋겠네.

- 디스크: C = Crucial E100 NVMe(빠름) · D = Samsung 870 EVO SATA(약 550 MB/s). → **C는 자주 읽고 쓰는 것, D는 크고 덜 건드리는 것.**
  - C: Windows · 프로그램 · Unity 프로젝트와 Library(ssalddel) · 지금 빌드 · 앱이 지금 쓰는 자료 · 돌아가는 Docker.
  - D: 끝난 굽기 · 공공자료 원본 · 지난 빌드 · 에뮬레이터 이미지 · 영상 원본과 내보낸 것 · 오래된 세션. 전국 굽기(계산이 무겁고 디스크는 덜 탐)도 D로 충분.
  - D 폴더: `D:\Hongdal-data\`(홍달 자료) · `D:\Apps-data\`(프로그램 저장소 — android · codex · docker). C는 여유 20% 이상 유지.
- 바로 잡음: 앞의 `.codex 395 GB`는 정션을 따라가 겹쳐 센 값. 정션을 건너뛰고 다시 재니(`ssd-scan3.ps1` → `sizes3.tsv` · `disks.txt`) 39 GB(세션 22 GB · thread_history 7 GB · worktrees 3 GB).
- 실제 큰 것(GiB): Docker vhdx 127 · `Documents\ChatGPT\배달`(edit-kit 98, 오늘도 씀) · `.android\avd` 45 · `.codex` 37 · Temp 16 · hiberfil 12.7 · pagefile 8.5.
- 한 것: `.android\avd`(에뮬레이터 6개, 마지막 10-26) → `D:\Apps-data\android\avd` + 정션. **C 여유 224.8 GB** · D 736.5 GB.
- Docker 속(`docker-df.txt`, 읽기만): 이미지 22 GB + 볼륨 34 GB ≈ 56 GB인데 디스크 파일은 127 GiB → 약 70 GB가 빈자리(vhdx는 줄어들지 않음). 컨테이너 135개 중 7개 실행 중(DB · 영상 검색 등), 128개는 멈춤(3~7주 전 시험).

## 자주 쓰는 것 C · 덜 쓰는 것 D (12:20)
> 사용자(12:08): 그렇게 정리를 해줘봐. 자주쓰는 거는 C로 덜 쓰는 것들은 D로

- 규칙: 0.3 GB 이상 · 마지막으로 쓴 지 14일 넘은 폴더 → D, 원래 자리에 정션(`ssd-step7.ps1`, 고른 표 `step7-pick.txt`). 덜 쓰는 문서는 `D:\Archive\Documents\…`.
- 44개 옮김 · 실패 0: `배달\edit-kit\private`의 지난 작업(longform-production 35 GB 등) · edit-kit의 10월 묶음 · 공유용/이전공유본/확정본 · `학당영상` 13 GB · `APK-보관`. 이번 주에 쓴 폴더는 C에 그대로. 영상·작업물은 `.gitignore` 대상이라 git과 무관.
- **C 여유 224.8 → 333.8 GB** · D 626.9 GB.
- Docker 디스크 압축(`Downloads\hongdal-ssd-8-docker-compact-20261201.cmd`, 관리자): Claude가 실행하는 것은 막혀서 사용자가 직접. 지우는 것 없음 · Docker가 몇 분 멈췄다 다시 켜짐. 결과 `docker-compact-status.txt`.
- 남은 것: `.codex` 7~10월 세션(약 17 GB)은 Codex를 닫았을 때. Temp는 7일 넘은 것이 0.2 GB뿐이라 둠. 최대 절전 파일(12.7 GB)은 사용자 판단.
