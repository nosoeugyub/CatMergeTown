"""앱 아이콘(적응형 앞·뒤 / 네모 / 스토어)과 로딩 로고 "모카의 섬마을" 을 우리 그림·폰트로 만든다 (무료, Pillow 필요).
사용: python app_icon_logo_1214.py <나오는 폴더>"""
import math, os, sys
from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..', 'Assets', 'CatMergeTown', 'Art'))
OUT = sys.argv[1]
os.makedirs(OUT, exist_ok=True)
MINT, MINT2 = (120, 205, 190), (142, 218, 203)
BROWN = (84, 46, 24)


def rays(n, cy=.56):
    s = n * 2
    im = Image.new('RGBA', (s, s), MINT + (255,))
    d = ImageDraw.Draw(im)
    cx, y = s / 2, s * cy
    for k in range(0, 24, 2):
        a, b = math.radians(15 * k), math.radians(15 * (k + 1))
        d.polygon([(cx, y), (cx + 2 * s * math.cos(a), y + 2 * s * math.sin(a)), (cx + 2 * s * math.cos(b), y + 2 * s * math.sin(b))], fill=MINT2 + (255,))
    return im.resize((n, n), Image.LANCZOS)


def moka(canvas, width, left, top):
    """얼굴·앞발·목도리. 아래쪽은 캔버스 밖까지 이어지게 몸통을 넉넉히 남긴다."""
    src = Image.open(os.path.join(ROOT, 'Characters', 'PC01_모카_웃음.png')).convert('RGBA').crop((120, 25, 345, 330))
    im = src.resize((width, round(src.height * width / src.width)), Image.LANCZOS).filter(ImageFilter.UnsharpMask(3, 100, 2))
    layer = Image.new('RGBA', (canvas, canvas), (0, 0, 0, 0))
    a = Image.new('L', (canvas, canvas), 0)
    a.paste(im.getchannel('A'), (left + canvas // 120, top + canvas // 60))
    sh = Image.new('RGBA', (canvas, canvas), (60, 40, 20, 255))
    sh.putalpha(a.filter(ImageFilter.GaussianBlur(canvas / 70)).point(lambda v: int(v * .35)))
    layer.alpha_composite(sh)
    t = Image.new('RGBA', (canvas, canvas), (0, 0, 0, 0))
    t.paste(im, (left, top))
    layer.alpha_composite(t)
    return layer


def icons():
    n = 1024
    full = rays(n)
    full.alpha_composite(moka(n, 900, 70, 90))
    full.resize((512, 512), Image.LANCZOS).save(os.path.join(OUT, 'app_icon_512.png'))
    # 적응형: 108dp 중 가운데 72dp 만 보이고, 원 모양이면 지름 66dp 안이 안전
    n = 864
    rays(n, .54).resize((432, 432), Image.LANCZOS).save(os.path.join(OUT, 'app_icon_back.png'))
    moka(n, 470, 190, 225).resize((432, 432), Image.LANCZOS).save(os.path.join(OUT, 'app_icon_fore.png'))


def logo():
    k = 2  # 크게 그려 줄인다
    w, h = 1024 * k, 640 * k
    font_path = os.path.join(ROOT, 'Fonts', 'NotoSansCJKkr-Bold.otf')
    mask = Image.new('L', (w, h), 0)
    d = ImageDraw.Draw(mask)

    def line(text, size, cy, gap, waves):
        f = ImageFont.truetype(font_path, size * k)
        boxes = [f.getbbox(c) for c in text]
        widths = [b[2] - b[0] for b in boxes]
        x = (w - sum(widths) - gap * k * (len(text) - 1)) / 2
        spots = []
        for c, b, cw, dy in zip(text, boxes, widths, waves):
            y = cy * k - (b[1] + b[3]) / 2 + dy * k
            s = (1 if c == '을' else 4 if c == '섬' else 7) * k  # 받침이 뭉개지지 않게
            d.text((x - b[0], y), c, font=f, fill=255, stroke_width=s, stroke_fill=255)
            spots.append((x, y + b[1], cw))
            x += cw + gap * k
        return spots

    top = line('모카의', 215, 205, 30, (6, -8, 6))
    line('섬마을', 235, 460, 30, (-4, 8, -4))
    # '모' 위 고양이 귀
    x, y, cw = top[0]
    for sx in (0.16, 0.84):
        c = x + cw * sx
        tilt = -14 * k if sx < .5 else 14 * k
        d.polygon([(c - 38 * k, y + 14 * k), (c + 38 * k, y + 14 * k), (c + tilt, y - 56 * k)], fill=255)
    mask = mask.filter(ImageFilter.GaussianBlur(2 * k)).point(lambda v: 255 if v > 128 else 0).filter(ImageFilter.GaussianBlur(k))

    def grow(m, r):
        return m.filter(ImageFilter.GaussianBlur(r * k)).point(lambda v: 255 if v > 10 else 0).filter(ImageFilter.GaussianBlur(1.2 * k))

    out = Image.new('RGBA', (w, h), (0, 0, 0, 0))

    def flat(color, m):
        im = Image.new('RGBA', (w, h), color + (255,))
        im.putalpha(m)
        return im

    brown = grow(mask, 10)
    cream = grow(brown, 5)
    shadow = flat((70, 40, 20), ImageChops.offset(cream, 0, 9 * k).filter(ImageFilter.GaussianBlur(5 * k)).point(lambda v: int(v * .35)))
    out.alpha_composite(shadow)
    out.alpha_composite(flat((255, 246, 222), cream))
    out.alpha_composite(flat(BROWN, brown))
    grad = Image.new('RGBA', (w, h))
    gd = ImageDraw.Draw(grad)
    for yy in range(h):
        t = (yy / k - 90) / 250 if yy / k < 335 else (yy / k - 335) / 250
        t = min(1, max(0, t))
        gd.line([(0, yy), (w, yy)], fill=(255, int(214 - 62 * t), int(104 - 56 * t), 255))
    grad.putalpha(mask)
    out.alpha_composite(grad)
    # 위쪽 밝은 테·아래쪽 구운 색
    hi = ImageChops.subtract(mask, ImageChops.offset(mask, 0, 7 * k)).filter(ImageFilter.GaussianBlur(1.5 * k)).point(lambda v: int(v * .75))
    lo = ImageChops.subtract(mask, ImageChops.offset(mask, 0, -8 * k)).filter(ImageFilter.GaussianBlur(1.5 * k)).point(lambda v: int(v * .6))
    out.alpha_composite(flat((214, 112, 34), ImageChops.multiply(lo, mask)))
    out.alpha_composite(flat((255, 247, 205), ImageChops.multiply(hi, mask)))
    for sx in (0.16, 0.84):  # 귀 안쪽 분홍
        c = x + cw * sx
        tilt = -10 * k if sx < .5 else 10 * k
        ImageDraw.Draw(out).polygon([(c - 17 * k, y + 3 * k), (c + 17 * k, y + 3 * k), (c + tilt, y - 31 * k)], fill=(245, 150, 140, 255))
    out.resize((1024, 640), Image.LANCZOS).save(os.path.join(OUT, 'loading_logo.png'))


icons()
logo()
