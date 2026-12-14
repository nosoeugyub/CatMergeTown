using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace CatMergeTown.Economy
{
    public enum PaymentResult
    {
        /// <summary>돈이 나갔고 상품을 줬다.</summary>
        Paid,
        Cancelled,

        /// <summary>결제는 시작됐지만 아직 확정되지 않았다 (편의점 결제 등). 확정되면 나중에 지급된다.</summary>
        Pending,
        Failed,
    }

    /// <summary>실제 결제 창 (구글 플레이). SDK 코드는 CatMergeTown.Services 에 있고 게임은 이 자리만 안다.</summary>
    public interface IPaymentStore
    {
        /// <summary>상점에 연결됐고 영수증을 확인할 수 있어 지금 팔 수 있다.</summary>
        bool Ready { get; }
        bool Busy { get; }

        /// <summary>구글이 알려 준 현지 가격 문구. 모르면 null.</summary>
        string PriceText(string productId);

        void Buy(string productId, Action<PaymentResult> done);

        /// <summary>
        /// 지급 함수를 넣는다. 영수증 확인이 끝난 결제마다 부른다 (상품, 주문 번호).
        /// true 를 돌려줘야 구글에 "지급 완료"를 알린다. false 면 다음에 켤 때 다시 온다.
        /// </summary>
        void SetDelivery(Func<string, string, bool> deliver);
    }

    public static class Payments
    {
        /// <summary>실제 결제. 없으면 null (에디터·개발 빌드는 가짜 결제).</summary>
        public static IPaymentStore Store { get; set; }
    }

    /// <summary>이미 지급한 주문 번호. 같은 결제가 두 번 와도 한 번만 준다.</summary>
    public sealed class PurchaseLedger
    {
        public const string Key = "cmt.purchases";
        private const int Keep = 300;

        private readonly Func<string> _load;
        private readonly Action<string> _save;

        public PurchaseLedger(Func<string> load = null, Action<string> save = null)
        {
            _load = load ?? (() => PlayerPrefs.GetString(Key, ""));
            // 여기서 PlayerPrefs.Save 를 부르지 않는다: 바로 뒤 지급이 다이아와 함께 한 번에 저장한다.
            _save = save ?? (text => PlayerPrefs.SetString(Key, text));
        }

        public bool Contains(string orderId) => List().Contains(Hash(orderId));

        public void Add(string orderId)
        {
            var list = List();
            list.Add(Hash(orderId));
            if (list.Count > Keep) list.RemoveRange(0, list.Count - Keep);
            _save(string.Join(",", list));
        }

        private List<string> List()
        {
            string text = _load();
            return string.IsNullOrEmpty(text) ? new List<string>() : new List<string>(text.Split(','));
        }

        private static string Hash(string orderId)
        {
            using (var sha = SHA256.Create())
                return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(orderId ?? ""))).Substring(0, 22);
        }
    }
}
