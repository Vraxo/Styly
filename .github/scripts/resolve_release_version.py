#!/usr/bin/env python3
"""Resolve the date-based release version; same-day rebuilds reuse it."""
import argparse
from datetime import datetime, timezone
import os
import re


def parse_version(value):
    if not re.fullmatch(r"\d+\.\d+\.\d+", value):
        raise ValueError(f"Expected a numeric version such as 2026.12.7, got {value!r}")
    return tuple(map(int, value.split(".")))


def resolve_version(requested):
    return ".".join(map(str, parse_version(requested)))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--version", default="")
    args = parser.parse_args()
    today = datetime.now(timezone.utc)
    requested = args.version.strip() or f"{today.year}.{today.month}.{today.day}"
    version = resolve_version(requested)
    print(f"Release version: {version} (existing assets will be replaced)")
    with open(os.environ["GITHUB_OUTPUT"], "a", encoding="utf-8") as output:
        output.write(f"version={version}\n")


if __name__ == "__main__":
    main()
