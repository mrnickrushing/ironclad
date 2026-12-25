#!/usr/bin/env python3
"""Ironclad's Game Center boards and awards, from docs/appstore/gamecenter.json (Codemagic workflow
`ironclad-gamecenter`, train app; it changes nothing else).

    python3 Tools/appstore/gamecenter.py

Game Center is switched on for the app if needed. Then every board and award is checked in turn: the item (ids as
Game/Platform/FrontierBoards.cs reports them), a version of it, its en-US words (updated when the file changes) and its picture
(docs/appstore/gamecenter/*.png, drawn by Tools/art/gc_plates.py; one that failed, never arrived or has been redrawn
is sent again).
Uses Apple's v2 Game Center resources. New items work in TestFlight at once and go live with the next app version.
"""
import datetime
import json
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from connect import ApiError, Connect, Steps, doc  # noqa: E402


def next_monday():
    now = datetime.datetime.now(datetime.timezone.utc)
    monday = (now + datetime.timedelta(days=7 - now.weekday())).replace(hour=0, minute=0, second=0, microsecond=0)
    return monday.strftime("%Y-%m-%dT%H:%M:%S.000Z")


def next_seven():
    """The next 07:00 UTC: when the dispatch's day turns (Railroad.DispatchDay) and Play Games starts its daily boards."""
    now = datetime.datetime.now(datetime.timezone.utc)
    seven = now.replace(hour=7, minute=0, second=0, microsecond=0)
    if seven <= now:
        seven += datetime.timedelta(days=1)
    return seven.strftime("%Y-%m-%dT%H:%M:%S.000Z")


class Kind:
    """What differs between a leaderboard and an achievement in Apple's API."""

    def __init__(self, word, owner_link):
        self.word = word                                  # Leaderboard / Achievement
        self.items = "gameCenter%ss" % word
        self.versions = "gameCenter%sVersions" % word
        self.texts = "gameCenter%sLocalizations" % word
        self.pictures = "gameCenter%sImages" % word
        self.owner_link = owner_link                      # the version's link back to its item


BOARD = Kind("Leaderboard", "leaderboard")
AWARD = Kind("Achievement", "achievement")


class Frontier:
    def __init__(self, api):
        self.api = api
        app = api.app()
        detail = (api.get("/v1/apps/%s/gameCenterDetail" % app, missing_ok=True) or {}).get("data")
        if detail:
            self.detail = detail["id"]
        else:
            self.detail = api.post("/v1/gameCenterDetails", "gameCenterDetails", None, {"app": {"type": "apps", "id": app}})["id"]
            print("Game Center switched on")

    def existing(self, kind):
        path = "/v1/gameCenterDetails/%s/%sV2?limit=200" % (self.detail, kind.items)
        return {i["attributes"]["vendorIdentifier"]: i["id"] for i in self.api.all(path)}

    def settle(self, kind, have, entry, setup, words):
        rid = have.get(entry["id"])
        if rid is None:
            rid = self.api.post("/v2/" + kind.items, kind.items, setup, {
                "gameCenterDetail": {"type": "gameCenterDetails", "id": self.detail},
                "versions": [{"type": kind.versions, "id": "${first}"}]},
                included=[{"type": kind.versions, "id": "${first}"}])["id"]
            print("  made", entry["id"])
        versions = self.api.all("/v2/%s/%s/versions?limit=50" % (kind.items, rid))
        if not versions:
            versions = [self.api.post("/v2/" + kind.versions, kind.versions, None, {kind.owner_link: {"type": kind.items, "id": rid}})]
        latest = max(versions, key=lambda v: v["attributes"].get("version") or 0)
        texts = self.api.all("/v2/%s/%s/localizations?limit=50" % (kind.versions, latest["id"]))
        en = next((t for t in texts if t["attributes"]["locale"] == "en-US"), None)
        if en is None:
            en = self.api.post("/v2/" + kind.texts, kind.texts, dict(words, locale="en-US"), {"version": {"type": kind.versions, "id": latest["id"]}})
            print("  words added")
        else:
            stale = {k: v for k, v in words.items() if en["attributes"].get(k) != v}
            if stale:
                self.api.patch("/v2/" + kind.texts, kind.texts, en["id"], stale)
                print("  words updated:", ", ".join(sorted(stale)))
        pic = (self.api.get("/v2/%s/%s/image" % (kind.texts, en["id"]), missing_ok=True) or {}).get("data")
        png = doc("docs/appstore/" + entry["image"])
        shown = (pic or {}).get("attributes") or {}
        if pic and (shown.get("assetDeliveryState") or {}).get("state") in ("FAILED", "AWAITING_UPLOAD"):
            self.api.delete("/v2/%s/%s" % (kind.pictures, pic["id"]))
            pic = None
        elif pic and shown.get("fileSize") not in (None, len(png)):
            # The picture was redrawn (docs/appstore/gamecenter changed): the old one goes, unless Apple has locked it.
            try:
                self.api.delete("/v2/%s/%s" % (kind.pictures, pic["id"]))
                pic = None
                print("  old picture removed")
            except ApiError as e:
                if e.status != 409:
                    raise
                print("  picture is locked by Apple in this state (replace it on App Store Connect)")
        if not pic:
            self.api.send_file("/v2/" + kind.pictures, kind.pictures, {"fileName": os.path.basename(entry["image"]), "fileSize": len(png)},
                               {"localization": {"type": kind.texts, "id": en["id"]}}, png, "/v2/" + kind.pictures, checksum=False)
            print("  picture sent (%d bytes)" % len(png))


def board_setup(b):
    setup = {"referenceName": b["name"], "vendorIdentifier": b["id"], "defaultFormatter": "INTEGER",
             "scoreSortType": "DESC", "submissionType": "BEST_SCORE"}
    if b.get("recurrence") == "weekly":
        # Apple takes the length only in hours and the rule only as MINUTELY/HOURLY/DAILY: a week is 7 days of 24 h.
        setup.update(recurrenceStartDate=next_monday(), recurrenceDuration="PT168H", recurrenceRule="FREQ=DAILY;INTERVAL=7")
    if b.get("recurrence") == "daily":
        setup.update(recurrenceStartDate=next_seven(), recurrenceDuration="PT24H", recurrenceRule="FREQ=DAILY;INTERVAL=1")
    return setup


def main():
    book = json.loads(doc("docs/appstore/gamecenter.json"))
    points = [a["points"] for a in book["achievements"]]
    if sum(points) > 1000 or not all(1 <= p <= 100 for p in points):
        raise SystemExit("achievement points: each 1-100, at most 1000 in all")
    gc = Frontier(Connect())
    steps = Steps()
    have = gc.existing(BOARD)
    for b in book["leaderboards"]:
        steps.run(b["id"], gc.settle, BOARD, have, b, board_setup(b),
                  {"name": b["name"], "description": b["description"], "formatterSuffix": b["suffix"], "formatterSuffixSingular": b["singular"]})
    have = gc.existing(AWARD)
    for a in book["achievements"]:
        steps.run(a["id"], gc.settle, AWARD, have, a,
                  {"referenceName": a["name"], "vendorIdentifier": a["id"], "points": a["points"], "showBeforeEarned": True, "repeatable": False},
                  {"name": a["name"], "beforeEarnedDescription": a["before"], "afterEarnedDescription": a["after"]})
    print("GAMECENTER", "done" if not steps.failed else "FAILED: " + ", ".join(steps.failed))
    print("boards %d, achievements %d" % (len(gc.existing(BOARD)), len(gc.existing(AWARD))))
    return 1 if steps.failed else 0


if __name__ == "__main__":
    sys.exit(main())
