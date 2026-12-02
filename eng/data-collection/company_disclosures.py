"""Refresh the private OpenDART company-light projection on closed KST days."""

from __future__ import annotations

import argparse
import csv
import hashlib
import os
import re
import sys
from calendar import monthrange
from collections import defaultdict
from datetime import date, datetime, timedelta
from pathlib import Path


REPO = Path(__file__).resolve().parents[2]
SOURCE = Path.home() / "Documents/Codex/2026-11-27/opendart-volume100"
OUTPUT = REPO / "artifacts/local/public-data/companies"
PERIOD = re.compile(r"^(?:\[[^\]]+\]\s*)*(사업|반기|분기)\s*보고서\s*\((\d{4})[./-](0?[1-9]|1[0-2])\)$")
ATTACHMENT = re.compile(r"^\s*\[(?:첨부정정|첨부추가)\]")
RECEIPT = re.compile(r"\d{14}", re.ASCII)


def local_path(path):
    target = path.resolve()
    if target.is_relative_to(REPO) and not target.is_relative_to(REPO / "artifacts/local"):
        raise ValueError("회사별 원본 및 산출물은 저장소의 로컬 산출물 영역 또는 저장소 밖에 두어야 합니다.")
    return target


def dated(text):
    return date.fromisoformat(text)


def compact(day):
    return day.strftime("%Y%m%d")


def source_ref(path, root):
    with path.open("rb") as stream:
        return {"path": path.relative_to(root).as_posix(), "sha256": hashlib.file_digest(stream, "sha256").hexdigest()}


def normalized_notice(item, corp, *, begin=None, end=None):
    rid = item.get("rcept_no", "")
    received = item.get("rcept_dt", "")
    title = item.get("report_nm", item.get("title"))
    if (item.get("corp_code", corp) != corp or not RECEIPT.fullmatch(rid)
            or not isinstance(title, str) or not isinstance(received, str) or not re.fullmatch(r"[0-9]{8}", received)
            or (begin and received < begin) or (end and received > end)):
        raise ValueError("공시 응답의 법인·제목·접수일·접수번호 불일치")
    return {"corp_code": corp, "rcept_no": rid, "rcept_dt": received, "title": title, "rm": item.get("rm") or ""}


def report_period(item, fiscal_month):
    match = PERIOD.fullmatch(item["title"].strip())
    if not match or "철" in item["rm"]:
        return None
    kind, year, month = match.groups()
    year, month = int(year), int(month)
    elapsed = (month - fiscal_month) % 12
    codes = {("사업", 0): "11011", ("분기", 3): "11013", ("반기", 6): "11012", ("분기", 9): "11014"}
    code = codes.get((kind, elapsed))
    if code:
        return year, month, year + (month > fiscal_month), code
    return None


def paginate(api, corp, begin, end):
    first, last = compact(begin), compact(end)
    base = {"corp_code": corp, "bgn_de": first, "end_de": last, "last_reprt_at": "N",
            "page_count": "100", "sort": "date", "sort_mth": "asc"}
    page, pages, expected, items, sources = 1, 1, None, {}, []
    while page <= pages:
        path = api.root / "raw" / corp / f"list.{first}.{last}.p{page:03}.json"
        status, payload, path = api.fetch("list.json", {**base, "page_no": str(page)}, path, allowed_empty=("013",))
        sources.append(source_ref(path, api.root))
        if status == "013" and page == 1:
            return {}, sources
        if status != "000":
            raise ValueError("열린 공시 조회에서 후속 페이지 없음")
        received_pages, received_total = int(payload["total_page"]), int(payload["total_count"])
        if (int(payload["page_no"]) != page or not 1 <= received_pages <= 10000
                or (page > 1 and (received_pages != pages or expected != received_total))):
            raise ValueError("공시 페이지 크기 또는 건수 변경")
        pages, expected = received_pages, received_total
        for entry in payload["list"]:
            item = normalized_notice(entry, corp, begin=first, end=last)
            if item["rcept_no"] in items:
                raise ValueError("공시 페이지에 중복 접수번호")
            items[item["rcept_no"]] = item
        page += 1
    if len(items) != expected:
        raise ValueError("공시 원본 건수 불일치")
    return items, sources


def files_for_company(baseline, corp, record):
    def read_relative(name):
        if name:
            path = (baseline / name).resolve()
            if not path.is_relative_to(baseline):
                raise ValueError("기존 공시 원본 경로가 입력 폴더 밖을 가리킵니다.")
            if path.is_file():
                return path
        return None

    profile = read_relative(record.get("company_source"))
    annual = record.get("annual_filing")
    if annual:
        annual = normalized_notice(annual, corp)
    financial = next((read_relative(row["raw"]) for row in record["financial_attempts"] if row["status"] == "000"), None)
    reports = [path for field in ("report_zip_source", "body_report_zip_source")
               if (path := read_relative(record.get(field))) and path.suffix == ".zip"]
    return profile, annual, financial, reports


def load_baseline(root, legacy, a):
    records = a.read_json(root / "details.json")["records"]
    notices = a.read_json(root / "disclosures.json")
    targets = legacy.load_targets(root / "targets.tsv")
    by_stock = {row["stock_code"]: row for row in records}
    if {row["stock_code"] for row in targets} != set(by_stock) or len(records) != len(targets):
        raise ValueError("대상과 기존 검산 자료의 회사 목록 불일치")
    selected = [by_stock[t["stock_code"]] for t in targets]
    companies = {}
    for record in selected:
        corp = record["corp_code"]
        if not re.fullmatch(r"[0-9]{8}", corp) or corp in companies:
            raise ValueError("고유번호가 누락되거나 중복된 대상")
        companies[corp] = record
    seed = {corp: {} for corp in companies}
    corp_by_stock = {row["stock_code"]: corp for corp, row in companies.items()}
    for row in notices["companies"]:
        corp = corp_by_stock[row["stock_code"]]
        if row["status"] != "확인":
            raise ValueError("기존 수시 공시 수집이 완료되지 않았습니다.")
        for entry in row["items"]:
            item = normalized_notice(entry, corp)
            seed[corp][item["rcept_no"]] = item
    return companies, seed, dated(notices["end"])


def collect_notices(api, a, seed, covered, through):
    index_path = api.root / "disclosures.json"
    saved = a.read_json(index_path) if index_path.exists() else None
    by_corp = {corp: dict(items) for corp, items in seed.items()}
    windows = []
    if saved:
        if set(saved["companies"]) != set(seed):
            raise ValueError("대상 목록이 바뀌었습니다. 별도 상태 폴더를 사용하세요.")
        covered = dated(saved["complete_through"])
        windows = saved["windows"]
        for corp, items in saved["companies"].items():
            for item in items:
                by_corp[corp][item["rcept_no"]] = normalized_notice(item, corp)
    if through < covered:
        raise ValueError("마지막 확인일 이전으로 공시 갱신을 되감을 수 없습니다.")
    begin = covered + timedelta(days=1) if saved else covered
    while begin <= through:
        end = min(begin + timedelta(days=89), through)
        sources = {}
        for corp, notices in by_corp.items():
            rows, sources[corp] = paginate(api, corp, begin, end)
            notices.update(rows)
        windows.append({"from": begin.isoformat(), "through": end.isoformat(), "sources": sources})
        a.write_json(index_path, {"schema_version": 1, "complete_through": end.isoformat(), "windows": windows,
                                 "companies": {corp: list(rows.values()) for corp, rows in by_corp.items()}})
        begin = end + timedelta(days=1)
    return by_corp


def download_report(api, corp, receipt):
    folder = api.root / "raw" / corp
    return api.fetch("document.xml", {"rcept_no": receipt}, folder / f"document.{receipt}.zip",
                     zipped=True, missing=folder / f"document.{receipt}.absent.xml", allowed_empty=("013", "014"))


def financial_for_period(api, corp, period, entries, through):
    _, _, year, code = period
    applicable = [item for item in entries if "정" not in item["rm"]]
    if not applicable:
        return None
    newest = max(applicable, key=lambda item: (item["rcept_dt"], item["rcept_no"]))
    body = [item for item in applicable if not ATTACHMENT.match(item["title"])]
    accepted = {newest["rcept_no"]}
    if ATTACHMENT.match(newest["title"]) and body:
        accepted.add(max(body, key=lambda item: (item["rcept_dt"], item["rcept_no"]))["rcept_no"])
    for fs in ("CFS", "OFS"):
        params = {"corp_code": corp, "bsns_year": str(year), "reprt_code": code, "fs_div": fs}
        folder = api.root / "raw" / corp
        stem = f"financial.{year}.{code}.{fs}.{newest['rcept_no']}"
        path = folder / f"{stem}.{compact(through)}.json"
        status, payload, path = api.fetch("fnlttSinglAcntAll.json", params, path, allowed_empty=("013", "014"))
        if status == "013" and fs == "CFS":
            continue
        if status != "000":
            return None
        rows = payload.get("list")
        receipts = {row.get("rcept_no") for row in rows} if rows else set()
        if (len(receipts) != 1 or not receipts.issubset(accepted)
                or any(any(str(row.get(key)) != value for key, value in params.items() if key != "fs_div")
                       or row.get("fs_div", fs) != fs for row in rows)):
            return None
        return rows, fs, next(iter(receipts)), path
    return None


def pending_reports(api, a, companies, notices, through, baseline):
    state_path = api.root / "periods.json"
    state = a.read_json(state_path) if state_path.exists() else {}
    for corp, row in companies.items():
        _, annual, _, stored = files_for_company(baseline, corp, row)
        fiscal_month = int(row["fiscal_month"] or row["current_fiscal_month"] or 0)
        if not 1 <= fiscal_month <= 12:
            continue
        periods = defaultdict(list)
        for item in notices[corp].values():
            if item["rcept_dt"] > compact(through):
                continue
            period = report_period(item, fiscal_month)
            if period:
                periods[period].append(item)
        if annual:
            period = report_period(annual, fiscal_month)
            if period in periods and not any(item["rcept_no"] == annual["rcept_no"] for item in periods[period]):
                periods[period].append(annual)
        known = {path.stem.rsplit("-", 1)[-1] for path in stored}
        for period, entries in periods.items():
            period_key = f"{corp}.{period[0]:04}-{period[1]:02}.{period[3]}"
            current_receipts = [item["rcept_no"] for item in sorted(entries, key=lambda item: (item["rcept_dt"], item["rcept_no"]))]
            former = state.get(period_key, {})
            if ((former.get("receipts") == current_receipts and (former.get("financial") or former.get("checked_through") == through.isoformat()))
                    or (former.get("pending_receipts") == current_receipts and former.get("pending_checked_through") == through.isoformat())):
                continue
            if annual and current_receipts == [annual["rcept_no"]] and row["financial_verified"]:
                continue
            documents = {}
            for receipt in current_receipts:
                if receipt not in known:
                    status, _, path = download_report(api, corp, receipt)
                    if status == "000":
                        documents[receipt] = source_ref(path, api.root)
            found = financial_for_period(api, corp, period, entries, through)
            if not found and former.get("financial"):
                former["pending_receipts"] = current_receipts
                former["pending_checked_through"] = through.isoformat()
                former["documents"].update(documents)
                a.write_json(state_path, state)
                continue
            financial = None
            if found:
                _, fs, receipt, path = found
                financial = {**source_ref(path, api.root), "fs_div": fs, "rcept_no": receipt}
            state[period_key] = {"period": list(period), "receipts": current_receipts,
                                 "checked_through": through.isoformat(), "financial": financial,
                                 "documents": documents}
            a.write_json(state_path, state)
    return state


def period_end(period):
    year, month = period[:2]
    return date(year, month, monthrange(year, month)[1]).isoformat()


def report_location(path, root, period, role, cache_root, a, light, legacy_report):
    receipt = re.search(r"[0-9]{14}$", path.stem)
    if not receipt:
        raise ValueError("보고서 경로에 접수번호가 없습니다.")
    ref = source_ref(path, root)
    cache = cache_root / f"{receipt[0]}.{period[2]}.{ref['sha256']}.json"
    if cache.is_file():
        sections = a.read_json(cache)
    else:
        sections = light.collect_report_sections(path.read_bytes(), period[2], legacy_report)
        a.write_json(cache, sections)
    return {"rcept_no": receipt[0], "role": role, "period_end": period_end(period),
            "source_ref": ref, "sections": sections}


def generate(baseline, root, output, companies, notices, periods, through, a, *, annual_only=False):
    import company_light_metrics as light
    import metrics as legacy_metrics
    import report_extract as legacy_report

    parser_revision = hashlib.sha256(Path(light.__file__).read_bytes() + Path(legacy_report.__file__).read_bytes()).hexdigest()
    cache = root / "parsed-reports" / parser_revision
    by_corp = defaultdict(list)
    for key, item in periods.items():
        by_corp[key.split(".", 1)[0]].append(item)
    result = []
    for corp, record in companies.items():
        profile, annual, annual_data, annual_reports = files_for_company(baseline, corp, record)
        fiscal_month = int(record["fiscal_month"] or record["current_fiscal_month"] or 0)
        annual_period = report_period(annual, fiscal_month) if annual and fiscal_month else None
        snapshots = {}
        reports = []
        if annual_period and annual["rcept_dt"] <= compact(through):
            for path in sorted(set(annual_reports)):
                reports.append(report_location(path, baseline, annual_period, "latest_annual", cache, a, light, legacy_report))
            if annual_data and record["financial_verified"]:
                snapshots[annual_period] = (a.read_json(annual_data)["list"], {
                    "rcept_no": record["financial_rcept_no"][0], "report_rcept_no": annual["rcept_no"],
                    "fs_div": record["fs_div"], "raw": source_ref(annual_data, baseline), "origin": "baseline",
                })
        if not annual_only:
            for item in sorted(by_corp[corp], key=lambda item: item["period"]):
                period = tuple(item["period"])
                role = "latest_annual" if period[3] == "11011" else "latest_period"
                if item["financial"]:
                    row = item["financial"]
                    path = root / row["path"]
                    if source_ref(path, root) != {key: row[key] for key in ("path", "sha256")}:
                        raise ValueError("저장한 재무 원본의 SHA-256 불일치")
                    snapshots[period] = (a.read_json(path)["list"], {
                        "rcept_no": row["rcept_no"], "report_rcept_no": item["receipts"][-1],
                        "fs_div": row["fs_div"], "raw": source_ref(path, root), "origin": "daily",
                    })
                for ref in item["documents"].values():
                    parsed = report_location(root / ref["path"], root, period, role, cache, a, light, legacy_report)
                    if parsed["source_ref"] != ref:
                        raise ValueError("저장한 공시 문서의 SHA-256 불일치")
                    reports.append(parsed)
        chosen = max(snapshots, default=None)
        rows, source, compare_rows = [], None, None
        if chosen:
            rows, source = snapshots[chosen]
            year, month, business_year, code = chosen
            source.update({"report_code": code, "period_end": period_end(chosen), "business_year": business_year,
                           "period_basis": "annual" if code == "11011" else "fiscal-year-to-date"})
            previous = snapshots.get((year - 1, month, business_year - 1, code))
            if previous and source["fs_div"] == previous[1]["fs_div"]:
                compare_rows = previous[0]
                source["comparison_raw"] = previous[1]["raw"]
            values, evidence = light.extract_period_metrics(rows, code, business_year, compare_rows, legacy_metrics=legacy_metrics)
        else:
            values, evidence = light.extract_period_metrics([], "11011", through.year, legacy_metrics=legacy_metrics)
        head = a.read_json(profile).get("adres") if profile else None
        data = light.build_company_light(
            stock_code=record["stock_code"], corp_code=corp, name=record["company_name"], sector=record["industry"],
            source=source, values=values, evidence=evidence,
            disclosures=[{**item, "report_nm": item["title"]} for item in notices[corp].values()],
            report_sections=reports, as_of=through, sites={"headquarters_address": head or None},
        )
        if data["dark_level"] and (not data["dark_reasons"] or not all(
                RECEIPT.fullmatch(reason.get("rcept_no", "")) and reason.get("location") for reason in data["dark_reasons"])):
            raise ValueError("어두움 판정의 접수번호 검증 실패")
        pending = [item for item in by_corp[corp] if item.get("pending_receipts") or not item["financial"]]
        data["pending_filings"] = [{"report_code": item["period"][3], "period_end": period_end(item["period"]),
                                    "rcept_no": (item.get("pending_receipts") or item["receipts"])[-1]} for item in pending]
        result.append(data)
    light.normalize_sales(result)
    stamp = output / "company_lights.json"
    payload = {"schema_version": 1, "rules_version": 1, "access": "internal-only", "source_id": "opendart-fss",
               "as_of": through.isoformat(), "target_count": len(companies), "unit": "KRW", "companies": result}
    previous = a.read_json(stamp) if stamp.is_file() else {}
    seen_stamp = previous.pop("generated_at_kst", None)
    payload["generated_at_kst"] = seen_stamp if previous == payload and seen_stamp else a.now()
    for row in result:
        path = output / "companies" / f"{row['stock_code']}.json"
        if not path.exists() or a.read_json(path) != row:
            a.write_json(path, row)
    if not stamp.exists() or seen_stamp != payload["generated_at_kst"]:
        a.write_json(stamp, payload)
    return payload


def verify_regression(payload, root):
    by_stock = {row["stock_code"]: row for row in payload["companies"]}
    with (root / "result.csv").open(encoding="utf-8-sig", newline="") as stream:
        csv_rows = {row["종목코드"]: row for row in csv.DictReader(stream)}
    for stock in ("005930", "012860"):
        row = by_stock[stock]
        for field, column in (("revenue", "매출"), ("op_income", "영업이익"), ("op_cash", "영업활동현금흐름")):
            if (row[field]["current"] != int(csv_rows[stock][f"2025_{column}_원"])
                    or row["source"]["fs_div"] != "CFS" or row["source"]["business_year"] != 2025):
                raise ValueError(f"2025 연결 기준 수치가 다릅니다: {stock} {field}")
    sample = by_stock["304840"]
    if sample["dark_level"] != 3 or not any(
            x["rule"] == "계속기업 관련 중요한 불확실성" and x["rcept_no"] == "20260407003703" for x in sample["dark_reasons"]):
        raise ValueError("계속기업 불확실성 본보기의 접수번호 검산 실패")
    sample = by_stock["010140"]
    if sample["dark_level"] != 0 or not 0.88 <= sample["shadow"] < 0.89:
        raise ValueError("고부채비율 본보기의 2025 그림자 검산 실패")
    return len(("005930", "012860")) * 3


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("mode", choices=("sync", "baseline", "collect"))
    parser.add_argument("--source", type=Path, default=SOURCE)
    parser.add_argument("--state", type=Path)
    parser.add_argument("--output", type=Path)
    parser.add_argument("--resume", action="store_true", help="원인 해결 뒤 OpenDART 중단 기록을 재개")
    args = parser.parse_args()
    try:
        source = local_path(args.source)
        state = local_path(args.state or source / "daily")
        output = local_path(args.output or (OUTPUT / "baseline-2025" if args.mode == "baseline" else OUTPUT))
        if state == source or output == source or state == output:
            raise ValueError("기존 자료, 갱신 상태, 투영 폴더를 구분해야 합니다.")
        if any(not (source / f"{name}.py").is_file() for name in ("collect", "dart_api", "metrics", "report_extract")):
            raise ValueError("기존 OpenDART 수집기 폴더를 확인하세요.")
        sys.path.append(str(source))
        import collect as legacy
        import dart_api as a

        companies, seed, covered = load_baseline(source, legacy, a)
        if args.mode == "baseline":
            with a.collection_lock(source):
                payload = generate(source, state, output, companies, seed, {}, covered, a, annual_only=True)
                checks = verify_regression(payload, source)
            print(f"baseline targets={len(companies)} financial_checks={checks}")
            return 0
        key = os.getenv("DART_API_KEY", "").strip()
        if not re.fullmatch(r"[A-Za-z0-9]{40}", key):
            raise ValueError("DART_API_KEY 환경변수의 서비스 인증키를 확인하세요.")
        through = datetime.now(a.KST).date() - timedelta(days=1)
        state.mkdir(parents=True, exist_ok=True)
        with a.collection_lock(state):
            stop_path = state / "request-stop.json"
            previous_stop = a.read_json(stop_path) if stop_path.is_file() else {}
            transient = previous_stop.get("status") in {"NETWORK_ERROR", "HTTP_500", "HTTP_502", "HTTP_503", "HTTP_504"}
            api = a.DartAPI(state, key, online=True, resume=args.resume or transient)
            try:
                notices = collect_notices(api, a, seed, covered, through)
                periods = pending_reports(api, a, companies, notices, through, source)
                if args.mode == "sync":
                    generate(source, state, output, companies, notices, periods, through, a)
                print(f"{args.mode} through={through} targets={len(companies)} notices={sum(map(len, notices.values()))} "
                      f"periods={len(periods)} requests={api.requests} cache_hits={api.cache_hits}")
            except (a.CollectionStopped, a.NoCache) as exc:
                status = (api.stop or {}).get("status", type(exc).__name__)
                print(f"OpenDART 갱신 중단. 상태={status} requests={api.requests}", file=sys.stderr)
                return 1
    except (OSError, ValueError, KeyError, TypeError, ImportError) as exc:
        print(f"작업 실패 ({type(exc).__name__}): {exc}", file=sys.stderr)
        return 2
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
