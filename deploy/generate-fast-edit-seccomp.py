#!/usr/bin/env python3
"""Generate the Docker seccomp profile for Fast edit's nested bubblewrap sandbox."""

import argparse
import hashlib
import json
from pathlib import Path
from urllib.request import urlopen

MOBY_PROFILE = (
    "https://raw.githubusercontent.com/moby/profiles/"
    "a0fa70805f742f7da15b367770d802ea2a86c68b/seccomp/default.json"
)
MOBY_SHA256 = "3320527d4568265ac97a077609b1bfd4cfd0d789eeb9239b7e094b1526675406"


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path, help="Set SANDBOX_FAST_EDIT_SECCOMP_PROFILE to this file inside the server.")
    args = parser.parse_args()

    with urlopen(MOBY_PROFILE, timeout=15) as response:
        baseline = response.read()
    if hashlib.sha256(baseline).hexdigest() != MOBY_SHA256:
        raise SystemExit("Moby seccomp profile checksum mismatch.")

    profile = json.loads(baseline)
    profile["syscalls"].append({
        "names": ["clone", "unshare", "mount", "umount2", "pivot_root"],
        "action": "SCMP_ACT_ALLOW",
        "comment": "Allow the unprivileged bubblewrap sandbox inside the Fast edit toolchain container.",
    })
    args.output.write_text(json.dumps(profile, indent=2) + "\n")


if __name__ == "__main__":
    main()
