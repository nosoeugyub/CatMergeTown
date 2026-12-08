using System;
using CatMergeTown.Data;
using CatMergeTown.Villages;
using UnityEngine;

namespace CatMergeTown.Lobby
{
    /// <summary>로비 지도 핀 상태 (T-037 아트: pin_lock / pin_now / pin_done).</summary>
    public enum LobbyPinState
    {
        /// <summary>아직 해금되지 않은 마을 — 누를 수 없다.</summary>
        Locked,

        /// <summary>해금됐고 아직 완료하지 않은 마을 — 누르면 입장한다.</summary>
        Open,

        /// <summary>완료한 마을 — 다시 들어갈 수 없다 (컨셉 §4 재방문 없음).</summary>
        Completed,
    }

    /// <summary>로비 판단 (순수 로직 — EditMode 테스트용).</summary>
    public static class LobbyRules
    {
        public static LobbyPinState GetPinState(VillageProgressService progress, string villageId)
        {
            if (progress == null || string.IsNullOrEmpty(villageId)) return LobbyPinState.Locked;
            if (progress.IsCompleted(villageId)) return LobbyPinState.Completed;
            return progress.IsUnlocked(villageId) ? LobbyPinState.Open : LobbyPinState.Locked;
        }

        /// <summary>
        /// 로비에서 다음에 들어갈 마을 = villages.csv 순서로 첫 번째 입장 가능한 마을.
        /// 없으면 null → "다음 마을 준비 중" (볼륨 §3: 마을 2 완료 시 테스트 끝).
        /// </summary>
        public static string FindEnterableVillage(GameDatabase db, VillageProgressService progress)
        {
            if (db == null || progress == null) return null;
            foreach (var v in db.Villages)
                if (progress.CanEnter(v.VillageId)) return v.VillageId;
            return null;
        }
    }

    /// <summary>
    /// 로비 카메라 이동 (콘텐츠 §2-5 "로비 카메라 이동 | 마을 완료 후 | 3초 | 스킵 가능").
    /// 위치는 지도 그림 기준 정규화 좌표(0~1). 시간은 GameConfig.lobbyCameraSec, 스킵 여부는 lobbyCameraSkippable.
    /// </summary>
    public sealed class LobbyCameraMove
    {
        public Vector2 From { get; }
        public Vector2 To { get; }
        public float Duration { get; }
        public bool Skippable { get; }
        public float Elapsed { get; private set; }
        public bool IsFinished { get; private set; }
        public bool IsPlaying => !IsFinished;

        /// <summary>끝까지 재생했거나 스킵했다 (1회).</summary>
        public event Action Finished;

        public LobbyCameraMove(Vector2 from, Vector2 to, float duration, bool skippable)
        {
            From = from;
            To = to;
            Duration = Mathf.Max(0f, duration);
            Skippable = skippable;
        }

        /// <summary>0~1 진행도.</summary>
        public float Progress => Duration <= 0f || IsFinished ? 1f : Mathf.Clamp01(Elapsed / Duration);

        /// <summary>지금 카메라가 비추는 지도 위치 (12-08: 빠르게 출발해 도착 지점에서 천천히 멈춘다).</summary>
        public Vector2 Position => Vector2.Lerp(From, To, EaseOut(Progress));

        /// <summary>감속 곡선 (세제곱 ease-out): 처음에 빠르고 끝에서 느리다. 0→0, 1→1.</summary>
        public static float EaseOut(float t)
        {
            t = Mathf.Clamp01(t);
            float u = 1f - t;
            return 1f - u * u * u;
        }

        public void Tick(float deltaTime)
        {
            if (IsFinished) return;
            Elapsed += Mathf.Max(0f, deltaTime);
            if (Elapsed >= Duration) Finish();
        }

        /// <summary>탭 스킵: 즉시 이동이 끝난 상태가 된다. 스킵할 수 없거나 이미 끝났으면 false.</summary>
        public bool Skip()
        {
            if (IsFinished || !Skippable) return false;
            Finish();
            return true;
        }

        private void Finish()
        {
            Elapsed = Duration;
            IsFinished = true;
            Finished?.Invoke();
        }
    }
}
