# 홍달 앱 서버에 올리기 · 백업 · 열쇠 보관

2026-12-01 작성. 결정: **웹 앱**(기사님은 링크 → 「홈 화면에 추가」), 서버는 **네이버 클라우드 Micro**(국내 · 첫 1년 서버비 무료, 공인 IP 별도), 주소는 `.kr` 하나.

## 0. 먼저 정해 둘 것
- 주소 이름: 예) `hongdal.kr` (연 1~2만 원)
- 네이버 클라우드 가입 시기: 「1년 무료」는 결제 정보를 넣은 달부터 셈. 12-02에 소개 페이지부터 지금 열기로 정함.

## 0-1. 지금 단계: 소개만 열기 (2026-12-02 결정)
사용자 결정: 영상 → 놀러오는 방 → 지사를 하나씩. 그래서 **먼저 소개 페이지만** 연다(가입 · 로그인 · 관리 화면은 닫힘, 기사님 개인정보 안 받음).
- 켜는 값: `Branch__PublicOnly=true`. 빈 DB면 `PublicSeed`가 지사 이름과 놀러오는 방 링크(`Branch__LinksFile`)만 넣는다(계정 없음).
- 서버 만들기: 네이버 클라우드 콘솔 → Server 생성(Ubuntu 24.04 · Micro · 공인 IP 새로 할당 · ACG에 80 · 443 · 22 허용) → **Init Script**에 `artifacts/local/hongdal-branch-web/서버/ncloud-init-붙여넣기용.sh`(저장소용 `deploy/ncloud-init.sh`에 링크를 채운 것)를 넣는다.
- 콘솔 Init Script는 영문(ASCII)만 받는다 → 놀러오는 방 링크는 base64로 넣는다(`LINKS_BASE64` 자리).
- 열리는 주소: `hongdal.kr` · `www.hongdal.kr` · `공인IP.sslip.io`. 주소를 사서 A 레코드(@ · www)를 서버 공인 IP로 걸면 Caddy가 알아서 https를 붙인다.
- 2026-12-02 실제로 만든 것: VPC `hongdal-vpc`(10.0.0.0/16) · Subnet `hongdal-public`(10.0.1.0/24, Public) · Init Script `hongdal-branch-init` · 서버 `hongdal-web`(Micro, 반납 보호) · 공인 IP 211.233.213.16 · 인증키 `hongdal-key` · ACG 기본에 80 · 443 열고 3389 닫음. 이 계정은 Micro 무료 기간이 끝나 월 약 14,882원(부가세 별도).
- 확인: 서버에서 `cat /srv/hongdal/OPENED.txt`, 기록은 `/var/log/hongdal-init.log`.
- 놀러오는 방(12-02 밤 결정): 홈페이지에는 **통합방 하나씩만**(카톡 「홍달 · 배민 기사님 놀러오는 방」 1 · 디스코드 서버 1). 동네별 카톡방은 그대로 두되 홈페이지에서는 뺐다. 링크 파일이 있으면 켤 때마다 `PublicSeed`가 카톡 · 디스코드 링크를 파일에 맞춘다.
- 서버 고치기(`deploy/update.sh`): 처음 한 번만 서버에 root로 들어가 `curl -fsSL https://raw.githubusercontent.com/cheolwo/mirror/dev/mirror-integration/Hongdal.Branch/deploy/update.sh | bash -s -- <링크 base64>`. 링크 파일을 바꾸고, 새로 빌드해 성공할 때만 바꿔 끼우고, **10분마다 가지가 바뀌었으면 스스로 다시 빌드하는 타이머**를 깐다 → 그 뒤로는 푸시만 하면 사이트가 바뀐다(기록 `/var/log/hongdal-update.log`). 링크만 바꿀 때는 같은 명령을 다시 돌린다.
- 시험 화면으로 전체 열기(12-02 밤 결정): `appsettings.Production.json`의 `Branch:Demo=true`. 진짜 `branch.db` 옆 `demo/branch-demo.db`를 켤 때마다 새로 만들고(DevSeed 꾸민 자료), 들어가기 화면에 대표 · 지사장 · 기사 시험 계정 버튼, 가입 신청 닫힘, 디스코드 보내기 끔, 업로드는 `demo/uploads`(켤 때 비움), 매일 새벽 4시에 앱을 끄고 systemd가 다시 켜며 처음으로. `PublicOnly`보다 앞선다.
- 가입을 열 때: `Branch:Demo`를 false로, 그리고 1번 열쇠를 서버의 `/etc/hongdal/secrets.env`에서 꺼내 두 곳에 보관 → 마이그레이션 · 처리방침 빈칸 · 대표 계정 → `Branch__PublicOnly=false`.

## 1. 개인정보 열쇠 만들기 · 보관 (가장 중요)
계좌번호 · 실명 · 전화 · 외국인등록번호는 이 열쇠로 잠가서 저장한다.

- **잃으면** → 저장된 계좌 · 실명을 아무도 못 읽는다(백업이 있어도 못 읽음). 기사님 전원에게 다시 받아야 함.
- **새면** → 백업 파일을 가진 사람이 개인정보를 읽을 수 있다.

만들기(서버에서 한 번):
```
openssl rand -base64 32
```
보관(두 곳, 서버와 다른 곳):
1. 비밀번호 관리 앱(예: 휴대폰 · PC의 비밀번호 관리자)
2. 종이에 적어 집 금고 · 서랍 등

저장소(git) · 카톡 · 메일 · 사진에는 절대 넣지 않는다. 열쇠는 한 번 정하면 바꾸지 않는다(바꾸면 예전 자료를 못 읽음).

## 2. 서버 준비 (Ubuntu 24.04, Micro: CPU 1 · 메모리 1GB)
PC에서 앱 묶기(.NET 설치 없이 도는 한 덩어리):
```
dotnet publish Hongdal.Branch/Branch.Web -c Release -r linux-x64 --self-contained -o publish/branch
```
서버에 올리기: `publish/branch` 폴더를 `/srv/hongdal/app` 으로 복사(scp 등).

비밀 값 파일 `/etc/hongdal/secrets.env` (권한 600, 주인 root):
```
ASPNETCORE_ENVIRONMENT=Production
ASPNETCORE_URLS=http://127.0.0.1:5000
ConnectionStrings__Branch=Data Source=/srv/hongdal/data/branch.db
Branch__DataKey=<1번에서 만든 열쇠>
Popbill__LinkId=<팝빌 가입 뒤>
Popbill__SecretKey=<팝빌 가입 뒤>
Popbill__CorpNum=<사업자번호 숫자만>
Popbill__IsTest=false
```

늘 켜 두기 `/etc/systemd/system/hongdal.service`:
```
[Unit]
Description=Hongdal branch web
After=network.target

[Service]
WorkingDirectory=/srv/hongdal/app
ExecStart=/srv/hongdal/app/Branch.Web
EnvironmentFile=/etc/hongdal/secrets.env
User=hongdal
Restart=always

[Install]
WantedBy=multi-user.target
```
```
sudo systemctl enable --now hongdal
```

## 2-1. 새 기사 신청 대표 알림톡

첫 화면의 기사 모집 신청(`/apply`)에서 처음 저장한 건마다 같은 거래 안에서 발송 대기 한 건을 만든다. 입력 오류·수정 신청·기존 데이터에는 새 대기 건이 생기지 않는다. 대표가 신청 관리(`/applicants`)에서 발송 대기·결과를 확인한다. SENS 접수 응답의 메시지 ID로 수신 상태를 조회한다. ID 없이 응답이 끊긴 건은 확인이 필요한 상태로 기록하고 자동으로 다시 보내지 않는다.

네이버클라우드 SENS의 Biz Message 프로젝트에 사업자 인증된 카카오톡 채널을 등록하고, 아래 문구와 `신청 관리` 웹 링크 버튼을 템플릿으로 검수받는다. 모바일·PC 버튼을 실제 운영에 쓸 홍달 HTTPS 주소의 `/applicants`로 설정한다. 신청자 정보는 본문에 넣지 않으며, 신청 내용은 홍달에서 로그인한 뒤 확인한다. [채널 등록](https://guide.ncloud-docs.com/docs/sens-ktchannel) · [템플릿 등록](https://guide.ncloud-docs.com/docs/sens-attemplate) · [SENS 알림톡 전송](https://api.ncloud-docs.com/docs/sens-alimtalk-send)

```text
홍달 기사님 신청이 접수됐습니다.
신청 관리에서 내용을 확인해 주세요.
```

채널과 템플릿 승인, 수신번호와 발송 요금을 확인한 뒤 서버 비밀 설정에 넣는 값이다. 프로젝트에 필요한 조회·발송 권한의 SENS API 키를 사용한다. 실제 모집과 로그인(`Branch__ApplyOpen`, `Branch__LoginOpen`)이 열린 운영 환경에서만 자동 발송한다. [SENS 권한](https://guide.ncloud-docs.com/docs/sens-subaccount)

```ini
Branch__ApplicationAlimtalk__Enabled=true
Branch__ApplicationAlimtalk__ServiceId=<Biz Message 서비스 ID>
Branch__ApplicationAlimtalk__ChannelId=<@로 시작하는 채널 검색용 ID>
Branch__ApplicationAlimtalk__TemplateCode=<승인된 코드>
Branch__ApplicationAlimtalk__AccessKey=<SENS API Access Key>
Branch__ApplicationAlimtalk__SecretKey=<SENS API Secret Key>
Branch__ApplicationAlimtalk__RecipientPhone=<대표 카카오톡 수신 번호>
Branch__ApplicationAlimtalk__ApplicantsUrl=<승인 템플릿과 같은 홍달 HTTPS 신청 관리 주소>
```

처음 활성화할 때는 신규 신청 대기 건을 확인한다. 설정 전이라도 새로 접수된 신청은 대기열에 남을 수 있다. 모집을 열기 전 단건 시험은 승인된 템플릿과 지정 번호로 SENS API에서 진행한다. 접수(HTTP 202), 수신 성공, 휴대폰 알림 확인을 각각 기록한다. API와 콘솔의 발송 이력에서 결과를 대조한다. SMS 대체 발송은 사용하지 않는다. [SENS 발송 이력](https://guide.ncloud-docs.com/docs/sens-atmessage)

## 3. https (자물쇠) — Caddy
Caddy가 인증서(Let's Encrypt, 무료)를 알아서 받고 갱신한다. `/etc/caddy/Caddyfile`:
```
hongdal.kr {
    reverse_proxy 127.0.0.1:5000
}
```
앱은 Caddy가 넘겨주는 「원래 https였음」 표시를 믿도록 설정돼 있다(Program.cs UseForwardedHeaders).
주소 업체(가비아 등)에서 `hongdal.kr`의 A 레코드를 서버 공인 IP로.

## 4. 백업
- **앱이 매일 새벽 4시(KST) 뒤 한 번** DB 전체를 `/srv/hongdal/data/backups/branch-YYYYMMDD.db`로 뜬다. 14일치만 남김. 대표 화면 맨 위에 「마지막 백업 날짜」가 보인다.
- 백업 안의 계좌 · 실명은 암호화돼 있다(열쇠 없이는 못 읽음).
- **서버 밖에도 한 부**: 서버가 통째로 망가질 때를 대비해, 일주일에 한 번 최신 백업 파일을 다른 곳(네이버 Object Storage 또는 내 PC)에 복사. 네이버 콘솔의 서버 스냅숏도 가끔 떠 둔다.
- 되살리기: 앱 끄기 → `branch.db`를 백업 파일로 바꾸기 → 앱 켜기. 열쇠는 같은 것.

## 5. 고칠 때(업데이트) 순서
지금(소개만 여는 단계)은 0-1의 `update.sh` 타이머가 푸시를 받아 알아서 다시 빌드한다. 가입을 연 뒤에는 아래처럼 백업부터.
1. 대표 화면에서 오늘 백업이 있는지 확인(없으면 서버에서 `branch.db`를 손으로 복사)
2. 새 `publish/branch`를 올림
3. `sudo systemctl restart hongdal`

## 6. 오픈 전에 남은 것
- **표 구조 바꾸기(마이그레이션)**: 지금은 앱이 처음 켤 때 표를 한 번에 만든다(EnsureCreated). 실제 기사님 자료가 들어간 뒤에는 이 방식으로 표에 칸을 더할 수 없다 → 오픈 직전, 설계가 굳으면 EF 마이그레이션으로 바꾼다.
- **배달 기록 올리기**: 화면은 만들어 둠(더보기 → 배달 기록 올리기, 엑셀 · CSV → 열 맞추기). 실제 배민 파일 한 장으로 열 맞춤 · 결과를 확인해야 함.
- 개인정보 처리방침(/privacy)의 노란 「확인 필요」 칸 채우기.
- 팝빌 가입(일반과세자 전환 뒤) → secrets.env에 넣기.
