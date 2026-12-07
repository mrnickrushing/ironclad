#!/usr/bin/env python3
"""Ironclad's App Store page, written from docs/appstore/listing.json (Codemagic workflows `ironclad-setup` and
`ironclad-screenshots`, train app). STORE_ONLY=screenshots (or any step names, comma separated) limits the run.

    python3 Tools/appstore/listing.py

Steps, each reported on its own so one failure doesn't stop the rest: categories, rights (third-party content),
app text (subtitle, privacy policy), age rating, copyright, page text (description, keywords, promotion, links), price
(free, if none is set), territories (all but China mainland, if none are set) and screenshots (the sets in
listing.json, swapped only when the pictures differ). App Privacy, the build, review contact and Submit stay on the
website.
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from connect import Connect, Steps, doc, md5  # noqa: E402
import json  # noqa: E402

OPEN = {"PREPARE_FOR_SUBMISSION", "DEVELOPER_REJECTED", "REJECTED", "METADATA_REJECTED", "INVALID_BINARY"}
# Rating questions Ironclad answers "no"/"none" without listing them; and ones this script never sets.
YES_NO = {"gambling", "unrestrictedWebAccess", "lootBox", "seventeenPlus", "advertising", "ageAssurance",
          "healthOrWellnessTopics", "messagingAndChat", "parentalControls", "userGeneratedContent", "socialMedia"}
LEVELS = {"NONE", "INFREQUENT_OR_MILD", "FREQUENT_OR_INTENSE"}
NOT_OURS = {"kidsAgeBand", "ageRatingOverride", "ageRatingOverrideV2", "koreaAgeRatingOverride", "developerAgeRatingInfoUrl"}


def state_of(item):
    a = item["attributes"]
    return a.get("state") or a.get("appStoreState") or a.get("appVersionState")


class Page:
    def __init__(self, api, spec):
        self.api, self.spec = api, spec
        self.app = api.app()
        infos = api.all("/v1/apps/%s/appInfos" % self.app)
        self.info = next((i for i in infos if state_of(i) in OPEN), infos[0])
        versions = api.all("/v1/apps/%s/appStoreVersions?filter[platform]=IOS&limit=20" % self.app)
        self.version = next((v for v in versions if state_of(v) in OPEN), None)
        if self.version is None:
            raise SystemExit("No iOS version is open for editing: " + ", ".join(
                "%s %s" % (v["attributes"]["versionString"], state_of(v)) for v in versions))
        print("editing version", self.version["attributes"]["versionString"], state_of(self.version))
        self._page_text = None

    def categories(self):
        keys = ("primaryCategory", "primarySubcategoryOne", "primarySubcategoryTwo", "secondaryCategory")
        chosen = {k: {"type": "appCategories", "id": self.spec[k]} for k in keys if self.spec.get(k)}
        self.api.patch("/v1/appInfos", "appInfos", self.info["id"], relations=chosen)
        print("  " + " / ".join(c["id"] for c in chosen.values()))

    def rights(self):
        self.api.patch("/v1/apps", "apps", self.app, {"contentRightsDeclaration": self.spec["contentRightsDeclaration"]})

    def app_text(self):
        words = {"name": self.spec["name"], "subtitle": self.spec["subtitle"], "privacyPolicyUrl": self.spec["privacyPolicyUrl"]}
        texts = self.api.all("/v1/appInfos/%s/appInfoLocalizations" % self.info["id"])
        mine = next((t for t in texts if t["attributes"]["locale"] == self.spec["locale"]), None)
        if mine:
            self.api.patch("/v1/appInfoLocalizations", "appInfoLocalizations", mine["id"], words)
        else:
            self.api.post("/v1/appInfoLocalizations", "appInfoLocalizations", dict(words, locale=self.spec["locale"]),
                          {"appInfo": {"type": "appInfos", "id": self.info["id"]}})
        print("  subtitle: " + self.spec["subtitle"])

    def age_rating(self):
        form = self.api.get("/v1/appInfos/%s/ageRatingDeclaration" % self.info["id"])["data"]
        given = self.spec["ageRating"]
        answers, open_questions = {}, []
        for q, now in form["attributes"].items():
            if q in given:
                answers[q] = given[q]
            elif q in NOT_OURS:
                pass
            elif q in YES_NO or isinstance(now, bool):
                answers[q] = False
            elif now in LEVELS or q in ("contests", "gamblingSimulated") or q.endswith(
                    ("Themes", "Violence", "References", "Humor", "Nudity", "Information", "Simulated", "Contests",
                     "Weapons", "Realistic", "Fantasy", "Sadistic")):
                answers[q] = "NONE"
            elif now is None:
                open_questions.append(q)
        self.api.patch("/v1/ageRatingDeclarations", "ageRatingDeclarations", form["id"], answers)
        for q in sorted(k for k, v in answers.items() if v not in ("NONE", False)):
            print("  %s = %s" % (q, answers[q]))
        unasked = [q for q in given if q not in form["attributes"]]
        if unasked:
            print("  this API no longer asks (check the website): " + ", ".join(unasked))
        if open_questions:
            print("  left for the website: " + ", ".join(open_questions))

    def copyright(self):
        self.api.patch("/v1/appStoreVersions", "appStoreVersions", self.version["id"], {"copyright": self.spec["copyright"]})
        print("  " + self.spec["copyright"])

    def page_text_id(self, write):
        if self._page_text:
            return self._page_text
        texts = self.api.all("/v1/appStoreVersions/%s/appStoreVersionLocalizations" % self.version["id"])
        mine = next((t for t in texts if t["attributes"]["locale"] == self.spec["locale"]), None)
        if write:
            body = self.spec["description"]
            words = {"description": body if isinstance(body, str) else "\n".join(body), "keywords": self.spec["keywords"],
                     "promotionalText": self.spec["promotionalText"], "supportUrl": self.spec["supportUrl"],
                     "marketingUrl": self.spec["marketingUrl"]}
            if len(words["description"]) > 4000 or len(words["keywords"]) > 100 or len(words["promotionalText"]) > 170:
                raise SystemExit("listing.json text is over Apple's limits")
            if mine:
                self.api.patch("/v1/appStoreVersionLocalizations", "appStoreVersionLocalizations", mine["id"], words)
            else:
                mine = self.api.post("/v1/appStoreVersionLocalizations", "appStoreVersionLocalizations",
                                     dict(words, locale=self.spec["locale"]),
                                     {"appStoreVersion": {"type": "appStoreVersions", "id": self.version["id"]}})
            print("  description %d characters, keywords %d" % (len(words["description"]), len(words["keywords"])))
        if mine is None:
            raise SystemExit("the version has no %s text yet" % self.spec["locale"])
        self._page_text = mine["id"]
        return self._page_text

    def page_text(self):
        self.page_text_id(write=True)

    def price(self):
        have = self.api.get("/v1/apps/%s/appPriceSchedule?include=manualPrices" % self.app, missing_ok=True)
        if have and have.get("included"):
            print("  already priced")
            return
        points = self.api.all("/v1/apps/%s/appPricePoints?filter[territory]=USA&limit=200" % self.app)
        free = next(p["id"] for p in points if float(p["attributes"]["customerPrice"]) == 0)
        self.api.post("/v1/appPriceSchedules", "appPriceSchedules", None, {
            "app": {"type": "apps", "id": self.app}, "baseTerritory": {"type": "territories", "id": "USA"},
            "manualPrices": [{"type": "appPrices", "id": "${free}"}]},
            included=[{"type": "appPrices", "id": "${free}", "attributes": {"startDate": None},
                       "relationships": {"appPricePoint": {"data": {"type": "appPricePoints", "id": free}}}}])
        print("  free")

    def territories(self):
        have = self.api.get("/v1/apps/%s/appAvailabilityV2" % self.app, missing_ok=True)
        if have and have.get("data"):
            print("  already set")
            return
        # China mainland needs a game licence (ISBN) for a game with purchases, so it is named as unavailable.
        codes = [t["id"] for t in self.api.all("/v1/territories?limit=200")]
        self.api.post("/v2/appAvailabilities", "appAvailabilities", {"availableInNewTerritories": True}, {
            "app": {"type": "apps", "id": self.app},
            "territoryAvailabilities": [{"type": "territoryAvailabilities", "id": "${%s}" % c} for c in codes]},
            included=[{"type": "territoryAvailabilities", "id": "${%s}" % c,
                       "attributes": {"available": c != "CHN", "releaseDate": None, "preOrderEnabled": False},
                       "relationships": {"territory": {"data": {"type": "territories", "id": c}}}} for c in codes])
        print("  %d territories" % (len(codes) - 1))

    def screenshots(self):
        text = self.page_text_id(write=False)
        sets = {s["attributes"]["screenshotDisplayType"]: s for s in self.api.all("/v1/appStoreVersionLocalizations/%s/appScreenshotSets" % text)}
        for display, names in self.spec["screenshots"].items():
            frame = sets.get(display) or self.api.post("/v1/appScreenshotSets", "appScreenshotSets", {"screenshotDisplayType": display},
                                                       {"appStoreVersionLocalization": {"type": "appStoreVersionLocalizations", "id": text}})
            pictures = [doc("docs/appstore/screens/" + n) for n in names]
            there = self.api.all("/v1/appScreenshotSets/%s/appScreenshots" % frame["id"])
            if [s["attributes"].get("sourceFileChecksum") for s in there] == [md5(p) for p in pictures]:
                print("  %s: the same %d pictures are there" % (display, len(names)))
                continue
            for old in there:
                self.api.delete("/v1/appScreenshots/" + old["id"])
            for name, png in zip(names, pictures):
                self.api.send_file("/v1/appScreenshots", "appScreenshots", {"fileName": name, "fileSize": len(png)},
                                   {"appScreenshotSet": {"type": "appScreenshotSets", "id": frame["id"]}}, png, "/v1/appScreenshots")
            print("  %s: sent %d" % (display, len(names)))


def main():
    page = Page(Connect(), json.loads(doc("docs/appstore/listing.json")))
    steps = Steps()
    for name, fn in [("categories", page.categories), ("rights", page.rights), ("app text", page.app_text),
                     ("age rating", page.age_rating), ("copyright", page.copyright), ("page text", page.page_text),
                     ("price", page.price), ("territories", page.territories), ("screenshots", page.screenshots)]:
        steps.run(name, fn)
    print("LISTING", "done" if not steps.failed else "FAILED: " + ", ".join(steps.failed))
    return 1 if steps.failed else 0


if __name__ == "__main__":
    sys.exit(main())
