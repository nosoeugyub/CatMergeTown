"""12-06 6단계: 새 주민 8명(N10~N17) 스탠딩 그림 — OpenAI gpt-image-2 (유료).

기존 주민(T-094, 청서 대작전 동물 친구 느낌: 3등신·크레용 선·색연필·종이 테두리)을 참고 그림으로 넣어 화풍을 맞춘다.
주민마다 2장: 기본(참고 그림 2장 + 설명) → 웃음(그 주민의 기본 그림을 참고해 표정만 바꿈).  => 총 16번 호출.

    python Tools/ArtGen/npc_new8_openai.py            # 미리보기: 무엇을 몇 장 그릴지만 출력 (호출 0)
    python Tools/ArtGen/npc_new8_openai.py --run      # 실제 호출 (비용 발생, 성엽님 승인 뒤에만)
    python Tools/ArtGen/npc_new8_openai.py --run N10  # 한 명만

키는 환경 변수 OPENAI_API_KEY 에서 읽는다 (파일에 쓰지 않는다).
결과: Assets/CatMergeTown/Art/Characters/Nxx_이름_기본.png / _웃음.png (512x512 RGBA)
그 뒤 Unity 메뉴로 대사 데이터에 연결: CatMergeTownDialogueAssets (스탠딩 자동 연결).
"""
import base64
import io
import os
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
CHAR_DIR = os.path.join(ROOT, "Assets", "CatMergeTown", "Art", "Characters")
MODEL = "gpt-image-2"
REFS = ["N05_사과할멈_기본.png", "N01_보리_기본.png"]  # 화풍 참고

STYLE = (
    "Full-body standing character for a cozy mobile merge game, same art style as the reference images: "
    "cute anthropomorphic animal, about 3 heads tall, warm crayon outlines, soft colored-pencil shading, "
    "muted pastel palette, a thin cream paper-cut border around the silhouette, "
    "background is one perfectly flat solid pure green color (#00FF00) with nothing else, "
    "character centered, facing 3/4 front, whole body visible with feet, no text, no frame, no ground shadow."
)

NPCS = [
    ("N10", "소금이", "a small red crab fisherman from the harbor pier, blue-striped knit cap, holding a little fishing net"),
    ("N11", "꽃분이", "a round honeybee florist girl, yellow-black striped body, small wings, green apron, holding a bunch of flowers"),
    ("N12", "뚝딱", "a mole porter with tiny glasses and work gloves, brown overalls, carrying a wooden bread crate"),
    ("N13", "파도", "a sea otter boatman with a sailor scarf and straw hat, holding a small wooden oar"),
    ("N14", "졸졸", "a white duck well-keeper with a blue kerchief, holding a small wooden water bucket"),
    ("N15", "달콩", "a raccoon juice-cart vendor with a striped vendor cap and apron, holding a cup of apple juice"),
    ("N16", "대롱", "a playful little monkey child with a red scarf and patched shorts, holding a rope swing handle"),
    ("N17", "허수", "a crow farmer with a straw hat and patched vest, holding a small rake, friendly face"),
]

SMILE = (
    "Same character as the reference image, identical design, outfit, colors, pose and paper border. "
    "Only change the expression to a big happy smile with closed curved happy eyes and rosy cheeks. "
    "Background is one perfectly flat solid pure green color (#00FF00)."
)


def plan():
    jobs = []
    for nid, name, desc in NPCS:
        jobs.append((nid, name, "기본", desc))
        jobs.append((nid, name, "웃음", desc))
    return jobs


def remove_green(im):
    """초록 배경(#00FF00 근처)을 투명으로. 모델이 투명 배경을 지원하지 않아 크로마키로 뺀다."""
    px = im.load()
    w, h = im.size
    for y in range(h):
        for x in range(w):
            r, g, b, a = px[x, y]
            if g > 140 and g > r * 1.6 and g > b * 1.6:
                px[x, y] = (0, 0, 0, 0)
            elif g > r + 20 and g > b + 20:  # 가장자리 초록 번짐 줄이기
                px[x, y] = (r, (r + b) // 2, b, a)
    bbox = im.getbbox()
    return im.crop(bbox) if bbox else im


def to_png512(b64: str) -> bytes:
    from PIL import Image
    im = remove_green(Image.open(io.BytesIO(base64.b64decode(b64))).convert("RGBA"))
    # 기존 주민과 같은 자리: 높이 454px (위 33 ~ 아래 487), 가운데
    im.thumbnail((440, 454), Image.LANCZOS)
    canvas = Image.new("RGBA", (512, 512), (0, 0, 0, 0))
    canvas.paste(im, ((512 - im.width) // 2, 487 - im.height), im)
    out = io.BytesIO()
    canvas.save(out, "PNG")
    return out.getvalue()


def main(argv):
    run = "--run" in argv
    only = [a for a in argv if a.startswith("N")]
    jobs = [j for j in plan() if not only or j[0] in only]
    print(f"그릴 그림 {len(jobs)}장 (모델 {MODEL}, 1024x1024 → 512 축소)")
    for nid, name, expr, _ in jobs:
        print(f"  {nid}_{name}_{expr}.png")
    if not run:
        print("미리보기만 했습니다. 실제로 그리려면 --run (비용 발생).")
        return 0
    if not os.environ.get("OPENAI_API_KEY"):
        print("환경 변수 OPENAI_API_KEY 가 없습니다.")
        return 1
    from openai import OpenAI
    client = OpenAI()
    for nid, name, expr, desc in jobs:
        path = os.path.join(CHAR_DIR, f"{nid}_{name}_{expr}.png")
        if expr == "기본":
            refs = [open(os.path.join(CHAR_DIR, r), "rb") for r in REFS]
            prompt = f"{STYLE} Character: {desc}."
        else:
            base = os.path.join(CHAR_DIR, f"{nid}_{name}_기본.png")
            if not os.path.exists(base):
                print(f"  건너뜀 {nid} 웃음: 기본 그림이 없다")
                continue
            refs = [open(base, "rb")]
            prompt = SMILE
        try:
            r = client.images.edit(model=MODEL, image=refs, prompt=prompt, size="1024x1024")
        finally:
            for f in refs:
                f.close()
        raw_dir = os.path.join(ROOT, "Logs", "ArtGen")
        os.makedirs(raw_dir, exist_ok=True)
        with open(os.path.join(raw_dir, f"{nid}_{expr}_raw.png"), "wb") as f:
            f.write(base64.b64decode(r.data[0].b64_json))  # 원본 보관 (다시 돈 쓰지 않게)
        with open(path, "wb") as f:
            f.write(to_png512(r.data[0].b64_json))
        print(f"  저장 {os.path.relpath(path, ROOT)}")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
