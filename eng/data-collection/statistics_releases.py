"""Collect verified official press releases indicated by the Hongdal publication calendar."""
from __future__ import annotations

import argparse
from datetime import date, datetime, time, timedelta, timezone
import hashlib
from io import BytesIO
import json
from pathlib import Path
import re
from tempfile import NamedTemporaryFile
from urllib import error, parse, request

from collect_public_snapshots import CollectionError, atomic_json, beneath, fetch, global_lock, public_dns, validate_url
from online_shopping_refresh import Tree, compact, read_json

KST = timezone(timedelta(hours=9))
REPO = Path(__file__).resolve().parents[2]
CALENDAR = REPO / "docs/AI/Reference/통계달력/통계-발표달력.json"
OUTPUT = REPO / "artifacts/local/public-data/statistics-releases"
MODS_LIST = ("https://mods.go.kr/board.es?mid=a10301010000&bid=a103010100&ref_bid="
             "203,204,205,206,207,210,211,11109,11113,11814,213,215,214,11860,11695,216,"
             "218,219,220,10820,11815,11895,11816,208,245,222,223,225,226,227,228,229,"
             "230,11321,232,233,234,12029,10920,11469,11470,11817,236,237,11471,238,240,"
             "241,11865,243,244,11893,11898,12031,11825,246,0067,0073,0079,0084")
BOK_LIST = "https://www.bok.or.kr/portal/submain/submain/sts.do?menuNo=200094&viewType=SUBMAIN"
MODS_HOSTS = {"mods.go.kr", "www.mods.go.kr"}
BOK_HOSTS = {"bok.or.kr", "www.bok.or.kr"}
KOREA_HOSTS = {"korea.kr", "www.korea.kr"}
HOSTS = MODS_HOSTS | BOK_HOSTS | KOREA_HOSTS
IDENTIFIER = re.compile(r"[a-z0-9][a-z0-9-]{0,63}")
BOK_POST = re.compile(r"/portal/bbs/B0000501/view\.do")
STANCES = {
    "orderer": "주문자", "store": "가게 사장님", "cafe": "카페 점장님", "rider": "기사님",
    "worker": "일터 사람", "receiver": "받는 사람", "hire": "외국인 직원을 고용한 사장님",
    "branch": "지사장",
}
NOTE_BY_SOURCE = {
    "population-projection": {
        "orderer": "전국 장기 인구 추계는 내 소비나 당장 동네 주문의 증감을 보여 주지 않습니다.",
        "receiver": "연령층 구성 변화는 장기 전망입니다. 거주지의 실제 인구와 별도로 봅니다.",
        "store": "중위·고위·저위 추계의 차이를 참고하되, 매장 수요에는 상권 인구를 따로 대조합니다.",
        "branch": "장기 인구 변화는 권역 검토의 참고입니다. 현재 지사 주문은 자체 자료와 대조합니다.",
    },
    "gni": {
        "orderer": "GDP·GNI의 전국 분기 증감률입니다. 가계의 실제 지출과는 별도 지표입니다.",
        "store": "전국 성장률에서 동네 가게 매출을 읽을 수 없습니다. 도소매·숙박음식업 업종 수치를 별도로 봅니다.",
        "worker": "국민총소득은 경제 전체 지표입니다. 개별 임금이나 근로시간 변화는 별도로 봅니다.",
    },
    "cpi": {
        "orderer": "생활물가와 신선식품의 전월·전년 등락률을 각각 확인합니다.",
        "store": "전국 소비자가격과 우리 가게의 매입단가는 구분해 확인합니다.",
        "cafe": "전체 물가 등락률을 커피 원재료 가격에 그대로 적용할 수 없습니다.",
    },
    "jobs": {
        "rider": "전체 취업자 증감과 플랫폼 배차·운임은 별도 지표입니다.",
        "worker": "취업자 증감과 실업률의 대상과 비교 시점을 확인합니다.",
        "hire": "전국 고용동향만으로 외국인 고용 변화를 알 수 없습니다. 이민자 조사와 대조합니다.",
    },
    "online-shopping": {
        "store": "전체 온라인쇼핑 거래액과 음식서비스 거래액의 공표 범위가 다릅니다.",
        "rider": "전국 거래액은 배달 주문 건수나 기사별 운행 건수로 환산할 수 없습니다.",
        "orderer": "모바일과 전체 온라인쇼핑의 거래액 및 공표 범위를 구분해서 봅니다.",
    },
}


def safe_url(url):
    if validate_url(url, [url]).hostname not in HOSTS:
        raise CollectionError("unapproved_official_url", blocked=True)
    return url


def get(url, now, max_bytes=3 * 1024 * 1024):
    return fetch({"url": safe_url(url)}, None, 22, max_bytes, now)[1]


def title_key(title):
    title = re.sub(r"^새글\s*", "", title)
    return re.sub(r"[\s()\[\]·:~\-]+", "", title).removesuffix("결과")


def date_in(text, day):
    return day in text or day.replace("-", ".") in text


def release_kind(url):
    parsed = parse.urlsplit(safe_url(url))
    if parsed.hostname in MODS_HOSTS and parsed.path == "/board.es":
        data = parse.parse_qs(parsed.query)
        if (data.get("act") == ["view"] and len(data.get("list_no", [])) == 1
                and data["list_no"][0].isdigit() and len(data.get("bid", [])) == 1):
            return "mods"
    if parsed.hostname in BOK_HOSTS and BOK_POST.fullmatch(parsed.path):
        ids = parse.parse_qs(parsed.query).get("nttId", [])
        if len(ids) == 1 and ids[0].isdigit():
            return "bok"
    if parsed.hostname in KOREA_HOSTS and parsed.path == "/archive/expDocView.do":
        ids = parse.parse_qs(parsed.query).get("docId", [])
        if len(ids) == 1 and ids[0].isdigit():
            return "korea"
    raise CollectionError("unapproved_press_release_link", blocked=True)


def mods_post(href, base):
    match = re.fullmatch(r"""javascript:addSearchParam\((['"])(/board\.es\?[^'"]+)\1\);?""", href)
    if match:
        href = match[2]
    joined = parse.urljoin(base, href)
    if release_kind(joined) != "mods":
        raise CollectionError("invalid_mods_listing_link", blocked=True)
    parts = parse.urlsplit(joined)
    query = parse.parse_qs(parts.query)
    fields = {key: query[key][0] for key in ("mid", "bid", "act", "list_no")}
    return parse.urlunsplit((parts.scheme, parts.netloc, parts.path, parse.urlencode(fields), ""))


def discover(row, listings, now):
    if row.get("releaseUrl"):
        release_kind(row["releaseUrl"])
        return row["releaseUrl"]
    org = row["org"]
    if org not in ("한국은행", "국가데이터처"):
        raise CollectionError("publisher_link_required")
    base = BOK_LIST if org == "한국은행" else MODS_LIST
    if base not in listings:
        listings[base] = list(Tree(get(base, now)).root.descendants())
    links = set()
    for n in listings[base]:
        if n.tag != "a":
            continue
        href = n.attrs.get("href", "")
        if org == "국가데이터처" and n.has_class("board_link"):
            title, text = compact(n.text()), compact(n.parent.text())
            if title_key(title) == title_key(row["name"]) and date_in(text, row["date"]):
                links.add(mods_post(href, base))
        elif org == "한국은행" and href.startswith("/portal/bbs/B0000501/view.do"):
            title = next((compact(c.text()) for c in n.descendants() if c.has_class("title")), "")
            if title_key(title) == title_key(row["name"]) and date_in(compact(n.text()), row["date"]):
                links.add(parse.urljoin(base, href))
    if len(links) != 1:
        raise CollectionError("release_not_found" if not links else "ambiguous_release")
    return links.pop()


def official_pdf(article, row, now):
    kind = release_kind(article)
    root = Tree(get(article, now)).root
    nodes = list(root.descendants())
    if kind == "bok":
        details = next((n for n in nodes if n.has_class("bd-view")), None)
        if details is None:
            raise CollectionError("publisher_article_layout_changed")
        titles = [compact(n.text()) for n in details.descendants() if n.has_class("subject")]
        dates = [compact(n.text()) for n in details.descendants() if n.tag == "dd" and n.has_class("date")]
    elif kind == "mods":
        titles = [compact(n.text()) for n in nodes if n.has_class("bv_title")]
        dates = [compact(n.text()) for n in nodes if n.tag == "li" and n.has_class("date")]
    else:
        titles = [compact(n.text()) for n in nodes if n.tag in {"h1", "h2", "title"}]
        dates = [compact(n.text()) for n in nodes if n.tag in {"span", "li", "div", "p"}
                 and len(compact(n.text())) < 240 and "등록일" in compact(n.text())]
    if not any(title_key(t) == title_key(row["name"]) for t in titles) or not any(
            date_in(d, row["date"]) for d in dates):
        raise CollectionError("publisher_date_or_title_mismatch")
    attachments = set()
    params = parse.parse_qs(parse.urlsplit(article).query)
    for n in nodes:
        if n.tag != "a" or not compact(n.text()).lower().endswith(".pdf"):
            continue
        href = parse.urljoin(article, n.attrs.get("href", ""))
        target = parse.urlsplit(href)
        metadata = parse.parse_qs(target.query)
        if kind == "mods" and target.hostname in MODS_HOSTS and target.path == "/boardDownload.es":
            if metadata.get("list_no") != params.get("list_no") or metadata.get("bid") != params.get("bid"):
                continue
        elif kind == "bok" and target.hostname in BOK_HOSTS and re.fullmatch(
                r"/fileSrc/portal/[0-9a-f]+/\d+/[a-zA-Z0-9._-]+\.pdf", target.path):
            pass
        elif kind == "korea" and target.hostname in KOREA_HOSTS and target.path == "/common/download.do":
            pass
        else:
            continue
        attachments.add(safe_url(href))
    if len(attachments) != 1:
        raise CollectionError("pdf_missing_or_ambiguous")
    return attachments.pop()


class BankAttachmentRedirect(request.HTTPRedirectHandler):
    """The BOK attachment route issues a short-lived signed public download URL."""

    def redirect_request(self, req, fp, code, msg, headers, newurl):
        source, dest = parse.urlsplit(req.full_url), parse.urlsplit(newurl)
        if (source.hostname not in BOK_HOSTS or not source.path.startswith("/fileSrc/portal/")
                or dest.scheme != "https" or dest.netloc != "file-cdn.bok.or.kr"
                or dest.path != source.path.removeprefix("/fileSrc") or dest.fragment
                or set(parse.parse_qs(dest.query)) != {"token"}):
            raise CollectionError("unapproved_bank_attachment_redirect", blocked=True)
        public_dns(dest.hostname)
        return super().redirect_request(req, fp, code, msg, headers, newurl)


def pdf_bytes(url, now):
    limit = 28 * 1024 * 1024
    if parse.urlsplit(url).hostname in BOK_HOSTS:
        try:
            public_dns(parse.urlsplit(url).hostname)
            opener = request.build_opener(BankAttachmentRedirect())
            with opener.open(request.Request(url, headers={"User-Agent": "Hongdal-PublicSnapshot/1.0"}),
                             timeout=25) as response:
                body = response.read(limit + 1)
        except (OSError, error.URLError):
            raise CollectionError("bank_attachment_unavailable") from None
    else:
        body = get(url, now, max_bytes=limit)
    if len(body) > limit or not body.startswith(b"%PDF-"):
        raise CollectionError("publisher_attachment_not_pdf_or_oversized")
    return body


def pdf_numbers(data):
    """Keep short contextual passages carrying units, plus the PDF viewer page number."""
    try:
        from pypdf import PdfReader
        from pypdf.errors import PdfReadError
    except ImportError:
        return []

    try:
        pages = [compact(page.extract_text() or "") for page in PdfReader(BytesIO(data)).pages[:10]]
    except (PdfReadError, OSError, ValueError, KeyError, EOFError):
        return []

    readings, seen = [], set()
    for index, txt in enumerate(pages, 1):
        if txt.startswith(("일 러 두 기", "일러두기", "목 차", "목차", "차례")):
            continue
        for clause in re.split(r"[□◈○◦ㅇ―◇]", txt)[1:]:
            clause = re.split(r"\s*(?:문의처|담당 부서|<[^>]{2,60}>|\(세부내용)", clause, maxsplit=1)[0].strip()
            if not (15 <= len(clause) <= 210) or len(readings) == 5:
                continue
            if not re.search(r"\d[\d,.]*\s*(?:%p?|만\s*명|천\s*명|억\s*원|조\s*원|만\s*가구|포인트)", clause):
                continue
            if not re.search(r"전월|전년|전기|전분기|상승|하락|감소|증가|추계|전망|성장|거래액|비중", clause):
                continue
            if re.search(r"(Tel:|Fax:|E-mail:|\d{2,3}\s*-\s*\d{3,4}\s*-\s*\d{4})", clause):
                continue
            key = re.sub(r"\W", "", clause)
            if key not in seen:
                seen.add(key)
                readings.append({"pdfPage": index, "text": clause})
        if len(readings) >= 3:
            break
    return readings


def write_bytes(target, body):
    target.parent.mkdir(parents=True, exist_ok=True)
    temp = None
    try:
        with NamedTemporaryFile(dir=target.parent, suffix=".tmp", delete=False) as stream:
            temp = Path(stream.name)
            stream.write(body)
        temp.replace(target)
    finally:
        if temp is not None and temp.is_file():
            temp.unlink()


def due_rows(calendar, now, start, specific):
    start = specific or start
    end = specific or now.date()
    rows = []
    for row in calendar["dated"]:
        day = date.fromisoformat(row["date"])
        if (row.get("status") in {"rescheduled", "cancelled"} or row["org"] not in {"국가데이터처", "한국은행"}
                or not row.get("time") or not start <= day <= end):
            continue
        due = datetime.combine(day, time.fromisoformat(row["time"]), tzinfo=KST) + timedelta(minutes=40)
        if due <= now:
            rows.append(row)
    return sorted(rows, key=lambda row: (row["date"], row["time"], row["name"]))


def receipt_for(output, row):
    date.fromisoformat(row["date"])
    event_id = row.get("id") or "calendar-release"
    if not IDENTIFIER.fullmatch(event_id):
        raise CollectionError("invalid_calendar_id")
    suffix = hashlib.sha256(row["name"].encode()).hexdigest()[:10]
    return beneath(output, row["date"], f"{event_id}-{suffix}.json")


def collect(output, row, listings, now):
    receipt_path = receipt_for(output, row)
    if receipt_path.is_file():
        receipt = read_json(receipt_path)
        raw = beneath(output, receipt["rawPath"])
        if raw.is_file() and hashlib.sha256(raw.read_bytes()).hexdigest() == receipt["sha256"]:
            return receipt, "existing"
        raise CollectionError("cached_raw_integrity_failed")
    article = discover(row, listings, now)
    pdf = official_pdf(article, row, now)
    binary = pdf_bytes(pdf, now)
    digest = hashlib.sha256(binary).hexdigest()
    raw = beneath(output, row["date"], "raw", f"{receipt_path.stem}-{digest[:12]}.pdf")
    write_bytes(raw, binary)
    readings = pdf_numbers(binary)
    receipt = {
        "schema": "hongdal-statistics-release-receipt.v1",
        "publicationDate": row["date"], "publicationTimeKst": row["time"],
        "collectedAtKst": now.isoformat(timespec="seconds"),
        "sourceId": row.get("id"), "title": row["name"], "publisher": row["org"],
        "calendarUrl": row["src"], "releaseUrl": article, "attachmentUrl": pdf,
        "rawPath": raw.relative_to(output).as_posix(), "sha256": digest, "byteCount": len(binary),
        "numberExtraction": "excerpt_candidates" if readings else "manual_pdf_read_needed",
        "numberReadings": readings, "scope": "internal-source-review",
    }
    atomic_json(receipt_path, receipt)
    return receipt, "collected"


def brief(path, day, records, failures, standings):
    lines = [f"# {day} 발표 통계", "", "원문 대조용 · 페이지는 PDF 뷰어 기준입니다.",
             "자동 발췌는 영상에 쓰기 전에 수치·단위·비교 기준을 확인합니다.", ""]
    for receipt in records:
        title = receipt["title"]
        lines += [f"## {title}", "",
                  f"- {receipt['publisher']} · {receipt['publicationTimeKst']} KST · [발표 원문]({receipt['releaseUrl']})",
                  f"- [보도자료 PDF]({receipt['attachmentUrl']}) · SHA-256: {receipt['sha256']}", ""]
        if receipt["numberReadings"]:
            lines.extend(f"- PDF {item['pdfPage']}쪽 · {item['text']}" for item in receipt["numberReadings"])
        else:
            lines.append("- 수치 확인 대기. 보도자료 PDF에서 단위와 비교기간을 확인합니다.")
        source_notes = NOTE_BY_SOURCE.get(receipt.get("sourceId"), {})
        for stance in standings.get(receipt.get("sourceId"), ()):
            if stance in STANCES:
                note = source_notes.get(stance) if receipt["numberReadings"] else None
                note = note or "발표 범위에서 이 입장에 직접 대응하는 수치가 있는지 확인이 필요합니다."
                lines.append(f"- {STANCES[stance]} · {note}")
        lines.append("")
    if failures:
        lines.extend(["## 발표 원문 확인 대기", ""])
        lines.extend(f"- {name} ({status})" for name, status in failures)
        lines.append("")
    body = ("\n".join(lines).rstrip() + "\n").encode()
    if path.is_file():
        existing = path.read_bytes()
        if existing == body:
            return
        if not existing.startswith(f"# {day} 발표 통계\n\n원문 대조용".encode()):
            raise CollectionError("existing_daily_brief_not_owned")
    write_bytes(path, body)


def run(args):
    now = datetime.now(KST)
    calendar = read_json(args.calendar)
    if calendar.get("schema") != "hongdal-stat-calendar.v1":
        raise CollectionError("unexpected_calendar_schema")
    rows = due_rows(calendar, now, args.since or now.date(), args.date)
    if args.plan or not rows:
        print(json.dumps({"mode": "plan" if args.plan else "sync",
                          "due": [{"date": r["date"], "name": r["name"]} for r in rows],
                          "networkRequests": 0, "briefFiles": 0}, ensure_ascii=False))
        return 0
    statuses, listings, records, failures = [], {}, {}, {}
    standings = {row["id"]: row["stances"] for row in calendar["regular"]}
    with global_lock(beneath(args.output, "collector.lock")) as locked:
        if not locked:
            print('{"status":"already_running"}')
            return 0
        for row in rows:
            day = row["date"]
            try:
                receipt, action = collect(args.output, row, listings, now)
                records.setdefault(day, []).append(receipt)
            except CollectionError as exc:
                action = exc.code
                failures.setdefault(day, []).append((row["name"], action))
            statuses.append({"date": day, "name": row["name"], "status": action})
        for day, receipts in records.items():
            brief(beneath(args.briefs, f"{day}.md"), day, receipts, failures.get(day, []), standings)
        result = {"checkedAtKst": now.isoformat(timespec="seconds"), "results": statuses,
                  "briefDates": sorted(records), "timeSeries": "not_collected_press_release_path"}
        if any(status["status"] != "existing" for status in statuses):
            atomic_json(beneath(args.output, "latest-run.json"), result)
        print(json.dumps(result, ensure_ascii=False))
    return 0


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--calendar", type=Path, default=CALENDAR)
    parser.add_argument("--output", type=Path, default=OUTPUT)
    parser.add_argument("--briefs", type=Path, required=True)
    parser.add_argument("--since", type=date.fromisoformat)
    parser.add_argument("--date", type=date.fromisoformat, help="check one already due calendar date")
    parser.add_argument("--plan", action="store_true")
    args = parser.parse_args()
    try:
        return run(args)
    except CollectionError as exc:
        print(json.dumps({"status": exc.code}, ensure_ascii=False))
        return 2


if __name__ == "__main__":
    raise SystemExit(main())
