#!/usr/bin/env python3
"""Read-only verification for the ContextSpool publication repository."""
import argparse
import hashlib
import json
import os
import re
import subprocess
import sys
import zipfile
from pathlib import Path, PurePosixPath

REPO = "XxGodlyXpertxX/contextspool-publication"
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


def check_online(expected):
    if not re.fullmatch(r"[0-9a-f]{40}", expected or ""):
        raise ValueError("A full expected commit SHA is required")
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
    if repo.get("private") is not True or repo.get("owner", {}).get("id") != OWNER_ID:
        raise ValueError("Repository must remain private and owner-controlled")
    if api("repos/" + REPO + "/actions/permissions").get("enabled") is not False:
        raise ValueError("Actions must remain disabled")
    summaries = api("repos/" + REPO + "/rulesets")
    rulesets = [api("repos/" + REPO + "/rulesets/" + str(x["id"])) for x in summaries]
    if not rules_locked(rulesets, "branch", {"creation", "update", "deletion", "non_fast_forward"}):
        raise ValueError("All branches must be locked without bypass")
    if not rules_locked(rulesets, "tag", {"creation", "update", "deletion"}):
        raise ValueError("All tags must be locked without bypass")
    if api("repos/" + REPO + "/git/ref/heads/main")["object"]["sha"] != expected:
        raise ValueError("Remote main differs from approved commit")
    commit = api("repos/" + REPO + "/commits/" + expected)
    if any((commit.get(role) or {}).get("id") != OWNER_ID for role in ("author", "committer")):
        raise ValueError("GitHub author and committer must map to the owner")
    releases = [item for page in json.loads(run("gh", "api", "--paginate", "--slurp", "repos/" + REPO + "/releases?per_page=100")) for item in page]
    if any(x.get("draft") is not True for x in releases):
        raise ValueError("A release is published")
    return commit["sha"]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    group = parser.add_mutually_exclusive_group(required=True)
    group.add_argument("--offline", action="store_true")
    group.add_argument("--online", action="store_true")
    parser.add_argument("--expected-commit")
    args = parser.parse_args()
    try:
        root = Path(run("git", "rev-parse", "--show-toplevel").decode().strip())
        os.chdir(root)
        count = check_tree(root)
        if args.online:
            commit = check_online(args.expected_commit)
            print("PASS online identity, privacy, locks and commit", commit)
        print("PASS source inventory and synthetic sample:", count, "checksums")
    except (ValueError, OSError, KeyError, subprocess.CalledProcessError, zipfile.BadZipFile) as exc:
        print("FAIL:", str(exc), file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())

