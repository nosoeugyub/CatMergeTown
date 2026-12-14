using System.Collections.Generic;
using UnityEngine;

namespace CatMergeTown.Lobby
{
    /// <summary>
    /// 12-13 디테일 점검: 섬 홈 마을마다 주민이 걷는 길과 굴뚝 자리. 그림에서 잰 값이다 (눈대중 금지).
    /// - 길: 마을 그림 비율(0~1, 왼쪽 아래 0,0)의 발 위치. 부서진 그림·고친 그림 둘 다에서 건물 위를 밟거나 건물에 묻히지 않는 땅만 쓴다.
    ///   LobbyTests.VillageWalk 가 그림 픽셀로 확인한다 — 건물 그림·길을 바꾸면 그 테스트를 돌린다.
    /// - 굴뚝: 과제 그림(고친 그림) 안 비율 자리와 구멍 너비. Tools/ArtSpec/open_chimneys_1213.py 의 CAPS 와 같은 자리.
    /// </summary>
    public static class VillageWalkways
    {
        public sealed class Village
        {
            /// <summary>주민별 산책길. 첫 점 = 서 있는 자리 (LobbyLayout 자리도 이걸로 맞춘다), 나머지를 오간다.</summary>
            public Dictionary<string, Vector2[]> Residents = new Dictionary<string, Vector2[]>();
            /// <summary>방문객이 배에서 내려 광장까지 가는 길 (첫 점 = 배에 가까운 부두 위).</summary>
            public Vector2[] VisitorTrunk = new Vector2[0];
            /// <summary>방문객이 구경하는 자리로 가는 길 (VisitorTrunk 의 from 번째 점에서 갈라진다).</summary>
            public (int from, Vector2[] path)[] VisitorSpots = new (int, Vector2[])[0];
            /// <summary>과제별 굴뚝: x, y = 그림 안 비율(왼쪽 아래 0,0), z = 구멍 너비 ÷ 그림 너비.</summary>
            public Dictionary<string, Vector3[]> Chimneys = new Dictionary<string, Vector3[]>();
        }

        public const string GuideId = "GUIDE";

        public static Village Get(string villageId) => villageId != null && All.TryGetValue(villageId, out var v) ? v : null;

        private static Vector2 P(float x, float y) => new Vector2(x, y);

        /// <summary>그림 픽셀(왼쪽 위 0,0)로 잰 굴뚝 윗면 → 그림 비율.</summary>
        private static Vector3 Cap(float cx, float cy, float halfW, float w, float h) => new Vector3(cx / w, 1f - cy / h, halfW * 2f * 0.62f / w);

        public static readonly Dictionary<string, Village> All = new Dictionary<string, Village>
        {
            ["V01"] = new Village
            {
                Residents = new Dictionary<string, Vector2[]>
                {
                    ["N01"] = new[] { P(0.625f, 0.612f), P(0.60f, 0.585f), P(0.57f, 0.58f) },   // 빵집 오른쪽 풀밭
                    ["N02"] = new[] { P(0.745f, 0.238f), P(0.705f, 0.232f), P(0.765f, 0.238f) }, // 선장 집 아래 모래밭
                    ["N03"] = new[] { P(0.585f, 0.45f), P(0.54f, 0.475f), P(0.62f, 0.437f) },   // 광장 오른쪽 (목공소 가는 길)
                    ["N04"] = new[] { P(0.235f, 0.475f), P(0.265f, 0.495f), P(0.25f, 0.465f) }, // 회관 앞길
                    [GuideId] = new[] { P(0.425f, 0.35f) },                                       // 분수 앞
                },
                VisitorTrunk = new[] { P(0.505f, 0.15f), P(0.465f, 0.18f), P(0.457f, 0.27f), P(0.46f, 0.335f) },
                VisitorSpots = new[]
                {
                    (3, new[] { P(0.36f, 0.325f) }), (3, new[] { P(0.60f, 0.327f) }), (3, new[] { P(0.51f, 0.355f) }),
                    (2, new[] { P(0.457f, 0.24f), P(0.30f, 0.235f) }),
                },
                Chimneys = new Dictionary<string, Vector3[]>
                {
                    ["roof"] = new[] { Cap(569, 119, 72, 1068, 644), Cap(196, 87, 31, 1068, 644), Cap(908, 74, 31, 1068, 644) },
                    ["hall"] = new[] { Cap(350, 180, 42, 576, 613) },
                    ["carp"] = new[] { Cap(274, 98, 43, 574, 558) },
                    ["moka"] = new[] { Cap(255, 86, 37, 446, 463) },
                    ["capt"] = new[] { Cap(273, 167, 39, 470, 565) },
                },
            },
            ["V02"] = new Village
            {
                Residents = new Dictionary<string, Vector2[]>
                {
                    ["N05"] = new[] { P(0.27f, 0.465f), P(0.245f, 0.47f), P(0.295f, 0.42f) },  // 사과 가게 앞길
                    ["N06"] = new[] { P(0.69f, 0.235f), P(0.64f, 0.30f), P(0.67f, 0.20f) },   // 바느질 가게 앞
                    ["N07"] = new[] { P(0.27f, 0.165f), P(0.20f, 0.165f), P(0.31f, 0.165f) }, // 우체국 아래 모래길
                    ["N08"] = new[] { P(0.465f, 0.21f), P(0.46f, 0.31f), P(0.53f, 0.355f) },  // 촌장 집 옆 → 광장
                },
                Chimneys = new Dictionary<string, Vector3[]>
                {
                    ["apple"] = new[] { Cap(153, 52, 22, 269, 280) },
                    ["sew"] = new[] { Cap(166, 51, 22, 303, 276) },
                    ["post"] = new[] { Cap(142, 69, 22, 258, 296) },
                    ["chief"] = new[] { Cap(149, 103, 22, 264, 331) },
                },
            },
            ["V03"] = new Village
            {
                Residents = new Dictionary<string, Vector2[]>
                {
                    ["N18"] = new[] { P(0.395f, 0.562f), P(0.425f, 0.53f), P(0.465f, 0.505f), P(0.50f, 0.50f) },   // 씨앗 가게 앞 → 광장
                    ["N19"] = new[] { P(0.66f, 0.165f), P(0.605f, 0.155f), P(0.715f, 0.17f) },  // 꽃잎 공방 아래 모래밭
                    ["N20"] = new[] { P(0.515f, 0.1436f), P(0.46f, 0.135f), P(0.565f, 0.15f) }, // 축제 무대 앞
                    ["N21"] = new[] { P(0.655f, 0.645f), P(0.655f, 0.59f), P(0.65f, 0.54f) },   // 시장 집 앞길
                },
                Chimneys = new Dictionary<string, Vector3[]>
                {
                    ["seed"] = new[] { Cap(176, 54, 22, 292, 291) },
                    ["press"] = new[] { Cap(167, 83, 22, 300, 335) },
                    ["mayor"] = new[] { Cap(228, 126, 22, 358, 419) },
                },
            },
            ["V04"] = new Village
            {
                Residents = new Dictionary<string, Vector2[]>
                {
                    ["N26"] = new[] { P(0.3125f, 0.5431f), P(0.2734f, 0.5496f), P(0.3369f, 0.517f) },   // 찻잎 창고 앞길 → 찻주전자 광장
                    ["N27"] = new[] { P(0.5176f, 0.5463f), P(0.5615f, 0.5431f), P(0.4736f, 0.5431f) },  // 가마 앞길
                    ["N29"] = new[] { P(0.5176f, 0.6932f), P(0.542f, 0.6899f), P(0.5249f, 0.6736f) }, // 촌장 집 내려오는 길
                    ["N31"] = new[] { P(0.2588f, 0.7376f), P(0.248f, 0.7441f), P(0.2637f, 0.7311f) },   // 물레방아 옆 풀밭
                },
                Chimneys = new Dictionary<string, Vector3[]>
                {
                    ["tea"] = new[] { Cap(185, 58, 20, 368, 275) },
                    ["post"] = new[] { Cap(215, 50, 20, 423, 277) },
                    ["chief"] = new[] { Cap(219, 109, 20, 454, 339) },
                    ["kiln"] = new[] { Cap(190, 13, 21, 425, 225) }, // 가마 굴뚝은 처음부터 뚫려 있다
                },
            },
            ["V05"] = new Village
            {
                Residents = new Dictionary<string, Vector2[]>
                {
                    ["N34"] = new[] { P(0.7471f, 0.4991f), P(0.7764f, 0.4888f), P(0.7153f, 0.5009f) },  // 모래 창고 앞 → 광장
                    ["N35"] = new[] { P(0.5078f, 0.5423f), P(0.5298f, 0.5294f), P(0.481f, 0.538f) },   // 오두막 앞길
                    ["N37"] = new[] { P(0.1943f, 0.5907f), P(0.1875f, 0.5682f), P(0.1895f, 0.5484f) },     // 부두 위쪽 모래밭
                    ["N38"] = new[] { P(0.3345f, 0.1839f), P(0.3149f, 0.1494f), P(0.3418f, 0.2098f) },     // 조개 노점 아래 모랫길
                },
                Chimneys = new Dictionary<string, Vector3[]>
                {
                    ["sand"] = new[] { Cap(179, 48, 20, 304, 284) },
                    ["hut"] = new[] { Cap(130, 53, 18, 224, 267) },
                    ["salt"] = new[] { Cap(152, 45, 19, 316, 290) },
                },
            },
            ["V06"] = new Village
            {
                Residents = new Dictionary<string, Vector2[]>
                {
                    ["N42"] = new[] { P(0.555f, 0.525f), P(0.575f, 0.50f), P(0.565f, 0.465f) },   // 동굴 아래 풀밭 (선로와 대장간 사이)
                    ["N43"] = new[] { P(0.24f, 0.335f), P(0.265f, 0.33f), P(0.285f, 0.33f) },     // 공방 앞길 → 광장
                    ["N45"] = new[] { P(0.81f, 0.365f), P(0.79f, 0.35f), P(0.76f, 0.34f) },       // 촌장 집 앞 → 동쪽 길
                    ["N46"] = new[] { P(0.3535f, 0.385f), P(0.3525f, 0.36f), P(0.35f, 0.30f) },      // 선로 아래 → 광장 왼쪽
                },
                Chimneys = new Dictionary<string, Vector3[]>
                {
                    ["workshop"] = new[] { Cap(194, 100, 20, 323, 325) },
                    ["forge"] = new[] { Cap(175, 35, 38, 314, 304) },
                    ["inn"] = new[] { Cap(168, 51, 21, 290, 300) },
                    ["chief"] = new[] { Cap(217, 187, 20, 361, 444) },
                },
            },
            ["V07"] = new Village
            {
                Residents = new Dictionary<string, Vector2[]>
                {
                    ["N50"] = new[] { P(0.4531f, 0.3830f), P(0.4781f, 0.3373f), P(0.4870f, 0.3000f) }, // 우유 가판 오른쪽 길
                    ["N51"] = new[] { P(0.2750f, 0.4561f), P(0.2500f, 0.4835f), P(0.2219f, 0.4744f) }, // 눈꽃 돌상 왼쪽 광장
                    ["N53"] = new[] { P(0.1630f, 0.5610f), P(0.1812f, 0.5594f), P(0.2188f, 0.5503f) }, // 촌장 집 앞 → 광장
                    ["N56"] = new[] { P(0.8125f, 0.4543f), P(0.8688f, 0.4442f), P(0.9250f, 0.4351f) }, // 눈길 동쪽 끝
                },
                Chimneys = new Dictionary<string, Vector3[]>
                {
                    ["dairy"] = new[] { Cap(198, 73, 24, 357, 363) },
                    ["parlor"] = new[] { Cap(192, 119, 24, 345, 423) },
                    ["chief"] = new[] { Cap(234, 157, 24, 427, 488) },
                },
            },
            // 12-14 마을 8~10: 걷는 주민은 지피티 초상화가 온 뒤 넣는다 (아트요청_12-14_마을8~10.md). 굴뚝 = open_chimneys_1213.py CAPS 와 같은 자리
            ["V08"] = new Village
            {
                Residents = new Dictionary<string, Vector2[]>
                {
                    ["N58"] = new[] { P(0.3800f, 0.4250f), P(0.4050f, 0.4100f), P(0.4300f, 0.4150f) }, // 광장 서쪽
                    ["N59"] = new[] { P(0.3400f, 0.3600f), P(0.3380f, 0.3200f), P(0.3350f, 0.2700f) }, // 광장 → 카페·과일 가판 사이 남쪽 길
                    ["N61"] = new[] { P(0.5200f, 0.6200f), P(0.5220f, 0.5800f), P(0.5200f, 0.5400f) }, // 가로등 옆 북쪽 숲길
                    ["N62"] = new[] { P(0.7900f, 0.4550f), P(0.8200f, 0.4600f), P(0.8500f, 0.4600f) }, // 동쪽 버섯 풀밭
                },
                Chimneys = new Dictionary<string, Vector3[]>
                {
                    ["roastery"] = new[] { Cap(352, 17, 33, 530, 486) },
                    ["chocolatier"] = new[] { Cap(250, 92, 35, 472, 511) },
                    ["cafe"] = new[] { Cap(254, 118, 36, 468, 527) },
                },
            },
            ["V09"] = new Village
            {
                Residents = new Dictionary<string, Vector2[]>
                {
                    ["N66"] = new[] { P(0.4300f, 0.4400f), P(0.4800f, 0.4200f), P(0.5300f, 0.4200f) }, // 꿀 광장 앞
                    ["N67"] = new[] { P(0.2800f, 0.5300f), P(0.3100f, 0.5200f), P(0.3400f, 0.5050f) }, // 다리 위 길 → 광장
                    ["N69"] = new[] { P(0.7700f, 0.4200f), P(0.8300f, 0.4100f), P(0.8900f, 0.4000f) }, // 양봉장 앞 동쪽 길
                    ["N70"] = new[] { P(0.5200f, 0.5300f), P(0.5600f, 0.5600f), P(0.5800f, 0.6000f) }, // 광장 → 꽃밭 길
                },
                Chimneys = new Dictionary<string, Vector3[]>
                {
                    ["cottage"] = new[] { Cap(243, 9, 13, 342, 314) },
                    ["bakery"] = new[] { Cap(207, 74, 25, 366, 406) },
                    ["teahouse"] = new[] { Cap(263, 75, 25, 437, 415) },
                },
            },
            ["V10"] = new Village
            {
                Residents = new Dictionary<string, Vector2[]>
                {
                    ["N76"] = new[] { P(0.3800f, 0.3600f), P(0.4300f, 0.3400f), P(0.4800f, 0.3300f) }, // 눈 광장 남쪽
                    ["N77"] = new[] { P(0.5900f, 0.5500f), P(0.6100f, 0.5550f), P(0.6300f, 0.5600f) }, // 전망대 가는 길
                    ["N78"] = new[] { P(0.3000f, 0.4200f), P(0.3300f, 0.4100f), P(0.3550f, 0.4000f) }, // 통나무집 앞 → 광장
                    ["N80"] = new[] { P(0.4900f, 0.3750f), P(0.5150f, 0.3700f), P(0.5350f, 0.3750f) }, // 트리 앞
                },
                Chimneys = new Dictionary<string, Vector3[]>
                {
                    ["cabin"] = new[] { Cap(188, 68, 23, 342, 327) },
                    ["workshop"] = new[] { Cap(341, 20, 20, 500, 376) },
                },
            },
        };
    }
}
