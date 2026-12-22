"""Rust Server (desktop app) design demo, built with the Server Manager's own CUI builders and renderer,
so every bar, row, button and colour is the same as the Server Manager admin menu."""
import json, base64, os, re
SM = "/home/claude/sm/"
src = open(SM + "build.py").read()
exec(src[:src.index("def shell(")])          # hx, rect, local, panel, text, button, palette

GREEN = "0.42 0.56 0.16 1"; GREENTX = "0.80 0.92 0.50 1"
SIDE = "0.28 0.09 0.07 0.40"; FILT = "0.17 0.19 0.21 0.80"; CHK = "0.35 0.37 0.39 1"
SUBBG = "0.17 0.19 0.21 0.95"; HEAD = "0.06 0.07 0.08 0.92"; ROWC = "0.13 0.15 0.17 0.72"
GREY = "0.25 0.29 0.34 1"; WHITE = "0.95 0.95 0.95 1"; DARKRED = "0.60 0.19 0.13 0.92"
ST = {"RUNNING": (GREEN, GREENTX), "ONLINE": (GREEN, GREENTX), "ENABLED": (GREEN, GREENTX), "READY": (GREEN, GREENTX),
      "DONE": (GREEN, GREENTX), "CHANGED": (GREEN, GREENTX), "PASSED": (GREEN, GREENTX), "INSTALLED": (GREEN, GREENTX),
      "AFK": ("0.55 0.40 0.10 1", "0.98 0.85 0.55 1"), "UPDATE": ("0.55 0.40 0.10 1", "0.98 0.85 0.55 1"),
      "SCHEDULED": ("0.55 0.40 0.10 1", "0.98 0.85 0.55 1"), "DOWNLOAD": ("0.55 0.40 0.10 1", "0.98 0.85 0.55 1"),
      "ERROR": (DARKRED, "0.95 0.85 0.82 1"), "BANNED": (DARKRED, "0.95 0.85 0.82 1"), "STOPPED": (DARKRED, "0.95 0.85 0.82 1"),
      "REQUIRED": (PILL, PILLTX)}
def stc(s): return ST.get(s, (PILL, PILLTX))

SERVERS = [("MAIN 2X", "12"), ("VANILLA", "0"), ("CREATIVE", "3")]

# ---------------------------------------------------------------- top bar (Server Manager shell)
def shell(ACTIVE, setup=False):
    panel("Overlay", "0 0 0 0.30", rect(0, 0, W, H), ROOT, BLUR, cursor=True)
    els.append({"name": "SM.Bg", "parent": ROOT, "components": [
        {"type": "UnityEngine.UI.RawImage", "png": "{BG_ID}", "color": "1 1 1 1"}, rect(0, 0, W, H)]})
    panel(ROOT, "0 0 0 0", rect(0, 0, W, H), "SM.Dark")
    if ACTIVE != "HOME":
        panel(ROOT, "0.07 0.08 0.09 0.90", rect(0, 0, W, H), "SM.Backing")
    panel(ROOT, "0 0 0 0.32", rect(0, 0, W, 70), material=BLUR) if ACTIVE == "HOME" else panel(ROOT, TOPBAR, rect(0, 0, W, 70), "SM.TopBar")
    panel(ROOT, "1 1 1 0.06", rect(0, 69, W, 70))
    logo = panel(ROOT, "0.60 0.19 0.13 0.92", rect(64, 0, 134, 70), "SM.Logo")
    tile = panel(logo, "0.80 0.25 0.16 1", local(16, 15, 54, 53, 70, 70))
    els.append({"name": "SM.Avatar", "parent": tile, "components": [
        {"type": "UnityEngine.UI.RawImage", "png": "{LOGO_ID}", "color": "1 1 1 1"}, local(0, 0, 38, 38, 38, 38)]})
    text(ROOT, "RUST SERVER" + (" SETUP" if setup else ""), 22, rect(148, 12, 520, 40), "MiddleLeft", WHITE)
    text(ROOT, "by BᴏᴛᴛʟᴇOꜰLᴇᴀɴ", 14, rect(148, 38, 520, 58), "MiddleLeft", WHITE, bold=False)
    if setup:
        button(ROOT, RED, rect(890.5, 0, 1029.5, 70), "SETUP", 18, WHITE, "rs.none")
        els.append({"name": "SM.StepCount", "parent": ROOT, "components": [
                {"type": "UnityEngine.UI.Text", "text": "<size=8><color=#f2f2f2>STEP</color></size>  %s / 6" % ACTIVE, "fontSize": 16,
                 "font": "robotocondensed-bold.ttf", "align": "MiddleRight", "color": TEXT}, rect(1300, 0, 1748, 70)]})
        button(ROOT, GREY, rect(1768, 15, 1808, 55), "_", 18, WHITE, "rs.min")
        button(ROOT, "0.80 0.25 0.16 0.95", rect(1815, 15, 1855, 55), "X", 18, WHITE, "rs.cancel")
        return
    tabs = [("HOME", 476, 615), ("CONSOLE", 615, 765), ("PLAYERS", 765, 915), ("PLUGINS", 915, 1045),
            ("CONFIG", 1045, 1175), ("WIPES", 1175, 1295), ("BACKUPS", 1295, 1445)]
    for label, x1, x2 in tabs:
        on = label == ACTIVE
        button(ROOT, "0.80 0.25 0.16 0.95" if on else "0 0 0 0", rect(x1, 0, x2, 70), label, 18,
               WHITE if on else TEXT, "sm.tab " + label.lower())
    els.append({"name": "SM.Running", "parent": ROOT, "components": [
        {"type": "UnityEngine.UI.Text", "text": "<size=8><color=#f2f2f2>RUNNING</color></size>  2 / 3", "fontSize": 16,
         "font": "robotocondensed-bold.ttf", "align": "MiddleRight", "color": TEXT}, rect(1300, 0, 1624, 70)]})
    button(ROOT, GREY, rect(1640, 15, 1680, 55), "?", 18)
    gb = button(ROOT, GREEN, rect(1687, 15, 1727, 55), "", 18, TEXT, "sm.tab settings")   # right next to the ?
    panel(ROOT, "1 1 1 0.12", rect(1746, 15, 1748.5, 55))
    els.append({"name": "SM.Gear", "parent": gb, "components": [
        {"type": "UnityEngine.UI.RawImage", "png": "{GEAR_ID}", "color": "1 1 1 1"}, local(10, 10, 30, 30, 40, 40)]})
    button(ROOT, GREY, rect(1768, 15, 1808, 55), "_", 18, WHITE, "rs.min")   # minimise to the taskbar
    button(ROOT, "0.80 0.25 0.16 0.95", rect(1815, 15, 1855, 55), "X", 18, WHITE, "rs.close")

# ---------------------------------------------------------------- HOME
def page_home():
    text(ROOT, "QUICK ACTIONS", 16, rect(1378, 108, 1860, 136), "MiddleLeft", TEXT)
    rows = [("Join this server", ["F1", "client.connect localhost:28015"], "go"),
            ("Server running", ["MAIN 2X", "ON"], "toggle"),
            ("Auto restart", ["DAILY 06:00", "ON"], "toggle"),
            ("Update server", ["STEAMCMD", "ON START"], "go"),
            ("Plugins", ["OXIDE", "9 LOADED"], "go"),
            ("Open server folder", ["C:\\RUSTSERVER\\MAIN"], "go"),
            ("Wipe server", ["NEXT: THU 19:00"], "go")]
    y = 138
    for title, tags, kind in rows:
        r = panel(ROOT, ROW, rect(1373, y, 1860, y + 60), "SM.QAr." + title)
        text(r, title, 16, local(16, 4, 420, 32, 487, 60))
        x = 16
        for t in tags:
            w = 14 + len(t) * 7
            p = panel(r, PILL, local(x, 36, x + w, 54, 487, 60))
            text(p, t, 11, local(0, 0, w, 18, w, 18), "MiddleCenter", PILLTX)
            x += w + 6
        if kind == "toggle":
            qb = button(r, RED, local(427, 10, 472, 50, 487, 60), "", 18, MUTED, "rs.qa " + title.lower().replace(" ", "_"))
            els.pop()
            els.append({"name": "SM.QAIcon." + title, "parent": qb, "components": [
                {"type": "UnityEngine.UI.RawImage", "png": "{XMARK_ID}", "color": "1 1 1 1"}, local(11, 9, 34, 31, 45, 40)]})
        else:
            button(r, GREY, local(427, 10, 472, 50, 487, 60), ">", 18, MUTED, "rs.qgo " + title.lower().replace(" ", "_"))
        y += 62

    # hero (bottom right)
    text(ROOT, "{DATE}", 17, rect(1400, 816, 1774, 840), "MiddleRight", TEXT)
    g = panel(ROOT, GREEN, rect(1786, 817, 1860, 839), "SM.HeroBadge")
    text(g, "ONLINE", 13, local(0, 0, 74, 22, 74, 22), "MiddleCenter", GREENTX)
    els.append({"name": "SM.HeroName", "parent": ROOT, "components": [
        {"type": "UnityEngine.UI.Text", "text": "MAIN 2X", "fontSize": 52, "font": "robotocondensed-bold.ttf",
         "align": "MiddleRight", "color": WHITE}, rect(1000, 840, 1862, 914)]})
    els.append({"name": "SM.HeroDesc", "parent": ROOT, "components": [
        {"type": "UnityEngine.UI.Text", "text": "x", "fontSize": 20, "font": "robotocondensed-regular.ttf",
         "align": "UpperRight", "color": TEXT}, rect(1000, 912, 1860, 988)]})
    button(ROOT, GREY, rect(1557, 1000, 1710, 1040), "CONSOLE", 19, TEXT, "sm.tab console")
    button(ROOT, "0.80 0.25 0.16 0.95", rect(1717, 1000, 1860, 1040), "STOP", 19, TEXT, "rs.power")

    # my servers (bottom left, same cards as LATEST REPORTS)
    els.append({"name": "SM.MyServers", "parent": ROOT, "components": [{"type": "UnityEngine.UI.Text", "text": "MY SERVERS", "fontSize": 16, "font": "robotocondensed-bold.ttf", "align": "MiddleLeft", "color": TEXT}, rect(69, 764, 478, 792)]})
    y = 794
    for i in range(4):
        r = panel(ROOT, "0.60 0.19 0.13 0.92", rect(64, y, 478, y + 60), "SM.Card.%d" % i)
        els.append({"name": "SM.CardT.%d" % i, "parent": r, "components": [
            {"type": "UnityEngine.UI.Text", "text": "", "fontSize": 15, "font": "robotocondensed-bold.ttf",
             "align": "MiddleLeft", "color": TEXT}, local(16, 4, 350, 32, 414, 60)]})
        for k in range(2):
            p = panel(r, "0 0 0 0.25", local(16, 36, 60, 54, 414, 60), "SM.CardP.%d.%d" % (i, k))
            els.append({"name": "SM.CardPT.%d.%d" % (i, k), "parent": p, "components": [
                {"type": "UnityEngine.UI.Text", "text": "", "fontSize": 11, "font": "robotocondensed-bold.ttf",
                 "align": "MiddleCenter", "color": "0.95 0.85 0.82 1"},
                {"type": "RectTransform", "anchormin": "0 0", "anchormax": "1 1", "offsetmin": "0 0", "offsetmax": "0 0"}]})
        button(r, "0 0 0 0.25", local(354, 10, 399, 50, 414, 60), ">", 18, "0.95 0.85 0.82 1", "rs.card %d" % i)
        y += 62

# ---------------------------------------------------------------- list pages (PLAYERS-page layout)
def subbar(search):
    panel(ROOT, "0.07 0.08 0.09 0.80", rect(0, 70, W, 132))
    x = 64
    for label, count in SERVERS + [("+ ADD SERVER", "")]:
        w = 180
        r = panel(ROOT, SUBBG, rect(x, 78, x + w, 124), "SM.Sub." + label)
        text(r, label, 15, local(18, 0, w - 50 if count else w - 10, 46, w, 46), "MiddleLeft", TEXT)
        if count:
            c = panel(r, "0 0 0 0", local(w - 48, 12, w - 10, 34, w, 46), "SM.SubC." + label)
            text(c, count, 13, local(0, 0, 38, 22, 38, 22), "MiddleCenter", MUTED)
        x += w + 8
    sb = panel(ROOT, SUBBG, rect(1556, 78, 1856, 124), "SM.LSearch")
    els.append({"name": name("SM.Input"), "parent": sb, "components": [
        {"type": "UnityEngine.UI.InputField", "text": "", "fontSize": 16, "font": "robotocondensed-regular.ttf",
         "align": "MiddleLeft", "color": TEXT, "command": "sm.search", "placeholder": search},
        local(16, 0, 250, 46, 300, 46)]})
    text(sb, "X", 18, local(260, 0, 290, 46, 300, 46), "MiddleCenter", TEXT)

def side(sort_label, ftitle, filters, options, opt_on, gold, b1="CLEAR FILTERS", b2="REFRESH"):
    panel(ROOT, SIDE, rect(0, 132, 400, 1080))
    top = panel(ROOT, FILT, rect(64, 170, 360, 220), "SM.Sort")
    text(top, "SORT BY", 16, local(18, 0, 150, 50, 296, 50), "MiddleLeft", TEXT)
    text(top, sort_label, 12, local(150, 0, 282, 50, 296, 50), "MiddleRight", MUTED)
    text(ROOT, ftitle, 17, rect(64, 238, 300, 264), "MiddleLeft", TEXT)
    text(ROOT, "-", 22, rect(330, 236, 356, 264), "MiddleCenter", TEXT)
    y = 281
    for label, count in filters:
        r = panel(ROOT, FILT, rect(64, y, 360, y + 50), "SM.Filt." + label)
        text(r, label, 15, local(48, 0, 220, 50, 296, 50), "MiddleLeft", TEXT)
        panel(r, CHK, local(16, 17, 32, 33, 296, 50), "SM.FiltBox." + label)
        text(r, count, 12, local(220, 0, 284, 50, 296, 50), "MiddleRight", MUTED)
        y += 52
    oy = y + 17
    text(ROOT, "OPTIONS", 17, rect(64, oy, 300, oy + 26), "MiddleLeft", TEXT)
    text(ROOT, "-", 22, rect(330, oy - 2, 356, oy + 26), "MiddleCenter", TEXT)
    for i, label in enumerate(options):
        yy = oy + 40 + i * 44
        panel(ROOT, GREEN if label in opt_on else CHK, rect(64, yy, 96, yy + 32), "SM.Opt." + label)
        if label in opt_on:
            els.append({"name": name("SM.Tick"), "parent": "SM.Opt." + label, "components": [
                {"type": "UnityEngine.UI.RawImage", "png": "{TICK_ID}", "color": "1 1 1 1"}, local(4, 4, 28, 28, 32, 32)]})
        text(ROOT, label, 15, rect(106, yy, 360, yy + 32), "MiddleLeft", TEXT)
    button(ROOT, SUBBG, rect(64, 948, 236, 992), b1, 17, TEXT, "rs.b1")
    button(ROOT, SUBBG, rect(240, 948, 360, 992), b2, 17, TEXT, "rs.b2")
    button(ROOT, YELLOW, rect(64, 996, 360, 1040), gold, 17, "0.18 0.13 0.04 1", "rs.gold")

def header(cols):
    hd = panel(ROOT, HEAD, rect(440, 170, 1856, 220))
    for label, x1, x2 in cols:
        text(hd, label, 14, local(x1, 0, x2, 50, 1416, 50), "MiddleLeft", "0.70 0.72 0.74 1")

def rows_list(rows, bottom=1040, rh=70, gear=True, big=21):
    """rows: (name, tags, sub, status, c3, c4). Same row as the PLAYERS list."""
    step = rh + 2
    CH = max(len(rows) * step, 1)
    sv = "SM.List"
    els.append({"name": sv, "parent": ROOT, "components": [
        {"type": "UnityEngine.UI.ScrollView", "vertical": True, "horizontal": False, "movementType": "Clamped", "scrollSensitivity": 30,
         "contentTransform": {"anchormin": "0 1", "anchormax": "1 1", "offsetmin": "0 -%d" % CH, "offsetmax": "0 0"}},
        rect(440, 222, 1856, bottom)]})
    y = 0
    for i, (nm, tags, sub, status, c3, c4) in enumerate(rows):
        r = panel(sv, ROWC, local(0, y, 1416, y + rh, 1416, CH), "SM.LRow.%d" % i)
        bg, tx = stc(status)
        dot = {"ONLINE": "0.45 0.75 0.25 1", "AFK": "0.85 0.62 0.15 1"}.get(status)
        x0 = 84 if dot else 40
        if dot: panel(r, dot, local(40, 29, 52, 41, 1416, 70))
        text(r, nm, big, local(x0, 6, 900, 38, 1416, 70), "MiddleLeft", WHITE)
        x = x0
        for t in tags:
            w = 16 + len(t) * 7
            p = panel(r, PILL, local(x, 42, x + w, 60, 1416, 70))
            text(p, t, 11, local(0, 0, w, 18, w, 18), "MiddleCenter", PILLTX)
            x += w + 6
        if sub: text(r, sub, 13, local(x + 4, 40, 900, 62, 1416, 70), "MiddleLeft", MUTED)
        w = max(76, 14 + len(status) * 7)
        st = panel(r, bg, local(940, 26, 940 + w, 44, 1416, 70), "SM.LStat.%d" % i)
        text(st, status, 11, local(0, 0, w, 18, w, 18), "MiddleCenter", tx)
        text(r, c3, 15, local(1138, 0, 1276, 70, 1416, 70), "MiddleLeft", TEXT)
        text(r, c4, 15, local(1284, 0, 1356, 70, 1416, 70), "MiddleLeft", TEXT)
        if gear:
            gb = button(r, GREY, local(1360, 15, 1400, 55, 1416, 70), "", 18, TEXT, "rs.gear %d" % i)
            els.append({"name": name("SM.Gear"), "parent": gb, "components": [
                {"type": "UnityEngine.UI.RawImage", "png": "{GEAR_ID}", "color": "1 1 1 1"}, local(10, 10, 30, 30, 40, 40)]})
        y += step
    vis = bottom - 222
    panel(ROOT, "1 1 1 0.06", rect(1896, 170, 1904, 1040, raw=True))
    th = min(870, round(vis / CH * 870))
    panel(ROOT, RED, rect(1896, 170, 1904, 170 + th, raw=True), "SM.Thumb")
    META_CUR["rows"] = [{"name": q[0], "tags": q[1], "status": q[3], "c3": q[4], "c4": q[5]} for q in rows]
    META_CUR["rh"] = step

COLS = lambda a, b, c, d: [(a, 81, 600), (b, 941, 1060), (c, 1138, 1276), (d, 1284, 1400)]

def page_console():
    subbar("Search output...")
    side("NEWEST", "SHOW", [("ALL OUTPUT", "48"), ("CHAT", "9"), ("WARNINGS", "4"), ("ERRORS", "1"), ("PLUGINS", "12")],
         ["AUTO SCROLL", "SHOW TIMES", "SHOW RCON COMMANDS"], ["AUTO SCROLL", "SHOW TIMES"], "SAVE LOG", "CLEAR LOG")
    hd = panel(ROOT, HEAD, rect(440, 170, 1856, 220))
    for label, x1, x2 in (("TIME", 40, 140), ("OUTPUT", 160, 1100), ("TYPE", 1284, 1400)):
        text(hd, label, 14, local(x1, 0, x2, 50, 1416, 50), "MiddleLeft", "0.70 0.72 0.74 1")
    lines = [("18:02:11", "Server startup complete", "SERVER"), ("18:02:11", "SteamServer Initialized", "SERVER"),
             ("18:02:12", "[Oxide] Loaded plugin Server Manager v0.1.1 by BᴏᴛᴛʟᴇOꜰLᴇᴀɴ", "PLUGIN"),
             ("18:02:12", "[Oxide] Loaded plugin Welcome Menu v0.1.7 by BᴏᴛᴛʟᴇOꜰLᴇᴀɴ", "PLUGIN"),
             ("18:02:12", "[Oxide] Loaded plugin Skin Menu v0.2.1 by BᴏᴛᴛʟᴇOꜰLᴇᴀɴ", "PLUGIN"),
             ("18:02:13", "[Oxide] Loaded plugin Auto Upgrade v0.7.4 by BᴏᴛᴛʟᴇOꜰLᴇᴀɴ", "PLUGIN"),
             ("18:02:13", "[Oxide] Loaded plugin Box Sort v0.1.0 by BᴏᴛᴛʟᴇOꜰLᴇᴀɴ", "PLUGIN"),
             ("18:02:13", "[Oxide] Loaded plugin Skip Night v0.1.5 by BᴏᴛᴛʟᴇOꜰLᴇᴀɴ", "PLUGIN"),
             ("18:04:40", "BᴏᴛᴛʟᴇOꜰLᴇᴀɴ[76561198000000001] has entered the game", "SERVER"),
             ("18:05:02", "[CHAT] scrapgoblin: anyone selling metal frags?", "CHAT"),
             ("18:05:19", "[CHAT] Hemp Farmer: outpost 30 sulfur for 1k frags", "CHAT"),
             ("18:06:47", "Saving complete: 48,210 entities (0.84s)", "SERVER"),
             ("18:07:03", "[Oxide] Calling 'OnLootEntity' on 'BoxSort v0.1.0' took 112ms", "WARNING"),
             ("18:09:30", "Kicked: Nakedwithrock (high ping 412ms)", "SERVER"),
             ("18:11:58", "[CHAT] Bean Can Andy: who's at large oil", "CHAT"),
             ("18:12:44", "NullReferenceException in OldKits.OnPlayerRespawned", "ERROR"),
             ("18:16:47", "Saving complete: 48,233 entities (0.86s)", "SERVER"),
             ("18:18:05", "[CHAT] xX_RoofCamper_Xx: gg", "CHAT")]
    rh, step = 44, 46
    CH = len(lines) * step
    els.append({"name": "SM.List", "parent": ROOT, "components": [
        {"type": "UnityEngine.UI.ScrollView", "vertical": True, "horizontal": False, "movementType": "Clamped", "scrollSensitivity": 30,
         "contentTransform": {"anchormin": "0 1", "anchormax": "1 1", "offsetmin": "0 -%d" % CH, "offsetmax": "0 0"}},
        rect(440, 222, 1856, 984)]})
    for i, (t, msg, kind) in enumerate(lines):
        y = i * step
        r = panel("SM.List", ROWC, local(0, y, 1416, y + rh, 1416, CH), "SM.LRow.%d" % i)
        text(r, t, 15, local(40, 0, 140, rh, 1416, rh), "MiddleLeft", MUTED, bold=False)
        text(r, msg, 16, local(160, 0, 1260, rh, 1416, rh), "MiddleLeft",
             {"ERROR": "0.95 0.55 0.45 1", "WARNING": "0.98 0.85 0.55 1"}.get(kind, TEXT), bold=False)
        bg, tx = {"ERROR": stc("ERROR"), "WARNING": stc("UPDATE"), "CHAT": (GREY, TEXT)}.get(kind, (PILL, PILLTX))
        w = 14 + len(kind) * 7
        p = panel(r, bg, local(1284, 13, 1284 + w, 31, 1416, rh))
        text(p, kind, 11, local(0, 0, w, 18, w, 18), "MiddleCenter", tx)
    META_CUR["lines"] = [list(l) for l in lines]
    panel(ROOT, "1 1 1 0.06", rect(1896, 170, 1904, 1040, raw=True))
    panel(ROOT, RED, rect(1896, 170, 1904, 170 + min(870, round(762 / CH * 870)), raw=True), "SM.Thumb")
    cb = panel(ROOT, SUBBG, rect(440, 994, 1700, 1040), "SM.Cmd")
    text(cb, ">", 18, local(14, 0, 40, 46, 1260, 46), "MiddleLeft", MUTED)
    els.append({"name": "SM.CmdInput", "parent": cb, "components": [
        {"type": "UnityEngine.UI.InputField", "text": "", "fontSize": 17, "font": "robotocondensed-regular.ttf",
         "align": "MiddleLeft", "color": WHITE, "command": "rs.cmd", "placeholder": "Type a server command, e.g. say Server restarting in 5 minutes"},
        local(40, 0, 1240, 46, 1260, 46)]})
    button(ROOT, "0.80 0.25 0.16 0.95", rect(1708, 994, 1856, 1040), "SEND", 17, WHITE, "rs.send")

def page_players():
    subbar("Search players...")
    side("CONNECTED", "FILTER", [("ONLINE", "14"), ("ADMINS", "1"), ("BANNED", "2")],
         ["SHOW STEAM IDS", "SHOW BANNED"], ["SHOW STEAM IDS"], "BROADCAST TO ALL")
    header(COLS("NAME", "STATUS", "PING", "CONNECTED"))
    P = [("BᴏᴛᴛʟᴇOꜰLᴇᴀɴ", ["ADMIN", "OWNER"], "76561198000000001", "ONLINE", "18 ms", "142h 10m"),
         ("xX_RoofCamper_Xx", ["TEAM: ALPHA"], "76561198000000002", "ONLINE", "41 ms", "37h 02m"),
         ("scrapgoblin", ["TEAM: ALPHA"], "76561198000000003", "ONLINE", "39 ms", "21h 45m"),
         ("Nakedwithrock", ["NEW"], "76561198000000004", "ONLINE", "88 ms", "0h 34m"),
         ("Hemp Farmer", ["SOLO"], "76561198000000005", "AFK", "52 ms", "64h 18m"),
         ("door camper 9000", ["SOLO"], "76561198000000006", "ONLINE", "120 ms", "12h 09m"),
         ("Bean Can Andy", ["TEAM: BRAVO"], "76561198000000007", "ONLINE", "33 ms", "88h 51m"),
         ("Tool Cupboard", ["TEAM: BRAVO"], "76561198000000008", "ONLINE", "47 ms", "55h 30m"),
         ("Satchel Sam", ["SOLO"], "76561198000000009", "AFK", "64 ms", "9h 12m"),
         ("Recycler Rick", ["NEW"], "76561198000000010", "ONLINE", "71 ms", "1h 05m"),
         ("Outpost Larry", ["NEW"], "76561198000000011", "ONLINE", "58 ms", "2h 40m"),
         ("Oil Rig Steve", ["TEAM: CHARLIE"], "76561198000000012", "ONLINE", "44 ms", "31h 07m"),
         ("Garage Gaz", ["TEAM: CHARLIE"], "76561198000000013", "ONLINE", "62 ms", "19h 55m"),
         ("Furnace Dave", ["SOLO"], "76561198000000014", "ONLINE", "37 ms", "40h 18m"),
         ("Cheater McGee", ["SOLO"], "76561198000000015", "BANNED", "-", "0h 12m"),
         ("Aimbot Andy", ["SOLO"], "76561198000000016", "BANNED", "-", "0h 41m")]
    rows_list(P)

PLUG = [("Server Manager", ["0.1.1", "BᴏᴛᴛʟᴇOꜰLᴇᴀɴ"], "ENABLED", "19 DEC", "184 KB"),
        ("Welcome Menu", ["0.1.7", "BᴏᴛᴛʟᴇOꜰLᴇᴀɴ"], "ENABLED", "19 DEC", "96 KB"),
        ("Skin Menu", ["0.2.1", "BᴏᴛᴛʟᴇOꜰLᴇᴀɴ"], "ENABLED", "19 DEC", "120 KB"),
        ("Auto Upgrade", ["0.7.4", "BᴏᴛᴛʟᴇOꜰLᴇᴀɴ"], "ENABLED", "19 DEC", "88 KB"),
        ("Box Sort", ["0.1.0", "BᴏᴛᴛʟᴇOꜰLᴇᴀɴ"], "ENABLED", "19 DEC", "64 KB"),
        ("Skip Night", ["0.1.5", "BᴏᴛᴛʟᴇOꜰLᴇᴀɴ"], "ENABLED", "19 DEC", "41 KB"),
        ("Image Library", ["2.0.62", "Absolut"], "ENABLED", "02 DEC", "52 KB"),
        ("Old Kits", ["1.0.3", "Reneb"], "ERROR", "11 NOV", "33 KB"),
        ("Remover Tool", ["4.3.41", "Reneb"], "DISABLED", "28 NOV", "77 KB")]

def page_plugins():
    subbar("Search plugins...")
    side("NAME", "FILTER", [("ENABLED", "7"), ("DISABLED", "1"), ("ERRORS", "1")],
         ["SHOW AUTHOR"], ["SHOW AUTHOR"], "ADD PLUGIN", "RELOAD ALL", "OPEN FOLDER")
    header(COLS("PLUGIN", "STATUS", "MODIFIED", "SIZE"))
    rows_list([(n, t, "", s, c3, c4) for n, t, s, c3, c4 in PLUG])

CONF = [("server.hostname", "My Rust Server | 2x | Weekly", "My Rust Server"), ("server.description", "Weekly wipe, Thursdays 7pm", "-"),
        ("server.maxplayers", "100", "50"), ("server.port", "28015", "28015"), ("rcon.port", "28016", "28016"),
        ("server.level", "Procedural Map", "Procedural Map"), ("server.worldsize", "4500", "3000"), ("server.seed", "12345", "random"),
        ("server.saveinterval", "300", "600"), ("server.tickrate", "30", "30"), ("fps.limit", "256", "256"),
        ("server.pve", "false", "false"), ("decay.scale", "0.5", "1"), ("server.headerimage", "set", "-"), ("server.url", "set", "-")]

def page_config():
    subbar("Search settings...")
    side("CHANGED", "CATEGORY", [("SERVER", "5"), ("NETWORK", "2"), ("WORLD", "3"), ("PERFORMANCE", "3"), ("GAMEPLAY", "2")],
         ["CHANGED ONLY"], [], "SAVE & RESTART", "OPEN FOLDER", "REFRESH")
    header(COLS("SETTING", "STATUS", "VALUE", "DEFAULT"))
    rows = [(k, [], "", "CHANGED" if v != d else "DEFAULT", v if len(v) < 17 else v[:15] + "…", d if len(d) < 10 else d[:8] + "…") for k, v, d in CONF]
    rows.sort(key=lambda q: q[3] != "CHANGED")
    rows_list(rows, rh=60, big=19)
    META_CUR["full"] = {k: v for k, v, d in CONF}

def page_wipes():
    subbar("Search wipes...")
    side("DATE", "FILTER", [("SCHEDULED", "2"), ("MAP WIPES", "5"), ("FULL WIPES", "2"), ("DONE", "5")],
         ["BACKUP BEFORE WIPE", "NEW SEED EACH WIPE", "WARN PLAYERS IN CHAT"], ["BACKUP BEFORE WIPE", "WARN PLAYERS IN CHAT"], "WIPE NOW", "SCHEDULE")
    header(COLS("WIPE", "STATUS", "DATE", "MAP SIZE"))
    rows_list([("Weekly map wipe", ["MAP", "NEW SEED"], "", "SCHEDULED", "THU 19:00", "4500"),
               ("Monthly full wipe", ["MAP", "BLUEPRINTS"], "", "SCHEDULED", "02 JAN 19:00", "4500"),
               ("Weekly map wipe", ["MAP", "SEED 88213"], "", "DONE", "12 DEC 19:00", "4500"),
               ("Weekly map wipe", ["MAP", "SEED 31877"], "", "DONE", "05 DEC 19:00", "4500"),
               ("Monthly full wipe", ["MAP", "BLUEPRINTS"], "", "DONE", "05 DEC 19:00", "4250"),
               ("Weekly map wipe", ["MAP", "SEED 77102"], "", "DONE", "28 NOV 19:00", "4250"),
               ("Weekly map wipe", ["MAP", "SEED 10443"], "", "DONE", "21 NOV 19:00", "4250")])

def page_backups():
    subbar("Search backups...")
    side("NEWEST", "FILTER", [("AUTOMATIC", "5"), ("MANUAL", "1"), ("BEFORE WIPE", "2")],
         ["INCLUDE PLUGINS"], ["INCLUDE PLUGINS"], "BACKUP NOW", "OPEN FOLDER")
    header(COLS("BACKUP", "STATUS", "SIZE", "AGE"))
    rows_list([("19 Dec 06:00", ["AUTOMATIC", "MAP + SAVES + PLUGINS"], "", "READY", "1.42 GB", "12h"),
               ("18 Dec 21:14", ["MANUAL", "MAP + SAVES"], "", "READY", "1.39 GB", "21h"),
               ("18 Dec 06:00", ["AUTOMATIC", "MAP + SAVES + PLUGINS"], "", "READY", "1.37 GB", "1d"),
               ("17 Dec 06:00", ["AUTOMATIC", "MAP + SAVES + PLUGINS"], "", "READY", "1.31 GB", "2d"),
               ("12 Dec 18:55", ["BEFORE WIPE", "EVERYTHING"], "", "READY", "2.10 GB", "7d"),
               ("05 Dec 18:55", ["BEFORE WIPE", "EVERYTHING"], "", "READY", "1.98 GB", "14d")])

# ---------------------------------------------------------------- settings (the Server Manager settings page)
sp = open(SM + "settings_page.py").read()
sp = re.sub(r'cats = \[.*?\]\n', 'cats = list(SETTINGS)\n', sp, flags=re.S)
sp = sp[:sp.index("DESC = {")].replace('COLOUR CODE, E.G. #AA4735 (THEME COLOUR: CUSTOM)', 'E.G. #AA4735')
sp = sp.replace('"sm.tab settings" + ("" if c == "GENERAL" else "." + _slug(c))', '"sm.tab settings." + _slug(c)')
assert 'sm.tab settings." + _slug(c)' in sp
exec(sp)
DESC = {
    "START WITH WINDOWS": "Opens Rust Server when you log in to Windows.",
    "MINIMISE TO TRAY": "Closing the window keeps the app (and your servers) running in the system tray.",
    "START SERVERS ON LAUNCH": "Starts every server that was running when the app was last closed.",
    "CONFIRM DANGEROUS ACTIONS": "Asks before stopping, wiping, restoring a backup or banning.",
    "THEME COLOUR": "The accent colour used for tabs, buttons and side panels. Same colours as the plugins.",
    "CUSTOM COLOUR": "Your own accent colour as a hex code. Used when THEME COLOUR is CUSTOM.",
    "WINDOW SIZE": "How big the app window opens.",
    "SERVERS FOLDER": "Where each server's files, saves and plugins are kept.",
    "DEFAULT FRAMEWORK": "What new servers are set up with: Oxide (uMod), Carbon, or plain vanilla.",
    "OPEN FIREWALL PORTS": "Adds Windows Firewall rules for each server's game, query and RCON ports.",
    "UPDATE ON START": "Every time a server starts (or restarts) it is updated first: SteamCMD downloads any new Rust build, then Oxide or Carbon is put back on top.",
    "VALIDATE FILES": "Also checks every server file against Steam when updating. Slower, but fixes broken files.",
    "AUTO UPDATE APP": "Rust Server checks GitHub for a new version of this app and downloads it in the background. You are asked before it installs.",
    "CHECK FOR APP UPDATE": "Checks GitHub for a new version of Rust Server right now.",
    "UPDATE FRAMEWORK": "Keeps Oxide or Carbon up to date when Rust updates.",
    "DAILY RESTART": "Restarts the server once a day.",
    "RESTART TIME": "When the daily restart happens.",
    "RESTART WARNING": "How long before a restart players are warned in chat.",
    "SAVE BEFORE RESTART": "Runs server.save before every restart or stop.",
    "RESTART IF CRASHED": "Starts the server again if it closes on its own.",
    "AUTO BACKUP": "Makes a backup of every server on a timer.",
    "BACKUP EVERY": "How often an automatic backup is made.",
    "BACKUPS KEPT": "Older backups are deleted after this many.",
    "BACKUP BEFORE WIPE": "Always makes a full backup before any wipe.",
    "DESKTOP NOTIFICATIONS": "Windows pop-ups when a server starts, stops, crashes or needs an update.",
    "DISCORD WEBHOOK": "Paste a Discord webhook link to get crashes, restarts and wipes posted to a channel.",
    "LANGUAGE": "The language of the app.",
    "BACKGROUND IMAGE": "Shows the Rust artwork behind the app. Turn it off for a plain dark background.",
    "DATE FORMAT": "How dates are shown.",
    "24 HOUR CLOCK": "Shows times as 18:00 instead of 6:00 PM.",
}
SETTINGS = {
    "GENERAL": [("START WITH WINDOWS", "toggle", "OFF"), ("MINIMISE TO TRAY", "toggle", "ON"), ("START SERVERS ON LAUNCH", "toggle", "ON"),
                ("CONFIRM DANGEROUS ACTIONS", "toggle", "ON")],
    "APPEARANCE": [("THEME COLOUR", "drop", ["RED", "GREEN", "BLUE", "ORANGE", "YELLOW", "PURPLE", "PINK", "TEAL", "GREY", "CUSTOM"]),
                   ("CUSTOM COLOUR", "input", "#AA4735"), ("BACKGROUND IMAGE", "toggle", "ON"), ("WINDOW SIZE", "slider", (70, 100, 80, 0, "%"))],
    "SERVERS": [("SERVERS FOLDER", "input", "C:\\RustServer\\servers"), ("DEFAULT FRAMEWORK", "drop", ["OXIDE (UMOD)", "CARBON", "VANILLA"]),
                ("OPEN FIREWALL PORTS", "toggle", "ON")],
    "UPDATES": [("UPDATE ON START", "toggle", "ON"), ("VALIDATE FILES", "toggle", "OFF"), ("UPDATE FRAMEWORK", "toggle", "ON"),
                ("AUTO UPDATE APP", "toggle", "ON"), ("CHECK FOR APP UPDATE", "action", "CHECK NOW")],
    "RESTARTS": [("DAILY RESTART", "toggle", "ON"), ("RESTART TIME", "drop", ["06:00", "04:00", "12:00", "18:00"]),
                 ("RESTART WARNING", "slider", (1, 15, 5, 0, "m")), ("SAVE BEFORE RESTART", "toggle", "ON"), ("RESTART IF CRASHED", "toggle", "ON")],
    "BACKUPS": [("AUTO BACKUP", "toggle", "ON"), ("BACKUP EVERY", "drop", ["24 HOURS", "12 HOURS", "6 HOURS"]),
                ("BACKUPS KEPT", "slider", (1, 30, 10, 0, "")), ("BACKUP BEFORE WIPE", "toggle", "ON")],
    "NOTIFICATIONS": [("DESKTOP NOTIFICATIONS", "toggle", "ON"), ("DISCORD WEBHOOK", "input", "https://discord.com/api/webhooks/...")],
    "LANGUAGE": [("LANGUAGE", "drop", ["ENGLISH", "DEUTSCH", "FRANCAIS", "ESPANOL"]), ("DATE FORMAT", "drop", ["DD/MM/YYYY", "MM/DD/YYYY", "YYYY-MM-DD"]),
                 ("24 HOUR CLOCK", "toggle", "ON")],
}

# ---------------------------------------------------------------- RustServer.exe setup (same layout as the settings page)
STEPS = ["WELCOME", "LICENCE", "LOCATION", "COMPONENTS", "INSTALLING", "ALL DONE"]
SDESC = {
    "WELCOME": ("WELCOME", "This installs Rust Server: a Windows app that downloads, runs and looks after Rust dedicated servers on this PC.\n\nEverything below is checked first. Press NEXT to carry on."),
    "LICENCE": ("LICENCE", "Read the licence. I ACCEPT is set to YES; set it to NO and setup can't carry on.\n\nRust and SteamCMD are made by Facepunch and Valve and have their own terms."),
    "LOCATION": ("LOCATION", "Pick where Rust Server and your servers are kept. Each server needs about 9 GB, plus room for saves and backups."),
    "COMPONENTS": ("COMPONENTS", "Pick what gets installed. The framework can be changed for each server later. Oxide and Carbon can't both run on one server, so you pick one."),
    "INSTALLING": ("INSTALLING", "Downloading and setting everything up. The Rust server download is about 9 GB, so this can take a while."),
    "ALL DONE": ("ALL DONE", "Rust Server is installed. Press FINISH to open it and add your first server."),
}
def setup_page(n):
    CAT = STEPS[n - 1]
    shell(str(n), setup=True)
    L, R_ = 440, 1432; RW = R_ - L
    panel(ROOT, SIDE, rect(0, 70, 400, 1080))
    sb = panel(ROOT, FILT, rect(64, 110, 360, 156), "SM.Sort")
    text(sb, "RUSTSERVER.EXE", 16, local(18, 0, 180, 46, 296, 46), "MiddleLeft", TEXT)
    text(sb, "v0.2.2", 12, local(180, 0, 282, 46, 296, 46), "MiddleRight", MUTED)
    y = 194
    for i, c in enumerate(STEPS):
        on, done = i == n - 1, i < n - 1
        r = panel(ROOT, GREEN if on else FILT, rect(64, y, 360, y + 50), "SM.Step." + c)
        bx = panel(r, GREEN if done else ("0 0 0 0.25" if on else CHK), local(16, 17, 32, 33, 296, 50))
        if done:
            els.append({"name": name("SM.Tick"), "parent": bx, "components": [
                {"type": "UnityEngine.UI.RawImage", "png": "{TICK_ID}", "color": "1 1 1 1"}, local(2, 2, 14, 14, 16, 16)]})
        text(r, c, 15, local(48, 0, 220, 50, 296, 50), "MiddleLeft", WHITE if on else TEXT)
        text(r, "DONE" if done else ("%d / 6" % (i + 1)), 12, local(220, 0, 284, 50, 296, 50), "MiddleRight", GREENTX if on else MUTED)
        y += 52
    button(ROOT, SUBBG, rect(64, 948, 236, 992), "BACK", 17, TEXT if n > 1 else MUTED, "rs.back")
    button(ROOT, SUBBG, rect(240, 948, 360, 992), "CANCEL", 17, TEXT, "rs.cancel")
    button(ROOT, YELLOW, rect(64, 996, 360, 1040), {4: "INSTALL", 5: "PLEASE WAIT", 6: "FINISH"}.get(n, "NEXT"), 17, "0.18 0.13 0.04 1", "rs.next")
    text(ROOT, CAT, 34, rect(456, 104, 1200, 160), "MiddleLeft", WHITE)

    def row(y, label, kind, val, nm=None):
        r = panel(ROOT, "0 0 0 0.28" if round((y - 166) / 62) % 2 == 0 else "0 0 0 0.33", rect(L, y, R_, y + 60), nm or "SM.Row." + label)
        text(r, label, 18, local(16, 0, 600, 60, RW, 60), "MiddleLeft", TEXT)
        cx1, cx2 = RW - 306, RW - 6
        key = "setup." + _slug(label)
        if kind == "check":
            v, st = val
            text(r, v, 16, local(cx1 - 400, 0, cx1 - 14, 60, RW, 60), "MiddleRight", MUTED, bold=False)
            bg, tx = stc(st)
            b = panel(r, bg, local(cx1, 10, cx2, 50, RW, 60), "SM.Check." + label)
            text(b, st, 18, local(0, 0, 300, 40, 300, 40), "MiddleCenter", tx)
        elif kind == "toggle":
            on = val == "ON"
            button(r, CHK if on else "0.07 0.08 0.09 0.95", local(cx1, 10, cx2, 50, RW, 60), val, 18, WHITE if on else MUTED, "sm.toggle " + key)
        elif kind == "input":
            b = panel(r, "0.07 0.08 0.09 0.95", local(cx1, 10, cx2, 50, RW, 60))
            els.append({"name": name("SM.Input"), "parent": b, "components": [
                {"type": "UnityEngine.UI.InputField", "text": val, "fontSize": 16, "font": "robotocondensed-regular.ttf", "align": "MiddleLeft",
                 "color": WHITE, "characterLimit": 64, "command": "sm.set " + key}, local(14, 0, 210, 40, 300, 40)]})
            button(b, "0.28 0.32 0.36 1", local(220, 0, 300, 40, 300, 40), "BROWSE", 14, TEXT, "rs.browse")
        elif kind == "drop":
            b = panel(r, "0.07 0.08 0.09 0.95", local(cx1, 10, cx2, 50, RW, 60))
            opts = "|".join(val)
            for x1, x2, cmd, img in ((0, 40, "sm.cycleb", "{ARRL_ID}"), (260, 300, "sm.cycle", "{ARRR_ID}")):
                ab = button(b, "0.28 0.32 0.36 1", local(x1, 0, x2, 40, 300, 40), "", 18, TEXT, "%s %s %s" % (cmd, key, opts))
                els.pop()
                els.append({"name": name("SM.Arrow"), "parent": ab, "components": [
                    {"type": "UnityEngine.UI.RawImage", "png": img, "color": "1 1 1 1"}, local(10, 10, 30, 30, 40, 40)]})
            els.append({"name": "SM.CycV." + key, "parent": b, "components": [
                {"type": "UnityEngine.UI.Text", "text": val[0], "fontSize": 18, "font": "robotocondensed-bold.ttf",
                 "align": "MiddleCenter", "color": WHITE}, local(40, 0, 260, 40, 300, 40)]})

    items = []
    if CAT == "WELCOME":
        items = [("OPERATING SYSTEM", "check", ("Windows 11 64-bit", "PASSED")), ("MEMORY", "check", ("32 GB  ·  needs 12 GB", "PASSED")),
                 ("FREE SPACE ON C:", "check", ("412 GB  ·  needs 20 GB", "PASSED")), ("INTERNET", "check", ("Connected", "PASSED")),
                 ("VISUAL C++ RUNTIME", "check", ("Already on this PC", "INSTALLED")), ("STEAMCMD", "check", ("Downloaded during setup", "DOWNLOAD"))]
    elif CAT == "LICENCE":
        box = panel(ROOT, "0 0 0 0.28", rect(L, 166, R_, 784))
        text(box, "RUST SERVER  ·  END USER LICENCE\n\n"
                  "1.  Rust Server is free to use on any number of your own PCs.\n"
                  "2.  It downloads the Rust dedicated server through Valve's SteamCMD. Rust is made by Facepunch Studios and is covered by their own terms.\n"
                  "3.  Oxide (uMod) and Carbon are separate projects with their own licences. Rust Server only downloads and installs them for you.\n"
                  "4.  Plugins by BᴏᴛᴛʟᴇOꜰLᴇᴀɴ that come with this installer may only be used on servers you run.\n"
                  "5.  Rust Server opens firewall ports only if you allow it, and only the ports your servers use.\n"
                  "6.  Rust Server is provided as is. Keep backups of anything you care about.",
             17, local(24, 20, RW - 24, 598, RW, 618), "UpperLeft", TEXT, bold=False)
        row(804, "I ACCEPT THE LICENCE", "drop", ["YES", "NO"])
    elif CAT == "LOCATION":
        items = [("RUST SERVER FOLDER", "input", "C:\\RustServer"), ("SERVERS FOLDER", "input", "C:\\RustServer\\servers"),
                 ("SPACE NEEDED", "check", ("About 9.4 GB  ·  412 GB free", "PASSED")),
                 ("DESKTOP SHORTCUT", "toggle", "ON"), ("START MENU SHORTCUT", "toggle", "ON"), ("START WITH WINDOWS", "toggle", "OFF")]
    elif CAT == "COMPONENTS":
        items = [("RUST SERVER APP", "check", ("12 MB", "REQUIRED")), ("STEAMCMD", "check", ("4 MB  ·  downloads Rust", "REQUIRED")),
                 ("RUST DEDICATED SERVER", "toggle", "ON"), ("MODDING FRAMEWORK", "drop", ["OXIDE (UMOD)", "CARBON", "NONE (VANILLA)"]),
                 ("BᴏᴛᴛʟᴇOꜰLᴇᴀɴ PLUGINS", "toggle", "ON"), ("FIREWALL RULES", "toggle", "ON"), ("FIRST SERVER MAP", "drop", ["PROCEDURAL 3500", "PROCEDURAL 4500", "CRAGGY ISLAND", "BARREN"])]
    elif CAT == "INSTALLING":
        r = panel(ROOT, "0 0 0 0.28", rect(L, 166, R_, 226))
        els.append({"name": "SM.ProgT", "parent": r, "components": [
            {"type": "UnityEngine.UI.Text", "text": "Starting...", "fontSize": 18, "font": "robotocondensed-bold.ttf",
             "align": "MiddleLeft", "color": TEXT}, local(16, 0, 600, 60, RW, 60)]})
        els.append({"name": "SM.ProgP", "parent": r, "components": [
            {"type": "UnityEngine.UI.Text", "text": "0%", "fontSize": 18, "font": "robotocondensed-bold.ttf",
             "align": "MiddleRight", "color": WHITE}, local(RW - 120, 0, RW - 16, 60, RW, 60)]})
        tr = panel(ROOT, CHK, rect(L, 230, R_, 238))
        els.append({"name": "SM.ProgFill", "parent": tr, "components": [
            {"type": "UnityEngine.UI.Image", "color": RED},
            {"type": "RectTransform", "anchormin": "0 0", "anchormax": "0 1", "offsetmin": "0 0", "offsetmax": "0 0"}]})
        els.append({"name": "SM.SetupLog", "parent": ROOT, "components": [
            {"type": "UnityEngine.UI.ScrollView", "vertical": True, "horizontal": False, "movementType": "Clamped",
             "contentTransform": {"anchormin": "0 1", "anchormax": "1 1", "offsetmin": "0 -10", "offsetmax": "0 0"}},
            rect(L, 258, R_, 980)]})
    elif CAT == "ALL DONE":
        items = [("RUST SERVER APP", "check", ("C:\\RustServer", "INSTALLED")), ("RUST DEDICATED SERVER", "check", ("Build 19385210", "INSTALLED")),
                 ("OXIDE (UMOD)", "check", ("2.0.6435", "INSTALLED")), ("BᴏᴛᴛʟᴇOꜰLᴇᴀɴ PLUGINS", "check", ("6 plugins", "INSTALLED")),
                 ("FIREWALL RULES", "check", ("UDP 28015 + 28017", "DONE")), ("OPEN RUST SERVER NOW", "toggle", "ON")]
    y = 166
    for label, kind, val in items:
        row(y, label, kind, val); y += 62
    panel(ROOT, "1 1 1 0.06", rect(1466.75, 110, 1469.25, 980))
    panel(ROOT, RED, rect(1466.75, 110, 1469.25, 980))
    t, d = SDESC[CAT]
    text(ROOT, t, 28, rect(1520, 126, 1856, 170), "MiddleLeft", WHITE)
    text(ROOT, d, 16, rect(1520, 178, 1856, 520), "UpperLeft", TEXT, bold=False)

# ---------------------------------------------------------------- build
pages, META = {}, {}
plan = [("home", "HOME", page_home), ("console", "CONSOLE", page_console), ("players", "PLAYERS", page_players),
        ("plugins", "PLUGINS", page_plugins), ("config", "CONFIG", page_config), ("wipes", "WIPES", page_wipes),
        ("backups", "BACKUPS", page_backups)]
plan += [("settings" + ("" if c == "GENERAL" else "." + _slug(c)), "SETTINGS", (lambda c=c: settings_cat(c, SETTINGS[c]))) for c in SETTINGS]
plan.insert(8, ("settings.general", "SETTINGS", lambda: settings_cat("GENERAL", SETTINGS["GENERAL"])))
for key, act, fn in plan:
    els.clear(); META_CUR = {}; shell(act); fn()
    pages[key] = list(els); META[key] = dict(META_CUR, kind=key.split(".")[0])
for i in range(1, 7):
    els.clear(); META_CUR = {}; setup_page(i)
    pages["setup%d" % i] = list(els); META["setup%d" % i] = {"kind": "setup", "step": i}

CM = json.load(open(SM + "colour_map.json"))
for _els in pages.values():
    for _el in _els:
        for _c in _el.get("components", []):
            if isinstance(_c, dict) and _c.get("color") in CM: _c["color"] = CM[_c["color"]]
APP = os.environ.get("APP") == "1"
demo = open("/home/claude/rsl/rs_demo.js").read()
if APP: demo = demo[:demo.index("// ---------- server tabs (sub bar)")] + open("/home/claude/rsl/rs_app.js").read()
_sm = open(SM + "demo.js").read().split("\n")
_a = next(i for i, l in enumerate(_sm) if l.startswith("function closeModal")); _b = next(i for i, l in enumerate(_sm) if l.startswith("function confirmDo"))
demo = demo.replace("/*MODAL*/", "\n".join(_sm[_a:_b + 4]))
for o, n_ in CM.items(): demo = demo.replace("'" + o + "'", "'" + n_ + "'")

b64 = lambda f: base64.b64encode(open(SM + f, "rb").read()).decode()
html = open(SM + "preview_template.html").read()
# demo bar instead of the plugin preview's HUD (the 'showbg' box stays, hidden, because the renderer uses it)
html = re.sub(r'<div id="hud">.*?</div>', '<div id="hud"><button class="hb" data-go="setup1">1. RUSTSERVER.EXE SETUP</button>'
              '<button class="hb" data-go="home">2. THE APP</button><span style="margin-left:12px">Design demo, nothing is installed</span>'
              '<input type="checkbox" id="showbg" checked style="display:none"></div>', html, count=1, flags=re.S)
html = html.replace("<title>Server Manager - Design Preview</title>", "<title>Rust Server - Design Demo</title>")
html = html.replace("#hud label{", "#hud .hb{background:#2a2a2a;color:#ddd;border:0;font:700 13px 'Roboto Condensed';padding:5px 10px;margin:0 3px;cursor:pointer}#hud .hb.on{background:rgb(var(--acc,170,71,53));color:#fff}#hud label{")
html = (html.replace("__LANG__", open(SM + "lang/lang.json", encoding="utf-8").read())
        .replace("__LAYOUT__", json.dumps(pages, separators=(",", ":"))).replace("__META__", json.dumps(META))
        .replace("__ICONS__", "{}").replace("__DEMO__", demo)
        .replace("__LOGO__", b64("logo.png")).replace("__GEAR__", b64("gear.png")).replace("__MENUBGBLUR__", b64("menubg_blur.jpg"))
        .replace("__STARON__", b64("star_on.png")).replace("__STAROFF__", b64("star_off.png")).replace("__XMARK__", b64("xmark.png"))
        .replace("__TICK__", b64("tick.png")).replace("__ARRL__", b64("arr_l.png")).replace("__ARRR__", b64("arr_r.png"))
        .replace("__CHEV__", b64("chev.png")).replace("__MENUBG__", b64("menubg.jpg")).replace("__BG__", b64("menubg_blur.jpg")))
html = html.replace("#bg{position:absolute;inset:0;", "#bg{position:absolute;inset:0;filter:brightness(.32) saturate(.7);")
html = html.replace("let cur='home'", "let cur='setup1'")
if APP:
    html = re.sub(r'<div id="hud">.*?</div>', '<div id="hud" style="display:none"><input type="checkbox" id="showbg" checked></div>', html, count=1, flags=re.S)
    html = html.replace("<script>", "<script>window.APP=1;", 1)
    open("/home/claude/rsapp/ui/index.html", "w").write(html)
else:
    open("/home/claude/rsl/Rust Server Demo.html", "w").write(html)
print("ok", {k: len(v) for k, v in pages.items()})
