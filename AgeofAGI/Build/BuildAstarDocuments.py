"""Compile the two authored Astar documents into native PaperUI pages.

Run manually after editing story_scripts/files; normal .NET builds deploy the
checked-in Books, localization and texture assets without requiring Python.
Pillow is used only to measure text and render layout previews, never to edit
the generated runtime paper texture.
"""
from __future__ import annotations

import argparse
import html
import json
import math
import re
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont


ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "story_scripts" / "files"
ART = ROOT / "art_src" / "astar_documents"
PREVIEWS = ART / "previews"
BACKGROUND = ROOT / "Textures" / "Paper" / "astar_internal_document_paper.png"
DOCUMENTS = {
    "doctor_transfer_cancelled": "X移交司法审判文件_Astar",
    "doctor_reappointed": "人事变动公告_Astar",
}
BEGIN = "# BEGIN ASTAR INTERNAL DOCUMENTS"
END = "# END ASTAR INTERNAL DOCUMENTS"
SCALE = 4
CONTENT_X, CONTENT_W = 26, 262
CONTENT_TOP, CONTENT_BOTTOM = 49, 355
LINE_HEIGHT = 1.35
FONT = Path("C:/Windows/Fonts/msyh.ttc")
BOLD_FONT = Path("C:/Windows/Fonts/msyhbd.ttc")


def plain(text: str) -> str:
    return html.unescape(re.sub(r"<[^>]+>", "", text))


def rich(text: str) -> str:
    return re.sub(r"\*\*(.+?)\*\*", r"<b>\1</b>", html.escape(text.strip(), quote=False))


def source_units(path: Path) -> list[dict]:
    units = []
    for paragraph in re.split(r"\n\s*\n", path.read_text(encoding="utf-8-sig").strip()):
        for line in paragraph.splitlines():
            line = line.strip()
            if not line:
                continue
            if line == "---":
                units.append({"kind": "rule", "text": ""})
                continue
            heading = re.match(r"^(#{1,6})\s+(.+)$", line)
            if heading:
                kind = "company" if len(heading[1]) == 1 else "section"
                text = rich(heading[2])
            else:
                kind = "bold" if re.fullmatch(r"\*\*.+\*\*", line) else "body"
                text = rich(line)
                if len(units) == 1:
                    kind = "title"
                    title = re.sub(r"^(?:\*\*)?(?:文件名称|文件名|Document title|File name)\s*[：:](?:\*\*)?\s*",
                                   "", line, flags=re.I)
                    text = "<b>" + rich(title) + "</b>"
                elif len(units) < 7 or line.startswith(("**主送", "**抄送", "**To:", "**Cc:")):
                    kind = "metadata"
            units.append({"kind": kind, "text": text})
        if units:
            units[-1]["paragraph_end"] = True
    return units


def font(size: float, bold: bool = False) -> ImageFont.FreeTypeFont:
    return ImageFont.truetype(str(BOLD_FONT if bold else FONT), round(size * SCALE))


def wrap(text: str, size: float, width: float, bold: bool = False) -> list[str]:
    """Measure with extra width reserve for the game's different Noto fonts."""
    text = plain(text)
    measure = font(size, bold)
    limit = (width - 7) * SCALE
    lines = []
    for paragraph in text.split("\n"):
        tokens = re.findall(r"[A-Za-z0-9][A-Za-z0-9_/'’.-]*\s*|.", paragraph)
        current = ""
        for token in tokens:
            if current and measure.getlength(current + token) > limit and token.strip() not in "，。！？；：、）》】”’,.!?;:":
                lines.append(current.rstrip())
                current = token.lstrip()
            else:
                current += token
        lines.append(current.rstrip())
    return lines


def appearance(unit: dict) -> dict:
    kind = unit["kind"]
    size = {"title": 10, "section": 8.5, "metadata": 6.75, "bold": 7.5}.get(kind, 7.5)
    color = "293845" if kind in ("title", "section", "metadata") else "34383A"
    if any(value in plain(unit["text"]) for value in ("审批终止", "已撤回", "Approval terminated", "Withdrawn")):
        color = "913E3B"
    return {"size": size, "style": {"title": "title", "section": "section", "bold": "label"}.get(kind, "body"),
            "color": color, "align": "center" if kind == "title" else "left"}


def text_height(unit: dict) -> float:
    if unit["kind"] == "rule":
        return 6
    look = appearance(unit)
    lines = wrap(unit["text"], look["size"], CONTENT_W, unit["kind"] in ("title", "section", "bold"))
    return math.ceil(len(lines) * look["size"] * LINE_HEIGHT + 2)


def csv_line(key: str, value: str) -> str:
    # Native localization is one physical line per record.
    return key + ',"' + value.replace("\n", r"\n").replace('"', '""') + '"'


def element(key: str, unit: dict, y: float, height: float) -> dict:
    if unit["kind"] == "rule":
        return {"type": "line", "id": key, "x": CONTENT_X, "y": y + 4,
                "x2": CONTENT_X + CONTENT_W, "y2": y + 4, "thickness": 0.55, "color": "A3A6A2"}
    look = appearance(unit)
    return {"type": "text", "id": key, "x": CONTENT_X, "y": y, "w": CONTENT_W, "h": height,
            "loc": key, "style": look["style"], "fontSize": look["size"],
            "align": look["align"], "color": look["color"], "wrap": True}


def compile_document(book_id: str, basename: str, locales: dict[str, dict[str, str]]) -> dict:
    source = {"zh": source_units(SOURCE / (basename + ".txt")),
              "en": source_units(SOURCE / (basename + ".en.md"))}
    zh, en = source["zh"], source["en"]
    if [unit["kind"] for unit in zh] != [unit["kind"] for unit in en]:
        raise ValueError(f"{book_id}: translation paragraph structure differs from the authored source")
    company_key = f"book_{book_id}_company"
    for language in source:
        locales[language][company_key] = source[language][0]["text"]
    document_number = re.search(r"AST-HR-[A-Z0-9-]+", plain(zh[2]["text"]))[0]
    reference_key = f"book_{book_id}_reference"
    for language in source:
        locales[language][reference_key] = document_number
    chrome = []
    for action, x, y, sprite in [
        ("close", 297, 4, "paper_buttons_close3"),
        ("zoom", 277, 4, "paper_buttons_screen_0"),
        ("flip_left", 122, 383, "paper_buttons_l_3"),
        ("flip_right", 177, 383, "paper_buttons3"),
    ]:
        chrome.append({"type": "button", "id": action, "x": x, "y": y, "w": 14, "h": 15,
                       "sprite": "age_of_agi:" + sprite, "action": action})
    chrome.append({"type": "text", "id": "page_indicator", "x": 143, "y": 383, "w": 29, "h": 13,
                   "fontSize": 7.5, "style": "body", "align": "center", "valign": "middle",
                   "color": "293845", "action": "page_indicator", "wrap": False})
    book = {"id": book_id, "title": book_id, "background": "age_of_agi:astar_internal_document_paper",
            "width": 628, "height": 804, "designWidth": 314, "designHeight": 402,
            "posX": 47.5, "posY": 4.5, "chrome": chrome,
            "templates": [{"id": "astar_standard", "elements": [
                {"type": "text", "id": "company", "x": 52, "y": 16, "w": 213, "h": 19,
                 "loc": company_key, "style": "title", "fontSize": 10.5,
                 "color": "293845", "wrap": False},
                {"type": "text", "id": "document_number", "x": CONTENT_X, "y": 362,
                 "w": CONTENT_W, "h": 10, "loc": reference_key,
                 "style": "caption", "fontSize": 6, "color": "697178", "wrap": False}
            ]}], "pages": []}
    heights = [max(text_height(left), text_height(right)) for left, right in zip(zh, en)]
    last_rule = max(i for i, unit in enumerate(zh) if unit["kind"] == "rule")
    page = None
    y = CONTENT_TOP
    for index in range(1, len(zh)):
        unit, translated = zh[index], en[index]
        height = heights[index]
        gap = 5 if unit["kind"] == "section" else 0
        needed = height + gap
        if unit["kind"] in ("section", "bold") and index + 1 < len(zh):
            needed += heights[index + 1] + 3
        # Keep the concluding decision/signature and its grounds on one sheet.
        if index == last_rule:
            needed = sum(heights[index:]) + sum(3 if block.get("paragraph_end") else 1 for block in zh[index:])
        if page is None or y + needed > CONTENT_BOTTOM:
            page = {"name": f"page_{len(book['pages']) + 1}", "template": "astar_standard", "slots": {}, "elements": []}
            book["pages"].append(page)
            y = CONTENT_TOP
        y += gap
        key = f"book_{book_id}_block_{index:02d}"
        page["elements"].append(element(key, unit, y, height))
        if unit["kind"] != "rule":
            locales["zh"][key] = unit["text"]
            locales["en"][key] = translated["text"]
        y += height + (3 if unit.get("paragraph_end") else 1)
    # Source-to-rendered coverage checks are part of this explicit authoring command,
    # not default behavior tests against editable content.
    for language, units in source.items():
        rendered = [locales[language][company_key]]
        rendered += [locales[language][f"book_{book_id}_block_{i:02d}"]
                     for i in range(1, len(units)) if units[i]["kind"] != "rule"]
        if [plain(text) for text in rendered] != [plain(unit["text"]) for unit in units if unit["kind"] != "rule"]:
            raise ValueError(f"{book_id}/{language}: source text was lost")
    for page in book["pages"]:
        for entry in page["elements"]:
            if entry.get("type") == "text" and entry["y"] + entry["h"] > CONTENT_BOTTOM:
                raise ValueError(f"{book_id}: text exceeds page content bounds")
    return book


def draw_text(draw: ImageDraw.ImageDraw, entry: dict, text: str) -> None:
    size = entry.get("fontSize", 8.25)
    lines = wrap(text, size, entry["w"], entry.get("style") in ("title", "section", "label")) if entry.get("wrap", True) else [plain(text)]
    text_font = font(size, entry.get("style") in ("title", "section", "label"))
    y = entry["y"] * SCALE
    for line in lines:
        x = entry["x"] * SCALE
        if entry.get("align") == "center":
            x += (entry["w"] * SCALE - text_font.getlength(line)) / 2
        # Pillow is a layout approximation; TMP draws the individual <b> spans.
        draw.text((x, y), line, font=text_font, fill="#" + entry.get("color", "34383A"), anchor="lt")
        y += size * LINE_HEIGHT * SCALE


def preview(book: dict, language: str, locale: dict[str, str]) -> None:
    PREVIEWS.mkdir(parents=True, exist_ok=True)
    # Remove only this renderer's obsolete numbered proofs after repagination.
    for old_proof in PREVIEWS.glob(f"{book['id']}_{language}_[0-9][0-9].png"):
        if int(old_proof.stem.rsplit("_", 1)[1]) > len(book["pages"]):
            old_proof.unlink()
    for index, page in enumerate(book["pages"]):
        # Render native text/layout over the unmodified asset for authoring QA.
        canvas = Image.new("RGB", (314 * SCALE, 402 * SCALE), "#EEEEEA")
        with Image.open(BACKGROUND) as background:
            resized = background.convert("RGBA").resize(canvas.size, Image.Resampling.LANCZOS)
            canvas.paste(resized, (0, 0), resized)
        draw = ImageDraw.Draw(canvas)
        for entry in book["templates"][0]["elements"] + page["elements"] + book["chrome"]:
            if entry["type"] == "line":
                draw.line((entry["x"] * SCALE, entry["y"] * SCALE,
                           entry["x2"] * SCALE, entry["y2"] * SCALE),
                          fill="#" + entry["color"], width=max(1, round(entry["thickness"] * SCALE)))
            elif entry["type"] == "text":
                text = locale[entry["loc"]] if "loc" in entry else entry.get("text", "")
                if entry.get("action") == "page_indicator":
                    text = f"{index + 1} / {len(book['pages'])}"
                draw_text(draw, entry, text)
        # Navigation positions are shown only as proofing marks, not asset content.
        draw.polygon([(129 * SCALE, 385 * SCALE), (123 * SCALE, 390 * SCALE), (129 * SCALE, 395 * SCALE)], fill="#293845")
        draw.polygon([(179 * SCALE, 385 * SCALE), (185 * SCALE, 390 * SCALE), (179 * SCALE, 395 * SCALE)], fill="#293845")
        canvas.save(PREVIEWS / f"{book['id']}_{language}_{index + 1:02d}.png")
    thumbnails = []
    for index in range(len(book["pages"])):
        with Image.open(PREVIEWS / f"{book['id']}_{language}_{index + 1:02d}.png") as page_image:
            thumbnails.append(page_image.resize((628, 804), Image.Resampling.LANCZOS))
    sheet = Image.new("RGB", (2 * 628, math.ceil(len(thumbnails) / 2) * 804), "#333A40")
    for index, thumbnail in enumerate(thumbnails):
        sheet.paste(thumbnail, ((index % 2) * 628, (index // 2) * 804))
    sheet.save(PREVIEWS / f"{book['id']}_{language}_contact_sheet.png")


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--preview", action="store_true", help="render layout proof PNGs under art_src/astar_documents/previews")
    args = parser.parse_args()
    locales = {"zh": {}, "en": {}}
    books = [compile_document(book_id, basename, locales) for book_id, basename in DOCUMENTS.items()]
    for book in books:
        target = ROOT / "Books" / (book["id"] + ".json")
        target.write_text(json.dumps(book, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
        print(f"{book['id']}: {len(book['pages'])} pages")
    for language, locale in locales.items():
        target = ROOT / "Localization" / "Books" / (language + ".csv")
        existing = target.read_text(encoding="utf-8-sig")
        existing = re.sub(re.escape(BEGIN) + r".*?" + re.escape(END) + r"\n?", "", existing, flags=re.S)
        generated = "\n".join(csv_line(key, value) for key, value in locale.items())
        target.write_text(existing.rstrip() + "\n\n" + BEGIN + "\n" + generated + "\n" + END + "\n", encoding="utf-8")
        # Retire only the two empty placeholder body keys from the NPC fragment.
        npc = ROOT / "Localization" / "Npcs" / (language + ".csv")
        text = npc.read_text(encoding="utf-8-sig")
        text = re.sub(r"(?m)^book_doctor_(?:transfer_cancelled|reappointed)_body,[^\n]*\n?", "", text)
        npc.write_text(text, encoding="utf-8")
        if args.preview:
            for book in books:
                preview(book, language, locale)
    print("Verified complete source coverage and page bounds for both languages.")


if __name__ == "__main__":
    main()
