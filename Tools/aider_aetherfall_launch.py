#!/usr/bin/env python3
"""Locally authorized, single-project Aider launch. Does not change DevOrchestra routes."""
import decimal
import fcntl
import json
import os
from pathlib import Path
import re
import shutil
import stat
import subprocess
import sys
import tempfile
import urllib.request

REPO = "Timotechnik/Project-Aetherfall"
URL = "https://github.com/" + REPO + ".git"
ISSUE = 1
BRANCH = "proposal/aider-region-art"
OWNER_ID = 342222148
HOME = Path.home()
ROOT = HOME / "development" / "aetherfall-aider"
STATE = HOME / ".local/share/devorchestra/maintenance"
KEY = HOME / ".config/devorchestra/aider/openrouter.key"
AIDER = HOME / "development/venv/aider312/bin/aider"
MODEL_ID = "nvidia/nemotron-3-ultra-550b-a55b:free"
MODEL = "openrouter/" + MODEL_ID
FILES = (
    "Assets/Scripts/Campaign/WorldAtlas.cs",
    "Assets/Scripts/Campaign/CampaignTerrain.cs",
    "Assets/Scripts/Campaign/SettlementArchitecture.cs",
    "Assets/Scripts/Campaign/EnvironmentStoryWorld.cs",
    "Assets/Scripts/Campaign/RegionalCorridorWorld.cs",
    "Assets/Scripts/Graphics/ProceduralAssetFactory.cs",
)
GRAPHICS = "Assets/Scripts/Graphics/"
ART = ("Assets/Art/Environment/", "Assets/Materials/Environment/", "Assets/Textures/Environment/")
os.umask(0o077)

class Blocked(Exception):
    pass

def require(condition, reason):
    if not condition:
        raise Blocked(reason)

def run(args, cwd=None, env=None, capture=True, timeout=120):
    result = subprocess.run(args, cwd=cwd, env=env, text=True, capture_output=capture, timeout=timeout)
    if result.returncode:
        # Never publish raw CLI stderr or credentials.
        raise Blocked(Path(args[0]).name + " failed, exit " + str(result.returncode))
    return result.stdout.strip() if capture else ""

def gh(*args):
    return run(["gh", "api", "--hostname", "github.com", *args])

def git(*args):
    return run(["git", "-c", "credential.helper=", "-c", "credential.helper=!gh auth git-credential",
                *args], cwd=ROOT)

def comment(body):
    return json.loads(gh("--method", "POST", "repos/" + REPO + "/issues/1/comments", "-f", "body=" + body))["id"]

def allowed(path):
    if path in FILES or path in {p + ".meta" for p in FILES}:
        return True
    if path.startswith(GRAPHICS):
        return path.endswith((".cs", ".cs.meta", ".shader", ".shader.meta", ".hlsl", ".hlsl.meta")) and not re.search(
            r"character|actor|enemy|weapon|boss|dialogue|animation", path, re.I)
    return any(path.startswith(prefix) for prefix in ART) and path.endswith(
        (".cs", ".meta", ".mat", ".shader", ".hlsl", ".fbx", ".obj", ".png", ".jpg", ".jpeg", ".tga", ".asset", ".prefab"))

def free_model():
    require(MODEL_ID.endswith(":free"), "Model not explicitly free")
    with urllib.request.urlopen("https://openrouter.ai/api/v1/models", timeout=30) as response:
        records = json.load(response)["data"]
    matches = [item for item in records if item.get("id") == MODEL_ID]
    require(len(matches) == 1, "Previously configured free model unavailable")
    pricing = matches[0].get("pricing", {})
    require("prompt" in pricing and "completion" in pricing, "Model price not verified")
    for field, value in pricing.items():
        if field in ("discount",):
            continue
        require(decimal.Decimal(str(value)) == 0, "Nonzero or unknown model pricing: " + field)

def private_key():
    fd = os.open(KEY, os.O_RDONLY | os.O_NOFOLLOW | os.O_NONBLOCK)
    with os.fdopen(fd, "r", encoding="utf-8") as file:
        info = os.fstat(file.fileno())
        require(stat.S_ISREG(info.st_mode) and info.st_uid == os.geteuid() and not info.st_mode & 0o077,
                "Existing Aider credential must remain private")
        key = file.read(65537).strip()
    require(bool(key) and len(key) <= 65536, "Existing Aider credential unavailable")
    return key

def changed():
    tracked = git("diff", "--name-only", "-z", "HEAD").split("\0")
    extra = git("ls-files", "--others", "--exclude-standard", "-z").split("\0")
    return sorted(set(filter(None, tracked + extra)))

def validate_scope(paths):
    if ".gitignore" in paths:
        previous = subprocess.check_output(["git","show","HEAD:.gitignore"], cwd=ROOT, text=True)
        current = (ROOT / ".gitignore").read_text(encoding="utf-8")
        # Accept only the known operator-approved addition, not arbitrary ignore changes.
        require(current.splitlines() == previous.splitlines() + ["", ".aider*"] or
                current.splitlines() == previous.splitlines() + [".aider*"],
                "Unexpected .gitignore changes; preserve for manual review")
    for path in paths:
        target = ROOT / path
        require((path == ".gitignore" or allowed(path)) and target.resolve() == target and not target.is_symlink(),
                "Out-of-scope change; no automatic commit or push")

def backup_existing(paths):
    if not paths:
        return None
    # Backup the entire tracked diff before deciding whether it may be pushed.
    folder = Path(tempfile.mkdtemp(prefix="aider-aetherfall-recovery-", dir=STATE))
    (folder / "head.txt").write_text(git("rev-parse","HEAD") + "\n",encoding="utf-8")
    (folder / "tracked.diff").write_bytes(subprocess.check_output(
        ["git","diff","--binary","HEAD"], cwd=ROOT))
    (folder / "status.txt").write_text(git("status","--short"),encoding="utf-8")
    for name in paths:
        src=ROOT/name
        if not src.is_file() or src.is_symlink() or src.resolve()!=src:continue
        dst=folder/"files"/name
        dst.parent.mkdir(parents=True,exist_ok=True)
        shutil.copy2(src,dst)
    print("AIDER_LOCAL_RECOVERY_BACKUP", folder, flush=True)
    return folder

def save_checkpoint(paths, reason):
    validate_scope(paths)
    changes=[p for p in paths if p!=".gitignore"]
    if not changes:
        comment("AIDER_CHECKPOINT: "+reason+". No source change present; existing local ignore configuration retained.")
        return False
    git("diff","--check","HEAD","--",*changes)
    for p in changes:
        git("add","--",p)
    git("diff","--cached","--check")
    git("commit","-m","Aider: checkpoint regional environment changes","--",*changes)
    git("push","origin","HEAD:refs/heads/"+BRANCH)
    comment("AIDER_CHECKPOINT_PUSHED "+git("rev-parse","HEAD")+"\n"+reason+
            "\nFiles: "+", ".join(changes)+"\nSource checkpoint, not a completed task. Unity not run.")
    print("AIDER_CHECKPOINT_PUSHED",git("rev-parse","HEAD"),flush=True)
    return True

def main():
    require(os.geteuid() != 0, "Run in the existing developer account, never as root")
    require(shutil.which("gh") and shutil.which("git"), "Git and GitHub CLI required")
    require(AIDER.is_file() and os.access(AIDER, os.X_OK), "Existing Aider executable unavailable")
    STATE.mkdir(parents=True, exist_ok=True)
    require(STATE.stat().st_uid == os.geteuid() and not STATE.stat().st_mode & 0o077,
            "Private local maintenance directory required")
    lockfd = os.open(STATE / "aider-aetherfall.lock", os.O_CREAT | os.O_RDWR | os.O_NOFOLLOW, 0o600)
    with os.fdopen(lockfd, "w") as lock:
        fcntl.flock(lock, fcntl.LOCK_EX | fcntl.LOCK_NB)
        for proc in Path("/proc").iterdir():
            if not proc.name.isdecimal() or int(proc.name) == os.getpid():
                continue
            try:
                if proc.stat().st_uid != os.geteuid():
                    continue
                args = (proc / "cmdline").read_bytes().split(b"\0")
                names = {Path(os.fsdecode(a)).name for a in args[:3]}
                require(not names.intersection({"aider", "aider_headless.py", "aider_headless_32.py", "aider-aetherfall.py"}),
                        "Another Aider process is active; no duplicate launch")
            except (FileNotFoundError, ProcessLookupError, PermissionError):
                continue

        repo = json.loads(gh("repos/" + REPO))
        require(repo.get("full_name", "").casefold() == REPO.casefold() and repo.get("owner", {}).get("id") == OWNER_ID
                and repo.get("private") is False, "Unexpected repository identity")
        require(repo.get("permissions", {}).get("push") is True, "Local GitHub account has no repository write permission")
        issue = json.loads(gh("repos/" + REPO + "/issues/1"))
        require(issue.get("number") == ISSUE and issue.get("state") == "open" and
                issue.get("repository_url") == "https://api.github.com/repos/" + REPO and
                issue.get("user", {}).get("id") == OWNER_ID and not issue.get("pull_request"),
                "Owner-authored open Aetherfall issue #1 not verified")
        require(issue.get("title", "").startswith("[Aider] 1"), "Wrong task title")
        require(BRANCH in issue.get("body", ""), "Wrong task branch")

        require(ROOT.parent.resolve() == HOME.resolve() / "development", "Unexpected development path")
        if not ROOT.exists():
            run(["git", "clone", "--single-branch", "--branch", BRANCH, URL, str(ROOT)], timeout=240)
        require(not ROOT.is_symlink() and ROOT.resolve() == ROOT and ROOT.stat().st_uid == os.geteuid(),
                "Wrong or unsafe Aetherfall checkout")
        remote = git("remote", "get-url", "origin")
        require(remote in (URL, URL.removesuffix(".git")), "Wrong repository origin")
        require(git("branch", "--show-current") == BRANCH, "Wrong branch; existing work preserved")
        initial=changed()
        if initial:backup_existing(initial)
        git("fetch", "origin", BRANCH)
        require(git("rev-parse", "HEAD") == git("rev-parse", "origin/" + BRANCH),
                "Local and remote branch differ; no reset or force push")
        if initial:
            save_checkpoint(initial, "Recovered from previous interrupted Aider run")
        if "--recover-only" in sys.argv:
            print("AIDER_RECOVERY_ONLY_DONE",flush=True)
            return
        probe = ROOT / ".git" / "aetherfall-write-check"
        with probe.open("x") as f:
            f.write("local write verified")
        probe.unlink()
        git("push", "--dry-run", "origin", "HEAD:refs/heads/" + BRANCH)

        free_model()
        key = private_key()
        helptext = run([str(AIDER), "--help"])
        def supported(flag):
            return bool(re.search(r"(?<![\w-])"+re.escape(flag)+r"(?![\w-])",helptext))
        required = ["--no-auto-commits", "--no-dirty-commits", "--no-analytics",
                    "--no-check-update", "--no-restore-chat-history",
                    "--no-suggest-shell-commands", "--edit-format", "--message-file", "--file"]
        for flag in required:
            require(supported(flag), "Installed Aider does not support required option " + flag)
        options = required[:-3] + ["--edit-format","diff"]
        if supported("--map-tokens"):
            options += ["--map-tokens","1024"]
        for flag in ("--no-pretty", "--no-gitignore", "--no-show-diffs", "--no-auto-test"):
            if supported(flag):
                options.append(flag)
            else:
                print("AIDER_OPTION_UNAVAILABLE_OPTIONAL",flag,flush=True)
        if supported("--timeout"):
            options += ["--timeout","240"]
        # The foreground process has no launcher-wide time limit.
        # PAGER=cat and GIT_PAGER=cat handle diff paging independently of flags.
        for name in FILES:
            require((ROOT / name).is_file() and not (ROOT / name).is_symlink(), "Missing or unsafe source " + name)

        receipt = comment("AIDER_AETHERFALL_PREFLIGHT_OK\n"
            "Repository Timotechnik/Project-Aetherfall, Issue #1, Branch proposal/aider-region-art verified locally. "
            "Local checkout write, GitHub issue read/comment and branch push dry-run verified. "
            "Existing free model metadata confirms zero pricing. Starting the graphics proposal; actual push and draft PR remain to be verified.")
        print("AIDER_AETHERFALL_PREFLIGHT_OK", receipt, flush=True)
        prompt = STATE / "aider-aetherfall-issue1-message.txt"
        fd = os.open(prompt, os.O_CREAT | os.O_EXCL | os.O_WRONLY | os.O_NOFOLLOW, 0o600)
        try:
            with os.fdopen(fd, "w", encoding="utf-8") as f:
                f.write("EDIT THE FILE NOW. Do not return a plan or promise. Use Aider's SEARCH/REPLACE blocks "
                        "to change Assets/Scripts/Campaign/WorldAtlas.cs only. This is the first source checkpoint "
                        "for Aetherfall issue #1, not the whole graphics assignment. "
                        "Add a small deterministic regional scenery detail pass in WorldAtlas.Build after the existing silhouettes. "
                        "Use the existing Palette, Routes, Places, Settlements, DistanceToRoute, Relief, and WorldGenerator.Primitive APIs "
                        "as actually declared in the file. Add visibly different props for all five chapter regions; "
                        "reuse materials where feasible and cap prop count. Exclude all route corridors, settlements and mission "
                        "footprints with conservative margins; keep bounds and every mission/site position unchanged. "
                        "Disable colliders on decorative props. Avoid duplicate geometry, new dependencies or other files. "
                        "Check names and method signatures against the supplied source. Output exact applicable SEARCH/REPLACE "
                        "edits with complete new method bodies, not prose, pseudocode, ellipses, or another plan. "
                        "No build, CI, merge, other projects, secrets, character/enemy/mission/audio changes. "
                        "After edits, briefly state what was changed and that Unity runtime remains unverified.\n")
            env = dict(os.environ)
            env["OPENROUTER_API_KEY"] = key
            env["GIT_PAGER"] = "cat"
            env["PAGER"] = "cat"
            env["MANPAGER"] = "cat"
            cmd = [str(AIDER), "--model", MODEL, "--weak-model", MODEL, "--editor-model", MODEL,
                   *options, "--message-file", str(prompt)]
            cmd += ["--file", "Assets/Scripts/Campaign/WorldAtlas.cs"]
            try:
                # Aider is a foreground process, not a one-hour job. API requests
                # keep their own timeout; no launcher-wide wall clock deadline.
                run(cmd, cwd=ROOT, env=env, capture=False, timeout=None)
            except (Blocked, KeyboardInterrupt, OSError) as exc:
                pending=changed()
                if pending:
                    backup_existing(pending)
                    save_checkpoint(pending,"Interrupted Aider turn; partial work only")
                raise Blocked("Aider ended early; no completion claim") from exc
        finally:
            prompt.unlink(missing_ok=True)

        require(git("branch", "--show-current") == BRANCH, "Branch changed during work")
        pending=changed()
        if pending:backup_existing(pending)
        changes=[p for p in pending if p!=".gitignore"]
        require(bool(changes), "Aider returned no new source file changes; no completion claim")
        save_checkpoint(pending,"Aider turn returned; full scope still needs review")
        existing = json.loads(run(["gh", "pr", "list", "--repo", REPO, "--head", BRANCH,
                                    "--state", "open", "--json", "url,isDraft"]))
        if existing:
            require(existing[0]["isDraft"], "Existing PR is not a draft; no automatic change")
            pr = existing[0]["url"]
        else:
            pr = run(["gh", "pr", "create", "--repo", REPO, "--head", BRANCH, "--base", "main", "--draft",
                      "--title", "Aider: regionale Landschaftsgestaltung (Vorschlag)", "--body",
                      "Arbeitsvorschlag zu #1. Keine Unity-Laufzeitpruefung oder Builds. "
                      "Geaenderte Dateien und fachliche Abnahme im Diff pruefen. Kein Merge."])
        comment("AIDER_AETHERFALL_FIRST_GRAPHICS_CHECKPOINT\nCommit: " + git("rev-parse", "HEAD") +
                "\nDraft-PR: " + pr + "\nDateien: " + ", ".join(changes) +
                "\nStatisch: git diff --check bestanden; Unity nicht ausgefuehrt. Nur erster WorldAtlas-Arbeitsblock; Rest von Issue #1 bleibt offen.")
        print("AIDER_AETHERFALL_DRAFT_PR", pr, flush=True)

if __name__ == "__main__":
    try:
        main()
    except (Blocked, OSError, ValueError, KeyError, subprocess.TimeoutExpired, decimal.InvalidOperation) as exc:
        # Blocked messages are fixed or contain only a verified file/flag; never publish raw errors.
        reason = str(exc) if isinstance(exc, Blocked) else type(exc).__name__
        print("AIDER_AETHERFALL_BLOCKED:", reason, file=sys.stderr, flush=True)
        sys.exit(1)
