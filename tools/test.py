"""Run the scripted tests of the Windows player side by side.

python tools/test.py                 the standard check before a merge
python tools/test.py bus giant       only these parts of the Survival test
python tools/test.py lan             every test with more than one player on this PC
python tools/test.py --list          all names
"""
import argparse
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
import re
import subprocess
import sys
import threading
import time

ROOT = Path(__file__).resolve().parents[1]
# The Survival test runs as three copies of the game. These parts go to the other two.
RULES = ["sparrows", "farmer", "versus", "bots", "upstairs"]
WORLD = ["supplies", "bus", "giant", "stats", "history", "quests"]
PARTS = ["tally", "feed", "spread", *RULES, "timing", "scaling", "paces", "swings", "custom", "rules", "spawns", *WORLD]

# name: (players, arguments, text that every log must hold, longest time in seconds)
SOLO = {
    "walk": (1, "-oplooTest", "OPLOO smoke passed=True", 300),
    "survival": (1, "-oplooSurvivalTest -oplooSkip " + ",".join(RULES + WORLD), "Survival passed=True", 420),
    "survival-rules": (1, "-oplooSurvivalTest -oplooOnly " + ",".join(RULES), "Survival parts passed=True", 420),
    "survival-world": (1, "-oplooSurvivalTest -oplooOnly " + ",".join(WORLD), "Survival parts passed=True", 420),
}
MAP = {
    "ground": (1, "-oplooGround", "Match areas passed=True", 300),
    "ruins": (1, "-oplooRuins", "Ruins arrivals blocked=0 lane=0 passed=True", 300),
    "climb": (1, "-oplooClimb", "Climb passed=True", 300),
    "glass": (1, "-oplooGlass", "Glass passed=True", 300),
}
LAN = {
    "squad": (2, "", "Squad test seat=", 180),
    "ride": (2, "-oplooRideTest", "Ride test seat=", 180),
    "gust": (2, "-oplooGustTest", "Gust test seat=", 120),
    "versus-lan": (2, "-oplooVersusTest", "Versus test finished passed=True", 300),
    "bots-lan": (1, "-oplooBotTest", "Bot test finished passed=True", 240),
    "join": (2, "-oplooJoinTest", "Join in progress", 150),
    "lobby": (3, "-oplooTransferTest", "Transfer seat=", 150),
    "handover": (3, "-oplooLiveTransfer", "Live transfer seat=", 180),
    "host-loss": (3, "-oplooHostLoss", "Live transfer seat=", 210),
    "handover-giant": (3, "-oplooBossTransfer", "Live transfer seat=", 180),
    "handover-teams": (3, "-oplooTeamTransfer", "Live transfer seat=", 180),
}
TESTS = {**SOLO, **MAP, **LAN}
GROUPS = {"standard": list(SOLO), "map": list(MAP), "lan": list(LAN), "all": list(TESTS)}

started = []
lock = threading.Lock()


def launch(player, arguments, log):
    log.unlink(missing_ok=True)
    startup = None
    if sys.platform == "win32":
        startup = subprocess.STARTUPINFO()
        startup.dwFlags |= subprocess.STARTF_USESHOWWINDOW
        startup.wShowWindow = subprocess.SW_HIDE
    process = subprocess.Popen([str(player), "-batchmode", *arguments, "-logFile", str(log)], cwd=ROOT, startupinfo=startup)
    with lock:
        started.append(process)
    return process


def read(log):
    return log.read_text(encoding="utf-8", errors="replace") if log.exists() else ""


def play(name, test, player, folder, lane, pictures, extra):
    """One test with all its players. Returns the problems it found."""
    size, flags, marker, limit = test
    flags = flags.split()
    began = time.monotonic()
    end = began + limit
    team = name in LAN
    logs = [folder / (f"{name}-{seat}.log" if size > 1 else f"{name}.log") for seat in range(size)]
    run = []
    for seat, log in enumerate(logs):
        if team:
            arguments = ["-oplooSquadTest", str(seat), str(size), "-oplooLane", str(lane), *flags]
            if pictures:
                arguments.append("-oplooSquadCapture")
        else:
            arguments = flags
        run.append(launch(player, arguments + extra, log))
        # Guests look for a room that has to be there first.
        while team and seat == 0 and size > 1 and "Host room ready" not in read(log):
            if run[0].poll() is not None or time.monotonic() > end:
                break
            time.sleep(0.5)
    problems = []
    for process, log in zip(run, logs):
        try:
            code = process.wait(max(1, end - time.monotonic()))
        except subprocess.TimeoutExpired:
            process.kill()
            process.wait()
            code = f"none, stopped after {limit} seconds"
        text = read(log)
        if code != 0 or marker not in text:
            problems.append(f"{log}: exit code {code}")
            lines = [line.strip() for line in text.splitlines()
                     if re.search(r"=False\b|Exception\b|blocked at", line)]
            problems += ["    " + line[:300] for line in lines[:12]]
    with lock:
        print(f"{'FAILED' if problems else 'passed'}  {name}  {time.monotonic() - began:.0f} s", flush=True)
    return problems


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("names", nargs="*", help="tests, parts of the Survival test or groups; default: standard")
    parser.add_argument("--list", action="store_true", help="show all names")
    parser.add_argument("--player", type=Path, default=ROOT / "Build/Windows/Call of Oploo Zombies.exe")
    parser.add_argument("--games", type=int, default=6, help="most copies of the game at once (default 6)")
    parser.add_argument("--pictures", action="store_true", help="also take the pictures of the LAN tests")
    parser.add_argument("--flags", default="", help='more arguments for the game, as --flags="-oplooQuality 1"')
    args = parser.parse_args()
    if args.list:
        for group, names in GROUPS.items():
            print(f"{group}: {' '.join(names)}")
        print(f"parts of the Survival test: {' '.join(PARTS)}")
        return 0
    chosen, parts = {}, []
    for name in args.names or ["standard"]:
        if name in GROUPS:
            chosen.update({n: TESTS[n] for n in GROUPS[name]})
        elif name in TESTS:
            chosen[name] = TESTS[name]
        elif name in PARTS:
            parts.append(name)
        else:
            parser.error(f"Unknown test {name}. Use --list.")
    if parts:
        chosen["parts"] = (1, "-oplooSurvivalTest -oplooOnly " + ",".join(parts), "Survival parts passed=True", 420)
    if not args.player.is_file():
        parser.error(f"Build the player first: {args.player}")
    folder = ROOT / "Build/Tests"
    folder.mkdir(parents=True, exist_ok=True)

    began = time.monotonic()
    seats = args.games
    free = threading.Condition()
    problems = []

    def task(item):
        nonlocal seats
        lane, (name, test) = item
        need = min(test[0], args.games)
        with free:
            free.wait_for(lambda: seats >= need)
            seats -= need
        try:
            found = play(name, test, args.player, folder, lane, args.pictures, args.flags.split())
        except Exception as error:
            found = [f"{name}: {error}"]
        finally:
            with free:
                seats += need
                free.notify_all()
        problems.extend(found)

    # Lane 0 is where normal games look for rooms.
    order = list(enumerate(sorted(chosen.items(), key=lambda t: -t[1][3]), 1))
    try:
        with ThreadPoolExecutor(len(order)) as pool:
            list(pool.map(task, order))
    finally:
        for process in started:
            if process.poll() is None:
                process.kill()
    print(*problems, sep="\n")
    print(f"{'FAILED' if problems else 'All passed'} in {time.monotonic() - began:.0f} s. Logs: {folder}")
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main())
