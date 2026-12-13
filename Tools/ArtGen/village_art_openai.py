"""마을 3~10 유료 그림 (주민 기본·웃음, 아이템·생산기 아이콘) — OpenAI gpt-image-2.

- 주민: 지금 주민 그림 2장을 참고로 넣어 화풍을 맞춘다 (품질 medium). 웃음은 그 주민의 기본 그림에서 표정만 바꾼다.
- 아이콘: 지금 아이콘 2장을 참고로 넣는다 (T-092 S4 광택+크레용, 품질 high).
- 한 장 그릴 때마다 응답의 실제 토큰으로 비용을 계산해 Logs/ArtGen/ledger.jsonl 에 적는다.
  마을 합계가 --cap (달러) 을 넘을 것 같으면 그 자리에서 멈춘다.

    python Tools/ArtGen/village_art_openai.py V03                       # 미리보기 (호출 0)
    python Tools/ArtGen/village_art_openai.py V03 --run --cap 5 N18     # 실제 호출 (비용 발생, 성엽님 승인 뒤에만)
    python Tools/ArtGen/village_art_openai.py V03 --run --cap 5 --redo item_E4_꽃다발

이미 있는 그림은 건너뛴다 (다시 그리려면 --redo). 키는 환경 변수 OPENAI_API_KEY 에서 읽는다.
"""
import argparse
import base64
import io
import json
import os
import sys
import time

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
ART = os.path.join(ROOT, "Assets", "CatMergeTown", "Art")
CHARS, ITEMS = os.path.join(ART, "Characters"), os.path.join(ART, "Items")
LOG = os.path.join(ROOT, "Logs", "ArtGen")
LEDGER = os.path.join(LOG, "ledger.jsonl")
MODEL = "gpt-image-2"
PRICE = {"image_in": 8.0, "text_in": 5.0, "out": 30.0}  # 1M 토큰당 달러 (OpenAI 공식 가격표, 2026-12-13 확인)
MAX_ONE = {"medium": 0.10, "high": 0.26}                 # 한 장 어림 상한 (cap 확인용)

# 배경은 파랑으로 받아서 뺀다: 이 게임 그림은 초록 잎·분홍 꽃이 많아 초록·자홍 배경은 그림까지 지워진다
BG = "The background is one perfectly flat solid pure blue color (#0000FF) with nothing else. "

CHAR_STYLE = (
    "Full-body standing character for a cozy mobile merge game, same art style as the reference images: "
    "cute anthropomorphic animal, about 3 heads tall, warm crayon outlines, soft colored-pencil shading, "
    "muted warm palette, simple dot eyes, a thin cream paper-cut border around the silhouette. " + BG +
    "Character centered, facing 3/4 front, whole body visible with feet, no text, no letters, no frame, no ground shadow. "
    "No pure blue on the character. Do not copy the reference characters, only their style and proportions. Character: "
)
SMILE = (
    "Same character as the reference image, identical design, outfit, colors, pose, size and paper border. "
    "Only change the expression to a big happy smile with closed curved happy eyes and rosy cheeks. " + BG
)
ICON_STYLE = (
    "Single game item icon for a cute cozy mobile merge-2 game, centered, the object fills about 85% of the canvas, 3/4 top-down view, "
    "chunky readable silhouette that stays clear at 60 pixels. Draw it in EXACTLY the same art style as the two reference icons: "
    "highly saturated warm colors, soft 3D volume shading, glossy highlights on the top-left, dark brown hand-drawn crayon outline with slight grain, "
    "a thin cream-colored paper sticker border around the whole shape. " + BG +
    "No text, no letters, no frame, no ground plane, no shadow, no pure blue on the object. "
    "The references show only the rendering style: do not draw a wheat basket or a cake. Object: "
)

VILLAGES = {
    "V03": {
        "chars": [
            ("N18", "씨앗이", "a chubby golden HAMSTER seed-shop keeper with round full cheeks, leaf-green apron with a small sunflower pin, rolled cream sleeves, holding a small paper seed packet"),
            ("N19", "꽃잎", "a gentle young DEER perfumer with small antlers decorated with tiny flowers, white-spotted fawn fur, dusty-rose dress with a lavender apron, holding a small glass perfume bottle"),
            ("N20", "나팔", "a proud PEACOCK festival director with a teal-green neck, folded colorful tail feathers behind, burgundy vest with gold buttons and a bow tie, holding a small brass trumpet"),
            ("N21", "들국시장", "a dignified round brown OWL mayor with big round glasses, olive-green waistcoat with a golden chain and a white daisy on the chest, holding a rolled paper scroll"),
            ("N22", "몽실", "a fluffy cream-white SHEEP stroller with a soft woolly body, dark face, coral knitted scarf, straw bonnet with flowers, carrying a small wicker basket"),
            ("N23", "콩콩", "an old kindly green FROG grandfather with bushy white eyebrows, checkered flat cap, mustard cardigan, leaning on a wooden cane"),
            ("N24", "꿀단지", "a sturdy BADGER beekeeper with black-and-white striped face, pale yellow beekeeper jacket, straw beekeeper hat with the veil lifted up, holding a round honey jar"),
            ("N25", "바람", "a slim red FOX flower farmer with a white-tipped bushy tail, straw hat, patched brown overalls, holding a small metal watering can"),
        ],
        "icons": [
            ("item_E1_씨앗", "three plump striped brown seeds (like sunflower seeds) in a small cluster"),
            ("item_E2_새싹", "a cute fresh green sprout with two round leaves growing from a small mound of brown soil"),
            ("item_E3_들꽃", "a single cheerful wildflower with pink petals and a yellow center on a short green stem with two leaves"),
            ("item_E4_꽃다발", "a bouquet of pink, yellow and white flowers wrapped in cream paper, tied with a coral ribbon"),
            ("item_E5_꽃바구니", "a small woven wicker hand basket with a handle, filled to the brim with colorful flowers"),
            ("item_E6_화분정원", "a wide wooden planter box garden with three terracotta pots of different blooming flowers"),
            ("item_E7_꽃아치", "a white wooden garden arch completely covered with climbing pink and white roses and green leaves"),
            ("item_E8_온실", "a charming small glass greenhouse with a white frame and peaked glass roof, full of blooming flowers inside"),
            ("gen_E_씨앗주머니", "a plump open burlap seed pouch tied with a green ribbon, with seeds spilling at the top and one tiny green sprout peeking out"),
        ],
    },
    "V04": {
        "chars": [
            ("N26", "다향", "a calm chubby PANDA teahouse owner, jade-green wrap robe with cream trim and a dark green sash, a small tea leaf tucked behind one ear, holding a small celadon teapot with both paws"),
            ("N27", "차돌", "a shy stocky brown MOLE potter with a pink nose and tiny round glasses, terracotta-orange apron dusted with clay over a cream shirt, rolled sleeves, holding a freshly made celadon tea bowl"),
            ("N28", "방울", "a lively young reddish-brown SQUIRREL tea picker girl with a big curly tail, small straw hat with a tiny golden bell, yellow-green vest, carrying a small wicker basket full of fresh tea leaves"),
            ("N29", "안개촌장", "a wise old TURTLE village chief with a long wispy white beard and bushy eyebrows, plum-purple robe with gold trim, mossy green-brown shell on the back, leaning on a wooden staff with a small round coral paper lantern"),
            ("N30", "솔솔", "a neat light-gray RABBIT stair keeper with long upright ears, coral short jacket and dark trousers, holding a straw broom"),
            ("N31", "찰랑", "a cheerful brown OTTER watermill keeper with a cream belly, mustard-yellow rain vest, rolled-up trousers and rubber boots, holding a wooden water scoop"),
            ("N32", "콕콕", "a tiny round brown-and-cream SPARROW mail carrier with a white aviator scarf, small flight goggles on the head, a red-brown leather mail bag across the body, one wing holding a cream letter"),
            ("N33", "단비", "a gentle HEDGEHOG herbalist with soft brown spines, lavender shawl, sage-green skirt, a small pink lotus flower on the head, holding a bundle of green herbs"),
        ],
        "icons": [],
    },
    "V05": {
        "chars": [
            ("N34", "반짝", "a chic MAGPIE glassblower with black-and-white feathers and a short tail, a round magnifying monocle pushed up on the head, warm coral leather apron over a cream shirt, holding a small shiny aqua-green glass bottle"),
            ("N35", "등대지기", "a dignified stout old PENGUIN lighthouse keeper with charcoal-gray and white plumage, thick brown captain coat with brass buttons, a mustard knitted scarf, a small captain cap, holding a glowing brass hand lantern"),
            ("N36", "파도", "a cheerful gray SEAL ferryman with whiskers, red-and-white striped sailor shirt, a straw hat hanging on the back, rolled beige trousers, holding a wooden boat oar"),
            ("N37", "항구장", "a hearty white PELICAN harbor master with a big orange-yellow beak, dark teal-green harbor uniform jacket with gold buttons, a white captain hat with a golden anchor badge, holding a small brass spyglass"),
            ("N38", "몽돌", "a tiny energetic red-orange CRAB beach kid with big round eyes on short stalks and two cute chubby claws, yellow sun hat, mint-green shorts with suspenders, standing upright on two short legs, one claw holding a small toy sand bucket"),
            ("N39", "갈매", "a chatty plump white-and-gray SEAGULL shell stall seller, turquoise-green striped apron, a coral bandana on the head, holding a wicker basket of pink scallop shells"),
            ("N40", "소금", "a relaxed chubby dark-brown SEA OTTER salt keeper with a pale cream face, off-white linen work smock with a sage-green waist sash, holding a small wooden scoop heaped with white salt"),
            ("N41", "노을", "an elegant slim pink FLAMINGO painter, plum-purple beret, cream painter smock with sunset-colored paint stains, holding a wooden paint palette and a brush"),
        ],
        "icons": [
            ("item_G1_모래", "a small neat mound of golden beach sand with sparkling grains and one tiny white seashell on it"),
            ("item_G2_유리구슬", "two shiny round glass marbles, one aqua-green with a yellow swirl inside and one amber-orange with a white swirl inside"),
            ("item_G3_유리병", "a cute round aqua-green glass bottle with a cork stopper and a small cream ribbon around the neck"),
            ("item_G4_등잔", "a small brass oil lamp with a round clear glass chimney and a warm yellow flame inside"),
            ("item_G5_유리등불", "a hexagonal hanging glass lantern with a brass frame and ring handle, colorful coral, yellow and mint-green glass panes, warm light glowing inside"),
            ("item_G6_샹들리에", "a small elegant golden chandelier with six candle lights and hanging clear crystal glass drops"),
            ("item_G7_유리온실", "a round glass dome palace with a golden frame and an arched door, palm plants and warm lights inside, pale mint-green glass"),
            ("item_G8_등대렌즈", "a big majestic lighthouse Fresnel lens: stacked concentric ribbed glass rings in a golden brass frame on a brass pedestal, a brilliant warm yellow light glowing in the center"),
            ("gen_G_모래체", "a round wooden hand sieve with a fine mesh tilted over a small wooden bucket, golden sand pouring through, a few tiny aqua-green glass beads sparkling in the sand"),
        ],
    },
    "V06": {
        "chars": [
            ("N42", "곡괭이", "a big sturdy dark-brown BEAR mine foreman with a cream muzzle, amber-yellow miner helmet with a small round headlamp, rust-brown work vest over a cream rolled-sleeve shirt, resting a small wooden-handled pickaxe on the shoulder"),
            ("N43", "반지", "a slender elegant WEASEL lantern craftswoman with sleek honey-brown fur and a cream belly, plum-purple work apron with gold trim, a jeweler loupe on a cord around the neck, holding a small glowing brass lantern"),
            ("N44", "등잔", "a plump friendly RACCOON inn keeper with a dark eye mask and a striped tail, pine-green dress with a white frilly apron, holding a wooden tray with one steaming cream mug"),
            ("N45", "광산촌장", "a dignified white MOUNTAIN GOAT village chief with curved brown horns and a long white beard, deep wine-red long coat with gold buttons, leaning on a wooden staff topped with a pink crystal"),
            ("N46", "자갈", "a small round ARMADILLO mine-cart driver with sandy-brown banded armor plates on the back and long ears, striped engineer cap, teal-green overalls, a red neckerchief, holding a small brass signal lantern"),
            ("N47", "수정", "a stylish CHAMELEON glass-bead shop keeper with mint-green skin fading to pink on a big curled tail, large round eyes, lavender shawl, a necklace of colorful glass beads, holding a small glass jar full of beads"),
            ("N48", "굴뚝", "a burly WILD BOAR blacksmith with bristly dark-brown fur, two small tusks and a pink snout, thick brown leather apron, rolled charcoal sleeves, holding a small iron hammer"),
            ("N49", "별빛", "a slim curious MEERKAT cave explorer with sandy-tan fur and dark eye patches, olive explorer hat and vest, a coil of rope across the chest, a small backpack, holding a glowing cyan crystal"),
        ],
        "icons": [],  # 유리(G)·나무(B) 체인을 다시 쓴다
    },
    "V07": {
        "chars": [
            ("N50", "방울", "a gentle plump DAIRY COW ranch keeper with cream-white fur and chestnut-brown patches, small rounded horns and a pink muzzle, a golden cowbell on a red ribbon around the neck, forest-green dungarees over a cream knitted sweater, holding a shiny tin milk can"),
            ("N51", "치즈", "a tiny clever MOUSE cheese maker with soft gray-brown fur and big round pink ears, tall cream baker hat, mustard-yellow apron over a white shirt, holding a triangular wedge of yellow cheese with holes"),
            ("N52", "눈꽃", "an elegant ARCTIC FOX ice cream parlor owner with fluffy pure-white fur and a big bushy tail, strawberry-pink dress with a cream frilly apron, a small mint-green bow on one ear, holding a waffle cone with two scoops of strawberry and vanilla ice cream"),
            ("N53", "목장촌장", "a dignified old REINDEER village chief with large branching brown antlers and a cream chest ruff, long burgundy wool coat with golden buttons, thick cream knitted scarf, leaning on a wooden staff topped with a small golden bell"),
            ("N54", "털실", "a round fluffy SHEEP snow-path sweeper with big curly cream wool and a dark-brown face, chunky coral-red knitted scarf and mittens, brown boots, holding a wooden snow shovel"),
            ("N55", "크림", "a cheerful small RABBIT milk stall seller with warm beige fur and long ears, red-and-cream striped apron over a cream blouse, a coral bandana between the ears, holding a glass bottle of white milk"),
            ("N56", "말뚝", "a sturdy brown GOAT fence carpenter with short curved horns and a small beard, olive-green work overalls, plaid red shirt, leather tool belt, holding a wooden mallet"),
            ("N57", "솜털", "a tall dreamy ALPACA pasture keeper with a long neck and fluffy caramel-colored wool with a big puffy fringe, lavender knitted poncho with little flower patterns, holding a small bunch of purple crocus flowers"),
        ],
        "icons": [],  # 유리(G)·빵(A) 체인을 다시 쓴다
    },
}


def spent(village):
    if not os.path.exists(LEDGER):
        return 0.0
    with open(LEDGER, encoding="utf-8") as f:
        return sum(r["usd"] for r in map(json.loads, f) if r["village"] == village)


def cost_of(usage):
    d = getattr(usage, "input_tokens_details", None)
    img = getattr(d, "image_tokens", 0) or 0
    txt = getattr(d, "text_tokens", None)
    txt = (usage.input_tokens - img) if txt is None else txt
    return (img * PRICE["image_in"] + txt * PRICE["text_in"] + usage.output_tokens * PRICE["out"]) / 1e6, img, txt, usage.output_tokens


def key_blue(im):
    """파란 배경을 투명으로, 가장자리 파란 번짐은 줄인다. 가장 큰 덩어리 둘레만 남긴다."""
    from PIL import Image, ImageChops
    r, g, b = im.convert("RGB").split()
    blue = ImageChops.subtract(b, ImageChops.lighter(r, g))
    alpha = blue.point(lambda v: 255 - max(0, min(255, int((v - 40) * 255 / 110))))
    b = ImageChops.subtract(b, blue)  # 파랑이 다른 색보다 튀는 만큼 뺀다
    out = Image.merge("RGBA", (r, g, b, alpha))
    out.putalpha(out.getchannel("A").point(lambda v: 0 if v < 24 else v))
    return out


def fit(im, box, canvas, bottom=None):
    from PIL import Image
    im = im.crop(im.getchannel("A").getbbox())
    k = min(box[0] / im.width, box[1] / im.height)
    im = im.resize((max(1, round(im.width * k)), max(1, round(im.height * k))), Image.LANCZOS)
    out = Image.new("RGBA", canvas, (0, 0, 0, 0))
    y = (canvas[1] - im.height) // 2 if bottom is None else bottom - im.height
    out.alpha_composite(im, ((canvas[0] - im.width) // 2, y))
    return out


def jobs_of(village):
    v = VILLAGES[village]
    out = []
    for nid, name, desc in v["chars"]:
        base = os.path.join(CHARS, f"{nid}_{name}_기본.png")
        refs = [os.path.join(CHARS, "N05_사과할멈_기본.png"), os.path.join(CHARS, "N01_보리_기본.png")]
        out.append(dict(id=f"{nid}_기본", group=nid, path=base, refs=refs, prompt=CHAR_STYLE + desc + ".", quality="medium", kind="char"))
        out.append(dict(id=f"{nid}_웃음", group=nid, path=base.replace("_기본", "_웃음"), refs=[os.path.join(LOG, f"{nid}_기본_raw.png")], prompt=SMILE, quality="medium", kind="char"))
    for key, desc in v["icons"]:
        refs = [os.path.join(ITEMS, "gen_A_밀바구니.png"), os.path.join(ITEMS, "item_A6_케이크.png")]
        out.append(dict(id=key, group=key, path=os.path.join(ITEMS, key + ".png"), refs=refs, prompt=ICON_STYLE + desc + ".", quality="high", kind="icon"))
    return out


def export(job, raw):
    from PIL import Image
    im = key_blue(Image.open(raw))
    im = fit(im, (440, 454), (512, 512), bottom=487) if job["kind"] == "char" else fit(im, (416, 416), (512, 512))
    im.save(job["path"], optimize=True)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("village")
    ap.add_argument("only", nargs="*")
    ap.add_argument("--run", action="store_true")
    ap.add_argument("--redo", action="store_true")
    ap.add_argument("--export", action="store_true", help="이미 받은 원본으로 다시 자르기만 (호출 0)")
    ap.add_argument("--cap", type=float, default=0.0)
    a = ap.parse_args()
    os.makedirs(LOG, exist_ok=True)
    jobs = [j for j in jobs_of(a.village) if not a.only or j["group"] in a.only or j["id"] in a.only]
    if a.export:
        for j in jobs:
            raw = os.path.join(LOG, j["id"] + "_raw.png")
            if os.path.exists(raw):
                export(j, raw)
                print("자르기", j["id"])
        return 0
    jobs = [j for j in jobs if a.redo or not os.path.exists(j["path"])]
    print(f"{a.village}: 그릴 그림 {len(jobs)}장, 지금까지 ${spent(a.village):.3f}")
    for j in jobs:
        print("  ", j["id"], j["quality"])
    if not a.run:
        print("미리보기만 했습니다 (호출 0).")
        return 0
    if not os.environ.get("OPENAI_API_KEY"):
        print("환경 변수 OPENAI_API_KEY 가 없습니다.")
        return 1
    from openai import OpenAI
    client = OpenAI()
    for j in jobs:
        used = spent(a.village)
        if used + MAX_ONE[j["quality"]] > a.cap:
            print(f"멈춤: ${used:.3f} 사용, 다음 장이 상한 ${a.cap} 을 넘을 수 있습니다.")
            return 2
        t0 = time.time()
        files = [open(p, "rb") for p in j["refs"]]
        try:
            r = client.images.edit(model=MODEL, image=files, prompt=j["prompt"], size="1024x1024", quality=j["quality"])
        finally:
            for f in files:
                f.close()
        usd, img, txt, out = cost_of(r.usage)
        with open(LEDGER, "a", encoding="utf-8") as f:
            f.write(json.dumps(dict(time=time.strftime("%Y-%m-%d %H:%M:%S"), village=a.village, id=j["id"], quality=j["quality"], image_in=img, text_in=txt, out=out,
                                    usd=round(usd, 5), sec=round(time.time() - t0, 1)), ensure_ascii=False) + "\n")
        raw = os.path.join(LOG, j["id"] + "_raw.png")
        with open(raw, "wb") as f:
            f.write(base64.b64decode(r.data[0].b64_json))  # 원본 보관 (자르기를 고쳐도 다시 돈 쓰지 않게)
        export(j, raw)
        print(f"  {j['id']}: ${usd:.4f} ({time.time() - t0:.0f}초)", flush=True)
    print(f"끝. {a.village} 합계 ${spent(a.village):.3f}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
