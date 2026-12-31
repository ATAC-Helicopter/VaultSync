"""Require a visible VaultSync X11 window on a dedicated disposable CI display.

Run inside xvfb-run -a, using an isolated application profile. This establishes
window visibility, not interactive login, responsiveness or the original font hang.
"""
import argparse
import json
import os
import signal
import subprocess
import time
from pathlib import Path


def xdotool(*args):
    result = subprocess.run(["xdotool", *args], capture_output=True, encoding="utf-8", errors="replace", timeout=5)
    return result.stdout.strip() if result.returncode == 0 else ""


def main_window_titles():
    localization = Path(__file__).resolve().parents[1] / "Localization"
    titles = {json.loads(path.read_text(encoding="utf-8-sig"))["Shell.Title"]
              for path in localization.glob("strings.*.json")}
    if "VaultSync" not in titles or any(not isinstance(t, str) or not t for t in titles):
        raise RuntimeError("Canonical main window titles missing or invalid")
    return titles


def owned_visible_window(group):
    titles = main_window_titles()
    for window in xdotool("search", "--onlyvisible", "--name", ".+").splitlines():
        if not window.isdecimal():
            continue
        try:
            pid = int(xdotool("getwindowpid", window))
            if pid <= 0 or os.getpgid(pid) != group:
                continue
        except (ValueError, ProcessLookupError, PermissionError):
            continue
        title = xdotool("getwindowname", window)
        if title not in titles:
            continue
        # An independently owned, mapped window must also have usable bounds.
        geometry = dict(line.split("=", 1) for line in
                        xdotool("getwindowgeometry", "--shell", window).splitlines() if "=" in line)
        try:
            width, height = int(geometry["WIDTH"]), int(geometry["HEIGHT"])
        except (KeyError, ValueError):
            continue
        if width > 0 and height > 0:
            return {"window": window, "pid": pid, "width": width, "height": height, "title": title}
    return None


def wait_for_window(process, timeout):
    start = time.monotonic()
    previous = None
    while time.monotonic() - start < timeout:
        if process.poll() is not None:
            raise RuntimeError("VaultSync exited before visible-window qualification")
        current = owned_visible_window(process.pid)
        # Require the same mapped window on two consecutive polls.
        if current is not None and current == previous and process.poll() is None:
            return dict(current, seconds=round(time.monotonic() - start, 3))
        previous = current
        time.sleep(0.5)
    raise RuntimeError("VaultSync did not present an owned visible main window before timeout")


def qualify(executable, timeout):
    if (os.environ.get("GITHUB_ACTIONS") != "true"
            or os.environ.get("RUNNER_ENVIRONMENT") != "github-hosted"
            or not os.environ.get("DISPLAY")):
        raise RuntimeError("Linux window qualification requires a disposable CI X11 display")
    runner_temp = Path(os.environ["RUNNER_TEMP"]).resolve(strict=True)
    profile = os.environ.get("VAULTSYNC_CONFIG_DIR")
    if not profile or not Path(profile).resolve().is_relative_to(runner_temp):
        raise RuntimeError("An isolated VaultSync profile is required")
    launcher = executable.resolve(strict=True)
    if (launcher.name != "VaultSync.UI" or not launcher.is_file() or executable.is_symlink()
            or not (launcher == Path("/opt/vaultsync/VaultSync.UI") or launcher.is_relative_to(runner_temp))):
        raise ValueError("Expected the installed VaultSync launcher or a disposable runner fixture")
    process = subprocess.Popen([str(launcher)], start_new_session=True)
    try:
        return wait_for_window(process, timeout)
    finally:
        # Terminate only the process group created by this invocation.
        for signum in (signal.SIGTERM, signal.SIGKILL):
            try:
                os.killpg(process.pid, signum)
            except ProcessLookupError:
                break
            try:
                process.wait(timeout=5)
                break
            except subprocess.TimeoutExpired:
                if signum == signal.SIGKILL:
                    raise


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("executable", type=Path)
    parser.add_argument("--timeout", type=int, default=60, choices=range(1, 121))
    args = parser.parse_args()
    print(json.dumps(qualify(args.executable, args.timeout)))


if __name__ == "__main__":
    main()
