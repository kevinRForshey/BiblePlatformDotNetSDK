#!/usr/bin/env python3
"""Builds the Bible Platform .NET SDK step-by-step tutorial PDF.

Usage:
    python3 build_tutorial.py                      # writes BiblePlatformSDK-Tutorial.pdf next to this file
    python3 build_tutorial.py --harness DIR        # also writes a C# project that compiles every sample

The --harness project references the SDK projects in this repo, so `dotnet build DIR` proves every
C# sample in the guide still compiles against the current API. Run it after changing the SDK.

Requires: reportlab (pip install reportlab).
"""
from __future__ import annotations

import argparse
import html
import os
import re
import sys
from dataclasses import dataclass, field

from reportlab.lib import colors
from reportlab.lib.enums import TA_LEFT
from reportlab.lib.pagesizes import letter
from reportlab.lib.styles import ParagraphStyle
from reportlab.lib.units import inch
from reportlab.pdfbase import pdfmetrics
from reportlab.pdfbase.ttfonts import TTFont
from reportlab.platypus import (
    BaseDocTemplate, CondPageBreak, Flowable, Frame, KeepTogether, NextPageTemplate, PageBreak,
    PageTemplate, Paragraph, Spacer, Table, TableStyle, XPreformatted,
)
from reportlab.platypus.tableofcontents import TableOfContents

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", ".."))

# ── Fonts ────────────────────────────────────────────────────────────────────────────────────────
FONT_CANDIDATES = {
    "Sans": ["/usr/share/fonts/noto/NotoSans-Regular.ttf"],
    "Sans-Bold": ["/usr/share/fonts/noto/NotoSans-Bold.ttf"],
    "Sans-Italic": ["/usr/share/fonts/noto/NotoSans-Italic.ttf"],
    "Sans-BoldItalic": ["/usr/share/fonts/noto/NotoSans-BoldItalic.ttf"],
    "Sans-Semi": ["/usr/share/fonts/noto/NotoSans-SemiBold.ttf"],
    "Mono": ["/usr/share/fonts/TTF/JetBrainsMono-Regular.ttf", "/usr/share/fonts/TTF/DejaVuSansMono.ttf"],
    "Mono-Bold": ["/usr/share/fonts/TTF/JetBrainsMono-Bold.ttf", "/usr/share/fonts/TTF/DejaVuSansMono-Bold.ttf"],
}
FALLBACK = {"Sans": "Helvetica", "Sans-Bold": "Helvetica-Bold", "Sans-Italic": "Helvetica-Oblique",
            "Sans-BoldItalic": "Helvetica-BoldOblique", "Sans-Semi": "Helvetica-Bold",
            "Mono": "Courier", "Mono-Bold": "Courier-Bold"}
F = {}
for name, paths in FONT_CANDIDATES.items():
    path = next((p for p in paths if os.path.exists(p)), None)
    if path:
        pdfmetrics.registerFont(TTFont(name, path))
        F[name] = name
    else:
        F[name] = FALLBACK[name]
if F["Sans"] == "Sans":
    from reportlab.pdfbase.pdfmetrics import registerFontFamily
    registerFontFamily("Sans", normal="Sans", bold="Sans-Bold", italic="Sans-Italic", boldItalic="Sans-BoldItalic")

# ── Palette ──────────────────────────────────────────────────────────────────────────────────────
INK = colors.HexColor("#1f2328")
MUTED = colors.HexColor("#59636e")
ACCENT = colors.HexColor("#2b5fab")
ACCENT_DARK = colors.HexColor("#1d4280")
ACCENT_SOFT = colors.HexColor("#eaf1fb")
RULE = colors.HexColor("#d8dee6")
CODE_BG = colors.HexColor("#f6f8fa")
CODE_BORDER = colors.HexColor("#dfe4ea")
CALLOUTS = {
    "tip": ("Tip", colors.HexColor("#1a7f37"), colors.HexColor("#eaf6ed")),
    "note": ("Note", ACCENT, ACCENT_SOFT),
    "warn": ("Watch out", colors.HexColor("#9a6700"), colors.HexColor("#fff6dc")),
}
SYN = {"kw": "#8250df", "type": "#0b6e99", "str": "#0a7d33", "com": "#6e7781", "num": "#953800"}

# ── Styles ───────────────────────────────────────────────────────────────────────────────────────
S = {
    "body": ParagraphStyle("body", fontName=F["Sans"], fontSize=10, leading=14.6, textColor=INK, spaceAfter=7),
    "lead": ParagraphStyle("lead", fontName=F["Sans"], fontSize=11.5, leading=17, textColor=INK, spaceAfter=10),
    "h1": ParagraphStyle("h1", fontName=F["Sans-Bold"], fontSize=24, leading=29, textColor=INK, spaceAfter=6),
    "h2": ParagraphStyle("h2", fontName=F["Sans-Bold"], fontSize=14, leading=18, textColor=ACCENT_DARK,
                         spaceBefore=12, spaceAfter=6),
    "step": ParagraphStyle("step", fontName=F["Sans-Bold"], fontSize=11, leading=14.5, textColor=INK),
    "bullet": ParagraphStyle("bullet", fontName=F["Sans"], fontSize=10, leading=14.2, textColor=INK,
                             leftIndent=14, bulletIndent=3, spaceAfter=3),
    "cell": ParagraphStyle("cell", fontName=F["Sans"], fontSize=8.8, leading=11.8, textColor=INK),
    "cellh": ParagraphStyle("cellh", fontName=F["Sans-Bold"], fontSize=8.8, leading=11.8, textColor=colors.white),
    "code": ParagraphStyle("code", fontName=F["Mono"], fontSize=7.6, leading=10.6, textColor=INK),
    "codelabel": ParagraphStyle("codelabel", fontName=F["Sans-Semi"], fontSize=7.5, leading=9, textColor=MUTED),
    "callout": ParagraphStyle("callout", fontName=F["Sans"], fontSize=9.4, leading=13.4, textColor=INK),
    "kicker": ParagraphStyle("kicker", fontName=F["Sans-Bold"], fontSize=9, leading=12, textColor=ACCENT),
    "toc1": ParagraphStyle("toc1", fontName=F["Sans-Bold"], fontSize=10.5, leading=15, textColor=ACCENT_DARK,
                           spaceBefore=8),
    "toc2": ParagraphStyle("toc2", fontName=F["Sans"], fontSize=9.8, leading=14, leftIndent=14, textColor=INK),
}

PAGE_W, PAGE_H = letter
MARGIN_X = 0.85 * inch
CONTENT_W = PAGE_W - 2 * MARGIN_X
CODE_MAX_COLS = 98


# ── Inline markup: `code`, **bold**, *italic* ───────────────────────────────────────────────────
def md(text: str) -> str:
    out, pos = [], 0
    for m in re.finditer(r"`([^`]+)`", text):
        out.append(_emph(html.escape(text[pos:m.start()], quote=False)))
        out.append(f'<font name="{F["Mono"]}" size="8.8" color="#1d4280">{html.escape(m.group(1), quote=False)}</font>')
        pos = m.end()
    out.append(_emph(html.escape(text[pos:], quote=False)))
    return "".join(out)


def _emph(s: str) -> str:
    s = re.sub(r"\*\*(.+?)\*\*", r"<b>\1</b>", s)
    return re.sub(r"(?<![\w*])\*(?!\s)(.+?)(?<!\s)\*(?![\w*])", r"<i>\1</i>", s)


# ── Syntax highlighting ──────────────────────────────────────────────────────────────────────────
CS_KEYWORDS = set("""abstract as async await base bool break case catch class const continue default
delegate do double else enum event false finally for foreach get if in init int interface internal is
let new null object out override params private protected public readonly record required return sealed
set static string struct switch this throw true try typeof using var void when while with yield
""".split())
TOKEN_RE = re.compile(
    r'(?P<com>//[^\n]*)'
    r'|(?P<str>\$?@?"(?:[^"\\\n]|\\.)*")'
    r"|(?P<chr>'(?:[^'\\\n]|\\.)')"
    r'|(?P<num>\b\d+(?:\.\d+)?\b)'
    r'|(?P<word>[A-Za-z_][A-Za-z0-9_]*)'
)
RAZOR_RE = re.compile(r'(?P<com>@\*.*?\*@)|(?P<tag></?[A-Za-z][\w.]*)|(?P<str>"[^"\n]*")|(?P<dir>@[A-Za-z]+)')
BASH_RE = re.compile(r'(?P<com>#[^\n]*)|(?P<str>"[^"\n]*")|(?P<cmd>^\s*(?:dotnet|cd|python3|git)\b)', re.M)
JSON_RE = re.compile(r'(?P<key>"[^"\n]*"(?=\s*:))|(?P<str>"[^"\n]*")|(?P<num>\b\d+(?:\.\d+)?\b)')


def _span(color: str, s: str, bold=False) -> str:
    inner = html.escape(s, quote=False)
    if bold:
        inner = f"<b>{inner}</b>"
    return f'<font color="{color}">{inner}</font>'


def highlight(src: str, lang: str) -> str:
    if lang == "csharp":
        regex = TOKEN_RE
    elif lang == "razor":
        regex = RAZOR_RE
    elif lang == "bash":
        regex = BASH_RE
    elif lang == "json":
        regex = JSON_RE
    else:
        return html.escape(src, quote=False)
    out, pos = [], 0
    for m in regex.finditer(src):
        out.append(html.escape(src[pos:m.start()], quote=False))
        kind, tok = m.lastgroup, m.group(0)
        if kind == "com":
            out.append(_span(SYN["com"], tok))
        elif kind in ("str", "chr"):
            out.append(_span(SYN["str"], tok))
        elif kind == "num":
            out.append(_span(SYN["num"], tok))
        elif kind == "key":
            out.append(_span(SYN["type"], tok))
        elif kind in ("tag", "dir"):
            out.append(_span(SYN["type"] if kind == "tag" else SYN["kw"], tok))
        elif kind == "cmd":
            out.append(_span(SYN["kw"], tok, bold=True))
        elif kind == "word":
            if tok in CS_KEYWORDS:
                out.append(_span(SYN["kw"], tok))
            elif tok[0].isupper():
                out.append(_span(SYN["type"], tok))
            else:
                out.append(html.escape(tok, quote=False))
        pos = m.end()
    out.append(html.escape(src[pos:], quote=False))
    return "".join(out)


# ── Document model ───────────────────────────────────────────────────────────────────────────────
@dataclass
class Snippet:
    src: str
    kind: str          # body | top | none
    where: str         # chapter title, for compile error messages


SNIPPETS: list[Snippet] = []
LONG_LINES: list[str] = []
class Story(list):
    """Story list that keeps a step heading on the same page as the block that follows it."""

    pending = None

    def append(self, f):
        if self.pending is None:
            return super().append(f)
        if isinstance(f, (Spacer, Paragraph)) and not isinstance(f, Heading):
            self.pending.append(f)          # intro text: keep collecting
            return
        head, self.pending = self.pending, None
        if isinstance(f, (Table, KeepTogether)):
            inner = f._content if isinstance(f, KeepTogether) else [f]
            super().append(KeepTogether(head + inner))   # heading + intro + first block
        else:
            super().append(KeepTogether(head))
            super().append(f)


STORY = Story()
_state = {"chapter": "", "step": 0, "chapter_no": 0}


class ChapterMark(Flowable):
    """Zero-size marker that tells the page template which chapter is running (for the header)."""

    def __init__(self, title: str):
        super().__init__()
        self.title = title

    def wrap(self, *_):
        return 0, 0

    def draw(self):
        self.canv._running_chapter = self.title


class Heading(Paragraph):
    def __init__(self, text, style, level, key):
        super().__init__(text, style)
        self.toc_level = level
        self.toc_text = re.sub("<[^>]+>", "", text)
        self.key = key


def part(number: int, title: str, blurb: str):
    STORY.append(NextPageTemplate("part"))
    STORY.append(PageBreak())
    key = f"part{number}"
    STORY.append(Spacer(1, 2.3 * inch))
    STORY.append(Paragraph(f"PART {number}", ParagraphStyle("pk", parent=S["kicker"], fontSize=12, textColor=colors.white)))
    STORY.append(Spacer(1, 6))
    STORY.append(Heading(title, ParagraphStyle("pt", parent=S["h1"], fontSize=32, leading=38, textColor=colors.white),
                         0, key))
    STORY.append(Spacer(1, 10))
    STORY.append(Paragraph(md(blurb), ParagraphStyle("pb", parent=S["lead"], textColor=colors.HexColor("#dbe6f6"))))
    STORY.append(NextPageTemplate("body"))


def chapter(title: str, intro: str, you_will: list[str] | None = None, needs: str | None = None):
    _state["chapter_no"] += 1
    _state["chapter"] = title
    _state["step"] = 0
    n = _state["chapter_no"]
    STORY.append(PageBreak())
    STORY.append(ChapterMark(title))
    STORY.append(Paragraph(f"CHAPTER {n}", S["kicker"]))
    STORY.append(Spacer(1, 2))
    STORY.append(Heading(title, S["h1"], 1, f"ch{n}"))
    STORY.append(HRule(CONTENT_W, ACCENT, 2))
    STORY.append(Spacer(1, 8))
    STORY.append(Paragraph(md(intro), S["lead"]))
    if you_will or needs:
        rows = []
        if you_will:
            rows.append([Paragraph("<b>You will</b>", S["callout"]),
                         [Paragraph(md(x), ParagraphStyle("yw", parent=S["callout"], bulletIndent=0, leftIndent=10),
                                    bulletText="•") for x in you_will]])
        if needs:
            rows.append([Paragraph("<b>You need</b>", S["callout"]), Paragraph(md(needs), S["callout"])])
        t = Table(rows, colWidths=[0.95 * inch, CONTENT_W - 0.95 * inch])
        t.setStyle(TableStyle([
            ("BACKGROUND", (0, 0), (-1, -1), ACCENT_SOFT),
            ("VALIGN", (0, 0), (-1, -1), "TOP"),
            ("LEFTPADDING", (0, 0), (-1, -1), 10), ("RIGHTPADDING", (0, 0), (-1, -1), 10),
            ("TOPPADDING", (0, 0), (-1, -1), 6), ("BOTTOMPADDING", (0, 0), (-1, -1), 6),
            ("LINEBEFORE", (0, 0), (0, -1), 3, ACCENT),
        ]))
        STORY.append(t)
        STORY.append(Spacer(1, 10))


class HRule(Flowable):
    def __init__(self, width, color=RULE, thickness=0.6):
        super().__init__()
        self.width, self.color, self.thickness = width, color, thickness

    def wrap(self, *_):
        return self.width, self.thickness + 2

    def draw(self):
        self.canv.setStrokeColor(self.color)
        self.canv.setLineWidth(self.thickness)
        self.canv.line(0, 1, self.width, 1)


def h2(text: str):
    STORY.append(CondPageBreak(1.3 * inch))
    STORY.pending = [Paragraph(md(text), S["h2"])]


def step(title: str):
    _state["step"] += 1
    n = _state["step"]
    badge = Table([[Paragraph(f"<b>{n}</b>", ParagraphStyle("b", parent=S["step"], textColor=colors.white,
                                                            alignment=1, fontSize=10))]],
                  colWidths=[0.3 * inch], rowHeights=[0.3 * inch])
    badge.setStyle(TableStyle([
        ("BACKGROUND", (0, 0), (-1, -1), ACCENT), ("VALIGN", (0, 0), (-1, -1), "MIDDLE"),
        ("ROUNDEDCORNERS", [4, 4, 4, 4]),
        ("LEFTPADDING", (0, 0), (-1, -1), 0), ("RIGHTPADDING", (0, 0), (-1, -1), 0),
        ("TOPPADDING", (0, 0), (-1, -1), 0), ("BOTTOMPADDING", (0, 0), (-1, -1), 1),
    ]))
    row = Table([[badge, Paragraph(f"Step {n}  ·  {md(title)}", S["step"])]],
                colWidths=[0.42 * inch, CONTENT_W - 0.42 * inch])
    row.setStyle(TableStyle([
        ("VALIGN", (0, 0), (-1, -1), "MIDDLE"),
        ("LEFTPADDING", (0, 0), (-1, -1), 0), ("RIGHTPADDING", (0, 0), (-1, -1), 0),
        ("TOPPADDING", (0, 0), (-1, -1), 0), ("BOTTOMPADDING", (0, 0), (-1, -1), 0),
    ]))
    STORY.append(Spacer(1, 6))
    STORY.pending = [row, Spacer(1, 5)]


def p(text: str):
    STORY.append(Paragraph(md(text), S["body"]))


def bullets(items: list[str], numbered=False):
    for i, item in enumerate(items, 1):
        STORY.append(Paragraph(md(item), S["bullet"], bulletText=f"{i}." if numbered else "•"))
    STORY.append(Spacer(1, 4))


def code(src: str, lang="csharp", kind="body", label: str | None = None):
    src = src.strip("\n")
    for i, line in enumerate(src.splitlines(), 1):
        if len(line) > CODE_MAX_COLS:
            LONG_LINES.append(f"[{_state['chapter']}] {len(line)} cols: {line}")
    if lang == "csharp" and kind != "none":
        SNIPPETS.append(Snippet(src, kind, _state["chapter"]))
    label = label or {"csharp": "C#", "razor": "Razor", "bash": "Terminal", "json": "JSON"}.get(lang, lang)
    body = XPreformatted(highlight(src, lang), S["code"])
    t = Table([[[Paragraph(label.upper(), S["codelabel"]), Spacer(1, 3), body]]], colWidths=[CONTENT_W])
    t.setStyle(TableStyle([
        ("BACKGROUND", (0, 0), (-1, -1), CODE_BG),
        ("BOX", (0, 0), (-1, -1), 0.6, CODE_BORDER),
        ("LINEBEFORE", (0, 0), (0, -1), 2.5, ACCENT),
        ("LEFTPADDING", (0, 0), (-1, -1), 10), ("RIGHTPADDING", (0, 0), (-1, -1), 8),
        ("TOPPADDING", (0, 0), (-1, -1), 5), ("BOTTOMPADDING", (0, 0), (-1, -1), 7),
    ]))
    STORY.append(t)
    STORY.append(Spacer(1, 8))


def callout(kind: str, text: str):
    title, fg, bg = CALLOUTS[kind]
    t = Table([[Paragraph(f'<font color="#{fg.hexval()[2:]}"><b>{title}</b></font>  {md(text)}',
                          S["callout"])]], colWidths=[CONTENT_W])
    t.setStyle(TableStyle([
        ("BACKGROUND", (0, 0), (-1, -1), bg), ("LINEBEFORE", (0, 0), (0, -1), 3, fg),
        ("LEFTPADDING", (0, 0), (-1, -1), 10), ("RIGHTPADDING", (0, 0), (-1, -1), 10),
        ("TOPPADDING", (0, 0), (-1, -1), 6), ("BOTTOMPADDING", (0, 0), (-1, -1), 7),
    ]))
    STORY.append(KeepTogether([t]))
    STORY.append(Spacer(1, 8))


def tip(text):
    callout("tip", text)


def note(text):
    callout("note", text)


def warn(text):
    callout("warn", text)


def table(header: list[str], rows: list[list[str]], widths: list[float]):
    data = [[Paragraph(md(h), S["cellh"]) for h in header]]
    data += [[Paragraph(md(c), S["cell"]) for c in r] for r in rows]
    total = sum(widths)
    t = Table(data, colWidths=[CONTENT_W * w / total for w in widths], repeatRows=1)
    style = [
        ("BACKGROUND", (0, 0), (-1, 0), ACCENT_DARK),
        ("VALIGN", (0, 0), (-1, -1), "TOP"),
        ("LINEBELOW", (0, 1), (-1, -1), 0.5, RULE),
        ("LEFTPADDING", (0, 0), (-1, -1), 6), ("RIGHTPADDING", (0, 0), (-1, -1), 6),
        ("TOPPADDING", (0, 0), (-1, -1), 4), ("BOTTOMPADDING", (0, 0), (-1, -1), 5),
    ]
    for i in range(1, len(data)):
        if i % 2 == 0:
            style.append(("BACKGROUND", (0, i), (-1, i), colors.HexColor("#f7f9fb")))
    t.setStyle(TableStyle(style))
    STORY.append(t)
    STORY.append(Spacer(1, 10))


def checkpoint(text: str):
    """'You now have…' summary at the end of a chapter."""
    t = Table([[Paragraph(f"<b>Checkpoint</b>  {md(text)}", S["callout"])]], colWidths=[CONTENT_W])
    t.setStyle(TableStyle([
        ("BOX", (0, 0), (-1, -1), 0.8, ACCENT),
        ("LEFTPADDING", (0, 0), (-1, -1), 10), ("RIGHTPADDING", (0, 0), (-1, -1), 10),
        ("TOPPADDING", (0, 0), (-1, -1), 6), ("BOTTOMPADDING", (0, 0), (-1, -1), 7),
    ]))
    STORY.append(Spacer(1, 4))
    STORY.append(KeepTogether([t]))


# ═════════════════════════════════════════════════════════════════════════════════════════════════
#  CONTENT
# ═════════════════════════════════════════════════════════════════════════════════════════════════
def content():
    # ── Part 1 ───────────────────────────────────────────────────────────────────────────────────
    part(1, "Getting started", "Set up a project, connect it to the YouVersion Platform, and learn the "
         "handful of patterns every feature in this guide relies on.")

    chapter("How the SDK fits together",
            "The SDK is a set of .NET projects layered on top of each other. You pick the lowest layer "
            "that does what you need. Every tutorial in this guide uses the API clients directly, so you "
            "see exactly what each call does. The higher layers wrap the same calls.")
    table(["Project", "What it gives you", "Use it when"], [
        ["`Platform.API.Models`", "The data types: `Passage`, `Book`, `Video`, `Note`, query objects.",
         "Always, indirectly. Every other layer references it."],
        ["`BiblePlatform.UsfmReferences`", "`Reference`, a parsed Bible reference such as `JHN.3.16-18`.",
         "You build or parse references to passages."],
        ["`Platform.API`", "One client interface per API area (`IBibleClient`, `ISearchClient`, ...), "
         "sign-in (`IBibleOAuthClient`), resilience, rate limiting, caching.",
         "You want every endpoint with full control. This is what the tutorials use."],
        ["`Platform.SDK.Services`", "Friendlier services over the clients: `IPassageService`, "
         "`ISearchService`, `IBibleReaderStateService`, and others.",
         "You're building a UI and want simpler calls, or you're behind the Blazor components."],
        ["`Platform.SDK.Components`", "Drop-in Blazor components: `BibleReader`, `BibleSearch`, pickers, "
         "`BibleAuth`.", "You want a working Bible UI in a Blazor app with a few lines of markup."],
    ], [1.5, 2.6, 2.2])
    h2("Every feature at a glance")
    p("Each row is one chapter in this guide. The *Sign-in* column tells you whether the user must be "
      "signed in (Chapter 17). Everything else only needs your app key.")
    table(["Feature", "Client", "Sign-in", "Chapter"], [
        ["Bible versions", "`IBibleClient`", "No", "5"],
        ["Books, chapters, verses", "`IBibleClient`", "No", "6"],
        ["Passage text", "`IPassageClient`", "No", "7"],
        ["Languages", "`ILanguageClient`", "No", "8"],
        ["Licenses", "`ILicenseClient`", "No", "9"],
        ["Fonts", "`IFontClient`", "No", "10"],
        ["Verse of the Day", "`IVerseOfTheDayClient`", "No", "11"],
        ["Verse images", "`IImageClient`", "No", "12"],
        ["Search", "`ISearchClient`, `ISearchService`", "No", "13"],
        ["Videos", "`IVideoClient`", "No", "14"],
        ["Organizations and playlists", "`IOrganizationClient`", "No", "15"],
        ["Audio Bibles", "`IAudioBibleClient`", "No", "16"],
        ["Sign-in", "`IBibleOAuthClient`", "n/a", "17"],
        ["Highlights", "`IHighlightClient`", "Yes, plus the `highlights` permission", "18"],
        ["Notes", "`INoteClient`", "Yes", "19"],
        ["App info and permissions", "`IAppClient`, `IPermissionClient`", "Permissions only", "20"],
        ["Blazor components", "`Platform.SDK.Components`", "Only for highlighting", "21"],
    ], [2.1, 2.4, 1.9, 0.8])
    tip("The repo has a working example of every feature. `PlatformTestApp` is a Blazor app with one "
        "demo page per feature (`/versions`, `/search`, `/videos`, `/organizations`, `/audio`, `/notes`), "
        "and `PlatformConsoleSample` is a short console program. When a step here is unclear, compare "
        "it with the demo page.")

    # ── Chapter: console setup
    chapter("Set up your project",
            "In this chapter you create a console app, store your app key safely, register the SDK, and "
            "make your first API call. Every later chapter builds on this project.",
            you_will=["Create a .NET console app that references the SDK",
                      "Keep your app key out of source control with User Secrets",
                      "Print the first page of Bible versions"],
            needs="The .NET 10 SDK, a clone of this repository, and an **app key** from the YouVersion "
                  "Platform developer portal.")
    step("Create the project")
    p("Create the app next to your clone of the SDK repo, so the relative paths below work as written.")
    code("""
dotnet new console -n MyBibleApp
cd MyBibleApp
""", "bash")
    step("Reference the SDK projects")
    p("The SDK isn't published to NuGet, so you reference the projects directly. `Platform.API` brings "
      "in the models and the reference parser with it.")
    code("""
dotnet add reference ../BiblePlatformDotNetSDK/Platform.API/Platform.API.csproj
dotnet add package Microsoft.Extensions.Hosting
""", "bash")
    step("Store your app key with User Secrets")
    p("User Secrets keeps the key in your user profile, outside the project folder, so it can't be "
      "committed by accident. The SDK reads it from the `BibleApi` configuration section.")
    code("""
dotnet user-secrets init
dotnet user-secrets set "BibleApi:AppKey" "YOUR_APP_KEY"
""", "bash")
    warn("Never put a real key in `appsettings.json` or commit it. In production, use environment "
         "variables (`BibleApi__AppKey`) or a secret manager such as Azure Key Vault.")
    step("Register the API clients")
    p("Replace the contents of `Program.cs`. `AddBibleApiClients` registers every client interface with "
      "dependency injection, binds `BibleApi` from configuration, and adds retries and rate limiting.")
    code("""
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Platform.API.Clients;
using Platform.API.Extensions;
using Platform.API.Models;

var builder = Host.CreateApplicationBuilder(args);
builder.Configuration.AddUserSecrets<Program>();
builder.Services.AddBibleApiClients(builder.Configuration);

using var host = builder.Build();
var bibleClient = host.Services.GetRequiredService<IBibleClient>();
""", label="Program.cs")
    step("Make your first call")
    p("Add these lines to the end of `Program.cs`, then run `dotnet run`.")
    code("""
PagedResult<BibleVersionSummary> versions = await bibleClient.GetVersionsAsync("en");

foreach (var version in versions.Data)
    Console.WriteLine($"{version.Id,-6} {version.Abbreviation,-8} {version.Title}");
""", label="Program.cs (continued)")
    p("You should see a list of English Bible versions with their numeric ids. Note one of those ids: "
      "later chapters use it as `versionId`. The samples use `3034` as an example.")
    callout("warn", "If you get `OptionsValidationException ... 'AppKey' ... required`, the key wasn't "
            "found. Run `dotnet user-secrets list` in the project folder to check it's set. A "
            "`BibleApiException` with status 401 and \"Invalid ApiKey\" means the key was found but "
            "the platform rejected it.")
    h2("How the rest of this guide shows code")
    p("To keep the samples short, later chapters assume you already have the client you need, as "
      "`bibleClient` is here. Get any client the same way:")
    code("""
var passageClient = host.Services.GetRequiredService<IPassageClient>();
var searchClient = host.Services.GetRequiredService<ISearchClient>();
""")
    checkpoint("You have a console app that talks to the platform. Every client in this guide is now "
               "one `GetRequiredService` call away.")

    # ── Chapter: ASP.NET Core / Blazor setup
    chapter("Set up an ASP.NET Core or Blazor app",
            "Web apps register the SDK the same way, in `Program.cs`. Then you inject clients into "
            "endpoints, controllers, or Razor components instead of resolving them by hand.",
            you_will=["Register the SDK in a web app", "Inject a client into a minimal API endpoint and a Razor component"])
    step("Add the project references")
    p("Reference `Platform.API`. If you'll use the Blazor components, reference `Platform.SDK.Components` "
      "too; it brings in `Platform.SDK.Services`.")
    code("""
SDK=../BiblePlatformDotNetSDK
dotnet add reference $SDK/Platform.API/Platform.API.csproj
dotnet add reference $SDK/Platform.SDK.Components/Platform.SDK.Components.csproj
dotnet user-secrets init
dotnet user-secrets set "BibleApi:AppKey" "YOUR_APP_KEY"
""", "bash")
    step("Register the SDK")
    p("Web apps load User Secrets automatically in Development, so you only need the registration call.")
    code("""
builder.Services.AddBibleApiClients(builder.Configuration);
""", label="Program.cs")
    p("Every other setting has a sensible default. To change one, add it to `appsettings.json`:")
    code("""
{
  "BibleApi": {
    "BaseAddress": "https://api.youversion.com",
    "Timeout": "00:00:30",
    "OutboundRequestsPerSecond": 10,
    "OutboundBurstSize": 20,
    "OutboundQueueLimit": 100
  }
}
""", "json", label="appsettings.json")
    step("Inject a client")
    p("In a minimal API endpoint, ask for the client as a parameter:")
    code("""
app.MapGet("/verse/{id}", async (string id, IPassageClient passages) =>
{
    var passage = await passages.GetPassageAsync(3034, Reference.FromString(id));
    return Results.Ok(new { passage.Reference, passage.Content });
});
""")
    p("In a Razor component, use `@inject`:")
    code("""
@inject IPassageClient Passages

<p>@_text</p>

@code {
    private string? _text;

    protected override async Task OnInitializedAsync()
    {
        var passage = await Passages.GetPassageAsync(3034, Reference.FromString("JHN.3.16"));
        _text = passage.Content;
    }
}
""", "razor", label="Verse.razor")
    note("Clients are safe to inject anywhere. They're registered through `IHttpClientFactory`, so you "
         "never create or dispose an `HttpClient` yourself.")
    checkpoint("Your web app can call the platform. Chapter 21 shows the Blazor components, which need "
               "one more line: `builder.Services.AddBibleComponents();`.")

    # ── Chapter: patterns
    chapter("Patterns you'll use everywhere",
            "A few rules apply to every client. Learn them once here, and the feature chapters stay short.",
            you_will=["Page through list results", "Handle errors from the platform",
                      "Cancel requests", "Turn on caching and tune rate limits"])
    h2("Paging through lists")
    p("List endpoints return a `PagedResult<T>`. `Data` holds this page's items. `NextPageToken` is the "
      "token for the next page, or `null` on the last page. Pass the token back to get the next page:")
    code("""
var all = new List<BibleVersionSummary>();
string? token = null;
do
{
    var page = await bibleClient.GetVersionsAsync("en", pageToken: token, pageSize: 50);
    all.AddRange(page.Data);
    token = page.NextPageToken;
}
while (token is not null);
""")
    note("A page can be empty while `NextPageToken` is still set, for example when the platform "
         "filters out content your app isn't licensed for. Keep going until the token is `null`.")
    h2("Query objects")
    p("Endpoints with many filters also accept a *query object*, so you only set what you need. "
      "`BibleVersionsQuery`, `OrganizationsQuery`, `OrganizationPlaylistsQuery`, `AudioBiblesQuery`, "
      "and `NotesQuery` all follow this shape:")
    code("""
var filtered = await bibleClient.GetVersionsAsync(new BibleVersionsQuery
{
    LanguageRanges = ["en", "es"],
    PageSize = 25,
});
""")
    h2("Handling errors")
    p("Every client reports problems the same way:")
    table(["Exception", "What it means", "What to do"], [
        ["`ArgumentException`", "The SDK rejected your input *before* sending, such as an empty id or a "
         "page size of 0.", "Fix the call. This is a bug in your code, not a platform problem."],
        ["`BibleApiException`", "The platform returned an error status. `StatusCode` and `ResponseBody` "
         "say why.", "401: bad app key or not signed in. 403: missing permission. 404: no such item."],
        ["`BibleEmptyResponseException`", "The call succeeded but returned no usable body for a single item. "
         "Derives from `BibleApiException`.", "Usually transient. Safe to retry. Catch it *before* "
         "`BibleApiException`."],
    ], [1.8, 2.6, 2.4])
    code("""
using Platform.API.Exceptions;

try
{
    var passage = await passageClient.GetPassageAsync(3034, Reference.FromString("JHN.3.16"));
    Console.WriteLine(passage.Content);
}
catch (BibleEmptyResponseException)
{
    Console.WriteLine("The platform returned nothing. Try again.");
}
catch (BibleApiException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
{
    Console.WriteLine("That passage isn't in this version.");
}
""")
    tip("A list endpoint with no matches returns an **empty page**, not an exception. Check "
        "`page.Data.Count` instead of catching.")
    h2("Cancelling requests")
    p("Every method takes an optional `CancellationToken` as its last parameter. Pass one from your "
      "request or component so abandoned work stops:")
    code("""
using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
var books = await bibleClient.GetBooksAsync(3034, cts.Token);
""")
    h2("Caching")
    p("Versions, books, and passages rarely change. `AddBibleCaching` keeps them in memory (and in "
      "Redis, if you give it a connection string). Call it after `AddBibleApiClients`:")
    code("""
builder.Services.AddBibleApiClients(builder.Configuration);
builder.Services.AddBibleCaching(options =>
{
    options.PassageTtl = TimeSpan.FromDays(7);
    options.VersionsTtl = TimeSpan.FromHours(24);
    // options.RedisConnectionString = "localhost:6379";   // optional second tier
});
""")
    h2("Rate limiting")
    p("The SDK limits how fast your app sends requests, so a burst of traffic waits in a queue instead "
      "of tripping the platform's limits. Tune it with three `BibleApi` settings: "
      "`OutboundRequestsPerSecond` (the steady rate), `OutboundBurstSize` (how many can go at once), "
      "and `OutboundQueueLimit` (how many can wait). If the platform returns 429, lower the rate. If "
      "you see local throttling errors, raise the burst or queue size.")
    checkpoint("You know how to page, handle errors, cancel, and cache. The feature chapters use these "
               "without explaining them again.")

    # ── Part 2 ───────────────────────────────────────────────────────────────────────────────────
    part(2, "Reading Bible content", "Find Bible versions, walk their books and chapters, fetch "
         "passage text, and look up the languages, licenses, and fonts that go with them.")

    chapter("Bible versions",
            "A *version* is one translation, such as a specific English or Spanish Bible. Almost every "
            "other call needs a version id, so this is where most apps start.",
            you_will=["List versions for one or more languages", "Fetch a version's details",
                      "Get every version in one call"],
            needs="`IBibleClient`.")
    step("List versions in a language")
    p("Pass a language range such as `en` or `es`. The result is one page of version summaries.")
    code("""
var page = await bibleClient.GetVersionsAsync("en", pageSize: 20);

foreach (var v in page.Data)
    Console.WriteLine($"{v.Id,-6} {v.LocalizedAbbreviation,-8} {v.LocalizedTitle}");
""")
    step("Filter with a query object")
    p("To search several languages at once, or only versions under a particular license, use "
      "`BibleVersionsQuery`. `AllAvailable = true` includes versions your app isn't licensed for, "
      "which is useful for an \"all translations\" screen.")
    code("""
var filtered = await bibleClient.GetVersionsAsync(new BibleVersionsQuery
{
    LanguageRanges = ["en", "es", "fr"],
    AllAvailable = false,
    PageSize = 50,
});
""")
    step("Get every version in one response")
    p("`ReturnAll = true` skips paging. The platform requires you to name one to three `Fields` to "
      "keep the response small. Fields you don't request come back empty.")
    code("""
var everything = await bibleClient.GetVersionsAsync(new BibleVersionsQuery
{
    LanguageRanges = ["en"],
    Fields = ["id", "abbreviation", "title"],
    ReturnAll = true,
});
Console.WriteLine($"{everything.Data.Count} English versions");
""")
    warn("`ReturnAll` can't be combined with `PageSize` or `PageToken`. The SDK throws "
         "`ArgumentException` if you try.")
    step("Show a version's details")
    p("`GetVersionAsync` returns everything about one version, including the copyright text you "
      "must show next to its content and the list of books it contains.")
    code("""
BibleVersion version = await bibleClient.GetVersionAsync(3034);

Console.WriteLine(version.Title);
Console.WriteLine(version.Copyright);
Console.WriteLine($"Contains {version.Books.Count} books");
""")
    checkpoint("You can find a version and its id. Keep a `versionId` around for the next chapters.")

    chapter("Books, chapters, and verses",
            "Once you have a version, you can walk its structure: books, then chapters, then verses. "
            "This is how you build a book and chapter picker.",
            you_will=["List a version's books", "List a book's chapters", "Get each verse of a chapter",
                      "Load the whole structure in one call"],
            needs="`IBibleClient` and a `versionId` from Chapter 5.")
    step("List the books")
    p("Each `Book` has a USFM id (`GEN`, `JHN`, ...), a readable name, and its chapter count.")
    code("""
IReadOnlyList<Book> books = await bibleClient.GetBooksAsync(versionId);

foreach (var book in books)
    Console.WriteLine($"{book.Usfm,-4} {book.Human} ({book.ChapterCount} chapters)");
""")
    step("List a book's chapters")
    code("""
var chapters = await bibleClient.GetChaptersAsync(versionId, "JHN");

foreach (var chapter in chapters)
    Console.WriteLine($"{chapter.Human}: {chapter.VerseCount} verses");
""")
    step("Get the verses of one chapter")
    p("Each `Verse` carries its USFM id (`JHN.3.16`), a readable reference, and its plain text.")
    code("""
var verses = await bibleClient.GetVersesAsync(versionId, "JHN", 3);

foreach (var verse in verses.Take(3))
    Console.WriteLine($"{verse.Human}  {verse.Text}");
""")
    step("Or load everything in one call")
    p("`GetIndexAsync` returns every book, chapter, and verse number in a single response. Use it to "
      "build navigation without one request per book.")
    code("""
BibleIndex index = await bibleClient.GetIndexAsync(versionId);

var john = index.Books.Single(b => b.Usfm == "JHN");
Console.WriteLine($"{john.Title}: {john.Chapters.Count} chapters, text is {index.TextDirection}");
""")
    tip("Turn on caching (Chapter 4). Book and chapter lists almost never change, and pickers request "
        "them often.")
    checkpoint("You can drive a book, chapter, and verse picker.")

    chapter("Passages and references",
            "A *passage* is the formatted text of a reference, such as one verse, a range, or a whole "
            "chapter, in a particular version. You describe what you want with a `Reference`.",
            you_will=["Build references from strings and from parts", "Fetch passage text as plain "
                      "text or HTML", "Choose headings and footnotes"],
            needs="`IPassageClient`, a `versionId`, and `using BiblePlatform.UsfmReferences;`.")
    step("Build a reference")
    p("References use USFM: the book id, a dot, the chapter, a dot, the verse. Ranges use `-`, and "
      "separate pieces are joined with `+`.")
    code("""
var verse = Reference.FromString("JHN.3.16");
var range = Reference.FromString("JHN.3.16-18");
var chapter = Reference.FromString("PSA.23");
var pieces = Reference.FromString("GEN.1.1-3+GEN.1.5");

// From user input: TryFromString returns false instead of throwing.
if (!Reference.TryFromString("not a reference", out var parsed))
    Console.WriteLine("That isn't a valid reference.");
""")
    step("Fetch the passage")
    p("The result's `Reference` is the readable form (\"John 3:16\"), and `Content` is the text.")
    code("""
var john316 = Reference.FromString("JHN.3.16");
Passage passage = await passageClient.GetPassageAsync(versionId, john316);

Console.WriteLine(passage.Reference);   // John 3:16
Console.WriteLine(passage.Content);
""")
    step("Pick a format")
    p("By default you get plain text. Ask for HTML to keep the version's paragraphs, poetry indents, and "
      "verse numbers, and choose whether to include section headings and footnotes.")
    code("""
var options = new PassageRequestOptions
{
    Format = PassageFormat.Html,
    IncludeHeadings = true,
    IncludeNotes = false,
};
var psalm = await passageClient.GetPassageAsync(versionId, chapter, options);
""")
    warn("HTML content comes from the platform. Sanitize it before you render it as raw markup in a web "
         "page.")
    note("Show the version's copyright (`BibleVersion.Copyright`, Chapter 5) wherever you display its text.")
    checkpoint("You can turn any reference into text. That's the core of a Bible reader.")

    chapter("Languages",
            "Languages describe what the platform supports: names, scripts, text direction, and the "
            "default Bible for each. Use them to build a language picker before a version picker.",
            you_will=["List languages that have Bibles", "Look up one language's details"],
            needs="`ILanguageClient`.")
    step("List languages that have Bibles")
    p("`biblesAvailable: true` hides languages with no Bible yet. `country` narrows the list to "
      "languages spoken in one country (an ISO code such as `\"KE\"`).")
    code("""
var languages = await languageClient.GetLanguagesAsync(pageSize: 25, biblesAvailable: true);

foreach (var language in languages.Data)
    Console.WriteLine($"{language.Id,-8} {language.LocalizedName}");
""")
    step("Look up one language")
    p("Ids are BCP 47 tags such as `en` or `sr-Latn`. `acceptLanguage` controls the language the names "
      "are written in.")
    code("""
var serbian = await languageClient.GetLanguageAsync("sr-Latn", acceptLanguage: "en");

Console.WriteLine($"{serbian.LocalizedName}, written {serbian.TextDirection}");
Console.WriteLine($"Default Bible: {serbian.DefaultBibleId}");
""")
    tip("Use `TextDirection` (`ltr` or `rtl`) to set the `dir` attribute on the element that shows "
        "passage text.")
    checkpoint("You can show a language picker that leads into the version list.")

    chapter("Licenses",
            "Licenses record which versions your app may show and under what terms. Check them when you "
            "need to explain why a version is or isn't available.",
            you_will=["List the licenses that cover a version"], needs="`ILicenseClient` and a `versionId`.")
    step("List a version's licenses")
    code("""
var licenses = await licenseClient.GetLicensesAsync(versionId);

foreach (var license in licenses)
    Console.WriteLine($"{license.Name} (v{license.Version})");
""")
    step("Filter the list")
    p("`allAvailable: true` includes licenses your app hasn't agreed to. `contentType` limits the list "
      "to one kind of content, such as `\"bible\"`.")
    code("""
var bibleLicenses = await licenseClient.GetLicensesAsync(
    versionId, allAvailable: true, contentType: "bible");
""")
    checkpoint("You can see which licenses cover a version and whether your app agreed to them.")

    chapter("Fonts",
            "The platform hosts fonts suited to its Bible languages. You can list them and get a ready-made "
            "CSS stylesheet for any of them.",
            you_will=["List the available fonts", "Get the stylesheet for one font"], needs="`IFontClient`.")
    step("List fonts")
    code("""
var fonts = await fontClient.GetFontsAsync();

foreach (var f in fonts)
    Console.WriteLine($"{f.Id,-5} {f.Family}");
""")
    step("Get a font's stylesheet")
    p("`GetStylesheetAsync` returns raw CSS with the `@font-face` rules. Serve it from your app, or "
      "inline it in a `<style>` element.")
    code("""
var font = fonts.First();
string css = await fontClient.GetStylesheetAsync(font.Id);
""")
    checkpoint("You can load a font that matches the script of the passage you're showing.")

    # ── Part 3 ───────────────────────────────────────────────────────────────────────────────────
    part(3, "Discovery and media", "Verse of the Day, verse art, search, videos, organizations, and "
         "audio Bibles, the features that help people find something to read, watch, or hear.")

    chapter("Verse of the Day",
            "The platform publishes a verse for every day of the year. Each entry is a passage id and, "
            "often, an image to go with it.",
            you_will=["Get today's verse and its text", "Load the whole year's calendar"],
            needs="`IVerseOfTheDayClient`, `IPassageClient`, and optionally `IImageClient`.")
    step("Get today's entry")
    p("The day is the day of the year, from 1 to 366.")
    code("""
VerseOfTheDay today = await votdClient.GetVerseOfTheDayAsync(DateTime.UtcNow.DayOfYear);
Console.WriteLine(today.PassageId);   // for example, PHP.4.13
""")
    step("Fetch its text")
    p("The entry has the passage id, not the text. Fetch the text in the user's version:")
    code("""
var reference = Reference.FromString(today.PassageId);
var passage = await passageClient.GetPassageAsync(versionId, reference);
Console.WriteLine($"{passage.Reference}: {passage.Content}");
""")
    step("Show its image")
    p("When `ImageId` is set, look up the image (Chapter 12 explains images):")
    code("""
if (today.ImageId is not null)
{
    var image = await imageClient.GetImageAsync(today.ImageId);
    Console.WriteLine($"{image.ImageUrl}  ({image.Attribution})");
}
""")
    step("Load the whole calendar")
    p("To show upcoming verses, or to cache the year, fetch the full calendar once:")
    code("""
var year = await votdClient.GetVerseOfTheDaysAsync(languageRanges: ["en"]);
var tomorrow = year.Single(d => d.Day == DateTime.UtcNow.AddDays(1).DayOfYear);
""")
    checkpoint("You can put a daily verse, with its picture, on a home screen.")

    chapter("Verse images",
            "Verse images are designed artwork with a verse on them. You can find images for a passage "
            "or look one up by id.",
            you_will=["Find images for a passage", "Show an image with its attribution"],
            needs="`IImageClient`.")
    step("Find images for a passage")
    code("""
var images = await imageClient.GetImagesAsync(
    passageId: "JHN.3.16", languageRanges: ["en"], pageSize: 6);

foreach (var image in images.Data)
    Console.WriteLine($"{image.Width}x{image.Height}  {image.ImageUrl}");
""")
    step("Show one with its attribution")
    p("Each image has an `Attribution` (who made it). Show it near the image. `AspectRatio` lets "
      "you reserve the right space before it loads.")
    code("""
@foreach (var image in _images)
{
    <figure>
        <img src="@image.ImageUrl" alt="Verse art for @image.PassageId"
             style="aspect-ratio: @image.AspectRatio" />
        <figcaption>@image.Attribution</figcaption>
    </figure>
}
""", "razor")
    tip("To search images by words rather than by passage, use `ISearchClient.SearchImagesAsync` "
        "(Chapter 13).")
    checkpoint("You can put shareable verse art next to the text.")

    chapter("Search",
            "Search finds verses, topics, images, and videos from free text. It also offers "
            "suggestions as people type, and corrections when they misspell.",
            you_will=["Show suggestions as the user types", "Search verses and show their text",
                      "Search everything at once", "Search topics, images, and videos"],
            needs="`ISearchClient`. Step 3 also uses `ISearchService` from `Platform.SDK.Services`.")
    note("Queries can be at most 100 characters. Longer queries throw `ArgumentException` before "
         "anything is sent, so cap your text box at 100.")
    step("Suggest searches as the user types")
    p("With text, you get completions. With no text and `trending: true`, you get popular searches, "
      "which suit an empty search box.")
    code("""
var completions = await searchClient.GetSearchQueriesAsync(["en"], query: "lov");
var trending = await searchClient.GetSearchQueriesAsync(["en"], trending: true);

foreach (var suggestion in completions)
    Console.WriteLine(suggestion.Text);
""")
    tip("Wait until typing pauses (around 300 ms) before you request suggestions, and cancel the "
        "previous request when a new one starts.")
    step("Search verses")
    p("Verse search returns *references* only, plus spelling help. `DidYouMean` lists corrections "
      "the user can pick. `SearchInsteadFor` is set when the platform already corrected the query.")
    code("""
var result = await searchClient.SearchVersesAsync("love one another", versionId, pageSize: 10);

if (result.SearchInsteadFor is not null)
    Console.WriteLine($"Showing results for {result.SearchInsteadFor}");
foreach (var hit in result.Verses)
    Console.WriteLine(hit.Reference);       // for example, JHN.13.34
""")
    p("To show each verse's text, fetch the passages. Limit how many run at once so a page of 10 "
      "results doesn't send 10 requests at the same moment:")
    code("""
using var gate = new SemaphoreSlim(4);
var texts = await Task.WhenAll(result.Verses.Select(async hit =>
{
    await gate.WaitAsync();
    try
    {
        var reference = Reference.FromString(hit.Reference);
        return await passageClient.GetPassageAsync(versionId, reference);
    }
    finally { gate.Release(); }
}));
""")
    step("Or let ISearchService do the work")
    p("`ISearchService` (in `Platform.SDK.Services`) does Step 2 for you. It parses each reference, "
      "fetches the text four at a time, and keeps going if one verse fails. Each hit has the id, a "
      "typed `Reference`, and the `Passage` (or `null` if that verse couldn't be loaded).")
    code("""
VerseSearchPage page = await searchService.SearchVersesAsync("love", versionId, pageSize: 10);

foreach (VerseSearchHit hit in page.Verses)
    Console.WriteLine($"{hit.Passage?.Reference ?? hit.PassageId}: {hit.Passage?.Content}");

if (page.NextPageToken is not null)
{
    var next = await searchService.SearchVersesAsync("love", versionId, page.NextPageToken, 10);
}
""")
    p("Register it with `builder.Services.AddScoped<ISearchService, SearchService>();`. "
      "`AddBibleComponents()` (Chapter 21) registers it for you.")
    step("Search everything at once")
    p("Unified search returns verses, topics, images, and videos together, which suits an \"all "
      "results\" screen. `fields` limits it to the kinds you want.")
    code("""
var all = await searchClient.SearchUnifiedAsync("peace", versionId, ["en"]);
Console.WriteLine($"{all.Verses.Count} verses, {all.Topics.Count} topics, " +
                  $"{all.Images.Count} images, {all.Videos.Count} videos");

var versesAndTopics = await searchClient.SearchUnifiedAsync(
    "peace", versionId, ["en"], fields: ["verses", "topics"]);
""")
    step("Search one kind at a time")
    code("""
var topics = await searchClient.SearchTopicsAsync("anxiety", ["en"]);
foreach (var topic in topics.Topics)
    Console.WriteLine($"{topic.Text}: {string.Join(", ", topic.Subtopics)}");

var images = await searchClient.SearchImagesAsync("hope", versionId, pageSize: 12);

// Video search returns full video details, ready to play (see Chapter 14).
var videos = await searchClient.SearchVideosAsync("forgiveness", pageSize: 5);
foreach (var video in videos.Videos)
    Console.WriteLine($"{video.Title} ({video.Runtime}s)");
""")
    tip("Want a finished search box? The `<BibleSearch>` Blazor component (Chapter 21) does all of the "
        "steps above: suggestions, results with text, did-you-mean, and \"Load more\".")
    checkpoint("You can build a full search experience, from suggestions to results.")

    chapter("Videos",
            "Videos are short films from publishing organizations, with playback links in several "
            "formats. You only see videos your app is licensed for.",
            you_will=["List videos with filters", "Pick a playable source", "Open one video's details"],
            needs="`IVideoClient`.")
    step("List videos")
    p("Every filter is optional. Filter by language, organization, playlist, or length. "
      "`VideoRuntimeRange(0, 120)` means \"two minutes or shorter\".")
    code("""
var page = await videoClient.GetVideosAsync(
    languageRanges: ["en"],
    runtimeRanges: [new VideoRuntimeRange(0, 120)],
    pageSize: 10);

foreach (var v in page.Data)
    Console.WriteLine($"{v.Title} ({v.Runtime}s), {v.PlaybackSources.Count} sources");
""")
    note("An app with no video licenses gets an **empty page**, not an error. If the list is always "
         "empty, check your app's licenses rather than your code.")
    step("Pick a playable source")
    p("Each video lists `PlaybackSources`, each with a `Url` and a `Format`. Browsers play MP4 "
      "natively. HLS (`.m3u8`) needs a player library everywhere except Safari, so prefer MP4:")
    code("""
static PlaybackSource? PickSource(IReadOnlyList<PlaybackSource> sources) =>
    sources.FirstOrDefault(s => s.Format.Contains("mp4", StringComparison.OrdinalIgnoreCase))
    ?? sources.FirstOrDefault(s => !s.Format.Contains("hls", StringComparison.OrdinalIgnoreCase))
    ?? sources.FirstOrDefault();

var source = PickSource(page.Data[0].PlaybackSources);
""")
    code("""
<video controls poster="@_video.Thumbnail?.Url" src="@_source?.Url"></video>
""", "razor")
    step("Open one video")
    p("`GetVideoAsync` returns one video, including `PassageIds`, the verses it's about. Use them to "
      "link the video back to the text.")
    code("""
Video video = await videoClient.GetVideoAsync(page.Data[0].Id);

foreach (var passageId in video.PassageIds ?? [])
    Console.WriteLine($"Related passage: {passageId}");
""")
    checkpoint("You can list, filter, and play videos, and link them to Scripture.")

    chapter("Organizations and playlists",
            "Organizations are the publishers behind Bibles and videos. Each one can have its own Bibles "
            "and video playlists.",
            you_will=["List and open organizations", "List an organization's Bibles",
                      "Browse its playlists and play their videos"],
            needs="`IOrganizationClient`, and `IVideoClient` for Step 4.")
    step("List organizations")
    p("`OrganizationsQuery` can narrow the list to organizations that publish particular Bible versions.")
    code("""
var orgs = await organizationClient.GetOrganizationsAsync(new OrganizationsQuery
{
    BibleIds = [versionId],
    PageSize = 10,
});

foreach (var org in orgs.Data)
    Console.WriteLine($"{org.Id}  {org.Name}");
""")
    step("Open one, and list its Bibles")
    code("""
var orgId = orgs.Data[0].Id;
Organization organization = await organizationClient.GetOrganizationAsync(orgId);
Console.WriteLine($"{organization.Name}: {organization.WebsiteUrl}");

var bibles = await organizationClient.GetOrganizationBiblesAsync(orgId, pageSize: 20);
foreach (var bible in bibles.Data)
    Console.WriteLine($"  {bible.Abbreviation}  {bible.Title}");
""")
    step("List its playlists")
    code("""
var playlists = await organizationClient.GetOrganizationPlaylistsAsync(
    orgId, new OrganizationPlaylistsQuery { PageSize = 10 });

foreach (var playlist in playlists.Data)
    Console.WriteLine($"{playlist.Id}  {playlist.Title} ({playlist.Total} videos)");
""")
    step("Play a playlist's videos")
    p("A playlist holds video *ids*. To get their details in one request, ask the video client for the "
      "playlist:")
    code("""
var playlistId = playlists.Data[0].Id;
var list = await organizationClient.GetOrganizationPlaylistAsync(orgId, playlistId);

var videos = await videoClient.GetVideosAsync(playlistIds: [list.Id], pageSize: 25);
foreach (var video in videos.Data)
    Console.WriteLine(video.Title);
""")
    checkpoint("You can build a publisher page with its Bibles and video playlists.")

    chapter("Audio Bibles",
            "Audio Bibles are recorded readings of a version, one audio file per chapter. Many include "
            "*timings*: where each verse starts and ends, so you can highlight along with the audio.",
            you_will=["Find recordings for a version", "Get a chapter's audio",
                      "Use timings to follow along verse by verse"],
            needs="`IAudioBibleClient`.")
    step("Find recordings")
    p("Filter by Bible version, language, or both. `Dramatized` marks multi-voice productions. "
      "`HasTimings` tells you whether verse-level sync is possible.")
    code("""
var recordings = await audioBibleClient.GetAudioBiblesAsync(new AudioBiblesQuery
{
    BibleId = versionId,
    LanguageRanges = ["en"],
});

foreach (var audio in recordings.Data)
{
    var kind = audio.Dramatized ? "dramatized" : "single voice";
    Console.WriteLine($"{audio.Title} ({kind}), timings: {audio.HasTimings}");
}
""")
    step("Get the books it covers")
    p("A recording may not cover the whole Bible. Ask which books it has:")
    code("""
var audioId = recordings.Data[0].Id;
var books = await audioBibleClient.GetAudioBibleBooksAsync(audioId);
""")
    step("Get a chapter's audio")
    p("Books use USFM ids, and chapters are strings (`\"3\"`). The result has the length, playback "
      "links, and, if available, timings.")
    code("""
AudioChapter chapter = await audioBibleClient.GetAudioBibleChapterAsync(audioId, "JHN", "3");

Console.WriteLine($"{chapter.PassageId}: {chapter.DurationMs / 1000}s");
var source = chapter.PlaybackSources.First();
""")
    step("Follow along with timings")
    p("While audio plays, find the verse whose time range contains the current position, and "
      "highlight it. To play a single verse, seek to its `StartMs` and stop at `EndMs`.")
    code("""
static string? VerseAt(AudioChapter chapter, int positionMs) => chapter.Timings?
    .FirstOrDefault(t => positionMs >= t.StartMs && positionMs < t.EndMs)?.PassageId;

Console.WriteLine(VerseAt(chapter, 45_000));   // for example, JHN.3.7
""")
    tip("In Blazor, play audio with a small JavaScript module that reports the position back to .NET a "
        "few times a second. `PlatformTestApp/wwwroot/js/audioPlayer.js` and the `/audio` page show a "
        "complete version, including \"play this verse\".")
    checkpoint("You can play a chapter and highlight each verse as it's read.")

    # ── Part 4 ───────────────────────────────────────────────────────────────────────────────────
    part(4, "Signed-in users", "Let people sign in with their YouVersion account, then save highlights "
         "and notes to it.")

    chapter("Sign-in (OAuth with PKCE)",
            "Highlights, notes, and permissions belong to a person, so those calls need the user to sign "
            "in. The SDK handles the OAuth protocol. You add three endpoints: start sign-in, handle the "
            "redirect back, and sign out.",
            you_will=["Configure OAuth", "Store tokens per user", "Add login, callback, and logout endpoints",
                      "Read who signed in"],
            needs="An ASP.NET Core app (Chapter 3), a **client id**, and a redirect URI registered for "
                  "your app in the developer portal.")
    step("Store your OAuth settings")
    code("""
dotnet user-secrets set "BibleOAuth:ClientId" "YOUR_CLIENT_ID"
dotnet user-secrets set "BibleOAuth:RedirectUri" "https://localhost:5001/auth/callback"
""", "bash")
    step("Register OAuth and sessions")
    p("`AddBibleOAuth` must come *after* `AddBibleApiClients`. It attaches the signed-in user's token "
      "to the highlight, note, and permission clients. Sessions hold the sign-in state between the "
      "redirect out and the redirect back.")
    code("""
builder.Services.AddBibleApiClients(builder.Configuration);
builder.Services.AddScoped<ITokenProvider, SessionTokenProvider>();   // Step 3
builder.Services.AddBibleOAuth(options =>
{
    options.ClientId = builder.Configuration["BibleOAuth:ClientId"]!;
    options.RedirectUri = new Uri(builder.Configuration["BibleOAuth:RedirectUri"]!);
    options.Scopes = "openid profile email";
});
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession();
builder.Services.AddHttpContextAccessor();
""", label="Program.cs")
    p("Add `app.UseSession();` after `var app = builder.Build();`.")
    step("Store tokens per user")
    p("The SDK saves the user's token through `ITokenProvider`. The built-in `InMemoryTokenProvider` "
      "keeps **one token for the whole process**. That's fine for a console tool, but in a web app "
      "every visitor would share the first user's account. Store the token in the user's session "
      "instead:")
    code("""
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Platform.API.OAuth;

public sealed class SessionTokenProvider(IHttpContextAccessor http) : ITokenProvider
{
    private const string Key = "bible_token";
    private ISession Session => http.HttpContext!.Session;

    public Task<OAuthTokenResponse?> GetTokenAsync(CancellationToken ct = default)
    {
        var json = Session.GetString(Key);
        var token = json is null ? null : JsonSerializer.Deserialize<OAuthTokenResponse>(json);
        return Task.FromResult(token);
    }

    public Task StoreTokenAsync(OAuthTokenResponse token, CancellationToken ct = default)
    {
        Session.SetString(Key, JsonSerializer.Serialize(token));
        return Task.CompletedTask;
    }

    public Task ClearTokenAsync(CancellationToken ct = default)
    {
        Session.Remove(Key);
        return Task.CompletedTask;
    }
}
""", kind="top", label="SessionTokenProvider.cs")
    note("This simple version works for requests that have an `HttpContext`. Blazor Server components "
         "run without one after the first render. `PlatformTestApp/Auth/SessionTokenProvider.cs` shows a "
         "version that also works there, backed by `IDistributedCache`.")
    step("Start sign-in")
    p("`BuildAuthorizationUrl` creates the platform's sign-in URL plus a PKCE *code verifier*, a "
      "one-time secret that proves the redirect back belongs to this sign-in. Save the verifier and "
      "a random `state` value in the session, then redirect.")
    code("""
app.MapGet("/auth/login", (IBibleOAuthClient oauth, HttpContext ctx) =>
{
    var state = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
    var request = oauth.BuildAuthorizationUrl(state);

    ctx.Session.SetString("oauth_state", state);
    ctx.Session.SetString("pkce_verifier", request.Pkce.CodeVerifier);
    return Results.Redirect(request.AuthorizationUrl.AbsoluteUri);
});
""")
    step("Handle the redirect back")
    p("The platform sends the user back to your redirect URI. Usually only `state` comes back. "
      "`CompleteAuthorizationCallbackAsync` then fetches the authorization code itself and exchanges it "
      "for a token. If a `code` comes back too, exchange it directly. In both cases, always check `state` "
      "first. A mismatch means the request didn't start in your app.")
    code("""
app.MapGet("/auth/callback", async (IBibleOAuthClient oauth, HttpContext ctx,
                                    string state, string? code) =>
{
    var expected = ctx.Session.GetString("oauth_state");
    var verifier = ctx.Session.GetString("pkce_verifier");
    ctx.Session.Remove("oauth_state");
    ctx.Session.Remove("pkce_verifier");

    if (verifier is null || !oauth.ValidateState(expected, state))
        return Results.Redirect("/?error=sign-in-failed");

    if (code is null)
        await oauth.CompleteAuthorizationCallbackAsync(state, verifier);
    else
        await oauth.ExchangeCodeAsync(code, verifier);

    return Results.Redirect("/");
});
""")
    p("Both calls save the token through your `ITokenProvider`. From now on, the highlight, note, and "
      "permission clients send it automatically, and refresh it when it expires.")
    step("Read who signed in")
    p("The user's name and email come from the token's ID claims:")
    code("""
var token = await services.GetRequiredService<ITokenProvider>().GetTokenAsync();
if (token is not null)
    Console.WriteLine($"Hello, {token.GetUserName()} ({token.GetEmail()})");
""")
    step("Sign out")
    code("""
app.MapGet("/auth/logout", async (IBibleOAuthClient oauth, HttpContext ctx) =>
{
    await oauth.SignOutAsync();
    ctx.Session.Clear();
    return Results.Redirect("/");
});
""")
    tip("In Blazor, `<BibleAuth />` (Chapter 21) draws the Sign in / Sign out button and links to these "
        "endpoints. Set its `LoginPath` to send people back to the page they started from.")
    checkpoint("People can sign in and out, and every user-scoped client now acts as them.")

    chapter("Highlights",
            "Highlights color verses in the signed-in user's Bible, and they sync with their YouVersion "
            "account. Besides signing in, the user must grant your app the `highlights` permission.",
            you_will=["Ask for the highlights permission", "Read, add, change, and clear highlights"],
            needs="Sign-in from Chapter 17, and `IHighlightClient`.")
    step("Ask for the permission while signing in")
    p("Pass `requestedPermissions` to `BuildAuthorizationUrl`. The platform asks the user for consent on "
      "the same sign-in screen.")
    code("""
var request = oauth.BuildAuthorizationUrl(state, requestedPermissions: ["highlights"]);
""")
    p("When the user comes back, the redirect carries `granted_permissions` (comma-separated). An "
      "empty value means the user said no. Remember the answer so you can show or hide highlight tools:")
    code("""
var granted = ctx.Request.Query["granted_permissions"].ToString()
    .Split(',', StringSplitOptions.RemoveEmptyEntries)
    .Contains("highlights", StringComparer.OrdinalIgnoreCase);
""")
    note("Already signed in? Ask later with `RequestPermissionsAsync([\"highlights\"])`, redirect to "
         "`BuildDataExchangeApprovalUrl(token.Token)`, and read the result with "
         "`ParseDataExchangeCallback`. The `Platform.API` README walks through it.")
    step("Read highlights for a chapter")
    code("""
var john3 = Reference.FromString("JHN.3");
var highlights = await highlightClient.GetHighlightsAsync(versionId, john3);

foreach (var h in highlights)
    Console.WriteLine($"{h.PassageId} is #{h.Color}");
""")
    step("Add or change a highlight")
    p("Colors are six-digit hex strings **without** `#`. Calling again on the same verse changes its "
      "color.")
    code("""
var created = await highlightClient.CreateOrUpdateHighlightAsync(
    versionId, Reference.FromString("JHN.3.16"), "fffe00");
""")
    step("Offer recent colors, and clear highlights")
    code("""
IReadOnlyList<string> recent = await highlightClient.GetRecentColorsAsync();

await highlightClient.ClearHighlightsAsync(versionId, Reference.FromString("JHN.3.16-17"));
""")
    warn("A 403 `BibleApiException` means the user is signed in but hasn't granted `highlights`. Send "
         "them through Step 1 again rather than showing an error.")
    checkpoint("Signed-in users can color their Bible, and it syncs to their account.")

    chapter("Notes",
            "Notes are the signed-in user's own writing, optionally attached to a passage. You can list, "
            "read, create, update, and delete them.",
            you_will=["List and read notes", "Create a note on a verse", "Update only the fields that changed",
                      "Delete a note"],
            needs="Sign-in from Chapter 17, and `INoteClient`. No extra permission is required.")
    step("List the user's notes")
    p("Notes come newest first. Filter by passage or version with `NotesQuery`.")
    code("""
var notes = await noteClient.GetNotesAsync(
    new NotesQuery { PassageId = "JHN.3.16", PageSize = 20 });

foreach (var n in notes.Data)
    Console.WriteLine($"{n.CreatedAt:d}  {n.Title ?? "(untitled)"}  [{n.Status}]");
""")
    step("Create a note")
    p("Only `Content` is required. Set `RequestId` so that a retried request after a network error "
      "can't create the note twice.")
    code("""
Note note = await noteClient.CreateNoteAsync(new CreateNoteRequest
{
    Content = "God's love is for everyone.",
    Title = "John 3:16",
    Status = NoteStatus.Private,
    Passage = new NotePassage { BibleId = versionId, PassageId = "JHN.3.16" },
    Tags = ["love"],
    RequestId = Guid.NewGuid(),
});
""")
    step("Update only what changed")
    p("`UpdateNoteRequest` uses `Optional<T>` fields, so the SDK can tell three cases apart: "
      "**leave a field alone**, **set it**, or **clear it**. A field you don't mention is left "
      "unchanged. Assigning a value sets it. Assigning `null` clears it.")
    code("""
var updated = await noteClient.UpdateNoteAsync(note.Id, new UpdateNoteRequest
{
    Content = "God's love is for everyone, everywhere.",   // set
    Color = null,                                         // clear
    // Title isn't mentioned, so it stays as it was
});
""")
    warn("When you build an update with a condition, write `default(Optional<string>)` for \"leave "
         "alone\", not `default`. `cond ? value : default` makes `default` a `null` string, which "
         "**clears** the field.")
    code("""
var update = new UpdateNoteRequest
{
    Title = titleChanged ? newTitle : default(Optional<string?>),
};
""")
    step("Read and delete")
    code("""
Note fresh = await noteClient.GetNoteAsync(note.Id);
await noteClient.DeleteNoteAsync(note.Id);
""")
    p("A 404 `BibleApiException` means the note doesn't exist, or belongs to someone else.")
    checkpoint("You can build a full notes screen: list, compose, edit, and delete.")

    chapter("Apps and permissions",
            "Two small clients describe your own app: its public details, and which permissions the "
            "signed-in user has granted it.",
            you_will=["Read your app's public details", "Check which permissions the user granted"],
            needs="`IAppClient`, and for Step 2, sign-in and `IPermissionClient`.")
    step("Read your app's details")
    code("""
App myApp = await appClient.GetAppAsync("YOUR_APP_ID");
Console.WriteLine($"{myApp.Name} is {myApp.Status}");
""")
    step("Check granted permissions")
    p("This acts on the signed-in user, so it needs sign-in. Use it at startup to decide whether to "
      "show highlight tools, instead of storing the answer from the sign-in redirect.")
    code("""
AppPermissions granted = await permissionClient.GetPermissionsAsync("YOUR_APP_ID");
bool canHighlight = granted.Permissions.Contains("highlights");
""")
    checkpoint("Your app can show the right features for what each user has allowed.")

    # ── Part 5 ───────────────────────────────────────────────────────────────────────────────────
    part(5, "Blazor components", "Drop-in UI for Blazor apps: a complete Bible reader, a search box, "
         "pickers, and a sign-in button. Each is one tag.")

    chapter("Drop-in Blazor components",
            "`Platform.SDK.Components` packages the earlier chapters into ready-made Blazor components. "
            "They use Bootstrap classes, so they fit a default Blazor template without extra CSS.",
            you_will=["Register the components", "Add a full Bible reader", "Add a search box",
                      "Build your own layout from the pickers"],
            needs="A Blazor app set up as in Chapter 3, with a reference to `Platform.SDK.Components`.")
    step("Register the components")
    code("""
builder.Services.AddBibleApiClients(builder.Configuration);
builder.Services.AddBibleOAuth(options => { /* Chapter 17; only needed for highlighting */ });
builder.Services.AddBibleComponents();
""", kind="none", label="Program.cs")
    p("`AddBibleComponents` registers the services the components use. That's the version, book, "
      "chapter, passage, highlight, and search services, plus the reader state, all scoped per user. "
      "Then add the namespace to `_Imports.razor`:")
    code("""
@using Platform.SDK.Components.BibleComponents
@using Platform.SDK.Components.Auth
""", "razor", label="_Imports.razor")
    step("Add a full Bible reader")
    p("`BibleReader` combines the version, book, chapter, and verse pickers with the passage text, and "
      "lets signed-in users highlight. It needs an interactive render mode.")
    code("""
@page "/read"
@rendermode InteractiveServer

<BibleReader Title="Read the Bible" LanguageRange="en" EnableHighlighting="true"
             OnPassageLoaded="p => _current = p.Reference" />
""", "razor", label="Read.razor")
    step("Add a search box")
    p("`BibleSearch` is Chapter 13 in one tag: suggestions, trending searches, results with text, "
      "did-you-mean, and \"Load more\". `OnVerseSelected` tells you which result was clicked.")
    code("""
<BibleSearch VersionId="3034" PageSize="10" Placeholder="Search the Bible"
             OnVerseSelected="@(hit => Navigation.NavigateTo($"/read?ref={hit.PassageId}"))" />
""", "razor")
    table(["Parameter", "Default", "Purpose"], [
        ["`VersionId`", "required", "The version to search, and to show text from."],
        ["`LanguageRanges`", "`[\"en\"]`", "Languages for suggestions."],
        ["`PageSize`", "`10`", "Results per page."],
        ["`SuggestionDelay`", "300 ms", "How long typing must pause before suggestions load."],
        ["`OnVerseSelected`", "none", "Raised with the clicked `VerseSearchHit`."],
    ], [1.5, 1.1, 3.6])
    step("Compose your own layout")
    p("The pickers share state through `IBibleReaderStateService`, so you can place them anywhere on the "
      "page and they stay in sync:")
    code("""
<div class="d-flex gap-2">
    <VersionPicker />
    <BookPicker />
    <ChapterPicker />
    <VersePicker />
</div>
<BibleAuth LoginPath="/auth/login" LogoutPath="/auth/logout" />
""", "razor")
    p("To react to choices in your own code, inject `IBibleReaderStateService` and subscribe to "
      "`OnStateChanged`. `SelectedVersion`, `SelectedBook`, `SelectedChapter`, and the verse range tell "
      "you what's selected.")
    checkpoint("You have a working Bible reader and search box in a few lines of markup.")

    # ── Appendices ───────────────────────────────────────────────────────────────────────────────
    part(6, "Reference", "Troubleshooting, configuration, and where to look next.")

    chapter("Troubleshooting",
            "The most common problems, and how to fix them.")
    table(["Symptom", "Cause", "Fix"], [
        ["`OptionsValidationException: 'AppKey' ... required` at startup",
         "No app key in configuration.", "Set `BibleApi:AppKey` with User Secrets or `BibleApi__AppKey` "
         "as an environment variable."],
        ["`BibleApiException` 401, \"Invalid ApiKey\"", "The key is wrong or revoked.",
         "Copy the key again from the developer portal."],
        ["401 on highlights, notes, or permissions", "No signed-in user, or the token expired and "
         "couldn't be refreshed.", "Send the user through sign-in (Chapter 17)."],
        ["403 on highlights", "Signed in, but the `highlights` permission wasn't granted.",
         "Request the permission (Chapter 18, Step 1)."],
        ["Every user sees the same account", "The default `InMemoryTokenProvider` is shared by the "
         "whole process.", "Register a per-user `ITokenProvider` before `AddBibleOAuth`."],
        ["`InvalidOperationException` mentioning `AddBibleApiClients`", "Registration order is wrong.",
         "Call `AddBibleApiClients` before `AddBibleOAuth` and `AddBibleCaching`."],
        ["Video or audio lists are always empty", "Your app isn't licensed for that content.",
         "Check the app's licenses in the developer portal."],
        ["`ArgumentException` before any request", "Invalid input, such as a blank id, a page size of 0, "
         "or a query over 100 characters.", "Validate input before calling."],
        ["`BibleEmptyResponseException`", "The platform answered without a body.", "Retry. It's usually "
         "transient."],
        ["Requests queue up or are rejected locally", "Your app hit its own outbound rate limit.",
         "Raise `OutboundBurstSize` or `OutboundQueueLimit` (Chapter 4)."],
    ], [2.1, 2.0, 2.3])

    chapter("Configuration reference",
            "Every setting the SDK reads, and where it goes.")
    table(["Setting", "Default", "Notes"], [
        ["`BibleApi:AppKey`", "required", "Your app key. Keep it in User Secrets or a secret manager."],
        ["`BibleApi:BaseAddress`", "`https://api.youversion.com`", "Change only for testing."],
        ["`BibleApi:Timeout`", "30 seconds", "Timeout for each HTTP request."],
        ["`BibleApi:OutboundRequestsPerSecond`", "10", "Steady request rate."],
        ["`BibleApi:OutboundBurstSize`", "20", "Requests allowed at once before the rate applies."],
        ["`BibleApi:OutboundQueueLimit`", "100", "Requests that may wait for a slot."],
        ["`BibleOAuth:ClientId`", "required for sign-in", "From the developer portal."],
        ["`BibleOAuth:RedirectUri`", "required for sign-in", "Must match the URI registered for your app."],
        ["`Scopes` (in code)", "`openid profile email`", "The only scopes the platform supports."],
        ["`BibleCacheOptions.VersionsTtl` / `BooksTtl`", "24 hours", "Set in `AddBibleCaching`."],
        ["`BibleCacheOptions.PassageTtl`", "7 days", "Set in `AddBibleCaching`."],
        ["`BibleCacheOptions.RedisConnectionString`", "none", "Adds Redis as a second cache tier."],
    ], [3.0, 1.6, 2.2])
    h2("Where to look next")
    bullets([
        "`Platform.API/README.md`: the full client reference, including the standalone permission flow.",
        "`Platform.SDK.Services/README.md` and `Platform.SDK.Components/README.md`: services and "
        "component parameters.",
        "`PlatformTestApp`: a working demo page for every feature in this guide.",
        "`docs/adr/`: why the SDK is shaped the way it is.",
    ])


# ═════════════════════════════════════════════════════════════════════════════════════════════════
#  Page layout
# ═════════════════════════════════════════════════════════════════════════════════════════════════
class TutorialDoc(BaseDocTemplate):
    def __init__(self, path):
        super().__init__(path, pagesize=letter, leftMargin=MARGIN_X, rightMargin=MARGIN_X,
                         topMargin=0.9 * inch, bottomMargin=0.85 * inch,
                         title="Bible Platform .NET SDK: Step-by-Step Guide",
                         author="Bible Platform .NET SDK", subject="Tutorial for every API feature")
        frame = Frame(MARGIN_X, 0.85 * inch, CONTENT_W, PAGE_H - 1.75 * inch, id="f", leftPadding=0,
                      rightPadding=0, topPadding=0, bottomPadding=0)
        self.addPageTemplates([
            PageTemplate("cover", [frame], onPage=draw_cover),
            PageTemplate("front", [frame], onPage=draw_front),
            PageTemplate("part", [frame], onPage=draw_part),
            PageTemplate("body", [frame], onPageEnd=draw_body),
        ])

    def afterFlowable(self, flowable):
        if isinstance(flowable, Heading):
            self.canv.bookmarkPage(flowable.key)
            self.canv.addOutlineEntry(flowable.toc_text, flowable.key, level=flowable.toc_level)
            self.notify("TOCEntry", (flowable.toc_level, flowable.toc_text, self.page, flowable.key))


def draw_cover(canv, doc):
    canv.saveState()
    canv.setFillColor(ACCENT_DARK)
    canv.rect(0, 0, PAGE_W, PAGE_H, fill=1, stroke=0)
    canv.setFillColor(ACCENT)
    canv.rect(0, PAGE_H * 0.36, PAGE_W, 6, fill=1, stroke=0)
    canv.setFillColor(colors.HexColor("#9fbbe3"))
    canv.setFont(F["Sans-Bold"], 11)
    canv.drawString(MARGIN_X, PAGE_H - 2.2 * inch, "BIBLE PLATFORM .NET SDK")
    canv.setFillColor(colors.white)
    canv.setFont(F["Sans-Bold"], 40)
    canv.drawString(MARGIN_X, PAGE_H - 2.95 * inch, "Step-by-Step Guide")
    canv.setFont(F["Sans"], 15)
    canv.setFillColor(colors.HexColor("#dbe6f6"))
    canv.drawString(MARGIN_X, PAGE_H - 3.45 * inch, "Documentation and tutorials for every feature of the")
    canv.drawString(MARGIN_X, PAGE_H - 3.72 * inch, "YouVersion Platform API, implemented by hand in C#.")
    canv.setFont(F["Sans"], 10)
    canv.setFillColor(colors.HexColor("#9fbbe3"))
    y = PAGE_H * 0.36 - 0.5 * inch
    for line in ["Getting started  ·  Bible content  ·  Search and media",
                 "Sign-in, highlights, and notes  ·  Blazor components", "",
                 "For .NET 10  ·  Every C# sample compiles against the SDK"]:
        canv.drawString(MARGIN_X, y, line)
        y -= 16
    canv.restoreState()


def _footer(canv, doc, dark=False):
    canv.setFont(F["Sans"], 8.5)
    canv.setFillColor(colors.HexColor("#9fbbe3") if dark else MUTED)
    canv.drawRightString(PAGE_W - MARGIN_X, 0.5 * inch, str(doc.page))
    canv.drawString(MARGIN_X, 0.5 * inch, "Bible Platform .NET SDK · Step-by-Step Guide")


def draw_front(canv, doc):
    canv.saveState()
    _footer(canv, doc)
    canv.restoreState()


def draw_part(canv, doc):
    canv.saveState()
    canv.setFillColor(ACCENT_DARK)
    canv.rect(0, 0, PAGE_W, PAGE_H, fill=1, stroke=0)
    _footer(canv, doc, dark=True)
    canv.restoreState()


def draw_body(canv, doc):
    canv.saveState()
    chapter_title = getattr(canv, "_running_chapter", "")
    canv.setStrokeColor(RULE)
    canv.setLineWidth(0.6)
    canv.line(MARGIN_X, PAGE_H - 0.6 * inch, PAGE_W - MARGIN_X, PAGE_H - 0.6 * inch)
    canv.setFont(F["Sans"], 8.5)
    canv.setFillColor(MUTED)
    canv.drawRightString(PAGE_W - MARGIN_X, PAGE_H - 0.5 * inch, chapter_title)
    _footer(canv, doc)
    canv.restoreState()


def front_matter():
    story = [NextPageTemplate("front"), PageBreak()]
    story.append(Paragraph("How to use this guide", S["h1"]))
    story.append(HRule(CONTENT_W, ACCENT, 2))
    story.append(Spacer(1, 10))
    for text in [
        "This guide shows how to use every feature of the YouVersion Platform API from C#, one small "
        "step at a time. Each chapter covers one feature, and each step is a few lines of code you can "
        "paste and run.",
        "**New to the SDK?** Read Part 1 first. It sets up the project that every later chapter "
        "uses. After that, the chapters stand on their own, so jump to the feature you need.",
        "**Each chapter follows the same shape.** A short introduction, a *You will* box listing what "
        "you'll build, numbered steps, and a *Checkpoint* that sums up what you have. Callouts mark "
        "tips, notes, and things to watch out for.",
        "**The samples are real.** Every C# sample is compiled against the SDK when this guide is "
        "built. Samples skip the setup from Chapter 2, so they assume you already have the client they "
        "use (for example `bibleClient`) and a `versionId` such as `3034`.",
    ]:
        story.append(Paragraph(md(text), S["body"]))
    story.append(Spacer(1, 6))
    legend = Table([[Paragraph("<b>Tip</b>  A shortcut or a better way.", S["callout"]),
                     Paragraph("<b>Note</b>  Background worth knowing.", S["callout"]),
                     Paragraph("<b>Watch out</b>  A common mistake.", S["callout"])]],
                   colWidths=[CONTENT_W / 3] * 3)
    legend.setStyle(TableStyle([
        ("BACKGROUND", (0, 0), (0, 0), CALLOUTS["tip"][2]), ("LINEBEFORE", (0, 0), (0, 0), 3, CALLOUTS["tip"][1]),
        ("BACKGROUND", (1, 0), (1, 0), CALLOUTS["note"][2]), ("LINEBEFORE", (1, 0), (1, 0), 3, CALLOUTS["note"][1]),
        ("BACKGROUND", (2, 0), (2, 0), CALLOUTS["warn"][2]), ("LINEBEFORE", (2, 0), (2, 0), 3, CALLOUTS["warn"][1]),
        ("LEFTPADDING", (0, 0), (-1, -1), 8), ("TOPPADDING", (0, 0), (-1, -1), 6),
        ("BOTTOMPADDING", (0, 0), (-1, -1), 7),
    ]))
    story.append(legend)
    story.append(PageBreak())
    story.append(Paragraph("Contents", S["h1"]))
    story.append(HRule(CONTENT_W, ACCENT, 2))
    story.append(Spacer(1, 8))
    toc = TableOfContents()
    toc.levelStyles = [S["toc1"], S["toc2"]]
    toc.dotsMinLevel = 1
    story.append(toc)
    return story


# ═════════════════════════════════════════════════════════════════════════════════════════════════
#  Compile harness
# ═════════════════════════════════════════════════════════════════════════════════════════════════
HARNESS_USINGS = """
using System.Security.Cryptography;
using System.Text.Json;
using BiblePlatform.UsfmReferences;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Platform.API.Clients;
using Platform.API.Exceptions;
using Platform.API.Extensions;
using Platform.API.Models;
using Platform.API.OAuth;
using Platform.SDK.Services;
using Platform.SDK.Components.Extensions;
"""
HARNESS_FIELDS = """
    IBibleClient bibleClient = null!; IPassageClient passageClient = null!;
    ILanguageClient languageClient = null!; ILicenseClient licenseClient = null!;
    IFontClient fontClient = null!; IVerseOfTheDayClient votdClient = null!;
    IImageClient imageClient = null!; ISearchClient searchClient = null!;
    IVideoClient videoClient = null!; IOrganizationClient organizationClient = null!;
    IAudioBibleClient audioBibleClient = null!; IAppClient appClient = null!;
    IPermissionClient permissionClient = null!; IHighlightClient highlightClient = null!;
    INoteClient noteClient = null!; IBibleOAuthClient oauth = null!;
    ISearchService searchService = null!; IServiceProvider services = null!;
    WebApplicationBuilder builder = null!; WebApplication app = null!; IHost host = null!;
    HttpContext ctx = null!; string[] args = []; int versionId = 3034; string state = "";
    bool titleChanged = false; string? newTitle = null;
"""


def write_harness(out_dir: str):
    os.makedirs(out_dir, exist_ok=True)
    by_chapter: dict[str, list[str]] = {}
    tops: list[str] = []
    extra_usings: set[str] = set()
    for s in SNIPPETS:
        lines = []
        for line in s.src.splitlines():
            if re.match(r"^using [A-Za-z.]+;$", line):
                extra_usings.add(line)
            else:
                lines.append(line)
        body = "\n".join(lines)
        if s.kind == "top":
            tops.append(body)
        else:
            by_chapter.setdefault(s.where, []).append(body)

    methods = []
    for i, (where, bodies) in enumerate(by_chapter.items()):
        # A chapter's snippets are steps of one walkthrough, so they share one scope. Samples in a
        # chapter must therefore not re-declare a name (C# also forbids reusing a name in a nested
        # block), which keeps the walkthrough unambiguous for readers too.
        blocks = bodies
        joined = "\n\n".join(blocks)
        indented = "\n".join("        " + ln if ln else "" for ln in joined.splitlines())
        methods.append(f"    // {where}\n    async Task Chapter{i}()\n    {{\n{indented}\n    }}\n")

    usings = sorted(set(HARNESS_USINGS.strip().splitlines()) | extra_usings)
    src = "\n".join(usings) + "\n\n#pragma warning disable CS0168, CS0219, CS0162, CS1998, CS8321, CS0649\n\n"
    src += "\n\n".join(tops) + "\n\n"
    src += "public class Program { public static void Main() { } }\n\n"
    src += "public sealed class Harness\n{\n" + HARNESS_FIELDS + "\n" + "\n".join(methods) + "}\n"
    with open(os.path.join(out_dir, "Snippets.cs"), "w") as f:
        f.write(src)
    refs = "\n".join(
        f'    <ProjectReference Include="{os.path.join(REPO, p)}" />'
        for p in ["Platform.API/Platform.API.csproj", "Platform.SDK.Components/Platform.SDK.Components.csproj"])
    with open(os.path.join(out_dir, "Harness.csproj"), "w") as f:
        f.write(f"""<Project Sdk="Microsoft.NET.Sdk.Web">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <OutputType>Exe</OutputType>
    <TreatWarningsAsErrors>false</TreatWarningsAsErrors>
  </PropertyGroup>
  <ItemGroup>
{refs}
  </ItemGroup>
</Project>
""")
    print(f"harness: {len(SNIPPETS)} C# samples -> {out_dir}")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", default=os.path.join(HERE, "BiblePlatformSDK-Tutorial.pdf"))
    ap.add_argument("--harness", help="directory to write a C# project that compiles every sample")
    args = ap.parse_args()

    content()
    if LONG_LINES:
        sys.exit(f"code lines over {CODE_MAX_COLS} columns:\n" + "\n".join(LONG_LINES))
    if args.harness:
        write_harness(args.harness)

    doc = TutorialDoc(args.out)
    story = [NextPageTemplate("cover"), Spacer(1, 1)] + front_matter() + STORY
    doc.multiBuild(story)
    print(f"pdf: {args.out}")


if __name__ == "__main__":
    main()
