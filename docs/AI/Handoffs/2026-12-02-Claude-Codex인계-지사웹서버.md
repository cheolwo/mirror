# Codex 인계 — 홍달 지사 웹 서버 반영 (2026-12-02 밤, Claude)

사용자 말: 「클로드가 컴퓨터 유즈를 잘 못하는 면이 있으니 코덱스한테 인계」. 남은 일은 대부분 터미널(ssh) · 브라우저 작업이다.

## 지금 상태
- 서버: 네이버 클라우드 `hongdal-web`(Ubuntu 24.04 · Micro), 공인 IP **211.233.213.16**, 주소 https://211.233.213.16.sslip.io (Caddy 자동 https).
- 서버에 떠 있는 것: 12-02 저녁판 소개 페이지(「동네별 놀러오는 방」, 카톡방 5개). **아직 새 코드가 안 올라감.**
- 저장소(`cheolwo/mirror`, 가지 `dev/mirror-integration`)에는 이미 푸시됨:
  - fcf077065 놀러오는 방을 통합방 하나씩(카톡 1 · 디스코드 1), `deploy/update.sh`
  - 33811d738 update.sh 고침(서버 소스 폴더 주인이 hongdal이라 root git이 막히던 것 → safe.directory)
  - c382845bb 시험 화면 전체 열기(`Branch:Demo=true`, `appsettings.Production.json`)
  - 08804b62d DEPLOY.md · 인수인계
- 12-02 22:00쯤 첫 update 실행은 safe.directory 문제로 바로 멈춤(`building...` 뒤 곧바로 프롬프트). 고친 판으로 **다시 한 번** 돌려야 한다.

## 할 일 (순서대로)
1. **서버 반영**
   - `ssh root@211.233.213.16` — 비밀번호는 **사용자가 직접 입력**한다(네이버 클라우드 콘솔 → 서버 → 서버 관리 및 설정 변경 → 관리자 비밀번호 확인, 인증키 `hongdal-key.pem`은 사용자 다운로드 폴더). 비밀번호를 파일 · 저장소 · 로그에 남기지 않는다.
   - 접속 뒤 `artifacts/local/hongdal-branch-web/서버/update-명령.txt`의 한 줄을 그대로 실행(놀러오는 방 링크 base64가 들어 있음 — 저장소에 올리지 않는 파일).
   - 기대: `links updated: 2 rows` → `building...`(3~6분) → `active` → `OK - … done <커밋>`.
   - `FAILED`면 함께 찍힌 `/var/log/hongdal-update.log` 끝부분으로 원인을 고친다. 고친 것은 `Hongdal.Branch/deploy/update.sh`에 반영해 푸시.
   - 성공하면 `hongdal-update.timer`가 깔려 **이후엔 푸시만 하면 10분 안에 서버가 다시 빌드**한다(`systemctl list-timers | grep hongdal`로 확인).
2. **화면 확인**: https://211.233.213.16.sslip.io
   - 맨 위 노란 띠 「시험 화면 · 모두 꾸민 자료예요…」
   - 「놀러오는 방」: 「카카오톡으로 들어가기」 · 「디스코드로 들어가기」 두 개만
   - 「지사 웹 미리 눌러 보기」 → /login에 대표 · 중랑지사장 · 기사 01~06 버튼 → 눌러서 /admin · /rider · /owner가 열리는지
   - /join은 /login으로 돌려보내져야 함(시험 화면에서는 가입 신청 닫힘)
   - 기대 화면(폰 크기, Claude가 운영 설정으로 켜서 찍음): `artifacts/local/hongdal-branch-web/서버/demo-sheet-1.png` · `demo-sheet-2.png`
3. **(사용자 승인 뒤) 비밀번호 없이 들어가게**: PC에서 `ssh-keygen -t ed25519` → 공개키를 서버 `/root/.ssh/authorized_keys`에 추가. 개인키는 PC에만. 비밀번호 로그인 끄기는 사용자에게 묻고 나서.
4. **(사용자가 hongdal.kr을 산 뒤)** 가비아 DNS: A 레코드 `@` · `www` → 211.233.213.16. Caddy는 이미 hongdal.kr · www를 받게 되어 있음(안 되면 `/etc/caddy/Caddyfile` 확인 후 `systemctl reload caddy`). 결제 · 등록자 정보 입력은 사용자가 한다.

## 지킬 것
- 키 · 비밀번호 · 토큰 · 초대 링크를 저장소에 넣지 않는다. 링크 원본: `Hongdal.Branch/Branch.Web/App_Data/real-links.txt`(gitignore), 서버 `/etc/hongdal/real-links.txt`.
- 서버 `/etc/hongdal/secrets.env`의 `Branch__DataKey`는 출력 · 복사하지 않는다(진짜로 열 때 사용자와 함께 백업).
- 진짜 `branch.db`(/srv/hongdal/data/branch.db)는 건드리지 않는다. 시험 DB는 `/srv/hongdal/data/demo/branch-demo.db`(켤 때마다 새로 만듦, 매일 새벽 4시 초기화).
- `Branch:Demo=true`는 사용자가 「진짜로 열기」를 정할 때까지 그대로. 진짜로 열 때 순서는 `Hongdal.Branch/DEPLOY.md` 0-1 · 6절.
- 돈이 드는 일(도메인 · 서버 사양 변경)은 사용자 승인 후. 지금 서버는 월 약 14,882원(부가세 별도)으로 승인됨.
- `docs/AI/Planning/**`은 고치지 않는다.

## 참고 파일
- `Hongdal.Branch/DEPLOY.md` — 0-1절(지금 단계 · 실제로 만든 자원 · update.sh · 시험 화면)
- `Hongdal.Branch/deploy/update.sh`, `Hongdal.Branch/deploy/ncloud-init.sh`
- `Hongdal.Branch/Branch.Web/Program.cs`(Demo · PublicOnly), `Branch.Infrastructure/PublicSeed.cs`
- `docs/AI/Handoffs/2026-12-02-Claude-커밋푸시-정리.md`

## 끝나면
- 이 문서 아래에 「Codex 결과」로 한 일 · 커밋 · 서버 로그 요약을 적는다.


## Codex 결과 — 2026-12-02 밤

- `hongdal-web`에서 지정된 `update-명령.txt`의 한 줄을 실행했다. 방 링크 2개를 반영했고 프로세스는 종료 코드 0으로 끝났다.
- 배포된 커밋은 `08804b62d06eed40321083133e9f9f4f7e59be83`이다. 서버 로그에서 `OK - 2026-12-02T22:36:03+09:00 done 08804b62d06eed40321083133e9f9f4f7e59be83`을 확인했다.
- `hongdal`은 `active`, `hongdal-update.timer`는 `enabled` 및 `active (waiting)`이었다. 10분 간격 타이머의 다음 실행은 22:46:14 KST로 표시됐다.
- [공개 홈페이지](https://211.233.213.16.sslip.io/)에서 노란 시험 안내 띠, 카카오톡·디스코드 입장 버튼 각 1개, 「지사 웹 미리 눌러 보기」를 확인했다.
- 시험 계정 8개를 브라우저에서 로그인했다. 대표는 `/admin` 및 `/owner`, 중랑지사장은 `/admin`, 기사 01~06은 각각 `/rider`에서 해당 화면을 확인했다. 로그아웃한 상태에서 `/join`은 `/login`으로 이동했다.
- 서버 비밀번호를 출력하거나 파일에 기록하지 않았다. 비밀번호 없는 SSH와 `hongdal.kr` 연결은 사용자 승인 대기 상태다.

## 2026-12-03 hongdal.kr 연결 (Claude)
- 사용자가 가비아에서 hongdal.kr 구매(가비아 네임서버). A 레코드 @ · www · app → 211.233.213.16 (TTL 1800).
- 사용자가 직접 `systemctl restart caddy` 실행 → https://hongdal.kr · https://www.hongdal.kr 200, Let's Encrypt 인증서(만료 2027-03-03, Caddy 자동 갱신).
- 남은 것: app.hongdal.kr은 Caddyfile에 없음 → 소개 페이지(hongdal.kr)와 지사 웹 시험판(app.hongdal.kr) 나누기. 비밀번호 없는 SSH는 아직 미설정.
- (14:45) 주소 나누기 끝. 앱 하나를 두 번 띄움(코드 수정 · 푸시 없음):
  - `hongdal.service`(5000, `Branch:Demo=true`) → `app.hongdal.kr` · `211.233.213.16.sslip.io` = 지사 웹 시험판.
  - 새 `hongdal-public.service`(5001) → `hongdal.kr` · `www` = 소개만. `EnvironmentFile=/etc/hongdal/secrets.env` 다음에 `/etc/hongdal/public.env`(URLS 5001 · `Branch__Demo=false` · `Branch__PublicOnly=true`). `PartOf=hongdal.service`라 `update.sh`의 `systemctl restart hongdal` 때 같이 재시작.
  - Caddyfile 백업 `/etc/caddy/Caddyfile.before-split-20261203`. 확인: hongdal.kr 200(시험 띠 없음, /login → / 302), app.hongdal.kr · /login 200.
  - 비밀번호 없는 SSH: 키 `claude-hongdal-web`(PC `edit-kit/private/ssh-hongdal-web/`, git · 클라우드 반출 금지)를 root `authorized_keys`에 사용자가 등록.
- (21:59) 홈 문구 「배민 배달하다 심심할 때 놀러오는 곳」 → 「배달하다 심심할 때 놀러오는 곳」(사용자 요청). PC `Hongdal.Branch/Branch.Web/Components/Pages/Home.razor` 12행 고침(아직 커밋 · 푸시 안 함) + 서버 src에 같은 수정 후 직접 publish · 교체(`/root/hotpatch.sh`). **다음 푸시에 이 수정이 빠지면 서버 자동 갱신(git reset --hard) 때 옛 문구로 돌아감.**

## 2026-12-13 Codex 운영 인계 확인

- 가비아 네임서버에서 `hongdal.kr`, `www.hongdal.kr`, `app.hongdal.kr`이 NCP 공인 IP `211.233.213.16`으로 응답했다. 세 주소와 기존 `sslip.io`에 HTTPS 200, Caddy 응답과 신뢰되는 인증서를 확인했다. `http://hongdal.kr`은 HTTPS로 308 이동했고, 대표·시험판 도메인의 현재 인증서 만료일은 2027-03-03이다.
- [공개 홈페이지](https://hongdal.kr/)에서 수정된 「배달하다 심심할 때 놀러오는 곳」 문구가 보인다. 모집과 일반 로그인은 「오픈 미정」이고, 비로그인 신청 관리는 첫 화면으로 이동한다. [시험판](https://app.hongdal.kr/)에서는 대표 시험 계정으로 로그인해 관리와 기사님 신청 화면을 열었다. 신청은 0건, 시험 로그인 확인 뒤 나갔다.
- **점검 순서.** 가비아의 DNS 관리툴에서 A 레코드와 변경 이력 확인 → NCP VPC의 Server·Public IP에서 `hongdal-web` 확인 → 서버에서 Caddy, 공개용 `hongdal-public.service`, 시험용 `hongdal.service`, 갱신 타이머 상태와 배포 커밋 확인. 갱신 스크립트는 소스를 원격 판본으로 맞추고 서비스를 재시작하므로 조회에는 사용하지 않는다. [가비아 DNS](https://customer.gabia.com/faq/detail/2929/2932) · [NCP 서버](https://guide.ncloud-docs.com/docs/server-manage-vpc) · [NCP 공인 IP](https://guide.ncloud-docs.com/docs/server-publicip-vpc) · [배포 안내](../../../Hongdal.Branch/DEPLOY.md)
- **인증과 남은 증거.** 가비아·NCP 콘솔은 로그인을 요구했다. 기존 SSH 키는 Windows 파일 권한으로 OpenSSH가 거부했고, 권한을 제한한 임시 사본을 만드는 진단은 자동 승인 검토에서 실행이 차단됐다. 서버 내부 서비스 상태와 실제 배포 커밋은 인증된 접속에서 확인한다.
- **카카오톡 단건 시험.** 사용자가 팝빌을 거치지 않는 방향을 지정해 기사 신청 알림을 로컬에서 NCP SENS Biz Message로 연결했다. 가상 HTTP의 서명·접수·수신 결과 조회와 지사 웹 시험 106개가 통과했고 웹 빌드도 성공했다. NCP 사업자 계정, 등록된 카카오 비즈니스 채널, 승인 템플릿, 발송 권한을 확인한 뒤 지정 번호에 한 건만 시험한다. 실제 발송과 서버 반영은 아직 없다. [알림톡 운영 설정](../../../Hongdal.Branch/DEPLOY.md#2-1-새-기사-신청-대표-알림톡)
