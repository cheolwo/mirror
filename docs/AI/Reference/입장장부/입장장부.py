"""홍달 입장 장부 — 영상을 만들며 역지사지한 것을 한 줄씩 쌓고, 게임(홍달 경영 시뮬레이션)에 넘길 것을 가린다. Claude · 2026-12-10.
사용자(12-10): 「영상을 만들며 여러 사람의 입장을 생각해 본 것들이 입장 장부에 반영됐다가 게임 안에도 반영되는 절차」.
원본은 입장-장부.json 하나. 입장-장부.md는 읽는 문서(md 명령으로 다시 쓴다). 과금 없음.
  python3 입장장부.py check
  python3 입장장부.py md
  python3 입장장부.py stance <열쇠> "<이름>" "<나는 …>" [--card <게임 카드 열쇠>]
  python3 입장장부.py add <열쇠> <갈래> "<한 줄>" --src "<근거>" --by <근거 종류> [--ep 39] [--with <부딪히는 입장>] [--game "<게임 어디에>"] [--status 대기]
  python3 입장장부.py ep <열쇠> <편> "<제목>" [--done]        # 그 입장이 세모(주인공)인 편
  python3 입장장부.py set <줄 id> <상태> ["<게임 어디에>"]      # 게임 반영 상태 바꾸기
  python3 입장장부.py todo                                     # 게임 반영 대기 줄 · 카드 후보
  python3 입장장부.py since <YYYY-MM-DD>                       # 그날부터 더해진 줄(주간 묶음용)
갈래: 앎 · 모름 · 매일 · 가끔 · 기분오름 · 기분풀림 · 행동 · 부딪힘
근거 종류: 사용자말 · 완성편 · 대본 · 뉴스 · 게임기획   (사용자말 · 완성편이 가장 단단하다. 대본 · 뉴스만 있는 줄은 게임에 바로 넣지 않는다)
게임 상태: 반영됨 · 대기 · 연출만(영상에서만 쓰임) · 보류"""
import sys, json, time, argparse, os
os.environ["TZ"] = "Asia/Seoul"; time.tzset()   # 기록 시각은 한국 시각
from pathlib import Path
HERE = Path(__file__).resolve().parent; J = HERE / "입장-장부.json"; M = HERE / "입장-장부.md"
KINDS = ["앎", "모름", "매일", "가끔", "기분오름", "기분풀림", "행동", "부딪힘"]
KIND_NAME = {"앎": "아는 것", "모름": "모르는 것", "매일": "매일 마주하는 것(필수)", "가끔": "가끔 마주하는 것(부가)", "기분오름": "기분 관리 — 힘들어지는 까닭", "기분풀림": "기분 관리 — 풀리는 까닭", "행동": "그 사람은 이렇게 한다", "부딪힘": "다른 입장과 부딪히는 곳"}
BYS = ["사용자말", "완성편", "대본", "뉴스", "게임기획"]; STATUS = ["반영됨", "대기", "연출만", "보류"]
CARD_AT = 3   # 게임 카드가 없는 입장은 완성 편이 이만큼 쌓이면 카드 후보
def load():
    return json.loads(J.read_text(encoding="utf-8")) if J.exists() else {"schema": "hongdal-stance-ledger.v1", "note": "영상 · 뉴스 · 사용자 말에서 나온 입장별 사실을 한 줄씩. 게임 반영은 status로 가린다.", "updated": "", "seq": 0, "stances": {}}
def save(d):
    d["updated"] = time.strftime("%Y-%m-%d %H:%M"); J.write_text(json.dumps(d, ensure_ascii=False, indent=1), encoding="utf-8")
def check(d):
    bad = []
    for k, s in d["stances"].items():
        for f in ("name", "who", "entries", "episodes"):
            if f not in s: bad.append(f"{k}: {f} 없음")
        for e in s.get("entries", []):
            if e["kind"] not in KINDS: bad.append(f"{e['id']}: 갈래 {e['kind']}")
            if e["by"] not in BYS: bad.append(f"{e['id']}: 근거 종류 {e['by']}")
            if e["status"] not in STATUS: bad.append(f"{e['id']}: 상태 {e['status']}")
            if e["kind"] == "부딪힘" and e.get("with") not in d["stances"]: bad.append(f"{e['id']}: 부딪히는 입장 {e.get('with')} 없음")
            if not e.get("src"): bad.append(f"{e['id']}: 근거 없음")
    return bad
def card_note(s):
    done = sum(1 for x in s["episodes"] if x.get("done"))
    if s.get("card"): return f"게임 카드 있음(`{s['card']}`) · 완성 편 {done}"
    return f"게임 카드 없음 · 완성 편 {done}" + (" → **카드 후보**" if done >= CARD_AT else f"(후보까지 {CARD_AT - done}편)")
def md(d):
    L = ["# 홍달 입장 장부", "", f"고친 때 {d['updated']} · 원본은 `입장-장부.json`(이 글은 `python3 입장장부.py md`로 다시 쓴다). 내부 기획용.", "",
         "영상을 만들며 역지사지한 것 · 사용자가 고쳐 준 것 · 뉴스에서 본 것을 입장마다 한 줄씩 쌓는다. 줄마다 근거와 「게임 어디에」를 적어, 주마다 게임 반영 묶음으로 넘긴다.", "",
         "| 입장 | 나는 | 게임 카드 | 줄 | 게임 대기 |", "|---|---|---|---|---|"]
    for k, s in d["stances"].items():
        L.append(f"| {s['name']} (`{k}`) | {s['who']} | {card_note(s)} | {len(s['entries'])} | {sum(1 for e in s['entries'] if e['status'] == '대기')} |")
    for k, s in d["stances"].items():
        L += ["", f"## {s['name']} (`{k}`)", "", f"{s['who']} · {card_note(s)}"]
        if s.get("memo"): L.append(f"- 메모: {s['memo']}")
        if s["episodes"]: L.append("- 세모(주인공)인 편: " + " · ".join(f"{x['ep']}화 {x['title']}" + ("" if x.get("done") else "(대본)") for x in s["episodes"]))
        for kind in KINDS:
            rows = [e for e in s["entries"] if e["kind"] == kind]
            if not rows: continue
            L += ["", f"### {KIND_NAME[kind]}", "", "| 줄 | 내용 | 근거 | 게임 어디에 | 상태 |", "|---|---|---|---|---|"]
            for e in rows:
                t = e["text"] + (f" ↔ {d['stances'][e['with']]['name']}" if e.get("with") else "")
                L.append(f"| {e['id']} | {t} | {e['by']} · {e['src']} | {e.get('game', '')} | {e['status']} |")
    M.write_text("\n".join(L) + "\n", encoding="utf-8")
def main():
    if len(sys.argv) < 2: sys.exit(__doc__)
    cmd = sys.argv[1]; d = load()
    if cmd == "check":
        bad = check(d); print("오류", len(bad)); [print(" ", b) for b in bad]; sys.exit(1 if bad else 0)
    if cmd == "md": md(d); print(M); return
    if cmd == "todo":
        for k, s in d["stances"].items():
            if not s.get("card") and sum(1 for x in s["episodes"] if x.get("done")) >= CARD_AT: print(f"[카드 후보] {s['name']}")
            for e in s["entries"]:
                if e["status"] == "대기": print(f"{e['id']} [{s['name']} · {e['kind']}] {e['text']} → {e.get('game', '')} ({e['by']})")
        return
    if cmd == "since":
        for k, s in d["stances"].items():
            for e in s["entries"]:
                if e["date"] >= sys.argv[2]: print(f"{e['date']} {e['id']} [{s['name']} · {e['kind']} · {e['status']}] {e['text']} → {e.get('game', '')} ({e['by']} · {e['src']})")
        return
    p = argparse.ArgumentParser(); p.add_argument("cmd"); p.add_argument("a", nargs="*")
    for o in ("--src", "--by", "--ep", "--with", "--game", "--status", "--card", "--date", "--memo"): p.add_argument(o, dest=o.strip("-").replace("with", "with_"))
    p.add_argument("--done", action="store_true"); a = p.parse_args()
    if cmd == "stance":
        k, name, who = a.a; s = d["stances"].setdefault(k, {"entries": [], "episodes": []}); s.update(name=name, who=who, card=a.card or s.get("card"))
        if a.memo: s["memo"] = a.memo
    elif cmd == "add":
        k, kind, text = a.a; assert k in d["stances"], f"입장 {k} 없음 — 먼저 stance"; assert kind in KINDS and a.by in BYS and a.src
        d["seq"] += 1; e = {"id": f"L{d['seq']:03d}", "date": a.date or time.strftime("%Y-%m-%d"), "kind": kind, "text": text, "by": a.by, "src": a.src, "game": a.game or "", "status": a.status or ("대기" if a.game else "연출만")}
        if a.ep: e["ep"] = a.ep
        if a.with_: e["with"] = a.with_
        d["stances"][k]["entries"].append(e); print(e["id"])
    elif cmd == "ep":
        k, ep, title = a.a; eps = d["stances"][k]["episodes"]; cur = next((x for x in eps if x["ep"] == ep), None)
        if cur: cur.update(title=title, done=a.done or cur.get("done", False))
        else: eps.append({"ep": ep, "title": title, "done": a.done})
    elif cmd == "set":
        for s in d["stances"].values():
            for e in s["entries"]:
                if e["id"] == a.a[0]:
                    assert a.a[1] in STATUS; e["status"] = a.a[1]
                    if len(a.a) > 2: e["game"] = a.a[2]
    else: sys.exit(__doc__)
    bad = check(d)
    if bad: sys.exit("저장 안 함: " + "; ".join(bad))
    save(d); md(d)
main()
