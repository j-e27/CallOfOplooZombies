"""Windows build, checks and approved GitHub releases. No arguments only previews."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import subprocess
import sys
import time

import requests

ROOT = Path(__file__).resolve().parents[2]
BUILD = ROOT / "Build"
SETTINGS = ROOT / "Game/ProjectSettings/ProjectSettings.asset"
REPO = "j-e27/CallOfOplooZombies"
WEB = f"https://github.com/{REPO}"
API = f"https://api.github.com/repos/{REPO}"
VERSION = r"(?:0|[1-9]\d*)(?:\.(?:0|[1-9]\d*)){2}"
BUNDLE = re.compile(rb"(?m)^([ \t]*bundleVersion: )([0-9.]+)[ \t]*\r?$")


def require(ok, message):
    if not ok:
        raise RuntimeError(message)


def git(*args):
    return subprocess.check_output(["git", *args], cwd=ROOT, text=True, encoding="utf-8").strip()


def run(*args, env=None):
    print(">", *args, flush=True)
    startup = subprocess.STARTUPINFO()
    startup.dwFlags |= subprocess.STARTF_USESHOWWINDOW
    startup.wShowWindow = subprocess.SW_HIDE
    subprocess.run(args, cwd=ROOT, check=True, startupinfo=startup, env=env)


def powershell(script, *args):
    # Python can inherit PowerShell 7 modules that mask Windows PowerShell's Get-FileHash.
    env = os.environ.copy()
    env.pop("PSMODULEPATH", None)
    run("powershell.exe", "-NoProfile", "-ExecutionPolicy", "RemoteSigned", "-File", script, *args, env=env)


def signing():
    """Windows publisher signing options. Without the two settings the installer stays unsigned."""
    thumbprint = os.getenv("OPLOO_SIGN_THUMBPRINT", "").replace(" ", "")
    timestamp = os.getenv("OPLOO_SIGN_TIMESTAMP", "")
    require(bool(thumbprint) == bool(timestamp), "Set both OPLOO_SIGN_THUMBPRINT and OPLOO_SIGN_TIMESTAMP, or neither.")
    if not thumbprint:
        return []
    require(re.fullmatch(r"[0-9A-Fa-f]{40}", thumbprint), "OPLOO_SIGN_THUMBPRINT must be 40 hex digits.")
    return ["-PublisherThumbprint", thumbprint, "-TimestampUrl", timestamp]


def unity_path():
    version = (ROOT / "Game/ProjectSettings/ProjectVersion.txt").read_text().splitlines()[0].split()[1]
    return Path(os.getenv("OPLOO_UNITY", rf"C:\Program Files\Unity\Hub\Editor\{version}\Editor\Unity.exe"))


def check():
    unity = unity_path()
    require(unity.is_file(), f"Missing {unity}. Set OPLOO_UNITY to Unity.exe.")
    require(not os.getenv("OPLOO_BUILD_DIR"), "Unset OPLOO_BUILD_DIR to use Build/Windows.")
    BUILD.mkdir(exist_ok=True)
    before = SETTINGS.read_bytes()
    try:
        run(unity, "-batchmode", "-nographics", "-quit", "-projectPath", ROOT / "Game",
            "-executeMethod", "OplooBuild.Build", "-logFile", BUILD / "build.log")
    finally:
        # Unity sometimes adds trailing spaces. Preserve every pre-existing edit.
        after = SETTINGS.read_bytes()
        if after != before and [s.rstrip() for s in after.splitlines()] == [s.rstrip() for s in before.splitlines()]:
            SETTINGS.write_bytes(before)
    # Unity can finish a build with shaders that did not compile.
    require("Shader error in" not in (BUILD / "build.log").read_text(errors="replace"), "Shader error in Build/build.log")
    run(sys.executable, "tools/test.py")
    run(sys.executable, "tools/audit_cadence.py")
    powershell("tools/audit_stripping.ps1", "-Unity", unity)


def version_tuple(version):
    require(re.fullmatch(VERSION, version), f"Invalid version {version}")
    return tuple(map(int, version.split(".")))


def bundle():
    matches = BUNDLE.findall(SETTINGS.read_bytes())
    require(len(matches) == 1, "Expected one Unity bundleVersion")
    version = matches[0][1].decode()
    version_tuple(version)
    return version


def latest():
    response = requests.get(API + "/releases/latest", timeout=30)
    response.raise_for_status()
    version = response.json()["tag_name"].removeprefix("v")
    version_tuple(version)
    return version


def files(version):
    folder = BUILD / "Installer" / version
    return folder / "latest.oploo", folder / f"Oploo-Setup-{version}.exe"


def digest(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def fingerprints(version):
    manifest, setup = files(version)
    number, size, expected, signature = manifest.read_text(encoding="ascii").strip().split("|")
    require(number == version and signature and int(size) == setup.stat().st_size
            and expected.lower() == digest(setup), f"Invalid local release pair in {setup.parent}")
    return {manifest.name: digest(manifest), setup.name: expected.lower()}


def verify(version, attempts=1):
    expected = fingerprints(version)
    for attempt in range(attempts):
        try:
            require(latest() == version, f"Latest release is not v{version}")
            for path in files(version):
                print("Checking public download", path.name, flush=True)
                url = f"{WEB}/releases/latest/download/{path.name}"
                with requests.get(url, stream=True, timeout=90) as response:
                    response.raise_for_status()
                    sha = hashlib.sha256()
                    size = 0
                    for chunk in response.iter_content(1024 * 1024):
                        sha.update(chunk)
                        size += len(chunk)
                    require(size == path.stat().st_size and sha.hexdigest() == expected[path.name],
                            f"Public download differs from {path}")
            print(f"Verified v{version} installer and manifest against local copies.")
            return
        except (requests.RequestException, RuntimeError) as error:
            if attempt + 1 == attempts:
                raise
            print(error, "Retrying in 10 seconds...")
            time.sleep(10)


def github_session():
    token = os.getenv("GH_TOKEN") or os.getenv("GITHUB_TOKEN")
    if not token:
        result = subprocess.run(["git", "credential", "fill"], cwd=ROOT, text=True,
                                input=f"url={WEB}.git\n\n", stdout=subprocess.PIPE, check=True)
        token = next((line[9:] for line in result.stdout.splitlines() if line.startswith("password=")), None)
    require(token, "Set GH_TOKEN or sign in with Git Credential Manager.")
    session = requests.Session()
    session.headers["Authorization"] = "Bearer " + token
    return session


def api(session, method, path, **kwargs):
    base = API
    if path.endswith("/assets") and method == "POST":
        base = f"https://uploads.github.com/repos/{REPO}"
    response = session.request(method, base + path, timeout=600, allow_redirects=False, **kwargs)
    response.raise_for_status()
    require(200 <= response.status_code < 300, "Unexpected GitHub redirect")
    return response.json()


def check_asset(asset, path, hashes):
    require(asset["state"] == "uploaded" and asset["size"] == path.stat().st_size
            and asset.get("digest") == "sha256:" + hashes[path.name],
            f"GitHub size or digest mismatch for {path.name}. Inspect the draft.")


def publish_draft(session, version, previous, commit, notes, hashes):
    tag = "v" + version
    drafts = [r for r in api(session, "GET", "/releases?per_page=100") if r["tag_name"] == tag]
    require(len(drafts) <= 1, f"Multiple drafts for {tag}")
    if drafts:
        draft = drafts[0]
    else:
        draft = api(session, "POST", "/releases", json={
            "tag_name": tag, "name": f"Call of Oploo Zombies {version}", "body": notes,
            "target_commitish": commit, "draft": True, "prerelease": False})
    require(draft["draft"] and draft["target_commitish"] == commit and draft["body"] == notes,
            "Existing release differs from the intended draft. Inspect it on GitHub.")
    path = f"/releases/{draft['id']}"
    existing = {a["name"]: a for a in draft["assets"]}
    require(existing.keys() <= hashes.keys(), "Unexpected assets in draft")
    for file in files(version):
        if file.name in existing:
            check_asset(existing[file.name], file, hashes)
            continue
        print("Uploading", file.name, flush=True)
        with file.open("rb") as stream:
            asset = api(session, "POST", path + "/assets", params={"name": file.name},
                        headers={"Content-Type": "application/octet-stream"}, data=stream)
        check_asset(asset, file, hashes)

    current = api(session, "GET", path)
    uploaded = {a["name"]: a for a in current["assets"]}
    require(current["draft"] and current["tag_name"] == tag and current["target_commitish"] == commit
            and current["body"] == notes and uploaded.keys() == hashes.keys(), "Draft changed during upload")
    for file in files(version):
        check_asset(uploaded[file.name], file, hashes)
    require(latest() == previous, "Latest release changed during preparation")
    require(not git("ls-remote", "--tags", "origin", "refs/tags/" + tag), f"Tag {tag} already exists")
    release = api(session, "PATCH", path, json={"draft": False, "prerelease": False, "make_latest": "true"})
    print("Published", release["html_url"], flush=True)


def clean():
    require(not git("status", "--porcelain"), "Commit or set aside outstanding changes before releasing.")


def prepare(version, previous):
    folder = files(version)[0].parent
    receipt = folder / "candidate.json"
    if receipt.exists():
        saved = json.loads(receipt.read_text())
        require(saved["commit"] == git("rev-parse", "HEAD") and saved["hashes"] == fingerprints(version)
                and bundle() == version, "Candidate no longer matches HEAD or local files.")
    else:
        require(not folder.exists() and not (BUILD / "SetupTools" / f"stage-{version}").exists(),
                "Inspect the existing output and stage before rebuilding this version.")
        original = SETTINGS.read_bytes()
        updated = BUNDLE.sub(lambda m: m[0].replace(m[2], version.encode()), original)
        try:
            SETTINGS.write_bytes(updated)
            check()
            require(SETTINGS.read_bytes() == updated, "Unity changed other project settings. Review the diff.")
        except BaseException:
            if SETTINGS.read_bytes() == updated:
                SETTINGS.write_bytes(original)
            raise
        if original != updated:
            git("commit", "-m", f"Prepare Windows {version}", "--", str(SETTINGS))
        clean()
        commit = git("rev-parse", "HEAD")
        powershell("tools/installer/Build.ps1", "-Version", version, "-Repackage", *signing())
        saved = dict(commit=commit, hashes=fingerprints(version), tested_from=None)
        receipt.write_text(json.dumps(saved))
    if saved["tested_from"] != previous:
        powershell("tools/installer/Test.ps1", "-Old", previous, "-New", version)
        saved["tested_from"] = previous
        receipt.write_text(json.dumps(saved))
    clean()
    require(saved["commit"] == git("rev-parse", "HEAD") and saved["hashes"] == fingerprints(version),
            "Candidate changed while testing")
    return saved


def publish(version, notes):
    version_tuple(version)
    previous = latest()
    if previous == version:
        return verify(version, attempts=4)
    require(version_tuple(version) > version_tuple(previous) and version_tuple(version) >= version_tuple(bundle()),
            "Choose a version newer than GitHub and at least as high as Unity.")
    require(notes.strip(), "Supply release notes")
    clean()
    require(git("remote", "get-url", "--push", "origin") in (WEB, WEB + ".git")
            and git("rev-parse", "--abbrev-ref", "@{u}") == "origin/main"
            and git("branch", "--show-current") == "main", "Release from main tracking this project's origin/main.")
    remote = git("ls-remote", "origin", "refs/heads/main", f"refs/tags/v{version}").splitlines()
    require(len(remote) == 1 and remote[0].endswith("refs/heads/main"), "Check remote branch and tag")
    git("merge-base", "--is-ancestor", remote[0].split()[0], "HEAD")
    session = github_session()
    require(api(session, "GET", "")["permissions"]["push"], "GitHub write access required")
    require((BUILD / "SetupTools/compiler/tools/ISCC.exe").is_file(), "Restore Inno Setup per installer README")
    require((Path(os.environ["LOCALAPPDATA"]) / "OplooReleaseSigning/private.dpapi").is_file(),
            "Use the Windows release signing account")
    fingerprints(previous)
    print("Windows publisher signature:", "on" if signing() else "off", flush=True)
    saved = prepare(version, previous)
    git("push", "origin", saved["commit"] + ":refs/heads/main")
    publish_draft(session, version, previous, saved["commit"], notes, saved["hashes"])
    verify(version, attempts=6)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    modes = parser.add_mutually_exclusive_group()
    modes.add_argument("--check", action="store_true", help="Build and test the current Windows player")
    modes.add_argument("--verify", action="store_true", help="Compare latest public downloads to local files")
    modes.add_argument("--publish", metavar="VERSION", help="Build, test and publish an approved release")
    parser.add_argument("--notes", type=Path, help="UTF-8 Markdown release notes for --publish")
    args = parser.parse_args()
    if bool(args.publish) != bool(args.notes):
        parser.error("--publish and --notes must be used together")
    if args.check:
        check()
    elif args.verify:
        verify(latest())
    elif args.publish:
        publish(args.publish, args.notes.read_text(encoding="utf-8-sig").strip())
    else:
        previous = latest()
        major, minor, patch = version_tuple(previous)
        print(f"GitHub {previous} | Unity {bundle()} | next patch {major}.{minor}.{patch + 1}")
        print("Preview only. Build and test with --check. After approval use --publish VERSION --notes FILE.")


if __name__ == "__main__":
    try:
        main()
    except (OSError, ValueError, RuntimeError, subprocess.CalledProcessError) as error:
        sys.exit(f"Stopped: {error}")
