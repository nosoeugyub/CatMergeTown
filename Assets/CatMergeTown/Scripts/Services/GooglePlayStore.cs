using System;
using System.Collections.Generic;
using System.Linq;
using CatMergeTown.Economy;
using UnityEngine;
using UnityEngine.Purchasing;

namespace CatMergeTown.Services
{
    /// <summary>
    /// 구글 플레이 결제 (Unity IAP 5). 순서: 결제 → 영수증 서명 확인 → 지급 → 구글에 완료 알림.
    /// 중간에 앱이 꺼지면 완료를 알리지 않은 결제가 다음에 켤 때 다시 온다 (구매 복구).
    /// </summary>
    public sealed class GooglePlayStore : IPaymentStore
    {
        private readonly string _publicKey;
        private readonly StoreController _store;
        private readonly List<PendingOrder> _waiting = new List<PendingOrder>();
        private Func<string, string, bool> _deliver;
        private Action<PaymentResult> _done;
        private string _buying;
        private bool _connected;

        public bool Ready => _connected;
        public bool Busy => _done != null;

        public GooglePlayStore(string publicKey)
        {
            _publicKey = publicKey;
            _store = UnityIAPServices.StoreController();
            _store.OnStoreConnected += FetchProducts;
            _store.OnStoreDisconnected += d =>
            {
                _connected = false;
                Debug.LogWarning("[CMT-PAY] 연결 끊김: " + d.Message);
            };
            _store.OnProductsFetched += _ =>
            {
                _connected = true;
                _store.FetchPurchases(); // 완료하지 못한 지난 결제를 다시 받는다
            };
            _store.OnProductsFetchFailed += f => Debug.LogWarning("[CMT-PAY] 상품 정보를 받지 못했다: " + f.FailureReason);
            _store.OnPurchasesFetched += _ => { };
            _store.OnPurchasesFetchFailed += f => Debug.LogWarning("[CMT-PAY] 지난 구매 확인 실패: " + f.Message);
            _store.OnPurchasePending += OnPending;
            _store.OnPurchaseFailed += OnFailed;
            _store.OnPurchaseDeferred += order => { if (IdOf(order) == _buying) End(PaymentResult.Pending); };
            _store.OnPurchaseConfirmed += order =>
            {
                if (order is FailedOrder f) Debug.LogWarning($"[CMT-PAY] 완료 알림 실패 (다음에 다시): {f.FailureReason}");
            };
        }

        public async void Connect()
        {
            try { await _store.Connect(); }
            catch (Exception e) { Debug.LogWarning("[CMT-PAY] 상점 연결 실패: " + e.Message); }
        }

        private void FetchProducts()
        {
            var ids = ShopService.DefaultProducts.Where(p => p.PriceType == ShopPrice.Money).Select(p => p.Id).Append(StarterBundle.Product.Id).Concat(DevOffers.PaidIds).Distinct();
            _store.FetchProducts(ids.Select(id => new ProductDefinition(id, ProductType.Consumable)).ToList());
        }

        public string PriceText(string productId)
        {
            var meta = _store.GetProductById(productId)?.metadata;
            if (meta == null || string.IsNullOrEmpty(meta.localizedPriceString)) return null;
            return meta.isoCurrencyCode == "KRW" ? $"{meta.localizedPrice:N0}원" : meta.localizedPriceString;
        }

        public void Buy(string productId, Action<PaymentResult> done)
        {
            var product = _store.GetProductById(productId);
            if (product == null || !product.availableToPurchase || Busy)
            {
                done?.Invoke(PaymentResult.Failed);
                return;
            }
            _buying = productId;
            _done = done ?? (_ => { });
            _store.PurchaseProduct(product);
        }

        public void SetDelivery(Func<string, string, bool> deliver)
        {
            _deliver = deliver;
            if (deliver == null) return;
            var waiting = _waiting.ToArray();
            _waiting.Clear();
            foreach (var order in waiting) OnPending(order);
        }

        private static string IdOf(Order order) => order.CartOrdered?.Items()?.FirstOrDefault()?.Product?.definition?.id;

        private void OnPending(PendingOrder order)
        {
            if (_deliver == null) // 아직 게임 화면이 없다
            {
                _waiting.Add(order);
                return;
            }
            string id = IdOf(order);
            bool mine = id == _buying;
            if (!GoogleReceipt.TryVerify(order.Info.Receipt, _publicKey, Application.identifier, id, out var purchase, out string error))
            {
                // 지급도 완료 알림도 하지 않는다 → 진짜 결제였다면 구글이 3일 뒤 자동으로 환불한다
                Debug.LogError($"[CMT-PAY] {id} 영수증 확인 실패: {error}");
                if (mine) End(PaymentResult.Failed);
                return;
            }
            if (!_deliver(id, purchase.purchaseToken))
            {
                Debug.LogError($"[CMT-PAY] {id} 지급 실패 (다음에 다시)");
                if (mine) End(PaymentResult.Pending);
                return;
            }
            _store.ConfirmPurchase(order);
            if (mine) End(PaymentResult.Paid);
        }

        private void OnFailed(FailedOrder order)
        {
            Debug.Log($"[CMT-PAY] {IdOf(order)} 실패: {order.FailureReason}");
            End(order.FailureReason == PurchaseFailureReason.UserCancelled ? PaymentResult.Cancelled : PaymentResult.Failed);
        }

        private void End(PaymentResult result)
        {
            var done = _done;
            _done = null;
            _buying = null;
            done?.Invoke(result);
        }
    }
}
