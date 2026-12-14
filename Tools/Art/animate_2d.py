"""
섬 주민 2D 원화 움직이기 (12-03). 원화(Art/Characters/Nxx_이름_기본.png)를 부위별로 부드럽게 돌리고 휘어
한 바퀴 도는 동작 프레임을 만든다. 3D 렌더 대신 원화 그림체를 그대로 쓰기 위한 도구.

방식 (뼈대 변형, 그림을 자르지 않는다)
- 부위(handle) = 캡슐 모양 영향 범위(선분 a→b, 반지름 r, 부드러운 가장자리 f) + 회전 중심 + 매 프레임 회전·이동·크기.
- 출력 픽셀마다 거꾸로 따라가 원본 위치를 찾는다: 몸 전체(숨쉬기) → 부모 부위 → 자식 부위 순서.
- 영향 범위 가장자리는 부드럽게 줄어들어 찢어짐 없이 휘어진다. 프리멀티플 알파 + 쌍선형 보간.

실행 (venv: D:/WorkSpace/CatMergeTown_Builds/venv_art, numpy·Pillow):
    python Tools/Art/animate_2d.py <out_dir> [N01 N02 ...] [--sheet] [--gif]
결과: <out_dir>/Nxx/anim_Nxx_00.png … (512x512, 원화와 같은 크기·발끝 y=487)
"""
import glob
import math
import os
import sys

import numpy as np
from PIL import Image

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
CHAR_DIR = os.path.join(ROOT, "Assets", "CatMergeTown", "Art", "Characters")
FRAMES = 12
SIZE = 512
FOOT_Y = 487  # 원화 발끝 (README_ResourceSpec: 발끝 y=487)
TAU = 2 * math.pi


# ───────── 변형 ─────────


class Handle:
    """캡슐 영향 범위 + 회전 중심. 프레임마다 angle(도)·dx·dy·scale 을 준다."""

    def __init__(self, a, b, r, f, pivot, motion):
        self.a, self.b = np.array(a, float), np.array(b, float)
        self.r, self.f = r, f
        self.pivot = np.array(pivot, float)
        self.motion = motion  # t(0~1) -> dict(angle, dx, dy, sx, sy)

    def weight(self, x, y):
        ab = self.b - self.a
        L2 = max(float(ab @ ab), 1e-6)
        t = np.clip(((x - self.a[0]) * ab[0] + (y - self.a[1]) * ab[1]) / L2, 0, 1)
        px, py = self.a[0] + t * ab[0], self.a[1] + t * ab[1]
        d = np.hypot(x - px, y - py)
        k = np.clip((self.r + self.f - d) / max(self.f, 1e-6), 0, 1)
        return k * k * (3 - 2 * k)  # smoothstep

    def inverse(self, x, y, t):
        """출력 좌표 → 이 부위가 움직이기 전 좌표."""
        m = self.motion(t)
        ang = math.radians(m.get("angle", 0.0))
        sx, sy = m.get("sx", 1.0), m.get("sy", 1.0)
        cx, cy = self.pivot
        # 정방향: p' = R·S·(p - c) + c + d  →  역방향: p = S⁻¹·R⁻¹·(p' - c - d) + c
        ux, uy = x - cx - m.get("dx", 0.0), y - cy - m.get("dy", 0.0)
        c, s = math.cos(-ang), math.sin(-ang)
        rx, ry = c * ux - s * uy, s * ux + c * uy
        return rx / sx + cx, ry / sy + cy


def body_inverse(x, y, t, bob):
    """몸 전체 숨쉬기: 발끝 기준으로 세로로 살짝 늘었다 줄었다 (가로는 반대로)."""
    sy = 1.0 + bob(t)
    sx = 1.0 - bob(t) * 0.5
    cx = SIZE / 2
    return (x - cx) / sx + cx, (y - FOOT_Y) / sy + FOOT_Y


def sample(img, x, y):
    """프리멀티플 RGBA 쌍선형 샘플 (범위 밖 = 투명)."""
    h, w = img.shape[:2]
    x0, y0 = np.floor(x).astype(int), np.floor(y).astype(int)
    fx, fy = (x - x0)[..., None], (y - y0)[..., None]
    out = np.zeros(x.shape + (4,), np.float32)
    for dx, dy, wt in ((0, 0, (1 - fx) * (1 - fy)), (1, 0, fx * (1 - fy)), (0, 1, (1 - fx) * fy), (1, 1, fx * fy)):
        xi, yi = x0 + dx, y0 + dy
        ok = (xi >= 0) & (xi < w) & (yi >= 0) & (yi < h)
        v = np.zeros(x.shape + (4,), np.float32)
        v[ok] = img[yi[ok], xi[ok]]
        out += v * wt
    return out


def render(src, rig, t):
    """src: 프리멀티플 float RGBA. rig: dict(bob=fn, handles=[Handle…] 부모 먼저)."""
    yy, xx = np.mgrid[0:SIZE, 0:SIZE].astype(np.float32)
    x, y = body_inverse(xx, yy, t, rig.get("bob", lambda t: 0.0))
    for hnd in rig["handles"]:
        w = hnd.weight(x, y)
        ix, iy = hnd.inverse(x, y, t)
        x, y = x + w * (ix - x), y + w * (iy - y)
    out = sample(src, x, y)
    a = out[..., 3:4]
    rgb = np.where(a > 1e-4, out[..., :3] / np.maximum(a, 1e-4), 0)
    return Image.fromarray(np.concatenate([rgb, a], -1).clip(0, 1).__mul__(255).astype(np.uint8), "RGBA")


# ───────── 동작 곡선 ─────────


def wave(amp, phase=0.0, freq=1):
    return lambda t: amp * math.sin(TAU * (freq * t + phase))


def bump(amp, phase=0.0, freq=1):
    """0 → amp → 0 (한 바퀴에 한 번 위로만)."""
    return lambda t: amp * max(0.0, math.sin(TAU * (freq * t + phase)))


def rot(fn):
    return lambda t: {"angle": fn(t)}


# ───────── 주민별 뼈대 (원화 512 좌표, y 아래로) ─────────
# 회전 각도: 양수 = 화면에서 시계 방향.

RIGS = {
    # 빵집 보리: 반죽 치대듯 두 팔을 번갈아 안쪽으로 누르고, 몸이 꾹꾹 눌리며 요리사 모자가 흔들린다
    "N01": dict(bob=lambda t: -0.015 * max(0.0, math.sin(TAU * 2 * t)), handles=[
        Handle((255, 150), (255, 175), 70, 30, (255, 190), rot(wave(3.0))),                                 # 머리
        Handle((255, 70), (255, 40), 50, 20, (255, 90), rot(wave(-6.0, 0.15))),                             # 모자
        Handle((178, 215), (170, 345), 26, 14, (182, 205), rot(lambda t: -9 * max(0.0, math.sin(TAU * 2 * t)))),       # 오른팔(화면 왼쪽)
        Handle((332, 215), (338, 345), 26, 14, (328, 205), rot(lambda t: 9 * max(0.0, math.sin(TAU * (2 * t + 0.5))))),  # 왼팔
    ]),
    # 갈매 선장: 고개를 돌리며 바다를 살피고, 날개를 두 번 퍼덕인다
    "N02": dict(bob=wave(0.008, 0, 2), handles=[
        Handle((235, 120), (240, 185), 62, 26, (240, 190), rot(wave(7.0))),                                  # 머리
        Handle((322, 245), (352, 370), 34, 16, (318, 225), rot(lambda t: -14 * max(0.0, math.sin(TAU * 4 * t)) if t > 0.5 else 0.0)),  # 날개
    ]),
    # 목수 톱니: 망치 든 손을 들었다 내리치고 꼬리를 탁 친다
    "N03": dict(bob=lambda t: -0.012 * (1.0 if 0.62 < t < 0.72 else 0.0), handles=[
        Handle((255, 130), (255, 175), 72, 26, (255, 195), rot(wave(3.0))),                                  # 머리(안전모 포함)
        Handle((300, 240), (290, 330), 32, 14, (305, 225), rot(lambda t: -22 * (math.sin(math.pi * t / 0.6) if t < 0.6 else max(0.0, 1 - (t - 0.6) / 0.08)))),  # 망치 팔
        Handle((330, 370), (365, 420), 40, 16, (320, 365), rot(lambda t: 10 * (1.0 if 0.62 < t < 0.75 else 0.0))),  # 꼬리
    ]),
    # 느림보 이장: 지팡이에 기대 천천히 끄덕끄덕, 몸이 살짝 흔들
    "N04": dict(bob=wave(0.006), handles=[
        Handle((215, 110), (215, 160), 70, 26, (215, 175), rot(lambda t: 6 * max(0.0, math.sin(TAU * 2 * t)))),  # 머리 끄덕
        Handle((290, 200), (300, 330), 70, 30, (250, 440), rot(wave(1.5))),                                  # 몸·등껍질 흔들
    ]),
    # 사과 할멈: 사과를 살짝 던졌다 받고, 고개를 갸웃
    "N05": dict(bob=wave(0.008, 0, 2), handles=[
        Handle((235, 120), (235, 175), 68, 26, (240, 190), rot(wave(-4.0))),                                 # 머리(두건)
        Handle((215, 245), (162, 232), 30, 14, (225, 245), lambda t: {"dy": -22 * max(0.0, math.sin(TAU * t)), "angle": -8 * max(0.0, math.sin(TAU * t))}),  # 사과 든 손
    ]),
    # 바늘: 바느질하듯 손을 들썩이고 귀가 번갈아 까딱
    "N06": dict(bob=wave(0.008, 0, 2), handles=[
        Handle((255, 130), (255, 170), 50, 22, (255, 185), rot(wave(4.0))),                                  # 머리
        Handle((235, 50), (238, 105), 18, 10, (238, 110), rot(wave(-8.0, 0.0))),                             # 오른귀
        Handle((300, 50), (288, 105), 18, 10, (285, 110), rot(wave(8.0, 0.25))),                             # 왼귀
        Handle((260, 285), (295, 290), 26, 12, (245, 270), lambda t: {"dy": -10 * max(0.0, math.sin(TAU * 2 * t))}),  # 바느질 손
    ]),
    # 우체부 쪽지: 편지를 든 손을 흔들고 꼬리가 출렁
    "N07": dict(bob=lambda t: 0.012 * abs(math.sin(TAU * t)), handles=[
        Handle((215, 120), (215, 170), 68, 26, (225, 190), rot(wave(-3.0))),                                 # 머리(모자)
        Handle((165, 215), (115, 180), 46, 20, (180, 235), rot(wave(12.0))),                                 # 편지 든 팔
        Handle((350, 200), (385, 300), 60, 24, (330, 340), rot(wave(6.0, 0.2))),                             # 꼬리
    ]),
    # 언덕 촌장: 지팡이를 들었다 땅을 콩 두드리고 고개를 끄덕
    "N08": dict(bob=lambda t: -0.01 * (1.0 if 0.70 < t < 0.80 else 0.0), handles=[
        Handle((262, 90), (262, 160), 55, 24, (265, 175), rot(lambda t: 5 * (1.0 if 0.70 < t < 0.85 else 0.0))),  # 머리
        Handle((195, 110), (195, 470), 22, 12, (195, 215), lambda t: {"dy": -14 * max(0.0, math.sin(math.pi * t / 0.7)) if t < 0.7 else 0.0}),  # 지팡이+손
    ]),
    # 안내 나비: 고개를 갸웃하며 꼬리를 살랑
    "N09": dict(bob=wave(0.008, 0, 2), handles=[
        Handle((255, 100), (255, 160), 70, 26, (255, 180), rot(wave(5.0))),                                  # 머리
        Handle((345, 300), (360, 340), 40, 18, (330, 345), rot(wave(10.0, 0.3))),                            # 꼬리
    ]),
    # 씨앗이: 씨앗 봉투를 두 번 흔들어 보고 고개를 갸웃
    "N18": dict(bob=wave(0.008, 0, 2), handles=[
        Handle((250, 105), (250, 145), 78, 26, (255, 190), rot(wave(4.0))),                                  # 머리
        Handle((165, 265), (240, 265), 36, 16, (205, 300), lambda t: {"dy": -8 * max(0.0, math.sin(TAU * 2 * t)), "angle": 5 * math.sin(TAU * 2 * t)}),  # 봉투 든 손
        Handle((375, 285), (378, 305), 20, 10, (360, 285), rot(wave(8.0, 0.2))),                             # 앞치마 리본
    ]),
    # 꽃잎: 향수병을 살짝 들어 맡아 보고 치마가 살랑
    "N19": dict(bob=wave(0.007, 0, 2), handles=[
        Handle((260, 80), (255, 150), 72, 26, (265, 195), rot(wave(-4.0))),                                  # 머리(뿔)
        Handle((195, 240), (235, 250), 30, 14, (245, 275), lambda t: {"dy": -10 * max(0.0, math.sin(TAU * t)), "angle": -5 * max(0.0, math.sin(TAU * t))}),  # 향수 든 손
        Handle((262, 350), (262, 420), 90, 30, (262, 270), rot(wave(1.8, 0.25))),                            # 치마
    ]),
    # 나팔: 나팔을 들썩이며 박자를 맞추고 꼬리 깃을 활짝 흔든다
    "N20": dict(bob=lambda t: -0.012 * max(0.0, math.sin(TAU * 2 * t)), handles=[
        Handle((340, 170), (350, 350), 70, 26, (265, 330), rot(wave(3.5, 0.1))),                             # 꼬리 깃
        Handle((215, 60), (215, 150), 48, 22, (220, 195), rot(wave(5.0))),                                   # 머리
        Handle((150, 210), (140, 300), 26, 14, (165, 225), rot(lambda t: 10 * max(0.0, math.sin(TAU * 2 * t)))),  # 나팔 든 손
    ]),
    # 들국 시장: 천천히 끄덕이며 두루마리를 들썩
    "N21": dict(bob=wave(0.006), handles=[
        Handle((260, 95), (260, 140), 80, 26, (262, 185), rot(lambda t: 5 * max(0.0, math.sin(TAU * 2 * t)))),  # 머리 끄덕
        Handle((145, 185), (165, 290), 26, 14, (165, 285), rot(wave(5.0, 0.2))),                             # 두루마리 든 손
    ]),
    # 다향: 찻주전자를 살짝 기울여 따르고 고개를 천천히 갸웃
    "N26": dict(bob=wave(0.006), handles=[
        Handle((255, 85), (255, 125), 74, 26, (260, 172), rot(wave(3.5))),                                   # 머리
        Handle((195, 262), (265, 265), 34, 16, (225, 290), lambda t: {"dy": -7 * max(0.0, math.sin(TAU * t)), "angle": -7 * max(0.0, math.sin(TAU * t))}),  # 주전자 든 두 손
        Handle((288, 320), (288, 370), 16, 10, (288, 308), rot(wave(3.0, 0.2))),                             # 띠 매듭
    ]),
    # 차돌: 새 그릇을 들어 올려 보고 수줍게 끄덕
    "N27": dict(bob=wave(0.007, 0, 2), handles=[
        Handle((255, 85), (245, 125), 76, 24, (255, 165), rot(lambda t: -4 * max(0.0, math.sin(TAU * t)))),  # 머리
        Handle((170, 245), (250, 250), 42, 16, (215, 285), lambda t: {"dy": -10 * max(0.0, math.sin(TAU * t))}),  # 그릇 든 손
        Handle((370, 280), (375, 320), 20, 10, (352, 285), rot(wave(8.0, 0.2))),                             # 앞치마 리본
    ]),
    # 안개 촌장: 천천히 끄덕이고 수염과 등불이 흔들린다
    "N29": dict(bob=wave(0.005), handles=[
        Handle((240, 110), (240, 140), 56, 22, (265, 185), rot(lambda t: 4 * max(0.0, math.sin(TAU * t)))),  # 머리
        Handle((225, 200), (215, 285), 28, 14, (230, 165), rot(wave(4.0, 0.15))),                            # 수염
        Handle((170, 135), (168, 200), 18, 6, (160, 95), rot(wave(3.0, 0.3))),                               # 지팡이 등불
    ]),
    # 찰랑: 바가지 물을 찰랑이며 꼬리를 흔든다
    "N31": dict(bob=lambda t: -0.010 * max(0.0, math.sin(TAU * 2 * t)), handles=[
        Handle((245, 85), (245, 125), 72, 24, (250, 170), rot(wave(4.0))),                                   # 머리
        Handle((130, 205), (225, 255), 34, 14, (230, 275), rot(wave(4.0, 0.1, 2))),                          # 바가지
        Handle((350, 390), (400, 415), 34, 14, (318, 365), rot(wave(9.0, 0.2, 2))),                          # 꼬리
    ]),
    # 반짝: 유리병을 들어 빛에 비춰 보고 고개를 갸웃, 꽁지 까딱
    "N34": dict(bob=wave(0.006), handles=[
        Handle((250, 75), (255, 130), 68, 22, (268, 175), rot(wave(4.0))),                                   # 머리
        Handle((172, 180), (195, 240), 38, 14, (245, 260), lambda t: {"dy": -8 * max(0.0, math.sin(TAU * t))}),  # 유리병 든 손
        Handle((335, 335), (358, 390), 24, 12, (318, 290), rot(wave(6.0, 0.2, 2))),                          # 꽁지
    ]),
    # 등대지기: 등불이 천천히 흔들리고 묵직하게 끄덕
    "N35": dict(bob=wave(0.005), handles=[
        Handle((265, 75), (262, 125), 76, 24, (268, 190), rot(lambda t: 3.5 * max(0.0, math.sin(TAU * t)))),  # 머리
        Handle((147, 255), (147, 350), 36, 10, (150, 222), rot(wave(5.0, 0.2))),                             # 등불
    ]),
    # 항구장: 망원경을 들썩이고 부리를 으쓱
    "N37": dict(bob=wave(0.007, 0, 2), handles=[
        Handle((255, 80), (200, 155), 72, 22, (268, 190), rot(lambda t: -4 * max(0.0, math.sin(TAU * t)))),  # 머리
        Handle((148, 245), (172, 310), 28, 12, (178, 325), rot(wave(4.0, 0.15))),                            # 망원경
        Handle((368, 342), (370, 350), 20, 10, (345, 338), rot(wave(8.0, 0.2, 2))),                          # 꽁지깃
    ]),
    # 몽돌: 모래 양동이를 흔들며 깡충깡충
    "N38": dict(bob=lambda t: -0.012 * max(0.0, math.sin(TAU * 2 * t)), handles=[
        Handle((112, 180), (108, 285), 46, 12, (162, 225), rot(wave(6.0, 0.1, 2))),                          # 양동이 든 집게
        Handle((400, 290), (395, 340), 40, 14, (372, 245), rot(wave(3.0, 0.3, 2))),                          # 다른 집게
    ]),
    # 곡괭이: 어깨의 곡괭이를 들썩이고 묵직하게 끄덕
    "N42": dict(bob=wave(0.006), handles=[
        Handle((250, 85), (240, 130), 72, 22, (255, 175), rot(lambda t: -3.5 * max(0.0, math.sin(TAU * t)))),  # 머리
        Handle((130, 245), (165, 200), 38, 14, (200, 205), rot(wave(3.0, 0.15))),                            # 곡괭이 쥔 손
        Handle((360, 280), (350, 325), 34, 14, (365, 235), rot(wave(3.0, 0.3))),                             # 내린 손
    ]),
    # 반지: 등불을 흔들어 보고 고개를 갸웃, 꼬리 살랑
    "N43": dict(bob=wave(0.006), handles=[
        Handle((245, 75), (240, 100), 62, 22, (265, 150), rot(wave(4.0))),                                   # 머리
        Handle((157, 215), (158, 268), 28, 10, (163, 190), rot(wave(7.0, 0.2))),                             # 등불
        Handle((340, 425), (370, 435), 24, 12, (312, 400), rot(wave(6.0, 0.2, 2))),                          # 꼬리
    ]),
    # 광산 촌장: 천천히 고개를 끄덕이면 수염이 따라온다
    "N45": dict(bob=wave(0.005), handles=[
        Handle((260, 90), (245, 140), 76, 24, (265, 185), rot(lambda t: -3.5 * max(0.0, math.sin(TAU * t)))),  # 머리
        Handle((235, 185), (235, 215), 28, 16, (245, 160), rot(wave(4.0, 0.15))),                            # 수염
        Handle((345, 300), (345, 335), 34, 14, (340, 240), rot(wave(3.0, 0.3))),                             # 소매
    ]),
    # 자갈: 신호등을 흔들고 귀를 쫑긋, 발끝으로 들썩
    "N46": dict(bob=wave(0.008, 0, 2), handles=[
        Handle((250, 100), (215, 160), 78, 22, (265, 200), rot(wave(3.5))),                                  # 머리
        Handle((140, 225), (140, 310), 34, 12, (172, 278), rot(wave(6.0, 0.2))),                             # 신호등
        Handle((375, 405), (402, 422), 22, 12, (350, 385), rot(wave(6.0, 0.2, 2))),                          # 꼬리
    ]),
    # 방울: 우유통을 안고 고개를 갸웃, 목의 종과 꼬리가 달랑
    "N50": dict(bob=wave(0.006), handles=[
        Handle((255, 80), (245, 125), 78, 22, (255, 170), rot(wave(3.0))),                                   # 머리
        Handle((232, 190), (232, 212), 18, 8, (236, 180), rot(wave(9.0, 0.15))),                             # 종
        Handle((375, 365), (382, 395), 26, 12, (358, 345), rot(wave(7.0, 0.2, 2))),                          # 꼬리
    ]),
    # 치즈: 치즈를 자랑하듯 들썩이고 꼬리를 살랑
    "N51": dict(bob=wave(0.008, 0, 2), handles=[
        Handle((262, 80), (250, 145), 84, 22, (262, 205), rot(wave(3.5))),                                   # 머리
        Handle((190, 265), (205, 275), 42, 12, (225, 295), rot(wave(3.0, 0.2))),                             # 치즈
        Handle((345, 410), (355, 445), 30, 12, (315, 385), rot(wave(6.0, 0.2))),                             # 꼬리
    ]),
    # 목장 촌장: 천천히 고개를 끄덕이면 지팡이 종이 흔들린다
    "N53": dict(bob=wave(0.005), handles=[
        Handle((280, 80), (265, 140), 80, 22, (275, 185), rot(lambda t: -3.0 * max(0.0, math.sin(TAU * t)))),  # 머리
        Handle((173, 185), (173, 205), 18, 6, (170, 165), rot(wave(9.0, 0.15))),                             # 종
        Handle((292, 270), (292, 315), 20, 10, (290, 220), rot(wave(3.0, 0.3))),                             # 목도리 끝
    ]),
    # 말뚝: 나무망치를 들썩이고 고개를 끄덕
    "N56": dict(bob=wave(0.006), handles=[
        Handle((280, 85), (265, 135), 80, 22, (280, 178), rot(lambda t: -3.5 * max(0.0, math.sin(TAU * t)))),  # 머리
        Handle((165, 175), (178, 235), 40, 12, (190, 255), rot(wave(5.0, 0.15))),                            # 망치
    ]),
    # 12-14 마을 8~10 걷는 주민
    # 카카오: 카카오 열매를 안고 고개를 갸웃, 꼬리가 말렸다 풀렸다
    "N58": dict(bob=wave(0.006), handles=[
        Handle((230, 110), (230, 150), 70, 22, (230, 185), rot(wave(3.0))),
        Handle((348, 318), (342, 352), 46, 14, (312, 352), rot(wave(5.0, 0.2, 2))),
    ]),
    # 쇼콜라: 거품기를 든 채 고개를 끄덕, 꼬리 살랑
    "N59": dict(bob=wave(0.006), handles=[
        Handle((245, 100), (245, 140), 65, 22, (245, 175), rot(wave(3.0))),
        Handle((350, 385), (370, 395), 25, 12, (320, 370), rot(wave(7.0, 0.2, 2))),
    ]),
    # 숲 촌장: 지팡이를 짚고 천천히 고개를 끄덕
    "N61": dict(bob=wave(0.006), handles=[
        Handle((280, 110), (275, 160), 75, 22, (275, 190), rot(wave(3.0))),
    ]),
    # 도토리: 도토리를 안고 들썩, 큰 꼬리가 출렁
    "N62": dict(bob=wave(0.006), handles=[
        Handle((200, 130), (200, 170), 75, 22, (200, 200), rot(wave(3.0))),
        Handle((340, 180), (330, 260), 70, 22, (300, 300), rot(wave(5.0, 0.2, 2))),
    ]),
    # 윙윙: 벌집 틀을 들고 고개를 갸웃
    "N66": dict(bob=wave(0.006), handles=[
        Handle((245, 140), (245, 175), 70, 22, (250, 200), rot(wave(3.0))),
    ]),
    # 버터컵: 쿠키 판을 들고 귀를 쫑긋, 꼬리 달랑
    "N67": dict(bob=wave(0.006), handles=[
        Handle((245, 150), (245, 185), 60, 22, (250, 205), rot(wave(3.0))),
        Handle((300, 60), (290, 110), 25, 12, (285, 120), rot(wave(7.0, 0.1, 2))),
        Handle((350, 345), (360, 355), 18, 10, (335, 345), rot(wave(9.0, 0.2, 2))),
    ]),
    # 여왕님: 꿀 지팡이를 들고 우아하게 끄덕, 꼬리 살랑
    "N69": dict(bob=wave(0.006), handles=[
        Handle((250, 120), (250, 160), 70, 22, (250, 190), rot(wave(3.0))),
        Handle((380, 365), (395, 385), 30, 12, (360, 350), rot(wave(7.0, 0.2, 2))),
    ]),
    # 민들레: 민들레를 들고 고개를 갸웃, 등불이 달랑
    "N70": dict(bob=wave(0.006), handles=[
        Handle((250, 110), (250, 150), 80, 22, (250, 185), rot(wave(3.0))),
        Handle((270, 350), (272, 395), 22, 10, (275, 330), rot(wave(9.0, 0.15, 2))),
    ]),
    # 장작: 장작을 안고 들썩, 꼬리 출렁
    "N76": dict(bob=wave(0.006), handles=[
        Handle((240, 110), (240, 150), 70, 22, (245, 180), rot(wave(3.0))),
        Handle((360, 260), (355, 320), 50, 20, (320, 340), rot(wave(6.0, 0.2, 2))),
    ]),
    # 오로라: 등불을 들고 천천히 끄덕, 꼬리 살랑
    "N77": dict(bob=wave(0.006), handles=[
        Handle((255, 105), (255, 150), 75, 22, (255, 180), rot(wave(3.0))),
        Handle((150, 255), (150, 300), 35, 12, (150, 215), rot(wave(8.0, 0.15, 2))),
        Handle((370, 370), (380, 400), 35, 12, (345, 360), rot(wave(6.0, 0.2, 2))),
    ]),
    # 고드름: 얼음 망치를 들고 끄덕, 등불이 달랑
    "N78": dict(bob=wave(0.006), handles=[
        Handle((270, 130), (265, 175), 85, 22, (270, 200), rot(wave(3.0))),
        Handle((325, 320), (328, 365), 20, 10, (325, 305), rot(wave(9.0, 0.15, 2))),
    ]),
    # 썰매: 썰매를 들고 들썩
    "N80": dict(bob=wave(0.006), handles=[
        Handle((270, 110), (270, 150), 75, 22, (270, 180), rot(wave(3.0))),
    ]),
}


def load_src(cid):
    path = glob.glob(os.path.join(CHAR_DIR, f"{cid}_*_기본.png"))[0]
    a = np.asarray(Image.open(path).convert("RGBA"), np.float32) / 255.0
    a[..., :3] *= a[..., 3:4]
    return a


def main():
    args = sys.argv[1:]
    out = os.path.abspath(args[0]) if args else os.path.abspath("anim2d")
    ids = [a for a in args[1:] if not a.startswith("--")] or list(RIGS)
    sheet_rows = {}
    for cid in ids:
        src = load_src(cid)
        d = os.path.join(out, cid)
        os.makedirs(d, exist_ok=True)
        frames = []
        for i in range(FRAMES):
            im = render(src, RIGS[cid], i / FRAMES)
            im.save(os.path.join(d, f"anim_{cid}_{i:02d}.png"), optimize=True)
            frames.append(im)
        sheet_rows[cid] = frames
        print("MADE", cid, flush=True)
    if "--sheet" in args or "--gif" in args:
        W = 170
        bgc = (240, 236, 226, 255)
        if "--sheet" in args:
            sheet = Image.new("RGBA", (W * FRAMES, W * len(sheet_rows)), bgc)
            for r, (cid, frames) in enumerate(sheet_rows.items()):
                for c, im in enumerate(frames):
                    sheet.alpha_composite(im.resize((W, W), Image.LANCZOS), (c * W, r * W))
            sheet.convert("RGB").save(os.path.join(out, "anim2d_sheet.jpg"), quality=88)
        if "--gif" in args:
            gif = []
            for i in range(FRAMES):
                row = Image.new("RGBA", (W * len(sheet_rows), W), bgc)
                for c, frames in enumerate(sheet_rows.values()):
                    row.alpha_composite(frames[i].resize((W, W), Image.LANCZOS), (c * W, 0))
                gif.append(row.convert("P", palette=Image.ADAPTIVE))
            gif[0].save(os.path.join(out, "anim2d_preview.gif"), save_all=True, append_images=gif[1:], duration=100, loop=0)


if __name__ == "__main__":
    main()
