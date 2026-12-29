"""Audit Moka locale draft coverage against the canonical Korean/English table."""
import argparse
import csv
import pathlib
import re
import sys
from collections import Counter

LOCALES = ("fr", "de", "es", "tr", "zh-TW", "th", "ja", "fil")
ROOT = pathlib.Path(__file__).resolve().parents[2]
FOLDER = ROOT / "Assets/CatMergeTown/Resources/CatMergeTown/Localization"
TOKEN = re.compile(r"\{(?:(\d+)|(?:a(\d+))|(item)(?:!|:[^}]+)?)\}")
TAG = re.compile(r"<[^<>]+>")

def read(path):
    with path.open(encoding="utf-8-sig", newline="") as f:
        return list(csv.DictReader(f))

def tokens(value):
    return Counter(next(group for group in m.groups() if group is not None) for m in TOKEN.finditer(value))

def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--strict", action="store_true", help="Fail on any missing nonblank English row or token mismatch.")
    args = parser.parse_args()
    source = read(FOLDER / "en.csv")
    keys = [r["ko"] for r in source]
    expected = {r["ko"]: r for r in source if r["en"].strip()}
    issues = 0
    print(f"Source: {len(keys)} keys; {len(expected)} nonblank English drafts.")
    for locale in LOCALES:
        file = FOLDER / (locale + ".csv")
        if not file.exists():
            print(f"{locale}: missing file"); issues += 1; continue
        rows = read(file)
        data = {r["ko"]: r.get("text", "") for r in rows}
        order_ok = [r["ko"] for r in rows] == keys
        missing = [k for k in expected if not data.get(k, "").strip()]
        mismatch = []
        for k, s in expected.items():
            t = data.get(k, "")
            if t.strip() and (tokens(s["en"]) != tokens(t) or Counter(TAG.findall(s["en"])) != Counter(TAG.findall(t))):
                mismatch.append(k)
        print(f"{locale}: {len(expected)-len(missing)}/{len(expected)} translated; "
              f"missing={len(missing)} placeholders/tags={len(mismatch)} order={'OK' if order_ok else 'BAD'}")
        if mismatch:
            print("  examples: " + " | ".join(mismatch[:3]))
        issues += len(missing) + len(mismatch) + (not order_ok)
    return 1 if args.strict and issues else 0

if __name__ == "__main__":
    sys.exit(main())
