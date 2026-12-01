using CatMergeTown.Save;

namespace CatMergeTown.Opening
{
    /// <summary>앱 시작 흐름에서 다음에 보일 화면 (T-095).</summary>
    public enum StartFlowScreen
    {
        /// <summary>아직 정할 수 없다 (저장이 연결되지 않음).</summary>
        None = 0,

        /// <summary>인트로(오프닝) 재생.</summary>
        Opening = 1,

        /// <summary>로비 월드맵.</summary>
        Lobby = 2,

        /// <summary>머지 보드 (로비 화면이 없는 구성에서만 — 예전 흐름).</summary>
        Board = 3,
    }

    /// <summary>
    /// 첫 실행 흐름 (T-095, 순수 로직 — EditMode 테스트용): 터치 시작 → (첫 실행이면) 인트로 → 로비.
    /// - 터치 시작 다음: 인트로를 아직 안 봤고 첫 마을을 새로 여는 경우(OpeningRules.ShouldAutoPlay)면 인트로, 그 밖에는 로비.
    /// - 인트로 다음: 끝까지 봤든 SKIP 했든 로비. 마을은 로비에서 핀을 눌러 들어간다.
    /// 로비 화면이 없는 구성(테스트용 축소 씬 등)에서는 예전처럼 보드로 간다.
    /// </summary>
    public static class StartFlowRules
    {
        public static StartFlowScreen AfterTouch(SaveData data, StartPlan plan, bool hasLobby)
        {
            if (data == null) return StartFlowScreen.None;
            if (OpeningRules.ShouldAutoPlay(data, plan)) return StartFlowScreen.Opening;
            return hasLobby ? StartFlowScreen.Lobby : StartFlowScreen.Board;
        }

        /// <summary>인트로가 끝났다(skipped = SKIP 으로 끝남). 어느 쪽이든 다음 화면은 같다.</summary>
        public static StartFlowScreen AfterOpening(bool skipped, bool hasLobby) =>
            hasLobby ? StartFlowScreen.Lobby : StartFlowScreen.Board;
    }
}
