using System.Collections.Generic;
using UnityEngine;

namespace CatMergeTown.Data
{
    /// <summary>
    /// 아이템·생산기 아이콘 설정 (Assets/CatMergeTown/Data/IconCatalog.asset).
    /// T-054: 실제 아이콘은 Addressables(CMT_ItemsGenerators)에서 에셋 저장소가 불러온다.
    /// items.csv / generators.csv 의 sprite 칸 = Addressables 주소 (파일 이름에서 .png 를 뺀 것, 예: item_A1_밀).
    /// sprites 는 직접 넣는 아이콘(테스트·임시)용 — Art/Items 그림을 넣지 않는다 (씬이 직접 참조하면 번들에 중복으로 들어간다).
    /// 화면 코드는 이 에셋을 직접 보지 않고 IconService 로 찾는다.
    /// </summary>
    [CreateAssetMenu(fileName = "IconCatalog", menuName = "CatMergeTown/Icon Catalog")]
    public class IconCatalog : ScriptableObject
    {
        [Tooltip("아이콘 Sprite 목록. 키 = Sprite 이름")]
        public List<Sprite> sprites = new List<Sprite>();

        [Tooltip("키를 못 찾을 때 쓰는 대체 아이콘. 비우면 회색 네모를 코드가 만든다")]
        public Sprite fallback;

        /// <summary>키(Sprite 이름)로 찾는다. 없으면 null.</summary>
        public Sprite Find(string key)
        {
            if (string.IsNullOrEmpty(key) || sprites == null) return null;
            foreach (var s in sprites)
                if (s != null && s.name == key)
                    return s;
            return null;
        }
    }
}
