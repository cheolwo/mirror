# 인계 — 전 상장사 키 굳히기 · 재무 넓히기 · 달마다 쌓기 · Codex

2026-11-30 00:22 · Claude → Codex · 내부용 · [앞 기록](2026-11-30-Claude-기업공공자료잇기-전상장사.md)

## 읽을 것
`artifacts/local/public-data/company-public-20261130/` — `README.md` · `company-public.sqlite`(listed_company · nps_site · nps_company · factory_site · link_group · public_dataset · group_dataset) · `link_rules.py`.

## 할 일
1. **키 굳히기**: OpenDART 고유번호 목록 + 기업개황으로 2,770곳의 `corp_code` · 사업자번호 · 법인등록번호 · 등기 상호 · 본점 주소를 `listed_keys.json`에. 그 사업자번호 앞 6자리로 `build_company_public.py`의 `bizno`를 채워 다시 구우면 conf A가 된다. 못 붙은 289곳은 등기 상호로 다시 맞춘다. 본점 주소는 행정동 10자리까지.
2. **재무 넓히기**: `company_lights.json`을 100곳 → 전 상장사(금융 묶음 `G-FIN`은 계정이 달라 따로 표시). 이미 받은 원본은 다시 요청하지 않는다. 호출 한도에 걸리면 멈추고 `--resume`.
3. **달마다 쌓기**: 국민연금 15083277은 달마다 새 파일(다음 2026-12-24). 기존 Windows 예약에 한 줄 더해 받은 달을 `nps_monthly(stock_code, month, members, joined, left)`로 쌓는다. 포털의 과거 판(이력)이 로그인 없이 받아지면 2025-10까지 거슬러 채운다. 내려받기 전에 `check-limit.json`이 캡차를 요구하면 멈춘다(우회하지 않는다).
4. **번호 확인**: `public_dataset.status = 'to_verify'` 7개(나라장터 계약 · 의약품 허가 · 전력시장 · 통신 가입자 · 영화 입장권 · 금융통계 · 건축 인허가)의 자료 번호 · 이용 조건 · 잇는 키를 원문에서 확인해 채운다. 조건이 안 맞으면 `blocked`와 까닭.
5. 11-28 인계(분기 백테스트 · 잠재 성장 · 빛 값 2판)는 그대로 유효 — 이 표의 `G-MFG` · `G-FOOD` 「수요 · 원가」 칸이 그 결과를 받는 자리다.

## 지킬 것
- 키는 코드 · 로그 · 문서에 남기지 않는다. 실제 회사 이름이 든 산출물은 `artifacts/local`(git 무시)에만.
- 이름만으로 이은 값을 「확정」으로 올리지 않는다. 방향 대조까지만 — 점수 · 순위 · 매수 · 매도 없음.
- 개인(대표자 · 개인사업자) 단위 자료는 만들지 않는다. 국민연금은 법인 · 등록 사업장만.

## 반환
`docs/AI/Handoffs/<날짜>-Codex-전상장사키굳히기-반환.md`: conf 등급별 수(앞 → 뒤), 재무가 붙은 수, 쌓인 달, 확인한 자료 번호 표.
