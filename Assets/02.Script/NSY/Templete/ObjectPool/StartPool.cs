using UnityEngine;

public class StartPool : MonoBehaviour
{
    private async void Awake()
    {
        try
        {
            await ObjectPool.Instance.LoadPool();
        }
        catch (System.Exception e)
        {
            Debug.LogError($"[StartPool] 풀 로드 중 오류 발생: {e}");
        }
    }
}
