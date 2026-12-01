"""Revisioned BIM mutations for the existing classroom Flask application."""
import datetime
import hashlib
import json
import math
import re
import uuid
from urllib.parse import urlsplit

from flask import g, jsonify, request


STAGES = {"Planning", "Design", "Construction", "Operation", "Maintenance", "Upgrade"}
NAMESPACES = {"rail", "bridge", "infrastructure"}
WORK = ("Planned", "Assigned", "InProgress", "Review", "Done")
DEFECT = {
    "Open": {"Monitoring", "Handling"},
    "Monitoring": {"Handling", "Closed"},
    "Handling": {"Monitoring", "Closed"},
    "Closed": {"Open"},
}
KINDS = {
    "Inspection", "Defect", "WorkOrder", "Maintenance", "Replacement", "Document", "TechnicalProfile", "StageRecord",
}
TYPES = {
    ".pdf": "application/pdf", ".png": "image/png", ".jpg": "image/jpeg", ".jpeg": "image/jpeg",
    ".webp": "image/webp", ".xlsx": "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
}


def prepare(connection):
    connection.executescript("""
        CREATE TABLE IF NOT EXISTS bim_project_access (
            project_key TEXT NOT NULL, user_id INTEGER NOT NULL REFERENCES users(id) ON DELETE CASCADE,
            can_write INTEGER NOT NULL CHECK(can_write IN (0,1)), PRIMARY KEY(project_key,user_id)
        );
        CREATE TABLE IF NOT EXISTS bim_asset_catalog (
            project_key TEXT NOT NULL, namespace TEXT NOT NULL, asset_id TEXT NOT NULL,
            PRIMARY KEY(project_key,namespace,asset_id)
        );
        CREATE TABLE IF NOT EXISTS bim_asset_access (
            project_key TEXT NOT NULL, user_id INTEGER NOT NULL, namespace TEXT NOT NULL, asset_id TEXT NOT NULL,
            can_write INTEGER NOT NULL CHECK(can_write IN (0,1)), PRIMARY KEY(project_key,user_id,namespace,asset_id),
            FOREIGN KEY(project_key,user_id) REFERENCES bim_project_access(project_key,user_id) ON DELETE CASCADE,
            FOREIGN KEY(project_key,namespace,asset_id) REFERENCES bim_asset_catalog(project_key,namespace,asset_id) ON DELETE CASCADE
        );
        CREATE TABLE IF NOT EXISTS bim_record (
            project_key TEXT NOT NULL, operation_id TEXT NOT NULL, namespace TEXT NOT NULL, asset_id TEXT NOT NULL,
            revision INTEGER NOT NULL, snapshot TEXT NOT NULL, PRIMARY KEY(project_key,operation_id)
        );
        CREATE TABLE IF NOT EXISTS bim_mutation (
            cursor INTEGER PRIMARY KEY AUTOINCREMENT, project_key TEXT NOT NULL, mutation_id TEXT NOT NULL,
            operation_id TEXT NOT NULL, base_revision INTEGER NOT NULL, revision INTEGER NOT NULL,
            namespace TEXT NOT NULL, asset_id TEXT NOT NULL, actor INTEGER NOT NULL,
            digest TEXT NOT NULL, snapshot TEXT NOT NULL, recorded TEXT NOT NULL,
            UNIQUE(project_key,mutation_id), UNIQUE(project_key,operation_id,revision)
        );
        CREATE INDEX IF NOT EXISTS bim_mutation_delta ON bim_mutation(project_key,cursor);
    """)


def clean_uuid(value):
    if not isinstance(value, str) or not re.fullmatch(r"[a-f0-9]{32}", value):
        raise ValueError("Mã định danh thay đổi không hợp lệ.")
    return uuid.UUID(hex=value).hex


def revision(value, minimum=0):
    if type(value) is not int or not minimum <= value <= 2_147_483_647:
        raise ValueError("Revision không hợp lệ.")
    return value


def may_access(connection, project, namespace, asset, write=False):
    row = connection.execute("""
        SELECT p.can_write AS project_write, a.can_write AS asset_write
        FROM bim_project_access p JOIN bim_asset_access a USING(project_key,user_id)
        JOIN bim_asset_catalog c USING(project_key,namespace,asset_id)
        WHERE p.project_key=? AND p.user_id=? AND a.namespace=? AND a.asset_id=?
    """, (project, g.user["id"], namespace, asset)).fetchone()
    return row is not None and (not write or row["project_write"] and row["asset_write"])


def validate_snapshot(snapshot, previous):
    if not isinstance(snapshot, dict) or set(snapshot) != {"Namespace", "AssetId", "Stage", "Kind", "State", "Revision", "Data"}:
        raise ValueError("Snapshot BIM không đúng schema.")
    namespace, asset = snapshot["Namespace"], snapshot["AssetId"]
    if namespace not in NAMESPACES or not isinstance(asset, str) or not 1 <= len(asset) <= 180:
        raise ValueError("AssetKey không hợp lệ.")
    kind, state = snapshot["Kind"], snapshot["State"]
    if snapshot["Stage"] not in STAGES or kind not in KINDS:
        raise ValueError("Loại hoặc giai đoạn không hợp lệ.")
    if previous and any(previous[key] != snapshot[key] for key in ("Namespace", "AssetId", "Stage", "Kind")):
        raise ValueError("Định danh của hồ sơ đã tạo là bất biến.")
    old = previous["State"] if previous else None
    if kind == "WorkOrder":
        allowed = {WORK[0]} if old is None else {old, WORK[(WORK.index(old) + 1) % len(WORK)]}
        if old == "Done":
            allowed = {"Done", "Assigned"}
    elif kind == "Defect":
        allowed = {"Open"} if old is None else {old, *DEFECT[old]}
    else:
        allowed = {"Confirmed"}
    if state not in allowed:
        raise ValueError("Chuyển trạng thái không hợp lệ.")
    data = snapshot["Data"]
    if not isinstance(data, dict):
        raise ValueError("Nội dung hồ sơ không hợp lệ.")
    text_keys = {"Title", "Category", "SourceRef", "Date", "Person", "Location", "Condition", "Notes", "Due", "Result", "RelatedId",
                 "VerificationId", "Priority", "Materials", "Successor", "DocumentUri", "MediaType", "DocumentRevision"}
    if set(data) - text_keys - {"DocumentBytes", "EstimatedCost", "ActualCost", "Measurements", "Fields"}:
        raise ValueError("Trường hồ sơ không hợp lệ.")
    if any(data.get(key) is not None and not isinstance(data[key], str) for key in text_keys):
        raise ValueError("Trường văn bản chứa kiểu dữ liệu sai.")
    value = lambda key: (data.get(key) or "").strip()
    if not 1 <= len(value("Title")) <= 160:
        raise ValueError("Tiêu đề không hợp lệ.")
    for key in ("Date", "Due"):
        if value(key):
            datetime.date.fromisoformat(value(key))
            if not re.fullmatch(r"\d{4}-\d{2}-\d{2}", value(key)):
                raise ValueError("Ngày phải theo yyyy-MM-dd.")
    if value("Date") and value("Due") and value("Due") < value("Date"):
        raise ValueError("Hạn không thể trước ngày ghi nhận.")
    if kind == "Inspection" and any(not value(key) for key in ("Date", "Person", "Condition", "Notes")):
        raise ValueError("Phiếu kiểm tra chưa đủ nội dung bắt buộc.")
    if kind == "Defect" and any(not value(key) for key in ("Date", "Notes", "Priority")):
        raise ValueError("Khiếm khuyết chưa đủ nội dung bắt buộc.")
    if kind == "WorkOrder" and state != "Planned" and not value("Person"):
        raise ValueError("Cần người phụ trách.")
    if (kind in {"Maintenance", "Replacement"} or kind == "WorkOrder" and state in {"Review", "Done"}) and not value("Result"):
        raise ValueError("Thiếu kết quả thực hiện.")
    for key in ("EstimatedCost", "ActualCost"):
        cost = data.get(key, 0)
        if type(cost) not in (int, float) or not math.isfinite(cost) or cost < 0:
            raise ValueError("Chi phí không hợp lệ.")
    measurements = data.get("Measurements") or []
    if not isinstance(measurements, list) or len(measurements) > 25:
        raise ValueError("Vượt giới hạn phép đo.")
    for measurement in measurements:
        if not isinstance(measurement, dict) or set(measurement) != {"Name", "Unit", "Value"}:
            raise ValueError("Phép đo không hợp lệ.")
        if any(not isinstance(measurement[k], str) or not measurement[k].strip() for k in ("Name", "Unit")):
            raise ValueError("Phép đo cần có tên và đơn vị.")
        number = measurement["Value"]
        if type(number) not in (int, float) or not math.isfinite(number):
            raise ValueError("Giá trị đo không hợp lệ.")
    fields = data.get("Fields") or []
    if not isinstance(fields, list) or len(fields) > 50:
        raise ValueError("Vượt giới hạn thông số.")
    keys = set()
    for field in fields:
        if (not isinstance(field, dict) or set(field) != {"Key", "Value", "Unit"} or
                any(not isinstance(field[key], str) for key in field) or not 1 <= len(field["Key"].strip()) <= 80):
            raise ValueError("Thông số không hợp lệ.")
        key = field["Key"].strip().casefold()
        if key in keys:
            raise ValueError("Khóa thông số bị lặp.")
        keys.add(key)
    if kind in {"TechnicalProfile", "StageRecord"} and not fields and not value("Notes"):
        raise ValueError("Hồ sơ cần thông số hoặc diễn giải.")
    if kind == "Document":
        uri = urlsplit(value("DocumentUri"))
        ext = uri.path.lower().rsplit(".", 1)[-1]
        size = data.get("DocumentBytes")
        mime = TYPES.get("." + ext)
        if (uri.scheme != "https" or not uri.hostname or uri.username or not mime or mime != value("MediaType").lower()
                or type(size) is not int or not 0 < size <= 25 * 1024 * 1024):
            raise ValueError("Metadata tài liệu không hợp lệ.")
    return namespace, asset


def validate_links(conn, project, operation, snapshot):
    kind, state, data = snapshot["Kind"], snapshot["State"], snapshot["Data"]

    def related(field):
        key = clean_uuid(data.get(field))
        row = conn.execute("SELECT snapshot FROM bim_record WHERE project_key=? AND operation_id=?",
                           (project, key)).fetchone()
        if not row or key == operation:
            raise ValueError("Không tìm thấy hồ sơ liên kết hợp lệ.")
        other = json.loads(row["snapshot"])
        if any(other[field] != snapshot[field] for field in ("Namespace", "AssetId")):
            raise ValueError("Liên kết phải thuộc cùng tài sản.")
        return other

    if data.get("RelatedId"):
        parent = related("RelatedId")
        target = {"Defect": "Inspection", "WorkOrder": "Defect", "Maintenance": "WorkOrder", "Replacement": "WorkOrder"}.get(kind)
        if target and parent["Kind"] != target or kind == "Defect" and parent["State"] != "Confirmed":
            raise ValueError("Loại hoặc trạng thái hồ sơ liên kết không hợp lệ.")
    if kind == "Defect" and state == "Closed":
        check = related("VerificationId")
        if (check["Kind"] != "Inspection" or check["State"] != "Confirmed" or
                data.get("VerificationId") == data.get("RelatedId") or check["Data"].get("Date", "") < data.get("Date", "")):
            raise ValueError("Cần một lần kiểm tra lại đã xác nhận.")


def register(app, get_db, require_auth):
    def denied():
        return jsonify(message="Tài khoản chưa được cấp quyền BIM."), 403

    @app.post("/api/bim/v3/<project>/mutations")
    @require_auth()
    def mutate(project):
        if request.content_length is not None and request.content_length > 65_536:
            return jsonify(message="Mutation quá lớn."), 413
        body = request.get_json(silent=True)
        try:
            if not isinstance(body, dict) or set(body) != {"MutationId", "OperationId", "BaseRevision", "Snapshot"}:
                raise ValueError("Mutation không đúng schema.")
            mid = clean_uuid(body["MutationId"])
            operation = clean_uuid(body["OperationId"])
            base = revision(body["BaseRevision"])
            snap = body["Snapshot"]
            if not isinstance(snap, dict):
                raise ValueError("Snapshot không hợp lệ.")
            current_revision = revision(snap.get("Revision"), 1)
            namespace, asset = snap.get("Namespace"), snap.get("AssetId")
            if not isinstance(namespace, str) or not isinstance(asset, str):
                raise ValueError("AssetKey không hợp lệ.")
            packed = json.dumps(snap, sort_keys=True, separators=(",", ":"), ensure_ascii=False, allow_nan=False)
            digest = hashlib.sha256(json.dumps([operation, base, packed]).encode()).hexdigest()
            with get_db() as conn:
                conn.execute("BEGIN IMMEDIATE")
                if not may_access(conn, project, namespace, asset, write=True):
                    return denied()
                duplicate = conn.execute("SELECT * FROM bim_mutation WHERE project_key=? AND mutation_id=?", (project, mid)).fetchone()
                if duplicate:
                    if duplicate["digest"] != digest or duplicate["actor"] != g.user["id"]:
                        return jsonify(message="MutationID đã được sử dụng."), 409
                    return jsonify(Revision=duplicate["revision"], Cursor=duplicate["cursor"])
                prior = conn.execute("SELECT * FROM bim_record WHERE project_key=? AND operation_id=?", (project, operation)).fetchone()
                if prior and (prior["namespace"], prior["asset_id"]) != (namespace, asset):
                    return denied()
                if (prior["revision"] if prior else 0) != base:
                    return jsonify(message="Có revision mới trên máy chủ.", Remote=prior["snapshot"] if prior else ""), 409
                if current_revision <= base:
                    raise ValueError("Revision phải lớn hơn BaseRevision.")
                validate_snapshot(snap, json.loads(prior["snapshot"]) if prior else None)
                validate_links(conn, project, operation, snap)
                now = datetime.datetime.now(datetime.timezone.utc).isoformat()
                cursor = conn.execute("""INSERT INTO bim_mutation(project_key,mutation_id,operation_id,base_revision,revision,
                    namespace,asset_id,actor,digest,snapshot,recorded) VALUES(?,?,?,?,?,?,?,?,?,?,?)""",
                    (project, mid, operation, base, current_revision, namespace, asset, g.user["id"], digest, packed, now)).lastrowid
                conn.execute("""INSERT INTO bim_record VALUES(?,?,?,?,?,?) ON CONFLICT(project_key,operation_id)
                    DO UPDATE SET revision=excluded.revision,snapshot=excluded.snapshot""",
                    (project, operation, namespace, asset, current_revision, packed))
                return jsonify(Revision=current_revision, Cursor=cursor)
        except (ValueError, TypeError, OverflowError) as error:
            return jsonify(message=str(error)), 400

    @app.get("/api/bim/v3/<project>/delta")
    @require_auth()
    def delta(project):
        try:
            after = int(request.args.get("after", "0"))
            if not 0 <= after <= 2**63 - 1:
                raise ValueError()
        except ValueError:
            return jsonify(message="Delta cursor không hợp lệ."), 400
        with get_db() as conn:
            if not conn.execute("SELECT 1 FROM bim_project_access WHERE project_key=? AND user_id=?",
                                (project, g.user["id"])).fetchone():
                return denied()
            items = conn.execute("""SELECT m.cursor,m.mutation_id,m.operation_id,m.revision,m.snapshot,m.recorded
                FROM bim_mutation m JOIN bim_asset_access a USING(project_key,namespace,asset_id)
                WHERE m.project_key=? AND a.user_id=? AND m.cursor>? ORDER BY m.cursor LIMIT 101""",
                                 (project, g.user["id"], after)).fetchall()
        page = items[:100]
        return jsonify(Cursor=page[-1]["cursor"] if page else after, More=len(items) > 100,
                       Items=[dict(Cursor=row["cursor"], MutationId=row["mutation_id"], OperationId=row["operation_id"],
                                   Revision=row["revision"], Snapshot=row["snapshot"], Recorded=row["recorded"]) for row in page])
