"""새 마을의 섬 홈(복구 과제 사연 10개)과 섬 주민 4명을 LobbyLayout.asset 에 넣는다. 비용·선행·역할은 homes.csv, 자리는 layout.json·VillageWalkways 가 채운다.

먼저 유니티로 그림을 한 번 불러와 .meta 를 만든 뒤:
    python -X utf8 Tools/Art/add_village_home.py V03
그다음 CatMergeTownLobbySceneSetup.EnsureLayout 이 자리·그림·동작 프레임을 잇는다 (LobbyTests 도 부른다).
"""
import csv
import glob
import json
import os
import re
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
CMT = os.path.join(ROOT, "Assets", "CatMergeTown")
LAYOUT = os.path.join(CMT, "Data", "LobbyLayout.asset")

# 과제: (제목, 사연 주민, 사연, 고맙다는 말). GUIDE = 나비
HOMES = {
    "V03": dict(residents=["N18", "N19", "N20", "N21"], tasks={
        "seed": ("씨앗 가게 고치기", "N18", "볼주머니에 넣어 온 씨앗이 전부야. 가게 서랍은 다 말라 버렸어.", "서랍마다 씨앗이 가득! 한 줌 가져가, 꼭 심어야 해."),
        "path": ("들꽃 길 가꾸기", "GUIDE", "여기가 섬에서 제일 예쁜 꽃길이었대. 지금은 흙먼지만 날려.", "걸을 때마다 꽃잎이 따라와! 한 바퀴 더 돌자."),
        "bench": ("꽃 벤치 세우기", "N18", "콩콩 할아버지가 늘 앉던 벤치야. 다리가 부러져서 요즘은 안 오셔.", "할아버지가 벌써 와 계셔! 자리가 딱 맞대."),
        "press": ("꽃잎 공방 고치기", "N19", "말려 둔 꽃잎이 바람에 다 날아갔어요. 향기 병 하나만 남았죠.", "첫 향수는 모카 씨 거예요. 들꽃 향이 나요."),
        "bee": ("벌통 살리기", "N19", "꽃이 지니까 벌들이 떠났어요. 집을 고쳐 두면 돌아올까요?", "윙윙 소리 들려요? 벌들이 돌아왔어요!"),
        "fair": ("축제 무대 세우기", "N20", "내 나팔은 멀쩡한데 무대가 폭삭! 관객도 다 흩어졌지 뭐야.", "자, 첫 곡은 모카를 위한 행진곡! 빰빠라밤!"),
        "field": ("꽃밭 언덕 가꾸기", "N21", "가뭄이 들던 해에 꽃이 모두 졌다오. 뿌리는 남아 있을 거요.", "언덕이 다시 물들었구려. 안경을 닦고 또 봤다오."),
        "bridge": ("무너진 다리 잇기", "N20", "다리가 끊겨서 악기 수레가 못 건너와. 북은 아직 저쪽에 있어!", "북이 도착했다! 이제 쿵짝이 맞겠는걸."),
        "mill": ("풍차 고치기", "N21", "바람은 그대로인데 날개가 부러졌소. 물을 끌어 올릴 수가 없다오.", "날개가 도는구려! 언덕까지 물이 올라가오."),
        "mayor": ("골짜기 시장 집 고치기", "N21", "축제 깃발을 걸던 집이라오. 시계가 멈춘 날부터 축제도 멈췄소.", "시계가 다시 가는구려. 올해 축제는 모카, 그대 덕이오."),
    }),
    "V04": dict(residents=["N26", "N27", "N29", "N31"], tasks={
        "tea": ("찻잎 창고 고치기", "N26", "안개가 창고 안까지 들어왔어. 작년 찻잎이 전부 눅눅해졌지.", "바삭바삭 마른 소리 들려? 이제 차를 우릴 수 있어."),
        "steps": ("안개 돌계단 놓기", "GUIDE", "계단이 반쯤 사라졌어! 안개 속이라 다들 엉덩방아를 찧는대.", "돌등이 켜졌다! 이제 발밑이 다 보여."),
        "field": ("찻잎 밭 가꾸기", "N26", "햇빛을 못 봐서 차나무가 축 처졌어. 시든 잎부터 걷어 내야 해.", "새잎이 났어! 첫 잎은 모카 찻잔에 띄울게."),
        "kiln": ("도자기 가마 고치기", "N27", "가마가 내려앉아서 찻잔을 못 구워요. 벽돌을 세다가 밤을 새웠어요.", "불이 붙었어요! 따뜻해서 안개도 물러나네요."),
        "mill": ("물레방아 돌리기", "N31", "이끼 때문에 바퀴가 미끄덩! 개울은 흐르는데 방아만 멈췄어.", "첨벙첨벙 돌아간다! 나도 한 바퀴 탈래!"),
        "post": ("구름 우체국 고치기", "GUIDE", "편지 풍선이 바람 빠진 채 누워 있어. 젖은 편지가 수북해!", "풍선이 떴다! 편지도 구름도 둥실둥실!"),
        "pond": ("연꽃 연못 맑히기", "N31", "물이 탁해서 연꽃이 봉오리도 못 열어. 잠수해도 앞이 안 보여.", "연꽃이 활짝! 꽃잎 배도 띄울 수 있겠어."),
        "bridge": ("흔들 다리 잇기", "N31", "가운데 널판이 쏙 빠졌어. 나는 헤엄치면 되는데 다들 못 건너와.", "흔들흔들! 무서우면 내 꼬리 잡고 건너."),
        "pavilion": ("다도 정자 세우기", "N29", "다 같이 차를 마시던 정자라네. 지붕이 기울자 모임도 끊겼지.", "찻상이 놓였구먼. 천천히 한 잔 들고 가게나."),
        "chief": ("안개 촌장 집 고치기", "N29", "안개 종을 울리던 집이라네. 종이 쓰러진 날부터 길 잃는 이가 많아졌지.", "종소리가 들리는가? 안개가 걷히는 소리라네."),
    }),
}


def guid(path):
    return re.search(r"guid: (\w+)", open(path + ".meta", encoding="utf-8").read()).group(1)


def main(vid):
    h = HOMES[vid]
    s = open(LAYOUT, encoding="utf-8", newline="").read()
    if re.search(rf"homes:\n(?:.*\n)*?  - villageId: {vid}\n", s):
        print(vid, "이미 있다")
        return
    rows = [r for r in csv.DictReader(open(os.path.join(CMT, "Data", "Tables", "homes.csv"), encoding="utf-8-sig")) if r["village_id"] == vid]
    assert [r["task_id"] for r in rows] and set(r["task_id"] for r in rows) == set(h["tasks"]), "homes.csv 과제와 사연이 다르다"
    res = ""
    for n in h["residents"]:
        g = guid(glob.glob(os.path.join(CMT, "Art", "Characters", f"{n}_*_기본.png"))[0])
        res += f"  - npcId: {n}\n    sprite: {{fileID: 21300000, guid: {g}, type: 3}}\n    villageId: {vid}\n    mapPosition: {{x: 0.5, y: 0.5}}\n    wander: 0\n    frames: []\n"
    home = f"  - villageId: {vid}\n    stages: []\n    tasks:\n"
    for r in rows:
        title, npc, story, thanks = h["tasks"][r["task_id"]]
        req = [x for x in r["requires"].split(";") if x]
        home += f"    - taskId: {r['task_id']}\n      title: {json.dumps(title)}\n      cost: {r['cost']}\n      npcId: {npc}\n      story: {json.dumps(story)}\n      thanks: {json.dumps(thanks)}\n"
        home += "      scenePosition: {x: 0.5, y: 0.5}\n      mapPosition: {x: 0.5, y: 0.5}\n"
        home += f"      special: {int(r['role'] == 'augment')}\n"
        home += "      requires:" + (" []\n" if not req else "\n" + "".join(f"      - {x}\n" for x in req))
        home += f"      unlockNext: {int(r['role'] == 'unlock')}\n"
    home += "    residents: []\n"
    for mark, add in (("  standeeHeight:", res), ("  panelSprite:", home)):
        assert s.count("\n" + mark) == 1
        s = s.replace("\n" + mark, "\n" + add + mark)
    open(LAYOUT, "w", encoding="utf-8", newline="").write(s)
    print(vid, "주민", len(h["residents"]), "과제", len(rows))


if __name__ == "__main__":
    main(sys.argv[1])
