using System;
using System.Collections.Generic;
using UnityEngine;

namespace EchoLocation.Game
{
    // No store (tests, or a platform without one): buying never succeeds.
    public sealed class NullPurchaseService : IPurchaseService
    {
        public void Init() { }

        public void SetProducts(IEnumerable<string> productIds) { }

        public string PriceOf(string productId) => null;

        public void Buy(string productId, Action<PurchaseOutcome> done)
        {
            Debug.Log($"Purchases: no store here, {productId} not bought");
            done?.Invoke(PurchaseOutcome.Unavailable);
        }

        public bool NeedsRestoreButton => false;

        public void Restore(Action<bool> done) => done?.Invoke(false);

        public event Action Changed
        {
            add { }
            remove { }
        }
    }
}
