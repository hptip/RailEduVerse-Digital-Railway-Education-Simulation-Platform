"""Rebuild the 106 Revision 2 BIM dossiers on a SQLite backup."""
import argparse
import csv
import gzip
import hashlib
import re
import shutil
import sqlite3
from datetime import date, timedelta
from pathlib import Path

from build_lifecycle_training import fingerprint


# Class | training material | function | installation | inspection | measurement | unit | baseline | maintenance | upgrade
PROFILES = """BRG/IfcBeam|Bê tông dự ứng lực|Truyền tải mặt cầu về gối|Cẩu đặt theo mốc tim gối|Đo độ võng tại giữa nhịp|Độ võng tại mốc đo|mm|2.4|Làm sạch vùng kê và kiểm tra tiếp xúc gối|Đánh giá tăng cường khi thay đổi tải trọng
BRG/IfcColumn|Bê tông cốt thép|Truyền tải từ xà mũ xuống móng|Dựng cốt thép, lắp ván khuôn và đổ bê tông theo đợt|Đo nghiêng và rà nứt thân trụ|Độ nghiêng|mm/m|0.6|Làm sạch vệt nước, theo dõi vị trí nứt|Xem xét bọc tăng cường khi tải trọng thay đổi
BRG/IfcCovering|Màng chống thấm polymer|Ngăn nước vào bê tông mặt cầu|Phủ màng trên bề mặt đã tạo phẳng|Quan sát mối nối và thử kín cục bộ|Chiều dài mép hở|mm|0|Làm sạch lớp phủ và kiểm tra mối nối|Thay màng nếu mất khả năng chống thấm
BRG/IfcEarthworksFill|Đá dăm cấp phối|Tạo chuyển tiếp độ cứng vùng đầu cầu|Rải và đầm từng lớp|Đo lún tương đối ở đầu cầu|Độ lún tương đối|mm|1.7|Bổ sung vật liệu tại vị trí xói|Gia cố chuyển tiếp khi lún không đều
BRG/IfcFooting|Bê tông cốt thép|Phân phối tải từ thân trụ hoặc gối|Căn cốt thép và cao độ trước khi đổ|Đo cao độ các điểm kiểm soát|Chênh cao điểm kiểm tra|mm|1.2|Giữ thông đường thoát nước quanh bệ|Gia cường vùng chịu nén khi đổi phương án tải
BRG/IfcPavement|Bê tông nhựa|Bảo vệ lớp kết cấu mặt cầu|Rải và lu lèn theo cao độ thiết kế|Đo độ phẳng bằng thước kiểm tra|Khe hở dưới thước|mm|1.6|Vệ sinh và trám điểm bong cục bộ|Thay lớp mặt khi độ bằng phẳng suy giảm
BRG/IfcPile|Bê tông cốt thép|Truyền tải xuống tầng đất chịu lực|Định vị tim cọc, hạ lồng thép và đổ bê tông|Đối chiếu chuyển vị mốc trên đài cọc|Chuyển vị mốc trên đài|mm|0.8|Theo dõi lún và xói quanh móng|Đánh giá bổ sung cọc nếu tải trọng tăng
BRG/IfcPipeSegment|Ống nhựa cứng|Dẫn nước mặt cầu ra cửa xả|Căn dốc ống và lắp kín các đầu nối|Kiểm tra thoát nước và cặn|Chiều sâu cặn|mm|4|Thông rửa ống và kiểm tra đầu xả|Đổi đường dẫn nếu lưu lượng thiết kế tăng
BRG/IfcSlab|Bê tông cốt thép|Phân phối tải trên mặt cầu hoặc đoạn tiếp giáp|Căn ván khuôn và kiểm tra độ phẳng mặt bản|Đo khe và theo dõi nứt mặt bản|Bề rộng vết nứt tại điểm kiểm tra|mm|0.08|Làm sạch khe và theo dõi biến dạng|Gia cường bản nếu yêu cầu chịu tải thay đổi
BRG/IfcWall|Bê tông cốt thép|Giữ đất hoặc truyền tải ở vùng mố cầu|Cố định ván khuôn theo tim và bố trí lỗ thoát nước|Đo dịch chuyển ở đỉnh tường|Chuyển vị ngang đỉnh tường|mm|1.3|Vệ sinh lỗ thoát nước và kiểm tra mối nối|Tăng khả năng thoát nước khi áp lực đất thay đổi
OCL/Clamp|Hợp kim dẫn điện|Giữ dây tại điểm liên kết|Căn hướng kẹp và siết đều hai phía|Kiểm tra dấu dịch chuyển của dây trong kẹp|Dịch chuyển tại vạch chuẩn|mm|0.4|Làm sạch ngàm và kiểm tra siết chặt|Thay kẹp tương thích với tiết diện dây
OCL/Contact|Hợp kim đồng|Cấp dòng điện kéo qua mặt tiếp xúc|Căng dây, chỉnh chiều cao và độ lệch tim ray|Đo hao mòn bằng dưỡng biên dạng|Hao mòn đứng|mm|0.45|Kiểm tra mặt chạy và vệ sinh vị trí kẹp|Thay dây theo đánh giá hao mòn và khả năng cấp điện
OCL/Dropper|Dây hợp kim đồng|Treo dây tiếp xúc vào dây chịu lực|Căn chiều dài dây treo và khóa đầu ép|Quan sát sợi tưa tại hai đầu ép|Số sợi đứt|sợi|0|Kiểm tra đầu ép và độ căng treo|Thay bộ treo khi hiệu chỉnh cao độ dây
OCL/Foundation|Bê tông cốt thép|Truyền tải cột hoặc giá treo vào kết cấu đỡ|Căn mốc liên kết và kiểm tra bề mặt kê|Đo thay đổi cao độ tại chân đỡ|Chênh cao tại chân đỡ|mm|0.9|Làm sạch vùng chân cột và kiểm tra neo|Gia cường móng hoặc neo nếu đổi tải thiết bị
OCL/Insulator|Composite bề mặt silicone|Cách ly điện giữa dây và kết cấu đỡ|Căn đầu nối và bảo vệ bề mặt cách điện|Quan sát cánh và ghi số vị trí sứt|Số cánh bị sứt|cánh|0|Vệ sinh bề mặt khi đã cô lập điện|Thay mẫu đạt yêu cầu cách điện và tải cơ
OCL/Mast|Thép hình mạ kẽm|Đỡ cần công xôn và phụ kiện điện tiếp xúc|Dựng cột bằng cẩu, căn thẳng đứng và chốt chân|Đo nghiêng theo hai phương chính|Độ nghiêng|mm/m|1.1|Làm sạch chân cột và theo dõi ăn mòn|Kiểm tra khả năng chịu tải trước khi tăng phụ kiện
OCL/Messenger|Hợp kim đồng bện|Mang tải của các dây treo|Kéo dây và chỉnh độ võng theo điều kiện nhiệt|Đo độ võng tại mốc giữa nhịp|Thay đổi độ võng so với mốc|mm|2.1|Rà sợi đứt và kiểm tra đầu neo|Thay dây nếu tăng tải treo
OCL/OclAccessory|Thép mạ kẽm|Duy trì vị trí tương đối của cụm treo và định vị|Lắp theo trình tự cụm và kiểm tra chốt giữ|Đo độ rơ tại mối nối|Độ rơ liên kết|mm|0.35|Kiểm tra khóa chốt và lớp phủ|Thay phụ kiện theo dạng đầu nối và khả năng chịu tải
SBG/CableDuct|Bê tông đúc sẵn|Bảo vệ tuyến cáp dọc nền đường|Căn đáy rãnh theo cao độ và lắp nắp|Đo khe tại mối nối rãnh|Bề rộng khe nối|mm|2|Lấy cặn, kiểm tra nắp và đường dẫn cáp|Đổi tiết diện khi cần bổ sung tuyến cáp
SBG/Drain|Bê tông đúc sẵn|Thu và dẫn nước ra khỏi nền|Lắp theo dốc dọc và kiểm tra cửa thu|Đo độ sâu bồi lắng|Chiều sâu cặn|mm|6|Nạo vét cửa thu và thử dòng thoát|Mở rộng khẩu độ khi lưu lượng tăng
SBG/FormationAccessory|Bê tông đúc sẵn|Ổn định giao diện chân mái và mép nền|Đặt chi tiết theo tim chân mái và tạo gối tựa|Quan sát lệch hoặc mất gối tựa|Độ lệch tại mối nối|mm|1.8|Bổ sung vật liệu tại điểm xói|Tăng bảo vệ chân mái khi có tập trung dòng chảy
SBG/Slope|Đất đầm chặt có lớp phủ bảo vệ|Ổn định mái dốc và hạn chế xói|Tạo mái theo mặt cắt và bảo vệ chân mái|Đo độ sâu rãnh xói|Chiều sâu rãnh xói|mm|9|Bù vật liệu và thu nước mặt khỏi mái|Gia cố lớp phủ khi xói tái diễn
SBG/SubgradeLayer|Cấp phối hạt đầm chặt|Phân tán tải trọng và tạo mặt bằng đặt ray|Rải từng lớp, kiểm cao độ và độ chặt|Đo lún tại điểm kiểm soát|Độ lún bề mặt|mm|1.5|Sửa thoát nước và theo dõi lún|Gia cố khi cần tăng mô đun nền
SBG/Wall|Bê tông cốt thép|Giữ ổn định nền và đất sau tường|Thi công theo khối, kiểm cốt và lỗ thoát|Đo chuyển vị đỉnh và kiểm cửa thoát|Chuyển vị ngang|mm|1.3|Vệ sinh lỗ thoát và theo dõi nứt|Bổ sung thoát nước hoặc gia cường khi áp lực tăng
STA/Station|Bê tông cốt thép và kết cấu thép|Tổ chức lên xuống tàu và tiếp cận nhà ga|Phân khu thi công, kiểm tra lối đi trước bàn giao|Đo độ chênh tại mối nối lối đi|Độ chênh lối đi|mm|2|Duy trì lối tiếp cận, thoát nước và chỉ dẫn|Điều chỉnh luồng hành khách khi nhu cầu tăng
TRK/Anchor|Thép liên kết|Truyền tải liên kết ray vào kết cấu đỡ|Căn tim neo và kiểm chiều sâu lắp|Kiểm dấu dịch chuyển đầu neo|Dịch chuyển đầu neo|mm|0.2|Làm sạch chân neo, kiểm tra giữ chặt|Thay neo tương thích với hệ liên kết
TRK/BasePlate|Thép tấm|Phân bố tải từ chân ray xuống gối|Căn tấm đế và đặt đệm đúng hướng|Kiểm tiếp xúc bằng dưỡng khe|Khe dưới tấm đế tại mốc|mm|0.15|Vệ sinh mặt kê và kiểm tra biến dạng|Đổi tấm đế khi thay hệ liên kết
TRK/Bolt|Thép liên kết|Duy trì lực kẹp trong cụm ray|Lắp bu lông theo cặp và kiểm ren trước siết|Đo tụt vạch kiểm soát|Dịch chuyển vạch kiểm soát|mm|0|Vệ sinh ren và kiểm tra siết|Thay bu lông theo đường kính ren và cấp bền được duyệt
TRK/Fastener|Thép lò xo|Kẹp chân ray theo phương đứng và ngang|Đưa kẹp vào vị trí làm việc bằng dụng cụ lắp|Đo khe tại điểm tỳ của kẹp|Khe tỳ kẹp|mm|0.3|Vệ sinh và kiểm dấu chuyển vị của kẹp|Thay kẹp phù hợp hệ đế và chân ray
TRK/GuidePlate|Polymer gia cường|Định vị ngang chân ray|Đặt mặt dẫn sát chân ray trước khi khóa kẹp|Đo lệch ngang mặt dẫn|Lệch ngang tại mặt dẫn|mm|0.35|Vệ sinh và kiểm mòn ở mặt tỳ|Thay tấm dẫn phù hợp bề rộng chân ray
TRK/Pad|Elastomer|Giảm truyền rung và phân bố áp lực dưới ray|Đặt phẳng đệm, kiểm mép trước khi kẹp|Đo phần mép đệm dịch ngang|Dịch ngang mép đệm|mm|0.5|Làm sạch bề mặt và kiểm nứt mép|Thay đệm theo độ cứng và cấu hình gối ray
TRK/Rail|Thép ray pearlit|Dẫn hướng bánh xe và truyền tải xuống hệ đỡ|Căn tim, đo cự ly ray và khóa liên kết|Đo hao mòn đầu ray bằng dưỡng biên dạng|Hao mòn đứng|mm|0.6|Làm sạch mặt lăn, theo dõi mòn và mối nối|Mài hiệu chỉnh hoặc thay ray theo kết quả đo
TRK/Slab|Bê tông cốt thép|Tạo mặt đỡ ổn định cho đường ray|Căn cao độ bản và kiểm liên kết tại các gối|Đo chênh cao tại khe bản|Chênh cao tại khe bản|mm|0.9|Làm sạch khe và theo dõi nứt|Cải tạo gối đỡ nếu cao độ suy giảm
TRK/Sleeper|Bê tông đúc sẵn|Giữ cự ly ray và truyền tải đến bản đỡ|Đặt tà vẹt theo mốc dọc tuyến và cân gối|Đo nứt gần vùng chôn neo|Bề rộng vết nứt tại mốc|mm|0.08|Kiểm gối kê và vệ sinh bề mặt neo|Thay tà vẹt tương thích hệ neo hiện hành
TRK/SteelDetail|Thép kết cấu|Duy trì liên kết cơ khí tại cụm đỡ ray|Căn bề mặt tiếp xúc và kiểm hướng lắp|Đo độ rơ của chi tiết|Độ rơ mối nối|mm|0.3|Làm sạch và bảo vệ điểm có nguy cơ ăn mòn|Thay chi tiết tương thích với cụm đỡ
TRK/Support|Bê tông đúc sẵn|Truyền tải từ gối ray vào nền bản|Căn cao độ điểm kê và kiểm độ ổn định|Đo lún tại mốc đỡ ray|Lún tại điểm kê|mm|0.85|Theo dõi gối kê và kiểm tiếp xúc|Gia cố điểm kê khi độ cứng giảm
TRK/Washer|Thép tôi|Phân bố lực siết và bảo vệ bề mặt tiếp xúc|Lắp đồng tâm với ren trước khi siết|Kiểm phẳng và đo khe tỳ|Khe tỳ vòng đệm|mm|0.1|Vệ sinh mặt tỳ và kiểm vết biến dạng|Đổi vòng đệm phù hợp đường kính và tải liên kết
TUN/Invert|Bê tông cốt thép|Khép kín kết cấu hầm và đỡ nền đường|Lấy mốc đáy rồi thi công bản theo đợt|Đo chênh cao và kiểm nước đọng|Chiều sâu nước đọng|mm|0|Thông thoát nước và theo dõi cao độ đáy|Gia cố đáy nếu xuất hiện lún lệch
TUN/Lining|Bê tông cốt thép|Giữ ổn định tiết diện hầm và kiểm soát thấm|Căn vòng hầm, lắp liên kết và bảo vệ mối nối|Quan sát mối nối và đo rộng vết nứt|Bề rộng vết nứt tại mốc|mm|0.1|Kiểm tra kín nước và vệ sinh rãnh thu|Cải tạo mối nối hoặc xử lý chống thấm
TUN/Portal|Bê tông cốt thép|Ổn định vùng cửa hầm và bảo vệ lối tiếp cận|Căn hình học cửa theo tim tuyến và thu nước sườn|Theo dõi nứt và chuyển vị quanh cửa|Chuyển vị điểm quan trắc|mm|0.8|Giữ thông cửa thoát và kiểm tra chân dốc|Gia cường vùng cửa nếu điều kiện địa chất thay đổi
TUN/TunnelAccessory|Thép bảo vệ bề mặt|Duy trì khả năng tiếp cận hoặc kiểm tra trong hầm|Căn theo mặt bằng đi lại và cố định vị trí|Đo độ rơ tại điểm lắp|Độ rơ liên kết|mm|0.4|Vệ sinh phụ kiện và kiểm tra chốt giữ|Thay khi thay đổi bố trí thiết bị hầm
TUN/TunnelBolt|Thép liên kết|Khóa mối nối các tấm vỏ hầm|Đặt bu lông tại đúng mối nối và kiểm ren|Kiểm dấu dịch chuyển và tình trạng ren|Dịch chuyển vạch kiểm soát|mm|0|Làm sạch và kiểm ăn mòn mối nối|Thay bằng liên kết tương thích với vòng hầm
"""

SYSTEM = dict(TRK="Đường ray", BRG="Kết cấu cầu", TUN="Kết cấu hầm",
              OCL="Điện tiếp xúc", SBG="Nền đường", STA="Nhà ga")
STAGES = ("Planning", "Design", "Construction", "Operation", "Maintenance", "Upgrade")


def field(name, value, unit="", kind=None, source="SIMULATED"):
    if kind is None:
        kind = "Boolean" if isinstance(value, bool) else "Number" if isinstance(value, (int, float)) else "Text"
    return name, value, unit, kind, source


def typed(value, kind):
    return (None, value, None) if kind == "Number" else (None, None, int(value)) if kind == "Boolean" else (value, None, None)


def label(name):
    return re.sub(r" · khu \d+ · \d+$", "", name)


def profile(category, name, profiles):
    material, function, install, inspect, measure, unit, value, maintain, upgrade = profiles[category]
    # Detailed catalog variants can have a different role from their IFC class.
    overrides = (
        ("Gờ mép", "Bê tông cốt thép", "Bảo vệ mép bản mặt cầu", "Bề rộng vết nứt ở mép", "mm", 0.08),
        ("Bản đế chân cột", "Thép mạ kẽm", "Phân bố tải chân cột lên mặt kê", "Khe tỳ mặt đế", "mm", .2),
        ("Neo vào thành hầm", "Thép neo", "Truyền tải giá đỡ vào vỏ hầm", "Dịch chuyển đầu neo", "mm", .2),
        ("Bản neo thành hầm", "Thép mạ kẽm", "Chuyển lực từ thanh giằng vào thành hầm", "Khe tại mặt bản neo", "mm", .2),
        ("Vành cách điện", "Polymer cách điện", "Cách ly điện tại đầu nối", "Số vị trí sứt", "vị trí", 0),
        ("Nắp ", "Bê tông đúc sẵn", "Che và bảo vệ tuyến dẫn", "Độ chênh mép nắp", "mm", 1.2),
        ("Máng cáp", "Thép mạ kẽm", "Đỡ và định tuyến cáp trong hầm", "Độ võng giữa hai điểm kê", "mm", .6),
        ("Rãnh thoát nước", "Bê tông đúc sẵn", "Thu và dẫn nước ra ngoài khu vực", "Chiều sâu cặn", "mm", 6),
        ("Biển thoát hiểm", "Tấm nền polymer", "Chỉ hướng thoát nạn", "Chỉ dẫn đọc được", "", True),
        ("Cửa tủ", "Thép sơn bảo vệ", "Che thiết bị và cho phép tiếp cận kiểm tra", "Khe mép cửa tủ", "mm", 1.1),
        ("Tủ kỹ thuật", "Thép sơn bảo vệ", "Bảo vệ thiết bị kỹ thuật trong hầm", "Điểm khóa cửa hoạt động", "", True),
        ("Hộp thiết bị", "Thép sơn bảo vệ", "Bảo vệ thiết bị an toàn", "Nắp đóng kín", "", True),
        ("Lối đi", "Bê tông đúc sẵn", "Duy trì lối đi bảo trì", "Chênh cao lối đi", "mm", 1.6),
        ("Tay vịn", "Thép mạ kẽm", "Tạo điểm tựa dọc lối đi", "Độ rơ tay vịn", "mm", .25),
        ("Trụ lan can", "Thép mạ kẽm", "Truyền tải ngang của tay vịn xuống điểm neo", "Độ nghiêng trụ", "mm/m", .65),
        ("Tay định vị", "Thép mạ kẽm", "Khống chế độ lệch ngang của dây tiếp xúc", "Độ lệch tại chốt định vị", "mm", .5),
        ("Cần đỡ", "Thép mạ kẽm", "Đỡ cụm dây và giữ khoảng cách với kết cấu", "Độ võng đầu công xôn", "mm", 1.3),
        ("Thanh giằng", "Thép mạ kẽm", "Ổn định cụm công xôn theo phương dọc", "Độ rơ đầu thanh giằng", "mm", .35),
    )
    for prefix, mat, role, metric, measure_unit, baseline in overrides:
        if name.startswith(prefix):
            return mat, role, install, "Kiểm tra " + metric.lower() + " tại " + name.lower(), metric, measure_unit, baseline, maintain, upgrade
    return material, function, install, inspect, measure, unit, float(value), maintain, upgrade


def rebuild(db, roster):
    profiles = {row[0]: row[1:] for row in (line.split("|") for line in PROFILES.splitlines())}
    rows = db.execute("""SELECT a.AssetKey,a.AssetId,a.TypeKey,r.AssetTypeKey,a.System,a.Section,a.Location,
                                a.StartM,a.EndM,m.OwnerZone
                         FROM TrainingRepresentatives r JOIN Assets a USING(AssetKey)
                         JOIN ModelBinding m USING(AssetKey) ORDER BY a.AssetId""").fetchall()
    listed = {r["AssetKey"]: r for r in roster}
    if len(rows) != 106 or len(roster) != 106 or any(
        (r["AssetId"], r["AssetTypeKey"]) != (listed[r["AssetKey"]]["AssetID"], listed[r["AssetKey"]]["TypeID"]) for r in rows
    ):
        raise ValueError("Danh sách 106 đại diện không khớp Revision 2")
    if set(profiles) != {r["TypeKey"] for r in rows}:
        raise ValueError("Danh mục profile không khớp phân loại")

    before = {table: fingerprint(db, table) for table in ("Assets", "ModelBinding", "AssetTypeAssignments", "TrainingRepresentatives", "Media")}
    model_measurements = db.execute("""SELECT g.* FROM GeometryMeasurements g
        JOIN TrainingRepresentatives r USING(AssetKey) ORDER BY g.AssetKey,g.Axis""").fetchall()
    # Preserve user-created records, practice and the IDs of any linked sample records for later remapping.
    db.execute("CREATE TEMP TABLE PreviousSamples AS SELECT RecordId,AssetKey,Stage FROM TrainingRecords WHERE RecordId LIKE 'RV2:%' OR (RecordId LIKE 'TRAIN:%:01' AND EXISTS(SELECT 1 FROM TrainingRecordValues v WHERE v.RecordId=TrainingRecords.RecordId AND v.FieldKey='Scenario'))")
    db.execute("DELETE FROM TrainingRecordValues WHERE RecordId IN (SELECT RecordId FROM PreviousSamples)")
    db.execute("DELETE FROM TrainingRecords WHERE RecordId IN (SELECT RecordId FROM PreviousSamples)")
    for table in ("TypeFactProvenance", "TypeProperties", "PropertyValues"):
        db.execute(f"DELETE FROM {table} WHERE PropertyKey NOT LIKE 'TRAIN.User.%'")
    for table in ("ClassPropertyRules", "PropertySources", "PropertyEditPolicy", "ClassMinimums"):
        db.execute(f"DELETE FROM {table}")
    db.execute("DELETE FROM PropertyDefinitions WHERE PropertyKey NOT LIKE 'TRAIN.User.%'")
    # The Final Viewer queries measurements only for roster members. Preserve
    # canonical measurements in Revision 2 and restore the copied table's guards.
    guards = db.execute("SELECT name,sql FROM sqlite_schema WHERE type='trigger' AND tbl_name='GeometryMeasurements'").fetchall()
    for guard, _ in guards:
        db.execute('DROP TRIGGER "' + guard.replace('"', '""') + '"')
    db.execute("DELETE FROM GeometryMeasurements WHERE AssetKey NOT IN (SELECT AssetKey FROM TrainingRepresentatives)")
    for _, definition in guards:
        db.execute(definition)
    if db.execute("SELECT * FROM GeometryMeasurements ORDER BY AssetKey,Axis").fetchall() != model_measurements:
        raise ValueError("Kích thước đo của đại diện đã thay đổi")
    db.execute("ALTER TABLE TrainingRecordValues RENAME TO PreviousRecordValues")
    db.execute("""CREATE TABLE TrainingRecordValues (
        RecordId TEXT NOT NULL REFERENCES TrainingRecords(RecordId), FieldKey TEXT NOT NULL,
        Label TEXT NOT NULL, Value ANY NOT NULL, Unit TEXT NOT NULL DEFAULT '',
        PRIMARY KEY(RecordId,FieldKey)) STRICT""")
    db.execute("INSERT INTO TrainingRecordValues SELECT * FROM PreviousRecordValues")
    db.execute("DROP TABLE PreviousRecordValues")
    db.execute("CREATE TABLE TrainingDataset(Name TEXT PRIMARY KEY, Notice TEXT NOT NULL, Source TEXT NOT NULL) STRICT")
    source = "Revision 2: registry, model và danh mục; yêu cầu trường theo Railway_BIM_Data_Research.md; giá trị nghiệp vụ xây dựng cho đào tạo."
    db.execute("INSERT INTO TrainingDataset VALUES(?,?,?)", ("BIM_Final_106",
               "Bộ dữ liệu phục vụ đào tạo, không sử dụng thay thế hồ sơ kỹ thuật thực tế.", source))

    for row in rows:
        asset, asset_id, cls, type_id, system, section, location, start, end, zone = tuple(row)
        name = label(listed[asset]["Tên mẫu"])
        material, use, install, inspect, metric, unit, baseline, maintain, upgrade = profile(cls, name, profiles)
        concrete = "Bê tông" in material
        outdoor = "Trong hầm" if system == "TUN" or "trong hầm" in name.lower() else "Ngoài trời"
        life = 75 if concrete and system in ("BRG", "TUN") else 25 if system in ("TRK", "OCL") else 40
        start_work = date(2025, 7, 7) + timedelta(days=int(section[1:]) * 4)
        finish = start_work + timedelta(days=12)
        acceptance = finish + timedelta(days=2)
        handover = acceptance + timedelta(days=5)
        opening = date(2025, 10, 1)
        inspection = date(2026, 4, 15) + timedelta(days=int(section[1:]) * 2)
        service = inspection + timedelta(days=14)
        next_inspection = inspection + timedelta(days=365)
        location_label = " / ".join(filter(None, (section, zone, location)))
        common = [
            field("Tên kỹ thuật", name, source="REFERENCE"), field("Phân loại hệ thống", SYSTEM[system], kind="Enum", source="REFERENCE"),
            field("Chức năng", use), field("Vật liệu thiết kế", material), field("Điều kiện làm việc", outdoor, kind="Enum"),
            field("Tuổi thọ thiết kế", life, "năm"), field("Điểm kiểm tra", inspect), field("Công việc bảo trì định kỳ", maintain),
            field("Chu kỳ kiểm tra", 12, "tháng"), field("Giao diện lắp", install),
        ]
        if cls == "TRK/Rail":
            common += [field("Tiết diện ray", "60E1"), field("Mác thép thiết kế", "R260"),
                       field("Khối lượng danh nghĩa trên mét", 60.21, "kg/m"), field("Chiều cao tiết diện danh nghĩa", 172, "mm"),
                       field("Bề rộng đầu ray danh nghĩa", 72, "mm"), field("Bề rộng chân ray danh nghĩa", 150, "mm")]
        if cls in ("OCL/Contact", "OCL/Messenger"):
            common += [field("Điện áp danh định hệ thống", 25, "kV"), field("Tiết diện danh định", 120 if cls.endswith("Contact") else 95, "mm²"),
                       field("Lực căng thiết kế", 20 if cls.endswith("Contact") else 16, "kN")]
        if concrete and cls in ("BRG/IfcColumn", "BRG/IfcBeam", "TUN/Lining", "TRK/Sleeper"):
            common += [field("Cấp bê tông thiết kế", "C50/60" if cls.endswith(("IfcBeam", "Lining", "Sleeper")) else "C35/45"),
                       field("Chiều dày lớp bảo vệ thiết kế", 50 if system in ("BRG", "TUN") else 30, "mm")]
        if cls == "BRG/IfcColumn":
            common += [field("Loại cốt thép thiết kế", "Thép gân"), field("Giới hạn chảy danh nghĩa của cốt thép", 500, "MPa")]
        if cls == "TUN/Lining":
            common += [field("Phương thức chống thấm", "Gioăng tại mối nối tấm vỏ")]
        if cls == "TRK/Sleeper":
            common += [field("Bước bố trí thiết kế", 600, "mm")]

        specific = [field("Công trình", SYSTEM[system], source="REFERENCE"), field("Đoạn tuyến", section, source="REFERENCE"),
                    field("Vị trí lắp đặt", location_label, source="REFERENCE"), field("Ngày lắp đặt", finish.isoformat(), kind="Date"),
                    field("Điều kiện tại vị trí", outdoor, kind="Enum"), field("Tình trạng hiện tại", "Đang sử dụng", kind="Enum")]
        if start is not None:
            specific.append(field("Lý trình đầu", start, "m", source="MODEL_MEASURED"))
        if end is not None and end != start:
            specific.append(field("Lý trình cuối", end, "m", source="MODEL_MEASURED"))
        for shared, facts in ((True, common), (False, specific)):
            for item in facts:
                save_fact(db, type_id if shared else asset, item, shared)

        metric_field = field(metric, baseline, unit)
        measured = [metric_field]
        if cls == "TRK/Rail":
            measured += [field("Hao mòn ngang", .42, "mm"), field("Bề mặt lăn", "Liền mặt tại mốc đo", kind="Enum")]
        if cls == "TUN/Lining":
            measured += [field("Thấm tại mối nối", False)]
        if cls == "OCL/Contact":
            measured += [field("Cao độ dây so với mặt ray", 5300, "mm"), field("Mặt tiếp xúc", "Liền mặt tại mốc đo")]
        chapters = (
            (date(2023, 11, 15), "Đã xác định phạm vi", [field("Hạng mục", name), field("Mục tiêu khai thác", use),
             field("Phạm vi", location_label), field("Phương án bố trí", install), field("Nhu cầu tiếp cận", inspect),
             field("Mốc chốt phạm vi", "2024-02-15", kind="Date")]),
            (date(2024, 10, 15), "Đã lập phương án", [field("Phương án kết cấu", name), field("Chức năng thiết kế", use),
             field("Vật liệu thiết kế", material), field("Điều kiện làm việc", outdoor), field("Tuổi thọ thiết kế", life, "năm"),
             field("Giao diện và định vị", install), field("Ngày hoàn thành thiết kế", "2024-10-15", kind="Date")]),
            (finish, "Đã bàn giao", [field("Trình tự lắp đặt", install), field("Ngày bắt đầu", start_work.isoformat(), kind="Date"),
             field("Ngày hoàn thành", finish.isoformat(), kind="Date"), field("Vật liệu đối chiếu", material),
             field("Kiểm tra kích thước và chất lượng", inspect), field("Kết quả đối chiếu", "Đủ dữ liệu để bàn giao", kind="Enum"),
             field("Ngày nghiệm thu", acceptance.isoformat(), kind="Date"), field("Ngày bàn giao", handover.isoformat(), kind="Date")]),
            (inspection, "Đang khai thác", [field("Ngày đưa vào khai thác", opening.isoformat(), kind="Date"),
             field("Điều kiện vận hành", outdoor), field("Phương pháp kiểm tra", inspect), field("Vị trí kiểm tra", location_label),
             *measured, field("Kết quả kiểm tra", "Theo dõi tại mốc kiểm tra tiếp theo"),
             field("Ngày kiểm tra tiếp theo", next_inspection.isoformat(), kind="Date")]),
            (service, "Đã kiểm tra định kỳ", [field("Hạng mục bảo trì", name), field("Chu kỳ", 12, "tháng"),
             field("Công việc thực hiện", maintain), field("Vị trí kiểm tra", location_label), field("Kiểm tra sau bảo trì", inspect),
             field("Xử lý bất thường", "Theo dõi tại lần kiểm tra tiếp theo"),
             field("Ngày dự kiến tiếp theo", next_inspection.isoformat(), kind="Date")]),
            (date(2028, 1, 1), "Chờ đánh giá", [field("Hạng mục xem xét", name), field("Mục tiêu", use),
             field("Phương án", upgrade), field("Điều kiện thực hiện", "Đối chiếu kết quả kiểm tra và giao diện lắp đặt hiện trạng"),
             field("Kiểm tra tương thích", install), field("Mốc dự kiến đánh giá", "2028-01-01", kind="Date")]),
        )
        for stage, (when, status, fields) in zip(STAGES, chapters):
            record = f"FINAL:{asset_id}:{stage}"
            db.execute("INSERT INTO TrainingRecords VALUES(?,?,?,?,?,?)", (record, asset, stage, when.isoformat(), status, "SIMULATED"))
            for index, (title, value, unit, kind, _) in enumerate(fields):
                db.execute("INSERT INTO TrainingRecordValues VALUES(?,?,?,?,?)",
                           (record, f"FINAL.{kind}.{index:02}", title, str(value).upper() if kind == "Boolean" else value, unit))
            db.execute("""UPDATE MediaLinks SET TargetKey=? WHERE TargetKind='LifecycleRecord' AND TargetKey IN
                          (SELECT RecordId FROM PreviousSamples WHERE AssetKey=? AND Stage=?)""", (record, asset, stage))
    db.execute("UPDATE TrainingSchema SET Version=3,Revision=Revision+1")
    for table, digest in before.items():
        if fingerprint(db, table) != digest:
            raise ValueError(f"Protected table changed: {table}")
    if db.execute("PRAGMA foreign_key_check").fetchone() or db.execute("PRAGMA integrity_check").fetchone()[0] != "ok":
        raise ValueError("SQLite integrity verification failed")


def save_fact(db, owner, fact, shared):
    name, value, unit, kind, source = fact
    key = "FINAL." + hashlib.sha256(f"{name}|{kind}|{unit}".encode()).hexdigest()[:16]
    db.execute("INSERT OR IGNORE INTO PropertyDefinitions(PropertyKey,Label,Stage,ValueType,Unit) VALUES(?,?,'Technical',?,?)",
               (key, name, kind, unit))
    args = (owner, key, kind, *typed(value, kind))
    if shared:
        db.execute("INSERT INTO TypeProperties VALUES(?,?,?,'Known',?,?,?,(SELECT Id FROM GenerationRules ORDER BY Id LIMIT 1))", args)
        db.execute("INSERT INTO TypeFactProvenance VALUES(?,?,?,?,?,?)",
                   (owner, key, source, "BIM_Final_106", "Final106/1", "Danh mục Revision 2" if source == "REFERENCE" else "Thông số đào tạo"))
    else:
        db.execute("INSERT INTO PropertyValues VALUES(?,?,?,'Known',?,?,?,?,0)", (*args, source))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--backup", type=Path, required=True)
    args = parser.parse_args()
    args.output.mkdir(parents=True, exist_ok=True)
    args.backup.parent.mkdir(parents=True, exist_ok=True)
    target = args.output / "BIM_Final_106.sqlite"
    roster_path = args.source.with_name("Representatives.csv")
    if target.exists() or args.backup.exists():
        raise FileExistsError("Candidate và backup cần đường dẫn mới.")
    with roster_path.open(encoding="utf-8-sig", newline="") as stream:
        roster = list(csv.DictReader(stream))
    with sqlite3.connect(args.source.resolve().as_uri() + "?mode=ro", uri=True) as original, sqlite3.connect(args.backup) as backup:
        original.backup(backup)
    with sqlite3.connect(args.backup.resolve().as_uri() + "?mode=ro", uri=True) as backup, sqlite3.connect(target) as db:
        backup.backup(db)
        db.execute("PRAGMA foreign_keys=ON")
        db.row_factory = sqlite3.Row
        with db:
            rebuild(db, roster)
        db.execute("VACUUM")
    shutil.copyfile(roster_path, args.output / roster_path.name)
    media = args.source.with_name("BIM_Media")
    if (media / "Originals").is_dir():
        shutil.copytree(media / "Originals", args.output / "BIM_Media" / "Originals")
    with target.open("rb") as source, (args.output / "BIM_Final_106.seed").open("wb") as compressed:
        with gzip.GzipFile(filename="", fileobj=compressed, mode="wb", mtime=0) as stream:
            shutil.copyfileobj(source, stream)
    print(f"{args.backup.stat().st_size:,} -> {target.stat().st_size:,} bytes")


if __name__ == "__main__":
    main()
