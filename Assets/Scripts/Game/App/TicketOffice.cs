using System;
using System.Collections.Generic;
using Ironclad.Core;
using UnityEngine;

namespace Ironclad.Game
{
    public enum SaleResult { Paid, Cancelled, Failed }

    /// <summary>Whatever actually talks to the App Store: RevenueCat on a device, a pretend counter in the Editor.</summary>
    public interface ISaleCounter
    {
        /// <summary>Can sell right now (on a device: the App Store has answered with the products).</summary>
        bool Ready { get; }
        /// <summary>The App Store's price text in the player's currency, or null until known.</summary>
        string Fare(string productId);
        /// <summary>Calls back with the result and, when paid, the transaction id (otherwise a message for the player).</summary>
        void Sell(string productId, Action<SaleResult, string> done);
        /// <summary>Brings back the account's one-time purchases: how many came back, or -1 when the App Store couldn't be reached.</summary>
        void Reissue(Action<int> done);
        /// <summary>The account's transactions for settling pending purchases (null when they can't be read now).</summary>
        void Transactions(Action<List<PaidSlip>> done);
        /// <summary>Attaches purchases to the signed-in Apple id, or detaches them (null).</summary>
        void Attach(string userId);
    }

    /// <summary>
    /// Ironclad's ticket office: every real-money purchase passes through here. On a device the App Store sells by way
    /// of RevenueCat (the package defines IRONCLAD_REVENUECAT; TestFlight uses the sandbox). The Editor uses a pretend
    /// counter so the shop can be tried; a release build without a working store sells nothing and gives nothing.
    /// What a purchase gives is paid by <see cref="Railroad.Grant"/>, once per transaction; the purchase is entered as
    /// pending before the sheet opens, so one cut short by a crash or a lost connection is paid at the next look.
    /// </summary>
    public static class TicketOffice
    {
        static ISaleCounter _counter;
        static bool _selling;
        static int _sale;                 // which attempt holds the counter: an older one's late answer never frees a newer one
        static float _sellingSince;
        /// <summary>A purchase that has had no answer for this long no longer holds the counter, so a store that
        /// never calls back can't close the shop until the game is restarted. Its answer still settles it if it comes.</summary>
        const float StaleAfter = 300f;

        static ISaleCounter Counter
        {
            get
            {
                if (_counter == null)
                {
#if IRONCLAD_REVENUECAT
                    _counter = !Application.isEditor && RevenueCatCounter.HasKey ? RevenueCatCounter.Open() : (ISaleCounter)new PretendCounter();
#else
                    _counter = new PretendCounter();
#endif
                }
                return _counter;
            }
        }

        /// <summary>Opens the office once the save is loaded: prices start loading and anything owed is settled.</summary>
        public static void Wake()
        {
            SyncAccount();
            AppleKey.Turned -= SyncAccount;
            AppleKey.Turned += SyncAccount;
            GoogleKey.Turned -= SyncAccount;
            GoogleKey.Turned += SyncAccount;
        }

        static void SyncAccount()
        {
            // Whichever account the player signed in with, on either platform (one at a time).
            Counter.Attach(GoogleKey.Linked ? GoogleKey.OfficeId : AppleKey.Linked ? AppleKey.AppleUser : null);
        }

        /// <summary>The store the player buys through, as the shop's messages name it.</summary>
        public static string StoreName { get { return Application.platform == RuntimePlatform.Android ? "Google Play" : "the App Store"; } }

        /// <summary>Purchases here are pretend (the Editor).</summary>
        public static bool Testing { get { return Counter is PretendCounter; } }
        public static bool Staffed { get { return Counter.Ready; } }

        /// <summary>The price in the player's own currency; "..." until the App Store has said (the US price only
        /// on the pretend counter, where nothing is charged).</summary>
        public static string Fare(WareDef product)
        {
            string shown = Counter.Fare(product.Id);
            if (!string.IsNullOrEmpty(shown)) return shown;
            return Testing ? product.ListPrice : "...";
        }

        public static void Book(WareDef product, Action<bool, string> done)
        {
            var sim = IroncladGame.Rules;
            if (!Staffed) { PlayStats.Jot("Purchase.failed", ("Purchase.product", product.Id), ("Purchase.reason", "storeUnavailable")); done(false, "The shop can't reach " + StoreName + " right now. Check your connection and try again."); return; }
            if (_selling && Time.realtimeSinceStartup - _sellingSince < StaleAfter) { done(false, "A purchase is already under way"); return; }
            if (product.OneOff && sim.Holds(product.Id)) { done(false, "You already own this"); return; }
            if (!sim.Buyable(product)) { done(false, product.Id == Railroad.StockingWare && sim.StockingBought ? "You've had your Stocking this Christmas" : "Not on sale right now"); return; }

            _selling = true;
            _sellingSince = Time.realtimeSinceStartup;
            int mine = ++_sale;
            int ticket = sim.OpenSale(product.Id);      // this attempt: its answer closes this entry, never an earlier one
            IroncladGame.Instance.Save();
            PlayStats.Jot("Purchase.started", ("Purchase.product", product.Id));
            Counter.Sell(product.Id, (result, detail) =>
            {
                if (_sale == mine) _selling = false;
                var now = IroncladGame.Rules;
                bool granted = false;
                string message = detail;
                if (result == SaleResult.Paid)
                {
                    granted = now.Fulfil(product.Id, detail, ticket: ticket);
                    if (granted)
                    {
                        PlayStats.Jot("Purchase.completed", ("Purchase.product", product.Id));
                        message = Testing ? product.Name + " added (test purchase)" : product.Name + " added. Thank you!";
                    }
                    else
                    {
                        now.CloseSale(ticket);
                        message = "Already delivered";
                        PlayStats.Jot("Purchase.alreadyDelivered", ("Purchase.product", product.Id));
                    }
                }
                else if (result == SaleResult.Cancelled) { now.CloseSale(ticket); PlayStats.Jot("Purchase.cancelled", ("Purchase.product", product.Id)); }
                else
                {
                    PlayStats.Jot("Purchase.failed", ("Purchase.product", product.Id), ("Purchase.reason", Trouble(detail)));
                    Settle();   // the App Store may have charged anyway (dropped connection, Ask to Buy): keep it pending
                }
                IroncladGame.Instance.Save();
                done(granted, message);
            });
        }

        /// <summary>What went wrong with a sale, as one fixed word: the store's own text stays on the phone.</summary>
        static string Trouble(string said)
        {
            var w = (said ?? "").ToLowerInvariant();
            if (w.Length == 0) return "unknown";
            if (w.Contains("network") || w.Contains("connect") || w.Contains("internet") || w.Contains("offline") || w.Contains("timed out")) return "network";
            if (w.Contains("pending") || w.Contains("deferred") || w.Contains("approv") || w.Contains("ask to buy")) return "pending";
            if (w.Contains("not allowed") || w.Contains("restrict") || w.Contains("permission")) return "notAllowed";
            if (w.Contains("already") || w.Contains("owned")) return "alreadyOwned";
            if (w.Contains("unavailable") || w.Contains("not available") || w.Contains("product")) return "productUnavailable";
            if (w.Contains("payment") || w.Contains("billing") || w.Contains("declin")) return "payment";
            return "other";
        }

        public static void Reissue(Action<string> done)
        {
            PlayStats.Jot("Purchase.restorePressed");
            Counter.Reissue(count =>
            {
                if (count < 0) PlayStats.Jot("Purchase.restoreFailed");
                else PlayStats.Jot("Purchase.restored", ("Purchase.count", count.ToString(System.Globalization.CultureInfo.InvariantCulture)));
                if (count > 0) IroncladGame.Instance.Save();
                if (count < 0) done("Couldn't reach " + StoreName + ". Try again in a moment.");
                else if (count == 0) done("Nothing to restore: one-time purchases you own are already here");
                else done(count == 1 ? "1 purchase restored" : count + " purchases restored");
            });
        }

        /// <summary>Asks for the account's transactions if any purchase is still pending.</summary>
        public static void Settle()
        {
            var sim = IroncladGame.Rules;
            if (sim != null && sim.SalesOpen) Counter.Transactions(HandOver);
        }

        /// <summary>Pays out pending purchases found among these transactions, and says so.</summary>
        public static void HandOver(List<PaidSlip> transactions)
        {
            var sim = IroncladGame.Rules;
            if (sim == null || transactions == null || !sim.SalesOpen) return;
            var arrived = sim.SquareBooks(transactions);
            IroncladGame.Instance.Save();
            if (arrived.Count > 0) PlayStats.Jot("Purchase.reconciled", ("Purchase.count", arrived.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)));
            if (arrived.Count > 0 && Cab.Instance != null) Cab.Instance.Wire("Your purchase arrived: " + string.Join(", ", arrived));
        }
    }

    /// <summary>The Editor's (and development builds') counter: pretend purchases. Never gives anything in a release build.</summary>
    public sealed class PretendCounter : ISaleCounter
    {
        static bool Open { get { return Application.isEditor || Debug.isDebugBuild; } }
        public bool Ready { get { return Open; } }
        public string Fare(string productId) { return null; }

        public void Sell(string productId, Action<SaleResult, string> done)
        {
            if (Open) done(SaleResult.Paid, "pretend-" + Guid.NewGuid().ToString("N"));
            else done(SaleResult.Cancelled, "The shop isn't open yet");
        }

        public void Reissue(Action<int> done) { done(0); }
        public void Transactions(Action<List<PaidSlip>> done) { done(new List<PaidSlip>()); }
        public void Attach(string userId) { }
    }

#if IRONCLAD_REVENUECAT
    /// <summary>
    /// The App Store (or Google Play on Android) through RevenueCat. Products are bought and restored by id
    /// (<see cref="Railroad.Products"/>), so no entitlements or offerings are set up in RevenueCat. Google Play's
    /// products must use the same ids, and the ones bought once must be marked non-consumable in RevenueCat (it
    /// consumes Play purchases otherwise, and Restore couldn't bring them back).
    /// </summary>
    public sealed class RevenueCatCounter : ISaleCounter
    {
        /// <summary>RevenueCat project Ironclad, the public SDK keys (made to ship inside the app): App Store (appl_) and
        /// Google Play (goog_). Purchases picks the one for the platform it runs on.</summary>
        const string AppStoreKey = "appl_vLWYgGajJSLKQiUhqIiyAEaFfTA", PlayStoreKey = "goog_mWIBBPFlOCgHliAvMzYvkXohRkf";
#if UNITY_ANDROID
        const string PublicKey = PlayStoreKey, KeyKind = "goog_";
#else
        const string PublicKey = AppStoreKey, KeyKind = "appl_";
#endif
        public static bool HasKey { get { return PublicKey.StartsWith(KeyKind, StringComparison.Ordinal); } }

        static readonly DateTime UnixStart = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        const float AskPricesAgainAfter = 15f;

        Purchases _sdk;
        bool _live;                       // Purchases sets itself up in its own Start(); nothing works before
        bool _userWaiting; string _waitingUser;
        bool _haveProducts;
        float _askedPricesAt = float.NegativeInfinity;
        readonly Dictionary<string, string> _prices = new Dictionary<string, string>();

        public static RevenueCatCounter Open()
        {
            var counter = new RevenueCatCounter();
            var host = new GameObject("App Store");
            UnityEngine.Object.DontDestroyOnLoad(host);
            host.SetActive(false);   // so Purchases reads these settings before its Awake
            counter._sdk = host.AddComponent<Purchases>();
            counter._sdk.revenueCatAPIKeyApple = AppStoreKey;
            counter._sdk.revenueCatAPIKeyGoogle = PlayStoreKey;
            counter._sdk.useRuntimeSetup = false;
            counter._sdk.productIdentifiers = ProductIds();
            counter._sdk.listener = host.AddComponent<Redelivery>();
            host.AddComponent<Starter>().Counter = counter;
            host.SetActive(true);
            return counter;
        }

        static string[] ProductIds()
        {
            var ids = new string[Railroad.Wares.Count];
            for (int i = 0; i < ids.Length; i++) ids[i] = Railroad.Wares[i].Id;
            return ids;
        }

        /// <summary>One frame after Purchases has configured itself: hand over the waiting account and load prices.</summary>
        sealed class Starter : MonoBehaviour
        {
            public RevenueCatCounter Counter;

            System.Collections.IEnumerator Start()
            {
                yield return null;
                Counter._live = true;
                if (Counter._userWaiting) Counter.Attach(Counter._waitingUser);
                else TicketOffice.Settle();
                Counter.AskPrices();
            }
        }

        /// <summary>The App Store hands back transactions it couldn't finish (a crash mid-purchase) at launch.</summary>
        sealed class Redelivery : Purchases.UpdatedCustomerInfoListener
        {
            public override void CustomerInfoReceived(Purchases.CustomerInfo info)
            {
                var sim = IroncladGame.Rules;
                if (sim != null && sim.SalesOpen) TicketOffice.HandOver(Transactions(info));
            }
        }

        static List<PaidSlip> Transactions(Purchases.CustomerInfo info)
        {
            if (info?.NonSubscriptionTransactions == null) return null;
            var list = new List<PaidSlip>();
            foreach (var t in info.NonSubscriptionTransactions)
                if (t != null) list.Add(new PaidSlip(t.ProductIdentifier, t.TransactionIdentifier, (t.PurchaseDate.ToUniversalTime() - UnixStart).TotalSeconds));
            return list;
        }

        /// <summary>While the products haven't arrived (the first ask may have been offline), asks again now and then.</summary>
        public bool Ready
        {
            get
            {
                if (!_haveProducts && _live && Time.realtimeSinceStartup - _askedPricesAt > AskPricesAgainAfter) AskPrices();
                return _haveProducts;
            }
        }

        void AskPrices()
        {
            _askedPricesAt = Time.realtimeSinceStartup;
            _sdk.GetProducts(ProductIds(), (products, error) =>
            {
                if (error != null) { Debug.LogWarning("[Ironclad] App Store products: " + error.Message); return; }
                foreach (var p in products) _prices[p.Identifier] = p.PriceString;
                _haveProducts = products.Count > 0;
            }, "inapp");
        }

        public string Fare(string productId) { return _prices.TryGetValue(productId, out string shown) ? shown : null; }

        public void Sell(string productId, Action<SaleResult, string> done)
        {
            if (!_live) { done(SaleResult.Cancelled, "The shop is still loading. Try again in a moment."); return; }
            _sdk.PurchaseProduct(productId, result =>
            {
                if (result.UserCancelled) { done(SaleResult.Cancelled, "Purchase cancelled"); return; }
                if (result.Error != null) { done(SaleResult.Failed, result.Error.Message); return; }
                string id = result.StoreTransaction?.TransactionIdentifier;
                if (string.IsNullOrEmpty(id)) id = NewestFor(productId, Transactions(result.CustomerInfo));
                done(SaleResult.Paid, string.IsNullOrEmpty(id) ? "rc-" + Guid.NewGuid().ToString("N") : id);
            }, "inapp");
        }

        /// <summary>The account's latest transaction for a product, when the purchase result didn't name one.</summary>
        static string NewestFor(string productId, List<PaidSlip> all)
        {
            if (all == null) return null;
            string id = null; double at = double.NegativeInfinity;
            foreach (var r in all)
                if (r.Ware == productId && r.At > at) { at = r.At; id = r.Serial; }
            return id;
        }

        public void Transactions(Action<List<PaidSlip>> done)
        {
            if (!_live) { done(null); return; }
            _sdk.GetCustomerInfo((info, error) =>
            {
                if (error != null) { Debug.LogWarning("[Ironclad] App Store customer: " + error.Message); done(null); return; }
                done(Transactions(info));
            });
        }

        string _attached;     // the account last asked for: a late answer for any other is ignored

        public void Attach(string userId)
        {
            if (!_live) { _waitingUser = userId; _userWaiting = true; return; }
            _userWaiting = false;
            _attached = userId;
            if (string.IsNullOrEmpty(userId)) { LeaveAccount(); return; }
            _sdk.LogIn(userId, (info, created, error) =>
            {
                if (error != null) { Debug.LogWarning("[Ironclad] App Store sign-in: " + error.Message); return; }
                if (_attached != userId) return;      // signed out, switched or deleted while RevenueCat answered
                // Pending purchases first: a pack waiting for its receipt is paid in full (gems and steel), then
                // whatever else the account owns comes back.
                TicketOffice.HandOver(Transactions(info));
                var sim = IroncladGame.Rules;
                if (sim != null && sim.ReissueHeld(info.AllPurchasedProductIdentifiers) > 0) IroncladGame.Instance.Save();
            });
        }

        /// <summary>RevenueCat refuses to log out an anonymous user, so only a named one is logged out.</summary>
        void LeaveAccount()
        {
            // The current user, not the original one: a named account can carry an anonymous original id after aliasing.
            if (_sdk.IsAnonymous()) return;
            _sdk.LogOut((_, e) => { if (e != null) Debug.LogWarning("[Ironclad] App Store sign-out: " + e.Message); });
        }

        public void Reissue(Action<int> done)
        {
            if (!_live) { done(-1); return; }
            _sdk.RestorePurchases((info, error) =>
            {
                if (error != null) { Debug.LogWarning("[Ironclad] App Store restore: " + error.Message); done(-1); return; }
                TicketOffice.HandOver(Transactions(info));      // a pending pack is delivered whole before ownership is restored
                done(IroncladGame.Rules.ReissueHeld(info.AllPurchasedProductIdentifiers));
            });
        }
    }
#endif
}
