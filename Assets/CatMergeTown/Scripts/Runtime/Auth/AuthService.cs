using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatMergeTown.Auth
{
    /// <summary>
    /// 로그인 서비스 (T-056). 제공자(구글·Apple·가짜)를 같은 방식으로 다루고, 로그인 정보를 기기에 저장한다.
    /// - 로그인 성공: 제공자·사용자 ID 를 저장 → 앱 재실행 시 TryAutoSignIn 이 창 없이 다시 로그인한다.
    /// - 실패·취소: 저장값·게임 진행 데이터는 그대로, 안내 문구 상태(LastNotice)만 바뀐다.
    /// - 로그아웃: 저장된 로그인 정보만 지운다. 진행 저장 파일(save.json)은 건드리지 않는다.
    /// 로그인은 선택 사항이다 — 기획서(컨셉 §7)상 클라우드 저장이 없어 로그인 여부와 무관하게 게임 전체를 게스트로 할 수 있다.
    /// </summary>
    public sealed class AuthService
    {
        private static AuthService _current;

        /// <summary>
        /// 로그인을 유저에게 보일까 (12-14 성엽님: 첫 테스트판에서 숨김 — 로그인해도 저장에 쓰이지 않는다).
        /// 끄면 설정 창의 로그인 칸과 앱 시작 자동 로그인이 빠진다. 서버 저장을 붙일 때 켠다.
        /// 켜기 전에 개인정보 처리방침·스토어 데이터 보안 설문도 고친다 (Docs/스토어).
        /// </summary>
        public static bool LoginEnabled => false;

        /// <summary>앱 전체가 쓰는 로그인 서비스 (처음 쓸 때 현재 플랫폼 제공자로 만든다). 테스트는 새 인스턴스를 넣는다.</summary>
        public static AuthService Current
        {
            get => _current ?? (_current = CreateDefault());
            set => _current = value;
        }

        public static AuthService CreateDefault() =>
            new AuthService(new PlayerPrefsAuthStateStore(),
                AuthProviderSelector.CreateFor(Application.platform, Application.isEditor));

        private readonly IAuthStateStore _store;
        private readonly List<IAuthProvider> _providers;

        public AuthService(IAuthStateStore store, IEnumerable<IAuthProvider> providers)
        {
            _store = store ?? new MemoryAuthStateStore();
            _providers = providers != null ? new List<IAuthProvider>(providers) : new List<IAuthProvider>();
        }

        public IReadOnlyList<IAuthProvider> Providers => _providers;
        public AuthState State { get; private set; } = AuthState.Guest;
        public bool IsSignedIn => State == AuthState.SignedIn;
        public bool IsGuest => State == AuthState.Guest;

        /// <summary>로그인한 사용자 ID (게스트 = null).</summary>
        public string UserId { get; private set; }

        /// <summary>로그인한 제공자 (게스트 = null).</summary>
        public AuthProviderKind? SignedInProvider { get; private set; }

        /// <summary>마지막 안내 문구 종류.</summary>
        public AuthNotice LastNotice { get; private set; } = AuthNotice.None;

        /// <summary>자동 로그인을 이미 시도했는가.</summary>
        public bool AutoSignInAttempted { get; private set; }

        /// <summary>상태·안내 문구가 바뀌었다.</summary>
        public event Action Changed;

        public IAuthProvider FindProvider(AuthProviderKind kind)
        {
            foreach (var p in _providers)
                if (p != null && p.Kind == kind) return p;
            return null;
        }

        /// <summary>
        /// 앱 시작 시 자동 로그인. 저장된 로그인 정보가 있고 그 제공자가 이 기기에 있으면 창 없이 다시 로그인한다.
        /// 실패해도 게스트로 계속하며, 저장 정보는 남겨 다음 실행 때 다시 시도한다 (안내 문구 없음).
        /// </summary>
        public void TryAutoSignIn()
        {
            AutoSignInAttempted = true;
            if (State != AuthState.Guest) return;
            if (!_store.TryLoad(out var kind, out var savedId)) return;
            var provider = FindProvider(kind);
            if (provider == null) return;

            State = AuthState.SigningIn;
            Changed?.Invoke();
            provider.SignIn(true, result =>
            {
                if (result.IsSuccess) Apply(kind, result.UserId, AuthNotice.AutoSignedIn);
                else
                {
                    State = AuthState.Guest;
                    Changed?.Invoke();
                }
            });
        }

        /// <summary>로그인 버튼. 이미 로그인 중이거나 로그인됐으면 무시한다.</summary>
        public void SignIn(AuthProviderKind kind)
        {
            if (State != AuthState.Guest) return;
            var provider = FindProvider(kind);
            if (provider == null)
            {
                SetNotice(AuthNotice.Unavailable);
                return;
            }

            State = AuthState.SigningIn;
            Changed?.Invoke();
            provider.SignIn(false, result =>
            {
                if (result.IsSuccess)
                {
                    Apply(kind, result.UserId, AuthNotice.SignedIn);
                    return;
                }
                if (!string.IsNullOrEmpty(result.Detail))
                    Debug.Log($"[CatMergeTown] 로그인 {result.Status}: {result.Detail}");
                State = AuthState.Guest;
                SetNotice(NoticeFor(result.Status));
            });
        }

        /// <summary>로그아웃: 저장된 로그인 정보만 지운다 (로컬 진행 데이터는 남는다).</summary>
        public void SignOut()
        {
            if (State != AuthState.SignedIn) return;
            var provider = SignedInProvider.HasValue ? FindProvider(SignedInProvider.Value) : null;
            provider?.SignOut();
            _store.Clear();
            State = AuthState.Guest;
            UserId = null;
            SignedInProvider = null;
            SetNotice(AuthNotice.SignedOut);
        }

        /// <summary>안내 문구를 지운다 (설정 화면을 닫을 때).</summary>
        public void ClearNotice()
        {
            if (LastNotice == AuthNotice.None) return;
            SetNotice(AuthNotice.None);
        }

        public static AuthNotice NoticeFor(AuthResultStatus status)
        {
            switch (status)
            {
                case AuthResultStatus.Success: return AuthNotice.SignedIn;
                case AuthResultStatus.Cancelled: return AuthNotice.Cancelled;
                case AuthResultStatus.Unavailable: return AuthNotice.Unavailable;
                default: return AuthNotice.Failed;
            }
        }

        private void Apply(AuthProviderKind kind, string userId, AuthNotice notice)
        {
            _store.Save(kind, userId);
            State = AuthState.SignedIn;
            UserId = userId;
            SignedInProvider = kind;
            SetNotice(notice);
        }

        private void SetNotice(AuthNotice notice)
        {
            LastNotice = notice;
            Changed?.Invoke();
        }
    }

    /// <summary>앱 시작 시 자동 로그인 시도 (씬 수정 없이 첫 씬 로드 뒤 1회).</summary>
    internal static class AuthBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => AuthService.Current = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoSignIn()
        {
            if (AuthService.LoginEnabled) AuthService.Current.TryAutoSignIn();
        }
    }
}
