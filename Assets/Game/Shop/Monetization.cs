using System.Collections.Generic;
using UnityEngine;

namespace EchoLocation.Game
{
    // The ad and store services, made once on first use. Phones get AdMob
    // and the real store; the editor gets Unity's fake store and a pretend
    // ad that always pays out; tests and batch runs get neither.
    public static class Monetization
    {
        private static IAdService _ads;
        private static IPurchaseService _purchases;

        public static IAdService Ads
        {
            get
            {
                Init();
                return _ads;
            }
        }

        public static IPurchaseService Purchases
        {
            get
            {
                Init();
                return _purchases;
            }
        }

        // Tests set these before anything asks.
        public static void Override(IAdService ads, IPurchaseService purchases)
        {
            _ads = ads;
            _purchases = purchases;
        }

        public static void Init()
        {
            if (_ads != null && _purchases != null) return;
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            _ads = _ads ?? new AdMobAdService();
            _purchases = _purchases ?? new UnityIapPurchaseService();
#else
            bool batch = Application.isBatchMode;
            _ads = _ads ?? new NullAdService(grant: Application.isEditor && !batch);
            _purchases = _purchases ?? (batch ? (IPurchaseService)new NullPurchaseService() : new UnityIapPurchaseService());
#endif
            _ads.Init();
            _purchases.Init();
            CloudLevels.RemoteChanged += AskStoreAboutPacks;
            AskStoreAboutPacks();
        }

        private static void AskStoreAboutPacks()
        {
            var ids = new List<string>();
            foreach (var pack in CloudLevels.Remote)
                if (pack.Product != null) ids.Add(pack.Product);
            _purchases.SetProducts(ids);
        }
    }
}
