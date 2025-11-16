using System.Threading.Tasks;
using System.Collections.Generic;
using UnityEngine;
using Cysharp.Threading.Tasks;

namespace ALBUSDEV
{

    public class ResourcesPoolingManager : Singleton<ResourcesPoolingManager>
    {
        readonly string resourcesPath = "Pools/Global/";

        Dictionary<string, Sprite> StageImage = new Dictionary<string, Sprite>();

        protected override void Awake()
        {
            base.Awake();
        }

        // 스테이지 초기화시 STAGEIMAGE 가 초기화 되는지 확인
        public async UniTask SpriteLoad(Stage stage)
        {
            StageImage.Clear();

            // 선택한 스테이지에 따라 적절한 배열을 선택
            foreach (Sprite sprite in GetSpritesAll(stage))
            {
                StageImage.Add(sprite.name, sprite);
            }

            foreach (Sprite globalsprite in GetGlobalsSprites())
            {
                StageImage.Add(globalsprite.name, globalsprite);
            }

            await UniTask.Yield();
        }

        Sprite[] GetSpritesAll(Stage stage)
        {
            string _path = resourcesPath ;
            Sprite[] sprites = Resources.LoadAll<Sprite>(_path);

            return sprites;
        }

        Sprite[] GetGlobalsSprites()
        {
            string _path = resourcesPath + "Global/";
            Sprite[] sprites = Resources.LoadAll<Sprite>(_path);

            return sprites;
        }


        public Sprite GetSprite(string Key)
        {
            StageImage.TryGetValue(Key, out Sprite sprite);
            return sprite;
        }

    }
}