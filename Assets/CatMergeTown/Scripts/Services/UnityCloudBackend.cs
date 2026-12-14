using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CatMergeTown.Cloud;
using Unity.Services.Authentication;
using Unity.Services.CloudSave;
using Unity.Services.Core;
using UnityEngine;

namespace CatMergeTown.Services
{
    /// <summary>
    /// 유니티 클라우드 저장 + 유니티 인증.
    /// 구글 플레이 게임즈가 되면 그 계정으로(앱을 지우거나 폰을 바꿔도 이어짐), 안 되면 이 기기 전용 익명 계정으로 들어간다.
    /// </summary>
    public sealed class UnityCloudBackend : ICloudBackend
    {
        private const string SaveKey = "game_save";
        private readonly string _webClientId;

        public bool IsRecoverable { get; private set; }

        public UnityCloudBackend(string webClientId) => _webClientId = webClientId;

        public async Task SignInAsync()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized) await UnityServices.InitializeAsync();
            var auth = AuthenticationService.Instance;
            if (auth.IsSignedIn && IsRecoverable) return;

            string code = await PlayGames.RequestAuthCodeAsync(_webClientId);
            if (code == null)
            {
                if (!auth.IsSignedIn) await auth.SignInAnonymouslyAsync();
                return;
            }
            if (!auth.IsSignedIn && !auth.SessionTokenExists)
            {
                await auth.SignInWithGooglePlayGamesAsync(code); // 새로 깐 폰: 있던 계정을 찾는다
                IsRecoverable = true;
                return;
            }
            if (!auth.IsSignedIn) await auth.SignInAnonymouslyAsync(); // 이 기기에서 쓰던 계정
            try
            {
                await auth.LinkWithGooglePlayGamesAsync(code);
            }
            catch (AuthenticationException e) when (e.ErrorCode == AuthenticationErrorCodes.AccountAlreadyLinked)
            {
                // 이 구글 계정은 이미 서버 계정이 있다(대부분 바로 이 계정). 인증 코드는 한 번만 쓸 수 있어 새로 받는다.
                code = await PlayGames.RequestAuthCodeAsync(_webClientId);
                if (code == null) return;
                auth.SignOut();
                await auth.SignInWithGooglePlayGamesAsync(code);
            }
            IsRecoverable = true;
        }

        public async Task<string> LoadAsync()
        {
            var data = await CloudSaveService.Instance.Data.Player.LoadAsync(new HashSet<string> { SaveKey });
            return data.TryGetValue(SaveKey, out var item) ? item.Value.GetAsString() : null;
        }

        public Task SaveAsync(string json) =>
            CloudSaveService.Instance.Data.Player.SaveAsync(new Dictionary<string, object> { { SaveKey, json } });

        public async Task DeleteAccountAsync()
        {
            await CloudSaveService.Instance.Data.Player.DeleteAllAsync();
            await AuthenticationService.Instance.DeleteAccountAsync();
            IsRecoverable = false;
        }
    }

    /// <summary>구글 플레이 게임즈 v2 다리 (Plugins/Android/CmtPlayGames.androidlib). 웹 클라이언트 ID 가 비어 있으면 쓰지 않는다.</summary>
    internal static class PlayGames
    {
        private const string JavaClass = "com.nosoeugyub.catmergetown.playgames.CmtPlayGames";

        /// <summary>서버 인증 코드. 설정이 없거나 유저가 플레이 게임즈를 안 쓰면 null.</summary>
        public static Task<string> RequestAuthCodeAsync(string webClientId)
        {
            var done = new TaskCompletionSource<string>();
            if (string.IsNullOrWhiteSpace(webClientId))
            {
                done.SetResult(null);
                return done.Task;
            }
            var main = SynchronizationContext.Current;
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var bridge = new AndroidJavaClass(JavaClass))
                    bridge.CallStatic("requestAuthCode", activity, webClientId, new Callback((code, error) => main.Post(_ =>
                    {
                        if (!string.IsNullOrEmpty(error)) Debug.Log("[CMT-CLOUD] 플레이 게임즈 없이 계속: " + error);
                        done.TrySetResult(string.IsNullOrEmpty(code) ? null : code);
                    }, null)));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[CMT-CLOUD] 플레이 게임즈 다리 오류: " + e.Message);
                done.TrySetResult(null);
            }
            return done.Task;
        }

        private sealed class Callback : AndroidJavaProxy
        {
            private readonly Action<string, string> _done;
            public Callback(Action<string, string> done) : base(JavaClass + "$Callback") => _done = done;

            // Java: void onResult(String code, String error)
            [UnityEngine.Scripting.Preserve]
            public void onResult(string code, string error) => _done(code, error);
        }
    }
}
