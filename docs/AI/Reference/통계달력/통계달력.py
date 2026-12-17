"""홍달 통계 발표 달력 — 정기 통계가 언제 새로 나오는지, 누구의 입장과 닿는지, 사업보고서의 어디와 맞대 볼지. Claude · 2026-12-10.
사용자(12-10 17:44): 「통계 지표들이 주기적으로 어떻게 업데이트되는지 조사 … 아침마다 업데이트된 걸 보고 영상 제작에 … 수집은 Codex가 일정에 따라 … 통계에 따라 사업보고서가 어떻게 유의미하게 달라질지」.
원본은 통계-발표달력.json(정기 목록 regular + 날짜가 확인된 발표 dated). 날짜는 기관이 바꿀 수 있으니 매달 말 공식 보도계획에서 다시 읽는다.
  python3 통계달력.py check
  python3 통계달력.py md                      # 통계-발표달력.md 다시 쓰기
  python3 통계달력.py today [YYYY-MM-DD]      # 그날 · 전날 · 앞으로 7일 발표
  python3 통계달력.py add <YYYY-MM-DD> <HH:MM|-> <정기 id|-> "<보도자료명>" "<기관>" "<근거 주소>"
과금 없음. 인증키는 여기 적지 않는다."""
import sys, json, datetime
from pathlib import Path
KST = datetime.timezone(datetime.timedelta(hours=9))
HERE = Path(__file__).resolve().parent; J = HERE / "통계-발표달력.json"; M = HERE / "통계-발표달력.md"
def load(): return json.loads(J.read_text(encoding="utf-8"))
def save(d): d["updated"] = datetime.datetime.now(KST).strftime("%Y-%m-%d %H:%M"); J.write_text(json.dumps(d, ensure_ascii=False, indent=1), encoding="utf-8")
def check(d):
    ids = {r["id"] for r in d["regular"]}; bad = []
    for r in d["regular"]:
        for f in ("id", "name", "org", "cycle", "when", "get", "stances", "report", "calendar"):
            if f not in r: bad.append(f"{r.get('id')}: {f} 없음")
    if len(ids) != len(d["regular"]):
        bad.append("정기 id 중복")
    dated_keys = set()
    for x in d["dated"]:
        key = (x["date"], x.get("time"), x.get("id"), x["name"])
        if key in dated_keys:
            bad.append(f"{x['date']} {x['name']}: 일정 중복")
        dated_keys.add(key)
        clock = x.get("time")
        if clock:
            try:
                if datetime.time.fromisoformat(clock).strftime("%H:%M") != clock:
                    raise ValueError("HH:MM")
            except ValueError:
                bad.append(f"{x['date']} {x['name']}: 시각은 HH:MM이어야 합니다")
        if x.get("id") and x["id"] not in ids: bad.append(f"{x['date']} {x['name']}: 정기 id {x['id']} 없음")
        if not x.get("src"): bad.append(f"{x['date']} {x['name']}: 근거 없음")
        try: datetime.date.fromisoformat(x["date"])
        except Exception: bad.append(f"날짜 꼴 {x['date']}")
    return bad
def md(d):
    L = ["# 홍달 통계 발표 달력", "", f"고친 때 {d['updated']} · 원본 `통계-발표달력.json` · 이 글은 `python3 통계달력.py md`로 다시 쓴다. 내부 기획용.", "",
         "날짜는 기관 사정으로 바뀔 수 있다 — 매달 말 공식 보도계획에서 다음 달 치를 다시 읽는다. 「확인」 칸이 「필요」인 줄은 아직 공식 일정에서 날짜를 읽지 않은 것.", "",
         "## 날짜가 확인된 발표", "", "| 날짜 | 시각 | 발표 | 기관 | 근거 |", "|---|---|---|---|---|"]
    for x in sorted(d["dated"], key=lambda x: (x["date"], x.get("time") or "")):
        L.append(f"| {x['date']} | {x.get('time') or ''} | {x['name']} | {x['org']} | {x['src']} |")
    if d.get("monthChecks"):
        L += ["", "## 다음 달 공식 일정 확인", ""]
        for month, verification in sorted(d["monthChecks"].items()):
            sources = " · ".join(f"[공식 조회 {i}]({url})" for i, url in enumerate(verification["sources"], 1))
            L.append(f"- {month} · {verification['checkedAtKst']} 확인. {verification['detail']} 다음 확인 {verification['nextCheckDateKst']}. {sources}")
    L += ["", "## 정기 통계 — 언제 · 어떻게 모으나 · 누구의 입장", "", "| 통계 | 기관 | 주기 · 대개 언제 | 모으는 길 | 닿는 입장(장부 열쇠) | 확인 |", "|---|---|---|---|---|---|"]
    for r in d["regular"]:
        L.append(f"| {r['name']} (`{r['id']}`) | {r['org']} | {r['cycle']} · {r['when']} | {r['get']} | {' · '.join(r['stances'])} | {r.get('verified', '필요')} |")
    L += ["", "## 통계 → 사업보고서(기업 판)에서 맞대 볼 곳", "",
          "통계는 달마다 먼저 나오고, 분기·반기보고서는 기간 종료 뒤 45일, 사업보고서는 결산 뒤 90일이 제출 원칙이다. 연결공시 최초 적용 등 예외와 실제 DART 접수일을 따로 확인한다. 아래는 **가설(추정)** 이다 — 판단 · 점수 없이 「다음 보고서에서 이 줄이 어떻게 달라졌나」를 묻는 물음꼴로만 쓰고, 실제 수치로 맞대 본 뒤에 「확인됨」으로 바꾼다.", "",
          "| 통계 | 사업보고서에서 볼 곳 | 물음 |", "|---|---|---|"]
    for r in d["regular"]:
        if r["report"].get("where"): L.append(f"| {r['name']} | {r['report']['where']} | {r['report']['ask']} |")
    L += ["", "## 일정 원본", ""] + [f"- {k}: {v}" for k, v in d["calendars"].items()]
    M.write_text("\n".join(L) + "\n", encoding="utf-8")
def main():
    if len(sys.argv) < 2: sys.exit(__doc__)
    d = load(); cmd = sys.argv[1]
    if cmd == "check": bad = check(d); print("오류", len(bad)); [print(" ", b) for b in bad]; sys.exit(1 if bad else 0)
    if cmd == "md": md(d); print(M); return
    if cmd == "today":
        t = datetime.date.fromisoformat(sys.argv[2]) if len(sys.argv) > 2 else datetime.datetime.now(KST).date(); reg = {r["id"]: r for r in d["regular"]}
        def rows(a, b): return [x for x in sorted(d["dated"], key=lambda x: (x["date"], x.get("time") or "")) if x.get("status") not in {"rescheduled", "cancelled"} and a <= datetime.date.fromisoformat(x["date"]) <= b]
        for title, a, b in (("어제 나온 것", t - datetime.timedelta(1), t - datetime.timedelta(1)), ("오늘 나올 것", t, t), ("앞으로 7일", t + datetime.timedelta(1), t + datetime.timedelta(7))):
            print(f"[{title}]")
            for x in rows(a, b):
                r = reg.get(x.get("id")); print(f"  {x['date']} {x.get('time') or ''} {x['name']} ({x['org']})" + (f" — 입장: {' · '.join(r['stances'])}" if r else ""))
        return
    if cmd == "add":
        date, tm, rid, name, org, src = sys.argv[2:8]; d["dated"].append({"date": date, "time": "" if tm == "-" else tm, "id": "" if rid == "-" else rid, "name": name, "org": org, "src": src})
        bad = check(d)
        if bad: sys.exit("저장 안 함: " + "; ".join(bad))
        save(d); md(d); return
    sys.exit(__doc__)
if __name__ == "__main__": main()
