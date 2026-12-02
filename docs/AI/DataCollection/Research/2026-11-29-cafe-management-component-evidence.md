# 카페 경영 구성 요소 조사

조사·검산 기간은 2026년 11월 29일 11:35~12:35 한국시간이다. 각 통계의 기준 기간과 공시·제품 표시의 판본은 본문에 적었다.

홍달의 카페를 주체·시설, 원두·로트, 계약·물류, 메뉴·제조, 인력·수요, 본부·점포 장부로 구성하기 위한 조사다. 컴포즈커피·메가MGC커피는 실제 참고 사례다. 한국 수입 단가, 동네의 거래 시간대, 원두 소비와 주문 대기, 점포 장부에는 서로 다른 관측 단위와 기준일을 적용한다. [원두 유통 r3](../../Planning/시스템/PLAN-SYSTEM-REGIONAL-OPERATOR-SIMULATION/coffee-one-cup-chain-and-multiscale-balance.design.r214.md#원두-유통-r3--카페-경영-구성-요소)

- **공급**은 산지별 가격·환율, 발주 확정값, 로트 입고·검수를 연결한다. 기존 재고가 소진될 때까지 새 단가의 영향이 늦어진다.
- **점포**는 입지와 고객 주문, 사람과 설비, 재고와 판매 가능량을 연결한다. 주문 열 잔과 제조할 수 있는 열 잔은 입력 필드가 다르다.
- **장부**는 본부 매출, 가맹점 고객 매출, 개업 자금, 재고, 입금과 인출을 나눠 읽는다. 같은 기간 흑자여도 다음 발주를 위한 현금이 부족할 수 있다.

| 구성 요소 | 넣을 자료 | 게임에서 달라지는 판단 |
| --- | --- | --- |
| 주체·시설 | 가맹본부·로스터·판매자·운송사·점포, 영업시간·시설 조건 | 누가 매입하고 재고를 보유하며, 누가 주문받고 배송하는가 |
| 상품·로트 | 생두와 볶은 원두, 포장 내용량, 입고 원가, 보관·검수 상태 | 용량·납기·원가가 다른 원두를 얼마 살 것인가 |
| 계약·물류 | 발주 최소량·납기·배송비, 공급가 변동 기준, 쿠폰·로열티 | 비용을 누가 부담하며 언제 적용할 것인가 |
| 메뉴·제조 | 레시피 판본, 포장, 재료 소모·폐기, 장비·작업 시간 | 품질, 비용, 준비 지연 중 무엇을 줄일 것인가 |
| 수요·인력 | 동네 시간대별 거래 추정, 유급 근무와 자원별 처리 여력 | 어느 시간에 사람과 재고를 준비할 것인가 |
| 비용·장부 | 초기 투자, 고정비, 주문별 변동비, 미정산·재고·현금 | 이익이 남는가, 다음 물량을 살 현금이 있는가 |

## 주체와 장소

- 컴포즈커피는 자체 생두 수입·로스팅·물류, 24시간 발주와 주 6일 배송을 본사 창업 안내에 공개했다. 2024년 졸리비그룹 인수 발표에는 가맹본부와 로스팅 운영 법인이 함께 들어 있다. 메가MGC커피는 국내 로스팅 원두를 가맹점에 공급한다고 공개했다. 이디야 드림물류센터는 경기도 이천의 입고·검수·보관·분류·출고를 소개한다. 한 조직이 여러 역할을 맡는 예시이며, 개별 거래에서 누가 재고와 채권을 보유하는지는 계약별로 기록한다. [컴포즈 본사](https://composecoffee.com/composefranchise) · [졸리비그룹 인수 발표](https://www.jollibeegroup.com/news/jfc-to-acquire-most-loved-south-korean-value-coffee-brand/) · [메가MGC 본사](https://www.mega-mgccoffee.com/about/brand/) · [이디야 물류센터](https://www.ediya.com/C/contents/distribution_center.html)
- 소상공인시장진흥공단 상가 데이터의 상가업소번호·상호·업종·주소·좌표는 지도상의 점포 후보에 쓸 수 있다. 휴게음식점 인허가 상태와 가맹 명부는 따로 유지한다. 기존 개업 자료에서 중랑·광진·동대문·노원 네 구의 상태가 정상인 커피숍 인허가 기록 1,743행을 추렸으나, 물리 점포 중복과 행정동 여러 후보가 있다. 공정위의 지역별 가맹·직영 수는 브랜드번호와 결산·기준연도를 붙인다. 이 자료만으로 실제 화물 경로를 확정할 수 있는 간선은 없다. [전국 상가 정보 API](https://www.data.go.kr/data/15012005/openapi.do) · [서울 휴게음식점 인허가](https://data.seoul.go.kr/dataList/OA-23059/S/1/datasetView.do) · [공정위 지역별 점포 수](https://www.data.go.kr/data/15125490/openapi.do) · [기존 카페 개업 자료](2026-11-14-cafe-opening-supply-chain-intake.md)
- 시설에는 면적, 영업 유형, 작업대, 전력, 급배수, 제빙·냉장, 저장 범위를 둘 수 있다. 영업신고·시설·교육은 영업 준비 조건이며 음식 한 잔마다 반복되는 행동과 시점이 다르다. 수도 외 물원이나 특수 시설은 적용 조건을 붙인다. 부동산원 상업용 임대 조사의 환산임대료는 보증금과 월세를 포함한 지표다. 점포 모형에서 월세와 반환 가능한 보증금을 나눠 보관하며 같은 보증금 비용을 중복 계산하지 않는다. [정부24 식품관련 영업신고](https://www.gov.kr/mw/AA020InfoCappView.do?CappBizCD=14600000021&tp_seq=09) · [식품위생법 시행규칙 제36조](https://law.go.kr/LSW/lsLinkCommonInfo.do?lspttninfSeq=115900) · [한국부동산원 조사 설계](https://www.reb.or.kr/reb/cm/cntnts/cntntsView.do?cntntsId=1049&mi=10335&statId=S237220284)

## 원두 수입, 로스팅과 로트

한국 수입 원문에서 같은 수입국·상대국 세계합계·품목·기간을 고정했다. 월별 CIF 미화 금액을 순중량 kg로 나누고, 여러 달을 묶을 때는 금액 합계를 중량 합계로 나눴다. 월별 단가의 단순 평균은 거래량 차이를 놓친다. 새로 취득한 월별 조회는 2025년 1~10월 10개월이고 두 품목 각 10행이다. 같은 조건 2026년 1~10월 응답은 모두 빈 배열이었다. [UN Comtrade 공개 API에서 2025년 10월 표본](https://comtradeapi.un.org/public/v1/preview/C/M/HS?period=202510&reporterCode=410&cmdCode=090111%2C090121&flowCode=M&partnerCode=0&partner2Code=0&customsCode=C00&motCode=0&maxRecords=20)

| 한국 수입 2025년 1~10월 | 순중량 | 가중 평균 | 월별 최저 | 월별 최고 |
| --- | ---: | ---: | ---: | ---: |
| 비디카페인 생두 HS 090111 | 144,994톤 | 7.25 USD/kg | 1월 5.79 | 5월 7.98 |
| 비디카페인 볶은 커피 HS 090121 | 14,584톤 | 20.90 USD/kg | 2월 18.63 | 10월 23.49 |

두 행은 품종·등급·가공·포장·운임 구성부터 다르다. 두 값의 차이로 로스팅 마진을 산정할 수 없다. CIF에 포함된 운임·보험과 통관 뒤 납부한 세금·국내 이동 비용을 구별한다. 기존 연간 생두 자료의 2023·2024·2025년 **4.395·4.831·7.242 USD/kg**은 별도 연간 집계다. ICO 2026년 10월 세계 종합지표는 **261.26 US¢/lb**이며 같은 달 브라질 내추럴 **294.49**, 로부스타 **164.19**로 가격 수준이 달랐다. 세계 지표와 한국 통관 평균, aT 원화 지표, 계약 단가를 각각 보존한다. [기존 카페 수입 자료](2026-11-14-cafe-opening-supply-chain-intake.md) · [UN 통계 정의](https://uncomtrade.org/docs/concepts-and-definitions-of-international-merchandise-trade-statistics/) · [관세청 월별 품목 API](https://www.data.go.kr/data/15101609/openapi.do) · [ICO 2026년 10월 보고서 표 1](https://ico.org/documents/cy2026-27/cmr-1026-e.pdf#page=16)

**수입 상대국 쏠림과 단가를 분리한 검산.** 2023~2025년 세계합계와 상대국별 합계의 중량·CIF 금액이 모두 맞았다. 2025년 비디카페인 생두 한국 수입량 16.74만 톤 중 브라질 **33.56%**, 베트남 **16.24%**, 콜롬비아 **16.14%**, 에티오피아 **13.10%**였다. 2024→2025년 세계합계 단가 상승 약 2.411 USD/kg을 중량 비중과 단가의 두 효과로 대칭 분해했다. 두 해에 공통인 상대국 59곳 안에서 관측 단가가 변한 몫은 약 **+2.390**, 상대국 비중이 바뀐 몫은 약 **+0.021** USD/kg이다. 나머지는 0.00005 USD/kg 미만이다. 공통 상대국 내부에도 등급·제품 구성과 운임이 섞인다. 국가키는 원본 수치 코드를 유지했다. 보고국 410은 한국, 상대국 0은 API 조회의 세계합계 코드다. 게임의 조달 후보를 산지·로트별로 둘 근거이며, 실제 가맹본부의 배합비와 개별 거래의 가격 변동 원인은 미확인이다. [UN Comtrade 2025년 공식 응답](https://comtradeapi.un.org/public/v1/preview/C/A/HS?period=2025&reporterCode=410&cmdCode=090111&flowCode=M&partner2Code=0&customsCode=C00&motCode=0&maxRecords=500) · [UN 수입 상대국 기준](https://uncomtrade.org/docs/reporters-and-partners/) · [UN M49 코드](https://unstats.un.org/unsd/methodology/m49/overview)

**달러 단가와 환율을 분리한 예.** 세계은행이 ICO 지표를 kg으로 공표한 아라비카 가격은 2026년 8월 7.97 USD/kg, 10월 7.40 USD/kg이었다. 같은 달 미 연준 G.5 평균 환율 1,403.2186원과 1,337.3605원/USD를 곱하면 약 **11,184원 → 9,896원/kg**이다. 달러 가격은 약 7.2%, 월평균 환산은 약 11.5% 하락했다. 이 변환은 조달 위험의 예이며 계약 환율·통관 환율·실제 대금은 별도다. 세계은행의 아라비카와 로부스타 정의는 각각 지정 국제시장 지표이므로 같은 품종명 안에서도 산지별 계약에 다른 가격이 붙을 수 있다. [세계은행 2026년 11월 Pink Sheet 가격·품목 정의](https://thedocs.worldbank.org/en/doc/74e8be41ceb20fa0da750cda2f6b9e4e-0050012026/related/CMO-Pink-Sheet-November-2026.pdf) · [미 연준 G.5 EXKOUS](https://fred.stlouisfed.org/series/EXKOUS)

**국내 가공업체의 같은 분기 자료.** 한국맥널티의 2025년·2026년 9월 분기보고서를 오픈DART 공식 API로 받아 `원재료 가격변동추이`에서 제품별 총매입액 ÷ 수량 기준을 확인했다. 동일 표기의 브라질 세하도 NY2는 **9,947 → 10,622원/kg**으로 약 6.8% 올랐고, 콜롬비아 엑셀소는 **11,478 → 10,992원/kg**으로 약 4.2% 내렸다. 별도로 2025년 연간 보고서는 각각 10,048원/kg과 11,742원/kg이었다. 분기 공시와 연간 공시의 모집단을 유지하고, 시장 지표가 하나 움직여도 로트·산지별 매입원가가 달라질 수 있는 근거로 쓴다. 같은 2026년 보고서의 원두 생산능력 1,418톤과 실적 396톤은 가동률 28.0%다. 장비 사양과 실제 처리량에도 다른 필드를 둔다. [2025년 9월 분기보고서](https://dart.fss.or.kr/dsaf001/main.do?rcpNo=20251114002232) · [2026년 9월 분기보고서](https://dart.fss.or.kr/dsaf001/main.do?rcpNo=20261116000104) · [2025년 사업보고서](https://dart.fss.or.kr/dsaf001/main.do?rcpNo=20260319000958) · [오픈DART 원본 보기 안내](https://opendart.fss.or.kr/guide/detail.do?apiGrpCd=DS001&apiId=2019003)

USDA의 2026년 7월 전망은 2026/27 브라질 아라비카 생산 4,750만 포대, 로부스타 2,440만 포대, 한국 생두 수입 300만 포대다. 단위는 60kg 포대이며, 비생산국 연도는 10월 시작이다. 게임에서 산지의 작황·계절에 따른 다른 조달 충격을 만들 때 쓸 출처다. 위 통관 자료의 월력 기준 수입량·단가와 합치지 않고 전망값의 판본을 보존한다. [USDA 2026년 7월 Coffee: World Markets and Trade](https://fas.usda.gov/psdonline/circulars/coffee.pdf)

KREI의 외식업체 가공식품 구매 조사 표 4-7에서 볶은 원두의 월평균 구매량은 103.6kg, 구매금액은 170.5만 원이다. 생두 행은 81.7kg과 120.7만 원이다. 각 평균을 나누면 약 16,458원/kg과 14,774원/kg이지만, 표는 구매량 가중 없이 응답 업체 수로 평균하고 0을 결측 처리했다. 과거 사업장 집단의 금액 대비 규모를 읽을 때 쓰고, 계약 단가·현재 시세·브랜드 발주 단가 칸에는 미확인을 유지한다. [KREI 본보고서 인쇄 484쪽, 표 4-7](https://www.krei.re.kr/foodInfo/board/atchDown.do?no=113528#page=506)

세 산지 아라비카 실험의 로스팅 질량 감소는 라이트 10~15%, 다크 15~20%였다. 기존 r2 가격 충격 검산의 85% 수율은 이 범위에 있다. 그 조건에서 생두 10kg은 볶은 원두 8.5kg과 로스팅 감소량 1.5kg이 된다. 기존 r214 라떼 시나리오의 별도 84%도 보존한다. 제조사 장비에서 이미 볶은 원두 시간당 산출량을 공시한 경우 해당 수치에 수율을 다시 곱하지 않는다. 판매 한 잔에 쓴 실제 원두량과 별도 폐기는 각 이벤트에서 기록한다. [세 산지 비교 실험](https://www.sciencedirect.com/science/article/pii/S026087742300331X) · [Loring S15](https://loring.com/roasters/s15-falcon/) · [PROBAT P05 사양](https://www.probat.com/fileadmin/content/presse/downloads/Brochures/Shop%20Roaster/English/Product_Brochure_P05_en.pdf)

로트에는 상품코드, 공급·수취 주체, 장소, 수량 단위, 생산/포장/개봉일, 표시된 기한, 현재 상태를 둔다. 볶은 뒤 경과와 개봉 뒤 경과는 향의 변화에 쓰는 별도 시간이고, 표시된 기한과 검수·격리 규칙은 품목별로 읽는다. 맛의 선호·숙련과 안전 적합 여부를 분리한다. 원두·우유·얼음은 저장·검수 조건이 다르다. [GS1 추적 표준](https://ref.gs1.org/standards/global-traceability/) · [GS1 상품·로트·일자 식별자](https://ref.gs1.org/ai/?lang=en) · [원두 포장·탄산가스 연구](https://pubs.acs.org/doi/full/10.1021/acs.jafc.7b03310) · [SCA Coffee Value Assessment](https://sca.coffee/value-assessment) · [식품 위생 관리 기준](https://www.fao.org/fao-who-codexalimentarius/codex-texts/codes-of-practice/en/)

### 상품 표시와 영업 중 회복

| 품목·설비 | 공개 자료에서 읽은 조건 | 구성 대장에 반영할 상태 |
| --- | --- | --- |
| 볶은 원두 | 커피리브레는 서늘하고 건조한 곳과 개봉 후 공기 접촉 최소화를 안내한다. 버티고 표기의 소비기한과 로스터의 신선한 상품 판매 정책은 별도다. [보관 안내](https://coffeelibre.kr/board/free/read.html?board_no=3&no=16991&page=) · [상품 표기](https://m.coffeelibre.kr/product/detail.html?product_no=7328) | 표시 종류와 날짜, 로스팅·개봉 시각, 가게가 선택한 맛 기준, 사용 가능 여부 |
| 냉장·멸균 우유·귀리음료 | 같은 브랜드에서도 냉장 930mL와 실온 멸균 190mL가 다르다. 예시 귀리음료는 개봉 전 실온, 개봉 후 냉장 보관을 안내하고 제조시설 공유 표시가 있다. [매일 락토프리](https://productguide.maeil.com/products/op-7d6c5fa8e81c) · [매일 어메이징 오트](https://productguide.maeil.com/products/op-180c8246ab74) | 상품과 개봉 전후 표시 보관조건, 주문에 선택한 대체 레시피, 함유 표기와 제조시설·작업 도구 정보 |
| 제빙기와 얼음 | 식약처 안내서는 부위별 세척 주기와 작업 뒤 첫 얼음 폐기를 안내한다. 가동 물량과 사용할 수 있는 얼음은 달라질 수 있다. [식약처 제빙기 안내서 4~7쪽](https://www.mfds.go.kr/brd/m_218/view.do?seq=33594) | 판매용 로트, 청소·수리 중 자원 점유, 새 얼음 생산과 가용화, 포장 얼음 대체 공급의 규격과 표시 |

식약처 2026년 7월 수거 검사에서는 제빙기 얼음·포장 얼음 등을 합쳐 식용 얼음 409건을 검사했고 부적합 4건은 현장 제빙기 얼음이었다. 유형별 표본 수와 전체 카페에서의 확률은 확인하지 못했다. 게임의 복구 결과는 원인과 조치에 따라 나누고, 이 조사 비율을 고장·부적합 난수로 사용하지 않는다. [식약처 2026년 7월 수거·검사](https://www.mfds.go.kr/brd/m_99/view.do?seq=50239)

빽다방 본사 소개에는 브라질 특정 농장 원두를 20% 배합한다는 설명과 로스팅 뒤 5~15일 사용 기준이 있다. 공개된 배합의 일부와 자체 맛 기준으로 분류한다. 나머지 배합과 법정 표시·보관 기한은 각각 다른 자료에 속한다. [더본창업센터 브랜드 소개](https://start.theborn.co.kr/paikdabang)

## 가격, 납품과 정산 규칙

가맹본부의 소비자 권장가, 점포의 판매가, 공급안의 납품가는 서로 다른 값이다. 가맹사업법 시행령 별표 2는 정당한 이유 없는 판매가 구속과 권장·강요 없는 사전협의를 구별한다. 필수 거래조건이 가맹점에 불리하게 변경될 때 적용하는 협의 고시도 별도로 있다. 게임에서는 본부의 권장가와 점포 가격권한의 선택을 분리해 검토한다. 공급 조건 변경은 적용 대상, 시점, 이전과 새 조건을 남긴다. 발주가 확정됐을 때는 당시 SKU·단위·수량·가격·통화·납기·납품지를 기록한다. [가맹사업법 시행령 별표 2](https://law.go.kr/flDownload.do?flSeq=156980055) · [가맹 거래조건 변경 협의 고시](https://www.law.go.kr/LSW/admRulInfoP.do?admRulSeq=2100000249984) · [현재 게임 공급망 사본 규칙](../../../Architecture/프랜차이즈공급망SimulationProjection.md)

중기부 사례집의 원두 제조 약정 예는 원료 기준가와 비교가를 같은 aT 수입산 생두 도매 지표 원/kg으로 읽는다. 조정 기준은 ±3% 이상, 3개월 단위, 재료 원가 비중 31.21%, 반영률 100%다. 문서에서 8,000→8,200원/kg일 때 3,500원/개를 유지하고, 8,500원/kg에서 3,568원/개로 조정했다. 다음에는 갱신 기준인 8,500원/kg 대비 8,100원/kg으로 내려 3,515원/개로 조정했다. 원 단위 아래는 절사했다. 이는 연동형 견적의 시험 사례이며 컴포즈나 메가의 계약값은 미확인이다. 게임에서 고정가 견적과 연동형 견적은 같이 존재할 수 있다. [중기부 납품대금 연동약정 사례집 인쇄 32~33쪽](https://www.mss.go.kr/common/board/Download.do?bcIdx=1061680&cbIdx=86&streFileNm=a1e38acf-ba9c-4cd1-8084-4fd5383210b1.pdf#page=17)

미국 Dutch Bros의 2025년 10-K는 평소 생두 약 3개월분을 항만 또는 로스팅 시설에 보유한다고 설명한다. 실물 수령을 전제로 한 고정가 약정과 가격 추후 확정 약정을 함께 도입했고 해당 구매와 관련한 파생상품은 거래하지 않는다고 기재했다. 게임은 **수량·품질·납기 약정일 → 가격 확정일 → 입고일·지급일 → 점포 공급가 효력일**을 각각 기록할 수 있다. 3개월은 기업의 보유 관행이다. 시작 점포의 보유 일수는 별도 가정이다. [Dutch Bros 2025 10-K 사업·시장위험·주석 16](https://www.sec.gov/Archives/edgar/data/1866581/000186658126000006/bros-20251231.htm)

납품 이력은 발주, 출고, 도착, 수량·상태 검수, 판매용 해제로 이어진다. SCOR의 주문 이행 지표는 주문한 수량, 시점, 상태와 문서까지 확인한다. GS1 EPCIS는 무엇이 언제 어디서 이동했고 어떤 업무 상태였는지 설명한다. 게임에서는 예상 납기와 실제 도착, 합격 수량을 각각 남겨 일부 입고와 배송 지연이 매출에 다르게 반영되게 할 수 있다. [ASCM 주문 이행 지표](https://scor.ascm.org/performance/reliability/RL.1.1) · [GS1 EPCIS](https://ref.gs1.org/guidelines/epcis-cbv/2.0.0/)

| 조달·이행 방식 | 국내 공개 사례에서 확인한 정보 | 게임에 필요한 계약 항목 |
| --- | --- | --- |
| 본부가 상품을 매입해 공급 | 컴포즈의 직접 로스팅·발주·배송과 법인 상품매출. 지정 원두의 개별 소유권 이전 조건과 최소 주문은 미공개. [공식 창업 안내](https://composecoffee.com/composefranchise) | 매입과 납품의 서로 다른 상대, 상품 단가와 정산, 점포 공급안 효력 |
| 보관·운송을 다른 사업자에게 맡김 | CJ대한통운의 스타벅스 물류는 입고·보관·점포별 분류·온도대별 배송을 수행한다. 개별 운송료, 배상 조건과 책임 이전은 공개 설명에서 미확인. [CJ대한통운 운영 사례](https://www.cjlogistics.com/ko/newsroom/latest/LT_00000378) · [한국교통연구원 운영 사례](https://cslc.koti.re.kr/new_sub5/currentCaseBoard/detail?seq=55) | 상품 판매자, 물류 수행자, 재고 보유자, 도착 약속, 반품·회수 조건 |
| 공급업체가 점포로 직접 보냄 | 180커피는 1kg부터 전국 택배, 평일 오전 9시까지 주문하면 당일 출고를 안내한다. 블렌드 단가는 사업자 로그인, 싱글오리진은 상담이 필요하다. [180커피 납품 안내](https://www.180coffee.com/wholesale.html) | 최소 주문과 발주 마감, 출고 예정과 실제 도착, 판매자와 운송 수행자 |
| 여러 업체가 시설·배송을 공동 이용 | 인천 2026년 11월 공개 사례에서 협동조합이 시설을 수탁하고 20여 업체가 보관·배송·포장을 이용했다. 공동 구매 여부와 개별 운임은 별도다. [인천시 공동물류](https://www.incheon.go.kr/IC010205/view?repSeq=DOM_0000000016098872) · [중기부 지원사업 규정](https://www.law.go.kr/LSW/admRulLsInfoP.do?admRulSeq=2100000213643) | 공유 공간·차량의 예약·적재, 업체별 상품 소유·정산, 분할 배송 |

공공 납품의 문서 구조를 확인하기 위해 2026학년도 둔전초 우유 구매 공고를 검토했다. 냉장차 지정 시간, 대면 검수, 수령 전 망실, 불량 반품, 실제 공급 수량의 월 정산, 지연의 조건이 각각 기재됐다. 200mL 기초금액은 **530원**, 낙찰 공지 금액은 **472.33원**이며, 실제 지급액과 독립 운임은 미확인이다. 게임의 견적·발주·납품 수락·정산에 각각 다른 값이 생기는 예다. [나라장터 공고 R26BK01377384 첨부](https://www.g2b.go.kr/pn/pnp/pnpe/UntyAtchFile/downloadFile.do?bidPbancNo=R26BK01377384&bidPbancOrd=000&fileSeq=3&fileType=&prcmBsneSeCd=01) · [납품 특수조건 §8·12~14](https://www.g2b.go.kr/pn/pnp/pnpe/UntyAtchFile/downloadFile.do?bidPbancNo=R26BK01377384&bidPbancOrd=000&fileSeq=4&fileType=&prcmBsneSeCd=01) · [학교의 낙찰 공지](https://dunjeoncho.goegu.kr/dunjeoncho/na/ntt/selectNttInfo.do?mi=4687&bbsId=2972&nttSn=506028)

본사가 상품을 통제해 재판매하는 방식과 중개 수수료를 받는 방식은 매출 표시와 재고 부담이 달라진다. 운송을 수행하는 회사는 별도다. K-IFRS 회계기준을 처음 채택한 ㈜컴포즈커피 2025 감사보고서의 법인 매출은 3,003.48억 원이고, 상품매출은 2,517.11억 원이다. 전년 비교열에는 수수료수입 499.44억 원이 있고 별도로 미감사라고 표시한다. 같은 지배기업 스마트팩토리의 원재료 등 매입은 724.64억 원이다. 이는 한 잔 원두 유통마진을 확정할 자료 범위 밖이다. [컴포즈 2025 감사보고서·주석 28~29](https://dart.fss.or.kr/dsaf001/main.do?rcpNo=20260408000132) · [IFRIC 본인과 대리인 사례](https://www.ifrs.org/news-and-events/updates/ifric/2021/ifric-update-november-2021/) · [IAS 2 재고](https://www.ifrs.org/issued-standards/list-of-standards/ias-2-inventories/)

졸리비그룹 2025년 정정 공시는 컴포즈 한국 가맹점 **2,972개**와 그룹 전체 점포 소비자 판매에 대한 컴포즈 비중 **7.4%**를 제시한다. 그룹 전체 점포 소비자 판매는 **PHP 455,110.7백만**, 그룹 연결 매출은 **PHP 305,111.8백만**이다. 소유 범위가 다른 세 사실이다. 국내 가맹본부의 자체 상품·수수료 매출과 고객 결제 총액을 별도 장부에서 읽을 근거다. 스타벅스 FY2026 주석에는 미이행 생두 확정가 약정 **US$279.6백만**과 가격 추후 확정 약정 추정 **US$533.9백만**이 적혀 있고, 일부 후자는 선물로 실질 가격을 고정한다. 라이선스 상대방에게 원가 인상을 얼마나 전가하는지는 공시로 확정할 수 없다. [졸리비 정정 공시](https://edge.pse.com.ph/downloadHtml.do?file_id=1877894) · [연차보고서 브랜드별 표 PDF 45쪽](https://bucketeer-3eb16243-2c1c-43d2-be4e-1c2b3664d293.s3.amazonaws.com/2026/04/2025_Jollibee-Foods-Corporation_Amended-Annual-Report-2.pdf#page=45) · [Starbucks FY2026 10-K Item 1A·주석 5](https://www.sec.gov/Archives/edgar/data/829224/000082922426000162/sbux-20260927.htm)

| 실제 조건의 예 | 읽을 필드 |
| --- | --- |
| 컴포즈 공정위 공개 파일 `281960`의 월 로열티 22만 원, 부가세 포함, 익월 5일. 스탬프 10개로 쿠폰을 발급하며 표준 ICE 아메리카노 재료비 본사 지원 50%가 기재됨 | 수취자·지급일·정액, 쿠폰 발행·사용·만료, 할인 부담자, 지원액과 입금 |
| 메가 2026-01-28 등록본 월 로열티 16.5만 원, 부가세 포함. 모바일상품권 4~8.4%, 월 2회, 메가오더 2.27~4.4%, 주 1회 사례 | 채널·수수료 기준금액·요율·적용 판본, 정산 예정일과 실제 입금일 |
| 금융위 2026년 하반기 연매출 3억 원 이하 우대 신용카드 0.40%, 3~5억 원 1.00% | 점포 매출 구간·카드/체크·적용 기간, 정가와 할인 후 매출, 제3자 비용 |

로열티·채널 조건은 공개 문서 판본을 붙인다. 컴포즈 공개 파일 19쪽과 48쪽의 공급가격 상·하한 및 품목 거래형태 표에는 열람 제한 안내가 들어 있다. 36쪽의 반품 지원 항목만으로 실제 하자 접수 규칙은 미확인이다. 실제 수수료, 쿠폰 협의와 최신 납품 단가는 가맹 계약 단위로 확인해야 한다. [컴포즈 공개서 16·19·36·48쪽](https://franchise.ftc.go.kr/cmm/fms/firOpenPdfView.do?firMstSn=281960) · [메가 공개서 18~19쪽](https://assa-franchise.s3.amazonaws.com/franchise_292586.pdf#page=18) · [금융위원회 우대수수료](https://www.fsc.go.kr/no010101/87498) · [공정위의 플랫폼 수수료 기준금액 사례](https://www.korea.kr/briefing/policyBriefingView.do?newsId=156788459)

### 공개 구매 조건

2026년 11월 29일 판매 페이지에서 볶은 홀빈 1kg 세 상품과 아이스컵 두 세트를 비교했다. 모두 다른 SKU와 판매처다. 기본 주소·공개 가격 조건이며 장바구니·결제·실물 수령까지 확인하지 않았다. 재료 본체, 호환품, 배송비, 무료 문턱과 판매 상태를 따로 기록한다.

| 후보 | 표시가와 확인한 조건 | 기본 배송 1회 가정 |
| --- | --- | ---: |
| 메가커피몰 메가카페 하우스 블렌드 홀빈 1kg | 25,700원, 배송 3,000원, 5만 원 이상 무료. 비앤씨인터내셔널 운영. [상품](https://www.megacoffee.co.kr/goods/goods_view.php?goodsNo=1000017338) · [몰 이용약관](https://m.megacoffee.co.kr/service/agreement.php) | 28,700원 |
| R12로스터스 광명블렌드 홀빈 1kg | 28,600원, 배송 2,500원, 5만 원 이상 무료. [상품](https://r12roasters.cafe24.com/product/detail.html?product_no=51) | 31,100원 |
| 커피리브레 버티고 홀빈 1kg | 45,000원, 배송 3,000원, 4만 원 이상 무료. [상품](https://m.coffeelibre.kr/product/detail.html?product_no=7328) | 45,000원 |
| 한국피엘에이 PET 16oz·98mm 컵과 호환 뚜껑 각 1,000개 | 66,000원 + 30,000원, 본토 기본 배송 무료. [컵](https://koreapla.co.kr/product/detail.html?product_no=56) · [뚜껑](https://koreapla.co.kr/product/detail.html?product_no=46) | 96.00원/세트 |
| 카페뮤제오 PET 16oz·98mm 컵과 호환 뚜껑 각 1,000개 | 68,500원 + 21,200원, 각 상품 배송 3,300원. 합배송 미확인. [컵](https://m.caffemuseo.co.kr/goods/goods_view.php?goodsNo=18837) · [뚜껑](https://www.caffemuseo.co.kr/goods/goods_view.php?goodsNo=11365) | 각 배송을 적용하면 96.30원/세트 |

1킬로커피 카페블렌딩 50은 24,700원과 별도 쿠폰가가 표시됐으나 구매 불가 표시가 확인돼 대체 공급 후보 계산에서 뺐다. 메가MGC커피 운영사 엠지씨글로벌과 위 메가커피몰 운영사는 서로 다른 사업자다. [1킬로커피 표시가](https://www.1kgcoffee.co.kr/goods/goods_view.php?goodsNo=22) · [메가MGC 사명 공지](https://mega-mgccoffee.com/bbs/detail/?YmJzX2lkeD01NDkmYmJzX2NhdGVnb3J5PTEmYmJzX2RldGFpbF9jYXRlZ29yeT0mYmJzX3BhZ2U9MA=%3D)

광명블렌드는 한 봉 발주 시 31,100원이고 두 봉은 무료 배송 문턱을 넘겨 57,200원이다. 같은 조건에서 한 봉씩 두 번 받는 62,200원보다 5,000원 낮지만 처음 주문 때 필요한 현금은 26,100원 늘어난다. 두 번째 봉의 판매 계획과 보관 조건을 모르면 낮은 kg 단가만으로 최선의 발주를 확정할 수 없다. 공개 가격으로 검산한 비교다. [R12 상품 구매 조건](https://r12roasters.cafe24.com/product/detail.html?product_no=51)

## 메뉴 제조와 설비

SCA가 2016년에 실시한 바리스타 설문에서 66%가 평균 투입 18~20g, 51%가 평균 추출 25~30초를 보고했고 중량을 쓴 평균 산출은 36.5g이다. 한국커피협회 2급 실기규정집은 평가용 에스프레소 추출 20~30초, 25~35mL를 제시한다. 게임의 시험 레시피와 매장 직원의 주문 대기·계량·조립·세척·인계 시간을 각각 정의한다. 추출액 g와 mL를 임의 변환하지 않는다. [SCA 설문](https://sca.coffee/sca-news/25-magazine/issue-3/defining-ever-changing-espresso-25-magazine-issue-3-zyx36) · [한국커피협회 실기규정집](https://www.kca-coffee.org/cms/FrBoardCon/BoardView.do?BBS_SEQ=10028&BOARD_SEQ=7&MENU_ID=190&SITE_NO=2&pageNo=1&pagePerCnt=15)

| 항목 | 직접 확인한 공개 사례 | 게임에 둘 값과 조건 |
| --- | --- | --- |
| 바닐라라떼 조립 | Monin 미국 공개 레시피의 14 fl oz 컵, 바닐라 1 fl oz, 우유 5 fl oz, 에스프레소 2 fl oz. 얼음과 휘핑크림 양은 미기재 | 시럽 용량·우유·추출액·포장 분리. 잔의 용량과 실제 음료 총량, 미계량 재료는 별도 입력. [공개 제조법](https://monin.us/products/iced-vanilla-latte) |
| 콜드브루 배치 | Toddy 상업용 공개 안내가 배합에 맞춰 제시한 미터법 수치로 분쇄 원두 약 2kg, 물 11.2L, 산출 약 8L, 12~24시간 | 선제 생산·배치 산출·판매 가능 시점. 14시에 시작해 이튿날 9시에 판매할 수 있는지는 완료 조건에 따라 달라짐. 제조사가 미터법 배합을 조정했으므로 미국 단위를 따로 변환해 섞을 수 없음. [제조사 매뉴얼](https://toddycafe.com/downloads/toddy_commercial_model_instuctions.pdf) |
| 추출과 분쇄 | Linea PB 2·3·4그룹 옵션, 2그룹 정격 4.6kW. E65S GbW 순수 분쇄 시험 60Hz·250µm에서 5~6g/s | 직원·작업대·분쇄기·추출 그룹의 점유 시간 분리. 정격 전력 kW와 총 전력량 kWh를 분리. [머신](https://lamarzocco.com/mktcenter/machine/linea-pb/) · [분쇄기](https://www.mahlkoenig.com/en-de/products/e65s-gbw) |
| 제빙과 저장 | 국내 아이스트로 ICI-60VF(VHF) 53kg/일, 저장 12kg. 호시자키 유럽 모델 10/10℃ 기온·급수에서 62kg/24h, 32/21℃에서 46kg/24h | 초기 재고·저장 상한·시간대 생산·환경 변수. 150g/잔 가정에서 12kg은 80잔분이며 하루 생산량과 별개. [아이스트로](https://www.icetro.com/bbs/board.php?mode=VIEW&num=12&page=1&sort1=6&tbl=product) · [호시자키 제원](https://spec-sheets.hoshizaki-europe.com/pdf.php?lang=en_UK&sku=M066) |
| 작업 숙련 | 고용24 커피관리의 에스프레소 추출·응용메뉴·기계운용 능력 단위와 카페 직무의 주문·위생·마감 업무 | 유급 근무 시간과 제조 가능 시간. 교육은 잘못된 배합·재작업·전환 시간을 바꿀 수 있는 후보. [고용24 NCS 과정](https://www.work24.go.kr/hr/a/a/3100/selectTracseDetl.do?crseTracseSe=C0061&tracseId=AIG20250000532118&tracseTme=78) · [공공 카페 직무명세](https://www.alio.go.kr/download/download.json?fileNo=2888357) |

기존 r214 라떼는 직원 한 명이 한 자리를 300초 점유하는 시험값이다. 같은 조건에서 6개 주문이 동시에 들어오는 검산으로 직원/작업 자리 한 세트의 평균 준비 완료는 17분 30초, 두 세트와 공유 그룹 한 개는 10분 15초, 두 세트와 그룹 두 개는 10분이다. 주문 하나의 시간, 피크 대기, 한 영업일 용량은 별도다. 이 예에서는 직원과 자리가 병목이었고, 조건이 바뀌면 병목도 바뀐다. [기존 라떼 시험 프로필](../../Planning/시스템/PLAN-SYSTEM-REGIONAL-OPERATOR-SIMULATION/coffee-one-cup-chain-balance.r214.json) · [Little의 대기·유량 증명](https://doi.org/10.1287/opre.9.3.383) · [카페 주문 관찰 연구](https://journals.sagepub.com/doi/full/10.1177/10711813251369862)

설비에는 설치 전력, 운전 전력량, 작업 상태를 따로 둔다. 2025년 4월 적용 한전 제공 일반용 갑Ⅰ 저압 표는 요금적용전력 6,160원/kW와 계절별 전력량 단가를 구분한다. 2026년 4분기 연료비조정 공지는 +5원/kWh다. 이 모델은 계약종별·전력·계량량·요금을 연결한다. 에스프레소 머신 정격과 영업시간만으로 실제 소비량을 알 수 없다. 제조사 제빙 성능에는 공기·입수 온도별 생산량과 전력량이 따로 있으므로 게임에서도 냉각 여유와 전력 지출에 서로 다른 영향이 생긴다. [한전 제공 단가표](https://www.goe.go.kr/resource/goe/na/bbs_2675/2025/10/7dae9f65-08e0-43ad-9333-1add06d6f720.pdf) · [한전 4분기 연료비조정 안내](https://www.kepco.co.kr/home/media/newsroom/notice/boardView.do?boardMngNo=14&boardNo=2759) · [Hoshizaki 모델별 시험 사양](https://secure.hoshizakiamerica.com/docs/manuals/KM-81_116_161B_K_serv.pdf)

## 사가정 주변 수요와 영업 규모

서울 추정매출 OA-22175와 점포 OA-22172를 `기준년분기 × 행정동 코드 × CS100010(커피-음료)`로 결합했다. 면목3·8동, 면목4동, 면목7동의 2025년 1분기~2026년 2분기 18행을 얻었다. 2025년 연간 파일과 현재 시트의 겹치는 12행이 일치하며, 시간대·요일·주중/주말 건수 합은 같은 집계 건수와 맞는다. 원문의 `당월`은 분기 키에 실린 공표행 값으로 보존했다. 월평균·분기합계 환산은 보류했다. 단위는 추정 거래 건수이며 판매 잔수는 별도 입력이다. 서울시는 카드 자료와 표준단위구역 기준을 안내한다. [서울 추정매출](https://data.seoul.go.kr/dataList/OA-22175/S/1/datasetView.do) · [서울 점포 수](https://data.seoul.go.kr/dataList/OA-22172/S/1/datasetView.do) · [서울 상권 자료 설명](https://golmok.seoul.go.kr/source.do)

| 2026년 2분기 자료 행 | 점포 전체·가맹 | 추정 거래 건수 | 거래액 ÷ 거래 건수 | 11~14시 거래 비중 |
| --- | ---: | ---: | ---: | ---: |
| 면목3·8동 | 58곳·22곳 | 193,760건 | 약 5,338원 | 28.10% |
| 면목4동 | 23곳·7곳 | 47,450건 | 약 5,449원 | 28.81% |
| 면목7동 | 36곳·9곳 | 115,604건 | 약 5,636원 | 26.21% |

면목3·8동의 06~11시는 22.74%, 11~14시는 28.10%, 14~17시는 24.42%다. 구간 비중을 시간 폭으로 나눈 평균은 06~11시 약 4.55%/시간과 11~14시 약 9.37%/시간이다. 최초 게임 카페는 **하루 목표 주문 수**와 **시간대 배분**을 분리하고, 메뉴·채널별 잔수와 대기 이탈은 실측 또는 명시 가정이 들어왔을 때 연결한다. 교통·생활인구는 방문 가능성의 추가 자료다. 한 사람의 지하철 이용과 카페 구매를 직접 연결할 근거는 없다. [서울 길단위 인구](https://data.seoul.go.kr/dataList/OA-22178/S/1/datasetView.do) · [코넬 음식점 운영 연구](https://ecommons.cornell.edu/entities/publication/587690db-1530-4bd5-9798-ad73f4c8920d)

중랑구 16개 행정동으로 대조 범위를 넓혔다. 2025년 2분기와 2026년 2분기에 거래 행이 모두 있는 15개 동을 비교하니 11~14시 건수 비중은 합계 기준 **28.05% → 27.72%**였다. 2026년 동별로는 **25.41~35.25%**였다. 면목5동은 점포 행이 있으나 같은 업종 거래 행을 확인하지 못해 비중 계산에서 제외하고 결측으로 보존했다. 상권 전체의 평균 비중을 모든 동의 주문표에 고정하면 차이가 사라진다. [서울 추정매출](https://data.seoul.go.kr/dataList/OA-22175/S/1/datasetView.do) · [서울 점포 수](https://data.seoul.go.kr/dataList/OA-22172/S/1/datasetView.do)

같은 2026년 2분기 7호선 사가정역의 3개월 공식 원본을 대조했다. 승차 **1,489,237건**, 하차 **1,500,663건**은 카드 태그 집계다. 승차 중 06~11시는 **45.50%**, 11~14시는 **15.60%**다. 같은 구간 면목3·8동 커피·음료 거래는 **22.74%**, **28.10%**였다. 게임에서 출근 이동과 카페 주문의 분포에 이 두 곡선을 각각 참고한다. 역 이용 중 실제로 카페에 들른 비율은 미확인이다. [서울 지하철 시간대별 승하차](https://data.seoul.go.kr/dataList/OA-12252/S/1/datasetView.do) · [월별 원본 대조 기록](../../../../artifacts/local/public-data/cafe-component-evidence-20261129/rail/sagajeong-rail-2026q2.json)

지도 후보 집계와 동별 업종 통계도 다르다. 2026-11-19에 수집한 중랑구 16동 소진공 API 보존본에서 상권업종 `I21201` 카페의 고유 업체 ID는 511개였고, 그중 표준산업분류 `I56221` 커피 전문점 ID는 471개였다. 해당 카페 상권업종 밖에 커피 전문점으로 분류된 ID가 2개 더 있었다. 수집 시각은 저장돼 있고 원천 기준월은 미확인이다. 서울시 2026년 2분기 커피·음료 집계는 총 642곳, 그중 가맹 200곳이다. 개별 후보 위치와 동별 경쟁 밀도·가맹 비중에 각각 이용한다. 개·폐업은 동일 기준의 추적 지표가 필요하다. [소진공 상가정보 API](https://www.data.go.kr/data/15012005/openapi.do) · [소진공 업종코드](https://www.data.go.kr/data/15067631/fileData.do) · [서울 점포 수](https://data.seoul.go.kr/dataList/OA-22172/S/1/datasetView.do)

면목3·8동 길단위 유동인구의 같은 분기 집계에서 11~14시 비중은 두 해 **11.59% → 11.66%**였다. 같은 동 커피 거래는 **30.33% → 28.10%**였고, 면목4동 거래는 **26.33% → 28.81%**였다. 길단위 인구는 통신 자료에서 도로 단위로 배분한 추정인구다. 2026년 면목3·8동 커피 거래의 주중 137,168건 및 점심 54,442건은 각기 총 193,760건의 별도 합계다. 같은 추정 주변합을 만족하는 **주중 점심** 교차값의 범위는 0~54,442건이다. 두 비율을 곱한 약 38,541건은 요일과 시간대가 독립이라는 가정값이다. 출근 이동·길단위 인구·업종 거래를 각기 읽고, 요일과 시간대의 교차 수요는 다른 근거가 있을 때 반영한다. [서울 길단위 인구](https://data.seoul.go.kr/dataList/OA-22178/S/1/datasetView.do) · [서울 추정매출](https://data.seoul.go.kr/dataList/OA-22175/S/1/datasetView.do) · [교차 조회 후보의 공개 설명서](https://bigdata.seoul.go.kr/data/selectSampleData.do?sample_data_seq=333)

전국 단위에서 공정위의 2025년 가맹사업 현황은 2025년 말 커피 브랜드 921개와 2024년 말 가맹점 29,101개를 제시한다. 평균 가맹점 매출 2억 5,400만 원은 매출 기재 정보공개서의 가중평균이다. 국가데이터처 2024년 조사 잠정치의 **커피·비알코올음료**는 가맹점 34,735개와 점포당 매출 2억 1,900만 원이다. 모집단과 조사 방법의 차이를 기록해 지도·시장 관찰에는 각 출처의 집계 단위를 유지한다. KOSIS 외식 커피 CPI는 가격 환경 지표다. [공정위 가맹사업 현황](https://eiec.kdi.re.kr/policy/materialView.do?num=279336&topic=C) · [국가데이터처 2024 가맹 통계 잠정](https://mods.go.kr/boardDownload.es?bid=240&list_no=442537&seq=6) · [KOSIS 전국 품목별 물가](https://kosis.kr/statHtml/statHtml.do?orgId=101&tblId=DT_1J22112)

## 인건비, 영업비와 현금

### 개설비와 월 운영비

2026년 11월 29일의 본사 공개 10평 표를 비교했다. 모두 부가세 별도 표시이며 동일 일자의 페이지마다 견적의 조건과 포함 범위를 확인했다. 브랜드별 정확한 임대차 조건이나 별도 공사 견적은 미확인이다.

| 10평 본사 공개표 | 합계 | 포함·제외가 달라지는 예 |
| --- | ---: | --- |
| 컴포즈 창업비용 및 절차 | 70,630,000원 | 도면기획관리 350만 원·DID 4대 포함. 간판·POS·오토탬핑기·초도품 별도. 이행보증 500만 원은 보증보험 대체 안내. [본사](https://composecoffee.com/composefranchise) |
| 컴포즈 별도 개설비 페이지 | 67,080,000원 | 오토탬핑기 포함. 도면기획관리 독립 행이 없고 주방·기계·DID 단가가 다름. 두 페이지 간 적용 우선순위 미확인. [본사](https://composecoffee.com/startupcost) |
| 메가MGC 개설비 | 74,235,500원 | 4m 간판·사인과 일부 홍보물 포함. 외관·가구·전기증설·POS·키오스크 별도. 임차·권리금·초도 금액 미기재. [본사](https://mega-mgccoffee.com/startup/cost/) |
| 빽다방 개설비 | 65,530,000원 | 초도품 250만 원, 반환 조건이 표시된 물류보증금 150만 원 포함. POS·DID·설계 별도. 가맹비는 대시 표시. [더본창업센터](https://start.theborn.co.kr/paikdabang) |

장비 구입은 설치된 작업 자원, 공사는 장소에 종속되는 시설, 초도품은 재고로 연결한다. 반환 가능한 보증금에는 회수조건, 보증보험에는 보험료와 기간을 둔다. 개업 전 지출과 개업 후 월세·로열티·유지보수는 서로 다른 시점의 비용 또는 현금이다.

한국농촌경제연구원의 **2025년 8~10월 방문 조사 및 보완조사**에는 2024년 재무 실적과 운영·채널 지표가 있다. 표본 평균은 10평 점포 월 650만 원 가정을 검토할 때 쓰는 범위 근거다. 전국 커피 전문점 261곳은 가맹 여부를 포함하며, 가맹 비알코올 음료점 140곳은 기타 음료점도 포함한다. 두 조건을 모두 충족하는 점포는 양쪽 표본에 들어갈 수 있다. [본보고서 조사 개요, 인쇄 21쪽](https://www.krei.re.kr/foodInfo/board/atchDown.do?no=113528#page=43)

| 2025년 조사 지표 | 커피 전문점 261곳 | 가맹 비알코올 음료점업 140곳 |
| --- | ---: | ---: |
| 연 매출 | 약 1억 9,695만 원 | 3억 1,160만 원 |
| 연 식재료비 | 약 7,692만 원 | 1억 2,372만 원 |
| 월 환산 고용인 인건비 | 약 270만 원 | 약 533만 원 |
| 월 환산 임차료 | 약 138만 원 | 약 205만 원 |
| 연 영업이익 | 약 1,749만 원 | 2,591만 원 |
| 하루 영업시간 | 11.4시간 | 13.0시간 |
| 매월 영업일 수 | 28.0일 | 29.2일 |
| 매출 비중 매장 · 배달 · 포장 | 64.8% · 8.8% · 26.4% | 54.6% · 13.4% · 32.0% |

매출부터 영업이익까지 2024년 실적이며, 직원 인건비와 임차료는 연 평균을 12로 나눴다. 조사 손익에는 대표자와 가족 인건비가 별도 비용으로 잡힌다. 가맹 비알코올 음료점 표본의 대표자 인건비는 약 월 269만 원이다. **점주가 자기 노동비를 차감하기 전 얼마를 가져가는지** 묻는 계산과 조사 영업이익 사이에는 이 비용 차이가 있다. 장부에 직원 인건비, 점주 노동비, 인출액을 구별한다. 채널 지표의 분모는 매출이며 주문·제조 잔수에는 별도 자료가 필요하다. [KREI 본보고서 인쇄 112·116·221·321쪽](https://www.krei.re.kr/foodInfo/board/atchDown.do?no=113528) · [통계보고서 인쇄 47·49·115·164~182쪽](https://www.krei.re.kr/foodInfo/board/atchDown.do?no=113529) · [최저임금위원회 연도별 기준](https://www.minimumwage.go.kr/minWage/policy/decisionMain.do)

기존 r2의 월 **650만 원**은 임차 200만, 직원 350만, 공과금 50만, 관리·수선·POS 35만의 가정과 공개판 기준 부가세 제외 메가MGC 로열티 15만 원을 합친 값이다. 같은 가정의 컴포즈는 로열티 20만 원을 더해 655만 원이다. 이 숫자는 매장 비용표의 가정으로 유지한다. 고용 시간과 점주 노동시간을 늘리면 인건비와 처리 여력을 각각 새로 계산하고, 카드 결제 총액과 세금 기준 매출, 점주 세후 인출 가능액의 기간을 맞춘다. [기존 비교 가정](../../Planning/시스템/PLAN-SYSTEM-REGIONAL-OPERATOR-SIMULATION/coffee-one-cup-chain-and-multiscale-balance.design.r214.md#원두-유통-r2--컴포즈커피-한-잔의-손익과-납품가) · [부가가치세법 제46조](https://www.law.go.kr/lsLawLinkInfo.do?chrClsCd=010202&lsJoLnkSeq=900315858)

별도 검산으로 2026년 최저시급 10,320원에서 주 40시간 직원과 주 15시간 직원이 각자 조건을 충족한다고 가정했다. 주휴를 포함해 월 유급시간 209+78시간이면 세전 급여 **296.2만 원**이다. 두 사람이 가입·퇴직 요건을 충족한다는 예에서 소규모 사업주 부담 보험과 연간 퇴직급여의 월 환산분을 더하면 **약 352.9만 원**이다. 월별 실제 근무·보험 부과 기준·가산이나 지원금은 점포별 입력이다. 주휴·휴게·청소·교육은 유급시간과 제조 가능 시간에 각기 반영한다. [최저임금위원회](https://www.minimumwage.go.kr/minWage/policy/decisionMain.do) · [고용노동부 단시간 주휴 산정](https://1350.moel.go.kr/home/hp/data/faqView.do?faq_idx=1000000822) · [국민연금 보험료](https://www.nps.or.kr/pnsinfo/ntpsklg/getOHAF0016M0.do?menuId=MN24001108) · [건강·요양 보험료](https://edi.nhis.or.kr/portal/images/popup/20251204_pop01longdesc.html) · [고용보험](https://www.moel.go.kr/info/astmgmt/employ/employList.do) · [2026 산재 요율](https://www.moel.go.kr/info/lawinfo/instruction/view.do?bbs_seq=20251201757) · [퇴직급여법 제20조](https://law.go.kr/lsLinkCommonInfo.do?lsJoLnkSeq=1030452237)

개인 일반과세의 예에서 부가세 포함 결제 2,000원은 공급가 약 1,818.18원과 매출 부가세 약 181.82원이다. 결제 수수료 0.4%를 결제액에 적용하는 기존 가정이면 8원이 별도로 남는다. 적격 카드매출 신고 공제는 결제일의 현금 입금과 별개다. 사업소분 주민세, 세후 점주 인출, 개업비 회수는 기간과 요건을 붙인다. 게임의 초깃값에는 결제액·세금·수수료·정산 예정일의 분리 의미를 적용하고, 세율과 공제의 구현 여부는 검토 상태로 둔다. [부가가치세 공급가와 세율](https://law.go.kr/lsLinkCommonInfo.do?lsJoLnkSeq=1021856605) · [국세청 신고 기간](https://www.nts.go.kr/nts/cm/cntnts/cntntsView.do?cntntsId=7694&mi=2271) · [서울 서초구 사업소분](https://www.seocho.go.kr/site/tax/02/10201040000002023050810.jsp) · [국세청 개인사업자 본인 급료](https://taxlaw.nts.go.kr/qt/USEQTA002P.do?ntstDcmId=010000000000314800)

월세를 내는 비알코올 음료점만 비교한 별도 표에서는 가맹 133곳 월평균 **220.8만 원**, 비가맹 180곳 **124.2만 원**이었다. 가맹 중 **64.0%**는 월 100만 원 이상 300만 원 미만 구간이다. 이는 월세가 있는 점포의 응답 분포이며, 위 전체 점포 연 임차료의 월 환산값과 분모가 다르다. 입지·면적·매출의 차이를 통제한 효과는 미확인이다. [KREI 본보고서 인쇄 100~101쪽, 표 2-18-2·3](https://www.krei.re.kr/foodInfo/board/atchDown.do?no=113528#page=122)

게임의 점포 손익은 매출에서 실제 사용한 로트 원가·포장비·수수료·점포 부담 할인과 기간 비용을 차감한다. 보증금·설비·초도재고는 개업 자금, 구입대금·판매대금·정산 예정일은 현금, 이익은 별도 지표다. r3 가상 가격으로 원두 1kg을 18,000G에 선결제하고 10잔을 판매한 예는 **영업이익 +211G**지만 카드 대금이 들어오기 전 현금 증감은 **−29,000G**다. 정산 후 현금 증감 **−14,000G**와 남은 원두 재고 **14,211G**를 합하면 그 기간의 이익과 일치한다. 가맹점·본부는 장부를 별도로 보유하며, 가상 공급망 전체를 볼 때만 같은 범위의 내부 거래를 상계한다. [OpenStax 손익분기](https://openstax.org/books/principles-managerial-accounting/pages/3-2-calculate-a-break-even-point-in-units-and-dollars) · [OpenStax 현금예산](https://openstax.org/books/principles-managerial-accounting/pages/7-3-prepare-financial-budgets) · [IAS 7 현금흐름](https://www.ifrs.org/issued-standards/list-of-standards/ias-7-statement-of-cash-flows/)

### 가상 원두 로트 검산

r3의 시험 조건인 원두 투입 20g·취급 손실 5%, 1,500G 판매가, 그 밖의 변동비 200G, 하루 고정비 9,000G를 고정했다. 동일 품목에서 먼저 받은 원두 120g은 18,000G/kg이다. 새로 도착한 120g은 20,000G/kg이며 80g만 검수 합격했다고 가정했다.

| 주문 10잔 | 판매 | 재고 부족으로 미제공 | 영업손익 |
| --- | ---: | ---: | ---: |
| 주문 전까지 새 로트 가용 전환 미완료 | 5잔 | 5잔 | −4,395G |
| 주문 전 새 로트 80g 가용, 40g 격리 | 9잔 | 1잔 | −849G |

별도 재고가 충분한 11잔에서는 이전 단가 로트 10잔분과 새 단가 로트 1잔분을 쓰면 **+1,089G**, 전량을 새 단가로 소급 계산하면 **+668G**가 된다. 최초 비교는 이전 단가 재고를 먼저 사용한다는 검산 가정이다. 실제 제조에서 먼저 꺼내는 로트, 판매용으로 풀리는 시점, 판매에 기록된 실제 차감을 조립할 때 결과를 다시 계산할 수 있다. [검산 결과](../../../../artifacts/local/public-data/cafe-component-evidence-20261129/검산한-관측과-계산.json)

### 월별 조달 변동과 공급 조건 비교

2024~2025년 생두 수입을 추가 조회해 24개월로 맞췄다. 월별 CIF 미화금액과 순중량을 합산한 결과는 2024년 169,342,917.170kg·4.831 USD/kg, 2025년 167,421,062.365kg·7.242 USD/kg이었고, 연간 응답과 금액·물량이 일치했다. 볶은 커피 관측 범위는 앞의 2025년 1~10월이다. [UN Comtrade 생두 월별 API 예시](https://comtradeapi.un.org/public/v1/preview/C/M/HS?period=202512&reporterCode=410&cmdCode=090111&flowCode=M&partnerCode=0&partner2Code=0&customsCode=C00&motCode=0&maxRecords=20)

게임 공급가 18,000G/kg에서 40%만 외부 지표 비율에 연동하는 별도 가정을 두고, 월별 CIF USD/kg의 환율 환산값을 가격 입력으로 썼다. 2024년 1월을 기준으로 놓고, 23개월 동안 월별 갱신은 직전 달 관측을, 분기별 갱신은 직전 분기 말 관측을 사용했다. 첫 분기의 남은 두 달에는 최초 기준가를 유지했다. 실제 자료의 발표 지연과 매입 재고는 이 비교 범위 밖이다.

| 가상 가격 갱신 | 기간 중 단가 변화 | 가장 높은 하루 손익분기 |
| --- | ---: | ---: |
| 매월 | 22회 | 13잔 |
| 분기 | 7회 | 12잔 |

23개월 중 3개월은 두 방식의 손익분기 잔수가 달랐다. 예를 들어 2025년 6월은 월 갱신 13잔, 분기 갱신 12잔이었다. 공급가를 언제 고치느냐가 동일한 원재료 가격 경로에서 비용을 바꾸는 예다. 계약 상대의 부담·지급·재고는 별도 검증해야 한다. [미 연준 환율](https://fred.stlouisfed.org/series/EXKOUS) · [가상 검산 JSON](../../../../artifacts/local/public-data/cafe-component-evidence-20261129/검산한-관측과-계산.json)

## 서적과 게임 적용

- 한국커피협회 『커피 바리스타 기본서』 3~6장과 8장은 추출·응용음료·생두와 원두·기계·관능을 구분한다. Elsevier 『Espresso Coffee: The Science of Quality』 2판과 『The Craft and Science of Coffee』 8·9·11~15장은 품질·거래·로스팅·분쇄·신선도·추출의 공개 목차를 확인했다. 전문을 읽은 범위와 목차 확인 범위는 구분한다. [국회도서관 한국커피협회 기본서](https://dl.nanet.go.kr/detail/MONO12025000028757) · [Espresso Coffee](https://shop.elsevier.com/books/espresso-coffee/illy/978-0-12-370371-2) · [The Craft and Science of Coffee](https://shop.elsevier.com/books/the-craft-and-science-of-coffee/folmer/978-0-12-803520-7)
- 『Food and Beverage Cost Control』 8판은 메뉴 원가·재고·인력을 다루고, OpenStax 관리회계 3.4는 단품과 다품목 손익을 나눈다. Pearson 『Supply Chain Management』 7판의 재고·리드타임·성과 지표는 재고와 공급조건을 비교할 때 적용한다. 출판사 목차는 더 깊게 읽을 부분의 근거로, 공개 본문은 계산 근거로 사용한다. [Wiley 원가관리](https://www.wiley.com/en-us/food-and-beverage-cost-control-8th-edition-p-9781394365968) · [OpenStax 다품목 손익분기](https://openstax.org/books/principles-managerial-accounting/pages/3-4-perform-break-even-sensitivity-analysis-for-a-multi-product-environment-under-changing-business-situations) · [Pearson 공급망 관리](https://www.pearson.com/se/Nordics-Higher-Education/subject-catalogue/decision-science/Chopra-supply-chain-management.html)
- OpenStax 관리회계 10.3의 직접 생산·구매 비교는 선택에 따라 달라지는 비용과 기회비용을 읽는다. 이미 지급해 되돌릴 수 없는 설비비는 투자 기록에, 두 선택에 공통인 임차료는 기간 비용에 남긴다. 직접 로스팅과 구매의 차이는 가공비와 운송비, 비워지는 설비를 다른 곳에 쓸 기회에서 계산한다. SCA 공개 교육 과정은 원두 상태·추출 보정·우유·작업대 정리·위생과 고객 경험을 각각 다룬다. 교육 시간과 교육 뒤 작업 품질·재작업에 미치는 영향은 게임의 별도 시제품 값이다. [OpenStax 직접 생산과 구매](https://openstax.org/books/principles-managerial-accounting/pages/10-3-evaluate-and-determine-whether-to-make-or-buy-a-component) · [SCA 교육 과정](https://sca.coffee/education/courses)
- Blair·Lafontaine의 『The Economics of Franchising』은 3장 가맹 계약 초록과 전체 공개 목차를 확인했다. 초기 가맹비·로열티·판촉비, 직영과 가맹의 배치, 품질 통제와 지정 공급은 별도 설계 항목이다. 코넬 음식점 운영 연구는 좌석과 함께 주방·메뉴·인력을 처리 여력으로 본다. 게임에서 매장 좌석을 쓰는 주문과 테이크아웃의 시간당 제조 잔수는 서로 다른 병목을 읽는다. [Cambridge 공개 목차](https://assets.cambridge.org/97805217/72525/toc/9780521772525_toc.pdf) · [3장 초록](https://www.cambridge.org/core/books/abs/economics-of-franchising/franchise-contracts/868A2B2B373C260426156008329F9340) · [Cornell 보고서 5쪽](https://ecommons.cornell.edu/bitstream/handle/1813/71185/Kimes_2004_Restaurant_revenue.pdf?sequence=1)
- Adams·Dormans의 『Game Mechanics: Advanced Game Design』 4장 내부 경제, 6장 피드백, 8장 모의 균형, 9장 경제 구성의 공개 목차를 읽었다. 게임은 원두와 현금을 보유량으로, 로스팅·구매·판매를 보유량을 바꾸는 규칙으로 다루고, 품절·대기·운전자금의 결과를 선택으로 돌려준다. 책이 홍달의 수치나 권한을 정해 주지는 않는다. [출판사 목차와 공개 견본](https://www.peachpit.com/store/game-mechanics-advanced-game-design-9780132946681)

## 구성 대장에 연결할 자료와 남은 값

| 게임 구성 | 현재 넣을 수 있는 근거 | 현장 확인 또는 설계 검증이 필요한 값 |
| --- | --- | --- |
| 원두 | 상태·단위·로트·수율, 공개 수입 변동과 표본 | 실제 원두 계약가, 등급별 배합, 월별 납기와 유통수율 |
| 발주·검수 | 시점별 견적 사본, 최소량과 포장, 인수/격리, 공급가 변경 이력 | 현행 가맹 계약, 품목별 발주 조건, 실제 차량·센터 간선 |
| 메뉴·설비 | 레시피 구조, 다른 작업들의 자원 충돌, 로트·제빙기 고장 회복 | 컴포즈·메가 실제 레시피, 주문~인수 시간·장비 이용률 |
| 수요와 일자리 | 동별 시간대 비중, 업체 영업시간, 유급 근무와 가용 시간 | 단품 판매 비중·가격 탄력성·대기 이탈, 실제 동시근무 |
| 장부와 게임 목표 | 재고·손익·현금의 연결, 규모별 비용표, 게임 화폐 검산 | 정식 G 가격·고정비·시간 배율·판매권한, 점포별 정산 계약 |

기존 r3의 가상 본부·점포, 발주와 입고 사본을 사용해 손익, 정산 대기, 원가 변경, 제조 병목을 독립적으로 검산할 수 있다. 외부 자료는 관찰과 초기 가정의 근거다. 공식 게임 가격·수요와 Unity 연결은 검토 대기 상태다. [원두 유통 r3](../../Planning/시스템/PLAN-SYSTEM-REGIONAL-OPERATOR-SIMULATION/coffee-one-cup-chain-and-multiscale-balance.design.r214.md#원두-유통-r3--카페-경영-구성-요소)

| 연결할 곳 | 공통 업무에서 유지할 관계 | 카페에서 추가로 읽을 상태 |
| --- | --- | --- |
| 가상 본부·점포·공급안 | 주체가 소유한 조달 조건과 점포 발주 사본 | 생두·볶은 원두, 로스터 가용량, 가맹 원두 지정 여부 |
| 입고·재고 | 상품과 단위 판본, 납품지, 현재 장소·보유 주체, 합격·격리·이동·폐기 | 산지/배합 로트, 원두 수율, 우유 냉장·개봉, 컵과 뚜껑 호환 |
| 주문·레시피 | 주문품목의 메뉴 판본·수량·채널, 제조 결과, 실제 사용 재료 | 추출량과 투입량의 단위, 그라인더·머신 그룹·스팀·제빙기의 처리 제약 |
| 점포 영업 | 영업시간, 직원 근무와 설비, 수요·수락·완료·미제공 | 상권별 주문 시간대, 피크 때 준비 자원과 컵·얼음 수량 |
| 결산 | 매출·사용원가·정기비·현금·미수 정산과 비용 책임 주체 | 원두 인상분의 본부·가맹점 부담, 쿠폰 지원·로열티·후속 주문 자금 |

Unity `67c04fa` 소스에서 `SessionFranchiseSupplyPort`의 발주 미리보기·확정, `StoreOperationsModule`의 인수·격리·거절별 재고 반영을 확인했다. 같은 점포 모듈의 제조 동작은 가용량을 차감하고 바로 가상 매출을 기록한다. 판매용 로트별 사용원가 및 제조·판매·정산 분리는 이 동작을 보완할 때 읽을 연구 항목이다. 이번 증거 수준은 문서·소스 대조와 독립 산식이며 실제 플레이는 검증 대기 상태다. [현재 r3 소스 대조](../../Planning/시스템/PLAN-SYSTEM-REGIONAL-OPERATOR-SIMULATION/coffee-one-cup-chain-and-multiscale-balance.design.r214.md#현재-게임에서-재사용할-것) · [공급망 상태와 읽기 사본](../../../Architecture/프랜차이즈공급망SimulationProjection.md)

## 검산 자료

[관측과 계산 JSON](../../../../artifacts/local/public-data/cafe-component-evidence-20261129/검산한-관측과-계산.json)에는 서울 인접 행정동 18행과 중랑구·사가정역 비교, 월별 생두 24건과 볶은 커피 10건 및 2026년 빈 응답 10개, 연간 수입 상대국, KREI 조사값, 한국맥널티 원본 지문과 가상 골드 산식을 담았다. [검산 도구](../../../../artifacts/local/public-data/cafe-component-evidence-20261129/verify_and_summarize.py)는 서울 공표자료와 기존 데이터베이스를 읽기 전용으로 확인하고 수입·조사·공시 자료를 재계산한다. KREI 표의 단위와 비용 열은 PDF 이미지와 대조했다. [공시 API 수집 기록](../../../../artifacts/local/public-data/cafe-component-evidence-20261129/raw/opendart-mcnulty-api-receipts.json)에는 요청 경로·시각과 응답 지문을 보존했다.
