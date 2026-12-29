"""
섬 주민 걷기 8장 만들기 (12-29 개선). 원화(Art/Characters/Nxx_이름_기본.png)의 연속 변위로 양발을 번갈아 내딛게 하고,
몸은 걸음마다 오르내리며 팔·머리·꼬리를 같이 흔든다. 이미지 생성 없이 원화만 움직인다.

- 원화는 모두 왼쪽을 본다 → 걷기도 왼쪽으로 걷는 그림이다. 오른쪽으로 갈 때는 게임에서 좌우로 뒤집는다.
- 0·4번 장 = 다리가 가장 벌어진 순간(몸이 가장 낮다), 2·6번 장 = 다리가 교차하는 순간(몸이 가장 높다).
- 옷과 소품을 다리와 함께 잘라내지 않는다. 원래 외곽선을 보존하고 연속적으로 변형한다.

실행 (numpy·Pillow): python Tools/Art/walk_2d.py <out_dir> [N01 …] [--sheet]
결과: <out_dir>/Nxx/walk_Nxx_00.png … 07 (512x512, 발끝 y=487)
"""
import math
import os
import sys

import numpy as np
from PIL import Image, ImageFilter

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from animate_2d import SIZE, FOOT_Y, TAU, Handle, load_src, sample  # noqa: E402

FRAMES = 8


def sw(amp, phase=0.0):
    """한 걸음 바퀴에 한 번 앞뒤로."""
    return lambda t: {"angle": amp * math.cos(TAU * (t + phase))}


# hem: 옷단 선 [(x, y)…], legs: (x 시작, x 끝, 회전 중심 x, 회전 중심 y) 왼쪽·오른쪽, stride: 발이 앞뒤로 가는 px, lift: 드는 높이, turn: 다리 회전(도)
# parts: 몸에 붙어 흔들리는 부위 (Handle)
WALK = {
    "N01": dict(hem=[(150, 398), (185, 412), (250, 420), (320, 416), (350, 400)], legs=[(165, 250, 215, 395), (250, 350, 295, 395)], stride=20, lift=13, turn=5, bob=7, parts=[
        Handle((176, 215), (168, 345), 18, 10, (182, 205), sw(-5)), Handle((334, 215), (340, 345), 20, 12, (328, 205), sw(5)),
        Handle((255, 70), (255, 40), 50, 20, (255, 90), sw(4, 0.1))]),
    "N02": dict(hem=[(160, 378), (340, 378)], legs=[(165, 239, 222, 372), (239, 293, 264, 372)], stride=12, lift=14, turn=13, bob=7, parts=[
        Handle((235, 120), (240, 185), 62, 26, (240, 190), sw(5, 0.05)), Handle((322, 245), (352, 370), 34, 16, (318, 225), sw(9))]),
    "N03": dict(hem=[(140, 388), (215, 382), (330, 386)], legs=[(130, 232, 205, 370), (232, 301, 268, 370)], stride=15, lift=13, turn=8, bob=7, parts=[
        Handle((255, 130), (255, 175), 72, 26, (255, 195), sw(3)), Handle((330, 370), (365, 420), 40, 16, (320, 365), sw(8, 0.15)),
        Handle((158, 235), (160, 290), 24, 14, (175, 215), sw(-8))]),
    "N04": dict(hem=[(180, 388), (262, 396), (330, 380)], legs=[(182, 250, 222, 372), (266, 320, 285, 372)], stride=13, lift=10, turn=8, bob=5, parts=[
        Handle((215, 110), (215, 160), 70, 26, (215, 175), sw(3)), Handle((170, 300), (145, 465), 24, 12, (165, 290), sw(7))]),
    "N05": dict(hem=[(150, 408), (200, 428), (255, 434), (310, 430), (360, 410)], legs=[(170, 248, 225, 420), (248, 325, 290, 420)], stride=20, lift=12, turn=4, bob=6, parts=[
        Handle((235, 120), (235, 175), 68, 26, (240, 190), sw(3)), Handle((215, 245), (162, 232), 30, 14, (225, 245), sw(-6)),
        Handle((255, 380), (255, 430), 110, 30, (255, 280), sw(2))]),
    "N06": dict(hem=[(170, 398), (215, 413), (255, 418), (290, 413), (335, 395)], legs=[(200, 250, 230, 405), (250, 305, 275, 405)], stride=14, lift=13, turn=9, bob=8, parts=[
        Handle((255, 130), (255, 170), 50, 22, (255, 185), sw(3)), Handle((235, 50), (238, 105), 18, 10, (238, 110), sw(-7, 0.1)),
        Handle((300, 50), (288, 105), 18, 10, (285, 110), sw(-7, 0.2)), Handle((250, 370), (250, 410), 80, 30, (250, 280), sw(3))]),
    "N07": dict(hem=[(170, 372), (238, 366), (245, 388), (300, 392), (345, 372)], legs=[(165, 237, 215, 345), (237, 320, 272, 350)], stride=10, lift=13, turn=12, bob=9, parts=[
        Handle((215, 120), (215, 170), 68, 26, (225, 190), sw(3)), Handle((165, 215), (115, 180), 46, 20, (180, 235), sw(8)),
        Handle((350, 200), (385, 300), 60, 24, (330, 340), sw(7, 0.15)), Handle((300, 320), (310, 370), 45, 16, (280, 260), sw(-6))]),
    "N08": dict(hem=[(205, 362), (270, 366), (340, 350)], legs=[(212, 268, 245, 345), (268, 318, 290, 345)], stride=9, lift=12, turn=10, bob=6, parts=[
        Handle((262, 90), (262, 160), 55, 24, (265, 175), sw(3)), Handle((183, 230), (197, 470), 20, 10, (186, 215), sw(6)),
        Handle((335, 320), (350, 335), 22, 10, (325, 315), sw(14, 0.2))]),
    "N09": dict(hem=[(150, 405), (200, 416), (250, 419), (310, 412), (330, 400)], legs=[(160, 237, 212, 400), (237, 302, 278, 400)], stride=17, lift=13, turn=6, bob=7, parts=[
        Handle((255, 100), (255, 160), 70, 26, (255, 180), sw(3)), Handle((345, 300), (360, 340), 40, 18, (330, 345), sw(10, 0.2)),
        Handle((250, 360), (250, 410), 90, 30, (250, 270), sw(2.5))]),
    "N18": dict(hem=[(140, 395), (175, 418), (250, 426), (320, 424), (345, 405), (385, 405)], legs=[(165, 250, 212, 410), (250, 385, 300, 400)], stride=16, lift=12, turn=5, bob=6, parts=[
        Handle((250, 105), (250, 145), 78, 26, (255, 190), sw(3)), Handle((165, 265), (240, 265), 36, 16, (205, 300), sw(-4)),
        Handle((375, 285), (378, 305), 20, 10, (360, 285), sw(8, 0.2))]),
    "N19": dict(hem=[(165, 405), (200, 428), (255, 435), (310, 430), (350, 405)], legs=[(205, 262, 238, 420), (262, 315, 285, 420)], stride=14, lift=11, turn=8, bob=7, parts=[
        Handle((260, 80), (255, 150), 72, 26, (265, 195), sw(3)), Handle((262, 350), (262, 420), 90, 30, (262, 270), sw(2.5))]),
    "N20": dict(hem=[(150, 388), (225, 388), (240, 392), (256, 397), (263, 413), (285, 413)], legs=[(148, 217, 198, 380), (217, 276, 250, 380)], stride=12, lift=14, turn=11, bob=7, parts=[
        Handle((340, 170), (350, 350), 70, 26, (265, 330), sw(3, 0.15)), Handle((215, 60), (215, 150), 48, 22, (220, 195), sw(5, 0.05)),
        Handle((150, 210), (140, 300), 26, 14, (165, 225), sw(-5))]),
    "N21": dict(hem=[(180, 392), (215, 400), (256, 402), (312, 398), (324, 412), (340, 430)], legs=[(184, 257, 222, 385), (257, 336, 292, 385)], stride=14, lift=10, turn=8, bob=5, parts=[
        Handle((260, 95), (260, 140), 80, 26, (262, 185), sw(2.5)), Handle((145, 185), (165, 290), 26, 14, (165, 285), sw(4))]),
    "N26": dict(hem=[(150, 400), (190, 420), (255, 430), (310, 425), (370, 402)], legs=[(165, 250, 215, 418), (256, 345, 300, 418)], stride=15, lift=11, turn=6, bob=6, parts=[
        Handle((255, 85), (255, 125), 74, 26, (260, 172), sw(3)), Handle((195, 262), (265, 265), 34, 16, (225, 290), sw(-3)),
        Handle((288, 320), (288, 370), 16, 10, (288, 308), sw(3, 0.2))]),
    "N27": dict(hem=[(145, 402), (200, 420), (260, 428), (320, 420), (345, 408), (380, 392)], legs=[(155, 258, 215, 415), (264, 355, 315, 412)], stride=15, lift=11, turn=6, bob=6, parts=[
        Handle((255, 85), (245, 125), 76, 24, (255, 165), sw(2.5)), Handle((170, 245), (250, 250), 42, 16, (215, 285), sw(-3)),
        Handle((370, 280), (375, 320), 20, 10, (352, 285), sw(8, 0.2))]),
    "N29": dict(hem=[(160, 405), (200, 425), (250, 433), (300, 430), (350, 415), (375, 402)], legs=[(160, 258, 215, 420), (264, 360, 310, 420)], stride=12, lift=9, turn=6, bob=5, parts=[
        Handle((240, 110), (240, 140), 56, 22, (265, 185), sw(2)), Handle((225, 200), (215, 285), 28, 14, (230, 165), sw(4, 0.15)),
        Handle((170, 135), (168, 200), 18, 6, (160, 95), sw(3, 0.25))]),
    "N31": dict(hem=[(145, 350), (200, 356), (330, 350)], legs=[(145, 236, 198, 345), (236, 314, 275, 345)], stride=16, lift=14, turn=10, bob=7, parts=[
        Handle((245, 85), (245, 125), 72, 24, (250, 170), sw(3)), Handle((130, 205), (225, 255), 34, 14, (230, 275), sw(-4)),
        Handle((350, 390), (400, 415), 34, 14, (318, 365), sw(9, 0.2))]),
    "N34": dict(hem=[(155, 392), (235, 402), (300, 404), (322, 400)], legs=[(155, 243, 216, 398), (243, 322, 280, 400)], stride=14, lift=11, turn=8, bob=6, parts=[
        Handle((250, 75), (255, 130), 68, 22, (268, 175), sw(3)), Handle((172, 180), (195, 240), 38, 14, (245, 260), sw(-3)),
        Handle((335, 335), (358, 390), 24, 12, (318, 290), sw(6, 0.2))]),
    "N35": dict(hem=[(170, 402), (230, 415), (300, 420), (350, 418)], legs=[(170, 260, 225, 415), (260, 350, 305, 418)], stride=12, lift=9, turn=8, bob=5, parts=[
        Handle((265, 75), (262, 125), 76, 24, (268, 190), sw(2)), Handle((147, 255), (147, 350), 36, 10, (150, 222), sw(6, 0.2))]),
    "N37": dict(hem=[(180, 355), (250, 364), (340, 354)], legs=[(180, 262, 226, 360), (262, 342, 302, 360)], stride=16, lift=12, turn=8, bob=6, parts=[
        Handle((255, 80), (200, 155), 72, 22, (268, 190), sw(2.5)), Handle((148, 245), (172, 310), 28, 12, (178, 325), sw(-4)),
        Handle((368, 342), (370, 350), 20, 10, (345, 338), sw(8, 0.2))]),
    "N38": dict(hem=[(150, 394), (215, 402), (258, 400), (300, 411), (362, 406)], legs=[(150, 257, 211, 398), (257, 362, 314, 406)], stride=14, lift=12, turn=10, bob=8, parts=[
        Handle((112, 180), (108, 285), 46, 12, (162, 225), sw(6)), Handle((400, 290), (395, 340), 40, 14, (372, 245), sw(-4))]),
    "N42": dict(hem=[(150, 396), (205, 402), (258, 406), (355, 404)], legs=[(150, 258, 208, 400), (258, 356, 305, 402)], stride=14, lift=11, turn=8, bob=5, parts=[
        Handle((250, 85), (240, 130), 72, 22, (255, 175), sw(2)), Handle((360, 280), (350, 325), 34, 14, (365, 235), sw(5))]),
    "N43": dict(hem=[(170, 374), (240, 390), (312, 372)], legs=[(170, 250, 218, 378), (250, 312, 283, 380)], stride=14, lift=12, turn=9, bob=7, parts=[
        Handle((245, 75), (240, 100), 62, 22, (265, 150), sw(2.5)), Handle((157, 215), (158, 268), 25, 6, (163, 190), sw(8, 0.2)),
        Handle((340, 425), (370, 435), 24, 12, (312, 400), sw(6, 0.2))]),
    "N45": dict(hem=[(195, 422), (240, 428), (300, 434), (340, 432)], legs=[(195, 268, 235, 425), (268, 342, 305, 430)], stride=11, lift=9, turn=7, bob=5, parts=[
        Handle((260, 90), (245, 140), 76, 24, (265, 185), sw(2)), Handle((235, 185), (235, 215), 28, 16, (245, 160), sw(4, 0.15)),
        Handle((345, 300), (345, 335), 34, 14, (340, 240), sw(5))]),
    "N46": dict(hem=[(170, 432), (250, 440), (335, 438)], legs=[(170, 257, 215, 428), (257, 336, 295, 430)], stride=12, lift=10, turn=8, bob=6, parts=[
        Handle((250, 100), (215, 160), 78, 22, (265, 200), sw(2.5)), Handle((140, 225), (140, 310), 34, 12, (172, 278), sw(5, 0.2)),
        Handle((375, 405), (402, 422), 22, 12, (350, 385), sw(6, 0.2))]),
    "N50": dict(hem=[(178, 430), (245, 437), (260, 440), (340, 440)], legs=[(170, 254, 218, 425), (254, 336, 295, 430)], stride=12, lift=10, turn=8, bob=5, parts=[
        Handle((255, 80), (245, 125), 78, 22, (255, 170), sw(2)), Handle((232, 190), (232, 212), 18, 8, (236, 180), sw(9, 0.2)),
        Handle((375, 365), (382, 395), 26, 12, (358, 345), sw(7, 0.2))]),
    "N51": dict(hem=[(165, 402), (200, 412), (240, 419), (290, 417), (315, 405)], legs=[(160, 234, 205, 412), (234, 304, 275, 412)], stride=13, lift=12, turn=9, bob=7, parts=[
        Handle((262, 80), (250, 145), 84, 22, (262, 205), sw(2.5)), Handle((190, 265), (205, 275), 42, 12, (225, 295), sw(-2.5)),
        Handle((345, 410), (355, 445), 30, 12, (315, 385), sw(6, 0.2))]),
    "N53": dict(hem=[(200, 422), (272, 424), (284, 420), (345, 420)], legs=[(205, 278, 243, 415), (278, 345, 308, 415)], stride=12, lift=10, turn=7, bob=5, parts=[
        Handle((280, 80), (265, 140), 80, 22, (275, 185), sw(2)), Handle((173, 185), (173, 205), 18, 6, (170, 165), sw(9, 0.2)),
        Handle((292, 270), (292, 315), 20, 10, (290, 220), sw(4, 0.15))]),
    "N56": dict(hem=[(195, 424), (268, 432), (280, 436), (352, 436)], legs=[(188, 272, 230, 420), (272, 352, 314, 428)], stride=13, lift=11, turn=8, bob=6, parts=[
        Handle((280, 85), (265, 135), 80, 22, (280, 178), sw(2.5)), Handle((165, 175), (178, 235), 40, 12, (190, 255), sw(4, 0.15))]),
    # 12-14 마을 8~10
    "N58": dict(hem=[(165, 410), (246, 412), (328, 410)], legs=[(158, 246, 205, 407), (246, 334, 290, 407)], stride=10, lift=7, turn=8, bob=6, parts=[  # 12-14 v2 그림
        Handle((230, 110), (230, 150), 70, 22, (230, 185), sw(2.5)), Handle((348, 318), (342, 352), 46, 14, (312, 352), sw(4, 0.2))]),
    "N59": dict(hem=[(165, 392), (238, 398), (300, 390)], legs=[(165, 238, 205, 388), (238, 300, 268, 388)], stride=11, lift=10, turn=8, bob=5, parts=[
        Handle((245, 100), (245, 140), 65, 22, (245, 175), sw(2.5)), Handle((350, 385), (370, 395), 25, 12, (320, 370), sw(6, 0.2))]),
    "N61": dict(hem=[(195, 445), (250, 450), (310, 445)], legs=[(195, 252, 225, 442), (252, 320, 285, 442)], stride=7, lift=6, turn=6, bob=4, parts=[
        Handle((280, 110), (275, 160), 75, 22, (275, 190), sw(2.5))]),
    "N62": dict(hem=[(120, 405), (210, 410), (275, 405)], legs=[(120, 212, 170, 400), (212, 280, 245, 400)], stride=12, lift=11, turn=8, bob=6, parts=[
        Handle((200, 130), (200, 170), 75, 22, (200, 200), sw(2.5)), Handle((340, 180), (330, 260), 70, 22, (300, 300), sw(4, 0.2))]),
    "N66": dict(hem=[(170, 395), (250, 400), (335, 395)], legs=[(170, 250, 215, 392), (250, 335, 290, 392)], stride=12, lift=10, turn=7, bob=5, parts=[
        Handle((245, 140), (245, 175), 70, 22, (250, 200), sw(2.5))]),
    "N67": dict(hem=[(185, 428), (250, 432), (320, 428)], legs=[(185, 252, 225, 425), (252, 310, 275, 425)], stride=9, lift=8, turn=7, bob=5, parts=[
        Handle((245, 150), (245, 185), 60, 22, (250, 205), sw(2.5)), Handle((300, 60), (290, 110), 25, 12, (285, 120), sw(-6, 0.1)), Handle((350, 345), (360, 355), 18, 10, (335, 345), sw(8, 0.2))]),
    "N69": dict(hem=[(165, 405), (225, 410), (290, 405)], legs=[(165, 227, 200, 400), (227, 295, 260, 400)], stride=11, lift=9, turn=7, bob=5, parts=[
        Handle((250, 120), (250, 160), 70, 22, (250, 190), sw(2.5)), Handle((380, 365), (395, 385), 30, 12, (360, 350), sw(6, 0.2))]),
    "N70": dict(hem=[(170, 420), (232, 425), (300, 420)], legs=[(170, 234, 205, 418), (234, 305, 265, 418)], stride=9, lift=8, turn=7, bob=5, parts=[
        Handle((250, 110), (250, 150), 80, 22, (250, 185), sw(2.5)), Handle((270, 350), (272, 395), 22, 10, (275, 330), sw(8, 0.15))]),
    "N76": dict(hem=[(135, 385), (235, 392), (315, 385)], legs=[(135, 237, 200, 382), (237, 315, 270, 382)], stride=12, lift=10, turn=8, bob=6, parts=[
        Handle((240, 110), (240, 150), 70, 22, (245, 180), sw(2.5)), Handle((360, 260), (355, 320), 50, 20, (320, 340), sw(5, 0.2))]),
    "N77": dict(hem=[(170, 445), (225, 450), (285, 445)], legs=[(170, 228, 200, 442), (228, 295, 260, 442)], stride=7, lift=6, turn=6, bob=4, parts=[
        Handle((255, 105), (255, 150), 75, 22, (255, 180), sw(2.5)), Handle((150, 255), (150, 300), 35, 12, (150, 215), sw(7, 0.15)), Handle((370, 370), (380, 400), 35, 12, (345, 360), sw(5, 0.2))]),
    "N78": dict(hem=[(190, 395), (265, 400), (345, 395)], legs=[(190, 267, 230, 392), (267, 340, 300, 392)], stride=12, lift=10, turn=7, bob=5, parts=[
        Handle((270, 130), (265, 175), 85, 22, (270, 200), sw(2.5)), Handle((325, 320), (328, 365), 20, 10, (325, 305), sw(8, 0.15))]),
    "N80": dict(hem=[(170, 395), (252, 400), (340, 395)], legs=[(170, 254, 215, 392), (254, 340, 295, 392)], stride=12, lift=10, turn=7, bob=5, parts=[
        Handle((270, 110), (270, 150), 75, 22, (270, 180), sw(2.5))]),
}


def peel(src):
    """흰 스티커 테두리를 벗긴다: 바깥(투명)에서 밝은 크림색으로만 이어진 픽셀 (외곽선에서 멈춘다). → (테두리 없는 그림, 테두리 색)."""
    a = src[..., 3]
    rgb = src[..., :3] / np.maximum(a, 1e-3)[..., None]
    light = (rgb.min(-1) > 0.72) | (a < 0.6)
    out = a < 0.05
    for _ in range(16):
        g = out.copy()
        g[1:] |= out[:-1]; g[:-1] |= out[1:]; g[:, 1:] |= out[:, :-1]; g[:, :-1] |= out[:, 1:]
        out = g & light | out
    rim = out & (a > 0.95)
    color = np.median(rgb[rim], axis=0) if rim.any() else np.array([1.0, 0.97, 0.91])
    return np.where(out[..., None], 0, src), color


def rim(im, color, width=9):
    """움직인 그림 둘레에 흰 테두리를 새로 두른다."""
    a = im[..., 3].copy()
    solid = Image.fromarray(((a > 0.35) * 255).astype(np.uint8))
    # 떨어져 나온 작은 부스러기는 버린다
    core = np.asarray(solid.filter(ImageFilter.MinFilter(3)).filter(ImageFilter.MaxFilter(7))) > 0
    im = np.where(core[..., None], im, 0)
    m = Image.fromarray(((im[..., 3] > 0.35) * 255).astype(np.uint8)).resize((SIZE * 2, SIZE * 2), Image.BILINEAR)
    m = m.filter(ImageFilter.GaussianBlur(width * 0.9)).point(lambda v: 255 if v > 14 else 0).resize((SIZE, SIZE), Image.LANCZOS)
    ra = np.asarray(m, np.float32)[..., None] / 255.0
    return over(im, np.concatenate([np.ones_like(im[..., :3]) * color * ra, ra], -1))


def split(src, cfg):
    """원화 → 몸(다리 뺌), 왼쪽 다리, 오른쪽 다리 (프리멀티플)."""
    xs = np.arange(SIZE)
    hem = np.interp(xs, [p[0] for p in cfg["hem"]], [p[1] for p in cfg["hem"]])
    yy = np.arange(SIZE)[:, None]
    below = yy > hem[None, :]
    body = src.copy()
    lo, hi = cfg["legs"][0][1], cfg["legs"][1][0]
    body[below & (xs >= lo)[None, :] & (xs < hi)[None, :]] = 0  # 두 다리 사이
    legs = []
    for x0, x1, _, _ in cfg["legs"]:
        m = below & (xs >= x0)[None, :] & (xs < x1)[None, :]
        leg = np.where(m[..., None], src, 0)
        body[m] = 0
        # 옷단 위 26px 은 다리 맨 윗줄을 늘려 채운다 (몸 그림 뒤에 숨는다)
        for x in range(x0, min(x1, SIZE)):
            if src[max(0, int(hem[x]) - 6), x, 3] < 0.5:  # 바로 위에 옷이 없는 칸(옷단보다 튀어나온 발끝)은 늘리지 않는다
                continue
            top = int(hem[x]) + 5
            leg[max(0, top - 30):top + 8, x] = src[min(top + 8, SIZE - 1), x]
        legs.append(leg)
    return body, legs


def over(a, b):
    """b 위에 a."""
    return a + b * (1 - a[..., 3:4])


def leg_frame(leg, cfg, k, t):
    _, _, cx, cy = cfg["legs"][k]
    phi = TAU * (t + 0.5 * k)          # 0 = 앞(왼쪽)에 디딤, π = 뒤에서 뗀다
    dx = -cfg["stride"] * math.cos(phi)
    lift = cfg["lift"] * max(0.0, -math.sin(phi))
    ang = math.radians(cfg["turn"] * math.cos(phi))   # 앞으로 뻗을 때 발이 왼쪽으로
    yy, xx = np.mgrid[0:SIZE, 0:SIZE].astype(np.float32)
    ux, uy = xx - cx - dx * 0.45, yy - cy + lift
    c, s = math.cos(-ang), math.sin(-ang)
    x, y = c * ux - s * uy + cx, s * ux + c * uy + cy
    # 발로 갈수록 stride 를 다 받는다 (다리 윗부분은 몸에 붙어 있다)
    x = x - dx * 0.55 * np.clip((y - cy) / max(1.0, FOOT_Y - cy), 0, 1)
    return sample(leg, x, y)


def body_frame(body, cfg, t):
    yy, xx = np.mgrid[0:SIZE, 0:SIZE].astype(np.float32)
    up = cfg["bob"] * (0.5 - 0.5 * math.cos(2 * TAU * t))   # 다리가 교차할 때 가장 높다
    lean = math.radians(-1.5 + 1.2 * math.cos(TAU * t))     # 앞(왼쪽)으로 살짝 숙이고 좌우로 실룩
    cx, cy = 250.0, 430.0
    ux, uy = xx - cx, yy - cy + up
    c, s = math.cos(-lean), math.sin(-lean)
    x, y = c * ux - s * uy + cx, s * ux + c * uy + cy
    for h in cfg["parts"]:
        w = h.weight(x, y)
        ix, iy = h.inverse(x, y, t)
        x, y = x + w * (ix - x), y + w * (iy - y)
    return sample(body, x, y)


def smooth01(value):
    """Continuous mask with zero slope at both boundaries."""
    v = np.clip(value, 0.0, 1.0)
    return v * v * (3.0 - 2.0 * v)


def continuous_walk(src, cfg, t):
    """Move the existing RGBA silhouette once, no cut-and-paste anatomy.

    The old leg rectangles cut coats, aprons and props together with the legs.
    They were then stretched and composited in fixed order, exposing seams and
    duplicate edges. The inverse displacement below is continuous, keeps the
    original outline, preserves the separation between feet and anchors the
    body at the ground. Use an intentionally restrained gait; the game moves
    the whole sprite across the screen.
    """
    yy, xx = np.mgrid[0:SIZE, 0:SIZE].astype(np.float32)
    phi = TAU * t

    # Whole-body walking rhythm, with ground contact fixed at the foot line.
    upper = smooth01((FOOT_Y - yy) / 160.0)
    up = min(float(cfg["bob"]) * 0.65, 5.0) * (0.5 - 0.5 * math.cos(2 * phi))
    sway = 1.6 * math.sin(phi)
    x = xx - upper * sway
    y = yy + upper * up

    # The two smoothly overlapping foot influence regions are complementary.
    # Never split pixels, extend a leg rectangle, or paint a replacement rim.
    # Cap the stride relative to foot separation so the crossing phase cannot
    # collapse two limbs into a single boot. Accessories outside the footprint
    # receive no leg displacement.
    left, right = cfg["legs"]
    cx0, cx1 = float(left[2]), float(right[2])
    mid = (cx0 + cx1) * 0.5
    split_width = max(14.0, (cx1 - cx0) * 0.60)
    side = smooth01((xx - (mid - split_width * 0.5)) / split_width)
    outer = smooth01((xx - (left[0] - 18.0)) / 28.0) * smooth01(((right[1] + 18.0) - xx) / 28.0)
    hem = np.interp(np.arange(SIZE), [p[0] for p in cfg["hem"]], [p[1] for p in cfg["hem"]])
    # Do not pull on coat hems; feather the transition from the lower shin.
    start = np.minimum(np.maximum(hem + 8.0, 395.0), FOOT_Y - 24.0)
    lower = smooth01((yy - start[None, :]) / np.maximum(FOOT_Y - start[None, :], 24.0))
    influence = lower * outer
    stride = min(float(cfg["stride"]) * 0.58, (cx1 - cx0) * 0.145, 10.0)
    lift = min(float(cfg["lift"]) * 0.52, 6.5)
    dx0 = -stride * math.cos(phi)
    dx1 = -dx0
    lift0 = lift * max(0.0, -math.sin(phi))
    lift1 = lift * max(0.0, math.sin(phi))
    x -= influence * ((1.0 - side) * dx0 + side * dx1)
    y += influence * ((1.0 - side) * lift0 + side * lift1)

    # Small upper-body motion only. Keep deformation away from feet, and
    # damp the old large handles to protect the character and held props.
    above_legs = 1.0 - smooth01((yy - 340.0) / 80.0)
    for h in cfg["parts"]:
        w = h.weight(x, y) * above_legs * 0.32
        ix, iy = h.inverse(x, y, t)
        x += w * (ix - x)
        y += w * (iy - y)

    # Resample premultiplied RGBA in one pass; use the source sticker edge.
    im = sample(src, x, y)
    a = im[..., 3:4]
    rgb = np.where(a > 1e-4, im[..., :3] / np.maximum(a, 1e-4), 0)
    return Image.fromarray(np.round(np.concatenate([rgb, a], -1).clip(0, 1) * 255).astype(np.uint8), "RGBA")


def frames(cid):
    cfg = WALK[cid]
    src = load_src(cid)
    return [continuous_walk(src, cfg, i / FRAMES) for i in range(FRAMES)]

def main():
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    out = os.path.abspath(args[0]) if args else os.path.abspath("walk2d")
    rows = []
    for cid in args[1:] or list(WALK):
        fs = frames(cid)
        d = os.path.join(out, cid)
        os.makedirs(d, exist_ok=True)
        for i, im in enumerate(fs):
            im.save(os.path.join(d, f"walk_{cid}_{i:02d}.png"), optimize=True)
        rows.append(fs)
        print("MADE", cid, flush=True)
    if "--sheet" in sys.argv:
        w = 300 if len(rows) < 6 else 230
        sheet = Image.new("RGBA", (w * FRAMES, w * len(rows)), (120, 160, 100, 255))
        for r, fs in enumerate(rows):
            for c, im in enumerate(fs):
                sheet.alpha_composite(im.resize((w, w), Image.LANCZOS), (c * w, r * w))
        sheet.convert("RGB").save(os.path.join(out, "walk2d_sheet.jpg"), quality=88)


if __name__ == "__main__":
    main()
