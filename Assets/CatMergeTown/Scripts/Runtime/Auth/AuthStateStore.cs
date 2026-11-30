using System;
using UnityEngine;

namespace CatMergeTown.Auth
{
    /// <summary>
    /// 로그인 정보 저장소 (T-056). 진행 저장 파일(save.json)과 따로 둔다 —
    /// 로그인·로그아웃·실패가 게임 진행 데이터를 건드리지 않게 하기 위해서다.
    /// </summary>
    public interface IAuthStateStore
    {
        /// <summary>저장된 로그인 정보. 없으면 false.</summary>
        bool TryLoad(out AuthProviderKind provider, out string userId);

        void Save(AuthProviderKind provider, string userId);

        /// <summary>저장된 로그인 정보를 지운다 (로그아웃).</summary>
        void Clear();
    }

    /// <summary>기기에 저장 (PlayerPrefs).</summary>
    public sealed class PlayerPrefsAuthStateStore : IAuthStateStore
    {
        public const string ProviderKey = "CatMergeTown.AuthProvider";
        public const string UserIdKey = "CatMergeTown.AuthUserId";

        public bool TryLoad(out AuthProviderKind provider, out string userId)
        {
            provider = default;
            userId = PlayerPrefs.GetString(UserIdKey, "");
            if (string.IsNullOrEmpty(userId)) return false;
            return Enum.TryParse(PlayerPrefs.GetString(ProviderKey, ""), out provider);
        }

        public void Save(AuthProviderKind provider, string userId)
        {
            PlayerPrefs.SetString(ProviderKey, provider.ToString());
            PlayerPrefs.SetString(UserIdKey, userId ?? "");
            PlayerPrefs.Save();
        }

        public void Clear()
        {
            PlayerPrefs.DeleteKey(ProviderKey);
            PlayerPrefs.DeleteKey(UserIdKey);
            PlayerPrefs.Save();
        }
    }

    /// <summary>메모리 저장소 (테스트용). 같은 인스턴스로 AuthService 를 새로 만들면 "앱 재실행"과 같다.</summary>
    public sealed class MemoryAuthStateStore : IAuthStateStore
    {
        public bool HasValue;
        public AuthProviderKind Provider;
        public string UserId;

        public bool TryLoad(out AuthProviderKind provider, out string userId)
        {
            provider = Provider;
            userId = UserId;
            return HasValue && !string.IsNullOrEmpty(UserId);
        }

        public void Save(AuthProviderKind provider, string userId)
        {
            HasValue = true;
            Provider = provider;
            UserId = userId;
        }

        public void Clear()
        {
            HasValue = false;
            Provider = default;
            UserId = null;
        }
    }
}
