#!/usr/bin/env python3
"""Scan local Git history/diffs for common secret patterns without printing values."""

from pathlib import Path
import re
import subprocess


ROOT = Path(__file__).resolve().parents[1]
PATTERNS = (
    ("private-key", re.compile(r"-----BEGIN (?:RSA |EC |OPENSSH )?PRIVATE KEY-----")),
    ("github-token", re.compile(r"\b(?:gh[pousr]_[A-Za-z0-9]{30,}|github_pat_[A-Za-z0-9_]{20,})\b")),
    ("aws-access-key", re.compile(r"\bAKIA[0-9A-Z]{16}\b")),
    ("google-api-key", re.compile(r"\bAIza[0-9A-Za-z_-]{35}\b")),
    ("slack-token", re.compile(r"\bxox[baprs]-[A-Za-z0-9-]{10,}\b")),
    ("credential-assignment", re.compile(
        r"(?i)\b(?:api[_-]?key|client[_-]?secret|secret[_-]?key|password|token|"
        r"unity_license|androidkeystorepass|androidkeyaliaspass)\b\s*[:=]\s*[\"']([^\"']{16,})[\"']"
    )),
)
SENSITIVE_EXTENSIONS = {".jks", ".keystore", ".p12", ".pfx", ".p8", ".pem", ".key", ".ulf", ".env"}


def scan_patch(command, label, findings):
    process = subprocess.Popen(command, cwd=ROOT, text=True, stdout=subprocess.PIPE, stderr=subprocess.PIPE)
    commit = label
    path = "unknown"
    lines = 0
    commits = 0
    for line in process.stdout:
        lines += 1
        if line.startswith("COMMIT:"):
            commit = line[7:].strip()
            commits += 1
        elif line.startswith("diff --git a/") and " b/" in line:
            path = line.split(" b/", 1)[1].strip()
        elif line.startswith(("+++ b/", "--- a/")):
            path = line[6:].strip()
        elif line.startswith(("+", "-")) and not line.startswith(("+++", "---")) and \
                path != "Tools/audit_git_secrets.py":
            for name, pattern in PATTERNS:
                if pattern.search(line[1:]):
                    findings.add((commit[:12], path, name))
    process.stdout.close()
    error = process.stderr.read()
    process.stderr.close()
    code = process.wait()
    if code:
        raise RuntimeError(f"Git scan failed ({label}, exit {code}); stderr length={len(error)}")
    return commits, lines


def scan_object_names(findings):
    result = subprocess.run(
        ["git", "rev-list", "--objects", "--all"], cwd=ROOT,
        check=True, capture_output=True, text=True,
    )
    count = 0
    for line in result.stdout.splitlines():
        parts = line.split(" ", 1)
        if len(parts) != 2:
            continue
        object_id, path = parts
        count += 1
        if Path(path).suffix.lower() in SENSITIVE_EXTENSIONS:
            findings.add((object_id[:12], path, "sensitive-file-extension"))
    return count


def main():
    findings = set()
    commits, lines = scan_patch(
        ["git", "log", "--all", "--no-ext-diff", "--format=COMMIT:%H", "--unified=0", "-p", "--"],
        "history", findings,
    )
    _, working_lines = scan_patch(
        ["git", "diff", "--no-ext-diff", "--unified=0", "HEAD", "--"],
        "working-tree", findings,
    )
    object_count = scan_object_names(findings)
    print(f"Scanned {commits} commit patches ({lines} lines), working diff ({working_lines} lines), {object_count} Git objects.")
    print("Credential values are never printed; binary blob contents and remote-only GitHub secrets are outside this scan.")
    if findings:
        for commit, path, kind in sorted(findings):
            print(f"Potential {kind} in {commit}:{path}; value suppressed. Owner review/rotation may be required.")
        raise SystemExit(1)
    print("No common secret patterns or sensitive keystore/license file extensions found in available Git history/diffs.")


if __name__ == "__main__":
    main()