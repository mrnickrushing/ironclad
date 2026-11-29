#!/usr/bin/env python3
"""Switches on the App ID services Ironclad's entitlements need (Codemagic workflow `ironclad-setup`, train app), so
the App Store profile made at export can carry what Editor/XcodeFinish.cs writes:

    iCloud key-value storage   the save follows the player between devices (Game/Platform/CloudLocker)
    Sign in with Apple         the account on the settings screen (Game/Platform/AppleSignIn)
    Game Center                boards and awards (Game/Platform/FrontierBoards)

    python3 Tools/appstore/capabilities.py
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from connect import BUNDLE, Connect  # noqa: E402

NEEDED = {
    "ICLOUD": [{"key": "ICLOUD_VERSION", "options": [{"key": "XCODE_6", "enabled": True}]}],
    "APPLE_ID_AUTH": [{"key": "APPLE_ID_AUTH_APP_CONSENT", "options": [{"key": "PRIMARY_APP_CONSENT", "enabled": True}]}],
    "GAME_CENTER": None,
}


def main():
    api = Connect()
    match = [b for b in api.get("/v1/bundleIds?filter[identifier]=%s&limit=10" % BUNDLE)["data"] if b["attributes"]["identifier"] == BUNDLE]
    if not match:
        raise SystemExit("no App ID " + BUNDLE)
    bundle = match[0]["id"]

    def on():
        return {c["attributes"]["capabilityType"] for c in api.all("/v1/bundleIds/%s/bundleIdCapabilities" % bundle)}

    before = on()
    for service, settings in NEEDED.items():
        if service in before:
            print(service, "is on")
            continue
        attrs = {"capabilityType": service}
        if settings:
            attrs["settings"] = settings
        api.post("/v1/bundleIdCapabilities", "bundleIdCapabilities", attrs, {"bundleId": {"type": "bundleIds", "id": bundle}})
        print(service, "switched on")
    after = on()
    print("App ID services:", ", ".join(sorted(after)))
    missing = sorted(set(NEEDED) - after)
    if missing:
        raise SystemExit("still off: " + ", ".join(missing))


if __name__ == "__main__":
    main()
