#!/usr/bin/env python3
"""Update the Scoop manifest using the hash read from the published release sidecar."""

from __future__ import annotations

import argparse
import json
import re
import sys
from pathlib import Path

VERSION_RE = re.compile(r"^\d+\.\d+\.\d+$")
HASH_RE = re.compile(r"^[a-fA-F0-9]{64}$")

REPO = "Vraxo/Styly"
ARCHIVE_BASE = "styly"


def version_key(version: str) -> tuple[int, int, int]:
    if not VERSION_RE.fullmatch(version):
        raise ValueError(f"not a release version: {version!r}")
    major, minor, patch = (int(part) for part in version.split("."))
    return major, minor, patch


def validate_hash(value: str, label: str) -> str:
    if not HASH_RE.fullmatch(value):
        raise ValueError(f"{label} must be a 64-character SHA-256 hex digest")
    return value.lower()


def update_manifest(path: Path, version: str, sha256: str) -> tuple[bool, bool]:
    """Update the existing manifest in place, preserving its formatting.

    Returns (changed, skipped_as_newer).
    """
    src = path.read_text(encoding="utf-8")
    version_match = re.search(r'"version":\s*"([^\"]+)"', src)
    if not version_match:
        raise ValueError(f"version field not found in {path}")

    current_version = version_match.group(1)
    if version_key(current_version) > version_key(version):
        print(
            f"manifest already at {current_version} "
            f"(newer than {version}); nothing to do"
        )
        return False, True

    changed = False
    if version_key(current_version) < version_key(version):
        src = (
            src[: version_match.start()]
            + f'"version": "{version}"'
            + src[version_match.end() :]
        )
        changed = True
        print(f"version bumped {current_version} -> {version}")
    else:
        print(f"version already at {version}; repairing URL/hash if needed")

    url_pattern = re.compile(
        r"releases/download/v\d+(?:\.\d+){2}/"
        + re.escape(ARCHIVE_BASE)
        + r"-\d+(?:\.\d+){2}-win-x64\.zip"
    )
    url_match = url_pattern.search(src)
    if not url_match:
        raise ValueError(f"download URL not found in {path}")
    expected_url = f"releases/download/v{version}/{ARCHIVE_BASE}-{version}-win-x64.zip"
    if url_match.group(0) != expected_url:
        src = src[: url_match.start()] + expected_url + src[url_match.end() :]
        changed = True
        print(f"URL updated to v{version}")
    else:
        print(f"URL already matches v{version}")

    hash_match = re.search(r'"hash":\s*"([a-fA-F0-9]{64})"', src)
    if not hash_match:
        raise ValueError(
            f"literal hash not found in {path}; "
            "the autoupdate hash URL is not the literal architecture hash"
        )
    if hash_match.group(1).lower() != sha256:
        src = src[: hash_match.start(1)] + sha256 + src[hash_match.end(1) :]
        changed = True
        print("hash updated from the published release sidecar")
    else:
        print("hash already matches the published sidecar")

    # Guard against a partial or malformed edit before writing the manifest.
    manifest = json.loads(src)
    archive_url = manifest["architecture"]["64bit"]["url"]
    archive_hash = manifest["architecture"]["64bit"]["hash"]
    if archive_url != f"https://github.com/{REPO}/{expected_url}":
        raise ValueError("URL coherence check failed")
    if archive_hash.lower() != sha256:
        raise ValueError("hash coherence check failed")

    if changed:
        path.write_text(src, encoding="utf-8")
    return changed, False


def update_manifests(bucket_dir: Path, version: str, sha256: str) -> bool:
    version_key(version)
    sha256 = validate_hash(sha256, "hash")
    manifest_path = bucket_dir / f"{ARCHIVE_BASE}.json"
    if not manifest_path.is_file():
        raise ValueError(f"manifest not found: {manifest_path}")

    changed, skipped_as_newer = update_manifest(manifest_path, version, sha256)
    return changed and not skipped_as_newer


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--bucket-dir", type=Path, default=Path("bucket"))
    parser.add_argument("--version", required=True)
    parser.add_argument("--hash", required=True, help="SHA-256 of the release ZIP sidecar")
    args = parser.parse_args(argv)

    try:
        changed = update_manifests(args.bucket_dir, args.version, args.hash)
    except (OSError, ValueError, json.JSONDecodeError) as exc:
        print(f"manifest update failed: {exc}", file=sys.stderr)
        return 1

    if not changed:
        print("no manifest changes")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
