"""T-068: 마을별 머지 보드 배경(1080x2400)을 이미지 AI로 만든다. 기존 복구 장면 그림을 화풍 참고로 넣는다.

사용: python make_board_bg.py <Art 폴더> <출력 원본 폴더>   (OPENAI_API_KEY 환경변수 필요)
"""
from __future__ import annotations

import base64
import io
import sys
from pathlib import Path

from openai import OpenAI
from PIL import Image

MODEL = "gpt-image-2"
COMMON = (
    "Vertical mobile game background for a 7x7 merge puzzle board, cute pastel toon style matching the reference "
    "(soft brown outlines, flat pastel colors, CatMergeTown cat village). Composition: the large central area "
    "(about 90% width, middle of the screen) is a calm, low-contrast, low-saturation open ground where a square "
    "board will sit on top — no objects, no paths crossing it, no strong patterns there. Scenery details only "
    "near the top edge and bottom edge and the far left/right margins. Soft, slightly desaturated, gentle light. "
    "No text, no UI, no characters, no frames."
)
VILLAGES = {
    "bg_board_village01": ("ch1_빵집항구_2_복구100.png",
        "Village 1: a restored seaside bakery harbor town. Top: blue sky, harbor with small boats, bakery roofs. "
        "Center: light sandy plaza / wooden boardwalk tone, very plain. Bottom: soft sea-side grass, a few bread crates at the corners."),
    "bg_board_village02": ("ch2_과수원언덕_2_복구100.png",
        "Village 2: a restored apple orchard hill village. Top: sky, rolling hills, apple trees, small farmhouse. "
        "Center: soft pale meadow, very plain. Bottom: grass with a few apple baskets and flowers at the corners."),
}


def fit_1080x2400(png: bytes) -> Image.Image:
    im = Image.open(io.BytesIO(png)).convert("RGB")
    k = max(1080 / im.width, 2400 / im.height)
    im = im.resize((round(im.width * k), round(im.height * k)), Image.LANCZOS)
    x, y = (im.width - 1080) // 2, (im.height - 2400) // 2
    return im.crop((x, y, x + 1080, y + 2400))


def main(art: Path, raw_dir: Path) -> None:
    client = OpenAI()
    raw_dir.mkdir(parents=True, exist_ok=True)
    out_dir = art / "Backgrounds"
    out_dir.mkdir(parents=True, exist_ok=True)
    for name, (ref, desc) in VILLAGES.items():
        ref_png = (art / "Restore" / ref).read_bytes()
        resp = None
        for size in ("1088x2416", "1024x1536"):
            try:
                resp = client.images.edit(model=MODEL, image=(f"{name}_ref.png", ref_png, "image/png"),
                                          prompt=COMMON + " " + desc, quality="high", size=size)
                print(name, "size", size, "usage", getattr(resp, "usage", None))
                break
            except Exception as e:  # noqa: BLE001
                print(name, "size", size, "실패:", str(e)[:200])
        if resp is None or not resp.data:
            raise SystemExit(f"{name} 생성 실패")
        png = base64.b64decode(resp.data[0].b64_json)
        (raw_dir / f"{name}_raw.png").write_bytes(png)
        fit_1080x2400(png).save(out_dir / f"{name}.png", optimize=True)
        print("저장", out_dir / f"{name}.png")


if __name__ == "__main__":
    main(Path(sys.argv[1]), Path(sys.argv[2]))
