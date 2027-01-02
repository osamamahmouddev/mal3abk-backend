"""Verified FTPS deployment with backups, fail-fast uploads and binary rollback.

Password is read only from MONSTERASP_FTP_PASSWORD. Defaults to a read-only
preflight; pass --apply after completing the release checks. Server settings
and web.config are preserved. Additive startup migrations are not rolled back.
"""
import argparse
import ftplib
import hashlib
import io
import json
import os
from pathlib import Path
import ssl
import time
import urllib.request

REMOTE_ROOT = "/wwwroot"


def connect():
    ftp = ftplib.FTP_TLS(context=ssl.create_default_context(), timeout=45)
    ftp.connect(os.environ.get("MONSTERASP_FTP_SERVER", "site103465.siteasp.net"))
    ftp.login(os.environ.get("MONSTERASP_FTP_USERNAME", "site103465"), os.environ["MONSTERASP_FTP_PASSWORD"])
    ftp.prot_p()
    ftp.cwd(REMOTE_ROOT)
    return ftp


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def files_to_publish(root):
    for path in sorted(root.rglob("*")):
        if not path.is_file():
            continue
        relative = path.relative_to(root)
        name = relative.name.lower()
        if name == "web.config" or name.startswith("appsettings") or name == "app_offline.htm":
            continue
        if name.endswith(".pdb") or str(relative).startswith(("runtimes/linux", "runtimes/osx")):
            continue
        yield path, relative.as_posix()


def ensure_parent(ftp, relative):
    current = REMOTE_ROOT
    for part in Path(relative).parts[:-1]:
        entries = dict(ftp.mlsd(current))
        if part not in entries:
            ftp.mkd(current + "/" + part)
        elif entries[part].get("type") != "dir":
            raise RuntimeError("Remote path is not a directory")
        current += "/" + part


def store_verified(ftp, relative, path):
    ensure_parent(ftp, relative)
    target = REMOTE_ROOT + "/" + relative
    with path.open("rb") as source:
        ftp.storbinary("STOR " + target, source)
    actual = hashlib.sha256()
    ftp.retrbinary("RETR " + target, actual.update)
    if actual.hexdigest() != digest(path):
        raise RuntimeError("Uploaded file hash mismatch: " + relative)


def ready(url, contract_url=None, required_paths=()):
    for _ in range(18):
        try:
            with urllib.request.urlopen(url, timeout=15) as response:
                if response.status == 200 and b"Healthy" in response.read():
                    if contract_url:
                        with urllib.request.urlopen(contract_url, timeout=15) as contract:
                            paths = json.load(contract).get("paths", {})
                        if not all(path in paths for path in required_paths):
                            time.sleep(5)
                            continue
                    return True
        except (OSError, ValueError):
            pass
        time.sleep(5)
    return False


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--publish-dir", type=Path, default=Path(__file__).resolve().parent.parent / "publish")
    parser.add_argument("--backup-dir", type=Path, required=True)
    parser.add_argument("--health-url", default="http://mal3abk.runasp.net/health/ready")
    parser.add_argument("--contract-url", help="Optional anonymous OpenAPI endpoint for the release smoke check")
    parser.add_argument("--require-path", action="append", default=[])
    parser.add_argument("--apply", action="store_true")
    args = parser.parse_args()
    if not (args.publish_dir / "Malabak.Api.dll").is_file():
        raise RuntimeError("Publish artifact is missing Malabak.Api.dll")
    args.backup_dir.mkdir(parents=True, exist_ok=False, mode=0o700)
    ftp = connect()
    try:
        listings = {"": dict(ftp.mlsd(REMOTE_ROOT))}
        if "app_offline.htm" in listings[""]:
            raise RuntimeError("Site is already offline; inspect the existing deployment first")
        changes = []
        for local, relative in files_to_publish(args.publish_dir):
            parent = Path(relative).parent.as_posix()
            parent = "" if parent == "." else parent
            # Walk only directories confirmed present in their parent's listing.
            current = ""
            present = True
            for part in Path(parent).parts:
                if part not in listings[current] or listings[current][part].get("type") != "dir":
                    present = False
                    break
                current = (current + "/" + part).lstrip("/")
                if current not in listings:
                    listings[current] = dict(ftp.mlsd(REMOTE_ROOT + "/" + current))
            existing = present and Path(relative).name in listings[current]
            backup = args.backup_dir / relative
            if existing:
                backup.parent.mkdir(parents=True, exist_ok=True)
                with backup.open("wb") as output:
                    ftp.retrbinary("RETR " + REMOTE_ROOT + "/" + relative, output.write)
                backup.chmod(0o600)
                if digest(local) == digest(backup):
                    continue
            changes.append({"path": relative, "existed": bool(existing), "sha256": digest(local)})
        (args.backup_dir / "manifest.json").write_text(json.dumps(changes, indent=2))
        print(f"Preflight complete: {len(changes)} changed files; settings preserved; backups saved.", flush=True)
        if not args.apply or not changes:
            return
        touched = []
        offline = False
        try:
            ftp.storbinary("STOR " + REMOTE_ROOT + "/app_offline.htm", io.BytesIO(b"Maintenance in progress"))
            offline = True
            time.sleep(5)
            for index, change in enumerate(changes, 1):
                relative = change["path"]
                touched.append(change)  # Includes partial uploads if the connection fails.
                store_verified(ftp, relative, args.publish_dir / relative)
                print(f"Verified upload {index}/{len(changes)}", flush=True)
            ftp.delete(REMOTE_ROOT + "/app_offline.htm")
            offline = False
            if not ready(args.health_url, args.contract_url, args.require_path):
                raise RuntimeError("Readiness failed after deployment")
            print("Deployment completed; readiness is healthy.", flush=True)
        except BaseException:
            # A new connection also handles a dropped upload/control connection.
            try:
                ftp.close()
                ftp = connect()
                ftp.storbinary("STOR " + REMOTE_ROOT + "/app_offline.htm", io.BytesIO(b"Maintenance in progress"))
                offline = True
                time.sleep(5)
                for change in reversed(touched):
                    if change["existed"]:
                        store_verified(ftp, change["path"], args.backup_dir / change["path"])
                    else:
                        parent = Path(change["path"]).parent.as_posix()
                        remote_parent = REMOTE_ROOT if parent == "." else REMOTE_ROOT + "/" + parent
                        entries = dict(ftp.mlsd(remote_parent))
                        if Path(change["path"]).name in entries:
                            ftp.delete(REMOTE_ROOT + "/" + change["path"])
                ftp.delete(REMOTE_ROOT + "/app_offline.htm")
                offline = False
                print("Previous binaries restored; readiness: " + str(ready(args.health_url)), flush=True)
            finally:
                if offline:
                    print("Rollback interrupted; site left offline. Restore from the saved backup.", flush=True)
            raise
    finally:
        ftp.close()


if __name__ == "__main__":
    main()
