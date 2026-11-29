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

        [Tooltip("아이템·생산기 아이콘 묶음 (items.csv / generators.csv sprite 칸의 키 → Sprite)")]
        public IconCatalog icons;
    }
}
