using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;

public class DamageText : MonoBehaviour
{
    [SerializeField] private TMP_Text damageText;
    private string content;

    //출력될 시간(타이머)
    private float currentTime = 0f;
    private const float lifeTime = 0.8f; //출력될 시간 서서히 페이드 아웃됨

    //위로 흐르는 속도
    private const float flowSpeed = 2f;

    private void OnEnable()
    {
        damageText.alpha = 1f;
    }

    private void Update()
    {
        currentTime += Time.deltaTime;

        damageText.alpha = Mathf.Lerp(1, 0, currentTime / lifeTime);

        if(currentTime >= lifeTime)
        {
            ReturnToPool();
        }
    }

    public void UpdateText(string context)
    {
        this.content = context;
        damageText.text = content;
    }

    private void ReturnToPool()
    {
        ObjectPool.Instance.ReturnObjectToPool(this.gameObject);
    }


}