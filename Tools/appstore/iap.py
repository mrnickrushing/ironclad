#!/usr/bin/env python3
"""Ironclad's in-app purchases in App Store Connect (Codemagic workflow `ironclad-iap`/`ironclad-setup`, train app).

    python3 Tools/appstore/iap.py

Each entry of CATALOGUE (the same ids, names and prices as Railroad.Wares) is brought to this state, touching only what
differs: the product exists; it has en-US wording; it has a price (set in the USA; other storefronts follow Apple's
equivalents); it is sold everywhere; and it carries the review picture, docs/appstore/iap_review.png (or the file or
URL in IAP_SCREENSHOT), replaced when its checksum differs. A picture Apple is still processing is left alone.
"""
import os
import sys
from collections import namedtuple

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from connect import ApiError, Connect, doc, md5  # noqa: E402

Product = namedtuple("Product", "pid kind usd title blurb")
CATALOGUE = [
    Product("ironclad.gems.small", "CONSUMABLE", "1.99", "Pouch of Gems", "100 gems"),
    Product("ironclad.gems.medium", "CONSUMABLE", "4.99", "Strongbox of Gems", "300 gems"),
    Product("ironclad.gems.large", "CONSUMABLE", "9.99", "Mail Sack of Gems", "700 gems"),
    Product("ironclad.gems.huge", "CONSUMABLE", "19.99", "Boxcar of Gems", "1,600 gems"),
    Product("ironclad.starter", "NON_CONSUMABLE", "2.99", "Fireman's Pack", "250 gems and steel for the workshop"),
    Product("ironclad.doubler", "NON_CONSUMABLE", "7.99", "Rolling Mill", "All steel doubled, for good"),
    Product("ironclad.pass", "NON_CONSUMABLE", "4.99", "Conductor's Pass", "Ad rewards without the ad"),
    Product("ironclad.depot", "NON_CONSUMABLE", "3.99", "Night Shift", "The depot works 4 more hours"),
    # Christmas (sold in the game from 1 to 26 December only; Railroad.Yule.cs).
    Product("ironclad.yule.livery", "NON_CONSUMABLE", "2.99", "Candlelight Express", "Christmas livery and 150 gems"),
    Product("ironclad.yule.stocking", "CONSUMABLE", "0.99", "Christmas Stocking", "120 gems and steel"),
]


def review_picture(pid=""):
    where = os.environ.get("IAP_SCREENSHOT")
    if not where:
        # The Christmas products show the Christmas card, where they are sold.
        return doc("docs/appstore/christmas/iap_review.png" if pid.startswith("ironclad.yule.") else "docs/appstore/iap_review.png")
    if where.startswith("http"):
        import urllib.request
        with urllib.request.urlopen(where) as reply:
            return reply.read()
    with open(where, "rb") as f:
        return f.read()


class Shelf:
    """The app's purchases, put in order one product at a time."""

    def __init__(self, api, app):
        self.api, self.app = api, app
        self.listed = {p["attributes"]["productId"]: p["id"] for p in api.all("/v1/apps/%s/inAppPurchasesV2?limit=200" % app)}
        self._territories = None
        self._pictures = {}

    def territories(self):
        if self._territories is None:
            self._territories = [{"type": "territories", "id": t["id"]} for t in self.api.all("/v1/territories?limit=200")]
        return self._territories

    def picture(self, pid):
        if pid not in self._pictures:
            self._pictures[pid] = review_picture(pid)
        return self._pictures[pid]

    def product(self, p):
        if p.pid in self.listed:
            print("%s (have it)" % p.pid)
            return self.listed[p.pid]
        made = self.api.post("/v2/inAppPurchases", "inAppPurchases",
                             {"name": p.title, "productId": p.pid, "inAppPurchaseType": p.kind, "familySharable": False},
                             {"app": {"type": "apps", "id": self.app}})
        print("%s made: %s" % (p.pid, made["id"]))
        return made["id"]

    def wording(self, iap, p):
        texts = {t["attributes"]["locale"]: t for t in self.api.all("/v2/inAppPurchases/%s/inAppPurchaseLocalizations?limit=50" % iap)}
        en = texts.get("en-US")
        if en is None:
            self.api.post("/v1/inAppPurchaseLocalizations", "inAppPurchaseLocalizations",
                          {"locale": "en-US", "name": p.title, "description": p.blurb},
                          {"inAppPurchaseV2": {"type": "inAppPurchases", "id": iap}})
            print("   wording added")
        elif (en["attributes"].get("name"), en["attributes"].get("description")) != (p.title, p.blurb):
            try:
                self.api.patch("/v1/inAppPurchaseLocalizations", "inAppPurchaseLocalizations", en["id"], {"name": p.title, "description": p.blurb})
                print("   wording brought up to date")
            except ApiError as e:
                if e.status != 409 or "UNMODIFIABLE" not in str(e.body):
                    raise
                print("   wording is locked by Apple in this state (change it on App Store Connect); left as it is")

    def price(self, iap, p):
        schedule = self.api.get("/v2/inAppPurchases/%s/iapPriceSchedule?include=manualPrices" % iap, missing_ok=True)
        if schedule and schedule.get("included"):
            return
        points = self.api.all("/v2/inAppPurchases/%s/pricePoints?filter[territory]=USA&limit=200" % iap)
        point = next((pt["id"] for pt in points if pt["attributes"]["customerPrice"] == p.usd), None)
        if point is None:
            raise SystemExit("Apple offers no $%s price point for %s" % (p.usd, p.pid))
        self.api.post("/v1/inAppPurchasePriceSchedules", "inAppPurchasePriceSchedules", None, {
            "inAppPurchase": {"type": "inAppPurchases", "id": iap},
            "baseTerritory": {"type": "territories", "id": "USA"},
            "manualPrices": [{"type": "inAppPurchasePrices", "id": "${usd}"}],
        }, included=[{"type": "inAppPurchasePrices", "id": "${usd}", "attributes": {"startDate": None}, "relationships": {
            "inAppPurchaseV2": {"data": {"type": "inAppPurchases", "id": iap}},
            "inAppPurchasePricePoint": {"data": {"type": "inAppPurchasePricePoints", "id": point}}}}])
        print("   priced at $%s in the USA" % p.usd)

    def sold_everywhere(self, iap):
        have = self.api.get("/v2/inAppPurchases/%s/inAppPurchaseAvailability" % iap, missing_ok=True)
        if have and have.get("data"):
            return
        self.api.post("/v1/inAppPurchaseAvailabilities", "inAppPurchaseAvailabilities", {"availableInNewTerritories": True}, {
            "inAppPurchase": {"type": "inAppPurchases", "id": iap}, "availableTerritories": self.territories()})
        print("   on sale in %d territories" % len(self.territories()))

    def review_shot(self, iap, pid):
        png = self.picture(pid)
        current = (self.api.get("/v2/inAppPurchases/%s/appStoreReviewScreenshot" % iap, missing_ok=True) or {}).get("data")
        if current:
            info = current.get("attributes", {})
            state = (info.get("assetDeliveryState") or {}).get("state")
            sum_ = info.get("sourceFileChecksum")
            if state not in ("FAILED", "AWAITING_UPLOAD") and (not sum_ or sum_ == md5(png)):
                if state != "COMPLETE":
                    print("   review picture: Apple is still processing it (%s)" % state)
                return
            try:
                self.api.delete("/v1/inAppPurchaseAppStoreReviewScreenshots/" + current["id"])
            except ApiError as e:
                if e.status != 409:
                    raise
                print("   review picture is locked by Apple in this state (replace it on App Store Connect); left as it is")
                return
        self.api.send_file("/v1/inAppPurchaseAppStoreReviewScreenshots", "inAppPurchaseAppStoreReviewScreenshots",
                           {"fileName": "iap_review.png", "fileSize": len(png)},
                           {"inAppPurchaseV2": {"type": "inAppPurchases", "id": iap}},
                           png, "/v1/inAppPurchaseAppStoreReviewScreenshots")
        print("   review picture sent (%d bytes)" % len(png))


def main():
    api = Connect()
    app = api.app()
    shelf = Shelf(api, app)
    for p in CATALOGUE:
        if len(p.title) > 30 or len(p.blurb) > 45:
            raise SystemExit("%s: Apple allows 30 characters of name and 45 of description" % p.pid)
        iap = shelf.product(p)
        shelf.wording(iap, p)
        shelf.price(iap, p)
        shelf.sold_everywhere(iap)
        shelf.review_shot(iap, p.pid)
    print("IAP done")
    for item in api.all("/v1/apps/%s/inAppPurchasesV2?limit=200" % app):
        a = item["attributes"]
        print("IAP", a["productId"], a["inAppPurchaseType"], a.get("state"))


if __name__ == "__main__":
    main()
