using System.Collections.Generic;
using UnityEngine;

namespace CatMergeTown.Data
{
    /// <summary>
    /// 아이템·생산기 아이콘 묶음 (Assets/CatMergeTown/Data/IconCatalog.asset).
    /// items.csv / generators.csv 의 sprite 칸 = 여기 들어 있는 Sprite 의 이름 (파일 이름에서 .png 를 뺀 것, 예: item_A1_밀).
    /// 내용은 메뉴 CatMergeTown/Data/Create or Relink Data Assets 가 Art/Items 폴더에서 다시 채운다.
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
