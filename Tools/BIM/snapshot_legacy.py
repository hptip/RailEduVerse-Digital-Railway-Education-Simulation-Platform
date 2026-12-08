"""Take a consistent read-only SQLite snapshot, including committed WAL pages."""
import argparse
from contextlib import closing
import gzip
import hashlib
import json
import shutil
import sqlite3
import tempfile
from pathlib import Path

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path)
    parser.add_argument("archive", type=Path)
    args = parser.parse_args()
    if not args.source.is_file() or args.archive.exists():
        raise ValueError("Provide an existing source and a new archive path.")
    args.archive.parent.mkdir(parents=True, exist_ok=True)
    uri = args.source.resolve().as_uri() + "?mode=ro"
    with tempfile.TemporaryDirectory(dir=args.archive.parent) as temp:
        copy = Path(temp) / "snapshot.db"
        with closing(sqlite3.connect(uri, uri=True, timeout=10)) as source, closing(sqlite3.connect(copy)) as target:
            source.execute("PRAGMA query_only=ON")
            source.backup(target, pages=256, sleep=.1)
            if target.execute("PRAGMA quick_check").fetchall() != [("ok",)]:
                raise ValueError("Archived SQLite failed integrity check.")
        digest = hashlib.file_digest(copy.open("rb"), "sha256").hexdigest()
        with copy.open("rb") as input_file, args.archive.open("xb") as output_file:
            with gzip.GzipFile(fileobj=output_file, mode="wb", filename="", compresslevel=5, mtime=0) as archive:
                shutil.copyfileobj(input_file, archive, 1024 * 1024)
        print(json.dumps(dict(archive=str(args.archive), bytes=copy.stat().st_size, sha256=digest)))

if __name__ == "__main__":
    main()
