"""Build the review patch from the accepted UI-01 layer, never from HEAD alone."""
from pathlib import Path
import difflib
import hashlib
import subprocess
import sys

manifest = Path(sys.argv[1])
accepted = Path("artifacts/UI01/accepted-A1E27959")
base = {line[66:]: line[:64] for line in Path("artifacts/UI02/base.sha256").read_text().splitlines()}

def lines(data):
    return data.decode("utf-8-sig").replace("\r\n","\n").splitlines(keepends=True)

with manifest.with_suffix(".diff").open("x", encoding="utf-8", newline="") as output:
    for line in manifest.read_text().splitlines():
        name = line[66:]
        current = Path(name).read_bytes()
        if hashlib.sha256(current).hexdigest().upper() != line[:64]:
            raise ValueError(f"Changed after sealing: {name}")
        prior = b""
        if name in base:
            if (accepted / name).is_file():
                prior = (accepted / name).read_bytes()
            else:
                prior = subprocess.check_output(["git", "show", "5ac6bec54dcef8f005f3dc754435b843268affb5:" + name])
            # Clean tracked files may have mixed line endings in the working tree.
            if hashlib.sha256(prior).hexdigest().upper() != base[name] and (
                (accepted / name).is_file() or name in Path("artifacts/UI02/base.git").read_text()
            ):
                raise ValueError(f"Unknown baseline: {name}")
        output.writelines(difflib.unified_diff(lines(prior), lines(current),
            fromfile="a/"+name if prior else "/dev/null", tofile="b/"+name))
