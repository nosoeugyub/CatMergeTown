# 보드 화면 위쪽 배경 시안 (A27) — 마을 화면(village01_iso)과 같은 부품·크레용 재질·카메라 각도로 1080x2400 한 장.
# 물건 자리는 화면 픽셀(왼쪽 위 0,0 / 1080x2400 기준)로 적는다. vi.W 를 픽셀 → 땅 좌표로 바꿔 끼워 vi 의 부품을 그대로 쓴다.
# 비워 둘 곳: HUD y 130~220, 원판 섬 x 290~790 y 380~760, 손님·주문 y 780~1110, 보드 y 1110~2208 (그림이 안 보임)
# 실행: blender -b --factory-startup --python Tools/Blender/board_bg_iso.py -- <out_dir> [A B C D ...]
#   A 마을 광장, B 바다 위 섬, C 빵집 앞 항구, D 원판 섬 3단계 (크레용)
import bpy
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import village01_iso as vi  # noqa: E402
import island_iso as ii  # noqa: E402
import village02_iso as v2  # noqa: E402
from mathutils import Vector  # noqa: E402

ic, v1 = vi.ic, vi.v1
WHICH = vi.ARGV[1:] or ["A", "B", "C", "D"]
RX, RY = 1080, 2400
PPU = 105.0                                   # 월드 1 = 105px (마을 화면 약 120px 보다 조금 멀리)
COS = math.cos(math.radians(58))              # 바닥 깊이가 화면에서 줄어드는 비율


def PX(sx, sy):
    a, b = (sx - RX / 2) / PPU, (RY / 2 - sy) / (PPU * COS)
    return 0.70711 * (a - b), 0.70711 * (a + b)


vi.W = PX
vi.K = 1.0 / PPU / 1.2                        # ribbon 폭도 픽셀로


def wavy(y0, amp=10, seed=0.0, x0=-80, x1=1160, n=60, slope=0.0):
    return [(x, y0 + slope * (x - 540) + amp * math.sin(x / 130.0 + seed) + amp * 0.5 * math.sin(x / 57.0 + seed * 2))
            for x in (x0 + (x1 - x0) * i / n for i in range(n + 1))]


def band(name, top, bottom, z, color):
    vi.plan_poly(name, top + bottom[::-1], z, 0.03, color)


def grass():
    vi.plan_poly("GroundGrass", [(-120, -160), (1200, -160), (1200, 2560), (-120, 2560)], 0.0, 0.1, "grass")


def flowers(rng, name, sx, sy, n=7, spread=34):
    col = rng.choice(["flower_pink", "flower_yellow", "flower_white"])
    for k in range(n):
        p = vi.WV(sx + rng.uniform(-spread, spread), sy + rng.uniform(-spread, spread) * 0.6)
        vi.ball(f"{name}Lf{k}", (p.x, p.y, 0.05), 0.07, "leaf", outline=0.0, sub=1)
        vi.ball(f"{name}Fl{k}", (p.x, p.y, 0.14), 0.07, col, outline=0.005, sub=1)


def pot(name, sx, sy, rng):
    p = vi.WV(sx, sy)
    vi.cyl(name, (p.x, p.y, 0.2), 0.2, 0.4, "pot", verts=14, outline=0.01)
    vi.ball(f"{name}Leaf", (p.x, p.y, 0.5), 0.26, "leaf", outline=0.01)
    for k in range(4):
        vi.ball(f"{name}Fl{k}", (p.x + rng.uniform(-.15, .15), p.y + rng.uniform(-.15, .15), 0.72), 0.06,
                rng.choice(["flower_pink", "flower_yellow", "flower_white"]), outline=0.004, sub=1)


def stones(rng, cx, cy, rx, ry, n):
    for i in range(n):
        a, r = rng.uniform(0, math.tau), math.sqrt(rng.uniform(0.02, 0.9))
        p = vi.WV(cx + math.cos(a) * rx * r, cy + math.sin(a) * ry * r)
        vi.box(f"Stone{i}", (p.x, p.y, 0.052), (rng.uniform(0.2, 0.34), rng.uniform(0.15, 0.24), 0.02),
               rng.choice(["path", "stone"]), rot=(0, 0, rng.uniform(0, 1)), outline=0.0)


def bakery(sx, sy, s, rng):
    vi.BAKERY_SIZE = s
    vi.home_bakery("Bakery", PX(sx, sy), s, rng)
    c = vi.WV(sx, sy)
    k_, fy = s / 1.9, c.y - 1.1 * s / 2
    for i in range(7):
        vi.box(f"Awn{i}", (c.x + (-0.8 + i * 0.27) * k_, fy - 0.3 * k_, 1.4 * k_), (0.28 * k_, 0.62 * k_, 0.05),
               "awning_red" if i % 2 == 0 else "awning_white", rot=(math.radians(-25), 0, 0), outline=0.01)
    vi.box("BakSign", (c.x, fy - 0.06, 1.9 * k_), (1.0 * k_, 0.06, 0.32 * k_), "wood_light", outline=0.012)
    vi.ball("BakSignBread", (c.x, fy - 0.1, 1.9 * k_), 0.11 * k_, "bread", scale=(1.6, 1, 0.7), outline=0.006, sub=1)


def lighthouse(sx, sy, k=1.0):
    p = vi.WV(sx, sy)
    vi.cyl("LightBase", (p.x, p.y, 0.3 * k), 0.75 * k, 0.5 * k, "stone", verts=20, outline=0.015)
    vi.cone("LightTower", (p.x, p.y, 1.9 * k), 0.55 * k, 0.38 * k, 2.8 * k, "flower_white", verts=20, outline=0.016)
    for i, z in enumerate((1.0, 2.0, 2.9)):
        vi.cyl(f"LightStripe{i}", (p.x, p.y, z * k), (0.555 - i * 0.055) * k, 0.3 * k, "flag1", verts=20, outline=0.0)
    vi.cyl("LightRoom", (p.x, p.y, 3.55 * k), 0.42 * k, 0.5 * k, "glass", verts=16, outline=0.012)
    vi.cone("LightCap", (p.x, p.y, 4.0 * k), 0.52 * k, 0.0, 0.5 * k, "flag1", verts=16, outline=0.012)


def rowboat(name, sx, sy, color, turn=0.0, sail=False):
    p, rot = vi.WV(sx, sy), vi.SCREEN_ROT + math.radians(90) + turn
    vi.box(f"{name}Hull", (p.x, p.y, 0.22), (1.5, 0.62, 0.34), color, rot=(0, 0, rot), outline=0.016, bevel=0.1)
    vi.box(f"{name}Rim", (p.x, p.y, 0.42), (1.55, 0.68, 0.06), "wood_light", rot=(0, 0, rot), outline=0.01, bevel=0.02)
    vi.box(f"{name}In", (p.x, p.y, 0.46), (1.3, 0.46, 0.03), "wood_dark", rot=(0, 0, rot), outline=0.0)
    if sail:
        vi.cyl(f"{name}Mast", (p.x, p.y, 1.3), 0.04, 1.9, "wood_dark", verts=8, outline=0.008)
        ic._prism(f"{name}Sail", [(0.08, 0.7), (0.95, 0.75), (0.08, 2.15)], 0.03, "sail", (p.x, p.y, 0), rot - math.radians(90), outline=0.012)
        vi.box(f"{name}Flag", (p.x, p.y, 2.3), (0.3, 0.02, 0.16), "flag1", rot=(0, 0, rot), outline=0.006)
    else:
        for k in (-1, 1):
            q = p + Vector((math.cos(rot), math.sin(rot), 0)) * 0.35 * k
            vi.box(f"{name}Seat{k}", (q.x, q.y, 0.48), (0.16, 0.6, 0.05), "wood_light", rot=(0, 0, rot), outline=0.006)


def dock(name, x0, y0, x1, y1, w=1.1):
    a, b = vi.WV(x0, y0), vi.WV(x1, y1)
    d = b - a
    n, ang = max(3, int(d.length / 0.3)), math.atan2(d.y, d.x)
    side = Vector((-math.sin(ang), math.cos(ang), 0))
    for i in range(n + 1):
        p = a.lerp(b, i / n)
        vi.box(f"{name}Pl{i}", (p.x, p.y, 0.3), (0.26, w, 0.07), "wood_light", rot=(0, 0, ang), outline=0.01)
    for i in range(0, n + 1, 4):
        for s in (-1, 1):
            q = a.lerp(b, i / n) + side * (w / 2 + 0.05) * s
            vi.cyl(f"{name}Post{i}{s}", (q.x, q.y, 0.3), 0.09, 0.8, "wood", verts=10, outline=0.01)


def greenery(rng, trees, bushes, beds):
    for i, (x, y, s) in enumerate(trees):
        vi.tree(f"T{i}", x, y, s=s, kind=0)
    for i, (x, y, s) in enumerate(bushes):
        vi.bush(f"B{i}", x, y, s=s, rng=rng)
    for i, (x, y) in enumerate(beds):
        flowers(rng, f"Bed{i}", x, y)


def bottom_strip(rng):
    """보드 아래 좁은 띠 (y 2208~2400): 풀밭 + 덤불·꽃. 양 끝은 버튼이 덮는다."""
    for i, (x, y, s) in enumerate([(215, 2335, 1.3), (320, 2385, 1.5), (430, 2400, 1.2), (690, 2395, 1.3), (790, 2350, 1.5), (880, 2395, 1.4), (60, 2400, 1.6), (1030, 2400, 1.6)]):
        vi.bush(f"Low{i}", x, y, s=s, rng=rng)
    for i, (x, y) in enumerate([(380, 2270), (560, 2300), (660, 2255), (520, 2370)]):
        flowers(rng, f"LowBed{i}", x, y)


def scene_a(rng):
    grass()
    vi.ribbon("Road", [(-60, 560), (300, 600)], 120, 0.02, "path")
    vi.ribbon("Road2", [(780, 600), (1140, 540)], 120, 0.02, "path")
    vi.ribbon("RoadUp", [(540, 560), (520, 330), (610, 150), (560, -60)], 84, 0.02, "path")
    vi.plan_poly("Plaza", vi.blob(540, 720, 500, 350, n=64, wob=0.02, seed=8), 0.04, 0.02, "cobble")
    stones(rng, 540, 720, 470, 320, 210)
    bakery(165, 400, 1.9, rng)
    vi.home_moka("HMoka", PX(930, 400), 1.6, rng)
    vi.home_hall("HHall", PX(800, 120), 1.35, rng)
    for i, (x, y) in enumerate([(70, 830), (1010, 830), (300, 455), (790, 440)]):
        vi.lamp(f"Lamp{i}", x, y)
    for i, (x, y) in enumerate([(60, 640), (1020, 640), (130, 930), (950, 930)]):
        pot(f"Pot{i}", x, y, rng)
    greenery(rng, [(330, 190, 1.2), (90, 120, 1.25), (220, 60, 1.0), (430, 70, 1.05), (690, 60, 0.9), (1010, 130, 1.25), (400, 330, 0.9), (690, 330, 0.95)],
             [(470, 180, 1.0), (640, 250, 1.1), (330, 300, 0.9), (30, 250, 1.2), (740, 260, 0.9), (1050, 260, 1.0), (40, 1040, 1.4), (1040, 1040, 1.4)],
             [(450, 260), (590, 60), (900, 230), (260, 250), (120, 1060), (960, 1060)])


def scene_b(rng):
    grass()
    far, near = wavy(300, 12, 0.6), wavy(800, 12, 2.1)
    band("FarBeach", wavy(262, 10, 0.2), [(x, y + 30) for x, y in far], 0.03, "beach")
    band("NearBeach", [(x, y - 30) for x, y in near], wavy(1010, 14, 1.0), 0.03, "beach")
    band("Foam", far, near, 0.05, "sea_light")
    band("Sea", [(x, y + 22) for x, y in far], [(x, y - 24) for x, y in near], 0.07, "sea")
    vi.home_hall("HHall", PX(160, 190), 1.5, rng)
    vi.home_moka("HMoka", PX(420, 130), 1.3, rng)
    vi.home_carp("HCarp", PX(900, 180), 1.5, rng)
    lighthouse(120, 600, 0.95)
    vi.plan_poly("Rock", vi.blob(120, 602, 105, 50, n=20, wob=0.06, seed=5), 0.12, 0.2, "stone", outline=0.015)
    rowboat("Sail", 920, 480, "boat", 0.2, sail=True)
    rowboat("Row", 900, 640, "blue_roof", -0.25)
    dock("Dock", 985, 890, 985, 770)
    greenery(rng, [(290, 90, 1.1), (560, 110, 1.1), (680, 70, 1.2), (760, 170, 0.95), (1030, 70, 1.2), (40, 60, 1.1)],
             [(300, 230, 0.9), (560, 215, 1.0), (680, 225, 1.1), (1040, 240, 0.9), (40, 1060, 1.4), (1040, 1060, 1.4)],
             [(620, 170), (480, 40), (800, 60), (230, 1070), (860, 1070)])
    for i, (x, y) in enumerate([(70, 880), (330, 850)]):
        pot(f"Pot{i}", x, y, rng)


def scene_c(rng):
    grass()
    shore = wavy(0, 12, 0.4, slope=0.0)
    edge = [(470, -160), (500, 60), (560, 220), (640, 340), (740, 450), (860, 560), (980, 650), (1200, 760)]
    e = ii.smooth(edge) if hasattr(ii, "smooth") else edge
    vi.plan_poly("Beach", [(x - 95, y + 55) for x, y in e] + [(1200, 1000), (1200, -160)], 0.03, 0.03, "beach")
    vi.plan_poly("Foam", e + [(1200, -160)], 0.05, 0.03, "sea_light")
    vi.plan_poly("Sea", [(x + 24, y - 14) for x, y in e] + [(1200, -160)], 0.07, 0.03, "sea")
    vi.plan_poly("Plaza", vi.blob(500, 800, 620, 280, n=64, wob=0.03, seed=8), 0.06, 0.02, "cobble")
    stones(rng, 500, 800, 580, 250, 230)
    bakery(175, 500, 2.3, rng)
    vi.home_hall("HHall", PX(190, 170), 1.5, rng)
    lighthouse(985, 265, 0.8)
    vi.plan_poly("Rock", vi.blob(985, 268, 95, 46, n=20, wob=0.06, seed=5), 0.12, 0.2, "stone", outline=0.015)
    rowboat("Sail", 690, 250, "boat", 0.2, sail=True)
    rowboat("Row", 900, 470, "blue_roof", 0.5)
    for i, (x, y) in enumerate([(945, 850), (1010, 890)]):
        vi.barrel(f"Barrel{i}", x, y)
    vi.lamp("Lamp0", 860, 790)
    vi.lamp("Lamp1", 60, 830)
    for i, (x, y) in enumerate([(130, 800), (1030, 800)]):
        pot(f"Pot{i}", x, y, rng)
    greenery(rng, [(60, 60, 1.2), (330, 50, 1.1), (410, 180, 0.95), (30, 260, 1.1)], [(370, 270, 1.0), (330, 190, 0.8), (40, 1060, 1.4), (1040, 1070, 1.4)],
             [(440, 90), (300, 310), (880, 1080), (180, 1080)])


# ───────── 2차 시안 (12-12 피드백: 섬 안에 또 물·다리 → 말이 안 된다) ─────────
# 배치 규칙: ① 한 장소·한 축척 (미니어처 원판 없음) ② 길은 문에서 시작해 광장으로 이어진다 ③ 물은 한쪽에만, 부두는 물가에서 직각
#           ④ 배는 부두·안벽에 나란히 묶인다 ⑤ 소품은 쓰이는 자리에 (화분=문 옆, 통·상자=부두 앞, 가로등=길가)

def bakery_state(sx, sy, s, st, rng):
    if st:
        bakery(sx, sy, s, rng)
        return
    vi.ruin_bakery("BakeryOld", PX(sx, sy), s, rng)
    c = vi.WV(sx, sy)
    fy = c.y - 1.1 * s / 2
    vi.box("BakTape", (c.x, fy - 0.8, 0.45), (2.4, 0.04, 0.06), "tape", rot=(0, 0, 0.1), outline=0.0)
    vi.cone("BakCone", (c.x + 1.2, fy - 0.7, 0.35), 0.16, 0.02, 0.45, "cone_orange", verts=10, outline=0.008)


def neighbors(st, spots):
    for key, (sx, sy, size) in spots.items():
        pk, _, roof = vi.HOUSE[key]
        vi.HOUSE[key] = (pk, size, roof)
        vi.P[pk] = (sx, sy)
        vi.neighbor(key, st)


def door_px(sx, sy, s, out=0.12):
    """집 문 앞의 픽셀 자리 (문은 화면 왼쪽 아래를 본다)."""
    lx, ly = -0.12 * s, -(1.1 * s / 2 + out * s)
    return sx + (lx + ly) * 0.70711 * PPU, sy + (lx - ly) * 0.70711 * PPU * COS


def street(name="Street"):
    """손님이 서는 돌길: 화면을 가로지른다."""
    vi.plan_poly(name, wavy(735, 9, 0.5) + wavy(985, 9, 1.7)[::-1], 0.04, 0.02, "cobble")
    rng = random.Random(5)
    for i in range(170):
        p = vi.WV(rng.uniform(-20, 1100), rng.uniform(755, 965))
        vi.box(f"StreetStone{i}", (p.x, p.y, 0.052), (rng.uniform(0.2, 0.34), rng.uniform(0.15, 0.24), 0.02),
               rng.choice(["path", "stone"]), rot=(0, 0, rng.uniform(0, 1)), outline=0.0)


def scene_e(rng, st):
    """실제 마을 그대로: 섬 홈의 빵집 + 양옆 이웃집 + 문 앞 길 → 손님이 서는 광장 길."""
    grass()
    street()
    dx, dy = door_px(560, 520, 2.15)
    vi.ribbon("PathB", [(dx, dy), (dx + 10, 690), (dx + 40, 780)], 92, 0.035, "cobble")
    for k, (x, y, s) in enumerate([(165, 330, 1.45), (950, 330, 1.45)]):
        hx, hy = door_px(x, y, s)
        vi.ribbon(f"PathN{k}", [(hx, hy), (hx + (20 if k else 30), 600), (hx + (10 if k else 60), 780)], 56, 0.033, "path")
    bakery_state(560, 520, 2.15, st, rng)
    neighbors(st, {"BgHouse1": (165, 330, 1.45), "BgHouse2": (950, 330, 1.45)})
    for i, (x, y) in enumerate([(60, 752), (1020, 752)]):
        vi.lamp(f"Lamp{i}", x, y)
    greenery(rng, [(350, 190, 1.15), (740, 190, 1.2), (545, 120, 1.1), (30, 120, 1.2), (1060, 110, 1.2), (260, 60, 1.0), (850, 50, 1.0), (1040, 600, 1.0)],
             [(745, 640, 0.9), (665, 665, 0.75), (190, 560, 0.9), (30, 640, 1.1), (40, 1060, 1.4), (1040, 1060, 1.4)],
             [(760, 700), (960, 680), (215, 690), (120, 1050), (950, 1050), (420, 280), (700, 290)])


def scene_f(rng, st):
    """항구 거리: 왼쪽 빵집 앞길, 오른쪽 위로 곧은 안벽 + 직각 부두 + 나란히 묶인 배, 창고는 부두 앞."""
    grass()
    q0, q1, m = (-200, -87), (1240, 676), 0.53
    up = lambda p, d: (p[0] + d, p[1] - d * m)          # 물 쪽 (월드 +y)
    vi.plan_poly("Sea", [q0, q1, (1240, -260), (-200, -260)], 0.02, 0.03, "sea")
    vi.plan_poly("Foam", [q0, q1, up(q1, 46), up(q0, 46)], 0.04, 0.02, "sea_light")
    vi.plan_poly("Promenade", [up(q0, -78), up(q1, -78), q1, q0], 0.05, 0.03, "cobble")
    vi.plan_poly("Curb", [up(q0, -12), up(q1, -12), up(q1, 6), up(q0, 6)], 0.2, 0.2, "stone", outline=0.012)
    quay = lambda x: 40 + (x - 40) * m
    street()
    dx, dy = door_px(330, 560, 2.1)
    vi.ribbon("PathB", [(dx, dy), (dx + 30, 700), (dx + 70, 790)], 92, 0.035, "cobble")
    vi.ribbon("PathQ", [(665, quay(665) + 70), (645, 640), (610, 780)], 84, 0.035, "cobble")
    vi.ribbon("PathW", [(892, 668), (862, 725), (835, 800)], 88, 0.034, "cobble")  # 창고 문 앞
    bakery_state(330, 560, 2.1, st, rng)
    neighbors(st, {"BgHouse1": (70, 330, 1.35)})
    dock("Dock", 660, quay(660) - 6, 660 + 190, quay(660) - 6 - 190 * m, w=1.0)
    ang = math.radians(90) - (vi.SCREEN_ROT + math.radians(90))
    rowboat("Row", 660 + 185, quay(660) - 2, "blue_roof", ang)  # 부두에 나란히. 돛단배는 섬 홈에서 따로 고치는 과제(boat)라 그리지 않는다
    wx, wy = PX(945, 665)
    vi.box("WareWall", (wx, wy, 0.75), (2.0, 1.4, 1.2), "wood_light", outline=0.02, bevel=0.03)
    ic._prism("WareGable", [(-0.75, 1.35), (0.75, 1.35), (0, 2.1)], 2.0, "wood_light", (wx, wy, 0), 0.0, outline=0.015)
    for sgn in (-1, 1):
        vi.box(f"WareRoof{sgn}", (wx, wy + sgn * 0.45, 1.75), (2.25, 1.15, 0.08), "barn", rot=(-sgn * 0.78, 0, 0), outline=0.015)
    vi.box("WareDoor", (wx - 0.1, wy - 0.72, 0.6), (0.9, 0.05, 0.95), "wood_dark", outline=0.01)
    for i, (x, y) in enumerate([(735, 446), (765, 462)]):
        vi.barrel(f"Barrel{i}", x, y)
    vi.crate("Crate0", 795, 500, s=0.9)
    vi.lamp("Lamp0", 725, 752)
    vi.lamp("Lamp1", 60, 755)
    greenery(rng, [(225, 245, 1.0), (30, 520, 0.95)], [(560, 610, 0.95), (520, 650, 0.8), (40, 1060, 1.4), (1040, 1060, 1.4)],
             [(520, 700), (1030, 745), (120, 1050), (950, 1050)])


# ───────── 마을 2 과수원 언덕 시안 (12-12) ─────────
# 섬 홈에서 따로 고치는 것(우물·주스 수레·허수아비 밭·그네 나무·헛간·다른 집)은 그리지 않는다. 첫 과제 사과 할멈 집(apple)만 두 모습.

def apple_tree(name, sx, sy, s, rng, z=0.0):
    p = vi.WV(sx, sy)
    vi.cyl(f"{name}Trunk", (p.x, p.y, z + 0.5 * s), 0.13 * s, 1.0 * s, "trunk", verts=10, outline=0.012)
    blobs = ((0, 0, 1.4, 0.7, "leaf"), (0.32, -0.32, 1.15, 0.46, "leaf_dark"))
    for k, (dx, dy, dz, rr, col) in enumerate(blobs):
        vi.ball(f"SL{name}{k}", (p.x + dx * s, p.y + dy * s, z + dz * s), rr * s, col, outline=0.02 if k == 0 else 0.016)
    for j, (u, w) in enumerate(((-0.62, 0.35), (-0.15, 0.62), (0.3, 0.25), (-0.4, -0.1), (0.62, 0.55), (0.2, -0.35))):
        # 화면 오른쪽 u, 화면 위쪽 w 로 벌려 카메라가 보는 잎 겉면에 붙인다
        d = Vector((0.6 + 0.70711 * u - 0.3 * w, -0.6 + 0.70711 * u + 0.3 * w, 0.45 + 0.75 * w)).normalized()
        if j in (2, 5):
            c, rr = Vector((p.x + 0.32 * s, p.y - 0.32 * s, z + 1.15 * s)), 0.46 * s
        else:
            c, rr = Vector((p.x, p.y, z + 1.4 * s)), 0.7 * s
        vi.ball(f"{name}Apple{j}", c + d * (rr + 0.02), 0.1 * s, "apple_red", outline=0.007, sub=2)


def apple_crate(name, sx, sy, rng, z=0.0, color="apple_red"):
    p = vi.WV(sx, sy)
    vi.box(name, (p.x, p.y, z + 0.19), (0.52, 0.42, 0.34), "wood", outline=0.014)
    for k in range(6):
        vi.ball(f"{name}A{k}", (p.x - 0.15 + 0.15 * (k % 3), p.y - 0.09 + 0.18 * (k // 3), z + 0.4), 0.09, color, outline=0.006, sub=1)


def ladder(name, sx, sy, z=0.0, h=1.5):
    """나무에 기댄 사다리 (앞으로 기운다)."""
    p = vi.WV(sx, sy)
    r = v2.Ruin(name, (p.x, p.y), 1.0, random.Random(1))
    up = Vector((-0.28, 0.28, h))
    side = Vector((0.15, 0.15, 0))
    for sg in (-1, 1):
        a = Vector((p.x, p.y, z)) + side * sg
        m, d = a + up / 2, up.normalized()
        o = vi.cyl(f"{name}R{sg}", (0, 0, 0), 0.04, up.length, "wood_light", verts=8, outline=0.008)
        o.matrix_world = __import__("mathutils").Matrix.Translation(m) @ Vector((0, 0, 1)).rotation_difference(d).to_matrix().to_4x4()
    for k in range(5):
        c = Vector((p.x, p.y, z)) + up * (0.14 + k * 0.18)
        vi.box(f"{name}S{k}", tuple(c), (0.44, 0.05, 0.05), "wood_light", rot=(0, 0, math.radians(45)), outline=0.006)


def dirt_street(name="Street"):
    vi.plan_poly(name, wavy(735, 9, 0.5) + wavy(985, 9, 1.7)[::-1], 0.04, 0.02, "path")
    rng = random.Random(5)
    for i in range(46):
        p = vi.WV(rng.uniform(-20, 1100), rng.uniform(760, 960))
        vi.ball(f"Pebble{i}", (p.x, p.y, 0.05), rng.uniform(0.05, 0.1), rng.choice(["stone", "cobble"]), scale=(1.2, 1, 0.5), outline=0.005, sub=1)


def apple_house(sx, sy, s, st, rng):
    (v2.home_apple if st else v2.ruin_apple)(PX(sx, sy), s, rng)
    if not st:                                  # 산사태: 집 뒤 언덕에서 흘러내린 진흙과 바위 (길은 막지 않는다)
        r = v2.Ruin("Slide", PX(sx, sy), s, random.Random(4))
        v2.mound(r, -0.1, 0.95, 0.5, 0.5, 6)
        v2.mound(r, 0.75, 0.55, 0.36, 0.45, 5)
        for lx, ly, rr in ((0.95, 0.2, 0.15), (-0.75, 0.75, 0.17), (0.45, 1.15, 0.14)):
            v2.boulder(r, lx, ly, -0.1, rr)


def scene_g(rng, st):
    """과수원 앞길: 왼쪽 사과 할멈 집, 오른쪽 울타리 친 과수원(줄 맞춘 사과나무). 문·울타리 문에서 큰길로 길이 이어진다."""
    grass()
    dirt_street()
    hx, hy, s = 300, 545, 2.05
    dx, dy = door_px(hx, hy, s)
    vi.ribbon("PathH", [(dx, dy), (dx + 30, 690), (dx + 70, 790)], 88, 0.035, "path")
    apple_house(hx, hy, s, st, rng)
    # 과수원: 월드 x·y 축으로 줄을 맞춘다 (한 칸 = 화면 (±dx, dy))
    ox, oy, ux, uy = 800, 400, 122, 65          # 가운데, 한 칸
    at = lambda i, j: (ox + (i + j) * ux, oy + (i - j) * uy)
    corners = [at(-1.65, -1.6), at(1.6, -1.6), at(1.6, 1.6), at(-1.65, 1.6)]
    vi.plan_poly("OrchardGrass", corners, 0.03, 0.03, "grass")
    for j in (-1, 0, 1):                         # 나무 줄마다 흙 이랑
        a, b = at(-1.4, j), at(1.4, j)
        vi.ribbon(f"Row{j}", [a, b], 62, 0.035, "soil")
    for i in (-1, 0, 1):
        for j in (1, 0, -1):
            x, y = at(i, j)
            apple_tree(f"Or{i}{j}", x, y, rng.uniform(0.92, 1.0), rng)
    g0, g1 = at(0.15, -1.6), at(0.95, -1.6)     # 울타리 문 (앞쪽 왼 변)
    vi.fence_line("FenceA", [corners[3], corners[0], g0])
    vi.fence_line("FenceB", [g1, corners[1], corners[2]])
    for k, (x, y) in enumerate((g0, g1)):
        p = vi.WV(x, y)
        vi.box(f"GatePost{k}", (p.x, p.y, 0.6), (0.16, 0.16, 1.15), "wood", outline=0.012)
        vi.ball(f"GateApple{k}", (p.x, p.y, 1.26), 0.14, "apple_red", outline=0.01)
    gm = at(0.55, -1.6)
    vi.ribbon("PathG", [at(0.55, -1.2), (gm[0] - 40, gm[1] + 45), (gm[0] - 60, 790)], 82, 0.034, "path")
    apple_crate("Crate0", gm[0] + 62, gm[1] + 82, rng)
    apple_crate("Crate1", gm[0] + 112, gm[1] + 70, rng, color="flower_yellow")
    vi.lamp("Lamp0", 60, 755)
    for i, (x, y, k) in enumerate([(70, 300, 1.15), (215, 205, 1.05), (400, 215, 1.0), (40, 100, 1.2), (330, 70, 1.1), (560, 90, 1.1), (820, 70, 1.1), (1040, 110, 1.15)]):
        vi.tree(f"T{i}", x, y, s=k, kind=0)
    greenery(rng, [], ([(505, 640, 0.85)] if st else []) + [(55, 610, 0.95), (1020, 690, 0.9), (40, 1060, 1.4), (1040, 1060, 1.4)],
             [(470, 700), (960, 715), (120, 1050), (950, 1050), (90, 690)])


def scene_h(rng, st):
    """언덕 집: 큰길 → 집. 뒤로 돌담을 쌓은 계단식 과수원 두 단, 오른쪽 돌계단으로 올라간다."""
    grass()
    dirt_street()
    H1, H2 = 0.75, 1.5
    f1, f2 = wavy(455, 8, 0.3), wavy(285, 8, 1.4)
    vi.plan_poly("Terrace1", f1 + [(1200, -160), (-120, -160)], H1, H1 + 0.02, "grass", outline=0.0, side="stone")
    vi.plan_poly("Terrace2", f2 + [(1200, -160), (-120, -160)], H2, H2 - H1 + 0.02, "grass", outline=0.0, side="stone")
    rs = random.Random(9)
    for t, (f, z0) in enumerate(((455, 0.0), (285, H1))):   # 돌담: 화면 앞면에 돌을 박고 위에 갓돌
        for i in range(34):
            x = -20 + i * 34
            yy = f + (8 * math.sin(x / 130 + (0.3 if t == 0 else 1.4)) + 4 * math.sin(x / 57 + (0.6 if t == 0 else 2.8)))
            p = vi.WV(x, yy)
            for k in range(3):
                q = p + Vector((0.7071, 0.7071, 0)) * (0.16 if k % 2 else 0.0)
                vi.box(f"Wall{t}_{i}_{k}", (q.x, q.y, z0 + 0.14 + k * 0.23), (0.31, 0.14, 0.2), rs.choice(["stone", "boulder", "wall_stone"]),
                       rot=(0, 0, math.radians(45)), outline=0.009, bevel=0.03)
    hx, hy, s = 370, 585, 1.95
    dx, dy = door_px(hx, hy, s)
    vi.ribbon("PathH", [(dx, dy), (dx + 30, 710), (dx + 70, 790)], 88, 0.035, "path")
    apple_house(hx, hy, s, st, rng)
    # 돌계단: 화면 정면으로 올라간다
    stx = 790
    for k in range(4):                           # 단마다 어두운 앞면 + 밝은 디딤돌
        top = (k + 1) * H1 / 4
        p = vi.WV(stx, 538 - k * 24)
        vi.box(f"StairF{k}", (p.x, p.y, top / 2), (1.12, 0.42, top), "old_wall", rot=(0, 0, math.radians(45)), outline=0.0)
        vi.box(f"StairT{k}", (p.x, p.y, top), (1.22, 0.5, 0.07), "wall_stone", rot=(0, 0, math.radians(45)), outline=0.014)
    for sx in (stx - 74, stx + 74):              # 계단 옆 낮은 기둥돌
        p = vi.WV(sx, 520)
        vi.box(f"StairPost{sx}", (p.x, p.y, 0.3), (0.26, 0.26, 0.6), "stone", rot=(0, 0, math.radians(45)), outline=0.014, bevel=0.04)
    vi.ribbon("PathS", [(stx, 540), (stx - 10, 650), (stx - 40, 790)], 92, 0.034, "path")
    q0, q1 = (stx, 440), (stx + 10, 330)
    vi.ribbon("PathT", [q0, q1], 80, H1 + 0.015, "path")
    for i, x in enumerate((60, 205, 590, 955, 1075)):
        apple_tree(f"Ta{i}", x, 372 + (i % 2) * 10, 0.95, rng, z=H1)
    for i, x in enumerate((-10, 130, 270, 410, 550, 690, 830, 970, 1100)):
        apple_tree(f"Tb{i}", x, 215 + (i % 2) * 10, 0.9, rng, z=H2)
    ladder("Ladder", 985, 428, z=H1, h=1.3)
    apple_crate("Crate0", 890, 590, rng)
    apple_crate("Crate1", 945, 600, rng, color="flower_yellow")
    apple_crate("Crate2", 700, 412, rng, z=H1)
    vi.lamp("Lamp0", 60, 755)
    vi.lamp("Lamp1", 890, 755)
    greenery(rng, [], ([(600, 620, 0.9)] if st else []) + [(60, 590, 1.0), (1020, 640, 1.1), (40, 1060, 1.4), (1040, 1060, 1.4)],
             [(120, 680), (620, 690), (980, 700), (120, 1050), (950, 1050)])


def render_bg(key, fn):
    v1.reset()
    rng = random.Random(21)
    vi.use_collection("BG")
    fn(rng)
    bottom_strip(rng)
    ic.soften_greenery(random.Random(11))
    ic.crayonize()
    v1.camera_and_light()  # 마을·원판 섬과 같은 햇빛 (카메라는 바로 아래에서 바꾼다)
    cam = ic.ib.iw.camera(ortho=RY / PPU, res=(RX, RY), center=Vector((0, 0, 0)))
    ii.scene_setup(cam, RX, RY)
    ii.render(os.path.join(vi.OUT_DIR, f"bg_{key}.png"))


def render_diorama():
    """원판 섬 3단계: 모양·카메라는 그대로(자리 안 바뀜), 재질·외곽선만 크레용으로."""
    for st, name in enumerate(("0_파손", "1_중간40", "2_복구100")):
        v1.build(st)
        ic.soften_greenery(random.Random(11))
        keep, ic.OUTLINE_SCALE = ic.OUTLINE_SCALE, 1.5
        ic.crayonize()
        ic.OUTLINE_SCALE = keep
        ii.render(os.path.join(vi.OUT_DIR, f"ch1_v01_3d_{name}.png"), transparent=True)


os.makedirs(vi.OUT_DIR, exist_ok=True)
for key in WHICH:
    if key == "D":
        render_diorama()
    else:
        render_bg(key, {"A": scene_a, "B": scene_b, "C": scene_c,
                        "E0": lambda r: scene_e(r, 0), "E1": lambda r: scene_e(r, 1), "F0": lambda r: scene_f(r, 0), "F1": lambda r: scene_f(r, 1),
                        "G0": lambda r: scene_g(r, 0), "G1": lambda r: scene_g(r, 1), "H0": lambda r: scene_h(r, 0), "H1": lambda r: scene_h(r, 1)}[key])
