using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Purchasing;

namespace EchoLocation.Game
{
    // Unity IAP 5 behind the seam: Google Play on Android, the App Store on
    // iOS, and Unity's fake store in the editor. Every pack is a one-time
    // (non-consumable) product, so the store itself remembers who owns what.
    public sealed class UnityIapPurchaseService : IPurchaseService
    {
        private StoreController _store;
        private bool _connected;
        private readonly HashSet<string> _wanted = new HashSet<string>();
        private readonly HashSet<string> _fetched = new HashSet<string>();
        private Action<PurchaseOutcome> _buyDone;

        public event Action Changed;

        public bool NeedsRestoreButton => Application.platform == RuntimePlatform.IPhonePlayer;

        public async void Init()
        {
            if (_store != null) return;
            _store = UnityIAPServices.StoreController();
            _store.OnStoreDisconnected += failure =>
            {
                _connected = false;
                Debug.LogWarning($"Purchases: store disconnected: {failure.message}");
            };
            _store.OnProductsFetched += products =>
            {
                foreach (var p in products) _fetched.Add(p.definition.id);
                // Owned products come back with the purchases, after the products are known.
                _store.FetchPurchases();
                Changed?.Invoke();
            };
            _store.OnProductsFetchFailed += failure => Debug.LogWarning($"Purchases: products not fetched: {failure.FailureReason}");
            _store.OnPurchasesFetched += OnPurchasesFetched;
            _store.OnPurchasesFetchFailed += failure => Debug.LogWarning($"Purchases: owned products not fetched: {failure.FailureReason}");
            _store.OnPurchasePending += OnPurchasePending;
            _store.OnPurchaseConfirmed += OnPurchaseConfirmed;
            _store.OnPurchaseFailed += OnPurchaseFailed;
            _store.OnPurchaseDeferred += _ => Finish(PurchaseOutcome.Pending);

            try
            {
                await _store.Connect();
                _connected = true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Purchases: store connection failed: {e.Message}");
                return;
            }
            FetchMissing();
        }

        public void SetProducts(IEnumerable<string> productIds)
        {
            foreach (var id in productIds)
                if (!string.IsNullOrEmpty(id)) _wanted.Add(id);
            FetchMissing();
        }

        private void FetchMissing()
        {
            if (!_connected) return;
            var defs = new List<ProductDefinition>();
            foreach (var id in _wanted)
                if (!_fetched.Contains(id)) defs.Add(new ProductDefinition(id, ProductType.NonConsumable));
            if (defs.Count > 0) _store.FetchProducts(defs);
        }

        public string PriceOf(string productId)
        {
            var product = _connected ? _store.GetProductById(productId) : null;
            return product != null && product.availableToPurchase ? product.metadata.localizedPriceString : null;
        }

        public void Buy(string productId, Action<PurchaseOutcome> done)
        {
            var product = _connected ? _store.GetProductById(productId) : null;
            if (product == null || !product.availableToPurchase)
            {
                // A tap while offline is the likely cause: try to connect for the next one.
                if (!_connected && _store != null) Reconnect();
                done?.Invoke(PurchaseOutcome.Unavailable);
                return;
            }
            if (_buyDone != null)
            {
                done?.Invoke(PurchaseOutcome.Pending);
                return;
            }
            _buyDone = done;
            _store.PurchaseProduct(product);
        }

        private async void Reconnect()
        {
            try
            {
                await _store.Connect();
                _connected = true;
                FetchMissing();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Purchases: store connection failed: {e.Message}");
            }
        }

        public void Restore(Action<bool> done)
        {
            if (!_connected)
            {
                done?.Invoke(false);
                return;
            }
            _store.RestoreTransactions((ok, error) =>
            {
                if (!ok) Debug.LogWarning($"Purchases: restore failed: {error}");
                _store.FetchPurchases();
                done?.Invoke(ok);
            });
        }

        // The pack is unlocked before the store is told the purchase is done,
        // so a crash in between can only make the store ask again, never lose it.
        private void OnPurchasePending(PendingOrder order)
        {
            Grant(order);
            _store.ConfirmPurchase(order);
            Finish(PurchaseOutcome.Bought);
        }

        private void OnPurchaseConfirmed(Order order)
        {
            if (order is FailedOrder failed)
                Debug.LogWarning($"Purchases: confirming failed: {failed.FailureReason} {failed.Details}");
        }

        private void OnPurchaseFailed(FailedOrder order)
        {
            if (order.FailureReason == PurchaseFailureReason.DuplicateTransaction)
            {
                // Already owned (bought on another phone, or a lost confirmation).
                Grant(order);
                Finish(PurchaseOutcome.Bought);
                return;
            }
            if (order.FailureReason != PurchaseFailureReason.UserCancelled)
                Debug.LogWarning($"Purchases: failed: {order.FailureReason} {order.Details}");
            Finish(order.FailureReason == PurchaseFailureReason.UserCancelled ? PurchaseOutcome.Cancelled : PurchaseOutcome.Failed);
        }

        private void OnPurchasesFetched(Orders orders)
        {
            foreach (var order in orders.ConfirmedOrders) Grant(order);
        }

        private void Grant(Order order)
        {
            bool any = false;
            foreach (var item in order.CartOrdered.Items())
            {
                string id = item.Product?.definition?.id;
                if (string.IsNullOrEmpty(id)) continue;
                if (PackOwnership.GrantProduct(id)) any = true;
            }
            if (any) Changed?.Invoke();
        }

        private void Finish(PurchaseOutcome outcome)
        {
            var done = _buyDone;
            _buyDone = null;
            done?.Invoke(outcome);
        }
    }
}
