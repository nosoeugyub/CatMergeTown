using System;

namespace CatMergeTown.Timing
{
    /// <summary>
    /// 게임 시간 서비스. 에너지 회복·생산기 쿨타임은 모두 이 시계(Now)로 기준 시각/종료 시각을 저장하고 비교한다.
    /// - 기기 시계(UTC) 기준이라 앱이 꺼져 있던 시간도 진행된다 (메커닉 M4).
    /// - 개발·QA 빌드: 게임 시간 = 기준점 게임 시각 + (실제 경과) × 배율. 배율을 바꾸면 그 순간을 새 기준점으로 삼는다.
    /// - 출시 빌드: 배율 1 고정, 게임 시간 = 실제 시간.
    /// </summary>
    public sealed class GameTimeService
    {
        private readonly TimeScaleConfig _config;
        private readonly IRealClock _clock;
        private readonly ITimeStateStore _store;

        private double _anchorReal;
        private double _anchorGame;

        /// <summary>개발·QA 빌드인가 (배율 조절·디버그 메뉴 허용).</summary>
        public bool IsDevOrQa { get; }

        /// <summary>현재 시간 배율. 출시 빌드는 항상 1.</summary>
        public float Scale { get; private set; }

        public bool CanChangeScale => IsDevOrQa;
        public float MinScale => IsDevOrQa ? _config.minScale : 1f;
        public float MaxScale => IsDevOrQa ? _config.maxScale : 1f;
        public float DefaultScale => IsDevOrQa ? _config.devDefaultScale : 1f;

        /// <summary>배율이 바뀌면 새 배율을 알린다.</summary>
        public event Action<float> ScaleChanged;

        public GameTimeService(TimeScaleConfig config, bool isDevOrQa, IRealClock clock, ITimeStateStore store)
        {
            _config = config ? config : throw new ArgumentNullException(nameof(config));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _store = store ?? throw new ArgumentNullException(nameof(store));
            IsDevOrQa = isDevOrQa;

            double real = _clock.UtcNowSeconds;
            if (!IsDevOrQa)
            {
                // 출시 빌드: 실제 시간 그대로. 저장된 개발용 기준점은 쓰지 않는다.
                Scale = 1f;
                _anchorReal = real;
                _anchorGame = real;
                return;
            }

            if (_store.TryLoad(out var saved))
            {
                _anchorReal = saved.anchorRealSeconds;
                _anchorGame = saved.anchorGameSeconds;
                Scale = _config.Clamp(saved.scale);
            }
            else
            {
                // 처음 실행: 실제 시각에서 시작, 기본 배율.
                _anchorReal = real;
                _anchorGame = real;
                Scale = _config.Clamp(_config.devDefaultScale);
                Persist();
            }
        }

        /// <summary>게임 시각 (Unix 초). 에너지·쿨타임 계산에 쓴다.</summary>
        public double Now
        {
            get
            {
                double real = _clock.UtcNowSeconds;
                if (!IsDevOrQa) return real;
                // 기기 시계가 기준점보다 뒤로 가면 게임 시간을 되돌리지 않고 멈춘다.
                double elapsed = Math.Max(0d, real - _anchorReal);
                return _anchorGame + elapsed * Scale;
            }
        }

        public DateTime NowUtc => TimeUnits.FromUnixSeconds(Now);

        /// <summary>
        /// 시간 배율을 바꾼다. 개발·QA 빌드에서만 동작하며 MinScale~MaxScale 로 잘린다.
        /// 출시 빌드면 false 를 돌려주고 아무것도 바꾸지 않는다.
        /// </summary>
        public bool TrySetScale(float scale)
        {
            if (!CanChangeScale) return false;

            float clamped = _config.Clamp(scale);
            if (Math.Abs(clamped - Scale) < 0.0001f) return true;

            // 지금까지는 이전 배율로 흐른 것으로 확정하고, 지금부터 새 배율 적용.
            double gameNow = Now;
            _anchorReal = Math.Max(_clock.UtcNowSeconds, _anchorReal);
            _anchorGame = gameNow;
            Scale = clamped;
            Persist();
            ScaleChanged?.Invoke(Scale);
            return true;
        }

        /// <summary>
        /// 12-14 치트 "시간 건너뛰기": 게임 시각을 seconds 만큼 앞으로 (에너지 회복·생산기 쿨타임·임시 생산기·버블이 같이 흐른다).
        /// 개발·QA 빌드에서만. 출시 빌드면 false.
        /// </summary>
        public bool SkipAhead(double seconds)
        {
            if (!IsDevOrQa || seconds <= 0d) return false;
            _anchorGame += seconds;
            Persist();
            return true;
        }

        public bool ResetScaleToDefault()
        {
            return TrySetScale(DefaultScale);
        }

        private void Persist()
        {
            _store.Save(new TimeState
            {
                anchorRealSeconds = _anchorReal,
                anchorGameSeconds = _anchorGame,
                scale = Scale,
            });
        }
    }
}
