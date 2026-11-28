"""사운드(T-042)를 Drive 05_자료/사운드_v1 과 #아트-리소스 에 올린다."""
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
SRC = Path(r"C:/Users/성엽/Downloads/CatMergeTown_아트/사운드")


def post(token, content, files):
    for _ in range(5):
        r = httpx.post(f"https://discord.com/api/v10/channels/{CH}/messages", headers={"Authorization": f"Bot {token}"},
                       data={"payload_json": json.dumps({"content": content, "flags": 4})},
                       files=[(f"files[{i}]", (f.name, f.read_bytes(), "audio/wav")) for i, f in enumerate(files)], timeout=120)
        if r.status_code == 429:
            time.sleep(float(r.json().get("retry_after", 1)) + 0.3)
            continue
        r.raise_for_status()
        time.sleep(1)
        return


async def main():
    s = load_settings()
    drive = create_drive(s)
    folders = await drive.game_folders("CatMergeTown")
    sub = await asyncio.to_thread(drive._ensure_folder, folders["assets"], "사운드_v1")
    files = sorted(SRC.glob("*.wav"))
    for f in files:
        await drive.upload_file(sub, f.name, f.read_bytes(), "audio/wav")
    sfx = [f for f in files if f.name.startswith("sfx_")]
    bgm = [f for f in files if f.name.startswith("bgm_")]
    post(s.discord_token,
         "## 🔊 사운드 (T-042) — 효과음 8종 + BGM 2종 (프로토타입용 합성음)\n"
         "콘텐츠 §5 톤: 경쾌하고 잔잔함 · 44.1kHz 모노 WAV · 📁 Drive: `CatMergeTown/05_자료/사운드_v1/`\n"
         "효과음: merge(머지 뽁) · produce(생산 퐁) · deliver(납품 종) · restore(복구 반짝) · augment(증강) · click · coin · error\n"
         "⚠️ 합성으로 만든 임시 사운드입니다 (직접 들어보지 못함). 출시 전 에셋 교체 권장.", sfx)
    post(s.discord_token, "BGM: lobby(오르골 · 84BPM · 45초 루프) / village(마림바 · 104BPM · 37초 루프)", bgm)
    print("ok", len(files))


asyncio.run(main())
