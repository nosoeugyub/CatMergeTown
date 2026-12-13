"""가십하버 CSV → config/knowledge/gossip_harbor_data.md (수치 표만. 그림·이름·대사는 뽑지 않는다).

    python -I -X utf8 tools/make_gossip_data.py [CSV 폴더]
"""
import csv
import json
import sys
from collections import defaultdict
from pathlib import Path

SRC = Path(sys.argv[1] if len(sys.argv) > 1 else "D:/Ref/GossipHarbor/09_DataCSV_Lua")
OUT = Path(__file__).resolve().parent.parent / "config" / "knowledge" / "gossip_harbor_data.md"


def rows(name):
    with open(SRC / f"Data.Config.{name}.csv", encoding="utf-8-sig", newline="") as f:
        return list(csv.DictReader(f))


def table(head, body):
    return "\n".join(["| " + " | ".join(head) + " |", "|" + "---|" * len(head)]
                     + ["| " + " | ".join(str(c) for c in r) + " |" for r in body])


def num(x):
    return f"{int(float(x)):,}"


def main():
    out = ["# 가십하버 수치 표 (CSV에서 자동으로 뽑음)", "",
           f"원본: `{SRC.as_posix()}` (집 PC, 표 이름 = `Data.Config.<표>.csv`). 다시 만들기: `python -I -X utf8 tools/make_gossip_data.py`.",
           "수치 구조만 참고한다. 그림·이름·대사·코드는 쓰지 않는다. 아이템 번호 = 체인 × 100 + 단계 (예: 208 = 2번 체인 8단계).", ""]

    # 하루·구역
    days, areas = defaultdict(list), defaultdict(list)
    for r in rows("MainTaskConfig"):
        c = int(r["cost"])
        days[int(r["day"])].append(c)
        areas[int(r["area"])].append((int(r["day"]), c))
    pick = [d for d in (1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 14, 20, 30, 40, 51, 75, 100, 150, 200, 250, 302) if d in days]
    out += ["## 1. 하루 분량 (MainTaskConfig)", "",
            table(["일", "과업 수", "하루 비용 합", "과업 하나 최소~최대"],
                  [(d, len(days[d]), num(sum(days[d])), f"{min(days[d])}~{max(days[d])}") for d in pick]), "",
            "### 구역별", "",
            table(["구역", "며칠", "과업 수", "비용 합", "최소~최대", "폭(배)"],
                  [(a, len({d for d, _ in v}), len(v), num(sum(c for _, c in v)), f"{min(c for _, c in v)}~{max(c for _, c in v)}",
                    f"{max(c for _, c in v) / min(c for _, c in v):.1f}") for a, v in sorted(areas.items())]), ""]

    # 레벨
    lv = rows("LevelConfig")
    def gens(r):
        return ", ".join(x.rsplit("-", 1)[0] for x in json.loads(r["rewards"] or "[]")
                         if x.rsplit("-", 1)[0].isdigit() and int(x.rsplit("-", 1)[0]) < 2400) or "-"
    out += ["## 2. 레벨 비용과 생산기 보상 (LevelConfig)", "",
            table(["레벨", "비용", "생산기(아이템 번호)"], [(r["level"], r["cost"], gens(r)) for r in lv
                  if int(r["level"]) <= 20 or int(r["level"]) in (30, 40, 50, 75, 100, 150, 200, 300)]), ""]

    # 생산기
    body, seen = [], set()
    for r in rows("ItemModelConfig"):
        if not (r["Spread_ItemMaxNumber"] or "").strip() or not r["Type"].isdigit() or int(r["Type"]) >= 2100:
            continue
        key = r["Type"]
        if key in seen:
            continue
        seen.add(key)
        w = (r["Spread_Weight"] or "").replace('"', "").strip("[]")
        body.append((key, r["Spread_ItemMaxNumber"], r["Spread_StorageMaxNumber"] or "-", r["Spread_CostEnergy"] or "0",
                     r["Spread_ItemRecoveryDuration"] or "-", r["Spread_StorageRecoveryDuration"] or "-", w or "-"))
    out += ["## 3. 생산기 (ItemModelConfig)", "",
            "산출 = `아이템-가중치`. 대기·저장 회복은 초 (열 이름으로 읽은 뜻, 실제 화면으로 확인 안 함).", "",
            table(["번호", "충전", "저장", "탭 에너지", "충전 대기", "저장 회복", "산출"], body), ""]

    # 주문 아이템
    out += ["## 4. 주문 아이템 값·난이도 (OrderItemConfig)", "",
            table(["아이템", "열리는 레벨", "보상", "난이도 점수"],
                  [(r["Code"], r["UnlockLevel"], r["Price"], r["DiffScore"]) for r in rows("OrderItemConfig")]), ""]

    # 랜덤 주문
    def filt(r):
        res = []
        for f in json.loads(r["Filters"] or "[]"):
            res.append(f"Lv{f.get('PlayerMin') or 1}~{f.get('PlayerMax') or ''}: {f.get('FirstMax') or '-'}/{f.get('SecondMax') or '-'}/{f.get('ThirdMax') or '-'}")
        return "<br>".join(res)
    for no, name, title in (("5-1", "OrderRandomConfig", "기본"), ("5-2", "OrderRandomRecallConfig", "복귀 유저")):
        out += [f"## {no}. 랜덤 주문 — {title} ({name})", "", "단계 상한 = 첫째/둘째/셋째 아이템.", "",
                table(["종류", "갱신(초)", "열리는 레벨", "레벨 구간별 단계 상한"],
                      [(r["Type"], num(r["RefreshTime"]), r["UnlockLevel"], filt(r)) for r in rows(name)]), ""]

    out += ["## 6. 튜토리얼 고정 주문 (OrderFixedConfig)", "", "자리 = 이 주문이 놓일 수 있는 손님 자리 번호 (개수가 아님, 추정).", "",
            table(["순서", "자리", "레벨", "요구 아이템"],
                  [(r["Id"], r["Slots"], r["UnlockLevel"], " + ".join(x for x in (r["Requirement1"], r["Requirement2"], r["Requirement3"]) if x))
                   for r in rows("OrderFixedConfig")]), ""]

    # 기능·인벤·상점·버블
    inv = {r["path"]: r["value"] for r in rows("InventorySlotConfig")}
    slots = [(int(k[11:-1]), v) for k, v in inv.items() if k.startswith("UnlockCost[")]
    out += ["## 7. 기능 열기", "",
            table(["기능", "레벨"], [(r["name"], r["param"].strip('["]').replace("openLevel-", "")) for r in rows("FunctionEnableConfig")]
                  + [(r["eventCode"], r["minLevel"]) for r in rows("PreviewConfig")]), "",
            "## 8. 인벤토리 칸 값 (InventorySlotConfig)", "",
            f"기본 {inv['DefaultNumber']}칸, 최대 {inv['MaxNumber']}칸. 칸 번호:값 — " + ", ".join(f"{n}:{num(v)}" for n, v in sorted(slots)), "",
            "## 9. 상점 다이아 묶음 (ShopIAPConfig, 가격은 표에 없음)", "",
            ", ".join(json.loads(r["goods"])[0].replace("gem-", "") for r in rows("ShopIAPConfig")), "",
            "## 10. 버블 확률 % (ItemModelConfig, 2번 체인)", "",
            ", ".join(f"{int(r['Type']) % 100}단계 {r['BubbleChance']}" for r in rows("ItemModelConfig")
                      if r["Type"].isdigit() and 200 < int(r["Type"]) < 300 and r["BubbleChance"] not in ("", "0")), ""]

    # 시작 보드
    b = rows("BoardModelConfig")
    out += ["## 11. 시작 보드 (BoardModelConfig)", "", "`pb#c#번호` = 상자 + 묶인 아이템으로 추정.", "",
            "```", "\n".join(" ".join(f"{(v or '.'):>9}" for k, v in r.items() if k not in ("row",)) for r in b), "```", ""]
    OUT.write_text("\n".join(out), encoding="utf-8", newline="\n")
    print(OUT, OUT.stat().st_size, "바이트")


if __name__ == "__main__":
    main()
