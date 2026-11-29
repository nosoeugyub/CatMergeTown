using System.Collections.Generic;

namespace CatMergeTown.Audio
{
    /// <summary>
    /// 한 프레임 동안 요청된 효과음을 모았다가 한 번에 정리한다 (T-026).
    /// - 같은 이벤트는 프레임당 1회.
    /// - yieldButton 이면 다른 효과음이 함께 요청된 프레임의 버튼 효과음은 생략한다 (납품 버튼 탭 → 납품음 1회).
    /// 재생 횟수를 세어 테스트가 "1회 재생" 을 확인한다.
    /// </summary>
    public sealed class SfxQueue
    {
        private readonly List<SfxEvent> _pending = new List<SfxEvent>();
        private readonly Dictionary<SfxEvent, int> _counts = new Dictionary<SfxEvent, int>();

        public bool YieldButton { get; set; } = true;

        public int PendingCount => _pending.Count;

        public void Request(SfxEvent evt)
        {
            if (!_pending.Contains(evt)) _pending.Add(evt);
        }

        /// <summary>모은 요청을 정리해 이번 프레임에 재생할 목록을 돌려주고 비운다.</summary>
        public List<SfxEvent> Flush()
        {
            var result = new List<SfxEvent>(_pending);
            _pending.Clear();
            if (YieldButton && result.Count > 1) result.Remove(SfxEvent.Button);
            foreach (var e in result)
                _counts[e] = PlayCount(e) + 1;
            return result;
        }

        /// <summary>지금까지 재생한 횟수 (Flush 기준).</summary>
        public int PlayCount(SfxEvent evt) => _counts.TryGetValue(evt, out var n) ? n : 0;

        public void ResetCounts() => _counts.Clear();
    }

    /// <summary>화면 상태 → 배경음 (T-026, 콘텐츠 §4: 로비·마을 공용 2곡).</summary>
    public static class BgmSelector
    {
        /// <summary>
        /// 타이틀·오프닝·로비가 보이면 로비 곡, 아니고 마을이 진행 중이면 마을 곡.
        /// 둘 다 아니면 None (지금 곡 유지 — 마을 완료 뒤 로비가 열리기 전 잠깐 같은 사이).
        /// </summary>
        public static BgmTrack Decide(bool lobbyLikeScreenShown, bool villageActive)
        {
            if (lobbyLikeScreenShown) return BgmTrack.Lobby;
            if (villageActive) return BgmTrack.Village;
            return BgmTrack.None;
        }
    }

    /// <summary>
    /// 어디서든 효과음을 요청하는 입구. 씬의 GameAudioDirector 가 켜지면 Active 가 된다.
    /// 디렉터가 없으면(테스트·옛 씬) 아무것도 하지 않고 false.
    /// </summary>
    public static class GameAudio
    {
        public static GameAudioDirector Active { get; internal set; }

        public static bool Play(SfxEvent evt)
        {
            if (Active == null) return false;
            Active.RequestSfx(evt);
            return true;
        }
    }
}
