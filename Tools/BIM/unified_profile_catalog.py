"""Railway BIM property requirements by verified registry type.

The design research informs field definitions. It does not supply occurrence
values. Property keys are stable; labels can be translated independently.
"""

# Type key | planning subject | construction trace | operational observation |
# maintenance action | upgrade compatibility | technical quantities.
# A quantity suffix is the canonical unit. The property describes a technical
# characteristic, independent of the envelope measured from a Unity mesh.
PROFILES = """
BRG/Assembly|Vai trò cụm trong sơ đồ chịu lực|Mốc lắp ghép các bộ phận|Độ lệch tại giao diện lắp ghép:mm|Kiểm tra liên kết trong cụm|Giao diện truyền lực khi thay cụm|Khối lượng cụm theo hồ sơ:kg
BRG/Facility|Phạm vi vượt chướng ngại|Hồ sơ hợp long cầu|Chuyển vị tại mốc quan trắc:mm|Kế hoạch kiểm định cầu|Tải trọng khai thác sau cải tạo|Tĩnh không đứng dưới cầu:m
BRG/IfcBeam|Vị trí dầm trong nhịp|Biên bản nâng đặt dầm|Độ võng đo tại điểm quan trắc:mm|Kiểm tra nứt và gối kê dầm|Tương thích gối và vị trí nâng|Diện tích tiết diện chịu lực:mm²;Khối lượng dầm xuất xưởng:kg
BRG/IfcColumn|Vị trí trụ trong sơ đồ cầu|Biên bản đo hoàn công thân trụ|Độ nghiêng thân trụ:mrad|Kiểm tra bê tông và xói quanh trụ|Tương thích đài với thân trụ|Diện tích tiết diện thân trụ:m²
BRG/IfcCovering|Vùng bề mặt cần bảo vệ|Biên bản thi công lớp bảo vệ|Diện tích lớp phủ bong tróc:m²|Xử lý bong tróc lớp phủ|Tương thích lớp phủ với nền bám|Diện tích lớp phủ:m²;Bề dày lớp phủ:mm
BRG/IfcEarthworksFill|Phạm vi khối đắp đầu cầu|Biên bản đầm khối đắp|Chênh lún khối đắp:mm|Bù lún và sửa thoát nước khối đắp|Tương thích khối đắp với kết cấu tiếp giáp|Thể tích đất đắp theo thiết kế:m³
BRG/IfcFooting|Phạm vi truyền tải xuống nền|Biên bản đổ bê tông móng|Vết nứt quan sát tại đài móng|Kiểm tra lún nứt đài|Tương thích đầu cọc với đài mới|Diện tích mặt đáy đài:m²;Thể tích bê tông đài:m³
BRG/IfcPavement|Vùng phục vụ mặt phủ|Hồ sơ thi công lớp mặt phủ|Chiều sâu vệt lún mặt phủ:mm|Vá hư hỏng lớp mặt|Tương thích lớp phủ thay thế với lớp nền|Bề dày lớp mặt:mm;Diện tích mặt phủ:m²
BRG/IfcPile|Vùng bố trí cọc theo đài|Biên bản hạ hoặc khoan cọc|Dấu hiệu hư hỏng ở phần cọc tiếp cận được|Kiểm tra mốc quan trắc nhóm cọc|Tương thích đầu cọc và liên kết đài|Chiều dài thân cọc chế tạo:mm;Diện tích tiết diện thân cọc:mm²
BRG/IfcPipeSegment|Khu vực ống thu dẫn nước|Biên bản lắp nối đoạn ống|Mức tắc tại đoạn ống|Thông rửa đoạn ống|Tương thích đầu nối ống|Đường kính trong ống:mm;Chiều dài chế tạo đoạn ống:mm
BRG/IfcSlab|Phạm vi bản trong kết cấu cầu|Hồ sơ đổ bê tông bản|Bề rộng vết nứt quan trắc trên bản:mm|Kiểm tra nứt và bề mặt bản|Tương thích liên kết bản và dầm|Diện tích bản:m²;Thể tích bê tông bản:m³
BRG/IfcWall|Phạm vi vách giới hạn hoặc chắn đất|Hồ sơ lắp dựng hoặc đổ vách|Bề rộng vết nứt vách:mm|Kiểm tra nứt và điều kiện thoát nước vách|Tương thích vách với móng hiện hữu|Bề dày thân vách:mm;Diện tích bề mặt vách:m²
GEN/Route|Yêu cầu khai thác toàn tuyến|Mốc bàn giao theo phân kỳ|Mức khai thác theo biểu đồ chạy tàu|Kế hoạch bảo trì cấp tuyến|Kịch bản duy trì khai thác khi nâng cấp|Chiều dài khai thác theo hồ sơ:m
GEN/Section|Vai trò đoạn trong phân khu quản lý|Hồ sơ bàn giao đoạn tuyến|Điểm hạn chế khai thác trong đoạn|Kế hoạch kiểm tra theo lý trình|Giao diện thi công với đoạn liền kề|Chiều dài phạm vi quản lý:m
OCL/Assembly|Chức năng cụm treo hoặc đỡ dây|Hồ sơ hiệu chỉnh cụm treo|Sai lệch vị trí gá trong cụm:mm|Kiểm tra gá và liên kết của cụm|Tương thích vị trí giao diện dây và gá|Khối lượng cụm treo không kể dây:kg
OCL/Clamp|Vị trí kẹp trong hệ treo dây|Biên bản siết kẹp|Mức trượt quan sát của kẹp:mm|Kiểm tra và siết lại kẹp|Tương thích tiết diện dây tại kẹp|Khối lượng kẹp:kg
OCL/Contact|Vùng cấp điện của nhánh dây tiếp xúc|Biên bản căng chỉnh dây tiếp xúc|Độ lệch ngang dây so với tim ray:mm|Kiểm tra mòn và hiệu chỉnh dây|Tương thích tiết diện dây với bộ căng|Khối lượng dây tiếp xúc trên mét:kg/m
OCL/Dropper|Vị trí dây treo trong nhịp|Biên bản đặt chiều dài dây treo|Tình trạng sợi và đầu ép dây treo|Kiểm tra đầu nối và dây treo|Tương thích đầu nối với dây tiếp xúc|Chiều dài dây treo chế tạo:mm
OCL/Foundation|Vùng chịu tải chân cột|Biên bản hoàn công bản đế và neo|Chuyển vị chân neo:mm|Kiểm tra liên kết neo và chân đế|Tương thích bản đế cột với neo|Diện tích mặt đế:m²
OCL/Insulator|Vị trí cách điện trong mạch treo|Hồ sơ lắp chuỗi cách điện|Vị trí nứt hoặc phóng điện bề mặt|Vệ sinh và kiểm tra bề mặt cách điện|Tương thích điện áp và đầu nối cách điện|Chiều dài đường rò:mm
OCL/Mast|Vị trí cột trong sơ đồ đỡ|Biên bản dựng và cân chỉnh cột|Tình trạng mối nối chân và lớp chống ăn mòn|Kiểm tra độ nghiêng và liên kết chân|Tương thích gá xà và neo chân cột|Diện tích tiết diện kết cấu cột:mm²;Khối lượng thân cột:kg
OCL/Messenger|Vùng bố trí dây chịu lực|Biên bản căng dây chịu lực|Đứt sợi hoặc ăn mòn trên dây chịu lực|Kiểm tra dây và bộ căng|Tương thích neo và tải kéo của dây|Diện tích tiết diện dây chịu lực:mm²
OCL/OclAccessory|Vai trò giằng hoặc gá trong cụm|Hồ sơ gá lắp phụ kiện|Tình trạng lỏng hoặc biến dạng phụ kiện|Kiểm tra liên kết phụ kiện|Tương thích gá lắp phụ kiện|Khối lượng phụ kiện:kg
OCL/System|Phạm vi cấp điện và phân đoạn|Biên bản hiệu chỉnh hệ tiếp xúc|Phân đoạn có hạn chế cấp điện|Kế hoạch cắt điện để bảo trì|Tương thích phương án cấp điện và khai thác|Số phân đoạn cấp điện
RDW/System|Vai trò đường tiếp cận trong tuyến|Hồ sơ bàn giao đường phụ trợ|Vị trí mặt đường xuống cấp|Kế hoạch sửa mặt đường phụ trợ|Giao diện đường phụ trợ với hướng tiếp cận mới|Bề rộng khai thác đường phụ trợ:m
SBG/Assembly|Vai trò cụm nền và phục vụ thoát nước|Hồ sơ hoàn công theo cụm nền|Mức biến dạng trong phạm vi cụm|Kiểm tra các mốc lún trong cụm|Tương thích lớp chuyển tiếp của cụm|Diện tích quản lý cụm nền:m²
SBG/CableDuct|Vùng tuyến phục vụ cáp|Biên bản lắp máng và nắp|Vị trí nắp hỏng hoặc xâm nhập nước|Vệ sinh và kiểm tra nắp rãnh cáp|Tương thích tiết diện với lượng cáp|Chiều rộng hữu ích rãnh cáp:mm;Chiều sâu hữu ích rãnh cáp:mm
SBG/Drain|Khu vực thu nước của dòng thoát|Biên bản đo hoàn công đáy thoát nước|Mực nước tại mốc quan sát:mm|Nạo vét và thông dòng|Tương thích đầu xả khi cải tạo|Diện tích mặt cắt ướt thiết kế:m²
SBG/FormationAccessory|Vai trò cấu kiện phụ tại nền|Hồ sơ cố định cấu kiện phụ nền|Hư hỏng hoặc sai lệch cấu kiện phụ|Kiểm tra và cố định lại cấu kiện phụ|Tương thích với lớp nền lân cận|Khối lượng cấu kiện phụ:kg
SBG/Slope|Mặt dốc cần ổn định và bảo vệ|Biên bản hoàn thiện mặt mái dốc|Chiều sâu rãnh xói đo được:mm|Sửa rãnh xói và kiểm tra mặt mái|Tương thích phương án gia cố với thoát nước|Diện tích mái cần bảo vệ:m²
SBG/SubgradeLayer|Vai trò lớp trong kết cấu nền|Kết quả đo bề dày lớp hoàn công|Chênh lún quan sát tại lớp nền:mm|Theo dõi lún và thoát nước lớp nền|Tương thích lớp thay thế với các lớp kề|Bề dày lớp thiết kế:mm;Thể tích lớp nền thiết kế:m³
SBG/System|Phạm vi nền và công trình phụ|Hồ sơ bàn giao hệ thống nền|Các vị trí nền cần quan trắc|Kế hoạch quản lý ổn định nền|Tương thích nền với tải khai thác tương lai|Chiều dài nền thuộc phạm vi hệ:m
SBG/Wall|Vị trí chắn đất theo mặt cắt|Biên bản thi công thân và chân tường|Độ mở khe quan sát ở tường:mm|Kiểm tra khe và đường thoát nước tường|Tương thích gia cố với áp lực đất sau tường|Chiều cao giữ đất thiết kế:mm;Bề dày thân tường:mm
STA/Station|Vai trò ga và phạm vi phục vụ|Hồ sơ bàn giao công trình ga|Hạn chế tiếp cận hoặc vận hành ke ga|Quy trình duy tu ga và ke|Tương thích chiều dài phục vụ với đoàn tàu|Bề rộng sử dụng ke ga:m
TRK/Anchor|Vai trò neo trong bộ liên kết|Hồ sơ xác nhận độ sâu lắp neo|Mức trượt neo tại vị trí kiểm tra:mm|Kiểm tra nhổ neo và vùng gắn|Tương thích lỗ lắp và cường độ neo|Đường kính thân neo chế tạo:mm
TRK/Assembly|Phạm vi truyền tải của cụm liên kết|Biên bản kiểm tra cụm lắp hoàn chỉnh|Chuyển vị tương đối trong cụm:mm|Quy trình kiểm đồng bộ liên kết|Tương thích bộ linh kiện thay thế trong cụm|Khối lượng cụm lắp theo hồ sơ:kg
TRK/BasePlate|Vai trò bản đế truyền lực|Biên bản đặt bản đế|Độ hở vùng tiếp xúc:mm|Kiểm tra độ tiếp xúc và ăn mòn bản đế|Tương thích lỗ neo và tấm đệm|Diện tích mặt tựa bản đế:mm²
TRK/Bolt|Vị trí bu lông trong liên kết|Biên bản ghi mô men lắp bu lông|Dấu hiệu hỏng ren hoặc chảy dẻo bu lông|Kiểm tra ren và mô men siết|Tương thích chuẩn ren và cấp bền|Chiều dài thân bu lông chế tạo:mm;Bước ren:mm
TRK/Fastener|Vai trò giữ ray theo phương lắp|Biên bản đặt và kiểm kẹp|Vị trí kẹp lệch khỏi dấu lắp|Kiểm tra lực kẹp và biến dạng|Tương thích gối và vị trí giữ ray|Khối lượng kẹp ray:kg
TRK/GuidePlate|Vị trí dẫn biên trong cụm|Biên bản xác nhận hướng đặt tấm dẫn|Chiều sâu mòn bề mặt dẫn hướng:mm|Kiểm tra mòn tấm dẫn|Tương thích dung sai và kích cỡ khe lắp|Bề rộng tấm dẫn chế tạo:mm
TRK/Pad|Vai trò đàn hồi trong hệ liên kết|Biên bản chọn và đặt đệm|Dấu hiệu chai cứng hoặc nứt đệm|Kiểm tra và thay đệm đàn hồi|Tương thích độ cứng và chiều dày đệm|Khối lượng một tấm đệm:kg
TRK/Rail|Chức năng thanh ray ở vị trí lắp|Mã mẻ luyện của thanh ray lắp đặt|Vị trí khuyết tật phát hiện bằng kiểm tra|Quy trình mài hoặc sửa thanh ray|Tương thích tiết diện và phương án nối ray|Khối lượng danh định trên mét ray:kg/m;Diện tích tiết diện ray:mm²
TRK/Slab|Vai trò tấm nền trong kết cấu đường|Biên bản đặt và căn chỉnh tấm nền|Chênh cao mặt tấm tại mối nối:mm|Kiểm tra lún và mối nối tấm nền|Tương thích liên kết tấm và cao độ mặt ray|Thể tích bê tông tấm theo hồ sơ:m³
TRK/Sleeper|Vai trò gối ray trong kết cấu đường|Hồ sơ lô tà vẹt và vị trí lắp|Vị trí vết nứt quan sát trên tà vẹt|Kiểm tra nứt và bề mặt tựa tà vẹt|Tương thích khổ đường và bộ giữ ray|Khối lượng một tà vẹt:kg;Chiều dài chế tạo tà vẹt:mm
TRK/SteelDetail|Vai trò chi tiết thép trong liên kết|Hồ sơ truy xuất chi tiết thép|Mức ăn mòn cục bộ:mm|Vệ sinh và kiểm tra chi tiết thép|Tương thích hình dạng và cấp vật liệu|Diện tích tiết diện danh định chi tiết:mm²
TRK/Support|Vị trí gối đỡ trong kết cấu ray|Biên bản đặt gối đỡ|Mức lệch tựa gối:mm|Kiểm tra tiếp xúc và dị vật tại gối|Tương thích mặt tựa gối thay thế|Bề dày gối chế tạo:mm
TRK/System|Phạm vi khai thác hệ đường ray|Hồ sơ đo chỉnh hệ ray|Khu vực hạn chế tốc độ theo kiểm tra|Kế hoạch sửa và mài hệ đường ray|Tương thích khổ ray với hệ mới|Tổng chiều dài đường ray trong phạm vi hệ:m
TRK/TrackSegment|Vai trò và chức năng đoạn ray|Biên bản đo chỉnh đoạn ray|Sai lệch hình học đường đo tại đoạn:mm|Kế hoạch kiểm đoạn ray theo lý trình|Tương thích giao diện hai đầu đoạn ray|Chiều dài hữu ích đoạn ray:m
TRK/Washer|Vị trí vòng đệm trong liên kết|Biên bản kiểm tra kiểu và hướng vòng đệm|Bề dày còn lại của vòng đệm:mm|Kiểm tra biến dạng và ăn mòn vòng đệm|Tương thích bề mặt tựa và cỡ bu lông|Đường kính ngoài vòng đệm:mm;Bề dày vòng đệm chế tạo:mm
TUN/Assembly|Vai trò cụm trong mặt cắt hầm|Biên bản lắp và căn chỉnh cụm|Chênh cao tại giao diện cụm:mm|Kiểm tra khe cụm và công tác kín nước|Tương thích giao diện với cụm liền kề|Khối lượng cụm theo hồ sơ:kg
TUN/Facility|Phạm vi hầm và yêu cầu khai thác|Hồ sơ bàn giao kết cấu hầm|Vị trí thấm hoặc hạn chế khai thác trong hầm|Kế hoạch kiểm tra kết cấu hầm|Tương thích khổ giới hạn hầm khi cải tạo|Chiều dài đoạn hầm theo thiết kế:m
TUN/Invert|Vai trò bản đáy trong mặt cắt hầm|Hồ sơ hoàn công cao độ bản đáy|Vị trí nứt hoặc trồi bản đáy|Kiểm tra nền và thoát nước bản đáy|Tương thích bản đáy với hệ đường ray|Bề dày bản đáy thiết kế:mm;Diện tích bản đáy:m²
TUN/Lining|Vai trò tấm vỏ trong vòng hầm|Hồ sơ truy xuất tấm vỏ đã lắp|Bề rộng vết nứt trên tấm vỏ:mm|Kiểm tra thấm và khe vỏ hầm|Tương thích kích thước vòng và chống thấm|Thể tích bê tông tấm vỏ theo hồ sơ:m³
TUN/Portal|Vai trò cửa hầm và vùng chuyển tiếp|Hồ sơ hoàn công cửa hầm|Bề rộng vết nứt tại kết cấu cửa:mm|Kiểm tra xói và thoát nước cửa hầm|Tương thích tĩnh không tại mặt cắt cửa|Diện tích thông thủy tại cửa:m²
TUN/System|Phạm vi hệ chức năng trong hầm|Biên bản bàn giao hệ trong hầm|Vùng hệ thống có bất thường|Kế hoạch bảo trì hệ trong hầm|Tương thích hệ thay thế với không gian hầm|Chiều dài phạm vi hệ:m
TUN/TunnelAccessory|Chức năng thiết bị trong mặt cắt hầm|Hồ sơ gá lắp thiết bị trong hầm|Dấu hiệu lỏng liên kết thiết bị|Kiểm tra và vệ sinh thiết bị|Tương thích gá và khổ giới hạn hầm|Khối lượng thiết bị theo hồ sơ:kg
TUN/TunnelBolt|Vai trò liên kết giữa các tấm vỏ|Biên bản lắp liên kết vỏ hầm|Tình trạng lỏng hoặc ăn mòn liên kết vỏ|Kiểm tra siết liên kết vỏ hầm|Tương thích lỗ và liên kết hai tấm vỏ|Chiều dài thân bu lông hầm chế tạo:mm
"""

DESIGN_SOURCE = (
    "Bộ yêu cầu UTTVR. Định nghĩa tham khảo hồ sơ nghiên cứu Rail Baltica, "
    "Crossrail ABS/AD4 và ánh xạ IFC 4.3 trong Railway_BIM_Data_Research.md. "
    "Giá trị cần tài liệu dự án hoặc xác minh thực tế."
)


RESEARCH_TYPES = {
    "OCL": dict(zip(
        ("Cách điện", "Cột", "Dây chịu lực", "Dây tiếp xúc", "Dây treo", "Kẹp dây", "Móng, đế và neo", "Xà và phụ kiện"),
        ("Insulator", "Mast", "Messenger", "Contact", "Dropper", "Clamp", "Foundation", "OclAccessory"),
    )),
    "Tunnel": dict(zip(
        ("Bản đáy", "Cửa hầm", "Liên kết vỏ hầm", "Thiết bị và cấu kiện trong hầm", "Vỏ hầm"),
        ("Invert", "Portal", "TunnelBolt", "TunnelAccessory", "Lining"),
    )),
    "Subgrade": dict(zip(
        ("Các lớp nền", "Cấu kiện nền khác", "Mái dốc gia cố", "Ống và rãnh cáp", "Thoát nước", "Tường chắn"),
        ("SubgradeLayer", "FormationAccessory", "Slope", "CableDuct", "Drain", "Wall"),
    )),
}

DOMAIN_CODES = {"OCL": "OCL", "Tunnel": "TUN", "Subgrade": "SBG", "SO201": "BRG", "Z021": "TRK"}
EQUIVALENT = {
    "RailVerticalWear": "VH.VerticalWear", "RailLateralWear": "VH.LateralWear",
    "BeamDeflection": "VH.Deflection", "BoltLooseness": "VH.Looseness",
    "JointOpening": "VH.JointOpening", "ContactWireWear": "VH.ContactWear",
    "SleeperCrackWidth": "VH.CrackWidth", "SleeperSpacing": "TK.SleeperSpacing",
    "RailTechnicalStandard": "TK.Standard", "MaterialGrade": "TK.SteelGrade",
    "LiningThicknessSpec": "TK.Thickness", "PadNominalThickness": "TK.Thickness",
    "PierSettlement": "VH.Settlement", "FootingSettlement": "VH.Settlement",
    "ContactWireCrossSection": "TK.SectionArea", "MastTilt": "VH.Tilt",
    "LiningLeakLocation": "VH.LeakLocation",
}

DESIGN_QUANTITIES = {
    "BRG/Facility": "DeckWidth|Bề rộng mặt cầu thiết kế|m",
    "BRG/IfcColumn": "PierHeight|Chiều cao thân trụ thiết kế|mm",
    "BRG/IfcFooting": "ConcreteClass|Cường độ nén bê tông đặc trưng|MPa",
    "BRG/IfcPile": "PileResistance|Sức chịu tải nén dọc trục thiết kế|kN",
    "BRG/IfcSlab": "ReinforcementCover|Bề dày lớp bảo vệ cốt thép thiết kế|mm",
    "OCL/Contact": "DesignHeight|Cao độ dây tiếp xúc danh định so với mặt ray|mm",
    "OCL/Dropper": "DesignTension|Lực kéo thiết kế của dây treo|kN",
    "OCL/Foundation": "AnchorEmbedment|Chiều sâu bố trí neo thiết kế|mm",
    "OCL/Insulator": "MechanicalLoad|Tải cơ học danh định chuỗi cách điện|kN",
    "OCL/Messenger": "DesignSag|Độ võng thiết kế tại điều kiện chuẩn|mm",
    "OCL/System": "MinimumHeight|Cao độ dây thấp nhất cho phép so với mặt ray|mm;MaximumHeight|Cao độ dây cao nhất cho phép so với mặt ray|mm",
    "SBG/Drain": "Flow|Lưu lượng thoát nước thiết kế|m³/s",
    "SBG/Slope": "SlopeHeight|Chiều cao sườn dốc thiết kế|m",
    "SBG/SubgradeLayer": "RequiredCompaction|Độ chặt yêu cầu của lớp nền|%",
    "STA/Station": "PlatformGap|Khoảng hở ngang thiết kế giữa cửa tàu và ke|mm",
    "TRK/Anchor": "TensileResistance|Khả năng chịu kéo thiết kế của neo|kN",
    "TRK/Pad": "NominalStiffness|Độ cứng tĩnh danh định|kN/mm",
    "TRK/Sleeper": "DesignRailSeatLoad|Tải trọng thiết kế tại vị trí đặt ray|kN",
    "TRK/System": "DesignAxleLoad|Tải trọng trục thiết kế trong phạm vi hệ|kN",
    "TUN/Facility": "MinimumStaticClearance|Tĩnh không nhỏ nhất theo mặt cắt thiết kế|mm",
    "TUN/Lining": "ConcreteClass|Cường độ nén bê tông đặc trưng|MPa",
    "TUN/Portal": "MinimumOpeningWidth|Bề rộng thông thủy cửa hầm thiết kế|mm",
    "TUN/TunnelBolt": "DesignPretension|Lực căng trước thiết kế của bu lông hầm|kN",
}


def merge_research_profiles(research, types, definitions, applicability):
    for row in research:
        domain, label, source = row["Domain"], row["CatalogType"], row["FieldKey"]
        if domain not in DOMAIN_CODES or row["StageKey"] not in ("Design", "Operation"):
            continue
        type_key = DOMAIN_CODES[domain] + "/" + RESEARCH_TYPES.get(domain, {}).get(label, label)
        if type_key not in types:
            raise ValueError(f"Unmatched research type: {domain}/{label}")
        if (type_key, EQUIVALENT.get(source)) in applicability:
            continue
        kind = row["DataType"]
        if kind == "Enum":  # A research field without reviewed choices accepts text.
            kind = "Text"
        key = "Research." + type_key.replace("/", ".") + "." + source
        meaning = row["ValueSourceOrMethod"] + " · " + row["Reference"].split(" | ")[0]
        definitions[key] = (key, row["StageKey"], row["FieldNameVI"], kind, row["Unit"], meaning, 0, "")
        applicability.add((type_key, key))


def extend_profiles(types, definitions, applicability):
    rows = [line.split("|") for line in PROFILES.strip().splitlines()]
    if {row[0] for row in rows} != types or len(rows) != len(types):
        raise ValueError("Bộ thuộc tính và các loại tài sản trong registry không khớp.")

    def add(type_key, key, stage, label, unit="", value_type="Text"):
        definition = (key, stage, label, value_type, unit, DESIGN_SOURCE, 0, "")
        if definitions.setdefault(key, definition) != definition:
            raise ValueError(f"Property key already defined with different meaning: {key}")
        applicability.add((type_key, key))

    def scoped(type_key, marker, index, stage, label):
        label, separator, unit = label.partition(":")
        add(type_key, f"BIM.{type_key.replace('/', '.')}.{marker}{index}", stage, label, unit,
            "Number" if separator or marker == "TS" else "Text")

    for type_key, plan, construct, observe, maintain, upgrade, quantities in rows:
        for index, quantity in enumerate(quantities.split(";"), 1):
            if (type_key, index) in {
                ("TRK/Pad", 1), ("TRK/Fastener", 1), ("SBG/SubgradeLayer", 1),
                ("SBG/Wall", 2), ("TUN/Invert", 1),
            }:
                continue  # Use TS.Mass or TK.Thickness already attached to the type.
            scoped(type_key, "TS", index, "Technical", quantity)
        existing = {key for candidate, key in applicability if candidate == type_key}
        for marker, stage, label in (
            ("QH", "Planning", plan), ("TC", "Construction", construct),
            ("VH", "Operation", observe), ("BT", "Maintenance", maintain),
            ("NC", "Upgrade", upgrade),
        ):
            scoped(type_key, marker, 1, stage, label)
        if not any(definitions[key][1] == "Design" for key in existing):
            applicability.add((type_key, "TK.Drawing"))
            scoped(type_key, "TK", 1, "Design", f"Phương án thiết kế {plan.lower()}")
        for design in DESIGN_QUANTITIES.get(type_key, "").split(";"):
            if design:
                tag, label, unit = design.split("|")
                add(type_key, "BIM." + type_key.replace("/", ".") + "." + tag, "Design", label, unit, "Number")
        if not any(definitions[key][1] == "Technical" for key in existing | {
            key for candidate, key in applicability if candidate == type_key
        }):
            scoped(type_key, "TS", 3, "Technical", "Diện tích phạm vi cấu kiện theo hồ sơ:mm²")
        for key, stage, label, unit, kind in (
            ("Pset.Manufacturer", "Construction", "Nhà sản xuất", "", "Text"),
            ("Pset.ProductSerial", "Construction", "Số sê-ri đã lắp đặt", "", "Text"),
            ("Pset.MaintExpense", "Maintenance", "Chi phí lần bảo trì gần nhất", "VND", "Number"),
            ("Pset.UpgradeResult", "Upgrade", "Kết quả cải tạo đã ghi nhận", "", "Text"),
        ):
            if key == "Pset.ProductSerial" and type_key not in ("OCL/Insulator", "OCL/Mast", "TUN/TunnelAccessory"):
                continue
            if key == "Pset.Manufacturer" and (
                not type_key.startswith("TRK/") or type_key in ("TRK/System", "TRK/TrackSegment", "TRK/Assembly")
            ):
                continue
            if key in ("Pset.MaintExpense", "Pset.UpgradeResult") and type_key.split("/")[1] not in (
                "Facility", "System", "Station", "Section", "Route",
            ):
                continue
            add(type_key, key, stage, label, unit, kind)
