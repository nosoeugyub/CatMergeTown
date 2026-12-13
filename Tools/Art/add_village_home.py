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
    "V05": dict(residents=["N34", "N35", "N37", "N38"], tasks={
        "sand": ("모래 창고 고치기", "N34", "모래바람이 공방을 통째로 삼켰어. 반짝이는 건 내 깃털뿐이야.", "화로에 불이 붙었어! 이 모래가 전부 유리가 된다니까."),
        "dune": ("모래 언덕 길 놓기", "N38", "길이 모래에 파묻혔어! 나는 옆으로 가면 되는데 다들 푹푹 빠져.", "널판 길이다! 옆걸음으로 달리면 내가 일등이야."),
        "stall": ("조개 노점 세우기", "N38", "갈매 형 노점이 폭삭 주저앉았어. 예쁜 조개는 내가 다 주워 놨어!", "조개가 반짝반짝! 제일 큰 건 모카 거야."),
        "hut": ("등대지기 오두막 고치기", "N35", "폭풍이 지붕을 걷어 간 밤부터 등대 곁에서 쪽잠을 잤소.", "난로가 따뜻하구려. 망원경도 제자리에 놓았소."),
        "salt": ("소금 창고 고치기", "GUIDE", "하얀 소금이 쌓여 있던 곳이래. 지금은 모래랑 뒤섞여 버렸어!", "소금이 눈처럼 쌓였다! 살짝 찍어 먹어 볼까?"),
        "dock": ("낡은 부두 잇기", "N37", "널판이 절반은 떠내려갔어. 배가 와도 묶어 둘 데가 없지.", "튼튼하군! 이제 배를 맞을 수 있겠어."),
        "cliff": ("노을 절벽 손보기", "GUIDE", "여기 노을이 섬에서 제일 예쁘대. 계단이 무너져서 아무도 못 올라가!", "와, 하늘이 온통 주황색이야! 그림이랑 똑같아."),
        "boat": ("고깃배 띄우기", "N37", "반쯤 가라앉은 저 배, 내가 처음 몰던 배야. 아직 포기 못 했어.", "떴다, 떴어! 깃발 다는 건 자네한테 맡기지."),
        "lamp": ("등불 거리 밝히기", "N34", "유리 등이 다 깨져서 밤이면 코앞도 안 보여. 새로 불어 줄게!", "하나, 둘, 켜진다! 밤길이 별길이 됐어."),
        "light": ("언덕 등대 고치기", "N35", "불이 꺼진 뒤로 배가 한 척도 오지 않았소. 그래도 매일 밤 기다렸다오.", "불이 켜졌소! 저 멀리 돛이 보이는구려."),
    }),
    "V06": dict(residents=["N42", "N43", "N45", "N46"], tasks={
        "mine": ("광산 입구 열기", "N42", "배가 끊기던 해에 입구가 무너졌어. 그 뒤로 아무도 못 들어갔지.", "바람이 통한다! 광산이 다시 숨을 쉬는구나."),
        "rails": ("광차 선로 놓기", "N46", "선로가 엿가락처럼 휘었어! 내 광차는 저기 엎어져 있고.", "칙칙폭폭! 첫 차는 모카 자리야, 꽉 잡아!"),
        "stall": ("유리알 가게 세우기", "N43", "유리알이 먼지 속에 다 흩어졌어요. 하나씩 닦아서 모으고 있어요.", "색색이 반짝여요. 제일 고운 알은 모카 씨 거예요."),
        "workshop": ("등불 공방 고치기", "N43", "갱도 등불을 만들던 공방이에요. 지붕의 큰 등이 꺼진 지 오래예요.", "지붕 등에 불이 들어왔어요! 밤에도 길이 보이겠어요."),
        "forge": ("대장간 고치기", "N42", "곡괭이를 벼리던 화덕이 식어 버렸어. 무딘 날로는 돌도 못 깨.", "불꽃 좀 봐! 이제 곡괭이가 새것처럼 들겠어."),
        "cave": ("수정 동굴 밝히기", "GUIDE", "안에 무지개색 수정이 가득했대. 지금은 바위랑 거미줄뿐이야!", "우와, 벽이 온통 반짝거려! 내 털도 보라색이 됐어."),
        "inn": ("광부 여관 고치기", "N46", "일 끝나면 다 같이 여기서 따뜻한 차를 마셨어. 지금은 잘 데도 없지.", "굴뚝에서 연기 난다! 오늘은 푹신한 침대에서 잘 거야."),
        "lift": ("승강기 올리기", "N42", "깊은 갱도로 내려가는 승강기야. 바퀴가 떨어져서 꼼짝도 안 해.", "바퀴가 돈다! 수정 상자도 거뜬히 올라오는군."),
        "tunnel": ("등불 갱도 잇기", "N45", "섬 안쪽으로 이어지던 길이라네. 등이 꺼지자 발길도 끊겼지.", "등불이 줄지어 켜졌구먼. 이 길로 손님들이 올 걸세."),
        "chief": ("광산 촌장 집 고치기", "N45", "지붕의 수정이 빛나면 광산이 열린다는 뜻이었다네. 참 오래 어두웠지.", "수정이 다시 빛나는구먼! 섬 끝에서도 보일 걸세. 고맙네, 모카."),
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
        home += f"      special: {int(r['role'] == 'chest')}\n"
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
