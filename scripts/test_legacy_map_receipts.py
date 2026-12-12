"""Check direct uninstall using the two archived DAT releases, without installing a game.

Use --audit to replay all hosts and verify the sparse SHA-256 receipts. --write
regenerates those receipts with the Windows/GDI+ font set in test_map_label_history.py.
Only named Git objects are compiled, never DLLs from a game directory.
"""
import argparse
import gzip
import hashlib
import os
from pathlib import Path
import shutil
import subprocess
import tempfile

ROOT = Path(__file__).resolve().parents[1]
RECEIPTS = ROOT / "src/installer/legacy_map_receipts.tsv.gz"
REVISIONS = ("b5ea171664f6cd68063e9d3fd05d24e1d3f867f4", "1f739f05ae50f1ef5da4e3ee040f5587e7e2b1f8")
CSC = Path(os.environ.get("WINDIR", "C:/Windows")) / "Microsoft.NET/Framework64/v4.0.30319/csc.exe"


def replay(rev, collect):
    def blob(path):
        return subprocess.check_output(["git", "show", f"{rev}:{path}"], cwd=ROOT)

    with tempfile.TemporaryDirectory(prefix="cmo-legacy-map-") as tmp:
        work = Path(tmp)
        inputs = {"ChineseMapTiles.dat": "assets/placenames/ChineseMapTiles.dat",
                  "CMOLocalizer.json": "dict/CMOLocalizer.json"}
        for layer in ("Cities", "Synoptic"):
            inputs[f"WW/PlacenameSets/{layer}/0000_0000.wwp"] = f"assets/placenames/{layer}.wwp"
        hashes = []
        for local, source in inputs.items():
            path = work / "game" / local
            path.parent.mkdir(parents=True, exist_ok=True)
            data = blob(source)
            path.write_bytes(data)
            hashes.append(hashlib.sha256(data).hexdigest().upper())
        renderer = blob("src/shared/MapLabelRenderer.cs").decode("utf-8-sig")
        (work / "historical.cs").write_text(renderer.replace("namespace CMOShared", "namespace Historical"),
                                            encoding="utf-8")
        options = ["/define:BEFORE_REGIONS"] if rev == REVISIONS[0] else []
        if not collect:
            options.append(f"/resource:{RECEIPTS},LEGACY_MAP_RECEIPTS")
            # Install writes the engine but these isolated checks never load it.
            (work / "stub.bin").write_bytes(b"test engine")
            options.append("/resource:stub.bin,CMOLocalizer.dll")
            for name, path in {"CMOLocalizer.json": "dict/CMOLocalizer.json",
                               "PLACE_CITIES": "assets/placenames/Cities.wwp",
                               "PLACE_SYNOPTIC": "assets/placenames/Synoptic.wwp"}.items():
                options.append(f"/resource:{ROOT / path},{name}")
        sources = ["shared/CMOShared.cs", "shared/MapLabelRenderer.cs", "shared/MapLabelCache.cs",
                   "shared/MapLabelOriginalCache.cs", "installer/CMO_Chinese_Setup.cs", "tests/LegacyMapReceiptTests.cs"]
        exe = work / "check.exe"
        print(rev, flush=True)
        subprocess.run([CSC, "/nologo", "/codepage:65001", "/langversion:5", "/optimize+", "/target:exe",
                        "/main:LegacyMapReceiptTests", f"/out:{exe}", "/r:System.Drawing.dll,System.Windows.Forms.dll",
                        "/r:System.IO.Compression.dll,System.IO.Compression.FileSystem.dll", *options, "historical.cs",
                        *(ROOT / "src" / f for f in sources)], cwd=work, check=True)
        if not collect:
            for mode in ("modified", "interrupted", "retry"):
                alternate = work / mode
                shutil.copytree(work / "game", alternate / "game")
                subprocess.run([exe, mode], cwd=alternate, check=True)
        subprocess.run([exe, "collect" if collect else "test"], cwd=work, check=True)
        if collect:
            header = "@" + "\t".join(hashes) + "\n"
            return (header + (work / "delta.tsv").read_text(encoding="utf-8")).encode("ascii")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--audit", action="store_true")
    mode.add_argument("--write", action="store_true")
    args = parser.parse_args()
    if args.write or args.audit:
        payload = b"".join(replay(rev, True) for rev in REVISIONS)
        if args.write:
            RECEIPTS.write_bytes(gzip.compress(payload, mtime=0))
        elif gzip.decompress(RECEIPTS.read_bytes()) != payload:
            raise SystemExit("Archived PNG receipts differ from actual rendering")
    for revision in REVISIONS:
        replay(revision, False)
