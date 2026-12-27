r"""產生發布版的手寫字型：寒蟬拙楷體（ChillZhuoKai，SIL OFL 1.1）放大、修字、刪掉用不到的字。

遊戲的手寫字型用在簽名與紙條，原版是只收簡體的馬善政體（毛筆）。以前用佑字 肅（Yuji Syuku，日文毛筆字型）加自己拼的繁體字，
紙條用到沒拼過的字就變成黑體，一張紙條混兩種字型。寒蟬拙楷體是拿佑字 肅的筆觸，用 zi2zi-JiT 把常用的簡繁漢字整套重新生成的，
收齊繁體、粗細一致，2026-12-27 起改用它（使用者選的：放大 15%、不加粗）。這裡做的事：

- 放大 15%：原檔的字身比佑字小，放大後大小和字距接近以前的樣子，行高也設成和以前一樣，紙條的排版不變。
- 修字：生成的字有錯的（FROM_YUJI），改用佑字 肅原本的字。紙條用到的字都逐字看過，遊戲更新多了新字要再看
  （tools/handwritten.py --proof 產生校對圖）。
- 缺的繁體字裡，寫法只差一點的用異體字代替（ALIASES）。
- 只留 Big5 常用字、譯文另外用到的字（EXTRA）與標點英數，拿掉 hinting：原檔 35 MB，大多用不到。
- 破折號拉到整個字寬、刪節號的點平均分布，兩個連用時才不會斷開；驚嘆號、問號、冒號、分號移到字框中間（原檔照大陸的習慣靠左）；
  度數符號縮成自己的寬度。

原檔：https://github.com/Warren2060/ChillZhuoKai/releases/tag/v1.300（ChillZhuoKai_R.ttf；授權是 repo 的 LICENSE）
      https://github.com/google/fonts/tree/main/ofl/yujisyuku（YujiSyuku-Regular.ttf，v3.002）
用法：python tools/make_handwritten_font.py [--src 寒蟬拙楷體] [--yuji 佑字肅] [--license 寒蟬拙楷體的授權檔] [--out 輸出資料夾]
  預設讀 fonts/candidates/ 的 ChillZhuoKai_R-1.300.ttf、YujiSyuku-Regular.ttf、ChillZhuoKai-LICENSE.txt，
  輸出 fonts/handwritten.ttf 與 fonts/handwritten.LICENSE.txt（安裝與打包預設用這兩個檔）。
需要 fonttools（pip install -r requirements.txt）。
"""
from __future__ import annotations

import argparse
from pathlib import Path

from fontTools import subset
from fontTools.pens.boundsPen import BoundsPen
from fontTools.pens.recordingPen import DecomposingRecordingPen
from fontTools.pens.transformPen import TransformPen
from fontTools.pens.ttGlyphPen import TTGlyphPen
from fontTools.ttLib import TTFont

ROOT = Path(__file__).resolve().parents[1]
FAMILY, PS = "Chill ZhuoKai ZhHant", "ChillZhuoKaiZhHant"
VERSION = "1.300; ZhHant 1"
EM = 1000

SCALE = 1.15
SHIFT_Y = -99  # 放大後往下移，漢字的上下緣（-62～785）和佑字（-72～794）對齊，英數的基線回到 0
ASCENT, DESCENT = 1160, -288  # 佑字的行高；遊戲照它排紙條的行距
# 佑字的字身是 928、這套是 791：借來的字先縮成一樣大，再跟著一起放大
YUJI_SCALE, YUJI_SHIFT_Y = 0.852, 92

FROM_YUJI = "此傾末閉已～"  # 此→比、傾少了匕、末→木、閉→閑、已像巳；～ 原檔沒有
ALIASES = dict(zip("內產眾絕脫腳閱贗鏽餵闆睜", "内産衆絶脱脚閲贋銹喂板睁"))
EXTRA = "儆噁孢崽忡捅掮搐朊紓羥菇薈鈦閾飆餬饈饋鱘"  # 譯文用到、不在 Big5 常用字裡的
CENTERED = "！？：；"
DASHES, ELLIPSIS, DEGREE = "—─", "…", "°"


def big5_level1() -> set[str]:
    """Big5 的常用字（第一字面，5401 字）。"""
    out = set()
    for hi in range(0xA4, 0xC7):
        for lo in (*range(0x40, 0x7F), *range(0xA1, 0xFF)):
            if hi == 0xC6 and lo > 0x7E:
                break
            out.add(bytes([hi, lo]).decode("big5"))
    return out


def is_full_width(cp: int) -> bool:
    """排成一個字寬的：漢字、中文標點、全形英數。原檔有些標點的字寬是 800、880，一起改成 1000。"""
    return chr(cp) in DASHES + ELLIPSIS or 0x2E80 <= cp <= 0x9FFF or 0xF900 <= cp <= 0xFAFF or 0xFE30 <= cp <= 0xFE4F or 0xFF00 <= cp <= 0xFFEF


class Font:
    def __init__(self, path: Path):
        self.tt = TTFont(str(path))
        self.cmap = self.tt.getBestCmap()
        self.gs = self.tt.getGlyphSet()

    def contours(self, name: str) -> list[list[tuple[str, tuple]]]:
        """一個字形的輪廓（組合字形先拆開），每個輪廓是一串畫筆指令。"""
        pen = DecomposingRecordingPen(self.gs)
        self.gs[name].draw(pen)
        out, cur = [], []
        for op, args in pen.value:
            cur.append((op, args))
            if op in ("closePath", "endPath"):
                out.append(cur)
                cur = []
        return out

    def bounds(self, contours) -> tuple[float, float, float, float]:
        bp = BoundsPen(self.gs)
        for c in contours:
            for op, args in c:
                getattr(bp, op)(*args)
        return bp.bounds


def draw(parts: list[tuple[list, tuple]]):
    """(一組輪廓, 仿射變換) 組成一個 glyf 字形。"""
    pen = TTGlyphPen(None)
    for contours, t in parts:
        tp = TransformPen(pen, t)
        for c in contours:
            for op, args in c:
                getattr(tp, op)(*args)
    return pen.glyph()


def build(src: Path, yuji: Path) -> TTFont:
    f, y = Font(src), Font(yuji)
    missing = [c for c in ALIASES.values() if ord(c) not in f.cmap] + [c for c in FROM_YUJI if ord(c) not in y.cmap]
    if missing:
        raise SystemExit(f"原檔沒有「{''.join(missing)}」，可能改版了，修字的清單要重看")
    fixed = [c for c in ALIASES if ord(c) in f.cmap]
    if fixed:
        raise SystemExit(f"原檔已經有「{''.join(fixed)}」，從 ALIASES 拿掉")

    han = big5_level1() | set(EXTRA) | set(FROM_YUJI)
    keep = {cp: n for cp, n in f.cmap.items() if chr(cp) in han or not 0x2E80 <= cp <= 0x2FFF and not 0x3040 <= cp <= 0xFAFF}
    lack = [c for c in EXTRA if ord(c) not in f.cmap]
    if lack:
        raise SystemExit(f"原檔沒有 EXTRA 的「{''.join(lack)}」")

    glyphs, widths = {}, {}
    for cp, name in keep.items():
        if name in glyphs:
            continue
        ch, contours, adv = chr(cp), f.contours(name), f.tt["hmtx"][name][0]
        full = is_full_width(cp)
        width = EM if full else round(adv * SCALE)
        dx = EM / 2 - adv / 2 * SCALE if full else 0
        t = (SCALE, 0, 0, SCALE, dx, SHIFT_Y)
        if ch in CENTERED:
            x0, _, x1, _ = f.bounds(contours)
            t = (SCALE, 0, 0, SCALE, EM / 2 - (x0 + x1) / 2 * SCALE, SHIFT_Y)
        elif ch in DASHES:  # 只拉長，粗細照原檔
            x0, y0, x1, y1 = f.bounds(contours)
            sx, mid = (EM + 20) / (x1 - x0), (y0 + y1) / 2
            t = (sx, 0, 0, 1, -10 - x0 * sx, mid * SCALE + SHIFT_Y - mid)
        elif ch == DEGREE:  # 原檔佔一整個字寬，「55°C」中間會空一大塊
            x0, _, x1, _ = f.bounds(contours)
            t, width = (SCALE, 0, 0, SCALE, 40 - x0 * SCALE, SHIFT_Y), round((x1 - x0) * SCALE) + 80
        if ch == ELLIPSIS:
            dots = sorted(contours, key=lambda c: f.bounds([c])[0])
            if len(dots) != 3:
                raise SystemExit(f"「…」預期 3 個點，實際 {len(dots)} 個，原檔可能改了")
            parts = []
            for i, d in enumerate(dots):
                x0, _, x1, _ = f.bounds([d])
                parts.append(([d], (SCALE, 0, 0, SCALE, EM * (2 * i + 1) / 6 - (x0 + x1) / 2 * SCALE, SHIFT_Y)))
            glyphs[name] = draw(parts)
        else:
            glyphs[name] = draw([(contours, t)])
        widths[name] = width

    k = YUJI_SCALE * SCALE
    for ch in FROM_YUJI:
        name = f"uni{ord(ch):04X}.yuji"
        glyphs[name] = draw([(y.contours(y.cmap[ord(ch)]), (k, 0, 0, k, EM / 2 * (1 - k), YUJI_SHIFT_Y * SCALE + SHIFT_Y))])
        widths[name] = EM
        keep[ord(ch)] = name
    for new, old in ALIASES.items():
        keep[ord(new)] = f.cmap[ord(old)]
        if f.cmap[ord(old)] not in glyphs:  # 異體字本身不在要留的字裡
            contours = f.contours(f.cmap[ord(old)])
            glyphs[f.cmap[ord(old)]] = draw([(contours, (SCALE, 0, 0, SCALE, EM / 2 * (1 - SCALE), SHIFT_Y))])
            widths[f.cmap[ord(old)]] = EM
    return write(f.tt, keep, glyphs, widths)


def write(tt: TTFont, cmap: dict[int, str], glyphs: dict, widths: dict) -> TTFont:
    """換掉字形與字寬，刪掉沒用到的字、hinting 與排版特性（TextMeshPro 用不到）。"""
    glyf, hmtx = tt["glyf"], tt["hmtx"]
    tt.setGlyphOrder(tt.getGlyphOrder() + [n for n in glyphs if n not in glyf.glyphs])
    for name, g in glyphs.items():
        glyf[name] = g
        g.recalcBounds(glyf)
        hmtx[name] = (widths[name], getattr(g, "xMin", 0) or 0)
    for t in tt["cmap"].tables:
        if t.isUnicode() and t.format in (4, 12):
            t.cmap = {cp: n for cp, n in cmap.items() if t.format == 12 or cp <= 0xFFFF}
    for tag in ("DSIG", "GDEF", "GPOS", "GSUB", "vhea", "vmtx", "gasp"):
        if tag in tt:
            del tt[tag]
    opt = subset.Options(hinting=False, layout_features=[], name_IDs=["*"], name_languages=["*"], notdef_outline=True, glyph_names=False)
    s = subset.Subsetter(opt)
    s.populate(unicodes=list(cmap))
    s.subset(tt)
    h, o = tt["hhea"], tt["OS/2"]
    h.ascent, h.descent, h.lineGap = ASCENT, DESCENT, 0
    o.usWinAscent, o.usWinDescent, o.sTypoAscender, o.sTypoDescender, o.sTypoLineGap = ASCENT, -DESCENT, ASCENT, DESCENT, 0
    # 原檔開著 USE_TYPO_METRICS：FreeType（Unity 用的）看到就改用 sTypo、不看 hhea，行距會跟著變。佑字沒開，關掉
    o.fsSelection &= ~0x80
    return tt


def rename(tt: TTFont, copyright_: str) -> None:
    """修改版改名，免得和原檔混淆；授權那幾欄照原檔。"""
    keep = {r.nameID: r.toUnicode() for r in tt["name"].names if r.nameID in (0, 9, 13, 14)}
    tt["name"].names = []
    copyright_ = f"{keep.pop(0)} {copyright_}"
    values = {0: copyright_, 1: FAMILY, 2: "Regular", 3: f"{VERSION}; {PS}", 4: FAMILY, 5: f"Version {VERSION}", 6: f"{PS}-Regular",
              10: note(), **keep}
    for i, v in values.items():
        tt["name"].setName(v, i, 3, 1, 0x409)


def note() -> str:
    return (f"Modified from ChillZhuoKai 1.300 for the Probably Stolen Traditional Chinese mod: scaled to {SCALE:.0%}, reduced to common "
            f"Traditional Chinese characters, {len(FROM_YUJI)} glyphs ({FROM_YUJI}) replaced with those of Yuji Syuku, "
            f"{len(ALIASES)} characters ({''.join(ALIASES)}) mapped to variant glyphs, punctuation repositioned, hinting removed.")


def license_text(path: Path) -> tuple[str, str]:
    """(版權聲明, 整份授權檔)：原檔的版權聲明＋修改說明＋生成工具要求的標示＋OFL 全文（都取自原檔附的 LICENSE）。"""
    text = path.read_text(encoding="utf-8-sig")
    head, sep, body = text.partition("-----")
    if not sep or "SIL OPEN FONT LICENSE Version 1.1" not in body:
        raise SystemExit(f"{path} 看起來不是 OFL 授權檔")
    owners = "; ".join(line.strip() for line in head.splitlines() if "©" in line or "Copyright" in line)
    extra = (f"\nThis is a modified version (\"{FAMILY}\"), made for the Probably Stolen Traditional\n"
             "Chinese mod (https://github.com/dbfoxtw/probably-stolen-mods/tree/main/mods/zh-hant).\n"
             f"{note()}\n"
             "The modified version is also licensed under the SIL Open Font License, Version 1.1.\n\n"
             "Original fonts:\n"
             "- ChillZhuoKai by Warren2060 (ChillType): https://github.com/Warren2060/ChillZhuoKai\n"
             "- Yuji Syuku by Kataoka Yuji (The Yuji Project Authors): https://github.com/Kinutafontfactory/Yuji\n\n"
             "ChillZhuoKai was generated with zi2zi-JiT, which requires this notice:\n"
             "Created using zi2zi-JiT artifacts\n"
             "https://github.com/kaonashi-tyc/zi2zi-JiT\n\n\n")
    return owners, head.rstrip() + "\n" + extra + sep + body


def main() -> None:
    c = ROOT / "fonts" / "candidates"
    ap = argparse.ArgumentParser()
    ap.add_argument("--src", type=Path, default=c / "ChillZhuoKai_R-1.300.ttf")
    ap.add_argument("--yuji", type=Path, default=c / "YujiSyuku-Regular.ttf")
    ap.add_argument("--license", type=Path, default=c / "ChillZhuoKai-LICENSE.txt")
    ap.add_argument("--out", type=Path, default=ROOT / "fonts")
    args = ap.parse_args()
    owners, text = license_text(args.license)
    tt = build(args.src, args.yuji)
    rename(tt, owners)
    args.out.mkdir(parents=True, exist_ok=True)
    out = args.out / "handwritten.ttf"
    tt.save(str(out))
    lic = args.out / "handwritten.LICENSE.txt"
    lic.write_text(text, encoding="utf-8", newline="\n")
    print(f"→ {out}（{len(tt.getBestCmap())} 字，{out.stat().st_size / 1e6:.1f} MB）與 {lic.name}")


if __name__ == "__main__":
    main()
