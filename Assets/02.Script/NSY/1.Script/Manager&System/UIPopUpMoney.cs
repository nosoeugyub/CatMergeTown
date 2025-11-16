using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class UIPopUpMoney : MonoBehaviour
{
    [SerializeField] TextMeshProUGUI _moneyTxt;
    [SerializeField] Image _moneyImg;
    [SerializeField] Transform moveObj;

    public void UIMonneySetting(Vector3 _pos, LargeNumber value)
    {
        gameObject.SetActive(true);
        gameObject.transform.SetParent(null);
        Vector3 screenPos = Camera.main.WorldToScreenPoint(_pos);
        gameObject.transform.position = screenPos;
        gameObject.transform.rotation = Quaternion.Euler(Vector3.zero);


        _moneyImg.color = Vector4.one;
        _moneyTxt.outlineColor = Color.green;
        _moneyTxt.color = Vector4.one;
        _moneyTxt.text = value.ToString();
        moveObj.transform.localPosition = Vector3.zero;
        moveObj.transform.localScale = Vector3.one;

        LifeTime();
    }

    float moveDistance = 100f;
    float moveTime = 1f;
    void LifeTime()
    {
        float targetPosY = moveObj.transform.localPosition.y + moveDistance;
        Sequence sequence = DOTween.Sequence();
        sequence.Append(moveObj.transform.DOLocalMoveY(targetPosY, moveTime).SetEase(Ease.InSine));
        sequence.Join(_moneyTxt.DOFade(0f, moveTime)).SetEase(Ease.InSine);
        sequence.Join(_moneyImg.DOFade(0f, moveTime)).SetEase(Ease.InSine);

        sequence.OnComplete(() =>
        {
            ObjectPool.Instance.ReturnObjectToPool(gameObject);
        });
    }
}