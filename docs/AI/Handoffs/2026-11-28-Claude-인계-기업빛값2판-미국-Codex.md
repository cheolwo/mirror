# 인계 — 기업 빛 값 2판(국내 어둡기 고침 + 미국 SEC 빛 값 · 매일 갱신) · Codex

2026-11-28 11:40 · Claude → Codex · 내부용(실제 회사 이름)

## 사용자의 말

> 그 미국 기업도 이렇게 조사한 게 있거든. 그거 한번 인지를 해봐. … 일단 지금 할 수 있는 것에 대해서 계속 진행해 줘.

앞선 판: [기업 공시 자동 갱신 인계](2026-11-28-Claude-인계-기업공시자동갱신-Codex.md) · [Codex 반환](2026-11-28-Codex-기업공시자동갱신-반환.md) · [시안 ③④](2026-11-28-Claude-시안-기업거점-2차.md)

## 1. 국내 `rules_version=2` (company_lights.json)

Claude가 현재 파일 100개사로 미리 계산해 봄(`artifacts/local/public-data/companies/preview-v2/preview.json`, 계산 스크립트는 시안 src의 v2.py). 결과: 0단계 34 · 1단계 22 · 2단계 33 · 3단계 5 · 금융업 6 · 빨간 테두리 9.

### `dark_level` (돈 사정만)
- 0: 영업이익 흑자이고 영업현금 양수
- 1: 영업손실 **또는** 영업현금 음수(하나만). **흑자인데 현금만 2기 연속 음수여도 1에서 멈춤**(두산에너빌리티 · 대우건설 · 대한전선 · 주성엔지니어링이 2 → 1)
- 2: 영업손실 2기 연속 · 같은 기간 영업손실과 영업현금 음수가 함께 · 자본총계 < 자본금
- 3: 계속기업 관련 중요한 불확실성 · 감사의견 비적정 · 자본총계 ≤ 0
- 금융업: `dark_level=null`(회색 윤곽), 3단계 사유와 테두리만 매김

### 새 칸 `event_ring` (공시 사건, 어둡기와 따로)
- 최근 60일 공시 제목에 불성실공시 · 관리종목 · 상장폐지 · 상장적격성 · 거래정지 · 회생 · 파산 · 감자결정 · 의견거절 → `event_ring=true`, `event_reasons`에 날짜 · 제목 · 접수번호
- 「해제」가 든 제목은 테두리를 켜지 않음
- 1판에서 「최근 공시 제목」으로 3단계였던 13곳은 이제 어둡기는 돈 사정대로, 사건은 테두리로(LG디스플레이 3 → 0 + 테두리 · 퀀텀레일 3 → 2 + 테두리 · 크라우드웍스 3 → 2 + 테두리)

### 확인 기준
- 타임X AI 3 · 삼성중공업 0 · LG디스플레이 0 + `event_ring` · 두산에너빌리티 1(`cash_leaving=true`)
- `rules_version` 1 파일은 지우지 말고 `rules_version` 2와 나란히 한 번 남겨 비교표를 반환에 붙인다

## 2. 미국 SEC 빛 값 (`company_lights_us.json`)

원천: `Documents/Codex/2026-11-28/sec-us-largecap-research`(러셀1000 IWB 보유 1,009곳 · data.sec.gov). 국내와 **같은 칸 이름 · 같은 0~1 변환**을 쓰고 `market="US"`, `currency="USD"`를 붙인다.

### 국내 규칙을 그대로 쓰면 틀리는 곳(실제 자료로 확인)
1. **기준 연차**: 지금 결과표는 발행사 「FY2025」 고정. 엔비디아 FY2025 = 2025-01-26 결산이고, Accenture는 FY2026 10-K(2026-10-16)가 이미 있다. → **각 회사의 가장 최근 10-K(또는 20-F · 40-F)**를 기준으로, 결산일을 `source.period_end`에 적는다.
2. **자본 0 이하인데 흑자 39곳**(맥도날드 · 로우스 · 오토존 · 부킹 · 델 · HP · FICO 등, 자사주 매입). → 자본 ≤ 0만으로는 어둡게 하지 않는다. `shadow=1` + `negative_equity=true`. 손실 · 현금 유출이 함께일 때만 2단계.
3. **8-K 항목 → 깃발 색**(submissions의 `items`): 1.01 금색 · 2.03 · 3.02 파랑 · 1.03 · 4.02 빨강(+ `event_ring`) · **3.01 · 4.01은 `check`(점선 주황)** — 3.01은 상장 이전도 같은 번호(GM · 힐튼이 그 예), 4.01 감사인 교체는 늘 위험은 아님. 최근 60일 집계: 금색 244 · 파랑 186 · 빨강 1(AAON 4.02) · 확인 6.
4. **계속기업**: 10-K 감사보고서 본문에서 「substantial doubt about … ability to continue as a going concern」 문구가 있을 때만 3단계. 찾지 못하면 `missing`에 `going_concern`(추정 금지).
5. **본사**: submissions `addresses.business`의 city · stateOrCountry · zip을 `sites.headquarters_*`로(984곳 있음). 미국 밖 본사는 `foreign=true`.
6. 금융 · 리츠는 국내 금융업과 같게 `dark_level=null`.

### 매일 갱신
- 국내와 같은 예약 작업 안에서 한 번 더: submissions를 하루 한 번 받아 새 10-K · 10-Q · 8-K가 생긴 회사만 companyfacts를 다시 받는다.
- SEC 공개 API 규칙: User-Agent에 연락처 · 초당 10건 미만(지금처럼 0.3초 간격 유지) · 403/429면 멈추고 기록.
- 10-Q는 분기 누적이 아니라 분기 단독 값일 때가 많다. 국내처럼 「전년 같은 기간」과 견주되 기간(start · end)이 같은 값만 짝짓는다.

## 결과물
- `artifacts/local/public-data/companies/company_lights.json`(rules 2) · `company_lights_us.json` · 회사별 `companies/US-<티커>.json`
- 반환 문서에 1판 ↔ 2판 비교표, 미국 확인 기준(엔비디아 최신 10-K 결산일 · 맥도날드 `negative_equity` · AAON 빨강 · GM `check`)

## 하지 말 것
매수 · 매도 추천 · 점수 · 순위 · 주문 API · 뉴스 숫자 · 공개 저장소에 싣기 · 원화 환산(달러 그대로).

## 정할 것 하나
금융업 · 리츠는 어둡기를 매기지 않고 회색 윤곽으로 둔다(가안). 바뀌면 사용자 말을 따른다.
