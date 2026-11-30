using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CatMergeTown.UI
{
    /// <summary>
    /// 화면 아무 곳 터치 받기 (T-066): Button 없이 전체 화면 Graphic(raycastTarget 켬)에 붙여 터치를 받는다.
    /// 타이틀·로딩 화면의 "화면을 터치하여 시작" 에 쓴다 (시작 버튼 제거).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TapAnywhere : MonoBehaviour, IPointerClickHandler
    {
        /// <summary>화면을 터치했다.</summary>
        public event Action Tapped;

        public void OnPointerClick(PointerEventData eventData) => Tap();

        /// <summary>터치 1번 (입력 이벤트·테스트 공용).</summary>
        public void Tap() => Tapped?.Invoke();
    }
}
