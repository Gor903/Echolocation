using System;
using System.Collections.Generic;

namespace EchoLocation.Game
{
    public enum PurchaseOutcome
    {
        Bought,
        Cancelled,
        Pending,      // the store is waiting on payment (or a parent's approval); it unlocks when it clears
        Failed,
        Unavailable,  // no store connection, or the product isn't set up in the store
    }

    // The purchase seam, so the game builds, runs and tests with no store.
    // Bought products are recorded in PackOwnership, which the game reads.
    public interface IPurchaseService
    {
        void Init();

        // Product ids to ask the store about (one per paid pack).
        void SetProducts(IEnumerable<string> productIds);

        // The store's price in the player's currency ("$0.99"), or null before the store answers.
        string PriceOf(string productId);

        void Buy(string productId, Action<PurchaseOutcome> done);

        // The App Store needs a visible "restore purchases"; Google Play restores by itself.
        bool NeedsRestoreButton { get; }

        void Restore(Action<bool> done);

        // Prices arrived or a product became owned.
        event Action Changed;
    }
}
