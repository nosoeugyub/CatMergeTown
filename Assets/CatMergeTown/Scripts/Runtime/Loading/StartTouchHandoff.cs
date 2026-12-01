using UnityEngine;

namespace CatMergeTown.Loading
{
    /// <summary>
    /// 로딩 씬 → 메인 씬 "이미 터치했다" 전달 (T-094).
    /// 로딩 씬에서 "화면을 터치하여 시작" 을 누르면 표시해 두고, 메인 씬 타이틀(TitleScreenView)이 이것을 꺼내 쓰면
    /// 타이틀(보드 위에 반투명으로 덮이던 터치 화면)을 다시 띄우지 않는다 → 시작 터치는 로딩 화면에서 한 번뿐이다.
    /// 메인 씬을 에디터에서 바로 재생하면(로딩 씬을 거치지 않음) 표시가 없으므로 예전처럼 타이틀이 뜬다.
    /// </summary>
    public static class StartTouchHandoff
    {
        /// <summary>로딩 화면에서 터치했고 아직 메인 씬이 꺼내 쓰지 않았다.</summary>
        public static bool IsPending { get; private set; }

        /// <summary>로딩 화면 터치 → 메인 씬으로 넘긴다.</summary>
        public static void MarkTouched() => IsPending = true;

        /// <summary>표시가 있으면 지우고 true (한 번만 true).</summary>
        public static bool Consume()
        {
            if (!IsPending) return false;
            IsPending = false;
            return true;
        }

        /// <summary>표시를 지운다 (테스트·재생 시작용).</summary>
        public static void Reset() => IsPending = false;

        // 도메인 리로드를 끈 에디터 재생에서도 이전 재생의 표시가 남지 않게 한다.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay() => Reset();
    }
}
