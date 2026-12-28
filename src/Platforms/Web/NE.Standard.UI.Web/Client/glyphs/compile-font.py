"""Compiles NEGlyphs.woff2 from the declarative manifest passed on stdin by build.mjs.

Combines 24x24 stroked/filled SVGs (Lucide + framework custom SVGs, optically scaled to 84% of the
960-unit em square so their visual footprint matches retained Material glyphs) with retained static
outlines instantiated from Material Symbols Rounded (wght=600, opsz=20, GRAD=0), and verifies every
compiled SVG TrueType glyph against a direct 48x48 Skia rasterization before saving WOFF2.
"""

import json
import re
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

import skia
from fontTools.fontBuilder import FontBuilder
from fontTools.pens.areaPen import AreaPen
from fontTools.pens.basePen import BasePen
from fontTools.pens.cu2quPen import Cu2QuPen
from fontTools.pens.recordingPen import RecordingPen
from fontTools.pens.reverseContourPen import ReverseContourPen
from fontTools.pens.transformPen import TransformPen
from fontTools.pens.ttGlyphPen import TTGlyphPen
from fontTools.subset import Options as SubsetOptions, Subsetter
from fontTools.svgLib.path import parse_path
from fontTools.ttLib import TTFont
from fontTools.varLib.instancer import instantiateVariableFont

sys.stdout.reconfigure(encoding="utf-8")


class SkiaPen(BasePen):
    def __init__(self, path: skia.Path) -> None:
        super().__init__(None)
        self.path = path

    def _moveTo(self, pt):
        self.path.moveTo(pt[0], pt[1])

    def _lineTo(self, pt):
        self.path.lineTo(pt[0], pt[1])

    def _curveToOne(self, pt1, pt2, pt3):
        self.path.cubicTo(pt1[0], pt1[1], pt2[0], pt2[1], pt3[0], pt3[1])

    def _qCurveToOne(self, pt1, pt2):
        self.path.quadTo(pt1[0], pt1[1], pt2[0], pt2[1])

    def _closePath(self):
        self.path.close()


def parse_points(raw: str) -> list[tuple[float, float]]:
    nums = [float(x) for x in re.findall(r"[-+]?(?:\d+\.?\d*|\.\d+)(?:[eE][-+]?\d+)?", raw)]
    return [(nums[i], nums[i + 1]) for i in range(0, len(nums) - 1, 2)]


def svg_to_skia_outline(svg_text: str, stroke_width: float, svg_scale: float) -> tuple[bytes, skia.Path]:
    root = ET.fromstring(svg_text)
    stroke_paint = skia.Paint(
        Style=skia.Paint.kStroke_Style,
        StrokeWidth=stroke_width,
        StrokeCap=skia.Paint.kRound_Cap,
        StrokeJoin=skia.Paint.kRound_Join,
        StrokeMiter=4.0,
    )
    gt_surf = skia.Surface(48, 48)
    gt_canvas = gt_surf.getCanvas()
    gt_canvas.clear(0)
    gt_canvas.scale(2.0, 2.0)
    if svg_scale != 1.0:
        gt_canvas.translate(12.0 * (1.0 - svg_scale), 12.0 * (1.0 - svg_scale))
        gt_canvas.scale(svg_scale, svg_scale)

    gt_fill_paint = skia.Paint(Color=skia.ColorWHITE, AntiAlias=True, Style=skia.Paint.kFill_Style)
    gt_stroke_paint = skia.Paint(
        Color=skia.ColorWHITE,
        AntiAlias=True,
        Style=skia.Paint.kStroke_Style,
        StrokeWidth=stroke_width,
        StrokeCap=skia.Paint.kRound_Cap,
        StrokeJoin=skia.Paint.kRound_Join,
        StrokeMiter=4.0,
    )

    combined = None

    def walk(elem: ET.Element) -> None:
        nonlocal combined
        tag = elem.tag.split("}")[-1]
        path = None
        if tag == "path":
            d = elem.attrib.get("d", "")
            if d:
                path = skia.Path()
                parse_path(d, SkiaPen(path))
        elif tag == "circle":
            cx, cy, r = float(elem.attrib.get("cx", 0)), float(elem.attrib.get("cy", 0)), float(elem.attrib.get("r", 0))
            path = skia.Path()
            path.addCircle(cx, cy, r)
        elif tag == "ellipse":
            cx, cy = float(elem.attrib.get("cx", 0)), float(elem.attrib.get("cy", 0))
            rx, ry = float(elem.attrib.get("rx", 0)), float(elem.attrib.get("ry", 0))
            path = skia.Path()
            path.addOval(skia.Rect.MakeXYWH(cx - rx, cy - ry, rx * 2, ry * 2))
        elif tag == "rect":
            x, y = float(elem.attrib.get("x", 0)), float(elem.attrib.get("y", 0))
            w, h = float(elem.attrib.get("width", 0)), float(elem.attrib.get("height", 0))
            rx = float(elem.attrib.get("rx", elem.attrib.get("ry", 0)))
            ry = float(elem.attrib.get("ry", rx))
            path = skia.Path()
            if rx > 0 or ry > 0:
                path.addRoundRect(skia.Rect.MakeXYWH(x, y, w, h), rx, ry)
            else:
                path.addRect(skia.Rect.MakeXYWH(x, y, w, h))
        elif tag == "line":
            x1, y1 = float(elem.attrib.get("x1", 0)), float(elem.attrib.get("y1", 0))
            x2, y2 = float(elem.attrib.get("x2", 0)), float(elem.attrib.get("y2", 0))
            path = skia.Path()
            path.moveTo(x1, y1)
            path.lineTo(x2, y2)
        elif tag in ("polyline", "polygon"):
            pts = parse_points(elem.attrib.get("points", ""))
            if pts:
                path = skia.Path()
                path.moveTo(*pts[0])
                for pt in pts[1:]:
                    path.lineTo(*pt)
                if tag == "polygon":
                    path.close()

        if path is not None and not path.isEmpty():
            tf = elem.attrib.get("transform", "")
            if tf:
                m_rot = re.search(r"rotate\(\s*([-+\d.]+)(?:[\s,]+([-+\d.]+)[\s,]+([-+\d.]+))?\s*\)", tf)
                if m_rot:
                    ang = float(m_rot.group(1))
                    cx = float(m_rot.group(2)) if m_rot.group(2) else 0.0
                    cy = float(m_rot.group(3)) if m_rot.group(3) else 0.0
                    mat = skia.Matrix()
                    mat.setRotate(ang, cx, cy)
                    path.transform(mat)

            elem_fill = elem.attrib.get("fill", root.attrib.get("fill", "none"))
            elem_stroke = elem.attrib.get("stroke", root.attrib.get("stroke", "currentColor"))

            parts = []
            if elem_fill != "none":
                gt_canvas.drawPath(path, gt_fill_paint)
                parts.append(path)
            if elem_stroke != "none":
                gt_canvas.drawPath(path, gt_stroke_paint)
                stroked = skia.Path()
                if stroke_paint.getFillPath(path, stroked, None, 40.0):
                    parts.append(stroked)

            for part in parts:
                part_s = skia.Simplify(part) or part
                if combined is None:
                    combined = part_s
                else:
                    res = skia.Op(combined, part_s, skia.PathOp.kUnion_PathOp)
                    if res is not None:
                        combined = res

        for child in elem:
            walk(child)

    walk(root)
    if combined is not None and svg_scale != 1.0:
        mat = skia.Matrix()
        mat.setScale(svg_scale, svg_scale, 12.0, 12.0)
        combined.transform(mat)

    simplified = skia.Simplify(combined) if combined is not None else skia.Path()
    if simplified is None:
        simplified = combined
    return gt_surf.makeImageSnapshot().tobytes(), simplified


def split_skia_contours(path: skia.Path) -> list[skia.Path]:
    contours = []
    cur = None
    it = skia.Path.Iter(path, False)
    while True:
        verb, pts = it.next()
        if verb == skia.Path.kDone_Verb:
            break
        if verb == skia.Path.kMove_Verb:
            if cur is not None and not cur.isEmpty():
                cur.close()
                contours.append(cur)
            cur = skia.Path()
            cur.moveTo(pts[0])
        elif cur is not None:
            if verb == skia.Path.kLine_Verb:
                cur.lineTo(pts[1])
            elif verb == skia.Path.kQuad_Verb:
                cur.quadTo(pts[1], pts[2])
            elif verb == skia.Path.kConic_Verb:
                cur.conicTo(pts[1], pts[2], it.conicWeight())
            elif verb == skia.Path.kCubic_Verb:
                cur.cubicTo(pts[1], pts[2], pts[3])
            elif verb == skia.Path.kClose_Verb:
                cur.close()
                contours.append(cur)
                cur = None
    if cur is not None and not cur.isEmpty():
        cur.close()
        contours.append(cur)
    return contours


def skia_path_to_ttglyph(path: skia.Path):
    contours = split_skia_contours(path)
    sample_pts = []
    for contour in contours:
        it = skia.Path.Iter(contour, False)
        _, pts = it.next()
        sample_pts.append(pts[0])

    tt_pen = TTGlyphPen(None)

    def to_em(pt) -> tuple[int, int]:
        return (round(pt.x() * 40.0), round((24.0 - pt.y()) * 40.0))

    for idx, contour in enumerate(contours):
        p0 = sample_pts[idx]
        depth = sum(1 for j, other in enumerate(contours) if idx != j and other.contains(p0.x(), p0.y()))

        rec = RecordingPen()
        cu2qu = Cu2QuPen(rec, max_err=0.75, reverse_direction=False)
        in_contour = False
        it = skia.Path.Iter(contour, False)
        while True:
            verb, pts = it.next()
            if verb == skia.Path.kDone_Verb:
                break
            if verb == skia.Path.kMove_Verb:
                cu2qu.moveTo(to_em(pts[0]))
                in_contour = True
            elif verb == skia.Path.kLine_Verb:
                cu2qu.lineTo(to_em(pts[1]))
            elif verb == skia.Path.kQuad_Verb:
                cu2qu.qCurveTo(to_em(pts[1]), to_em(pts[2]))
            elif verb == skia.Path.kConic_Verb:
                quads = skia.Path.ConvertConicToQuads(pts[0], pts[1], pts[2], it.conicWeight(), 2)
                for k in range(1, len(quads) - 1, 2):
                    cu2qu.qCurveTo(to_em(quads[k]), to_em(quads[k + 1]))
            elif verb == skia.Path.kCubic_Verb:
                cu2qu.curveTo(to_em(pts[1]), to_em(pts[2]), to_em(pts[3]))
            elif verb == skia.Path.kClose_Verb:
                if in_contour:
                    cu2qu.closePath()
                    in_contour = False
        if in_contour:
            cu2qu.closePath()

        area = AreaPen(None)
        rec.replay(area)
        if abs(area.value) < 1e-3:
            continue
        want_cw = (depth % 2 == 0)
        is_cw = (area.value < 0)
        if is_cw == want_cw:
            rec.replay(tt_pen)
        else:
            rec.replay(ReverseContourPen(tt_pen))

    return tt_pen.glyph()


def verify_glyph_parity(name: str, gt_bytes: bytes, tt_glyph) -> None:
    reconstructed = skia.Path()
    reconstructed.setFillType(skia.PathFillType.kWinding)

    class BackPen(BasePen):
        def _moveTo(self, pt):
            reconstructed.moveTo(pt[0] / 40.0, 24.0 - pt[1] / 40.0)

        def _lineTo(self, pt):
            reconstructed.lineTo(pt[0] / 40.0, 24.0 - pt[1] / 40.0)

        def _qCurveToOne(self, pt1, pt2):
            reconstructed.quadTo(pt1[0] / 40.0, 24.0 - pt1[1] / 40.0, pt2[0] / 40.0, 24.0 - pt2[1] / 40.0)

        def _closePath(self):
            reconstructed.close()

    tt_glyph.draw(BackPen(None), None)

    surf = skia.Surface(48, 48)
    canvas = surf.getCanvas()
    canvas.clear(0)
    canvas.scale(2.0, 2.0)
    canvas.drawPath(reconstructed, skia.Paint(Color=skia.ColorWHITE, AntiAlias=True, Style=skia.Paint.kFill_Style))
    actual = surf.makeImageSnapshot().tobytes()

    diff = sum(1 for i in range(0, len(gt_bytes), 4) if abs(gt_bytes[i] - actual[i]) > 128)
    if diff > 16:
        raise AssertionError(f"SVG->TTGlyph raster mismatch on '{name}': {diff} / 2304 pixels differ")


def load_material_instances(material_woff2: Path, unicodes: set[int]) -> tuple[TTFont, TTFont]:
    def subset_and_pin(fill_value: int) -> TTFont:
        font = TTFont(material_woff2)
        opts = SubsetOptions()
        opts.layout_features = []
        subsetter = Subsetter(options=opts)
        subsetter.populate(unicodes=unicodes)
        subsetter.subset(font)
        return instantiateVariableFont(font, {"wght": 600, "opsz": 20, "GRAD": 0, "FILL": fill_value})

    return subset_and_pin(0), subset_and_pin(1)


def main() -> None:
    manifest = json.loads(sys.stdin.read())
    base_dir = Path(manifest["baseDir"])
    lucide_dir = base_dir / manifest["lucideIconsDir"]
    material_woff2 = base_dir / manifest["materialFont"]
    output_woff2 = base_dir / manifest["output"]

    chrome_heavy = set(manifest["chromeHeavy"])
    custom_svgs = manifest["customSvgs"]
    chrome_sw = float(manifest["chromeStrokeWidth"])
    body_sw = float(manifest["bodyStrokeWidth"])
    svg_scale = float(manifest["svgScale"])
    glyphs = manifest["glyphs"]

    material_cps = {
        int(entry[2].split(":")[1], 16)
        for entry in glyphs
        if entry[2].startswith("material:")
    }
    ms_f0, ms_f1 = load_material_instances(material_woff2, material_cps)

    glyph_order = [".notdef"]
    cmap = {}
    glyf = {".notdef": TTGlyphPen(None).glyph()}
    hmtx = {".notdef": (960, 0)}

    for name, cp, source in glyphs:
        if cp in cmap:
            raise ValueError(f"Duplicate codepoint U+{cp:04X} on '{name}'")
        if not (0xE000 <= cp <= 0xF8FF):
            raise ValueError(f"Codepoint U+{cp:04X} on '{name}' lies outside BMP Private Use Area (U+E000..U+F8FF)")

        gname = "g_" + name.replace("-", "_")
        glyph_order.append(gname)
        cmap[cp] = gname

        if source.startswith("material:"):
            parts = source.split(":")
            src_cp = int(parts[1], 16)
            fill = int(parts[2])
            scale = float(parts[3]) if len(parts) > 3 else 1.0
            font = ms_f1 if fill == 1 else ms_f0
            gs = font.getGlyphSet()
            src_gname = font.getBestCmap()[src_cp]
            tt_pen = TTGlyphPen(None)
            if scale != 1.0:
                offset = 480.0 * (1.0 - scale)
                gs[src_gname].draw(TransformPen(tt_pen, (scale, 0, 0, scale, offset, offset)))
            else:
                gs[src_gname].draw(tt_pen)
            tt_glyph = tt_pen.glyph()
        else:
            if source.startswith("custom:"):
                svg_text = custom_svgs[source]
            elif source.startswith("lucide:"):
                svg_text = (lucide_dir / f"{source.split(':', 1)[1]}.svg").read_text(encoding="utf-8")
            else:
                raise ValueError(f"Unknown glyph source '{source}' for '{name}'")

            sw = chrome_sw if name in chrome_heavy else body_sw
            gt_bytes, skia_outline = svg_to_skia_outline(svg_text, stroke_width=sw, svg_scale=svg_scale)
            tt_glyph = skia_path_to_ttglyph(skia_outline)
            verify_glyph_parity(name, gt_bytes, tt_glyph)

        glyf[gname] = tt_glyph
        tt_glyph.recalcBounds(None)
        lsb = tt_glyph.xMin if tt_glyph.numberOfContours > 0 else 0
        hmtx[gname] = (960, lsb)

    fb = FontBuilder(960, isTTF=True)
    fb.setupGlyphOrder(glyph_order)
    fb.setupCharacterMap(cmap)
    fb.setupGlyf(glyf)
    fb.setupHorizontalMetrics(hmtx)
    fb.setupHorizontalHeader(ascent=1056, descent=-96, lineGap=0)
    fb.setupNameTable({"familyName": "NE Glyphs", "styleName": "Regular"})
    fb.setupOS2(
        version=4,
        sTypoAscender=1056,
        sTypoDescender=-96,
        sTypoLineGap=0,
        usWinAscent=1062,
        usWinDescent=91,
        fsSelection=0xC0,
    )
    fb.setupPost()

    output_woff2.parent.mkdir(parents=True, exist_ok=True)
    fb.font.flavor = "woff2"
    fb.font.save(output_woff2)
    print(f"{output_woff2}: {len(glyphs)} glyphs, {(output_woff2.stat().st_size / 1024):.1f} KB")


if __name__ == "__main__":
    main()
