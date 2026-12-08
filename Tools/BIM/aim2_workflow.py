"""Transactional workflow for the offline AIM 2.0 training database."""
import datetime as dt
import hashlib
import json
import math
import sqlite3


def iso_date(value):
    if not isinstance(value,str) or dt.date.fromisoformat(value).isoformat()!=value:
        raise ValueError("Expected YYYY-MM-DD")
    return value


def actual_date(db,date):
    iso_date(date)
    today,=db.execute("SELECT AsOf FROM SimulationScenarios").fetchone()
    if date>today:
        raise ValueError("Actual date is after scenario clock")
    return date


def advance_scenario_clock(db, actor, date):
    iso_date(date)
    with db:
        require_role(db,actor,"D00","Publisher")
        scenario,old=db.execute("SELECT Id,AsOf FROM SimulationScenarios").fetchone()
        if date<=old:
            raise ValueError("Scenario clock must advance")
        if db.execute("UPDATE SimulationScenarios SET AsOf=? WHERE Id=? AND AsOf=?",(date,scenario,old)).rowcount!=1:
            raise ValueError("Scenario clock conflict")
        db.execute("INSERT INTO AuditLogs(Actor,Entity,Action,OldState,NewState,Date) VALUES(?,?,?,?,?,?)",
                   (actor,scenario,"clock",old,date,date))


NUMERIC_RULES = {
    "TRK/Rail": (0, 25, 0.6, 1.15, False),
    "TRK/Rail/Horizontal": (0, 25, 0.55, 1.25, False),
    "TRK/Sleeper": (0, 20, 0.06, 0.20, False),
    "BRG/IfcBeam": (-100, 100, 0.75, 1.5, True),
    "OCL/Contact": (-500, 500, 1.3, 2.9, True),
}


_SAME_OBSERVATION = {"STA/Station": True}


def measurement(method,kind,unit,value,assessment,received_unit):
    if assessment not in ("Normal","Watch","Defect"):
        raise sqlite3.IntegrityError("Invalid inspection assessment")
    if received_unit is not None and received_unit!=unit:
        raise ValueError("Measurement unit mismatch")
    if kind=="Number":
        if type(value) not in (int,float) or not math.isfinite(value) or unit is None:
            raise ValueError("Invalid numeric observation")
        lo,hi,watch,defect,signed=NUMERIC_RULES[method]
        if not lo<=value<=hi:
            raise ValueError("Observation outside training input range")
        magnitude=abs(value) if signed else value
        expected="Defect" if magnitude>=defect else "Watch" if magnitude>=watch else "Normal"
        if assessment!=expected:
            raise ValueError("Observation and assessment disagree with training rule")
        return None,value,None
    if kind=="Boolean":
        if type(value) is not bool or (assessment=="Defect")==(value==_SAME_OBSERVATION.get(method,False)):
            raise ValueError("Observation and assessment disagree with training rule")
        return None,None,int(value)
    if kind!="Text" or not isinstance(value,str) or not value.strip() or len(value)>4000:
        raise ValueError("Invalid text observation")
    return value,None,None


def refresh_inspection_projection(db,asset,method,kind,label):
    prop="P-"+hashlib.sha256(f"{method}|Operation|{label}".encode()).hexdigest()[:20]
    has_review=db.execute("PRAGMA user_version").fetchone()[0]>=3
    review=(" AND EXISTS(SELECT 1 FROM InspectionReviews ir WHERE ir.Inspection=i.Id AND ir.State='Accepted')"
            if has_review else "")
    newest=db.execute("SELECT i.Id,m.TextValue,m.NumericValue,m.BoolValue FROM Inspections i "
                      "JOIN InspectionPlans p ON p.Id=i.Plan JOIN Measurements m ON m.Inspection=i.Id "
                      "WHERE p.Asset=? AND p.Method=?"+review+" ORDER BY i.Performed DESC,i.Id DESC LIMIT 1",
                      (asset,method)).fetchone()
    previous=db.execute("SELECT e.Inspection,v.TextValue,v.NumberValue,v.BoolValue FROM AssetPropertyEvidence e "
                        "JOIN PropertyValues v ON v.OwnerKey=e.Asset AND v.PropertyKey=e.Property "
                        "WHERE e.Asset=? AND e.Property=?",(asset,prop)).fetchone()
    if newest is not None and previous is not None and tuple(newest)==tuple(previous):
        return
    if newest is None:
        if previous is not None:
            db.execute("DELETE FROM AssetPropertyEvidence WHERE Asset=? AND Property=?",(asset,prop))
            db.execute("UPDATE PropertyValues SET State='Unknown',TextValue=NULL,NumberValue=NULL,BoolValue=NULL,"
                       "Provenance='UNKNOWN',Revision=Revision+1 WHERE OwnerKey=? AND PropertyKey=?",(asset,prop))
        return
    visit_id,text,number,boolean=newest
    db.execute("INSERT INTO PropertyValues VALUES(?,?,?,'Known',?,?,?,'SIMULATED',0) "
               "ON CONFLICT(OwnerKey,PropertyKey) DO UPDATE SET State=excluded.State,TextValue=excluded.TextValue,"
               "NumberValue=excluded.NumberValue,BoolValue=excluded.BoolValue,Provenance=excluded.Provenance,"
               "Revision=PropertyValues.Revision+1",(asset,prop,kind,text,number,boolean))
    db.execute("INSERT INTO AssetPropertyEvidence VALUES(?,?,?) ON CONFLICT(Asset,Property) "
               "DO UPDATE SET Inspection=excluded.Inspection",(asset,prop,visit_id))


def require_role(db, user, section, role):
    if not db.execute("SELECT 1 FROM Responsibilities WHERE UserId=? AND Section=? AND Role=?",
                      (user, section, role)).fetchone():
        raise PermissionError(f"{user} lacks {role} in {section}")


def transition(db, container, revision, expected, action, actor, date, reason=""):
    rules = {
        "Share": ("WIP", "Shared", "Reviewer"),
        "Return": ("Shared", "WIP", "Reviewer"),
        "Publish": ("Shared", "Published", "Publisher"),
        "Archive": ("Published", "Archive", "Publisher"),
    }
    old, new, role = rules[action]
    with db:
        actual_date(db,date)
        record = db.execute(
            "SELECT r.Author,r.State,s.Section,r.Updated FROM ContainerRevisions r "
            "JOIN InformationContainers c ON c.Id=r.Container JOIN Documents d ON d.Id=c.Document "
            "JOIN WorkScopes s ON s.Id=d.Scope WHERE r.Container=? AND r.Revision=?", (container,revision)
        ).fetchone()
        if record is None:
            raise ValueError("Unknown container revision")
        author, state, section, updated = record
        require_role(db, actor, section, role)
        if actor == author or date < updated or (action=="Return" and not reason.strip()):
            raise ValueError("Invalid review actor, date or reason")
        if db.execute("PRAGMA user_version").fetchone()[0]>=4:
            latest=db.execute("SELECT max(Revision) FROM ContainerRevisions WHERE Container=?",(container,)).fetchone()[0]
            if action!="Archive" and revision!=latest:
                raise ValueError("Only the latest revision can be sent or published")
            sharing=db.execute(
                "SELECT Actor FROM Approvals WHERE Container=? AND Revision=? AND Action='Share' ORDER BY Id DESC LIMIT 1",
                (container,revision)).fetchone()
            if action=="Publish" and sharing is not None and sharing[0]==actor:
                raise PermissionError("Publisher must be independent of the reviewer")
        count = db.execute("SELECT count(*) FROM Approvals WHERE Container=? AND Revision=?",
                           (container,revision)).fetchone()[0]
        if state != old or (state,updated,count) != expected:
            raise ValueError("Revision conflict")
        changed = db.execute(
            "UPDATE ContainerRevisions SET State=?,Updated=? WHERE Container=? AND Revision=? AND State=? "
            "AND Updated=? AND ?=(SELECT count(*) FROM Approvals WHERE Container=? AND Revision=?)",
            (new,date,container,revision,old,updated,count,container,revision)).rowcount
        if changed != 1:
            raise ValueError("Revision conflict")
        db.execute("INSERT INTO Approvals(Container,Revision,Action,Actor,Date,Reason) VALUES(?,?,?,?,?,?)",
                   (container,revision,action,actor,date,reason))
        db.execute("INSERT INTO AuditLogs(Actor,Entity,Action,OldState,NewState,Date) VALUES(?,?,?,?,?,?)",
                   (actor,container,action,old,new,date))
    return new, date, count+1


def write_document_revision(db, scope, actor, date, title, body, *, container=None, expected=None):
    with db:
        actual_date(db,date)
        row=db.execute("SELECT Section,Asset FROM WorkScopes WHERE Id=?",(scope,)).fetchone()
        if row is None or not title.strip() or not body.strip() or len(title)>180 or len(body)>12000:
            raise ValueError("Invalid document")
        require_role(db,actor,row[0],"Author")
        if container is None:
            import uuid
            container="DOC-"+uuid.uuid4().hex
            db.execute("INSERT INTO Documents VALUES(?,?,?,'Design',?,'DOC3')",(container,scope,title,date))
            db.execute("INSERT INTO DocumentLinks VALUES(?,?)",(container,row[1]))
            db.execute("INSERT INTO InformationContainers VALUES(?,?)",(container,container))
            revision=1
        else:
            current=db.execute("""SELECT r.Revision,r.State,r.Updated FROM ContainerRevisions r
              JOIN InformationContainers c ON c.Id=r.Container JOIN Documents d ON d.Id=c.Document
              WHERE r.Container=? AND d.Scope=? ORDER BY r.Revision DESC LIMIT 1""",(container,scope)).fetchone()
            if current is None or current[0]!=expected or date<current[2] or current[1]=="Shared":
                raise ValueError("Revision conflict or still in review")
            revision=current[0]+1
        sha=hashlib.sha256(body.encode()).hexdigest()
        db.execute("INSERT INTO ContainerRevisions VALUES(?,?,?,?, 'WIP',?)",(container,revision,actor,sha,date))
        db.execute("INSERT INTO DocumentRevisionBodies VALUES(?,?,?,?)",(container,revision,body,sha))
        db.execute("INSERT INTO AuditLogs(Actor,Entity,Action,OldState,NewState,Date) VALUES(?,?,'revision','','WIP',?)",
                   (actor,container,date))
    return container,revision


def add_inspection_plan(db,asset,method,actor,due):
    import uuid
    iso_date(due)
    with db:
        row=db.execute("""SELECT s.Scope,w.Section,o.Commissioned FROM Assets a JOIN ScopeAssets s ON s.Asset=a.AssetKey
           JOIN WorkScopes w ON w.Id=s.Scope JOIN OperationalRecords o ON o.Work=w.Id
           JOIN InspectionMethods m ON m.TypeKey=a.TypeKey WHERE a.AssetKey=? AND m.Id=?""",(asset,method)).fetchone()
        if row is None or due<row[2]:
            raise ValueError("Method or due date not applicable to this asset")
        require_role(db,actor,row[1],"Operator")
        key="PLAN-"+uuid.uuid4().hex
        db.execute("INSERT INTO InspectionPlans VALUES(?,?,?,?,?)",(key,asset,method,row[0],due))
        today,=db.execute("SELECT AsOf FROM SimulationScenarios").fetchone()
        db.execute("INSERT INTO AuditLogs(Actor,Entity,Action,OldState,NewState,Date) VALUES(?,?,'inspection-plan','','Planned',?)",
                   (actor,key,today))
    return key


def record_inspection(db, plan, visit, actor, value, assessment, rule, received_unit=None, reviewer=None):
    iso_date(visit)
    with db:
        row = db.execute(
            "SELECT p.Asset,s.Section,m.ValueType,p.Method,o.Commissioned,ss.AsOf,m.Unit,m.Subject FROM InspectionPlans p "
            "JOIN InspectionMethods m ON m.Id=p.Method JOIN WorkScopes s ON s.Id=p.Scope "
            "JOIN DesignPackages d ON d.Scope=s.Id JOIN WorkPackages w ON w.Design=d.Id "
            "JOIN OperationalRecords o ON o.Work=w.Id JOIN Sections z ON z.Id=s.Section "
            "JOIN Projects pr ON pr.Id=z.Project JOIN SimulationScenarios ss ON ss.Id=pr.Scenario WHERE p.Id=?",
            (plan,)).fetchone()
        if row is None:
            raise ValueError("Inspection requires a commissioned scope")
        asset, section, kind, method, commissioned, today, unit, label = row
        require_role(db, actor, section, "Operator")
        if not commissioned <= visit <= today:
            raise ValueError("Inspection date outside operating period")
        text,number,boolean=measurement(method,kind,unit,value,assessment,received_unit)
        visit_id = f"{plan}:{visit}"
        db.execute("INSERT INTO Inspections VALUES(?,?,?,?,?,?)", (visit_id,plan,visit,actor,assessment,rule))
        db.execute("INSERT INTO Measurements VALUES(?,?,?,?,?)",(visit_id,number,boolean,text,rule))
        v3=db.execute("PRAGMA user_version").fetchone()[0]>=3
        if v3:
            if reviewer is not None:
                require_role(db,reviewer,section,"Reviewer")
                if reviewer==actor:
                    raise ValueError("Inspection review must be independent")
            db.execute("INSERT INTO InspectionReviews VALUES(?,?,?,?,0)",
                       (visit_id,"Accepted" if reviewer else "Pending",reviewer,visit))
        refresh_inspection_projection(db,asset,method,kind,label)
        db.execute("INSERT INTO LifecycleEvents VALUES(?,?,?,?,?,?)",
                   (visit_id,asset,visit,"Operation","Kiểm tra theo kế hoạch",rule))
        if assessment=="Defect" and (not v3 or reviewer is not None):
            db.execute("INSERT INTO Defects VALUES(?,?,?,?)", (visit_id,visit_id,method,"Open"))
        if v3:
            db.execute("INSERT INTO AuditLogs(Actor,Entity,Action,OldState,NewState,Date) VALUES(?,?,?,?,?,?)",
                       (actor,visit_id,"inspection","", "Accepted" if reviewer else "Pending",visit))
    return visit_id


def review_inspection(db, inspection, reviewer, expected, date, action, reason, value=None,
                      assessment=None, received_unit=None):
    with db:
        actual_date(db,date)
        row=db.execute("""SELECT p.Asset,p.Method,m.ValueType,m.Subject,m.Unit,s.Section,
                          i.Operator,i.Performed,i.Assessment,r.State,r.Updated,r.Revision,
                          v.NumericValue,v.BoolValue,v.TextValue,i.Rule
            FROM Inspections i JOIN InspectionPlans p ON p.Id=i.Plan
            JOIN InspectionMethods m ON m.Id=p.Method JOIN WorkScopes s ON s.Id=p.Scope
            JOIN InspectionReviews r ON r.Inspection=i.Id JOIN Measurements v ON v.Inspection=i.Id
            WHERE i.Id=?""",(inspection,)).fetchone()
        if row is None or row[11]!=expected or date<max(row[7],row[10]) or not reason.strip():
            raise ValueError("Review conflict or invalid date/reason")
        asset,method,kind,label,unit,section,operator,_,old_assessment,old,_,_,number,boolean,text,rule=row
        require_role(db,reviewer,section,"Reviewer")
        if reviewer==operator:
            raise PermissionError("Inspection review must be independent")
        allowed={"accept":("Pending","Accepted"),"correct":("Accepted","Accepted"),
                 "void":(old,"Voided")}
        previous,new=allowed[action]
        if old!=previous or old=="Voided":
            raise ValueError("Invalid inspection review transition")
        if action in ("correct","void") and db.execute(
            "SELECT 1 FROM MaintenancePlans WHERE Defect=?",(inspection,)).fetchone():
            raise ValueError("Review linked maintenance before changing the inspection")
        if action=="correct":
            text_value,number_value,bool_value=measurement(method,kind,unit,value,assessment,received_unit)
            db.execute("UPDATE Measurements SET TextValue=?,NumericValue=?,BoolValue=? WHERE Inspection=?",
                       (text_value,number_value,bool_value,inspection))
            db.execute("UPDATE Inspections SET Assessment=? WHERE Id=?",(assessment,inspection))
        else:
            assessment=old_assessment
        if db.execute("UPDATE InspectionReviews SET State=?,Reviewer=?,Updated=?,Revision=Revision+1 "
                      "WHERE Inspection=? AND Revision=?",(new,reviewer,date,inspection,expected)).rowcount!=1:
            raise ValueError("Inspection review conflict")
        if new=="Accepted" and assessment=="Defect":
            db.execute("INSERT OR IGNORE INTO Defects VALUES(?,?,?,'Open')",(inspection,inspection,method))
        elif action in ("correct","void"):
            db.execute("DELETE FROM Defects WHERE Id=?",(inspection,))
        db.execute("INSERT INTO InspectionAmendments(Inspection,Actor,Date,Reason,Previous) VALUES(?,?,?,?,?)",
                   (inspection,reviewer,date,reason,json.dumps(dict(state=old,assessment=old_assessment,
                         numeric=number,boolean=boolean,text=text),allow_nan=False)))
        db.execute("INSERT INTO AuditLogs(Actor,Entity,Action,OldState,NewState,Date) VALUES(?,?,?,?,?,?)",
                   (reviewer,inspection,"inspection-"+action,old,new,date))
        refresh_inspection_projection(db,asset,method,kind,label)


def open_work_order(db, defect, actor, date, target):
    with db:
        actual_date(db,date)
        iso_date(target)
        row = db.execute(
            "SELECT s.Section,i.Performed,d.Status FROM Defects d JOIN Inspections i ON i.Id=d.Inspection "
            "JOIN InspectionPlans p ON p.Id=i.Plan JOIN WorkScopes s ON s.Id=p.Scope WHERE d.Id=?",
            (defect,)).fetchone()
        if row is None or row[2]!="Open" or target < date or date < row[1]:
            raise ValueError("Work order requires an open defect and valid dates")
        require_role(db,actor,row[0],"Operator")
        db.execute("INSERT INTO MaintenancePlans VALUES(?,?,?)",(defect,defect,target))
        db.execute("INSERT INTO WorkOrders VALUES(?,?,NULL,'Unassigned',?,0)",(defect,defect,date))
    return defect


def advance_work(db, work, actor, expected, action, date, rule):
    with db:
        actual_date(db,date)
        row = db.execute(
            "SELECT w.Status,w.Revision,w.Opened,p.Asset,p.Scope,s.Section,t.Task,t.Acceptance,w.AssignedTo "
            "FROM WorkOrders w JOIN MaintenancePlans mp ON mp.Id=w.Plan JOIN Defects d ON d.Id=mp.Defect "
            "JOIN Inspections i ON i.Id=d.Inspection JOIN InspectionPlans p ON p.Id=i.Plan "
            "JOIN WorkScopes s ON s.Id=p.Scope JOIN MaintenanceTasks t ON t.Method=d.Method WHERE w.Id=?",
            (work,)).fetchone()
        if row is None or row[1]!=expected or date<row[2]:
            raise ValueError("Work revision conflict or invalid date")
        old, base, _, asset, scope, section, task, acceptance, assigned = row
        next_states = {"assign": ("Unassigned","InProgress","Operator"),
                       "repair": ("InProgress","AwaitingReview","Operator"),
                       "verify": ("AwaitingReview","Completed","Reviewer")}
        required,new,role = next_states[action]
        require_role(db,actor,section,role)
        if old!=required:
            raise ValueError("Invalid work transition")
        last=db.execute("SELECT max(Date) FROM AuditLogs WHERE Entity=? AND Action IN ('assign','repair','verify')",
                        (work,)).fetchone()[0]
        if last and date<last:
            raise ValueError("Work action precedes the previous action")
        if action=="repair" and actor!=assigned:
            raise PermissionError("Repair requires the assigned operator")
        if action=="verify":
            performed, assigned = db.execute("SELECT r.Performed,w.AssignedTo FROM MaintenanceResults r "
                                             "JOIN WorkOrders w ON w.Id=r.WorkOrder WHERE r.WorkOrder=?",(work,)).fetchone()
            if date<performed or assigned==actor:
                raise ValueError("Verification must be independent and follow repair")
        args = (new,actor if action=="assign" else None,work,base)
        if db.execute("UPDATE WorkOrders SET Status=?,AssignedTo=coalesce(?,AssignedTo),Revision=Revision+1 "
                      "WHERE Id=? AND Revision=?", args).rowcount != 1:
            raise ValueError("Work revision conflict")
        if action=="repair":
            db.execute("INSERT INTO MaintenanceResults VALUES(?,?,?,NULL)",(work,date,task))
        if action=="verify":
            db.execute("UPDATE MaintenanceResults SET VerifiedBy=?,Result=Result||' · '||? WHERE WorkOrder=?",
                       (actor,acceptance,work))
            db.execute("UPDATE Defects SET Status='Resolved' WHERE Id=?",(work,))
            db.execute("INSERT INTO LifecycleEvents VALUES(?,?,?,?,?,?)",
                       ("REPAIR:"+work,asset,date,"Maintenance",task,rule))
        db.execute("INSERT INTO AuditLogs(Actor,Entity,Action,OldState,NewState,Date) VALUES(?,?,?,?,?,?)",
                   (actor,work,action,old,new,date))
    return base+1


def execute_replacement(db, replacement, actor, date):
    with db:
        actual_date(db,date)
        row=db.execute("SELECT r.OldAsset,r.State,s.Section,u.Planned,k.Available,a.TypeKey,k.TypeKey "
                       "FROM ReplacementRecords r JOIN UpgradeProjects u ON u.Id=r.Upgrade "
                       "JOIN WorkScopes s ON s.Id=u.Scope JOIN Assets a ON a.AssetKey=r.OldAsset "
                       "JOIN ReplacementStock k ON k.Id=r.NewStockRef WHERE r.Id=?",(replacement,)).fetchone()
        if row is None or row[1]!="Planned" or date<max(row[3],row[4]) or row[5]!=row[6]:
            raise ValueError("Replacement requires matching available stock and a valid plan date")
        require_role(db,actor,row[2],"Reviewer")
        if db.execute("UPDATE ReplacementRecords SET State='Executed',Executed=? WHERE Id=? AND State='Planned'",
                      (date,replacement)).rowcount!=1:
            raise ValueError("Replacement state conflict")
        db.execute("INSERT INTO AuditLogs(Actor,Entity,Action,OldState,NewState,Date) VALUES(?,?,?,?,?,?)",
                   (actor,replacement,"replace","Planned","Executed",date))


def record_cost(db,work,actor,date,amount):
    with db:
        actual_date(db,date)
        row=db.execute("""SELECT p.Scope,s.Section,w.Status,a.Date FROM WorkOrders w
            JOIN MaintenancePlans mp ON mp.Id=w.Plan JOIN Defects d ON d.Id=mp.Defect
            JOIN Inspections i ON i.Id=d.Inspection JOIN InspectionPlans p ON p.Id=i.Plan
            JOIN WorkScopes s ON s.Id=p.Scope JOIN AuditLogs a ON a.Entity=w.Id AND a.Action='verify'
            WHERE w.Id=?""",(work,)).fetchone()
        if row is None or row[2]!="Completed" or date<row[3] or type(amount) is not int or not 0<=amount<2**63:
            raise ValueError("Cost needs a verified work order, date and integer VND amount")
        require_role(db,actor,row[1],"Publisher")
        db.execute("INSERT INTO CostRecords VALUES(?,?,?)",(work,row[0],amount))
        db.execute("INSERT INTO AuditLogs(Actor,Entity,Action,OldState,NewState,Date) VALUES(?,?,?,?,?,?)",
                   (actor,work,"cost","","Posted",date))
