using Cysharp.Threading.Tasks;
using UnityEngine;

public static class Loading
{
    static LoadingScreen load;
    public static bool isAnimStart { get; set; }  // Birth 시작 시 true, Death 끝날 때 false

    public static async UniTask SetLoading()
    {
        //GameObject _loading = ObjectPool.Instance.GetLoadingObject();
        //_loading.TryGetComponent(out load);
        //_loading.SetActive(true);

        //load.Set(LoadingState.Birth);
        //_ = SoundManager.Instance.PlaySFXOneShot(SFX.SE_Map_Intro_v1);

        // Birth가 "시작"될 때까지 대기 (애니가 보이기 시작했음을 보장)
        await UniTask.WaitUntil(() => isAnimStart);
    }

    public static async UniTask ActionStart()
    {
        load.Set(LoadingState.Death);
        //_ = SoundManager.Instance.PlaySFXOneShot(SFX.SE_Map_Outro_v1);

        // Death가 "끝"나서 false로 내려갈 때까지 대기 (완전 전환 보장)
        await UniTask.WaitUntil(() => !isAnimStart);
    }
}
