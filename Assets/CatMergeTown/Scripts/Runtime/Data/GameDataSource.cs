using UnityEngine;

namespace CatMergeTown.Data
{
    /// <summary>
    /// 데이터 테이블 5종(CSV)과 설정 에셋을 묶는 에셋 (Assets/CatMergeTown/Data/GameDataSource.asset).
    /// 게임 코드는 이것을 GameDatabase.Load 에 넘겨 데이터를 읽는다.
    /// CSV 원본은 Drive `04_데이터` 에서 내려받아 Assets/CatMergeTown/Data/Tables/ 에 덮어쓴다 (메커닉 §4).
    /// </summary>
    [CreateAssetMenu(fileName = "GameDataSource", menuName = "CatMergeTown/Game Data Source")]
    public class GameDataSource : ScriptableObject
    {
        public GameConfig config;
        public TextAsset items;
        public TextAsset generators;
        public TextAsset villages;
        public TextAsset orders;
        public TextAsset augments;

        [Header("레벨 부가 테이블 (12-03, 비우면 미션·버블·소멸형 생산기 없음)")]
        public TextAsset missions;
        public TextAsset bubbles;
        public TextAsset tempGenerators;

        [Tooltip("섬 홈 복구 과제 표 homes.csv (12-04: 비용·선행 과제·증강/해금 건물·주민·생산기). 비우면 주민·생산기 제한 없음")]
        public TextAsset homes;

        [Tooltip("게임 처음 시작 보드 start_board.csv (12-06: 보드는 게임 전체 1개 — 생산기·시작 아이템·잠긴 칸)")]
        public TextAsset startBoard;

        [Tooltip("랜덤 주문 주민 풀 npc_pool.csv (12-06: 주민별 좋아하는 체인·손님으로 가는 마을). 비우면 랜덤 주문 없음")]
        public TextAsset npcPool;

        [Tooltip("랜덤 주문 대사 npc_lines.csv (12-06)")]
        public TextAsset npcLines;

        [Tooltip("이종머지 레시피 recipes.csv (12-09: 마을 8부터 — 서로 다른 체인 2개 → 특제품). 비우면 이종머지 없음")]
        public TextAsset recipes;

        [Tooltip("기능 해금 표 features.csv (12-10 3-2: 미션·상점 V03, 버블 V04 …). 비우면 모든 기능이 처음부터 열림")]
        public TextAsset features;

        [Tooltip("이 테이블 묶음의 버전. 시작 검증(T-065)에서 StartupManifest.tableVersion 과 비교한다. CSV 를 새로 받으면 함께 올린다")]
        public string tableVersion = "1";

        [Tooltip("아이템·생산기 아이콘 묶음 (items.csv / generators.csv sprite 칸의 키 → Sprite)")]
        public IconCatalog icons;
    }
}
