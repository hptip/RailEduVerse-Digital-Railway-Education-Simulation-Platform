using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using SQLite;

internal static class LifecycleRevision2
{
    // Slots are the authored functional parts in InfrastructureG1Modules and their generated catalog.
    static readonly string[] Rules = {
        "TUN|PortalArch|Vòm cửa hầm", "TUN|PortalDrain[LR]|Rãnh thoát nước cửa hầm",
        "TUN|Wing[LR]|Tường cánh cửa hầm", "TUN|WingCoping[LR]|Mũ tường cánh",
        "TUN|CabinetDoor[LR]|Cửa tủ kỹ thuật", "TUN|Cabinet[LR]|Tủ kỹ thuật",
        "TUN|Guardrail[LR]|Tay vịn lan can", "TUN|Walkway[LR]|Lối đi bảo trì",
        "TUN|Emergency[LR]|Hộp thiết bị an toàn", "TUN|ExitSign[LR]|Biển thoát hiểm",
        "TUN|Drain[LR]|Rãnh thoát nước trong hầm", "TUN|Duct[LR]|Máng cáp trong hầm",
        "TUN|DuctCover[LR]|Nắp máng cáp", "TUN|GuardPost[LR][0-9]+|Trụ lan can",
        "OCL|BasePlate|Bản đế chân cột", "OCL|Foundation|Khối móng cột",
        "OCL|WallAnchor[0-9]+|Neo vào thành hầm", "OCL|Brace|Thanh giằng",
        "OCL|BraceClevis|Khớp chốt giằng", "OCL|Cantilever|Cần đỡ công xôn",
        "OCL|Locator|Tay định vị dây", "OCL|LocatorHanger|Chốt treo tay định vị",
        "OCL|Clamp|Kẹp tiếp xúc", "OCL|Clamp[0-9]+|Kẹp treo dây",
        "OCL|Contact|Dây tiếp xúc", "OCL|Messenger|Dây chịu lực", "OCL|Dropper[0-9]+|Dây treo",
        "OCL|InsulatorCore|Thân cách điện", "OCL|Rib[0-9]+|Vành cách điện",
        "OCL|Mast|Thân cột thép chữ H", "OCL|Nut[0-9]+|Đai ốc neo",
        "OCL|BracePlate|Bản mã liên kết giằng", "OCL|EndSleeve|Ống nối bộ cách điện",
        "OCL|TunnelMountRail|Bản gá dọc thành hầm", "OCL|WallPad|Bản neo thành hầm",
        "SBG|WallDrain[LR][0-9]+|Thoát nước tường chắn",
        "SBG|Cable[LR]|Rãnh cáp nền đường", "SBG|CableCover[LR]|Nắp rãnh cáp nền đường",
        "SBG|Wall[LR][0-9]+|Thân tường chắn", "SBG|Toe[LR][0-9]*|Cấu kiện chân mái dốc"
    };
    static readonly string[] Exact = {
        "YTHL-D05-BRG-00-BEM-000003|Dầm chủ cầu", "YTHL-D05-BRG-00-BCV-000002|Lớp phủ bảo vệ",
        "YTHL-D05-BRG-00-EWF-000002|Lớp bảo vệ thoát nước", "YTHL-D05-BRG-00-FTG-000002|Bệ gối cầu",
        "YTHL-D05-BRG-00-BDK-000002|Bản mặt cầu", "YTHL-D05-BRG-00-BDK-000003|Bản mặt cầu có dầm ngang",
        "YTHL-D05-BRG-00-BWL-000003|Thân mố cầu", "YTHL-D06-TRK-TL-PAD-000003|Tấm đệm ray mỏng"
    };

    sealed class Item
    {
        public string AssetKey{get;set;}
        public string AssetId{get;set;}
        public string Section{get;set;}
        public string System{get;set;}
        public string TypeKey{get;set;}
        public string TypeId{get;set;}
        public string Source{get;set;}
        public string Binding{get;set;}
        public string Zone{get;set;}
        public string Name{get;set;}
        public int Measures{get;set;}
    }

    internal static void Main(string[] args)
    {
        string source=Path.GetFullPath(args[0]), target=Path.GetFullPath(args[1]);
        if(File.Exists(target))throw new IOException("Choose a new candidate path.");
        File.Copy(source,target);
        using var db=new SQLiteConnection(target);
        db.Execute("PRAGMA foreign_keys=ON");
        db.Execute("ATTACH DATABASE ? AS baseline",source);
        var all=db.Query<Item>(@"SELECT a.AssetKey,a.AssetId,a.Section,a.System,a.TypeKey,x.AssetTypeKey TypeId,
 b.Source,b.Binding,b.OwnerZone Zone,a.DisplayName Name,
 (SELECT count(*) FROM GeometryMeasurements g WHERE g.AssetKey=a.AssetKey AND g.ExtentMm>0) Measures
 FROM Assets a JOIN AssetTypeAssignments x USING(AssetKey) JOIN ModelBinding b USING(AssetKey)
 WHERE a.Retired=0 AND (a.Level='Physical' OR a.System='STA' AND a.Level='Facility') ORDER BY a.AssetId");
        var old=db.Query<Item>("SELECT r.AssetTypeKey TypeId,r.AssetKey,a.AssetId FROM TrainingRepresentatives r JOIN Assets a USING(AssetKey)");
        var oldByKey=old.ToDictionary(i=>i.AssetKey);
        var updates=new Dictionary<string,(string id,string label,string reason)>();
        var plan=Rules.Select(entry=>entry.Split('|')).Select(row=>(system:row[0], pattern:row[1],label:row[2],
            regex:new Regex(@"(?:^|-)"+row[1]+@"$",RegexOptions.CultureInvariant))).ToArray();
        foreach(var item in all)
        {
            if(item.Measures<3||!item.Binding.Contains("|Source="))continue;
            string slot=item.Binding.Split('|').FirstOrDefault(p=>p.StartsWith("Source=")).Substring(7);
            string material=item.Binding.Split(new[]{" · "},StringSplitOptions.None).Last();
            foreach(var rule in plan)
            {
                if(item.System!=rule.system||!rule.regex.IsMatch(slot))continue;
                string shape="";
                // Environment-specific supporting dimensions are explicit in the generator.
                if(rule.pattern=="Foundation"||rule.pattern=="Mast"||rule.pattern=="Cantilever"||
                   rule.pattern=="Brace"||rule.pattern=="Locator"||rule.pattern=="PortalArch"||
                   rule.pattern.StartsWith("Wing")||rule.pattern=="Toe[LR][0-9]*")
                {
                    shape=slot.Contains("_Rock-")?"rock":slot.Contains("_Forest-")?"forest":
                          slot.Contains("_Bridge-")?"bridge":slot.Contains("_Tunnel-")?"tunnel":
                          slot.Contains("_Station-")?"station":"open";
                }
                Add(item,rule.pattern+":"+material+":"+shape,rule.label+(shape==""?"":shape switch {
                    "rock"=>" · hầm đá","forest"=>" · hầm rừng","bridge"=>" · trên cầu",
                    "tunnel"=>" · trong hầm","station"=>" · tại ga",_=>" · ngoài trời"
                }),"Mã chi tiết và vật liệu trong catalog; bao hình học; quy tắc hình học InfrastructureG1Modules");
                break;
            }
        }
        foreach(var spec in Exact.Select(row=>row.Split('|')))
        {
            var sample=all.Single(i=>i.AssetId==spec[0]);
            if(sample.Measures<3)continue;
            string global=sample.Binding.Split('|').FirstOrDefault(s=>s.StartsWith("SourceGlobalId="));
            string rail=sample.Binding.Split('|').FirstOrDefault(s=>s.StartsWith("SourcePath="));
            if(global==null&&rail==null)continue;
            foreach(var item in all.Where(x=>x.TypeKey==sample.TypeKey&&x.Measures==3&&x.Binding.Split('|').Contains(global??rail)))
                Add(item,global??rail,spec[1],"Nguồn IFC hoặc đường dẫn mesh nguồn trùng khớp và có ba kích thước bao");
        }

        // Keep authored same-section technical data when several legacy types converge. Never copy model envelopes as nominal data.
        var assignments=all.Where(a=>updates.ContainsKey(a.AssetKey)).GroupBy(a=>updates[a.AssetKey].id).ToArray();
        db.RunInTransaction(()=>{
            db.Execute("DELETE FROM TrainingRepresentatives");
            foreach(var group in assignments)
            {
                var first=group.First();
                var change=updates[first.AssetKey];
                db.Execute("INSERT INTO AssetTypes(AssetTypeKey,TypeKey,Name) VALUES(?,?,?)",change.id,first.TypeKey,change.label);
                db.Execute("INSERT INTO TypeProperties SELECT ?,PropertyKey,ValueType,State,TextValue,NumberValue,BoolValue,Rule "+
                    "FROM TypeProperties p WHERE p.AssetTypeKey=? AND NOT EXISTS(SELECT 1 FROM TypeFactProvenance f "+
                    "WHERE f.AssetTypeKey=p.AssetTypeKey AND f.PropertyKey=p.PropertyKey AND f.Category IN ('DERIVED','UNKNOWN'))",change.id,first.TypeId);
                db.Execute("INSERT INTO TypeFactProvenance SELECT ?,PropertyKey,Category,Source,RuleVersion,Basis "+
                    "FROM TypeFactProvenance WHERE AssetTypeKey=? AND Category NOT IN ('DERIVED','UNKNOWN')",change.id,first.TypeId);
                foreach(var item in group)
                    db.Execute("UPDATE AssetTypeAssignments SET AssetTypeKey=? WHERE AssetKey=?",change.id,item.AssetKey);
            }
            var reps=all.GroupBy(a=>updates.TryGetValue(a.AssetKey,out var update)?update.id:a.TypeId)
                .Select(g=>g.OrderByDescending(x=>oldByKey.ContainsKey(x.AssetKey)).ThenByDescending(x=>x.Measures).First()).ToArray();
            foreach(var item in reps)
            {
                string type=updates.TryGetValue(item.AssetKey,out var current)?current.id:item.TypeId;
                db.Execute("INSERT INTO TrainingRepresentatives VALUES(?,?)",type,item.AssetKey);
                Seed(item,updates.ContainsKey(item.AssetKey)?current.label:item.Name,db);
            }
            db.Execute("UPDATE TrainingSchema SET Version=2,Revision=Revision+1");
            WriteRoster(reps,all,Path.GetDirectoryName(target));
        });
        foreach(var t in new[]{"Assets","AssetAlias","AssetCoverage","ModelBinding","GeometryMeasurements"})
        {
            if(db.ExecuteScalar<int>($"SELECT count(*) FROM (SELECT * FROM main.{t} EXCEPT SELECT * FROM baseline.{t})")!=0||
               db.ExecuteScalar<int>($"SELECT count(*) FROM (SELECT * FROM baseline.{t} EXCEPT SELECT * FROM main.{t})")!=0)
                throw new InvalidDataException("Protected registry changed: "+t);
        }
        if(db.ExecuteScalar<string>("PRAGMA integrity_check")!="ok"||
           db.ExecuteScalar<int>("SELECT count(*) FROM pragma_foreign_key_check")!=0)
            throw new InvalidDataException("SQLite check failed.");
        Console.WriteLine($"Reps={db.ExecuteScalar<int>("SELECT count(*) FROM TrainingRepresentatives")} records={db.ExecuteScalar<int>("SELECT count(*) FROM TrainingRecords")} assignments migrated={updates.Count}");

        void Add(Item item,string signature,string label,string reason)
        {
            string hash=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(item.TypeKey+"|"+signature))).Substring(0,16);
            updates[item.AssetKey]=("RV2-"+hash,label,reason);
        }

        void WriteRoster(Item[] reps,List<Item> candidates,string dir)
        {
            var populations=candidates.GroupBy(i=>updates.TryGetValue(i.AssetKey,out var u)?u.id:i.TypeId).ToDictionary(g=>g.Key,g=>g.Count());
            using(var stream=new StreamWriter(Path.Combine(dir,"Representatives.csv"),false,new UTF8Encoding(true)))
            {
                stream.WriteLine("AssetID,AssetKey,Hệ thống,Class,TypeID,Tên mẫu,Source,Binding,Vị trí,Số lượng,Lý do,Giá trị đào tạo,Loại");
                foreach(var item in reps)
                {
                    var u=updates.TryGetValue(item.AssetKey,out var known)?known:(item.TypeId,item.Name,"Mẫu từ catalog ứng viên trước");
                    stream.WriteLine(Csv(item.AssetId,item.AssetKey,item.System,item.TypeKey,u.Item1,u.Item2,item.Source,item.Binding,
                        item.Section+" / "+item.Zone,populations[u.Item1].ToString(),u.Item3,"Nhận diện và đọc hồ sơ theo vai trò công trình","Mẫu"));
                }
            }
            using(var stream=new StreamWriter(Path.Combine(dir,"Type_Consolidation.csv"),false,new UTF8Encoding(true)))
            {
                stream.WriteLine("OldTypeID,NewTypeID,Class,Name,Section,Count,Reason");
                foreach(var g in candidates.Where(i=>updates.ContainsKey(i.AssetKey)).GroupBy(i=>(i.TypeId,i.TypeKey,i.Section,updates[i.AssetKey])))
                    stream.WriteLine(Csv(g.Key.TypeId,g.Key.Item4.id,g.Key.TypeKey,g.Key.Item4.label,g.Key.Section,g.Count().ToString(),g.Key.Item4.reason));
            }
            using(var stream=new StreamWriter(Path.Combine(dir,"Representative_Comparison.csv"),false,new UTF8Encoding(true)))
            {
                var keys=reps.Select(i=>i.AssetId).ToHashSet();
                stream.WriteLine("OldAssetID,OldTypeID,NewAssetID,NewTypeID,Status");
                foreach(var previous in old)
                {
                    var match=reps.FirstOrDefault(item=>(updates.TryGetValue(item.AssetKey,out var u)?u.id:item.TypeId)==
                        (updates.TryGetValue(previous.AssetKey,out var v)?v.id:previous.TypeId));
                    stream.WriteLine(Csv(previous.AssetId,previous.TypeId,match?.AssetId,
                        match==null?null:updates.TryGetValue(match.AssetKey,out var m)?m.id:match.TypeId,
                        keys.Contains(previous.AssetId)?"Retained":"Reclassified"));
                }
            }
        }
    }

    static void Seed(Item a,string label,SQLiteConnection db)
    {
        string type=db.ExecuteScalar<string>("SELECT AssetTypeKey FROM AssetTypeAssignments WHERE AssetKey=?",a.AssetKey);
        string function=a.System switch {
            "BRG"=>"Truyền tải hoặc bảo vệ kết cấu vượt chướng ngại",
            "TUN"=>"Duy trì khả năng khai thác, thoát nước hoặc tiếp cận trong hầm",
            "OCL"=>"Treo, định vị hoặc bảo vệ hệ thống cấp điện kéo",
            "SBG"=>"Ổn định nền, thoát nước hoặc bảo vệ hạ tầng dọc tuyến",
            "STA"=>"Tổ chức đón trả và di chuyển của hành khách",
            _=>"Định hướng đoàn tàu và truyền tải trọng xuống kết cấu đỡ đường ray"
        };
        string focus=a.System switch {
            "BRG"=>"Quan sát nứt, chuyển vị và dấu nước tại giao diện chịu lực",
            "TUN"=>"Quan sát thấm nước và giữ thông thoáng lối tiếp cận",
            "OCL"=>"Quan sát độ thẳng hàng, độ chắc của liên kết và vết cọ xát",
            "SBG"=>"Theo dõi biến dạng, xói và khả năng thoát nước",
            "STA"=>"Kiểm tra tuyến tiếp cận và chướng ngại trên lối đi",
            _=>"Quan sát dấu dịch chuyển, mòn và độ liền mạch của liên kết"
        };
        string partFocus=a.TypeKey switch {
            "TRK/Rail"=>"So biên dạng đầu ray, quan sát mòn đứng và mòn ngang ở mốc đo.",
            "TRK/Sleeper"=>"Quan sát nứt quanh vị trí chôn neo, mép tà vẹt và dấu tỳ trên nền.",
            "TRK/Pad"=>"Kiểm tra lệch đệm, dập mép, nứt và dấu nén tại mặt đỡ ray.",
            "BRG/IfcBeam"=>"Quan sát vết nứt và vùng gối kê; so sánh độ võng ở cùng mốc quan trắc.",
            "BRG/IfcColumn"=>"Quan sát vết nứt thân trụ, vết nước và xói quanh chân trụ.",
            "BRG/IfcFooting"=>"Kiểm tra cao độ bệ, độ lệch vị trí gối và dấu nứt bê tông.",
            "TUN/Lining"=>"Ghi số vòng, vị trí trên tiết diện, bề rộng khe và đường thấm tại mối nối.",
            "OCL/Contact"=>"Kiểm tra vị trí dây so với tim ray, hao mòn mặt tiếp xúc và tình trạng kẹp.",
            "OCL/Messenger"=>"Kiểm tra sợi dây, ăn mòn và độ võng ở cùng điều kiện quan sát.",
            "OCL/Mast"=>"Đối chiếu độ nghiêng, chân cột, neo và lớp phủ bảo vệ.",
            "OCL/Insulator"=>"Quan sát bề mặt cách điện, nhiễm bẩn và dấu hư hỏng quanh phụ kiện đầu nối.",
            "SBG/Drain"=>"Kiểm tra tắc nghẽn, nơi thoát nước, dấu xói và cặn tại cửa thu.",
            "SBG/Wall"=>"Quan sát khe, nứt, chuyển vị và hoạt động của lỗ thoát nước.",
            "SBG/CableDuct"=>"Đối chiếu tuyến rãnh, nắp, độ ổn định và dấu nước xâm nhập.",
            _=>focus
        };
        Fact("RV2.Function","Vai trò trong công trình",label+" · "+function,true);
        Fact("RV2.Inspection","Nội dung kiểm tra định kỳ",partFocus,true);
        Fact("RV2.Location","Định vị theo catalog",a.Section+" / "+a.Zone,false);
        Fact("RV2.Element","Chi tiết được chọn",label,false);
        for(int i=0;i<6;i++)
        {
            string stage=new[]{"Planning","Design","Construction","Operation","Maintenance","Upgrade"}[i];
            var fields=new (string name,string value)[][] {
                new[]{("Mục đích sử dụng",function),("Phạm vi dự kiến",a.Section+" / "+a.Zone),("Yêu cầu ban đầu","Xác định giao diện của "+label+" với cấu kiện kề trước khi chốt phạm vi.")},
                new[]{("Hạng mục thiết kế",label),("Yêu cầu tiếp cận","Chừa vị trí quan sát và tiếp cận giao diện của chi tiết."),("Căn cứ kích thước","Xem riêng kích thước bao model; chưa thay thế kích thước danh nghĩa.")},
                new[]{("Trình tự mô phỏng","Định vị "+label+", kiểm tra hướng và đối chiếu liên kết trước bàn giao."),("Điểm kiểm soát",focus),("Bàn giao","Kịch bản đào tạo; chưa có tài liệu nghiệm thu hiện trường.")},
                new[]{("Vị trí theo dõi",a.Section+" / "+a.Zone),("Phương pháp",partFocus),("Tình trạng kịch bản","Theo dõi định kỳ, chưa ghi nhận số đo thực địa.")},
                new[]{("Trọng tâm bảo trì",partFocus),("Phương án can thiệp","Chỉ đề xuất xử lý sau khi ghi nhận hiện trạng của "+label+"."),("Theo dõi","So sánh ảnh và phép đo cùng vị trí trong phiên kiểm tra tiếp theo.")},
                new[]{("Điều kiện xem xét","Thay đổi yêu cầu khai thác hoặc kết quả kiểm tra cho thấy cần thay đổi "+label+"."),("Mục tiêu",function),("Trạng thái","Đề xuất trong kịch bản; chưa thực hiện.")}
            }[i];
            var record=db.ExecuteScalar<string>("SELECT RecordId FROM TrainingRecords WHERE AssetKey=? AND Stage=? ORDER BY Date LIMIT 1",a.AssetKey,stage);
            if(record==null)
            {
                record="RV2:"+a.AssetId+":"+stage;
                db.Execute("INSERT INTO TrainingRecords VALUES(?,?,?,?,?,?)",record,a.AssetKey,stage,
                    new[]{"2023-11-15","2024-10-15","2025-09-15","2026-03-12","2026-09-12","2028-01-01"}[i],"Kịch bản đào tạo","SIMULATED");
            }
            for(int j=0;j<fields.Length;j++)
                db.Execute("INSERT INTO TrainingRecordValues VALUES(?,?,?,?,'')",record,"RV2."+j,fields[j].name,fields[j].value);
        }

        void Fact(string key,string name,string value,bool shared)
        {
            db.Execute("INSERT OR IGNORE INTO PropertyDefinitions(PropertyKey,Label,Stage,ValueType,Unit) VALUES(?,?,'Technical','Text','')",key,name);
            if(shared)
                db.Execute("INSERT OR IGNORE INTO TypeProperties SELECT ?,?,'Text','Known',?,NULL,NULL,Id FROM GenerationRules ORDER BY Id LIMIT 1",type,key,value);
            else
                db.Execute("INSERT OR IGNORE INTO PropertyValues VALUES(?,?,'Text','Known',?,NULL,NULL,'SIMULATED',0)",a.AssetKey,key,value);
        }
    }

    static string Csv(params string[] values)=>string.Join(",",values.Select(v=>"\""+(v??"").Replace("\"","\"\"")+"\""));
}
