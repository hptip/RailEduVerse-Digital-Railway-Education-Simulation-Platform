"""Vietnamese labels for registered assets. Original source names stay in the inventory."""
import re

LABELS = {
    "BRG/Assembly": "Cụm kết cấu cầu", "BRG/IfcBeam": "Dầm cầu", "BRG/IfcColumn": "Thân trụ cầu",
    "BRG/IfcCovering": "Lớp phủ bảo vệ", "BRG/IfcEarthworksFill": "Khối đắp đầu cầu",
    "BRG/IfcFooting": "Móng cầu", "BRG/IfcPavement": "Lớp mặt cầu", "BRG/IfcPile": "Cọc móng cầu",
    "BRG/IfcPipeSegment": "Đoạn ống thoát nước cầu", "BRG/IfcSlab": "Bản mặt cầu", "BRG/IfcWall": "Tường mố cầu",
    "OCL/Assembly": "Cụm điện tiếp xúc", "OCL/Clamp": "Kẹp dây", "OCL/Contact": "Dây tiếp xúc",
    "OCL/Dropper": "Dây treo", "OCL/Foundation": "Móng và liên kết chân cột",
    "OCL/Insulator": "Bộ phận cách điện", "OCL/Mast": "Cột điện tiếp xúc",
    "OCL/Messenger": "Dây chịu lực", "OCL/OclAccessory": "Phụ kiện điện tiếp xúc",
    "SBG/Assembly": "Cụm kết cấu nền đường", "SBG/CableDuct": "Rãnh cáp", "SBG/Drain": "Cấu kiện thoát nước",
    "SBG/FormationAccessory": "Phụ kiện nền đường", "SBG/Slope": "Mái dốc",
    "SBG/SubgradeLayer": "Lớp nền đường", "SBG/Wall": "Tường chắn",
    "TRK/Anchor": "Chốt neo ray", "TRK/Assembly": "Mô-đun ray", "TRK/BasePlate": "Tấm đế ray",
    "TRK/Bolt": "Bu lông liên kết ray", "TRK/Fastener": "Kẹp ray", "TRK/GuidePlate": "Tấm dẫn hướng ray",
    "TRK/Pad": "Đệm ray", "TRK/Rail": "Thanh ray", "TRK/Slab": "Tấm nền bê tông",
    "TRK/Sleeper": "Tà vẹt bê tông đúc sẵn", "TRK/SteelDetail": "Chi tiết thép liên kết ray",
    "TRK/Support": "Khối đỡ ray", "TRK/TrackSegment": "Phân đoạn đường ray", "TRK/Washer": "Vòng đệm",
    "TUN/Assembly": "Cụm kết cấu hầm", "TUN/Invert": "Bản đáy hầm", "TUN/Lining": "Tấm vỏ hầm",
    "TUN/Portal": "Cấu kiện cửa hầm", "TUN/TunnelAccessory": "Phụ kiện trong hầm",
    "TUN/TunnelBolt": "Bu lông vỏ hầm",
}

SOURCE_LABELS = {
    "Cornices": "Gờ mép cầu", "Girders": "Dầm chủ cầu", "Pier stem": "Thân trụ cầu",
    "Protective coating": "Lớp phủ bảo vệ", "Waterproofing": "Lớp chống thấm",
    "Drainage protection": "Lớp bảo vệ thoát nước", "Transition backfill": "Khối đắp chuyển tiếp đầu cầu",
    "Bearing plinths": "Bệ gối cầu", "Pile cap": "Đài cọc", "Approach slab": "Bản quá độ đầu cầu",
    "Deck with crossbeams": "Bản mặt cầu có dầm ngang", "Wing walls": "Tường cánh mố",
    "Abutment stem": "Thân mố cầu", "WallAnchor": "Neo tường đỡ điện tiếp xúc",
    "CableCover": "Nắp rãnh cáp", "SideDrain": "Rãnh thoát nước bên", "WallDrain": "Thoát nước tường chắn",
    "WallCap": "Mũ tường chắn", "CabinetDoor": "Cửa tủ kỹ thuật hầm", "Walkway": "Lối đi trong hầm",
    "WingR": "Tường cánh phải cửa hầm", "WingL": "Tường cánh trái cửa hầm",
    "PortalApproach": "Cấu kiện vùng tiếp cận cửa hầm",
    "TamDemMong": "Tấm đệm ray mỏng", "KepSKL": "Kẹp ray SKL",
}

KEEP = {"BRG/Facility", "GEN/Route", "GEN/Section", "OCL/System", "RDW/System", "SBG/System", "STA/Station",
        "TRK/System", "TUN/Facility", "TUN/System"}


def vietnamese_name(row):
    kind = row["System"] + "/" + row["Type"]
    source = row["Name"]
    if kind in KEEP:
        if source in ("TR", "TL"):
            return "Đường ray " + ("phải" if source == "TR" else "trái")
        return re.sub(r"^Hầm Forest_0([12])$", r"Hầm số 0\1", source)
    label = LABELS[kind]
    if kind == "TRK/Rail" and source in ("Ray_Left", "Ray_Right"):
        label += " trái" if source == "Ray_Left" else " phải"
    if kind in ("TRK/Assembly", "TRK/TrackSegment"):
        marker = re.search(r"Z021-(?:TR|TL)-S\d+(?:-B\d+)?", source)
        if marker:
            return label + " " + marker.group()
    for token, vietnamese in SOURCE_LABELS.items():
        if token in source:
            label = vietnamese
            break
    if kind == "BRG/Assembly":
        if re.fullmatch(r"S\d+", source):
            return "Nhịp cầu " + source[1:]
        if re.fullmatch(r"[PO]\d+", source):
            return ("Cụm trụ cầu " if source.startswith("P") else "Cụm mố cầu ") + source
    asset_id = row["NewAssetID"]
    qualifier = " · " + row["Zone"].replace("Zone_", "khu ") if row["Zone"] else ""
    return label + qualifier + " · " + asset_id.rsplit("-", 1)[1]
