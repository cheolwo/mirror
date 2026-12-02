"""Turn verified OpenDART rows into the internal company-diorama inputs."""

from __future__ import annotations

from datetime import date, timedelta
import math
import re


PERIODS = ("current", "prior", "prior2")
ANNUAL = "11011"
PERIOD_NAMES = {"11013": "1분기", "11012": "반기", "11014": "3분기"}
ACCOUNT_KEYS = {
    "revenue": "revenue",
    "op_income": "operating_profit",
    "net_income": "net_income",
    "op_cash": "operating_cash_flow",
    "liabilities": "liabilities",
    "equity": "equity",
    "inventory": "inventory",
    "capital_stock": "capital_stock",
}
EXTRA_ACCOUNTS = {
    "inventory": ("Inventories", {"재고자산", "재고자산합계"}),
    "capital_stock": ("IssuedCapital", {"자본금", "납입자본금"}),
}
RECEIPT = re.compile(r"[0-9]{14}")
TRADE_WARNING = re.compile(r"관리종목|불성실공시법인|상장폐지|거래정지|회생")
RESOLVED_WARNING = re.compile(r"^(?:절차|사유)?(?:지정|신청|결정)?(?:해제|해소|취소|철회|취하|종결|종료|기각)")
RED_FLAG = re.compile(r"전환가액조정|감자|철회|번복|해지|해제|지연|유보|한정|의견거절|계속기업|불성실공시|관리종목")
BLUE_FLAG = re.compile(r"증자|사채")
GOLD_FLAG = re.compile(r"계약|수주")
AUDITOR_SECTION = re.compile(r"독립된감사인(?:의)?(?:감사)?보고서")
AUDIT_TOPIC = re.compile(r"계속기업")
GOING_PRESENT = re.compile(r"중요한불확실성(?:이|은)?(?:존재함을나타내|존재하고있|존재합|존재함|있습니다)")
GOING_ABSENT = re.compile(r"중요한불확실성(?:이|은|에대해)?(?:존재하지않|없습니다|없음|해당사항없)")
GOING_GENERIC = re.compile(r"존재하는지여부|존재한다면|존재한다고결론|존속능력을평가|공시할책임|존재하는경우")
MODIFIED_OPINION = re.compile(r"한정의견|부적정(?:의견|하게표시)|의견거절|의견을표명하지않")
DATE_YEAR = re.compile(r"(?<![0-9])(20[0-9]{2})(?:년|[./-][0-9]{1,2})")
LOCATION_KEYS = ("zip_member", "document_name", "section_path", "nearest_subheading", "block_number", "table_number", "row")
SITE_NAMES = {"사업장", "사업장명", "사업소", "공장", "공장명", "주요사업장", "생산시설"}
SITE_LOCATIONS = {"주소", "소재지", "위치"}
EMPTY_LOCATION = re.compile(r"^(?:-|—|–|없음|해당사항없음|해당사항없습니다)?$|(?:등|외)$")
STREET_NUMBER = re.compile(r"(?:로|길)\s*[0-9]+|[0-9]+(?:-[0-9]+)?번지")
SHARE_PCT = re.compile(r"(?:100(?:\.0+)?|[0-9]{1,2}(?:\.[0-9]+)?)%")


def _text(value):
    return re.sub(r"\s+", "", value or "")


def _date(value):
    if isinstance(value, date):
        return value
    try:
        return date.fromisoformat(value)
    except (TypeError, ValueError):
        return None


def _receipt(value):
    return isinstance(value, str) and bool(RECEIPT.fullmatch(value))


def _account(rows, key, legacy):
    if key in EXTRA_ACCOUNTS:
        concept, names = EXTRA_ACCOUNTS[key]
        sheets, codes = {"BS"}, legacy.ifrs_ids(concept)
        if key == "capital_stock":
            codes = codes | {"dart_IssuedCapital"}
    else:
        sheets, codes, names = legacy.METRIC_SHEETS[key], legacy.METRIC_IDS[key], legacy.METRIC_NAMES[key]
    eligible = [(index, row) for index, row in enumerate(rows) if row.get("sj_div") in sheets]
    standard = [(index, row) for index, row in eligible if legacy._normalized_text(row.get("account_id")) in codes]
    return standard or [
        (index, row) for index, row in eligible
        if legacy._normalized_text(row.get("account_id")) in legacy.NO_STANDARD_ID
        and legacy._normalized_text(row.get("account_nm")) in names
    ]


def _cell(selected, field, report_code, year, legacy):
    if not selected or any(_text(row.get("currency")).upper() not in legacy.KRW_CURRENCIES for _, row in selected):
        return None, []
    amounts = {legacy._amount(row.get(field)) for _, row in selected}
    if len(amounts) != 1 or None in amounts:
        return None, []
    return amounts.pop(), [
        {"endpoint": "fnlttSinglAcntAll.json", "rcept_no": row.get("rcept_no"),
         "index": index, "sheet": row.get("sj_div"), "account_id": row.get("account_id"),
         "account_name": row.get("account_nm"), "field": field,
         "request_report_code": report_code, "request_year": year}
        for index, row in selected
    ]


def _matching_rows(rows, report_code, year):
    for field, requested in (("reprt_code", report_code), ("bsns_year", str(year))):
        if any(field in row and str(row[field]) != requested for row in rows):
            return []
    return rows


def _same_report_kind(first, second):
    for key in ("corp_code", "fs_div"):
        first_values = {row[key] for row in first if row.get(key)}
        second_values = {row[key] for row in second if row.get(key)}
        if len(first_values) > 1 or len(second_values) > 1:
            return False
        if first_values and second_values and first_values != second_values:
            return False
    return True


def _quarter_cell(account, key, period, report_code, year, legacy):
    if key in {"revenue", "operating_profit", "net_income"}:
        field = "thstrm_add_amount" if period == "current" else "frmtrm_add_amount"
        value, proof = _cell(account, field, report_code, year, legacy)
        if value is not None or report_code != "11013":
            return value, proof
        field = "thstrm_amount" if period == "current" else "frmtrm_q_amount"
        return _cell(account, field, report_code, year, legacy)

    if period == "current":
        return _cell(account, "thstrm_amount", report_code, year, legacy)
    if key == "operating_cash_flow":
        # Read only a column whose label establishes the comparison period.
        # Quarter reports can put the cash-flow comparison in frmtrm_q_amount.
        if report_code == "11012":
            same_period = re.compile(r"반기|(?:[0-9]기)?2분기")
        else:
            same_period = re.compile(PERIOD_NAMES[report_code])
        for name, amount in (("frmtrm_q_nm", "frmtrm_q_amount"), ("frmtrm_nm", "frmtrm_amount")):
            if account and all(same_period.search(_text(row.get(name))) for _, row in account):
                value, proof = _cell(account, amount, report_code, year, legacy)
                if value is not None:
                    return value, proof
    return None, []


def extract_period_metrics(rows, report_code, year, compare_rows=None, *, legacy_metrics=None):
    """Preserve annual statements and compare only the same fiscal period otherwise.

    The optional comparison rows must be from the same scope and report kind one year ago.
    """
    if legacy_metrics is None:
        import metrics as legacy_metrics
    if report_code not in {ANNUAL, *PERIOD_NAMES}:
        raise ValueError("지원하지 않는 정기보고서 코드")
    rows = _matching_rows(rows, report_code, year)
    compare_rows = _matching_rows(compare_rows or [], report_code, year - 1)
    if not rows or not _same_report_kind(rows, compare_rows):
        compare_rows = []

    values, evidence = {}, {}
    for field, key in ACCOUNT_KEYS.items():
        account = _account(rows, key, legacy_metrics)
        if report_code == ANNUAL:
            cells = [
                _cell(account, column, report_code, year, legacy_metrics)
                for column in ("thstrm_amount", "frmtrm_amount", "bfefrmtrm_amount")
            ]
        else:
            current = _quarter_cell(account, key, "current", report_code, year, legacy_metrics)
            prior = _quarter_cell(account, key, "prior", report_code, year, legacy_metrics)
            earlier = _account(compare_rows, key, legacy_metrics)
            if prior[0] is None:
                prior = _quarter_cell(earlier, key, "current", report_code, year - 1, legacy_metrics)
            prior2 = _quarter_cell(earlier, key, "prior", report_code, year - 1, legacy_metrics)
            cells = [current, prior, prior2]
        values[field] = {period: cell[0] for period, cell in zip(PERIODS, cells)}
        evidence[field] = {period: cell[1] for period, cell in zip(PERIODS, cells)}
    return values, evidence


def _direct_audit_findings(root, member, fiscal_year, legacy):
    """Return only findings whose auditor attachment and opinion identify the fiscal year."""
    document_name = next((legacy._text(node) for node in root if legacy._tag(node) == "DOCUMENT-NAME"), "")
    if _text(document_name) not in {"감사보고서", "연결감사보고서", "독립된감사인의감사보고서"}:
        return []
    ordinal = 0
    paragraphs = []

    def visit(node, path=()):
        nonlocal ordinal
        tag = legacy._tag(node)
        if tag == "SECTION" or tag.startswith("SECTION-"):
            title = next((legacy._text(child) for child in node if legacy._tag(child) == "TITLE"), "")
            if title:
                path = (*path, title)
        if tag in {"TITLE", "SUBTITLE", "P", "TABLE"}:
            ordinal += 1
        if tag == "TABLE":
            return
        if tag == "P" and any(AUDITOR_SECTION.search(_text(part)) for part in path):
            paragraphs.append((legacy._text(node), path, ordinal))
        for child in node:
            visit(child, path)

    visit(root)
    years = {
        int(value) for original, _, _ in paragraphs[:16]
        if re.search(r"재무제표|재무상태|보고기간|회계연도", _text(original))
        for value in DATE_YEAR.findall(original)
    }
    if not years or max(years) != fiscal_year:
        return []
    findings = []
    previous = ""
    for original, path, block in paragraphs:
        compact = _text(original)
        location = {"zip_member": member, "document_name": document_name,
                    "section_path": list(path), "block_number": block}
        opinion = re.search(r"우리의의견으로는|우리는.*의견을표명하지않", compact)
        modified = MODIFIED_OPINION.search(compact + previous) if opinion else None
        if modified:
            findings.append(("audit_opinion", "적정 아닌 감사의견", location))
        elif opinion and re.search(r"공정하게표시|적정하게표시", compact):
            findings.append(("audit_opinion", "적정의견", location))
        concern = bool(AUDIT_TOPIC.search(compact) or AUDIT_TOPIC.search(previous))
        if concern and not GOING_GENERIC.search(compact):
            present = bool(GOING_PRESENT.search(compact))
            absent = bool(GOING_ABSENT.search(compact))
            if present != absent:
                finding = "불확실성 기재" if present else "기재 없음 명시"
                findings.append(("going_concern", finding, location))
        previous = compact
    return findings


def _segment_table(rows, year, member, path, table_number):
    for index, (_, cells, _) in rows:
        header = [_text(cell) for cell in cells]
        segments = [column for column, name in enumerate(header) if name in {"부문", "부문명", "사업부문", "영업부문", "구분"}]
        amounts = [column for column, name in enumerate(header) if name == "매출액"]
        shares = [column for column, name in enumerate(header) if name in {f"{year}년매출비중", "당기매출비중"}
                  or (len(amounts) == 1 and name in {"비중", "매출비중"})]
        if len(segments) != 1 or len(shares) != 1:
            if index >= 4:
                return []
            continue
        result = []
        for row_number, (_, values, _) in rows:
            if len(values) != len(header):
                continue
            title, share = (" ".join(values[col].split()) for col in (segments[0], shares[0]))
            compact_title = _text(title)
            if compact_title in {"", "합계", "총계", "계"} or not SHARE_PCT.fullmatch(_text(share)):
                continue
            if header[segments[0]] == "구분" and not compact_title.endswith("부문"):
                continue
            result.append({"name": title, "share_reported": share,
                           "revenue_reported": values[amounts[0]] if len(amounts) == 1 else None,
                           "location": {"zip_member": member, "section_path": list(path),
                                        "table_number": table_number, "row": row_number}})
        # A single row cannot establish a partition of reported business segments.
        return result if len(result) >= 2 else []
    return []


def _annual_report_fields(root, member, year, legacy):
    if not any(legacy._tag(node) == "DOCUMENT-NAME" and _text(legacy._text(node)) == "사업보고서" for node in root):
        return [], []
    sites, shares = [], []
    table_number = 0

    def visit(node, path=()):
        nonlocal table_number
        tag = legacy._tag(node)
        if tag == "SECTION" or tag.startswith("SECTION-"):
            title = next((legacy._text(child) for child in node if legacy._tag(child) == "TITLE"), "")
            if title:
                path = (*path, title)
        if tag == "TABLE":
            table_number += 1
            context = _text(" ".join(path))
            if not re.search(r"사업의내용|사업의개요|생산설비|주요사업장|기업의개요|회사의개요", context):
                return
            table_rows = list(legacy._rows(node))
            if not shares and re.search(r"사업의개요|회사의개요|주요제품및서비스", context):
                shares.extend(_segment_table(iter(enumerate(table_rows, 1)), year, member, path, table_number))
            rows = iter(enumerate(table_rows, 1))
            for index, (_, cells, _) in rows:
                header = [_text(cell) for cell in cells]
                names = [column for column, name in enumerate(header) if name in SITE_NAMES]
                locs = [column for column, name in enumerate(header) if name in SITE_LOCATIONS]
                if len(names) != 1 or len(locs) != 1:
                    if index >= 4:
                        return
                    continue
                for row_number, (_, values, _) in rows:
                    if len(values) != len(header):
                        continue
                    name, addr = (" ".join(values[col].split()) for col in (names[0], locs[0]))
                    if not name or _text(name) in {"계", "합계", "소계", "종합", "이전"} or EMPTY_LOCATION.search(_text(addr)):
                        continue
                    if len(name) > 80 or not 2 <= len(addr) <= 200:
                        continue
                    places = {"name": name, "location_reported": addr,
                              "precision": "street_address" if STREET_NUMBER.search(addr) else "reported_area",
                              "location": {"zip_member": member, "section_path": list(path),
                                           "table_number": table_number, "row": row_number}}
                    if not any(site["name"] == name and site["location_reported"] == addr for site in sites):
                        sites.append(places)
                break
            return
        for child in node:
            visit(child, path)

    visit(root)
    return sites, shares


def collect_report_sections(content, fiscal_year, legacy_report):
    """Reuse bounded document parsing and add evidence for the selected fiscal year."""
    extracted = legacy_report.extract_report(content)
    findings = []
    sites, shares = [], []
    try:
        for member, root, _, issue in legacy_report._read_xml_members(content):
            if not issue and root is not None:
                findings.extend(_direct_audit_findings(root, member, fiscal_year, legacy_report))
                locations, groups = _annual_report_fields(root, member, fiscal_year, legacy_report)
                sites.extend(locations)
                if not shares:
                    shares.extend(groups)
    except (ValueError, OSError, legacy_report.zipfile.BadZipFile):
        # The legacy pass already recorded the document error for the caller.
        pass
    extracted["fiscal_year"] = fiscal_year
    extracted["business_sites"] = sites or None
    extracted["segment_revenue_shares"] = shares or None
    for key, finding, location in findings:
        section = extracted["sections"][key]
        section["evidence"].append({
            **location, "status": "confirmed", "finding": finding, "period_scoped": True,
        })
        section["status"] = "confirmed"
        section["status_label"] = "원문 발췌 확인"
    return extracted


def _clamp(value):
    return min(1.0, max(0.0, value))


def _trend(series, previous):
    left, right = series[previous], series["current"]
    if left is None or right is None:
        return None
    return "↑" if right > left else "↓" if right < left else "→"


def _visible_flags(disclosures, as_of):
    first = as_of - timedelta(days=59)
    flags = {}
    for entry in disclosures:
        when = _date(entry.get("rcept_dt"))
        receipt = entry.get("rcept_no")
        title = entry.get("report_nm")
        if not _receipt(receipt) or not when or not first <= when <= as_of or not isinstance(title, str) or not title:
            continue
        compact = _text(title)
        risk = any(not RESOLVED_WARNING.match(compact[match.end():]) for match in TRADE_WARNING.finditer(compact))
        risk = risk and "철" not in (entry.get("rm") or "") and "[철회]" not in compact
        color = ("red" if risk or RED_FLAG.search(compact) else "blue" if BLUE_FLAG.search(compact)
                 else "gold" if GOLD_FLAG.search(compact) else None)
        flags[receipt] = {"date": when.isoformat(), "title": title, "rcept_no": receipt, "color": color, "risk": risk}
    return sorted(flags.values(), key=lambda item: (item["date"], item["rcept_no"]), reverse=True)


def _report_parts(report):
    extracted = report.get("sections") or {}
    return extracted.get("sections", extracted), extracted.get("fiscal_year")


def _audit_result(key, reports):
    """Read explicit findings from the newest eligible report for each criterion."""
    checked = set()
    for report in reports:
        receipt = report.get("rcept_no")
        if not _receipt(receipt) or receipt in checked:
            continue
        checked.add(receipt)
        sections, fiscal_year = _report_parts(report)
        entries = sections.get(key, {}).get("evidence", [])
        scoped = [entry for entry in entries if entry.get("status") == "confirmed" and entry.get("period_scoped")]
        if scoped:
            entries = scoped
        elif report.get("role") in {"latest_annual", "latest_audit"} and fiscal_year in {None, 2025}:
            entries = [entry for entry in entries if entry.get("status") == "confirmed"]
        else:
            continue

        positive, negative = [], []
        for entry in entries:
            item = {key: entry[key] for key in LOCATION_KEYS if entry.get(key) is not None}
            if not item.get("zip_member") or item.get("block_number") is None:
                continue
            finding = entry.get("finding")
            quote = _text(entry.get("quote"))
            if key == "going_concern":
                if finding == "불확실성 기재":
                    positive.append(item)
                elif finding == "기재 없음 명시":
                    negative.append(item)
            elif finding == "적정 아닌 감사의견" or re.fullmatch(r"(?:한정|부적정)(?:의견)?|의견거절", quote):
                positive.append(item)
            elif finding == "적정의견" or re.search(r"^적정(?:의견)?$|공정하게표시|적정하게표시", quote):
                negative.append(item)
        negative_members = {item["zip_member"] for item in negative}
        distinct_positive = next((item for item in positive if item["zip_member"] not in negative_members), None)
        if distinct_positive:
            return {"rcept_no": receipt, "location": distinct_positive}, True
        if positive:
            return None, False
        if negative:
            return None, True
    return None, False


def _segment_shares(reports):
    for report in reports:
        receipt = report.get("rcept_no")
        if not _receipt(receipt):
            continue
        direct = (report.get("sections") or {}).get("segment_revenue_shares")
        if direct:
            return [{**item, "rcept_no": receipt} for item in direct]
        sections, fiscal_year = _report_parts(report)
        if fiscal_year not in {None, 2025} or report.get("role") == "latest_period":
            continue
        evidence = sections.get("segment_revenue_share", {}).get("evidence", [])
        shares = []
        for entry in evidence:
            finding = entry.get("finding")
            if entry.get("status") != "confirmed" or not isinstance(finding, dict) or not finding.get("비중"):
                continue
            item = {"name": finding.get("사업부문"), "revenue_reported": finding.get("매출액"),
                    "share_reported": finding["비중"], "rcept_no": receipt,
                    "location": {key: entry[key] for key in LOCATION_KEYS if entry.get(key) is not None}}
            if item not in shares:
                shares.append(item)
        if shares:
            return shares
    return None


def _business_sites(reports):
    for report in reports:
        receipt = report.get("rcept_no")
        values = (report.get("sections") or {}).get("business_sites") or []
        if _receipt(receipt) and values:
            return [{**item, "rcept_no": receipt} for item in values]
    return None


def build_company_light(*, stock_code, corp_code, name, sector, source, values, evidence,
                        disclosures, report_sections, as_of, sites=None):
    """Compute one company row with reproducible rules, leaving unavailable fields null."""
    as_of = _date(as_of)
    if as_of is None:
        raise ValueError("공시 기준일을 확인할 수 없습니다")
    reports = sorted(report_sections, key=lambda item: (
        _date(item.get("period_end")) or date.min, str(item.get("rcept_no") or "")
    ), reverse=True)
    values = {field: {period: values.get(field, {}).get(period) for period in PERIODS} for field in ACCOUNT_KEYS}
    current = {field: series["current"] for field, series in values.items()}
    sales, op_income, op_cash = (current[key] for key in ("revenue", "op_income", "op_cash"))
    liabilities, equity, capital = (current[key] for key in ("liabilities", "equity", "capital_stock"))
    has_sales = sales is not None and sales > 0
    general = sector == "일반"
    flags = _visible_flags(disclosures, as_of)
    going, known_going = _audit_result("going_concern", reports)
    opinion, known_opinion = _audit_result("audit_opinion", reports)
    reasons = []

    def financial_reason(level, rule, cells):
        per_cell = [
            [position for position in evidence.get(field, {}).get(period, []) if _receipt(position.get("rcept_no"))]
            for field, period in cells
        ]
        if all(per_cell):
            positions = [position for locations in per_cell for position in locations]
            reasons.append({"level": level, "rule": rule, "rcept_no": positions[0]["rcept_no"], "location": positions})
            return True
        return False

    if general:
        for field, rule in (("op_income", "영업손실"), ("op_cash", "영업현금 음수")):
            if current[field] is not None and current[field] < 0:
                prior = values[field]["prior"]
                continuous = prior is not None and prior < 0 and financial_reason(
                    2, rule + " 2기 연속", [(field, "current"), (field, "prior")]
                )
                if not continuous:
                    financial_reason(1, rule, [(field, "current")])
        if equity is not None and capital is not None and equity < capital:
            financial_reason(2, "자본총계가 자본금보다 작음", [("equity", "current"), ("capital_stock", "current")])
    for flag in flags:
        if flag["risk"]:
            reasons.append({"level": 3, "rule": "최근 공시 제목", "rcept_no": flag["rcept_no"],
                            "location": {"endpoint": "list.json", "field": "report_nm"}})
    for audit, rule in ((going, "계속기업 관련 중요한 불확실성"), (opinion, "적정 아닌 감사의견")):
        if audit:
            reasons.append({"level": 3, "rule": rule, **audit})
    reasons.sort(key=lambda reason: reason["level"], reverse=True)
    financials = {
        "flow_out_sales": None,
        "flow_in_cash": _clamp((op_cash / sales + 0.2) / 0.5) if general and has_sales and op_cash is not None else None,
        "cash_leaving": op_cash < 0 if op_cash is not None else None,
        "flow_out_cost": (sales - op_income) / sales if has_sales and op_income is not None else None,
        "glow": _clamp(op_income / sales / 0.2) if general and has_sales and op_income is not None else None,
        "shadow": (1.0 if equity <= 0 else _clamp(liabilities / equity / 3) if liabilities is not None else None)
        if equity is not None else None,
    }
    missing = [field for field, series in values.items() if series["current"] is None]
    missing += [f"{field}.{period}" for field, series in values.items() for period in PERIODS[1:] if series[period] is None]
    missing += [field for field, value in financials.items() if value is None and field != "flow_out_sales"
                and (general or field not in {"glow", "flow_in_cash"})]
    if not known_going:
        missing.append("going_concern")
    if not known_opinion:
        missing.append("audit_opinion")
    places = {"headquarters_address": None, "business_sites": None, "segment_revenue_shares": None, **(sites or {})}
    places["business_sites"] = places["business_sites"] or _business_sites(reports)
    places["segment_revenue_shares"] = places["segment_revenue_shares"] or _segment_shares(reports)
    missing += [f"sites.{field}" for field, value in places.items() if value is None]
    return {
        "stock_code": stock_code, "corp_code": corp_code, "name": name, "sector": sector, **values, **financials,
        "trend": {field: {"two_periods": _trend(values[field], "prior"), "three_periods": _trend(values[field], "prior2")}
                  for field in ("op_income", "op_cash")},
        "dark_level": reasons[0]["level"] if reasons else 0, "dark_reasons": reasons, "flags": flags,
        "sites": places, "source": source, "missing": missing,
    }


def normalize_sales(rows):
    """Scale log sales across the actual positive values in this edition."""
    logs = [math.log10(row["revenue"]["current"]) if (row["revenue"]["current"] or 0) > 0 else None for row in rows]
    available = [value for value in logs if value is not None]
    if not available:
        for row in rows:
            if "flow_out_sales" not in row["missing"]:
                row["missing"].append("flow_out_sales")
        return rows
    low, high = min(available), max(available)
    for row, value in zip(rows, logs):
        if value is None:
            if "flow_out_sales" not in row["missing"]:
                row["missing"].append("flow_out_sales")
        else:
            row["flow_out_sales"] = (value - low) / (high - low) if low != high else 0.5
    return rows
