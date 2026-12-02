"""Stage an internal company-light pack, or upload one explicitly reviewed version."""

import argparse
import hashlib
import json
import os
import re
import tempfile
from pathlib import Path


REPOSITORY = Path(__file__).resolve().parents[2]
DEFAULT_SOURCE = REPOSITORY / "artifacts/local/public-data/companies/company_lights.json"
DEFAULT_STAGE_ROOT = Path.home() / "Documents/Codex/2026-11-27/opendart-volume100/daily/firebase-stage"
SAFE_SINGLE_DOCUMENT_BYTES = 900 * 1024
MAX_COMMIT_BYTES = 8 * 1024 * 1024
MAX_COMMIT_WRITES = 400
COLLECTION = "hongdalInternalCompanyLightPacks"
UPLOAD_OPT_IN = "HONGDAL_APPROVE_COMPANY_LIGHTS_FIRESTORE"


def write_atomic(destination, data):
    descriptor, name = tempfile.mkstemp(dir=destination.parent)
    temporary = Path(name)
    try:
        with os.fdopen(descriptor, "wb") as handle:
            handle.write(data)
            handle.flush()
            os.fsync(handle.fileno())
        os.replace(temporary, destination)
    finally:
        temporary.unlink(missing_ok=True)


def stage(source, stage_root):
    source = source.resolve(strict=True)
    data = source.read_bytes()
    pack = json.loads(data.decode("utf-8-sig"))
    if (not isinstance(pack, dict) or type(pack.get("schema_version")) is not int or
            pack["schema_version"] != 1 or pack.get("access") != "internal-only"):
        raise ValueError("Expected a version 1 internal-only company light pack.")
    companies = pack.get("companies")
    if (not isinstance(companies, list) or not companies or
            any(not isinstance(company, dict) for company in companies) or
            type(pack.get("target_count")) is not int or pack["target_count"] != len(companies)):
        raise ValueError("Company and target counts must agree.")

    stage_root = stage_root.resolve()
    if any((directory / ".git").exists() for directory in (stage_root, *stage_root.parents)):
        raise ValueError("Choose a private staging directory outside Git working trees.")

    digest = hashlib.sha256(data).hexdigest()
    stage_directory = stage_root / digest
    if stage_directory.resolve().parent != stage_root:
        raise ValueError("The staging directory resolves outside the private root.")
    stage_directory.mkdir(parents=True, exist_ok=True)
    payload = stage_directory / "company_lights.json"
    if payload.resolve().parent != stage_directory:
        raise ValueError("The staged payload resolves outside the private version directory.")
    if payload != source and (not payload.exists() or payload.read_bytes() != data):
        write_atomic(payload, data)

    manifest = {
        "status": "local-stage-only",
        "access": "internal-only",
        "company_count": len(companies),
        "sha256": digest,
        "byte_count": len(data),
        "single_firestore_document_candidate": len(data) <= SAFE_SINGLE_DOCUMENT_BYTES,
        "single_document_review_cap_bytes": SAFE_SINGLE_DOCUMENT_BYTES,
        "payload_file": payload.name,
        "required_before_remote_upload": [
            "Operator approval of project, database, and data version",
            "Authenticated readers allowlisted by Firestore Security Rules",
            "No game-client writes and no public Firebase Hosting copy",
            "Exclude jsonText and headerJson from Firestore indexing",
        ],
    }
    write_atomic(stage_directory / "stage.json", (json.dumps(manifest, indent=2) + "\n").encode())
    return stage_directory, manifest


def require_upload_approval(args):
    if os.environ.get(UPLOAD_OPT_IN) != "1" or not args.confirm_private_rules:
        raise ValueError(f"Explicit access-rule review and {UPLOAD_OPT_IN}=1 are required for upload.")
    if not re.fullmatch(r"[a-z][a-z0-9-]{4,28}[a-z0-9]", args.project or ""):
        raise ValueError("Supply the reviewed Google Cloud project ID with --project.")
    if args.database != "(default)" and not re.fullmatch(r"[a-z][a-z0-9-]{2,61}[a-z0-9]", args.database or ""):
        raise ValueError("Supply the reviewed database ID with --database.")
    if not re.fullmatch(r"[a-fA-F0-9]{64}", args.reviewed_sha256 or ""):
        raise ValueError("Supply the reviewed local stage SHA-256 with --reviewed-sha256.")


def prepare_firestore_commit(data, project, database, reviewed_sha256):
    digest = hashlib.sha256(data).hexdigest()
    if digest != reviewed_sha256.lower():
        raise ValueError("The staged bytes differ from the reviewed SHA-256.")
    payload = json.loads(data.decode("utf-8-sig"))
    companies = payload["companies"]
    database_resource = f"projects/{project}/databases/{database}"
    document = f"{database_resource}/documents/{COLLECTION}/{digest}"
    manifest_fields = {
        "sourceSha256": {"stringValue": digest},
        "access": {"stringValue": "internal-only"},
        "companyCount": {"integerValue": str(len(companies))},
    }
    writes = []

    if len(data) <= SAFE_SINGLE_DOCUMENT_BYTES:
        manifest_fields["layout"] = {"stringValue": "single-json"}
        manifest_fields["jsonText"] = {"stringValue": data.decode("utf-8")}
    else:
        if len(companies) + 1 > MAX_COMMIT_WRITES:
            raise ValueError("This pack exceeds the atomic upload write limit.")
        header = {key: value for key, value in payload.items() if key != "companies"}
        header_json = json.dumps(header, ensure_ascii=False, separators=(",", ":"))
        if len(header_json.encode("utf-8")) > SAFE_SINGLE_DOCUMENT_BYTES:
            raise ValueError("The company pack header exceeds the supported document size.")
        manifest_fields["layout"] = {"stringValue": "company-json-by-sequence"}
        manifest_fields["headerJson"] = {"stringValue": header_json}
        for index, company in enumerate(companies):
            company_json = json.dumps(company, ensure_ascii=False, separators=(",", ":"))
            if len(company_json.encode("utf-8")) > SAFE_SINGLE_DOCUMENT_BYTES:
                raise ValueError("A company row exceeds the supported document size.")
            writes.append({"update": {
                "name": f"{document}/companies/{index:04d}",
                "fields": {"jsonText": {"stringValue": company_json}},
            }})

    writes.append({"update": {"name": document, "fields": manifest_fields}})
    body = json.dumps({"writes": writes}, ensure_ascii=False, separators=(",", ":")).encode("utf-8")
    if len(body) > MAX_COMMIT_BYTES:
        raise ValueError("This pack exceeds the atomic upload request size limit.")
    return f"https://firestore.googleapis.com/v1/{database_resource}/documents:commit", body, len(writes)


def upload_firestore(stage_directory, args):
    data = (stage_directory / "company_lights.json").read_bytes()
    url, body, write_count = prepare_firestore_commit(data, args.project, args.database, args.reviewed_sha256)
    try:
        from google.auth import default
        from google.auth.exceptions import GoogleAuthError
        from google.auth.transport.requests import AuthorizedSession
        from requests.exceptions import RequestException
    except ImportError:
        raise ValueError("Firestore upload requires google-auth and requests in the authorized Python environment.") from None
    try:
        credentials, _ = default(scopes=["https://www.googleapis.com/auth/datastore"])
        with AuthorizedSession(credentials) as session:
            response = session.post(url, data=body, headers={"Content-Type": "application/json"},
                                    timeout=45, allow_redirects=False)
    except (GoogleAuthError, RequestException):
        raise ValueError("Firestore authentication or transport failed. Check the authorized environment and remote version.") from None
    if response.status_code != 200:
        raise ValueError(f"Firestore commit returned HTTP {response.status_code}. No receipt was accepted.")
    try:
        commit_time = response.json().get("commitTime")
    except (AttributeError, ValueError):
        commit_time = None
    if not commit_time:
        raise ValueError("Firestore response lacked a commit time. Check the remote version before retrying.")
    return {"status": "uploaded", "project": args.project, "database": args.database,
            "write_count": write_count, "commit_time": commit_time}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source", type=Path, default=DEFAULT_SOURCE)
    parser.add_argument("--stage-root", type=Path, default=DEFAULT_STAGE_ROOT)
    parser.add_argument("--upload", action="store_true", help="upload an explicitly reviewed version through Google ADC")
    parser.add_argument("--project")
    parser.add_argument("--database")
    parser.add_argument("--reviewed-sha256")
    parser.add_argument("--confirm-private-rules", action="store_true",
                        help="attest that rules restrict reads to approved users and disable game-client writes")
    args = parser.parse_args()
    try:
        if args.upload:
            require_upload_approval(args)
        elif args.project or args.database or args.reviewed_sha256 or args.confirm_private_rules:
            raise ValueError("Remote destination and approval arguments require --upload.")
        directory, manifest = stage(args.source, args.stage_root)
        if args.upload:
            manifest.update(upload_firestore(directory, args))
    except (ValueError, OSError) as error:
        parser.exit(2, f"Staging failed: {error}\n")
    print(json.dumps({"path": str(directory), **manifest}, indent=2, ensure_ascii=False))


if __name__ == "__main__":
    main()
