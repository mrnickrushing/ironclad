"""A small App Store Connect client for Ironclad's store scripts (iap.py, listing.py, gamecenter.py, capabilities.py).

The key comes from the environment the Codemagic workflows provide: APP_STORE_CONNECT_PRIVATE_KEY, _KEY_IDENTIFIER and
_ISSUER_ID (PyJWT signs the token). STORE_DOCS says where docs/appstore/... is read from: this checkout by default, or a
URL such as https://raw.githubusercontent.com/mrnickrushing/ironclad/<branch>/ (LISTING_BASE is still read too).
"""
import hashlib
import json
import os
import time
import urllib.error
import urllib.request

import jwt

BUNDLE = "com.rushingtech.ironclad"
HOST = "https://api.appstoreconnect.apple.com"
DOCS = os.environ.get("STORE_DOCS") or os.environ.get("LISTING_BASE") or os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")


class ApiError(SystemExit):
    """Apple's answer to a request that failed; carries the status so callers can tell a conflict from a fault."""

    def __init__(self, method, url, status, body):
        super().__init__("%s %s -> %d\n%s" % (method, url, status, body[:2000]))
        self.status, self.body = status, body


def _token():
    now = int(time.time())
    claims = {"iss": os.environ["APP_STORE_CONNECT_ISSUER_ID"], "iat": now, "exp": now + 1100, "aud": "appstoreconnect-v1"}
    key = os.environ["APP_STORE_CONNECT_PRIVATE_KEY"].replace("\\n", "\n")
    return jwt.encode(claims, key, algorithm="ES256", headers={"kid": os.environ["APP_STORE_CONNECT_KEY_IDENTIFIER"], "typ": "JWT"})


class Connect:
    def __init__(self):
        self._auth = "Bearer " + _token()

    def request(self, method, path, body=None, missing_ok=False):
        url = path if path.startswith("http") else HOST + path
        payload = None if body is None else json.dumps(body).encode()
        for attempt in range(1, 6):
            req = urllib.request.Request(url, data=payload, method=method,
                                         headers={"Authorization": self._auth, "Content-Type": "application/json"})
            try:
                with urllib.request.urlopen(req) as reply:
                    raw = reply.read()
                return json.loads(raw) if raw else {}
            except urllib.error.HTTPError as e:
                text = e.read().decode(errors="replace")
                if e.code == 404 and missing_ok:
                    return None
                if e.code >= 500 and attempt < 5:      # Apple's API has the odd bad moment: back off and go again
                    print("  %s %s answered %d; trying again" % (method, url, e.code))
                    time.sleep(5 * attempt)
                    continue
                raise ApiError(method, url, e.code, text)

    def get(self, path, missing_ok=False):
        return self.request("GET", path, missing_ok=missing_ok)

    def post(self, path, kind, attributes=None, relations=None, included=None):
        """Creates one resource; relations maps a relationship name to its {"type", "id"} (or a list of them)."""
        data = {"type": kind}
        if attributes is not None:
            data["attributes"] = attributes
        if relations:
            data["relationships"] = {name: {"data": target} for name, target in relations.items()}
        body = {"data": data}
        if included:
            body["included"] = included
        return self.request("POST", path, body)["data"]

    def patch(self, path, kind, rid, attributes=None, relations=None):
        data = {"type": kind, "id": rid}
        if attributes is not None:
            data["attributes"] = attributes
        if relations:
            data["relationships"] = {name: {"data": target} for name, target in relations.items()}
        return self.request("PATCH", "%s/%s" % (path, rid), {"data": data})

    def delete(self, path):
        return self.request("DELETE", path)

    def all(self, path):
        """Every item of a paged list."""
        items, url = [], path
        while url:
            page = self.get(url)
            items.extend(page.get("data", []))
            url = page.get("links", {}).get("next")
        return items

    def app(self):
        found = [a for a in self.get("/v1/apps?filter[bundleId]=" + BUNDLE)["data"] if a["attributes"]["bundleId"] == BUNDLE]
        if not found:
            raise SystemExit("App Store Connect has no app with bundle id " + BUNDLE)
        print("app", found[0]["id"], found[0]["attributes"]["name"])
        return found[0]["id"]

    def send_file(self, reserve_path, kind, attributes, relations, data, commit_path, checksum=True):
        """Apple's three-step upload: reserve the asset, PUT its parts to the URLs given, then mark it uploaded."""
        reserve = {"data": {"type": kind, "attributes": attributes,
                            "relationships": {name: {"data": target} for name, target in relations.items()}}}
        asset = self.request("POST", reserve_path, reserve)["data"]
        for part in asset["attributes"]["uploadOperations"]:
            chunk = data[part["offset"]:part["offset"] + part["length"]]
            headers = {h["name"]: h["value"] for h in part.get("requestHeaders", [])}
            with urllib.request.urlopen(urllib.request.Request(part["url"], data=chunk, method=part["method"], headers=headers)) as reply:
                reply.read()
        done = {"uploaded": True}
        if checksum:
            done["sourceFileChecksum"] = hashlib.md5(data).hexdigest()
        try:
            self.request("PATCH", commit_path + "/" + asset["id"], {"data": {"type": kind, "id": asset["id"], "attributes": done}})
        except ApiError as e:
            # A commit answered with a 500 may still have gone through: the retry then hears it is already done.
            if e.status != 409 or "already" not in e.body:
                raise
            print("  %s: the first commit went through" % attributes.get("fileName"))
        return asset["id"]


def doc(rel):
    """A file under docs/appstore (or anywhere in the repo), from this checkout or from GitHub."""
    if DOCS.startswith("http"):
        with urllib.request.urlopen(DOCS.rstrip("/") + "/" + rel) as reply:
            return reply.read()
    with open(os.path.join(DOCS, rel), "rb") as f:
        return f.read()


def md5(data):
    return hashlib.md5(data).hexdigest()


class Steps:
    """Runs named steps one after another; a failure is reported and the rest still run. STORE_ONLY (or LISTING_ONLY),
    comma separated, keeps only the steps whose names start with one of its words."""

    def __init__(self):
        only = os.environ.get("STORE_ONLY") or os.environ.get("LISTING_ONLY") or ""
        self.only = [w.strip() for w in only.split(",") if w.strip()]
        self.failed = []

    def run(self, name, fn, *args):
        if self.only and not any(name.startswith(w) for w in self.only):
            print("== skipped:", name)
            return None
        print("==", name)
        try:
            return fn(*args)
        except SystemExit as e:
            print("FAILED", name, "\n", e)
        except Exception as e:
            print("FAILED", name, "\n", repr(e))
        self.failed.append(name)
        return None
