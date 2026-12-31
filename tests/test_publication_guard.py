import importlib.util
import unittest
from pathlib import Path

spec = importlib.util.spec_from_file_location("publication_guard", Path(__file__).resolve().parents[1] / "scripts/Test-PublicationSnapshot.py")
guard = importlib.util.module_from_spec(spec)
spec.loader.exec_module(guard)


class PublicationGuardTests(unittest.TestCase):
    def test_paths(self):
        for name in ("../private", "/absolute", "C:" + "/Users/a", "a\\\\b", "a//b", "a/./b"):
            self.assertFalse(guard.safe_path(name), name)
        self.assertTrue(guard.safe_path("docs/README.md"))

    def test_sensitive_data(self):
        self.assertTrue(guard.content_problem(b"ghp_" + b"a" * 40))
        self.assertTrue(guard.content_problem(b"-----BEGIN " + b"PRIVATE KEY-----"))
        self.assertTrue(guard.content_problem(b"C:" + bytes([92]) + b"Users" + bytes([92]) + b"example"))
        self.assertFalse(guard.content_problem(b"synthetic example"))

    def test_rules_fail_closed(self):
        rules = [{"target": "branch", "enforcement": "active", "bypass_actors": [],
                  "conditions": {"ref_name": {"include": ["~ALL"], "exclude": []}},
                  "rules": [{"type": "creation"}, {"type": "update", "parameters": {"update_allows_fetch_and_merge": False}},
                            {"type": "deletion"}, {"type": "non_fast_forward"}]}]
        required = {"creation", "update", "deletion", "non_fast_forward"}
        self.assertTrue(guard.rules_locked(rules, "branch", required))
        del rules[0]["rules"][1]["parameters"]
        self.assertTrue(guard.rules_locked(rules, "branch", required))
        rules[0]["bypass_actors"] = [{"actor_id": 1}]
        self.assertFalse(guard.rules_locked(rules, "branch", required))
        rules[0]["bypass_actors"] = []
        rules[0]["conditions"]["ref_name"]["include"] = ["refs/heads/main"]
        self.assertFalse(guard.rules_locked(rules, "branch", required))


if __name__ == "__main__":
    unittest.main()
