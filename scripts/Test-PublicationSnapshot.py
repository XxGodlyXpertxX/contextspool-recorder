#!/usr/bin/env python3
"""Read-only verification for the ContextSpool publication repository."""
import argparse
import datetime
import hmac
import hashlib
import json
import os
import re
import subprocess
import sys
import zipfile
from pathlib import Path, PurePosixPath

REPO = "XxGodlyXpertxX/contextspool-recorder"
OWNER_ID = 286576989
MANIFEST = "SOURCE-SHA256SUMS.txt"
SAMPLE = "docs/tutorials/sample-synthetic.zip"
BANNED = {".exe", ".dll", ".msi", ".msix", ".nupkg", ".pdb", ".so", ".dylib", ".lib", ".a"}
TOKEN = re.compile(rb"(?:gh[pousr]_" + rb"[A-Za-z0-9]{30,}|github_pat_" + rb"[A-Za-z0-9_]{40,}|AKIA" + rb"[A-Z0-9]{16})")
PRIVATE_KEY = re.compile(rb"-----BEGIN " + rb"(?:[A-Z ]+ )?PRIVATE KEY-----")
LOCAL_PATH = re.compile(rb"(?i)[a-z]:" + rb"(?:/|\x5c)Users(?:/|\x5c)")
OLD_REPO = ("XxGodlyXpertxX/contextspool" + "-source").encode()


def run(*args):
    return subprocess.check_output(args, stderr=subprocess.PIPE)


def api(endpoint):
    return json.loads(run("gh", "api", endpoint))


def api_list(endpoint):
    return [item for page in json.loads(run("gh", "api", "--paginate", "--slurp", endpoint)) for item in page]


def safe_path(name):
    p = PurePosixPath(name)
    return bool(name) and not p.is_absolute() and "\\" not in name and ":" not in name and all(x not in (".", "..", "") for x in name.split("/"))


def content_problem(data):
    return any(pattern.search(data) for pattern in (TOKEN, PRIVATE_KEY, LOCAL_PATH)) or OLD_REPO.lower() in data.lower()


def check_sample(path):
    with zipfile.ZipFile(path) as z:
        if z.testzip() is not None:
            raise ValueError("Synthetic sample CRC failed")
        names = set(z.namelist())
        if names != {"manifest.json", "timeline.txt", "events.jsonl", "statistics.json"}:
            raise ValueError("Unexpected synthetic sample members")
        manifest = json.loads(z.read("manifest.json"))
        for entry in manifest["files"]:
            data = z.read(entry["name"])
            if len(data) != entry["bytes"] or hashlib.sha256(data).hexdigest() != entry["sha256"]:
                raise ValueError("Synthetic sample payload mismatch")


def check_tree(root):
    modes = run("git", "ls-files", "--stage").decode("utf-8").splitlines()
    if any(x.startswith(("120000 ", "160000 ")) for x in modes):
        raise ValueError("Symlinks and submodules are prohibited")
    tracked = set(run("git", "ls-files", "-z").decode("utf-8").split("\0")) - {""}
    entries = {}
    for line in (root / MANIFEST).read_text(encoding="utf-8-sig").splitlines():
        match = re.fullmatch(r"([0-9a-f]{64})  (.+)", line)
        if not match or not safe_path(match[2]) or match[2] in entries:
            raise ValueError("Invalid or duplicate checksum entry")
        entries[match[2]] = match[1]
    if set(entries) != tracked - {MANIFEST}:
        raise ValueError("Checksum inventory differs from tracked files")
    for name, digest in entries.items():
        path = root / name
        if not safe_path(name) or not path.resolve().is_relative_to(root.resolve()) or path.is_symlink() or not path.is_file():
            raise ValueError("Unsafe or missing tracked file: " + name)
        if getattr(path.lstat(), "st_file_attributes", 0) & 0x400:
            raise ValueError("Reparse point in tracked file: " + name)
        if Path(name).suffix.lower() in BANNED or name.startswith(".github/workflows/"):
            raise ValueError("Binary or workflow is prohibited: " + name)
        if name.lower().endswith(".zip") and name != SAMPLE:
            raise ValueError("Unexpected archive: " + name)
        data = path.read_bytes()
        if hashlib.sha256(data).hexdigest() != digest:
            raise ValueError("Checksum mismatch: " + name)
        if content_problem(data):
            raise ValueError("Sensitive or obsolete reference: " + name)
    check_sample(root / SAMPLE)
    return len(entries)


def rules_locked(rulesets, target, required):
    for rule in rulesets:
        if rule.get("target") != target or rule.get("enforcement") != "active":
            continue
        if rule.get("bypass_actors") != []:
            continue
        include = rule.get("conditions", {}).get("ref_name", {}).get("include", [])
        if "~ALL" not in include or rule.get("conditions", {}).get("ref_name", {}).get("exclude") != []:
            continue
        types = {x.get("type") for x in rule.get("rules", [])}
        if required <= types:
            updates = [x for x in rule["rules"] if x.get("type") == "update"]
            if updates and updates[0].get("parameters") in (None, {"update_allows_fetch_and_merge": False}):
                return True
    return False


def policy_bytes():
    return (Path(__file__).resolve().parents[1] / "docs/publication-release-policy.json").read_bytes()


def load_policy():
    return json.loads(policy_bytes())


def verify_visibility_approval(visibility, expected, policy, record=None, digest=None, now=None):
    if visibility == "private":
        if record is not None or digest is not None:
            raise ValueError("Public approval is only accepted for a public check")
        if policy.get("approved_visibility") != "private":
            raise ValueError("Private baseline is not approved")
        return
    if visibility != "public" or record is None or not re.fullmatch(r"[0-9a-f]{64}", digest or ""):
        raise ValueError("Public visibility requires an owner-approved record and its trusted SHA-256")
    if len(record) > 8192 or not hmac.compare_digest(hashlib.sha256(record).hexdigest(), digest):
        raise ValueError("Approval record digest mismatch")
    approval = json.loads(record)
    required = {
        "decision": "approve-public-source-prerelease",
        "owner_id": OWNER_ID,
        "repository_id": policy["repository_id"],
        "release_id": policy["release"]["id"],
        "tag": policy["release"]["tag"],
        "release_commit": policy["release"]["commit"],
        "publication_commit": expected,
        "policy_sha256": hashlib.sha256(policy_bytes()).hexdigest(),
        "visibility": "public",
    }
    if set(approval) != set(required) | {"expires_utc"} or any(approval.get(k) != v for k, v in required.items()):
        raise ValueError("Approval does not match this publication")
    expires = datetime.datetime.fromisoformat(approval["expires_utc"].replace("Z", "+00:00"))
    now = now or datetime.datetime.now(datetime.timezone.utc)
    if expires.tzinfo is None or expires <= now:
        raise ValueError("Approval has expired or lacks a timezone")


def verify_release(releases, tag_object, policy):
    approved = policy["release"]
    if len(releases) != 1:
        raise ValueError("Unexpected release inventory")
    release = releases[0]
    if (release.get("id") != approved["id"] or release.get("tag_name") != approved["tag"]
            or release.get("target_commitish") != approved["commit"]
            or release.get("draft") is not False or release.get("prerelease") is not True
            or not release.get("published_at") or release.get("name") != approved["name"]
            or (release.get("author") or {}).get("id") != approved["author_id"]):
        raise ValueError("Release identity or state differs from approved prerelease")
    if hashlib.sha256((release.get("body") or "").encode()).hexdigest() != approved["body_sha256"]:
        raise ValueError("Release notes differ from approved text")
    if tag_object.get("type") != "commit" or tag_object.get("sha") != approved["commit"]:
        raise ValueError("Version tag does not point to the approved source commit")
    assets = release.get("assets", [])
    actual = {}
    for asset in assets:
        name = asset.get("name")
        if name in actual or asset.get("state") != "uploaded":
            raise ValueError("Duplicate or incomplete release asset")
        actual[name] = {"size": asset.get("size"), "digest": asset.get("digest")}
    if actual != approved["assets"]:
        raise ValueError("Unexpected or changed release assets")
    for name, value in actual.items():
        if not (name.endswith(("-source.zip", "-source.tar.gz")) or name == "SHA256SUMS.txt"):
            raise ValueError("Non-source release asset")
        if not re.fullmatch(r"sha256:[0-9a-f]{64}", value["digest"] or "") or value["size"] <= 0:
            raise ValueError("Invalid release asset digest or size")


def check_online(expected, visibility="private", record=None, digest=None):
    if not re.fullmatch(r"[0-9a-f]{40}", expected or ""):
        raise ValueError("A full expected commit SHA is required")
    policy = load_policy()
    verify_visibility_approval(visibility, expected, policy, record, digest)
    if run("git", "status", "--porcelain").strip():
        raise ValueError("Checkout must be clean")
    if run("git", "rev-parse", "HEAD").decode().strip() != expected:
        raise ValueError("Local HEAD differs from approved commit")
    remote = run("git", "remote", "get-url", "--push", "origin").decode().strip()
    if remote not in ("https://github.com/" + REPO, "https://github.com/" + REPO + ".git", "git@github.com:" + REPO + ".git"):
        raise ValueError("Unexpected push destination")
    if api("user").get("id") != OWNER_ID:
        raise ValueError("Authenticated account is not the owner")
    repo = api("repos/" + REPO)
    if (repo.get("id") != policy["repository_id"] or repo.get("full_name") != REPO
            or (repo.get("owner") or {}).get("id") != OWNER_ID
            or repo.get("visibility") != visibility or repo.get("private") is not (visibility == "private")):
        raise ValueError("Repository identity or visibility differs from approval")
    if api("repos/" + REPO + "/actions/permissions").get("enabled") is not False:
        raise ValueError("Actions must remain disabled")
    collaborators = api_list("repos/" + REPO + "/collaborators?affiliation=all&per_page=100")
    if any(c.get("id") != OWNER_ID for c in collaborators):
        raise ValueError("Unexpected repository collaborator")
    if api_list("repos/" + REPO + "/keys?per_page=100") or api_list("repos/" + REPO + "/invitations?per_page=100"):
        raise ValueError("Unexpected deploy key or pending invitation")
    for legacy in ("XxGodlyXpertxX/" + "contextspool" + "-source", "XxGodlyXpertxX/" + "contextspool"):
        older = api("repos/" + legacy)
        if older.get("private") is not True or (older.get("owner") or {}).get("id") != OWNER_ID:
            raise ValueError("An older repository is no longer private and owner-controlled")
    summaries = api_list("repos/" + REPO + "/rulesets?per_page=100")
    rulesets = [api("repos/" + REPO + "/rulesets/" + str(x["id"])) for x in summaries]
    if not rules_locked(rulesets, "branch", {"creation", "update", "deletion", "non_fast_forward"}):
        raise ValueError("All branches must be locked without bypass")
    if not rules_locked(rulesets, "tag", {"creation", "update", "deletion"}):
        raise ValueError("All tags must be locked without bypass")
    if api("repos/" + REPO + "/git/ref/heads/main")["object"]["sha"] != expected:
        raise ValueError("Remote main differs from approved commit")
    commit = api("repos/" + REPO + "/commits/" + expected)
    if commit.get("sha") != expected or any((commit.get(role) or {}).get("id") != OWNER_ID for role in ("author", "committer")):
        raise ValueError("GitHub author and committer must map to the owner")
    release_commit = api("repos/" + REPO + "/commits/" + policy["release"]["commit"])
    if (release_commit.get("sha") != policy["release"]["commit"]
            or any((release_commit.get(role) or {}).get("id") != OWNER_ID for role in ("author", "committer"))):
        raise ValueError("Release commit identity differs from approved owner")
    tag = api("repos/" + REPO + "/git/ref/tags/" + policy["release"]["tag"])
    releases = api_list("repos/" + REPO + "/releases?per_page=100")
    verify_release(releases, tag["object"], policy)
    return commit["sha"]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    group = parser.add_mutually_exclusive_group(required=True)
    group.add_argument("--offline", action="store_true")
    group.add_argument("--online", action="store_true")
    parser.add_argument("--expected-commit")
    parser.add_argument("--expected-visibility", choices=("private", "public"), default="private")
    parser.add_argument("--approval-record", type=Path)
    parser.add_argument("--approval-sha256")
    args = parser.parse_args()
    try:
        root = Path(run("git", "rev-parse", "--show-toplevel").decode().strip())
        os.chdir(root)
        count = check_tree(root)
        if args.online:
            record = args.approval_record.read_bytes() if args.approval_record else None
            commit = check_online(args.expected_commit, args.expected_visibility, record, args.approval_sha256)
            print("PASS online identity, privacy, locks and commit", commit)
        print("PASS source inventory and synthetic sample:", count, "checksums")
    except (ValueError, OSError, KeyError, TypeError, subprocess.CalledProcessError, zipfile.BadZipFile) as exc:
        print("FAIL:", str(exc), file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())

