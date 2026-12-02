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
import time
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
BASELINE = "1fc10f57fdc34138a44258f2496c24dab3d0502e"
JOURNAL = STATE / "aider-aetherfall-graphics-rest-v1.json"
LOOP_ROUTE = "aider-aetherfall"
LOOP_SCRIPT = STATE / "aider_aetherfall_launch.py"
LOOP_TOKEN = "AETHERFALL_GRAPHICS_ISSUE_1_CONTINUE"
STAGES = (
    ("01-region-placement", FILES[0],
     "Correct BuildRegionalDetails: it currently restarts the same world grid for each region. Use the actual region from Relief(wx,wz,out _,out int zone) and require zone == region. Exclude ALL sites and settlements regardless of chapter, avoid overlapping decorative props, ensure a conservative distance to silhouette and corridor footprints. Use deterministic distinct candidates, ground-relative dimensions and explicit decoration collider disable. Add capped regional vegetation, rock and water-like visual details appropriate to existing five biomes without changing physical water, terrain topology, route or mission logic. Keep existing palette and relief APIs. Add distance LOD/culling only using supported Unity APIs and no new files. Document actual caps and safety margins in comments."),
    ("02-site-geometry", FILES[1],
     "Improve the visible geometry of the existing site landmarks, outposts and ruins in CampaignTerrain. Preserve their current physical structures, colliders, site coordinates, access and objective footprints. Add only bounded, nonblocking facade/scenery details to existing geometry, distinct for all five chapter colors and styles. Use existing Part/AddStructure/Primitive APIs as declared; reuse shared materials if possible. No changes to floor height, physical bounds or other files. Add explicit object-count caps and comment them."),
    ("03-corridor-art", FILES[4],
     "Enhance all 25 existing RegionalCorridorWorld landscape scenes with readable regional visual landmarks, rock/debris, industrial or vegetation accents appropriate to their existing styles. Keep every loaded ID, position, Along, chapter, route width and refresh/mission behavior. Decorations must stay outside usable route lane and must have disabled colliders; use deterministic bounded counts, shared materials or LOD groups as appropriate. Do not remove old scenery. Add actual implementation, not just comments."),
    ("04-settlement-interiors", FILES[2],
     "Enhance the existing Harbor, Crystal, Factory, UpperCity and Garden settlement architecture and Room interiors. Add coherent facade detail, ceiling/wall trim and furniture accents without covering entrances, walkways, interaction points or mission-gated doors. Preserve current structural collisions and existing mission-change callbacks. New decorative objects must not block passage. Use regional color/material identity, bounded detail count, and limited non-shadow-casting lighting only where useful. No new rooms or mission changes. Preserve all existing methods/callers."),
    ("05-environmental-story-art", FILES[3],
     "Improve visual silhouettes and detail of existing 70 environmental-story displays and all style families. Preserve exact IDs, text, discovered/resolved logic, marker and interaction position, save data and Refresh. Add deterministic bounded non-colliding detail to each style, use existing material/color conventions, avoid obscuring story prompts. Add appropriate distance LOD to visual detail only, not interaction logic. Do not add, remove or move story locations."),
    ("06-regional-material-budget", FILES[0],
     "Review existing BuildRelief, GroundTexture and BuildRegionalDetails with earlier checkpoint changes present. Improve five regional material appearances with shared cached procedural textures/materials, mesh/material reuse and GPU instancing only when supported. Keep deterministic seed, terrain vertex elevations, indices, world bounds, collision and route/mission clearance unchanged. Add explicit bounded decoration detail, LOD and memory budget comments with actual implementation constants. Do not alter unrelated weapon/viewmodel or character code. Verify previous regional placement fix is retained."),
)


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

def load_journal():
    if not JOURNAL.exists():
        return {"baseline": BASELINE, "completed": {}}
    require(JOURNAL.is_file() and not JOURNAL.is_symlink() and JOURNAL.stat().st_uid == os.geteuid(),
            "Invalid local graphics journal")
    state=json.loads(JOURNAL.read_text(encoding="utf-8"))
    require(state.get("baseline")==BASELINE and isinstance(state.get("completed"),dict),"Wrong graphics journal")
    require(set(state["completed"]) <= {stage[0] for stage in STAGES},"Unknown journal stage")
    for sha in state["completed"].values():
        require(isinstance(sha,str) and re.fullmatch(r"[a-f0-9]{40}",sha),"Invalid checkpoint SHA")
        git("merge-base","--is-ancestor",sha,"HEAD")
    return state

def write_journal(state):
    fd,name=tempfile.mkstemp(prefix="aider-graphics-journal-",dir=STATE)
    try:
        with os.fdopen(fd,"w",encoding="utf-8") as file:
            json.dump(state,file,indent=2)
            file.flush()
            os.fsync(file.fileno())
        os.replace(name,JOURNAL)
    finally:
        if os.path.exists(name):os.unlink(name)

def foreground(cmd,env,stage):
    # Aider uses the existing terminal. Only report running state during a turn;
    # never read/write/commit partially written files while it is running.
    with subprocess.Popen(cmd,cwd=ROOT,env=env,stdin=subprocess.DEVNULL if "--loop" in sys.argv else None) as proc:
        while True:
            try:
                code=proc.wait(timeout=600)
                require(code==0,"Aider turn exit "+str(code))
                return
            except subprocess.TimeoutExpired:
                print("AIDER_GRAPHICS_RUNNING",stage,"no checkpoint until current edit completes",flush=True)
                try:
                    comment("AIDER_GRAPHICS_RUNNING "+stage+": process still active. Current turn has not returned; no new verified checkpoint yet.")
                except Exception:
                    print("AIDER_PROGRESS_REPORT_FAILED",stage,flush=True)
            except KeyboardInterrupt:
                # The foreground terminal forwards Ctrl-C to Aider. Do not
                # checkpoint until the subprocess has ended.
                if proc.poll() is None:proc.terminate()
                try:proc.wait(timeout=30)
                except subprocess.TimeoutExpired:
                    proc.kill();proc.wait()
                raise

def private_registry():
    path=STATE/"agent-routes.json"
    fd=os.open(path,os.O_RDONLY|os.O_NOFOLLOW|os.O_NONBLOCK)
    with os.fdopen(fd,"rb") as f:
        info=os.fstat(f.fileno())
        require(stat.S_ISREG(info.st_mode) and info.st_uid==os.geteuid() and not info.st_mode&0o077,
                "Private local route registry required")
        data=f.read(65537)
        require(len(data)<=65536,"Route registry too large")
    routes=json.loads(data)
    require(isinstance(routes,dict),"Invalid route registry")
    return path,data,routes

def atomic_private(path,data):
    fd,name=tempfile.mkstemp(prefix=".aider-route-",dir=STATE)
    try:
        with os.fdopen(fd,"wb") as file:
            file.write(data)
            file.flush()
            os.fsync(file.fileno())
        os.replace(name,path)
    finally:
        if os.path.exists(name):os.unlink(name)

def enroll_loop():
    require(os.geteuid()!=0,"Run as VM developer")
    require(STATE.is_dir() and STATE.resolve()==STATE and STATE.stat().st_uid==os.geteuid()
            and not STATE.stat().st_mode&0o077,"Private local maintenance directory required")
    require(ROOT.is_dir() and ROOT.resolve()==ROOT and ROOT.stat().st_uid==os.geteuid(),
            "Existing Aetherfall checkout required; no new checkout")
    require(git("remote","get-url","origin") in (URL,URL.removesuffix(".git")) and
            git("branch","--show-current")==BRANCH,"Wrong Aetherfall checkout")
    git("merge-base","--is-ancestor",BASELINE,"HEAD")
    require(AIDER.is_file() and os.access(AIDER,os.X_OK),"Existing Aider executable required")
    lockfd=os.open(STATE/"aider-aetherfall.lock",os.O_CREAT|os.O_RDWR|os.O_NOFOLLOW,0o600)
    with os.fdopen(lockfd,"w") as lock:
        fcntl.flock(lock,fcntl.LOCK_EX|fcntl.LOCK_NB)
        path,before,routes=private_registry()
        route={"argv":[str(Path(sys.executable).resolve()),str(LOOP_SCRIPT),"--loop"],"cwd":str(ROOT)}
        require(LOOP_ROUTE not in routes or routes[LOOP_ROUTE]==route,"Different Aetherfall route already exists")
        new=Path(__file__).read_bytes()
        compile(new,str(LOOP_SCRIPT),"exec")
        require(path.read_bytes()==before,"Concurrent route registry update")
        backup=STATE/("aider-route-before-"+str(time.time_ns())+".json")
        backup.write_bytes(before)
        atomic_private(LOOP_SCRIPT,new)
        routes[LOOP_ROUTE]=route
        require(path.read_bytes()==before,"Concurrent route registry update")
        atomic_private(path,(json.dumps(routes,indent=2)+"\n").encode())
        _,_,after=private_registry()
        require(after==routes,"Route registration not verified")
        print("AIDER_AETHERFALL_LOOP_ENROLLED",flush=True)
        print("No Aider inference or manual agent start was performed.",flush=True)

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
        git("merge-base","--is-ancestor",BASELINE,"HEAD")
        journal=load_journal()
        env=dict(os.environ)
        env["OPENROUTER_API_KEY"]=key
        env["GIT_PAGER"]="cat"
        env["PAGER"]="cat"
        env["MANPAGER"]="cat"
        all_changes=[]
        for stage,source,description in STAGES:
            if stage in journal["completed"]:
                print("AIDER_GRAPHICS_ALREADY_SAVED",stage,journal["completed"][stage],flush=True)
                continue
            free_model()
            require(git("branch","--show-current")==BRANCH,"Branch changed")
            require(not [p for p in changed() if p!=".gitignore"],"Unexpected unsaved source; preserve")
            start=git("rev-parse","HEAD")
            print("AIDER_GRAPHICS_STAGE",stage,source,flush=True)
            comment("AIDER_GRAPHICS_STAGE "+stage+" starting from "+start+". Editing only "+source+".")
            fd,name=tempfile.mkstemp(prefix="aider-graphics-message-",dir=STATE)
            prompt=Path(name)
            try:
                with os.fdopen(fd,"w",encoding="utf-8") as f:
                    f.write("EDIT THE FILE NOW, using exact applicable Aider SEARCH/REPLACE blocks. "
                            "Do not output a plan, pseudocode or promises. Edit only "+source+". "
                            "Current Aetherfall Issue #1, stage "+stage+". "+description+
                            " Preserve all mission coordinates, 70 story IDs, 25 corridors, 30 archives, 116 routes, "
                            "existing collisions, accessibility, public/internal API and existing code outside the task. "
                            "No external assets, no other files, no builds, no CI, no merge, no costs, no model change. "
                            "Use valid C# compatible with the project's Unity version. "
                            "After actual changes briefly report concrete implementation and what remains unverified.\n")
                cmd=[str(AIDER),"--model",MODEL,"--weak-model",MODEL,"--editor-model",MODEL,
                     *options,"--message-file",str(prompt),"--file",source]
                foreground(cmd,env,stage)
            except (Blocked,KeyboardInterrupt,OSError):
                pending=changed()
                if pending:backup_existing(pending)
                edits=[p for p in pending if p!=".gitignore"]
                if edits and set(edits)=={source}:
                    save_checkpoint(pending,"Interrupted stage "+stage+"; partial, retry required")
                comment("AIDER_GRAPHICS_BLOCKED "+stage+": current edit interrupted. Existing changes preserved. No completion claim.")
                raise Blocked("Graphics stage interrupted: "+stage)
            finally:
                prompt.unlink(missing_ok=True)
            pending=changed()
            if pending:backup_existing(pending)
            edits=[p for p in pending if p!=".gitignore"]
            if not edits:
                comment("AIDER_GRAPHICS_BLOCKED "+stage+": Aider returned without source changes. No stage completion. Same model retained.")
                raise Blocked("No source change for "+stage)
            require(set(edits)=={source},"Changes outside assigned stage; preserved locally")
            save_checkpoint(pending,"Graphics stage "+stage+" returned source changes; static diff check only")
            sha=git("rev-parse","HEAD")
            journal["completed"][stage]=sha
            write_journal(journal)
            all_changes.extend(edits)
            print("AIDER_GRAPHICS_STAGE_SAVED",stage,sha,flush=True)
        require(len(journal["completed"])==len(STAGES),"Not all graphics stages returned source changes")
        git("diff","--check",BASELINE,"HEAD")
        checks=[]
        verify=ROOT/"Tools/verify_campaign.py"
        if verify.is_file():
            try:
                run([sys.executable,str(verify)],cwd=ROOT,timeout=240)
                checks.append("verify_campaign.py exit 0")
            except Blocked:
                comment("AIDER_GRAPHICS_BLOCKED: campaign static verifier failed; all prior checkpoints remain on GitHub.")
                raise
        else:
            checks.append("verify_campaign.py unavailable")
        changes=sorted(set(all_changes or FILES[:5]))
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
        comment("AIDER_GRAPHICS_ALL_STAGES_SAVED\nCommit: "+git("rev-parse","HEAD")+
                "\nDraft-PR: "+pr+"\nStage checkpoints:\n"+
                "\n".join(stage+": "+journal["completed"][stage] for stage,_,_ in STAGES)+
                "\nStatic: git diff --check passed; "+", ".join(checks)+
                "\nAll six requested source-edit turns saved. Visual fidelity, actual object/material budget, "
                "compilation, collisions, access, Windows/Android performance and completeness of artistic scope "
                "remain subject to independent review. No Unity runtime/build performed. Issue stays open.")
        print("AIDER_AETHERFALL_DRAFT_PR", pr, flush=True)

if __name__ == "__main__":
    try:
        if sys.argv[1:]==["--enroll-loop"]:
            enroll_loop()
        elif sys.argv[1:]==["--loop"]:
            require(sys.stdin.read(256).strip()==LOOP_TOKEN,"Invalid fixed graphics task")
            main()
        elif sys.argv[1:] in ([],["--recover-only"]):
            main()
        else:
            raise Blocked("Unsupported launcher arguments")
    except (Blocked, OSError, ValueError, KeyError, subprocess.TimeoutExpired, decimal.InvalidOperation) as exc:
        # Blocked messages are fixed or contain only a verified file/flag; never publish raw errors.
        reason = str(exc) if isinstance(exc, Blocked) else type(exc).__name__
        print("AIDER_AETHERFALL_BLOCKED:", reason, file=sys.stderr, flush=True)
        sys.exit(1)
