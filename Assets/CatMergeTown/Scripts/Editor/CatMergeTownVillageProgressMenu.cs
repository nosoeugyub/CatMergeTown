using CatMergeTown.Villages;
using UnityEditor;
using UnityEngine;

namespace CatMergeTown.Editor
{
    /// <summary>
    /// 개발·QA 용: 기기 저장된 마을 진행(해금·완료 기록)을 지운다 (T-018).
    /// 마을 1을 완료한 뒤에는 재입장이 막히므로, 처음부터 다시 테스트할 때 쓴다.
    /// </summary>
    public static class CatMergeTownVillageProgressMenu
    {
        [MenuItem("CatMergeTown/Debug/Reset Village Progress")]
        private static void ResetVillageProgress()
        {
            new PlayerPrefsVillageProgressStore().Clear();
            Debug.Log("[CatMergeTown] 마을 진행(해금·완료 기록)을 지웠다 — 다음 실행은 마을 1 부터");
        }
    }
}
