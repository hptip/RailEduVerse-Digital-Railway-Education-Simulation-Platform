"""Create small import cases from an actual UTTVR Web export, keeping its snapshot."""
import argparse
import re
import shutil
from pathlib import Path
from xml.etree import ElementTree as ET
from zipfile import ZIP_DEFLATED, ZipFile

XML = "http://schemas.openxmlformats.org/spreadsheetml/2006/main"
REL = "http://schemas.openxmlformats.org/officeDocument/2006/relationships"
S = f"{{{XML}}}"
ET.register_namespace("", XML)
ET.register_namespace("r", REL)
PAD = "TS_TRK_PAD"


def column(number):
    letters = ""
    while number:
        number, digit = divmod(number - 1, 26)
        letters = chr(65 + digit) + letters
    return letters


def value(cell):
    return "" if cell is None else "".join(cell.itertext())


def set_cell(row, label, contents):
    address = label + row.get("r")
    element = next((cell for cell in row if cell.get("r") == address), None)
    if element is None:
        element = ET.Element(S + "c", {"r": address})
        order = (len(label), label)
        for i, other in enumerate(row):
            existing = re.match(r"[A-Z]+", other.get("r")).group()
            if (len(existing), existing) > order:
                row.insert(i, element)
                break
        else:
            row.append(element)
    else:
        element[:] = []
    if isinstance(contents, (int, float)):
        element.attrib.pop("t", None)
        ET.SubElement(element, S + "v").text = str(contents)
    else:
        element.set("t", "inlineStr")
        ET.SubElement(ET.SubElement(element, S + "is"), S + "t").text = contents


def edit_assets(sheet, changes, custom=None, invalid_unit=None):
    data = sheet.find(S + "sheetData")
    keys = {value(cell): re.match(r"[A-Z]+", cell.get("r")).group() for cell in data[1]}
    selected = set()
    for row in list(data)[3:]:
        asset_id = value(row.find(f"{S}c[@r='{keys['AssetID']}{row.get('r')}']"))
        if asset_id not in changes:
            data.remove(row)
            continue
        selected.add(asset_id)
        for field, contents in changes[asset_id].items():
            set_cell(row, keys[field], contents)
        if custom:
            label, contents = custom
            new_column = column(len(keys) + 1)
            set_cell(data[2], new_column, label)
            set_cell(row, new_column, contents)
        new_row = str(3 + len(selected))
        row.set("r", new_row)
        for cell in row:
            cell.set("r", re.match(r"[A-Z]+", cell.get("r")).group() + new_row)
    if invalid_unit:
        set_cell(data[2], keys[invalid_unit], "Chiều rộng thiết kế (kg)")
    if selected != changes.keys():
        raise ValueError(f"AssetID absent from workbook: {changes.keys() - selected}")
    autofilter = sheet.find(S + "autoFilter")
    if autofilter is not None:
        autofilter.set("ref", "A3:" + column(len(keys) + bool(custom)) + str(3 + len(selected)))


def add_event(sheet, asset_id):
    data = sheet.find(S + "sheetData")
    data[:] = list(data)[:3]
    row = ET.SubElement(data, S + "row", {"r": "4"})
    for number, contents in enumerate(("",asset_id,"Operation","Kiểm tra thử","2026-12-02",
                                        "Dữ liệu QA để kiểm thử nhập Excel","Thử nghiệm","",""), 1):
        set_cell(row, column(number), contents)


def variant(base, output, edits):
    with ZipFile(base) as source:
        book = ET.fromstring(source.read("xl/workbook.xml"))
        rels = ET.fromstring(source.read("xl/_rels/workbook.xml.rels"))
        types = ET.fromstring(source.read("[Content_Types].xml"))
        links = {node.get("Id"): node for node in rels}
        tabs = book.find(S + "sheets")
        drop = set()
        updated = {}
        active = set(edits) | {"99_Metadata"}
        found = set()
        for tab in list(tabs):
            name = tab.get("name")
            link = links[tab.get(f"{{{REL}}}id")]
            target = link.get("Target")
            path = target.lstrip("/") if target.startswith("/") else "xl/" + target
            if name not in active:
                tabs.remove(tab)
                rels.remove(link)
                drop.add(path)
            else:
                found.add(name)
                if name in edits:
                    sheet = ET.fromstring(source.read(path))
                    edits[name](sheet)
                    updated[path] = ET.tostring(sheet, encoding="utf-8")
        if found != active:
            raise ValueError(f"Workbook is missing {active - found}")
        for element in list(types):
            if element.get("PartName", "").lstrip("/") in drop:
                types.remove(element)
        updated["xl/workbook.xml"] = ET.tostring(book, encoding="utf-8")
        updated["xl/_rels/workbook.xml.rels"] = ET.tostring(rels, encoding="utf-8")
        updated["[Content_Types].xml"] = ET.tostring(types, encoding="utf-8")
        with ZipFile(output, "x", ZIP_DEFLATED) as target:
            for path in source.namelist():
                if path not in drop:
                    target.writestr(path, updated[path] if path in updated else source.read(path))


def pad(number):
    return f"YTHL-D06-TRK-TR-PAD-{number:06}"


def cases():
    def asset(changes, **options):
        return lambda sheet: edit_assets(sheet, changes, **options)

    return {
        "01_Doi_ten.xlsx": {
            PAD: asset({pad(2): {"Identity.DisplayName": "Đệm ray phải — mẫu kiểm chứng"}}),
            "TS_BRG_BEM": asset({"YTHL-D05-BRG-00-BEM-000001": {
                "Identity.DisplayName": "Gờ mép cầu SO 201 — mẫu kiểm chứng"}}),
        },
        "02_Sua_thong_so.xlsx": {PAD: asset({pad(3): {"TK.Width": 152, "TK.Thickness": 10.5}})},
        "03_Them_cot.xlsx": {PAD: asset({pad(4): {}}, custom=("Thiết kế | Dung sai bề dày thử | Số | mm", 0.75))},
        "04_Nhat_ky.xlsx": {"NhatKy": lambda sheet: add_event(sheet, pad(5))},
        "05_Sai_AssetID.xlsx": {PAD: asset({pad(6): {"AssetID": pad(999999)}})},
        "06_Sai_don_vi.xlsx": {PAD: asset({pad(7): {"TK.Width": 152}}, invalid_unit="TK.Width")},
        "07A_Xung_dot_gia_tri_41.xlsx": {PAD: asset({pad(1): {"TK.StiffnessMin": 41}})},
        "07B_Xung_dot_gia_tri_47.xlsx": {PAD: asset({pad(1): {"TK.StiffnessMin": 47}})},
        "08_Xoa_thuoc_tinh.xlsx": {PAD: asset({pad(8): {"TK.Width": ""}})},
    }


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("base", type=Path, help="Workbook downloaded from the target browser profile and origin")
    parser.add_argument("output", type=Path)
    options = parser.parse_args()
    options.output.mkdir(parents=True, exist_ok=False)
    shutil.copyfile(options.base, options.output / "00_Goc.xlsx")
    for filename, edits in cases().items():
        variant(options.base, options.output / filename, edits)


if __name__ == "__main__":
    main()
