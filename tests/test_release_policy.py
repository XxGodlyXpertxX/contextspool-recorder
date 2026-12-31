import copy
import datetime
import hashlib
import importlib.util
import json
import unittest
from pathlib import Path
from unittest.mock import patch

spec = importlib.util.spec_from_file_location("guard", Path(__file__).resolve().parents[1] / "scripts/Test-PublicationSnapshot.py")
guard = importlib.util.module_from_spec(spec)
spec.loader.exec_module(guard)
SHA = "a" * 40
BODY = "Reviewed source-only release"
NOW = datetime.datetime(2026, 1, 1, tzinfo=datetime.timezone.utc)


def fixture():
    policy = guard.load_policy()
    policy["release"]["body_sha256"] = hashlib.sha256(BODY.encode()).hexdigest()
    r = policy["release"]
    release = {"id": r["id"], "tag_name": r["tag"], "target_commitish": r["commit"],
               "name": r["name"], "author": {"id": r["author_id"]}, "body": BODY,
               "draft": False, "prerelease": True, "published_at": "2025-01-01T00:00:00Z",
               "assets": [{"name": n, "state": "uploaded", **v} for n, v in r["assets"].items()]}
    return policy, release, {"type": "commit", "sha": r["commit"]}


def approval(policy, **changes):
    data = {"decision": "approve-public-source-prerelease", "owner_id": guard.OWNER_ID,
            "repository_id": policy["repository_id"], "release_id": policy["release"]["id"],
            "tag": policy["release"]["tag"], "release_commit": policy["release"]["commit"],
            "publication_commit": SHA, "policy_sha256": hashlib.sha256(guard.policy_bytes()).hexdigest(),
            "visibility": "public", "expires_utc": "2027-01-01T00:00:00Z"}
    data.update(changes)
    raw = json.dumps(data, sort_keys=True).encode()
    return raw, hashlib.sha256(raw).hexdigest()


class ReleasePolicyTests(unittest.TestCase):
    def test_valid_release(self):
        p, r, tag = fixture()
        guard.verify_release([r], tag, p)

    def test_release_mutations_rejected(self):
        for field, value in (("id", 9), ("tag_name", "v9"), ("target_commitish", SHA),
                             ("draft", True), ("prerelease", False), ("published_at", None),
                             ("name", "changed"), ("author", {"id": 9}), ("body", "changed")):
            with self.subTest(field=field):
                p, r, tag = fixture()
                r[field] = value
                with self.assertRaises(ValueError):
                    guard.verify_release([r], tag, p)

    def test_tag_and_inventory_rejected(self):
        p, r, tag = fixture()
        for releases, obj in (([], tag), ([r, r], tag), ([r], {"type": "tag", "sha": tag["sha"]}),
                              ([r], {"type": "commit", "sha": SHA})):
            with self.subTest(releases=len(releases), tag=obj):
                with self.assertRaises(ValueError):
                    guard.verify_release(releases, obj, p)

    def test_asset_mutations_rejected(self):
        for mutation in ("extra", "missing", "digest", "size", "state", "duplicate"):
            with self.subTest(mutation=mutation):
                p, r, tag = fixture()
                assets = r["assets"]
                if mutation == "extra":
                    assets.append({"name": "bad.exe", "state": "uploaded", "size": 1, "digest": "sha256:" + "0" * 64})
                elif mutation == "missing":
                    assets.pop()
                elif mutation == "duplicate":
                    assets.append(copy.deepcopy(assets[0]))
                else:
                    assets[0][mutation] = {"digest": "sha256:" + "0" * 64, "size": 1, "state": "new"}[mutation]
                with self.assertRaises(ValueError):
                    guard.verify_release([r], tag, p)

    def test_visibility_approval(self):
        p, _, _ = fixture()
        guard.verify_visibility_approval("private", SHA, p)
        raw, digest = approval(p)
        guard.verify_visibility_approval("public", SHA, p, raw, digest, NOW)
        for args in (("public", SHA, p, None, None), ("public", SHA, p, raw, "0" * 64),
                     ("private", SHA, p, raw, digest), ("public", "b" * 40, p, raw, digest)):
            with self.subTest(args=args[:2]):
                with self.assertRaises(ValueError):
                    guard.verify_visibility_approval(*args, now=NOW)

    def test_approval_scope_and_expiry(self):
        p, _, _ = fixture()
        for changes in ({"owner_id": 9}, {"repository_id": 9}, {"release_id": 9},
                        {"tag": "v2"}, {"release_commit": SHA}, {"visibility": "private"},
                        {"policy_sha256": "0" * 64}, {"expires_utc": "2025-01-01T00:00:00Z"},
                        {"expires_utc": "2027-01-01T00:00:00"}, {"decision": "yes"}, {"extra": True}):
            with self.subTest(changes=changes):
                raw, digest = approval(p, **changes)
                with self.assertRaises(ValueError):
                    guard.verify_visibility_approval("public", SHA, p, raw, digest, NOW)


class OnlinePolicyTests(unittest.TestCase):
    def setUp(self):
        self.policy, self.release, self.tag = fixture()
        self.rules = [
            {"id": 1 if target == "branch" else 2, "target": target, "enforcement": "active", "bypass_actors": [],
             "conditions": {"ref_name": {"include": ["~ALL"], "exclude": []}},
             "rules": [{"type": t} for t in types]}
            for target, types in (("branch", ("creation", "update", "deletion", "non_fast_forward")),
                                  ("tag", ("creation", "update", "deletion")))]
        self.repo = {"id": self.policy["repository_id"], "full_name": guard.REPO,
                     "owner": {"id": guard.OWNER_ID}, "visibility": "private", "private": True}
        self.commit = {"sha": SHA, "author": {"id": guard.OWNER_ID}, "committer": {"id": guard.OWNER_ID}}
        self.auth = {"id": guard.OWNER_ID}
        self.actions = {"enabled": False}
        self.collaborators = [{"id": guard.OWNER_ID}]
        self.keys = []
        self.invitations = []
        self.legacy = {"private": True, "owner": {"id": guard.OWNER_ID}}

    def api(self, endpoint):
        if endpoint == "user":
            return self.auth
        if endpoint == "repos/" + guard.REPO:
            return self.repo
        if endpoint.endswith("/actions/permissions"):
            return self.actions
        if endpoint.endswith("/git/ref/heads/main"):
            return {"object": {"sha": SHA}}
        if endpoint.endswith("/git/ref/tags/" + self.policy["release"]["tag"]):
            return {"object": self.tag}
        if "/rulesets/" in endpoint:
            return self.rules[int(endpoint.rsplit("/", 1)[1]) - 1]
        if "/commits/" in endpoint:
            result = dict(self.commit)
            result["sha"] = endpoint.rsplit("/", 1)[1]
            return result
        if endpoint.startswith("repos/XxGodlyXpertxX/"):
            return self.legacy
        raise AssertionError(endpoint)

    def api_list(self, endpoint):
        if "/collaborators?" in endpoint: return self.collaborators
        if "/keys?" in endpoint: return self.keys
        if "/invitations?" in endpoint: return self.invitations
        if "/rulesets?" in endpoint: return self.rules
        if "/releases?" in endpoint: return [self.release]
        raise AssertionError(endpoint)

    def run_git(self, *args):
        if args[1:] == ("status", "--porcelain"): return b""
        if args[1:] == ("rev-parse", "HEAD"): return SHA.encode()
        if args[1:] == ("remote", "get-url", "--push", "origin"):
            return ("https://github.com/" + guard.REPO + ".git").encode()
        raise AssertionError(args)

    def check(self, visibility="private", raw=None, digest=None):
        with patch.object(guard, "load_policy", return_value=self.policy), \
             patch.object(guard, "api", side_effect=self.api), \
             patch.object(guard, "api_list", side_effect=self.api_list), \
             patch.object(guard, "run", side_effect=self.run_git):
            return guard.check_online(SHA, visibility, raw, digest)

    def test_private_and_public(self):
        self.assertEqual(self.check(), SHA)
        self.repo.update(visibility="public", private=False)
        with self.assertRaises(ValueError):
            self.check()
        raw, digest = approval(self.policy)
        # Use an unexpired record for the current test clock.
        raw, digest = approval(self.policy, expires_utc="2099-01-01T00:00:00Z")
        self.assertEqual(self.check("public", raw, digest), SHA)
        self.repo.update(visibility="private", private=True)
        with self.assertRaises(ValueError):
            self.check("public", raw, digest)

    def test_access_and_identity_fail_closed(self):
        for attr, value in (("auth", {"id": 9}), ("actions", {"enabled": True}),
                            ("collaborators", [{"id": 9}]), ("keys", [{"id": 1}]),
                            ("invitations", [{"id": 1}]), ("legacy", {"private": False})):
            with self.subTest(attr=attr):
                original = getattr(self, attr)
                setattr(self, attr, value)
                with self.assertRaises(ValueError):
                    self.check()
                setattr(self, attr, original)
        self.commit["author"] = {"id": 9}
        with self.assertRaises(ValueError):
            self.check()

    def test_rules_fail_closed(self):
        self.rules[0]["bypass_actors"] = [{"actor_id": 1}]
        with self.assertRaises(ValueError):
            self.check()


if __name__ == "__main__":
    unittest.main()
