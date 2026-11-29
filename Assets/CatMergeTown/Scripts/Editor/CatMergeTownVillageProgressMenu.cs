using CatMergeTown.Save;
using CatMergeTown.Villages;
using UnityEditor;
using UnityEngine;

namespace CatMergeTown.Editor
{
    /// <summary>
    /// 개발·QA 용: 기기 저장된 마을 진행(해금·완료 기록)을 지운다 (T-018).
    /// 마을 1을 완료한 뒤에는 재입장이 막히므로, 처음부터 다시 테스트할 때 쓴다.
    /// T-019 기기 저장 파일(save.json)의 마을 진행·진행 중 마을 데이터도 함께 지운다 (에너지·골드·광고 횟수는 유지).
    /// 전부 지우려면 CatMergeTown/Save/Delete Save File.
    /// </summary>
    public static class CatMergeTownVillageProgressMenu
    {
        [MenuItem("CatMergeTown/Debug/Reset Village Progress")]
        private static void ResetVillageProgress()
        {
            new PlayerPrefsVillageProgressStore().Clear();

            var save = GameSaveService.CreateDefault();
            if (save.LoadedFromStorage)
            {
                save.ProgressStore.Clear();
                if (save.Data.HasVillage) save.ClearVillage(save.Data.village.villageId);
                save.Flush();
            }
            Debug.Log("[CatMergeTown] 마을 진행(해금·완료 기록)을 지웠다 — 다음 실행은 마을 1 부터");
        }
    }
}
