#!/usr/bin/env bash
# Native coverage for the recovery display readiness gate. This mounts only an
# owned synthetic device directory inside a private mount and PID namespace.
set -euo pipefail

if [[ ${RUNNER_ENVIRONMENT:-} != github-hosted || $# -ne 1 || ! -d ${RUNNER_TEMP:-} ]]; then
    echo "Run the fixture on a disposable GitHub-hosted Linux runner." >&2
    exit 2
fi
out=$(realpath -m -- "$1")
if [[ $(dirname -- "$out") != "$(realpath -- "$RUNNER_TEMP")" || -e "$out" || -L "$out" ]]; then
    echo "Use a fresh output folder directly under RUNNER_TEMP." >&2
    exit 2
fi
repo=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/../.." && pwd)
mkdir -m 700 -- "$out" "$out/dev" "$out/reports"
cd -- "$repo"
source_sha=$(git rev-parse HEAD)
gcc -std=c11 -g -O0 -Wall -Wextra -Werror --coverage -fprofile-abs-path "-DSOURCE_COMMIT=\"$source_sha\"" \
    tests/scripts/recovery_display_fixture.c -o "$out/recovery-display-fixture"
host_mount_namespace=$(readlink /proc/self/ns/mnt)
sudo -n unshare --mount --propagation private --pid --fork --mount-proc \
    /bin/bash -ceu '
        test "$$" -eq 1
        test "$(readlink /proc/self/ns/mnt)" != "$1"
        mount --bind "$2/dev" /dev
        test "$(stat -c "%d:%i" /dev)" = "$(stat -c "%d:%i" "$2/dev")"
        "$2/recovery-display-fixture"
    ' bash "$host_mount_namespace" "$out"
cd -- "$out/reports"
gcov -b -c "$out/recovery-display-fixture-recovery_display_fixture.gcno"
test -s display-launch.c.gcov
