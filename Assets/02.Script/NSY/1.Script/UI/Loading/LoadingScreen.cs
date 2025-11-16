using UnityEngine;


public enum LoadingState
{
    Birth,
    Death
}

public class LoadingScreen : MonoBehaviour
{
    Animator anim;

    private void Awake()
    {
        anim = GetComponentInChildren<Animator>();
    }  
    // Birth/Death 클립 마지막 프레임에 이 메서드를 이벤트로 연결
    public void OnLoadingAnimComplete()
    {
        Loading.isAnimStart = false;
    }

    public void Set(LoadingState _state)
    {
        Debug.Log("set anim : " + _state);
        anim.Play($"Loading_{ _state}");
    }


    public void BirthStartAnim()
    {
        Loading.isAnimStart = true;
    }

    public void EndDeathAnim()
    {
        Loading.isAnimStart = false;
    }
}
