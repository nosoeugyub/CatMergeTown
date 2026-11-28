"""아트 세트를 Drive 05_자료/<폴더> 에 올리고 #아트-리소스 에 게시. argv: 세트이름 (증강 | 복구장면)."""
import asyncio
import json
import sys
import time
from pathlib import Path

import httpx

sys.stdout.reconfigure(encoding="utf-8")
from factory_bot.drive import create_drive
from factory_bot.settings import load_settings

CH = 1576148389559672913
ROOT = Path(r"C:/Users/성엽/Downloads/CatMergeTown_아트")
SETS = {
    "증강": {
        "folder": "증강_v1",
        "head": "## 🎴 증강 아이콘 9종 + 카드 틀 3종 (T-040)\n"
                "effect_type 별 아이콘: 확률 출력 · 보조 레시피 · 머지 행운 · 요구량 감소 · 납품 반환 · 쿨타임 감소 · 충전량 증가 · 골드 증가 · 완료 골드 증가\n"
                "카드 틀: 🟩 효율 · 🟦 속도 · 🟨 수익 (메커닉 M7 갈래 색) · 512px 투명 PNG\n📁 Drive: `CatMergeTown/05_자료/증강_v1/`",
        "groups": [("아이콘 9종", "aug_"), ("카드 틀 3종", "card_")],
    },
    "로비": {
        "folder": "로비_v1",
        "head": "## 🗺️ 로비 지도 + 마을 핀 (T-037)\n"
                "펼친 종이 지도 · 점선 길 · 챕터 1 항구(빵) → 챕터 2 과수원(사과) → 잠긴 마을(산 너머) · 나침반\n"
                "`lobby_map` 은 핀 없는 배경(1024px), 핀 3종(완료 🟩 / 현재 🟨 / 잠김 ⬜, 256px)은 UI 에서 상태에 맞게 올림\n"
                "📁 Drive: `CatMergeTown/05_자료/로비_v1/`",
        "groups": [("지도 배경 · 예시", "lobby_"), ("마을 핀 3종", "pin_")],
    },
    "복구장면": {
        "folder": "복구장면_v1",
        "head": "## 🏘️ 마을 복구 장면 3단계 (T-035 · T-036)\n"
                "컨셉 §5: 같은 구도·장소 유지 · 0% 파손(낮은 채도, 잔해) → 40% 중간(지붕·간판 복구) → 100% 복구(따뜻한 색, 차양·화분·가로등·사과나무)\n"
                "챕터 1 바닷가 빵집 항구 / 챕터 2 과수원 언덕 · 1024px 투명 PNG\n📁 Drive: `CatMergeTown/05_자료/복구장면_v1/`",
        "groups": [("챕터 1 · 바닷가 빵집 항구", "ch1_"), ("챕터 2 · 과수원 언덕", "ch2_")],
    },
    "UI": {
        "folder": "UI_v1",
        "sheet": "UI이펙트_모아보기.png",
        "head": "## 🧩 UI 요소 12종 (T-038 · T-039) + 이펙트 텍스처 7종 (T-041)\n"
                "버튼 3종(기본·보조·비활성), 패널·팝업, HUD 바 3종(에너지·골드·복구율), 인벤토리 칸, 주문 카드, 닫기 버튼, 타이머 배지 — 512px, 9-slice 로 늘려 쓰기 좋은 단순 형태\n"
                "이펙트: 반짝이·별·빛·연기·하트·링·잎 (256px, 외곽선 없음, Unity 파티클용)\n"
                "📁 Drive: `CatMergeTown/05_자료/UI_v1/`, `이펙트_v1/`",
        "groups": [("UI — 버튼·HUD·닫기·타이머", ("ui_btn", "ui_hud", "ui_badge")), ("UI — 패널·팝업·칸·주문 카드", ("ui_panel", "ui_popup", "ui_slot", "ui_order"))],
    },
    "이펙트": {
        "folder": "이펙트_v1",
        "sheet": "UI이펙트_모아보기.png",
        "head": None,
        "groups": [("이펙트 텍스처 7종", ("fx_",))],
    },
    "오프닝": {
        "folder": "오프닝_v1",
        "head": "## 🎬 오프닝 컷 3장 (T-043, 선택 항목)\n"
                "콘텐츠 §2-3: ① 태풍이 지나간 바닷가 ② 고장 난 상단 마차와 홀로 남은 모카(곤란) ③ 빵집 주인 보리가 도움을 청함 · 1024px\n"
                "📁 Drive: `CatMergeTown/05_자료/오프닝_v1/` · 프로토타입용 — 출시 전 일러스트 교체 권장",
        "groups": [("컷 1~3", ("opening_",))],
    },
    "캐릭터": {
        "folder": "캐릭터_v1",
        "head": "## 🐱 캐릭터 (T-032 · T-033 · T-034)\n"
                "2등신 툰 · 파스텔 · 콘텐츠 §2-1·2-2 기준 · 512px 투명 PNG · 파일명 `ID_이름_표정`\n"
                "주인공 모카(고양이 상인): 기본·웃음·놀람·곤란 / 주민 8명 + 로비 동료 나비: 기본·웃음\n"
                "📁 Drive: `CatMergeTown/05_자료/캐릭터_v1/`",
        "groups": [("주인공 모카 (표정 4)", ("PC01",)), ("챕터 1 주민 — 보리·갈매 선장·톱니·느림보 이장", ("N01", "N02", "N03", "N04")),
                   ("챕터 2 주민 — 사과 할멈·바늘·쪽지·언덕 촌장 + 로비 나비", ("N05", "N06", "N07", "N08", "N09"))],
    },
}


def post(token, content, files):
    for _ in range(5):
        r = httpx.post(f"https://discord.com/api/v10/channels/{CH}/messages", headers={"Authorization": f"Bot {token}"},
                       data={"payload_json": json.dumps({"content": content, "flags": 4})},
                       files=[(f"files[{i}]", (f.name, f.read_bytes(), "image/png")) for i, f in enumerate(files)], timeout=60)
        if r.status_code == 429:
            time.sleep(float(r.json().get("retry_after", 1)) + 0.3)
            continue
        r.raise_for_status()
        time.sleep(1)
        return
    raise RuntimeError("게시 실패")


async def main(name):
    cfg = SETS[name]
    s = load_settings()
    drive = create_drive(s)
    folders = await drive.game_folders("CatMergeTown")
    sub = await asyncio.to_thread(drive._ensure_folder, folders["assets"], cfg["folder"])
    src = ROOT / name
    sheet = ROOT / cfg.get("sheet", f"{name}_모아보기.png")
    files = sorted(src.glob("*.png")) + [sheet]
    for f in files:
        for _ in range(3):
            try:
                await drive.upload_file(sub, f.name, f.read_bytes(), "image/png")
                break
            except Exception as e:  # noqa: BLE001
                print("retry", f.name, type(e).__name__)
                await asyncio.sleep(2)
    print("drive", len(files))
    if cfg.get("head"):
        post(s.discord_token, cfg["head"] + "\n모아보기 ↓", [sheet])
    for label, prefix in cfg["groups"]:
        prefixes = prefix if isinstance(prefix, tuple) else (prefix,)
        post(s.discord_token, f"### {label}", [f for f in sorted(src.glob("*.png")) if f.name.startswith(prefixes)][:10])
    print("discord ok")


asyncio.run(main(sys.argv[1]))
