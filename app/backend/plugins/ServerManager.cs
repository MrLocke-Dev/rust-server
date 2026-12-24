// Server Manager - by BᴏᴛᴛʟᴇOꜰLᴇᴀɴ (works on Oxide/uMod and Carbon)
// Built from the same layout as "Server Manager Preview.html": every change goes into both.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json;
using Oxide.Core;
using Oxide.Core.Plugins;
using Oxide.Game.Rust.Cui;
using UnityEngine;

namespace Oxide.Plugins
{
    [Info("Server Manager", "BᴏᴛᴛʟᴇOꜰLᴇᴀɴ", "0.1.8")]
    [Description("All-in-one admin menu with a Rust main-menu style UI")]
    public class ServerManager : RustPlugin
    {

        #region Constants

        private const string PermUse = "servermanager.use";
        private const string UiMain = "SM.Main";
        private const string UiModal = "SM.Modal";
        // each page has its own layer (SM.Page.<page>); all are built when the menu opens and then only shown or hidden
        private string buildPage = "home";
        private string UiPage => "SM.Page." + buildPage;
        private const string UiLaunch = "SM.Launch";   // small SM button under the first hotbar slot while the menu is closed
        private const string UiRoot = "SM.Root";     // full-screen root; SM.Main is the menu box inside it (smaller when not fullscreen)     // page content layer, replaced on its own
        private const float W = 1920f, H = 1080f;
        private const int MaxRows = 100;          // biggest list we draw at once (keeps the UI packet small)

        // shared palette (same values as the preview)
        // RED, REDDARK and SIDEBAR follow the ACCENT COLOUR setting (see ApplyAccent)
        private static string RED = "0.80 0.25 0.16 0.95", REDDARK = "0.60 0.19 0.13 0.92", SIDEBAR = "0.28 0.09 0.07 0.40";
        private static readonly float[][] AccentRgb = { new[] { 0.667f, 0.278f, 0.208f }, new[] { 0.365f, 0.447f, 0.220f }, new[] { 0.16f, 0.44f, 0.80f }, new[] { 0.80f, 0.42f, 0.12f }, new[] { 0.80f, 0.63f, 0.15f }, new[] { 0.48f, 0.30f, 0.72f }, new[] { 0.75f, 0.30f, 0.50f }, new[] { 0.13f, 0.56f, 0.53f }, new[] { 0.42f, 0.44f, 0.47f } };   // Rust's red and green
        // theme colours: RED, GREEN, BLUE, ORANGE, YELLOW, PURPLE, PINK, TEAL, GREY, then CUSTOM (your own colour code, e.g. #AA4735)
        private static float[] HexRgb(string h)
        {
            h = (h ?? "").Trim().TrimStart('#'); int v;
            if (h.Length != 6 || !int.TryParse(h, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v)) return null;
            return new[] { ((v >> 16) & 255) / 255f, ((v >> 8) & 255) / 255f, (v & 255) / 255f };
        }
        private static string HexOk(string h) { var c = HexRgb(h); return c == null ? null : "#" + ((h ?? "").Trim().TrimStart('#')).ToUpperInvariant(); }
        private float[] ThemeRgb(int i, string custom) => i >= AccentRgb.Length ? (HexRgb(custom) ?? AccentRgb[0]) : AccentRgb[Mathf.Clamp(i, 0, AccentRgb.Length - 1)];
        private void ApplyAccent()
        {
            var c = ThemeRgb(CI("accent_colour"), CS("custom_colour"));
            Func<float, string> f = v => Fm(Mathf.Clamp01(v));
            RED = f(c[0]) + " " + f(c[1]) + " " + f(c[2]) + " 0.95";
            REDDARK = f(c[0] * 0.75f) + " " + f(c[1] * 0.75f) + " " + f(c[2] * 0.75f) + " 0.92";
            SIDEBAR = f(c[0] * 0.35f) + " " + f(c[1] * 0.35f) + " " + f(c[2] * 0.35f) + " 0.40";
        }
        // colour of the side-panel fade: a darker shade of the accent colour (its strength is in the picture)
        private string SideTint() { var c = ThemeRgb(CI("accent_colour"), CS("custom_colour")); return Fm(c[0] * 0.265f) + " " + Fm(c[1] * 0.265f) + " " + Fm(c[2] * 0.265f) + " 1"; }   // Rust: (45, 18, 15) at the bottom
        // accent colour, solid (for tinting gradient pictures) or as a darker shade
        private string AccentTint() { var c = ThemeRgb(CI("accent_colour"), CS("custom_colour")); return Fm(c[0]) + " " + Fm(c[1]) + " " + Fm(c[2]) + " 1"; }
        private string AccentShade(float k) { var c = ThemeRgb(CI("accent_colour"), CS("custom_colour")); return Fm(c[0] * k) + " " + Fm(c[1] * k) + " " + Fm(c[2] * k) + " 1"; }
        private const string SORTBOX = "0.17 0.19 0.21 0.80";   // same as the category / filter rows (SIDEROW)
        private const string TOPBAR = "0.10 0.12 0.14 0.90",
            GREEN = "0.42 0.56 0.16 1", GREENTX = "0.80 0.92 0.50 1", ROW = "0.19 0.23 0.28 0.92", PILL = "0.28 0.32 0.36 1",
            PILLTX = "0.70 0.72 0.74 1", GREY = "0.17 0.19 0.21 0.95", SIDEROW = "0.17 0.19 0.21 0.80", TEXT = "0.87 0.86 0.84 1",
            MUTED = "0.60 0.62 0.64 1", BRIGHT = "0.95 0.95 0.95 1", YELLOW = "0.91 0.66 0.17 1", YELLOWTX = "0.18 0.13 0.04 1",
            BTN = "0.25 0.29 0.34 1", CHK = "0.35 0.37 0.39 1", BOX = "0.07 0.08 0.09 0.95", ROWA = "0.13 0.15 0.17 0.72",
            ROWB = "0.11 0.13 0.15 0.72",
            // list rows: like Rust's server list, a dark see-through layer (so rows get darker down the list with the page), every other row a shade darker, a lighter line on top
            LROWA = "0 0 0 0.28", LROWB = "0 0 0 0.33", ROWLINE = "0 0 0 0.15", HEADER = "0.06 0.07 0.08 0.92",
            WARNBG = "0.55 0.40 0.10 1", WARNTX = "0.98 0.85 0.55 1", DOTGOOD = "0.45 0.75 0.25 1", DOTWARN = "0.85 0.62 0.15 1",
            DOTOFF = "0.40 0.42 0.45 1", BADTX = "0.95 0.85 0.82 1", BLUR = "assets/content/ui/uibackgroundblur.mat";

        #endregion

        #region Config (the SETTINGS page)

        private Dictionary<string, object> cfg = new Dictionary<string, object>();

        // key -> default; keys match the preview ("settings.<name>")
        private static readonly Dictionary<string, object> CfgDefaults = new Dictionary<string, object>
        {
            ["open_command"] = 0, ["show_sm_button"] = false, ["sm_button_slot"] = 0, ["background_image"] = true, 
            ["show_latest_reports"] = true, ["players_per_page"] = 60f, ["auto_refresh"] = true, ["refresh_interval"] = 5f,
            ["confirm_dangerous_actions"] = true, ["log_admin_actions"] = true, ["announce_admin_join"] = false,
            ["accent_colour"] = 0, ["fullscreen"] = false, ["menu_size"] = 80f, ["blur_top_bar_on_home"] = true,
            ["show_quick_actions"] = true, ["reports_shown"] = 4f,
            ["default_sort"] = 0, ["show_steam_ids"] = true, ["show_sleepers"] = true, ["high_ping_warning"] = 150f,
            ["show_hook_times"] = true, ["slow_hook_warning"] = 0.5f,
            ["default_group"] = 0, ["confirm_revoke"] = true, ["show_inherited"] = true,
            ["confirm_restart"] = true, ["restart_warning"] = 5f, ["backup_before_wipe"] = true, ["save_before_restart"] = true,
            ["required_permission"] = 0, ["hide_staff_in_player_list"] = false, ["staff_chat_tag"] = 0,
            ["new_report_alert"] = true, ["alert_sound"] = true, ["discord_webhook"] = "", ["logo_image"] = "", ["custom_background"] = "",
            ["language"] = 0, ["date_format"] = 0, ["24_hour_clock"] = true,
            ["chat_icon"] = "0", ["chat_prefix"] = "[Server Manager]", ["custom_colour"] = "#AA4735",
            ["debug_mode"] = false, ["ui_update_rate"] = 2f,
        };

        protected override void LoadDefaultConfig() => Config.WriteObject(new Dictionary<string, object>(CfgDefaults), true);

        private void LoadCfg()
        {
            try { cfg = Config.ReadObject<Dictionary<string, object>>() ?? new Dictionary<string, object>(); }
            catch { cfg = new Dictionary<string, object>(); }
            foreach (var kv in CfgDefaults) if (!cfg.ContainsKey(kv.Key)) cfg[kv.Key] = kv.Value;
            foreach (var k in ChatKeys) if (!cfg.ContainsKey("msg: " + k)) cfg["msg: " + k] = k;   // every chat message, editable here or on SETTINGS > CHAT
            SaveCfg();
        }

        private void SaveCfg() => Config.WriteObject(cfg, true);
        private bool CB(string k) { object v; return cfg.TryGetValue(k, out v) && v is bool ? (bool)v : Convert.ToBoolean(cfg.TryGetValue(k, out v) ? v : CfgDefaults[k]); }
        private float CF(string k) { object v; return Convert.ToSingle(cfg.TryGetValue(k, out v) ? v : CfgDefaults[k], CultureInfo.InvariantCulture); }
        private int CI(string k) { object v; return Convert.ToInt32(cfg.TryGetValue(k, out v) ? v : CfgDefaults[k], CultureInfo.InvariantCulture); }
        // chat messages: "msg: <default text>" in the config holds your own text; {words} are filled in
        private static readonly string[] ChatKeys =
        {
            "You don't have permission to use this.",
            "Inside a tab or category, items are sorted by name.",
            "Message was empty.",
            "\"{item}\" is not a known item shortname.",
            "All settings reset.",
            "{player} has no sleeper on the map.",
            "You have been muted by staff.",
            "You have been unmuted.",
            "Note was empty.",
            "Give a reason for the warning.",
            "<color=#e8a92b>Warning from staff:</color> {reason}",
            "Server Manager can't reload itself from its own menu.",
            "{plugin} is already enabled.",
            "Server Manager can't disable itself.",
            "{plugin} is already disabled.",
            "Config file: {plugin}.json in your config folder (oxide/config or carbon/configs)",
            "{group} already has {permission}.",
            "{group} doesn't have {permission}.",
            "No name given.",
            "Group \"{group}\" already exists.",
            "Permissions are saved automatically.",
            "Group \"{group}\" doesn't exist.",
            "DEFAULT, MOD and ADMIN can't be removed.",
            "Couldn't remove \"{group}\".",
            "Type the minutes (1 to 1440), or default.",
            "Note deleted.",
            "No players to add.",
            "<color=#e8a92b>Warning from staff:</color> please follow the server rules.",
            "You are muted.",
            "New report: {reporter} reported {player} ({reason}).",
        };
        // a chat message can be turned off (its ON / OFF button in SETTINGS > CHAT)
        private bool MsgOff(string def) { object o; return cfg.TryGetValue("off: " + def, out o) && o is bool && (bool)o; }
        private string MsgText(string def) { object o; var t = cfg.TryGetValue("msg: " + def, out o) ? Convert.ToString(o) : null; return string.IsNullOrEmpty(t) ? def : t; }
        private string Cm(string def, params object[] kv)
        {
            if (MsgOff(def)) return "";   // turned off in SETTINGS > CHAT: not sent
            object o; var t = cfg.TryGetValue("msg: " + def, out o) ? Convert.ToString(o) : null; if (string.IsNullOrEmpty(t)) t = def;
            for (var i = 0; i + 1 < kv.Length; i += 2) t = t.Replace("{" + kv[i] + "}", Convert.ToString(kv[i + 1]));
            return t;
        }
        private string CS(string k) { object v; return Convert.ToString(cfg.TryGetValue(k, out v) ? v : CfgDefaults[k]); }

        #endregion

        #region Saved data

        private class HistEntry { public string Date, What, Why, By; }
        private class PlayerRec
        {
            public string Name = "";
            public double FirstSeen, LastSeen, PlaySeconds;
            public bool Muted;
            public List<HistEntry> History = new List<HistEntry>();
        }
        private class LogEntry { public string Type, Text, Detail, Target, By; public double At; }
        private class Report { public string Reporter, ReporterId, Target, TargetId, Reason, Message, Status = "OPEN"; public double At; }
        private class StoredData
        {
            public Dictionary<string, PlayerRec> Players = new Dictionary<string, PlayerRec>();
            public List<LogEntry> Log = new List<LogEntry>();
            public List<Report> Reports = new List<Report>();
            public Dictionary<string, List<string>> Favourites = new Dictionary<string, List<string>>();
            public Dictionary<string, Dictionary<string, double>> Recent = new Dictionary<string, Dictionary<string, double>>();
            public List<string> KnownItems = new List<string>();
            public List<string> NewItems = new List<string>();
            public Dictionary<string, string> ConvarOriginal = new Dictionary<string, string>();
            public Dictionary<string, List<string>> PermSnapshot = new Dictionary<string, List<string>>();   // every group's permissions when Server Manager was first installed (RESET ALL)
            public List<string> DisabledPlugins = new List<string>();
            public List<string> GroupOrder = new List<string>();
            public Dictionary<string, LootTable> Loot = new Dictionary<string, LootTable>();   // SERVER > LOOT: your table per container
            public Dictionary<string, float> Gather = new Dictionary<string, float>();        // SERVER > RESOURCES: "source|item" -> multiplier
            public bool LootRefill = true, GatherBonus = true;
            public Dictionary<string, int> Stacks = new Dictionary<string, int>();                // SERVER > STACKS: item short name -> stack size
            public float DayLength, NightLength;   // real minutes of day / night; 0 = Rust's normal cycle   // order groups were added in, so new ones go on the right
        }
        private StoredData data = new StoredData();

        private void LoadData()
        {
            try { data = Interface.Oxide.DataFileSystem.ReadObject<StoredData>(Name) ?? new StoredData(); }
            catch { data = new StoredData(); }
        }
        private void SaveData() => Interface.Oxide.DataFileSystem.WriteObject(Name, data);

        private static double Now => DateTime.UtcNow.Subtract(new DateTime(1970, 1, 1)).TotalSeconds;
        private static string Ago(double at)
        {
            var s = Now - at;
            if (s < 60) return "Just now";
            if (s < 3600) return (int)(s / 60) + "m ago";
            if (s < 86400) return (int)(s / 3600) + "h ago";
            return (int)(s / 86400) + "d ago";
        }
        private PlayerRec Rec(string id, string name = null)
        {
            PlayerRec r;
            if (!data.Players.TryGetValue(id, out r)) data.Players[id] = r = new PlayerRec { FirstSeen = Now, LastSeen = Now };
            if (!string.IsNullOrEmpty(name)) r.Name = name;
            return r;
        }

        #endregion

        #region Images (sent to players from the server, no web links needed)

        private readonly Dictionary<string, string> img = new Dictionary<string, string>();   // key -> FileStorage id

        // category tabs and filter rows stay flat (no button gradient)
        private string FlatBtn(Ui ui, string parent, string color, Dictionary<string, object> rect, string label, int size, string tcolor, string cmd, string name = null)
        { Ui.Flat = true; try { return ui.Button(parent, color, rect, label, size, tcolor, cmd, name); } finally { Ui.Flat = false; } }
        private void StoreImages()
        {
            foreach (var kv in Images)
            {
                try
                {
                    var bytes = Convert.FromBase64String(kv.Value);
                    var type = kv.Key.StartsWith("bg") ? FileStorage.Type.jpg : FileStorage.Type.png;
                    img[kv.Key] = FileStorage.server.StoreByCrc(CommunityEntity.ServerInstance.net.ID, type, bytes).ToString();
                }
                catch (Exception ex) { PrintWarning($"Could not store image {kv.Key}: {ex.Message}"); }
            }
            Ui.BtnGrad = Img("grad_btn");   // the buttons' gradient
        }
        private string Img(string key) { string v; return img.TryGetValue(key, out v) ? v : ""; }

        #endregion

        #region Per-admin UI state

        private class Modal
        {
            public string Kicker = "", Title = "", Sub = "";
            public List<string[]> Info = new List<string[]>();          // label, value
            public List<string[]> Sections = new List<string[]>();      // heading, text
            public List<string[]> Actions = new List<string[]>();       // label, kind, command
            public List<string> CycleLabels = new List<string>();
            public List<List<string>> CycleValues = new List<List<string>>();
            public List<int> CycleIndex = new List<int>();
            public bool HasInput, Cancelled, ScrollSections; public string InputText = "", InputHint = "";
            public bool Grid;
        }
        private class UiState
        {
            public List<Action<Ui>> PendingRows = new List<Action<Ui>>(); public int PendingGen;   // the rest of a long list, sent just after the page
            public string Page = "home", Sub, Cat, Search = "", SettingsCat = "GENERAL", SettingsInfo;
            public int Sort;
            public HashSet<string> Filters = new HashSet<string>();
            public Dictionary<string, Dictionary<string, bool>> Opts = new Dictionary<string, Dictionary<string, bool>>();
            public Dictionary<string, string> SubBy = new Dictionary<string, string>();
            public Dictionary<string, int> Amount = new Dictionary<string, int>();
            public HashSet<string> Toggles = new HashSet<string>();   // godmode / noclip / invisible
            public Modal Modal, ModalDrawn;   // ModalDrawn = the pop-up currently on screen
            public string ShownPage;          // the page currently on screen
            public int SubStart; public bool KeepSelVisible;
            public Dictionary<string, double> Built = new Dictionary<string, double>();   // when each page layer was built
            public HashSet<string> Dirty = new HashSet<string>(), Touched = new HashSet<string>();   // pages to rebuild next time they're shown   // first sub-tab shown when there are too many to fit
            public Dictionary<string, string> TabNames = new Dictionary<string, string>();   // top-bar tab -> its element name on screen
            public Dictionary<string, string> ElNames = new Dictionary<string, string>();    // other single buttons -> element name on screen
            public bool Open;
        }
        private readonly Dictionary<ulong, UiState> states = new Dictionary<ulong, UiState>();
        private UiState St(BasePlayer p)
        {
            UiState s;
            if (!states.TryGetValue(p.userID, out s)) states[p.userID] = s = new UiState();
            return s;
        }
        private bool Opt(UiState s, string page, string opt, bool def)
        {
            Dictionary<string, bool> d; bool v;
            return s.Opts.TryGetValue(page, out d) && d.TryGetValue(opt, out v) ? v : def;
        }
        private void SetOpt(UiState s, string page, string opt, bool v)
        {
            Dictionary<string, bool> d;
            if (!s.Opts.TryGetValue(page, out d)) s.Opts[page] = d = new Dictionary<string, bool>();
            d[opt] = v;
        }

        #endregion

        #region CUI builder (same maths as the preview's build.py)

        private static string Fm(float v) => v.ToString("0.####", CultureInfo.InvariantCulture);
        private static float Hx(float x) => x <= 0 || x >= W ? x : 40f + (x - 64f) * (W - 80f) / (W - 128f);

        private class Ui
        {
            public readonly List<object> E = new List<object>();
            private static int n;
            public string Name(string p = "SM") => p + "." + (++n);

            public static Dictionary<string, object> R(float x1, float y1, float x2, float y2, bool raw = false)
            {
                if (!raw) { x1 = Hx(x1); x2 = Hx(x2); }
                return Rt(x1 / W, 1 - y2 / H, x2 / W, 1 - y1 / H);
            }
            public static Dictionary<string, object> L(float x1, float y1, float x2, float y2, float pw, float ph)
                => Rt(x1 / pw, 1 - y2 / ph, x2 / pw, 1 - y1 / ph);
            // exact screen-pixel box (for the menu box on the full-screen root, which is not scaled)
            public static Dictionary<string, object> Exact(float x1, float y1, float x2, float y2) => Rt(x1 / W, 1 - y2 / H, x2 / W, 1 - y1 / H);
            // snap to whole screen pixels (at 1920x1080) after the menu is scaled, so text isn't drawn between pixels and smeared
            private static float Px(float v) => Mathf.Round(v * Scale) / Scale;
            public static Dictionary<string, object> Full => Rt(0, 0, 1, 1);
            private static Dictionary<string, object> Rt(float a, float b, float c, float d) => new Dictionary<string, object>
            {
                ["type"] = "RectTransform", ["anchormin"] = Fm(a) + " " + Fm(b), ["anchormax"] = Fm(c) + " " + Fm(d),
                ["offsetmin"] = "0 0", ["offsetmax"] = "0 0"
            };

            // Screen-pixel boxes (x1, y1, x2, y2 from the bottom-left, at 1920x1080) of everything placed so far.
            // Each new element is placed on whole pixels inside its parent, so text never sits between pixels and goes soft.
            private static readonly Dictionary<string, float[]> Stable = new Dictionary<string, float[]> { ["Overlay"] = new[] { 0f, 0f, W, H }, ["Hud"] = new[] { 0f, 0f, W, H } };
            private readonly Dictionary<string, float[]> local = new Dictionary<string, float[]>();
            private float[] AbsOf(string n) { float[] r; return local.TryGetValue(n, out r) || Stable.TryGetValue(n, out r) ? r : null; }
            private void Remember(string n, float[] r) { local[n] = r; if (!(n.Length > 3 && char.IsDigit(n[3]))) Stable[n] = r; }
            // the same boxes as they would be at 100% (where all text is sharp), used to centre text the same way
            private static readonly Dictionary<string, float[]> Stable100 = new Dictionary<string, float[]> { ["Overlay"] = new[] { 0f, 0f, W, H }, ["Hud"] = new[] { 0f, 0f, W, H } };
            private readonly Dictionary<string, float[]> local100 = new Dictionary<string, float[]>();
            private float[] Abs100(string n) { float[] r; return local100.TryGetValue(n, out r) || Stable100.TryGetValue(n, out r) ? r : null; }
            private void Remember100(string n, float[] r) { local100[n] = r; if (!(n.Length > 3 && char.IsDigit(n[3]))) Stable100[n] = r; }
            private static bool Odd(float v) => ((int)Mathf.Round(v) & 1) == 1;
            private static float[] V2(object o) { var v = ((string)o).Split(' '); return new[] { float.Parse(v[0], CultureInfo.InvariantCulture), float.Parse(v[1], CultureInfo.InvariantCulture) }; }
            private void Snap(string parent, string name, IEnumerable<object> comps)
            {
                var rt = comps.OfType<Dictionary<string, object>>().FirstOrDefault(c => (c.ContainsKey("type") ? (string)c["type"] : "") == "RectTransform");
                var pa = AbsOf(parent);
                if (rt == null || pa == null) return;
                float pw = pa[2] - pa[0], ph = pa[3] - pa[1];
                if (pw <= 0 || ph <= 0) return;
                var a = V2(rt["anchormin"]); var b = V2(rt["anchormax"]);
                float x1 = Mathf.Round(pa[0] + a[0] * pw), y1 = Mathf.Round(pa[1] + a[1] * ph), x2 = Mathf.Round(pa[0] + b[0] * pw), y2 = Mathf.Round(pa[1] + b[1] * ph);
                // thin lines (1px dividers) must not round away to nothing
                if (b[0] > a[0] && x2 <= x1) x2 = x1 + 1;
                if (b[1] > a[1] && y2 <= y1) y2 = y1 + 1;
                // same box at 100% size
                var q = name == "SM.Main" ? new[] { 0f, 0f, W, H } : Abs100(parent);
                float[] r100 = null;
                if (q != null)
                {
                    float qw = q[2] - q[0], qh = q[3] - q[1];
                    r100 = name == "SM.Main" ? q : new[] { Mathf.Round(q[0] + a[0] * qw), Mathf.Round(q[1] + a[1] * qh), Mathf.Round(q[0] + b[0] * qw), Mathf.Round(q[1] + b[1] * qh) };
                    var isText = comps.OfType<Dictionary<string, object>>().Any(c => c.ContainsKey("type") && ((string)c["type"] == "UnityEngine.UI.Text" || (string)c["type"] == "UnityEngine.UI.InputField"));
                    if (isText && Scale < 0.999f)
                    {   // give the text box the same odd/even size as at 100%, so centred text lands on whole pixels the same way
                        if (Odd(x2 - x1) != Odd(r100[2] - r100[0])) x2 += 1;
                        if (Odd(y2 - y1) != Odd(r100[3] - r100[1])) y1 -= 1;
                    }
                }
                rt["anchormin"] = Fm((x1 - pa[0]) / pw) + " " + Fm((y1 - pa[1]) / ph);
                rt["anchormax"] = Fm((x2 - pa[0]) / pw) + " " + Fm((y2 - pa[1]) / ph);
                var sv = comps.OfType<Dictionary<string, object>>().FirstOrDefault(c => (c.ContainsKey("type") ? (string)c["type"] : "") == "UnityEngine.UI.ScrollView");
                if (sv != null)
                {   // children of a scroll view live in its content box: same width, top-aligned, a whole number of pixels tall
                    var ct = (Dictionary<string, object>)sv["contentTransform"];
                    var px = Mathf.Max(Mathf.Round((float)ct["_h"] * Scale), y2 - y1); ct.Remove("_h");   // never shorter than the box, or Rust pushes short lists to the bottom
                    if (px <= y2 - y1)
                    {   // everything fits: no Rust scrollbar (it draws a part-length bar here), a plain full-length bar instead
                        var bar = sv.ContainsKey("verticalScrollbar") ? (Dictionary<string, object>)sv["verticalScrollbar"] : null;
                        sv.Remove("verticalScrollbar");
                        var bw = Mathf.Max(1f, Mathf.Round(8f * Scale));
                        pendingBar = new object[] { parent, bar != null ? bar["handleColor"] : "0.80 0.25 0.16 0.95",
                            Fm((x2 - bw - pa[0]) / pw) + " " + Fm((y1 - pa[1]) / ph), Fm((x2 - pa[0]) / pw) + " " + Fm((y2 - pa[1]) / ph) };
                    }
                    ct["offsetmin"] = "0 -" + Fm(px * 720f / 1080f);
                    Remember(name, new[] { x1, y2 - px, x2, y2 });
                    var p100 = Mathf.Round((float)ct["_h100"]); ct.Remove("_h100");
                    if (r100 != null) Remember100(name, new[] { r100[0], r100[3] - p100, r100[2], r100[3] });
                }
                else { Remember(name, new[] { x1, y1, x2, y2 }); if (r100 != null) Remember100(name, r100); }
            }

            private object[] pendingBar;   // full-length bar to draw next to a scroll area that doesn't need scrolling
            private string Add(string parent, string name, params object[] comps)
            {
                name = name ?? Name();
                pendingBar = null;
                Snap(parent, name, comps.Where(c => c != null));
                E.Add(new Dictionary<string, object> { ["name"] = name, ["parent"] = parent, ["components"] = comps.Where(c => c != null).ToList() });
                if (pendingBar != null)
                {
                    var pb = pendingBar; pendingBar = null;
                    E.Add(new Dictionary<string, object> { ["name"] = Name(), ["parent"] = (string)pb[0], ["components"] = new List<object> {
                        new Dictionary<string, object> { ["type"] = "UnityEngine.UI.Image", ["color"] = (string)pb[1] },
                        new Dictionary<string, object> { ["type"] = "RectTransform", ["anchormin"] = (string)pb[2], ["anchormax"] = (string)pb[3], ["offsetmin"] = "0 0", ["offsetmax"] = "0 0" } } });
                }
                return name;
            }
            // create an element hidden (shown later with an update)
            public void SetActive(string name, bool on)
            {
                var el = E.OfType<Dictionary<string, object>>().LastOrDefault(x => (string)x["name"] == name); if (el != null) el["activeSelf"] = on;
            }
            // keep a text element on one line
            public void NoWrap(string name)
            {
                var el = E.OfType<Dictionary<string, object>>().LastOrDefault(x => (string)x["name"] == name); if (el == null) return;
                foreach (var c in ((List<object>)el["components"]).OfType<Dictionary<string, object>>())
                    if (c.ContainsKey("type") && (string)c["type"] == "UnityEngine.UI.Text") c["horizontalOverflow"] = "Overflow";
            }
            public string Container(string parent, Dictionary<string, object> rect, string name = null) => Add(parent, name, rect);
            public string Panel(string parent, string color, Dictionary<string, object> rect, string name = null, string material = null, bool cursor = false, bool keyboard = false)
            {
                var image = new Dictionary<string, object> { ["type"] = "UnityEngine.UI.Image", ["color"] = C(Fade(color)) };
                if (material != null) image["material"] = material;
                return Add(parent, name, image, rect, cursor ? new Dictionary<string, object> { ["type"] = "NeedsCursor" } : null,
                    keyboard ? new Dictionary<string, object> { ["type"] = "NeedsKeyboard" } : null);
            }
            public static Func<string, string> Tr = t => t;   // SETTINGS > LANGUAGE: every label goes through this
            public string Text(string parent, string text, int size, Dictionary<string, object> rect, string align = "MiddleLeft", string color = TEXT, bool bold = true, string name = null)
                => Add(parent, name, new Dictionary<string, object>
                {
                    ["type"] = "UnityEngine.UI.Text", ["text"] = Tr(text ?? ""), ["fontSize"] = Fs(size),
                    ["font"] = bold ? "robotocondensed-bold.ttf" : "robotocondensed-regular.ttf", ["align"] = align, ["color"] = C(color), ["verticalOverflow"] = "Overflow"
                }, rect);
            public string Button(string parent, string color, Dictionary<string, object> rect, string label, int size, string tcolor, string cmd, string name = null)
            {
                var b = new Dictionary<string, object> { ["type"] = "UnityEngine.UI.Button", ["color"] = C(Fade(color)), ["fadeDuration"] = 0.08f };
                // hover: Unity's default tint only changes the colour by 4%, so set our own (same as the preview)
                var v = (color ?? "").Split(' '); float alpha = 1f;
                if (v.Length >= 4) float.TryParse(v[3], NumberStyles.Float, CultureInfo.InvariantCulture, out alpha);
                if (alpha <= 0.001f)
                {   // see-through buttons (top tabs etc.) get a faint white box on hover
                    // Unity stops a fully transparent graphic from receiving hover, so keep a tiny, invisible alpha
                    b["color"] = "1 1 1 1"; b["normalColor"] = "1 1 1 0.004"; b["selectedColor"] = "1 1 1 0.004";
                    b["highlightedColor"] = "1 1 1 0.16"; b["pressedColor"] = "1 1 1 0.24"; b["colorMultiplier"] = 1f;
                }
                else
                {   // coloured buttons: 25% brighter plus a fixed lift on hover (same as the preview), so dark buttons change as visibly as bright ones
                    var cv = ((string)b["color"]).Split(' '); float mx = 0f;
                    for (var i = 0; i < 3 && i < cv.Length; i++) { float f; if (float.TryParse(cv[i], NumberStyles.Float, CultureInfo.InvariantCulture, out f)) mx = Mathf.Max(mx, f); }
                    var k = Mathf.Clamp((mx * 1.25f + 0.10f) / Mathf.Max(mx, 0.02f), 1.25f, 5f);   // Unity allows a multiplier of 1 to 5
                    // Unity multiplies the alpha too, so every state's alpha is 1/k: see-through buttons stay see-through
                    Func<float, string> g = q => Fm(q) + " " + Fm(q) + " " + Fm(q) + " " + Fm(1f / k);
                    b["normalColor"] = g(1f / k); b["selectedColor"] = g(1f / k);
                    b["highlightedColor"] = g(1f); b["pressedColor"] = g(0.85f); b["colorMultiplier"] = k;
                    if (mx < 0.05f && alpha < 1f)
                    {   // see-through black (e.g. the > on report rows): brightening black does nothing, so let more of the colour behind show on hover
                        b["normalColor"] = "1 1 1 1"; b["selectedColor"] = "1 1 1 1";
                        b["highlightedColor"] = "1 1 1 0.55"; b["pressedColor"] = "1 1 1 0.8"; b["colorMultiplier"] = 1f;
                    }
                }
                if (!string.IsNullOrEmpty(cmd)) b["command"] = cmd;
                name = Add(parent, name, b, rect);
                // solid buttons get the X / settings icon look: a little darker at the top (not category tabs and filter rows: Ui.Flat)
                if (!Flat && !string.IsNullOrEmpty(BtnGrad) && alpha >= 0.5f) Png(name, BtnGrad, Full, null, "1 1 1 1", false);
                if (!string.IsNullOrEmpty(label)) Text(name, label, size, Full, "MiddleCenter", tcolor);
                return name;
            }
            public void Png(string parent, string png, Dictionary<string, object> rect, string name = null, string tint = "1 1 1 1", bool hit = true)
            {
                var img = new Dictionary<string, object> { ["type"] = "UnityEngine.UI.RawImage", ["png"] = png, ["color"] = tint };
                if (!hit) img["blocksRaycast"] = false;   // clicks and the mouse wheel go straight through
                Add(parent, name, img, rect);
            }
            public void Url(string parent, string url, Dictionary<string, object> rect)   // a picture from a web address (Rust downloads it)
                => Add(parent, null, new Dictionary<string, object> { ["type"] = "UnityEngine.UI.RawImage", ["url"] = url, ["color"] = "1 1 1 1" }, rect);
            public void ItemIcon(string parent, int itemId, Dictionary<string, object> rect)
                => Add(parent, null, new Dictionary<string, object> { ["type"] = "UnityEngine.UI.Image", ["itemid"] = itemId, ["color"] = "1 1 1 1" }, rect);
            public void Input(string parent, string text, int size, Dictionary<string, object> rect, string cmd, bool bold = true, string color = TEXT, int limit = 64, string placeholder = null)
            {
                var input = Add(parent, null, new Dictionary<string, object>
                {
                    ["type"] = "UnityEngine.UI.InputField", ["text"] = text ?? "", ["fontSize"] = Fs(size),
                    ["font"] = bold ? "robotocondensed-bold.ttf" : "robotocondensed-regular.ttf", ["align"] = "MiddleLeft",
                    ["color"] = C(color), ["characterLimit"] = limit, ["command"] = cmd, ["needsKeyboard"] = true
                }, rect);
                if (placeholder == null || !string.IsNullOrEmpty(text)) return;   // only when empty: Rust showed it on top of the typed text
                // Unity's own input placeholder: shown while the box is empty, hidden as soon as anything is typed
                Add(input, null, new Dictionary<string, object>
                {
                    ["type"] = "UnityEngine.UI.Text", ["text"] = Tr(placeholder), ["fontSize"] = Fs(size),
                    ["font"] = bold ? "robotocondensed-bold.ttf" : "robotocondensed-regular.ttf", ["align"] = "MiddleLeft",
                    ["color"] = C(MUTED), ["verticalOverflow"] = "Overflow", ["placeholderParentId"] = input
                }, Full);
            }
            public string Scroll(string parent, Dictionary<string, object> rect, float contentH, string name, string handle = "0.80 0.25 0.16 0.95")
                => Add(parent, name,
                // an almost invisible backing, so the mouse wheel works anywhere in the area (Unity only sends the wheel to something drawn under the mouse)
                new Dictionary<string, object> { ["type"] = "UnityEngine.UI.Image", ["color"] = "0 0 0 0.004" },
                new Dictionary<string, object>
                {
                    ["type"] = "UnityEngine.UI.ScrollView", ["vertical"] = true, ["horizontal"] = false, ["movementType"] = "Clamped", ["verticalNormalizedPosition"] = 1f,   // start at the top
                    ["scrollSensitivity"] = 40f, ["inertia"] = true, ["decelerationRate"] = 0.135f,   // smooth wheel scrolling
                    ["contentTransform"] = new Dictionary<string, object>
                    {
                        ["anchormin"] = "0 1", ["anchormax"] = "1 1", ["offsetmin"] = "0 -" + Fm(contentH * 720f / 1080f * Scale), ["offsetmax"] = "0 0", ["_h"] = contentH, ["_h100"] = contentH
                    },
                    // Rust's built-in scrollbar: draggable, 8px wide on the right edge, same colours as the preview
                    ["verticalScrollbar"] = new Dictionary<string, object>
                    {
                        ["invert"] = false, ["autoHide"] = false, ["size"] = 8f * 720f / 1080f * Scale,
                        ["handleSprite"] = "assets/content/ui/ui.background.tga", ["trackSprite"] = "assets/content/ui/ui.background.tga",
                        ["handleColor"] = handle, ["highlightColor"] = handle, ["pressedColor"] = handle, ["trackColor"] = C("1 1 1 0.06")
                    }
                }, rect);
            // sizes are written for a 1080-high screen like the preview; Rust's UI canvas is 720 high
            // Rust blends UI in linear light, which makes see-through colours look much weaker than in the preview.
            // This raises the alpha so the result matches what the preview shows.
            // Rust's own menu colours (measured from screenshots) replace the old palette everywhere
            private static readonly Dictionary<string, string> ColourMap = new Dictionary<string, string>
            {
                ["0.10 0.12 0.14 0.90"] = "0.086 0.094 0.094 0.97",
                ["0.07 0.08 0.09 0.80"] = "0.059 0.059 0.063 1",
                ["0.17 0.19 0.21 0.95"] = "0.133 0.133 0.133 1",
                ["0.42 0.56 0.16 1"] = "0.365 0.447 0.220 1",
                ["0.06 0.07 0.08 0.92"] = "0.051 0.059 0.063 1",
                ["0.13 0.15 0.17 0.72"] = "0.102 0.122 0.125 1",
                ["0.11 0.13 0.15 0.72"] = "0.090 0.106 0.110 1",
                ["0.17 0.19 0.21 0.80"] = "0.161 0.157 0.153 1",
                ["0.35 0.37 0.39 1"] = "0.251 0.251 0.239 1",
                ["0.28 0.32 0.36 1"] = "0.251 0.251 0.239 1",
                ["0.07 0.08 0.09 0.95"] = "0.078 0.082 0.090 1",
                ["0.25 0.29 0.34 1"] = "0.133 0.133 0.133 1",
                ["0.91 0.66 0.17 1"] = "0.816 0.608 0.259 1",
                ["0.19 0.23 0.28 0.92"] = "0.20 0.20 0.21 0.80",
                ["0.60 0.62 0.64 1"] = "0.62 0.62 0.60 1",
                ["0.07 0.08 0.09 0.90"] = "0.078 0.078 0.078 0.92",
            };
            public static string C(string c)
            {
                string mapped; if (c != null && ColourMap.TryGetValue(c, out mapped)) c = mapped;
                var v = (c ?? "").Split(' ');
                if (v.Length == 5 && v[4] == "raw") return v[0] + " " + v[1] + " " + v[2] + " " + v[3];
                float a;
                if (v.Length < 4 || !float.TryParse(v[3], NumberStyles.Float, CultureInfo.InvariantCulture, out a) || a <= 0f || a >= 1f) return c;
                // blending in linear light: this alpha gives the same result the preview shows
                return v[0] + " " + v[1] + " " + v[2] + " " + Fm(1f - Mathf.Pow(1f - a, 2.2f));
            }
            public static string BtnGrad; public static bool Flat;   // the buttons' top-to-bottom gradient (image id), and "no gradient" while drawing category tabs / filter rows
            public static float Scale = 1f;   // 1 = fullscreen, 0.9 = windowed
            public static float Opacity = 1f, Brightness = 0.5f; public static bool NoFade;   // UI OPACITY / UI BRIGHTNESS; NoFade while drawing the background layers
            private static string Fade(string c)
            {
                if (NoFade || (Opacity >= 0.999f && Math.Abs(Brightness - 0.5f) < 0.001f)) return c;
                var v = (c ?? "").Split(' '); float a, r, g, b;
                if (v.Length < 4 || !float.TryParse(v[3], NumberStyles.Float, CultureInfo.InvariantCulture, out a) || a <= 0f) return c;
                float.TryParse(v[0], NumberStyles.Float, CultureInfo.InvariantCulture, out r);
                float.TryParse(v[1], NumberStyles.Float, CultureInfo.InvariantCulture, out g);
                float.TryParse(v[2], NumberStyles.Float, CultureInfo.InvariantCulture, out b);
                // UI BRIGHTNESS: 50 = normal colours, 0 = black, 100 = 40% towards white
                Func<float, float> br = x => Brightness <= 0.5f ? x * Brightness * 2f : x + (1f - x) * (Brightness - 0.5f) * 0.8f;
                return Fm(br(r)) + " " + Fm(br(g)) + " " + Fm(br(b)) + " " + Fm(Math.Max(0.004f, a * Opacity));   // never fully clear, so buttons still take clicks
            }
            private static int Fs(int size) => Math.Max(1, (int)Math.Round(size * 720f / 1080f));   // text keeps its 100% size at any MENU SIZE (Rust's bold font goes soft when shrunk)
            public string Json() => JsonConvert.SerializeObject(E);
        }

        #endregion

        #region Shared bits

        private string Accent() => RED;   // RED itself follows the accent colour
        // settings renamed to match the other plugins keep their old saved names
        private static readonly Dictionary<string, string> KeyOf = new Dictionary<string, string> { ["THEME COLOUR"] = "accent_colour", ["BACKGROUND IMAGE"] = "custom_background" };
        private static string Slug(string s) { string k; return s != null && KeyOf.TryGetValue(s, out k) ? k : Slug0(s); }
        private static string Slug0(string s) => new string((s ?? "").ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '_').ToArray()).Trim('_');
        private static string Arg(string s) => (s ?? "").Replace(" ", "+");        // console args cannot hold spaces
        private static string UnArg(string s) => (s ?? "").Replace("+", " ");

        private class Row
        {
            public string Id, Name, Sid = "", Status = "", C3 = "", C4 = "", C3Color = TEXT, Short;
            public List<string> Tags = new List<string>();
            public HashSet<string> Subs = new HashSet<string>(), Filters = new HashSet<string>();
            public Dictionary<string, object> Sort = new Dictionary<string, object>();
            public bool Hi, Fav; public int ItemId, Amount;
        }

        private static string[] StatusStyle(string s)   // badge bg, badge text, dot
        {
            switch (s)
            {
                case "ONLINE": case "ENABLED": case "GRANTED": case "CHANGED": case "UNBAN": return new[] { GREEN, GREENTX, DOTGOOD };
                case "AFK": case "OPEN": case "WARN": case "MUTE": return new[] { WARNBG, WARNTX, DOTWARN };
                case "BANNED": case "DISABLED": case "BAN": case "KICK": return new[] { REDDARK, BADTX, RED };
                default: return new[] { PILL, PILLTX, DOTOFF };
            }
        }

        // Layers, from the bottom: SM.Root (cursor, made once when the menu opens) > SM.Dim > SM.Main (menu box: picture + darkness)
        //   > SM.Top (top bar, changes with the tab) > SM.Page (page content) > SM.Edges (red outline).
        // Only the layers that change are replaced, so the cursor layer is never re-made and the mouse doesn't jump to the middle.
        private void ShellBase(Ui ui, UiState s, bool withRoot)
        {
            Ui.NoFade = true;   // background picture and its layers are not part of UI OPACITY
            var win = !CB("fullscreen");
            if (withRoot) ui.Panel("Overlay", "0 0 0 0", Ui.Full, UiRoot, null, true);   // holds the cursor; never replaced while open
            ui.Panel(UiRoot, win ? "0 0 0 0.25" : "0 0 0 0", Ui.Full, "SM.Dim");          // light dim round the windowed menu, no blur
            var m = (1f - MenuScale()) / 2f;   // gap on each side
            var mx = Mathf.Round(W * m); var my = Mathf.Round(H * m);
            ui.Panel(UiRoot, "0 0 0 0.30", win ? Ui.Exact(mx, my, W - mx, H - my) : Ui.Full, UiMain, BLUR);
            var customBg = CS("custom_background").Trim(); var hasCustomBg = customBg.StartsWith("http", StringComparison.OrdinalIgnoreCase);   // SETTINGS > APPEARANCE > CUSTOM BACKGROUND
            if (CB("background_image")) { if (hasCustomBg) ui.Url(UiMain, customBg, Ui.R(0, 0, W, H)); else if (Img("bg") != "") ui.Png(UiMain, Img("bg"), Ui.R(0, 0, W, H)); }
            ui.Panel(UiMain, BgDark(), Ui.R(0, 0, W, H));
            Ui.NoFade = false;
        }

        // BACKGROUND BRIGHTNESS: 50 = the picture as it is, 0 = black, 100 = a light white wash (40%)
        private string BgDark()
        {
            var v = 0.5f;   // the picture as it is
            return v <= 0.5f ? "0 0 0 " + Fm(1f - v * 2f) : "1 1 1 " + Fm((v - 0.5f) * 0.8f);
        }

        // the menu box's fixed slots, bottom to top; their contents are replaced without changing this order
        private void Slots(Ui ui, UiState s)
        {
            ui.Container(UiMain, Ui.Full, "SM.Slot.Back"); TopBack(ui, s.Page == "home");
            ui.Container(UiMain, Ui.Full, "SM.Slot.Head"); Header(ui);
            s.TabNames.Clear();
            foreach (var t in Tabs) TabButton(ui, s, (string)t[0], s.Page.ToUpper());
            GearButton(ui, s);
            ui.Container(UiMain, Ui.Full, "SM.Slot.Page");
        }

        // page backing + top bar background: only changes when moving between HOME and the other pages
        private void TopBack(Ui ui, bool home)
        {
            ui.Container("SM.Slot.Back", Ui.Full, "SM.TopBack");
            const string P = "SM.TopBack";
            if (!home)
            {   // page backing: dark, lighter towards the top (like Rust's menus)
                ui.Panel(P, "0.07 0.08 0.09 0.90", Ui.R(0, 0, W, H));
                if (Img("grad_top") != "") ui.Png(P, Img("grad_top"), Ui.R(0, 0, W, H, true), null, "0.157 0.169 0.173 1");
            }
            else
            {   // Rust's main menu darkens the lower half and the left edge so the text reads well
                if (Img("grad_bottom") != "") ui.Png(P, Img("grad_bottom"), Ui.R(0, 0, W, H, true), null, "0 0 0 1");
                if (Img("grad_left") != "") ui.Png(P, Img("grad_left"), Ui.R(0, 0, 480, H, true), null, "0 0 0 1");
            }
            if (home && CB("blur_top_bar_on_home"))
            {
                // Rust's blur material blurs the game world, not our picture, so use a pre-blurred strip of the background
                var bgTop = CB("background_image") && !HasCustomBg() && Img("bg_top") != "";   // a custom picture has no ready-made top strip: the bar uses the blur instead
                if (bgTop) ui.Png(P, Img("bg_top"), Ui.R(0, 0, W, 70, true));
                Ui.NoFade = true; ui.Panel(P, BgDark(), Ui.R(0, 0, W, 70, true)); Ui.NoFade = false;   // same brightness as the picture below
                ui.Panel(P, "0 0 0 0.44", Ui.R(0, 0, W, 70, true), null, bgTop ? null : BLUR);   // 0.44 in game = 0.32 in the preview (Rust blends dark layers over bright pictures more lightly)
            }
            else
            {
                ui.Panel(P, TOPBAR, Ui.R(0, 0, W, 70));
                if (Img("grad_top") != "") ui.Png(P, Img("grad_top"), Ui.R(0, 0, W, 70, true), null, "0.102 0.110 0.110 1");
            }
            ui.Panel(P, "1 1 1 0.06", Ui.R(0, 69, W, 70));
        }

        // logo, title and the ? / settings / X buttons: never change
        private void Header(Ui ui)
        {
            const string P = "SM.Slot.Head";
            var logo = ui.Panel(P, "0 0 0 0.15", Ui.R(64, 0, 134, 70));
            if (Img("grad_logo") != "") ui.Png(logo, Img("grad_logo"), Ui.Full, null, AccentTint());
            var tile = ui.Panel(logo, RED, Ui.L(16, 15, 54, 53, 70, 70));   // logo square follows the accent colour; the symbol is drawn on top
            var customLogo = CS("logo_image").Trim();   // SETTINGS > APPEARANCE > LOGO IMAGE: your own logo from a web address
            if (customLogo.StartsWith("http", StringComparison.OrdinalIgnoreCase)) ui.Url(tile, customLogo, Ui.Full);
            else if (Img("logo") != "") ui.Png(tile, Img("logo"), Ui.Full);
            ui.Text(P, "SERVER MANAGER", 22, Ui.R(148, 12, 520, 40), "MiddleLeft", BRIGHT);
            ui.Text(P, "by BᴏᴛᴛʟᴇOꜰLᴇᴀɴ", 14, Ui.R(148, 38, 520, 58), "MiddleLeft", BRIGHT, false);
            ui.Text(P, $"<size={Mathf.RoundToInt(12 * 720f / 1080f)}><color=#f2f2f2>{Translate("PLAYERS")}</color></size>  {BasePlayer.activePlayerList.Count} / {ConVar.Server.maxplayers}", 16, Ui.R(1300, 0, 1671, 70), "MiddleRight");   // player count, like the Welcome Menu
            ui.Button(P, BTN, Ui.R(1687, 15, 1727, 55), "?", 18, TEXT, "sm help");
            ui.Panel(P, "1 1 1 0.12", Ui.R(1747, 15, 1747 + 2.5f, 55));   // 2px on screen at 80% menu size
            var xb = ui.Button(P, AccentShade(0.35f), Ui.R(1815, 15, 1855, 55), "", 18, BRIGHT, "sm close");
            if (Img("grad_close") != "") ui.Png(xb, Img("grad_close"), Ui.Full, null, AccentTint());
            ui.Text(xb, "X", 18, Ui.Full, "MiddleCenter", BRIGHT);
        }

        private static readonly object[][] Tabs = { new object[] { "HOME", 476f, 615f }, new object[] { "PLAYERS", 615f, 765f }, new object[] { "ITEMS", 765f, 885f },
            new object[] { "PLUGINS", 885f, 1015f }, new object[] { "PERMISSIONS", 1015f, 1185f }, new object[] { "SERVER", 1185f, 1315f },
            new object[] { "ADMIN", 1315f, 1445f } };
        // one top-bar tab; changing page only replaces the old and new tab
        // each version of a tab gets a new name, so the new one can be shown before the old one is removed (no blink)
        private int tabGen;
        private void TabButton(Ui ui, UiState s, string label, string active)
        {
            var t = Tabs.FirstOrDefault(x => (string)x[0] == label); if (t == null) return;
            var on = label == active;
            var name = "SM.Tab." + label + "." + (++tabGen);
            var tb = ui.Button("SM.Slot.Head", "0 0 0 0", Ui.R((float)t[1], 0, (float)t[2], 70), "", 18, TEXT, "sm tab " + label.ToLower(), name);
            if (on && Img("grad_tab") != "") ui.Png(tb, Img("grad_tab"), Ui.Full, null, AccentTint());
            ui.Text(tb, label, 18, Ui.Full, "MiddleCenter", on ? BRIGHT : TEXT);
            s.TabNames[label] = name;
        }

        // the settings icon: green, red like the X while SETTINGS is open (replaced on its own, like the tabs)
        private void GearButton(Ui ui, UiState s)
        {
            var set = s.Page == "settings"; var name = "SM.GearBtn." + (++tabGen);
            var gb = ui.Button("SM.Slot.Head", set ? AccentShade(0.35f) : GREEN, Ui.R(1768, 15, 1808, 55), "", 18, TEXT, "sm tab settings", name);
            if (set && Img("grad_close") != "") ui.Png(gb, Img("grad_close"), Ui.Full, null, AccentTint());
            if (Img("gear") != "") ui.Png(gb, Img("gear"), Ui.L(10, 10, 30, 30, 40, 40));
            s.TabNames["@gear"] = name;
        }

        // 2px red outline round a box (main menu and pop-ups)
        private void Edges(Ui ui, string parent, float w, float h)
        {
            var t = 2f / Ui.Scale;   // same thickness on screen whatever the menu size
            ui.Panel(parent, RED, Ui.L(0, 0, w, t, w, h)); ui.Panel(parent, RED, Ui.L(0, h - t, w, h, w, h));
            ui.Panel(parent, RED, Ui.L(0, 0, t, h, w, h)); ui.Panel(parent, RED, Ui.L(w - t, 0, w, h, w, h));
        }

        private void Pills(Ui ui, string parent, IEnumerable<string> tags, float x, float y1, float y2, float pw, float ph, string bg = PILL, string tx = PILLTX)
        {
            foreach (var t in tags)
            {
                var w = 14 + t.Length * 7;
                var p = ui.Panel(parent, bg, Ui.L(x, y1, x + w, y2, pw, ph));
                ui.Text(p, t, 11, Ui.Full, "MiddleCenter", tx);
                x += w + 6;
            }
        }

        private void Check(Ui ui, string box, bool on)
        {
            if (on && Img("tick") != "") ui.Png(box, Img("tick"), Ui.L(2, 2, 14, 14, 16, 16));
        }

        #endregion

        #region HOME

        private void PageHome(Ui ui, UiState s, BasePlayer p)
        {
            if (CB("show_quick_actions"))
            {
                ui.Text(UiPage, "QUICK ACTIONS", 16, Ui.R(1378, 108, 1860, 136));
                var rows = new[] { "Give items", "Godmode", "Noclip", "Invisible" };
                float y = 138;
                foreach (var title in rows) { QaRow(ui, p, s, title, y); y += 62; }
            }
            DrawHomeRest(ui, s, p);
        }

        private static readonly string[] QaTitles = { "Give items", "Godmode", "Noclip", "Invisible" };
        private void QaRow(Ui ui, BasePlayer p, UiState s, string title, float y)
        {
                {
                    var r = ui.Panel(UiPage, ROW, Ui.R(1373, y, 1860, y + 60), "SM.QA." + title.ToLower().Replace(" ", ""));
                    if (Img("grad_row") != "") ui.Png(r, Img("grad_row"), Ui.Full);   // lighter on the left, like Rust's Quick Join rows
                    if (Img("grad_btn") != "") ui.Png(r, Img("grad_btn"), Ui.Full, null, "1 1 1 1", false);   // + the buttons' top-to-bottom gradient
                    ui.Text(r, title, 16, Ui.L(16, 4, 420, 32, 487, 60));
                    if (title == "Give items")
                    {
                        Pills(ui, r, new[] { "INVENTORY", "SELF" }, 16, 36, 54, 487, 60);
                        ui.Button(r, BTN, Ui.L(427, 10, 472, 50, 487, 60), ">", 18, MUTED, "sm tab items");
                    }
                    else
                    {
                        var key = title.ToLower(); var on = IsToggleOn(p, s, key);
                        Pills(ui, r, new[] { "SELF" }, 16, 36, 54, 487, 60);
                        var w = 14 + (on ? 2 : 3) * 7;
                        var pl = ui.Panel(r, on ? GREEN : PILL, Ui.L(16 + 14 + 4 * 7 + 6, 36, 16 + 14 + 4 * 7 + 6 + w, 54, 487, 60));
                        ui.Text(pl, on ? "ON" : "OFF", 11, Ui.Full, "MiddleCenter", on ? GREENTX : PILLTX);
                        var b = ui.Button(r, on ? GREEN : RED, Ui.L(427, 10, 472, 50, 487, 60), "", 18, MUTED, "sm qa " + key);
                        if (Img(on ? "tick" : "xmark") != "") ui.Png(b, Img(on ? "tick" : "xmark"), Ui.L(11, 9, 34, 31, 45, 40));
                    }
                }
        }

        private void DrawHomeRest(Ui ui, UiState s, BasePlayer p)
        {

            if (CB("show_latest_reports"))
            {
                var n = Mathf.Clamp(Mathf.RoundToInt(CF("reports_shown")), 1, 8);
                var reports = data.Reports.OrderByDescending(r => r.At).Take(n).ToList();
                var shown = Math.Max(1, reports.Count);
                float y = 1040 - (shown * 62 - 2);
                ui.Text(UiPage, "LATEST REPORTS", 16, Ui.R(69, y - 30, 478, y - 2));
                if (reports.Count == 0)
                {
                    var r = ui.Panel(UiPage, REDDARK, Ui.R(64, y, 478, y + 60));
                    if (Img("grad_row") != "") ui.Png(r, Img("grad_row"), Ui.Full);
                    ui.Text(r, "No reports yet", 15, Ui.L(16, 0, 400, 60, 414, 60), "MiddleLeft", BADTX);
                }
                foreach (var rep in reports)
                {
                    var r = ui.Panel(UiPage, REDDARK, Ui.R(64, y, 478, y + 60));
                    if (Img("grad_row") != "") ui.Png(r, Img("grad_row"), Ui.Full);
                    ui.Text(r, $"{rep.Reporter} reported {rep.Target}", 15, Ui.L(16, 4, 350, 32, 414, 60));
                    Pills(ui, r, new[] { (rep.Reason ?? "OTHER").ToUpper(), Ago(rep.At).ToUpper() }, 16, 36, 54, 414, 60, "0 0 0 0.25", BADTX);
                    ui.Button(r, "0 0 0 0.25", Ui.L(354, 10, 399, 50, 414, 60), ">", 18, BADTX, "sm report " + data.Reports.IndexOf(rep));
                    y += 62;
                }
            }

            // server headline (always shown)
            {
                var now = DateTime.Now;
                var date = CI("date_format") == 1 ? now.ToString("MM/dd/yyyy") : CI("date_format") == 2 ? now.ToString("yyyy-MM-dd") : now.ToString("dd MMMM yyyy").ToUpper();
                var time = CB("24_hour_clock") ? now.ToString("HH:mm") : now.ToString("h:mm tt").ToUpper();
                ui.Text(UiPage, date + "  " + time, 17, Ui.R(1400, 816, 1774, 840), "MiddleRight");
                var g = ui.Panel(UiPage, GREEN, Ui.R(1786, 817, 1860, 839));
                ui.Text(g, "ONLINE", 13, Ui.Full, "MiddleCenter", GREENTX);
                ui.Text(UiPage, "SERVER MANAGER", 52, Ui.R(1000, 840, 1862, 914), "MiddleRight", BRIGHT);
                ui.Text(UiPage, "Players, items, plugins, permissions, server settings and staff in one place.", 20, Ui.R(1000, 912, 1860, 948), "UpperRight", TEXT, false);
                StatsLine(ui);
            }
            // same dark grey as the Quick Actions buttons
            ui.Button(UiPage, BTN, Ui.R(1557, 1000, 1710, 1040), "SETTINGS", 19, TEXT, "sm tab settings");
            ui.Button(UiPage, RED, Ui.R(1717, 1000, 1860, 1040), "CLOSE", 19, TEXT, "sm close");   // accent colour
        }

        #endregion

        #region List pages (PLAYERS / PLUGINS / PERMISSIONS / SERVER / ADMIN / ITEMS)

        private class ListSpec
        {
            public string Page, SearchHint, Yellow, YellowCmd, FilterTitle = "FILTER";
            public List<string[]> Subs = new List<string[]>();               // label, count
            public List<string> Sorts = new List<string>();
            public List<string[]> Filters = new List<string[]>();            // label, count
            public List<string[]> Options = new List<string[]>();            // label, default ("1"/"0")
            public string[] Columns = { "NAME", "STATUS", "PING", "PLAYTIME" };
            public List<Row> Rows = new List<Row>();
            public int BadgeW = 76;
            public bool Items;                                               // ITEMS layout (icons, amount, star, +)
            public string Kind;                                              // "loot" / "resources": SERVER sub pages (categories on the left, pickers in the rows)
            public List<string> Cats = new List<string>();
            public string Empty = "Nothing to show";
        }

        // search: best matches first (exact, starts with, a word starts with, initials, short name, anywhere), then the normal sort
        private List<Row> Visible(UiState s, ListSpec spec)
        {
            var list = VisibleSorted(s, spec);
            if (string.IsNullOrEmpty(s.Search)) return list;
            return list.OrderBy(r => SearchRank(s.Search, r.Name, spec.Items ? r.Short : r.Sid)).ToList();   // OrderBy keeps the sort order within a rank
        }
        private static readonly char[] WordSplit = { ' ', '-', '.', '_', '(', ')', '[', ']', '/', '|', ':' };
        private static int SearchRank(string query, string name, string alt)
        {
            var q = (query ?? "").Trim().ToLowerInvariant(); var n = (name ?? "").ToLowerInvariant(); var a = (alt ?? "").ToLowerInvariant();
            if (q.Length == 0) return 0;
            if (n == q || a == q) return 0;
            if (n.StartsWith(q)) return 1;
            var words = n.Split(WordSplit, StringSplitOptions.RemoveEmptyEntries);
            var qw = q.Split(WordSplit, StringSplitOptions.RemoveEmptyEntries);
            if (qw.Length > 0 && qw.All(w => words.Any(x => x.StartsWith(w)))) return 2;   // "assault ri", "rifle"
            if (q.Length >= 2 && qw.Length == 1 && new string(words.Where(w => w.Length > 0).Select(w => w[0]).ToArray()).StartsWith(q)) return 3;   // "ar" = Assault Rifle
            if (a.StartsWith(q)) return 4;
            if (n.Contains(q)) return 5;
            if (a.Contains(q)) return 6;
            return 99;
        }
        private List<Row> VisibleSorted(UiState s, ListSpec spec)
        {
            IEnumerable<Row> rows = spec.Rows;
            var sub = s.Sub ?? spec.Subs.FirstOrDefault()?[0];
            if (sub != null && !(spec.Page == "permissions")) rows = rows.Where(r => r.Subs.Contains(sub)
                || (sub == "ONLINE" && Opt(s, "players", "SHOW SLEEPERS", CB("show_sleepers")) && r.Subs.Contains("SLEEPERS")));
            if ((spec.Items || spec.Kind == "resources" || spec.Kind == "stacks") && !string.IsNullOrEmpty(s.Cat)) rows = rows.Where(r => r.Status == s.Cat);
            if (s.Filters.Count > 0 && !spec.Items) rows = rows.Where(r => r.Filters.Overlaps(s.Filters));
            if (!string.IsNullOrEmpty(s.Search)) rows = rows.Where(r => SearchRank(s.Search, r.Name, spec.Items ? r.Short : r.Sid) < 99 || (spec.Kind != null && SearchRank(s.Search, r.C4, r.Status) < 99));
            foreach (var o in spec.Options)
            {
                var on = spec.Kind != null ? KindOpt(s, spec, o[0]) : Opt(s, spec.Page, o[0], o[1] == "1");
                if (spec.Kind == "resources" && o[0] == "CHANGED ONLY") { if (on) rows = rows.Where(r => r.C3 != "x1"); continue; }
                if (spec.Kind == "stacks" && o[0] == "CHANGED ONLY") { if (on) rows = rows.Where(r => r.C3 != r.C4); continue; }
                if (spec.Kind == "loot" && o[0] == "ENABLED ONLY") { if (on) rows = rows.Where(r => !r.Hi); continue; }
                if (o[0] == "SHOW DISABLED" && !on) rows = rows.Where(r => r.Status != "DISABLED");
                if (o[0] == "GRANTED ONLY" && on) rows = rows.Where(r => r.Status == "GRANTED");
                if (o[0] == "REVOKED ONLY" && on) rows = rows.Where(r => r.Status != "GRANTED");
                if (o[0] == "CHANGED ONLY" && on) rows = rows.Where(r => r.Status == "CHANGED");
                if (o[0] == "ONLINE ONLY" && on) rows = rows.Where(r => r.Status == "ONLINE");
            }
            var key = spec.Sorts.Count == 0 ? null : (spec.Items && (sub != "ALL" || !string.IsNullOrEmpty(s.Cat))) ? "NAME" : spec.Sorts[Math.Min(s.Sort, spec.Sorts.Count - 1)];
            if (spec.Items && sub == "RECENT") return rows.OrderByDescending(r => (double)r.Sort["RECENT"]).ToList();
            if (spec.Page == "admin" && (sub == "ACTION LOG" || sub == "WARNINGS" || sub == "NOTES" || sub == "REPORTS")) return rows.OrderByDescending(r => (double)r.Sort["AT"]).ToList();
            if (key != null) rows = rows.OrderBy(r => r.Sort.ContainsKey(key) ? r.Sort[key] : 0, Comparer<object>.Create(CompareObj));
            return rows.ToList();
        }
        private static int CompareObj(object a, object b)
        {
            if (a is string || b is string) return string.Compare(Convert.ToString(a), Convert.ToString(b), StringComparison.OrdinalIgnoreCase);
            return Convert.ToDouble(a).CompareTo(Convert.ToDouble(b));
        }

        // list page sections (each replaced on its own): sub-tab bar + search, left side, column header, list
        private const int SEC_SUBS = 1, SEC_LEFT = 2, SEC_HEAD = 4, SEC_LIST = 8, SEC_ALL = 15;
        private static readonly string[] SecNames = { "SM.S.Subs", "SM.S.Left", "SM.S.Head", "SM.S.List" };
        private void ListPage(Ui ui, UiState s, ListSpec spec, BasePlayer p, int mask = SEC_ALL)
        {
            var sub = s.Sub ?? spec.Subs.FirstOrDefault()?[0];
            if ((mask & SEC_SUBS) != 0) ListSubs(ui, s, spec, sub);
            if ((mask & SEC_LEFT) != 0) ListLeft(ui, s, spec);
            if ((mask & SEC_HEAD) != 0) ListHead(ui, spec);
            if ((mask & SEC_LIST) != 0) ListRows(ui, s, spec);
        }

        private void ListSubs(Ui ui, UiState s, ListSpec spec, string sub)
        {
            var P = "SM.S.Subs." + buildPage; ui.Container(UiPage, Ui.Full, P);
            ui.Panel(P, "0.07 0.08 0.09 0.80", Ui.R(0, 70, W, 132));
            if (Img("grad_sub") != "") ui.Png(P, Img("grad_sub"), Ui.R(0, 70, W, 132), null, "0 0 0 1");   // a little darker at the top
            // tabs narrow to fit (180 down to 120 wide); past that, < > arrows page through them
            const float L0 = 64, R0 = 1540, MinW = 140f;
            var tabs = spec.Subs; var start = 0; var paged = false;
            var w = Math.Min(180f, (R0 - L0) / Math.Max(1, tabs.Count) - 8);
            var shown = tabs.Count;
            if (w < MinW)
            {
                paged = true; w = MinW;
                shown = Math.Max(1, (int)((R0 - L0 - 2 * 48) / (w + 8)));
                var sel = tabs.FindIndex(t => string.Equals(t[0], sub, StringComparison.OrdinalIgnoreCase));
                s.SubStart = Mathf.Clamp(s.SubStart, 0, Math.Max(0, tabs.Count - shown));
                if (sel >= 0 && s.KeepSelVisible && (sel < s.SubStart || sel >= s.SubStart + shown)) s.SubStart = Mathf.Clamp(sel - shown + 1, 0, tabs.Count - shown);
                start = s.SubStart;
            }
            s.KeepSelVisible = false;
            float x = L0;
            if (paged)
            {
                var bl = ui.Button(P, start > 0 ? BTN : GREY, Ui.R(x, 78, x + 40, 124), "", 18, TEXT, "sm subpage -1"); if (Img("arr_l") != "") ui.Png(bl, Img("arr_l"), Ui.L(10, 13, 30, 33, 40, 46));
                x += 48;
            }
            foreach (var t in tabs.Skip(start).Take(shown))
            {
                var on = string.Equals(t[0], sub, StringComparison.OrdinalIgnoreCase);
                var b = FlatBtn(ui, P, on ? GREEN : GREY, Ui.R(x, 78, x + w, 124), "", 15, TEXT, t[0] == "+ NEW GROUP" ? "sm newgroup" : "sm sub " + Arg(t[0]));
                // groups other than DEFAULT and ADMIN get an X to remove them
                var removable = spec.Page == "permissions" && t[0] != "+ NEW GROUP" && !t[0].Equals("default", StringComparison.OrdinalIgnoreCase) && !t[0].Equals("admin", StringComparison.OrdinalIgnoreCase) && !t[0].Equals("mod", StringComparison.OrdinalIgnoreCase);
                var xw = removable ? 32f : 0f;
                ui.Text(b, t[0].ToUpper(), 15, Ui.L(18, 0, (string.IsNullOrEmpty(t[1]) ? w - 8 : w - 50) - xw, 46, w, 46), "MiddleLeft", on ? BRIGHT : TEXT);
                if (removable) ui.Button(b, on ? "0 0 0 0.25" : "0 0 0 0.2", Ui.L(w - 34, 11, w - 8, 35, w, 46), "X", 13, on ? BRIGHT : MUTED, "sm perm delgroup " + t[0]);
                if (!string.IsNullOrEmpty(t[1]))
                {
                    var c = ui.Panel(b, on ? "0 0 0 0.25" : "0 0 0 0", Ui.L(w - 48 - xw, 12, w - 10 - xw, 34, w, 46));
                    ui.Text(c, t[1], 13, Ui.Full, "MiddleCenter", on ? GREENTX : MUTED);
                }
                x += w + 8;
            }
            if (paged)
            {
                var br = ui.Button(P, start + shown < tabs.Count ? BTN : GREY, Ui.R(x, 78, x + 40, 124), "", 18, TEXT, "sm subpage 1"); if (Img("arr_r") != "") ui.Png(br, Img("arr_r"), Ui.L(10, 13, 30, 33, 40, 46));
            }
            SearchBox(ui, s, buildPage);
        }

        // the search box is its own element, so clearing it (X) replaces just the box, not the whole bar
        private void SearchBox(Ui ui, UiState s, string page)
        {
            if (page == "settings")
            {
                var sb = ui.Panel("SM.S.Cats", GREY, Ui.R(64, 110, 360, 156), "SM.Search.settings");
                ui.Input(sb, s.Search, 16, Ui.L(16, 0, 248, 46, 296, 46), "sm search", true, TEXT, 64, "SEARCH");
                ui.Button(sb, "0 0 0 0", Ui.L(256, 0, 286, 46, 296, 46), "X", 18, TEXT, "sm search_clear");
            }
            else
            {
                var sb = ui.Panel("SM.S.Subs." + page, GREY, Ui.R(1556, 78, 1856, 124), "SM.Search." + page);
                ui.Input(sb, s.Search, 16, Ui.L(16, 0, 252, 46, 300, 46), "sm search", true, TEXT, 64, "SEARCH");
                ui.Button(sb, "0 0 0 0", Ui.L(260, 0, 290, 46, 300, 46), "X", 18, TEXT, "sm search_clear");
            }
        }

        private void ListLeft(Ui ui, UiState s, ListSpec spec)
        {
            var P = "SM.S.Left." + buildPage; ui.Container(UiPage, Ui.Full, P);
            ui.Panel(P, "0.102 0.098 0.090 1", Ui.R(0, 132, 400, H));   // solid dark, like Rust's side panel
            if (Img("grad_side") != "") ui.Png(P, Img("grad_side"), Ui.R(0, 132, 400, H), null, SideTint());
            if (Img("grad_left") != "") ui.Png(P, Img("grad_left"), Ui.R(400, 132, 430, H), null, "0 0 0 0.6");   // short dark fade from the panel's right edge into the page
            if (spec.Items) ItemsSidebar(ui, s, spec);
            else if (spec.Kind != null) KindSidebar(ui, s, spec, P);
            else
            {
                // when the filters + options don't fit above the buttons, they go in a scroll area with Rust's bottom fade
                var filts = spec.Filters.ToList();
                float fy = 281 + filts.Count * 52, ooy = fy + 17, endY = ooy + 40 + spec.Options.Count * 44;
                var scrolls = endY > 936;
                float CH = endY - 170 + 60, SW = ItemSideSW();   // +60: room to scroll the last line clear of the fade
                var Q = scrolls ? ui.Scroll(P, Ui.R(40, 170, 367.46f, 936, true), CH, "SM.SideL." + buildPage, Accent()) : P;
                Func<float, float, float, float, Dictionary<string, object>> Rr = (x1, y1, x2, y2) =>
                    scrolls ? Ui.L(x1 - 64, y1 - 170, x2 - 64, y2 - 170, SW, CH) : Ui.R(x1, y1, x2, y2);
                var srt = FlatBtn(ui, Q, SORTBOX, Rr(64, 170, 360, 220), "", 16, TEXT, "sm sort");
                ui.Text(srt, "SORT BY", 16, Ui.L(18, 0, 150, 50, 296, 50));
                ui.Text(srt, spec.Sorts.Count > 0 ? spec.Sorts[Math.Min(s.Sort, spec.Sorts.Count - 1)] : "", 12, Ui.L(150, 0, 282, 50, 296, 50), "MiddleRight", MUTED);
                ui.Text(Q, spec.FilterTitle, 17, Rr(64, 238, 300, 264));
                ui.Text(Q, "-", 22, Rr(330, 236, 356, 264), "MiddleCenter");
                float y = 281;
                foreach (var f in filts)
                {
                    var on = s.Filters.Contains(f[0]);
                    var b = FlatBtn(ui, Q, SIDEROW, Rr(64, y, 360, y + 50), "", 15, TEXT, "sm filt " + Arg(f[0]));
                    ui.Text(b, f[0], 15, Ui.L(48, 0, 220, 50, 296, 50));
                    var box = ui.Panel(b, on ? GREEN : CHK, Ui.L(16, 17, 32, 33, 296, 50)); Check(ui, box, on);
                    ui.Text(b, f[1], 12, Ui.L(220, 0, 284, 50, 296, 50), "MiddleRight", MUTED);
                    y += 52;
                }
                var oy = y + 17;
                ui.Text(Q, "OPTIONS", 17, Rr(64, oy, 300, oy + 26));
                ui.Text(Q, "-", 22, Rr(330, oy - 2, 356, oy + 26), "MiddleCenter");
                for (var i = 0; i < spec.Options.Count; i++)
                {
                    var yy = oy + 40 + i * 44; var o = spec.Options[i]; var on = Opt(s, spec.Page, o[0], o[1] == "1");
                    var cb = ui.Button(Q, on ? GREEN : CHK, Rr(64, yy, 96, yy + 32), "", 12, TEXT, "sm opt " + Arg(o[0]));
                    if (on && Img("tick") != "") ui.Png(cb, Img("tick"), Ui.L(4, 4, 28, 28, 32, 32));
                    ui.Text(Q, o[0], 15, Rr(106, yy, 360, yy + 32));
                }
                if (scrolls && Img("fade_down") != "") ui.Png(P, Img("fade_down"), Ui.R(40, 864, Hx(360), 936, true), null, SideFadeTint(), false);
                ui.Button(P, GREY, Ui.R(64, 948, 236, 992), "CLEAR FILTERS", 17, TEXT, "sm clear");
                ui.Button(P, GREY, Ui.R(240, 948, 360, 992), "REFRESH", 17, TEXT, "sm refresh");
            }
            if (spec.Items)
            {
                ui.Button(P, GREY, Ui.R(64, 948, 236, 992), "CLEAR FILTERS", 17, TEXT, "sm clear");
                ui.Button(P, GREY, Ui.R(240, 948, 360, 992), "REFRESH", 17, TEXT, "sm refresh");
            }
            if (!string.IsNullOrEmpty(spec.Yellow)) ui.Button(P, YELLOW, Ui.R(64, 996, 360, 1040), spec.Yellow, 17, YELLOWTX, spec.YellowCmd);   // none on pages that save by themselves
        }

        private void ListHead(Ui ui, ListSpec spec)
        {
            var P = "SM.S.Head." + buildPage; ui.Container(UiPage, Ui.Full, P);
            var hd = ui.Panel(P, HEADER, Ui.R(440, 170, 1856, 220));
            if (spec.Kind != null)
            {
                var kc = spec.Kind == "loot" ? new[] { new float[] { 81, 560, 0 }, new float[] { 580, 700, 1 }, new float[] { 740, 900, 1 }, new float[] { 920, 1060, 1 }, new float[] { 1080, 1220, 1 }, new float[] { 1260, 1400, 1 } }
                    : spec.Kind == "stacks" ? new[] { new float[] { 81, 560, 0 }, new float[] { 580, 700, 1 }, new float[] { 730, 870, 1 }, new float[] { 920, 1080, 1 }, new float[] { 1150, 1370, 1 } }
                    : new[] { new float[] { 81, 600, 0 }, new float[] { 640, 980, 0 }, new float[] { 1000, 1140, 1 }, new float[] { 1190, 1350, 1 } };
                for (var i = 0; i < kc.Length && i < spec.Columns.Length; i++) ui.Text(hd, spec.Columns[i], 14, Ui.L(kc[i][0], 0, kc[i][1], 50, 1416, 50), kc[i][2] > 0 ? "MiddleCenter" : "MiddleLeft", PILLTX);
                return;
            }
            var cols = new[] { new float[] { 81, 600 }, new float[] { 941, 1060 }, new float[] { 1138, 1230 }, new float[] { 1284, 1400 } };
            for (var i = 0; i < 4; i++)
            {
                if (string.IsNullOrEmpty(spec.Columns[i])) continue;
                if (spec.Items && i == 2) ui.Text(hd, spec.Columns[i], 14, Ui.L(1110, 0, 1270, 50, 1416, 50), "MiddleCenter", PILLTX);
                else ui.Text(hd, spec.Columns[i], 14, Ui.L(cols[i][0], 0, cols[i][1], 50, 1416, 50), "MiddleLeft", PILLTX);
            }

        }

        private void ListRows(Ui ui, UiState s, ListSpec spec)
        {
            var P = "SM.S.List." + buildPage; ui.Container(UiPage, Ui.Full, P);
            var rows = Visible(s, spec);
            // item lists (ITEMS, LOOT, STACKS, RESOURCES) show every row: the first 100 come with the page, the rest follow in packets of 100 just after
            var all = spec.Items || spec.Kind != null;
            var cap = spec.Page == "players" ? Mathf.Clamp(Mathf.RoundToInt(CF("players_per_page")), 10, MaxRows) : all ? int.MaxValue : MaxRows;
            var hiddenBuild = all && buildPage != s.Page;   // a page built hidden (menu opening) only gets its first 100; it is rebuilt in full when opened
            if (hiddenBuild && rows.Count > MaxRows) { cap = MaxRows; s.Dirty.Add(buildPage); }
            var more = rows.Count > cap; if (more) rows = rows.Take(cap).ToList();
            var CH = Math.Max(818, rows.Count * 72 + (more && !hiddenBuild ? 72 : 0));
            var fades = CH > 818; if (fades) CH += 60;   // runs past the bottom: a fade, and room for the last row to scroll clear of it
            // the scroll area runs to the scrollbar at the screen edge; rows stay 1416 wide inside it
            var TW = 1416f * (1904f - Hx(440)) / (Hx(1856) - Hx(440));
            var sv = ui.Scroll(P, Ui.R(Hx(440), 222, 1904, 1040, true), CH, "SM.List." + buildPage, Accent());   // one name per page: rows sent later must land in this page's list, not another page's
            if (fades && Img("fade_down") != "") ui.Png(P, Img("fade_down"), Ui.R(Hx(440), 968, Hx(1856), 1040, true), null, "0.078 0.078 0.078 1", false);   // same fade as the side panels
            var showSid = Opt(s, spec.Page, spec.Items || spec.Kind != null ? "SHOW SHORTNAMES" : "SHOW STEAM IDS", spec.Page == "players" ? CB("show_steam_ids") : true);
            var hookTimes = CB("show_hook_times");
            Action<Ui, Row, float, int> drawRow = (u, r, ry, k) =>
            {
                // Rust's server list: see-through rows, alternating light/dark, split by a thin lighter line along each row's top
                var bg = r.Hi ? SIDEBAR : (k % 2 == 0 ? LROWA : LROWB);
                u.Panel(sv, ROWLINE, Ui.L(0, ry, 1416, ry + 2, TW, CH));
                var rr = u.Panel(sv, bg, Ui.L(0, ry + 2, 1416, ry + 72, TW, CH), spec.Items || spec.Kind != null ? "SM.Row." + r.Id : null);
                if (spec.Kind != null) { KindRow(ui, spec, r, rr, showSid); return; }
                var st = StatusStyle(r.Status);
                if (spec.Items) u.ItemIcon(rr, r.ItemId, Ui.L(20, 9, 72, 61, 1416, 70));
                else u.Panel(rr, st[2], Ui.L(40, 29, 52, 41, 1416, 70));
                u.Text(rr, r.Name, 21, Ui.L(84, 6, 900, 38, 1416, 70), "MiddleLeft", BRIGHT);
                float px = 84;
                foreach (var t in r.Tags) { var tw = 16 + t.Length * 7; var pl = u.Panel(rr, PILL, Ui.L(px, 42, px + tw, 60, 1416, 70)); u.Text(pl, t, 11, Ui.Full, "MiddleCenter", PILLTX); px += tw + 6; }
                if (showSid && !string.IsNullOrEmpty(r.Sid)) u.Text(rr, r.Sid, 13, Ui.L(px + 4, 40, px + 600, 62, 1416, 70), "MiddleLeft", MUTED);
                var badge = u.Panel(rr, spec.Items ? BTN : st[0],   // items: same colour as the arrow buttons
                    Ui.L(940, 26, 940 + spec.BadgeW, 44, 1416, 70));
                u.Text(badge, r.Status, r.Status.Length > 9 ? 9 : 11, Ui.Full, "MiddleCenter", spec.Items ? PILLTX : st[1]);
                if (spec.Items)
                {
                    AmtPicker(ui, rr, r.Id, r.Amount);
                    FavStar(ui, rr, r.Id, r.Fav);
                    u.Button(rr, BTN, Ui.L(1360, 15, 1400, 55, 1416, 70), "+", 26, BRIGHT, "sm give " + r.Id);
                }
                else
                {
                    u.Text(rr, r.C3, 15, Ui.L(1138, 0, 1260, 70, 1416, 70), "MiddleLeft", r.C3Color);
                    if (!(spec.Page == "plugins" && !hookTimes)) u.Text(rr, r.C4, 15, Ui.L(1284, 0, 1358, 70, 1416, 70), "MiddleLeft", TEXT);
                    var gb = u.Button(rr, BTN, Ui.L(1360, 15, 1400, 55, 1416, 70), "", 18, TEXT, "sm gear " + spec.Page + " " + r.Id);
                    if (Img("gear") != "") u.Png(gb, Img("gear"), Ui.L(10, 10, 30, 30, 40, 40));
                }
            };
            var first = all ? Math.Min(rows.Count, MaxRows) : rows.Count;
            for (var i = 0; i < first; i++) drawRow(ui, rows[i], i * 72f, i);
            if (!hiddenBuild) { s.PendingRows.Clear(); s.PendingGen++; }   // a new list: rows still on their way for the old one are dropped
            for (var start = first; start < rows.Count && !hiddenBuild; start += MaxRows)
            {
                var from = start; var to = Math.Min(rows.Count, start + MaxRows);
                s.PendingRows.Add(u => { for (var i = from; i < to; i++) drawRow(u, rows[i], i * 72f, i); });
            }
            if (rows.Count == 0) ui.Text(sv, spec.Empty, 22, Ui.L(0, 0, 1416, 120, TW, CH), "MiddleCenter", MUTED);
            if (more && !hiddenBuild) ui.Text(sv, $"Showing the first {cap}. Use search or a filter to find the rest.", 17, Ui.L(0, rows.Count * 72f, 1416, rows.Count * 72f + 70, TW, CH), "MiddleCenter", MUTED);
        }

        private void AmtPicker(Ui ui, string row, string id, int amount)
        {
            var ap = ui.Panel(row, BOX, Ui.L(1110, 15, 1270, 55, 1416, 70), "SM.Amt." + id);
            var bl = ui.Button(ap, BTN, Ui.L(0, 0, 40, 40, 160, 40), "", 18, TEXT, "sm amt " + id + " -1"); if (Img("arr_l") != "") ui.Png(bl, Img("arr_l"), Ui.L(10, 10, 30, 30, 40, 40));
            var br = ui.Button(ap, BTN, Ui.L(120, 0, 160, 40, 160, 40), "", 18, TEXT, "sm amt " + id + " 1"); if (Img("arr_r") != "") ui.Png(br, Img("arr_r"), Ui.L(10, 10, 30, 30, 40, 40));
            ui.Text(ap, "x" + amount, 16, Ui.L(40, 0, 120, 40, 160, 40), "MiddleCenter", BRIGHT);
        }
        private void FavStar(Ui ui, string row, string id, bool fav)
        {
            var fb = ui.Button(row, BTN, Ui.L(1312, 15, 1352, 55, 1416, 70), "", 18, TEXT, "sm fav " + id, "SM.Fav." + id);
            if (Img(fav ? "star_on" : "star_off") != "") ui.Png(fb, Img(fav ? "star_on" : "star_off"), Ui.L(10, 10, 30, 30, 40, 40));
        }

        private void StatsLine(Ui ui)
        {
            var ents = BaseNetworkable.serverEntities.Count;
            var fps = Mathf.RoundToInt(1f / Mathf.Max(0.001f, UnityEngine.Time.smoothDeltaTime));
            ui.Text(UiPage, $"{BasePlayer.activePlayerList.Count} players online, {BasePlayer.sleepingPlayerList.Count} sleepers, {ents:N0} entities, running at {fps} FPS.",
                20, Ui.R(1000, 948, 1860, 988), "UpperRight", TEXT, false, "SM.Stats");
        }

        // the items sidebar's buttons are built one at a time so a category click only replaces the two that change
        // hook time in seconds: newer Oxide gives a TimeSpan, older versions a number
        private static double HookSecs(Plugin pl)
        {
            object t = pl.TotalHookTime;
            return t is TimeSpan ? ((TimeSpan)t).TotalSeconds : Convert.ToDouble(t);
        }
        private static List<string> ItemSideCats() { var c = new List<string> { "ALL" }; c.AddRange(ItemCats); return c; }
        private static float ItemSideCH() => 102f + ItemSideCats().Count * 52 + 16 + 26 + 10 + 32 + 60;   // +60: room to scroll the last line clear of the bottom fade
        private static float ItemSideSW() => 296f * (367.46f - 40f) / (Hx(360) - 40f);
        private int elGen;
        private void ItemSortButton(Ui ui, UiState s, ListSpec spec)
        {
            float CH = ItemSideCH(), SW = ItemSideSW();
            var name = "SM.ISort." + (++elGen); s.ElNames["isort"] = name;
            var srt = FlatBtn(ui, "SM.Side", SORTBOX, Ui.L(0, 0, 296, 50, SW, CH), "", 16, TEXT, "sm sort", name);
            ui.Text(srt, "SORT BY", 16, Ui.L(18, 0, 150, 50, 296, 50));
            ui.Text(srt, (s.Sub ?? "ALL") != "ALL" || !string.IsNullOrEmpty(s.Cat) ? "NAME" : spec.Sorts[Math.Min(s.Sort, spec.Sorts.Count - 1)], 12, Ui.L(150, 0, 282, 50, 296, 50), "MiddleRight", MUTED);
        }
        private void ItemCatButton(Ui ui, UiState s, ListSpec spec, string c)
        {
            float CH = ItemSideCH(), SW = ItemSideSW();
            var y = 102f + ItemSideCats().IndexOf(c) * 52;
            var on = c == "ALL" ? string.IsNullOrEmpty(s.Cat) : s.Cat == c;
            var cnt = c == "ALL" ? spec.Rows.Count : spec.Rows.Count(r => r.Status == c);
            var name = "SM.Cat." + c + "." + (++elGen); s.ElNames["cat:" + c] = name;
            var b = FlatBtn(ui, "SM.Side", on ? GREEN : SIDEROW, Ui.L(0, y, 296, y + 50, SW, CH), "", 15, TEXT, "sm cat " + c, name);
            ui.Text(b, c, 15, Ui.L(18, 0, 220, 50, 296, 50), "MiddleLeft", on ? BRIGHT : TEXT);
            var chip = ui.Panel(b, on ? "0 0 0 0.25" : "0 0 0 0", Ui.L(236, 14, 282, 36, 296, 50));
            ui.Text(chip, cnt.ToString(), 12, Ui.Full, "MiddleCenter", on ? GREENTX : MUTED);
        }

        private void ItemsSidebar(Ui ui, UiState s, ListSpec spec)
        {
            var cats = new List<string> { "ALL" }; cats.AddRange(ItemCats);
            var ry = 102f; var oy = ry + cats.Count * 52 + 16; var CH = ItemSideCH();
            var SW = 296f * (367.46f - 40f) / (Hx(360) - 40f);
            var sv = ui.Scroll("SM.S.Left." + buildPage, Ui.R(40, 170, 367.46f, 936, true), CH, "SM.Side", Accent());
            Func<float, float, float, float, Dictionary<string, object>> L = (y1, y2, x1, x2) => Ui.L(x1, y1, x2, y2, SW, CH);
            ItemSortButton(ui, s, spec);
            ui.Text(sv, "CATEGORY", 17, L(68, 94, 0, 296));
            foreach (var c in cats) ItemCatButton(ui, s, spec, c);
            ui.Text(sv, "OPTIONS", 17, L(oy, oy + 26, 0, 296));
            var son = Opt(s, "items", "SHOW SHORTNAMES", true);
            var cb = ui.Button(sv, son ? GREEN : CHK, L(oy + 36, oy + 68, 0, 32), "", 12, TEXT, "sm opt " + Arg("SHOW SHORTNAMES"));
            if (son && Img("tick") != "") ui.Png(cb, Img("tick"), Ui.L(4, 4, 28, 28, 32, 32));
            ui.Text(sv, "SHOW SHORTNAMES", 15, L(oy + 36, oy + 68, 42, 296));
            // Rust's side lists fade out at the bottom; the extra room at the end lets the last line scroll clear of it
            if (Img("fade_down") != "") ui.Png("SM.S.Left." + buildPage, Img("fade_down"), Ui.R(40, 864, Hx(360), 936, true), null, SideFadeTint(), false);
        }
        // the side panel's colour near its bottom (same mix as the preview's gradient), so the fade blends into it
        private string SideFadeTint()
        {
            var c = ThemeRgb(CI("accent_colour"), CS("custom_colour")); const float w = 0.73f;
            return Fm(0.102f * (1 - w) + c[0] * 0.265f * w) + " " + Fm(0.098f * (1 - w) + c[1] * 0.265f * w) + " " + Fm(0.090f * (1 - w) + c[2] * 0.265f * w) + " 1";
        }

        #endregion

        #region Page data (live server data)

        private static readonly string[] ItemCats = { "WEAPONS", "CONSTRUCTION", "ITEMS", "RESOURCES", "ATTIRE", "TOOLS", "MEDICAL", "FOOD", "AMMO", "TRAPS", "COMPONENTS", "ELECTRICAL", "FUN", "MISC" };
        private static readonly Dictionary<string, int> CatAmount = new Dictionary<string, int>
        { ["WEAPONS"] = 1, ["CONSTRUCTION"] = 1, ["ITEMS"] = 1, ["RESOURCES"] = 1000, ["ATTIRE"] = 1, ["TOOLS"] = 1, ["MEDICAL"] = 5, ["FOOD"] = 5,
          ["AMMO"] = 100, ["TRAPS"] = 1, ["COMPONENTS"] = 10, ["ELECTRICAL"] = 1, ["FUN"] = 1, ["MISC"] = 1 };
        private static readonly int[] Amounts = { 1, 5, 10, 25, 50, 100, 250, 500, 1000, 5000, 10000 };

        private static string CatOf(ItemDefinition d)
        {
            switch (d.category.ToString())
            {
                case "Weapon": return "WEAPONS"; case "Construction": return "CONSTRUCTION"; case "Items": return "ITEMS";
                case "Resources": return "RESOURCES"; case "Attire": return "ATTIRE"; case "Tool": return "TOOLS";
                case "Medical": return "MEDICAL"; case "Food": return "FOOD"; case "Ammunition": return "AMMO";
                case "Traps": return "TRAPS"; case "Component": return "COMPONENTS"; case "Electrical": return "ELECTRICAL";
                case "Fun": return "FUN"; default: return "MISC";
            }
        }

        // SETTINGS > LANGUAGE: the menu's labels in Deutsch, Français, Español and Русский (same order as the LANGUAGE setting)
        private static readonly Dictionary<string, string[]> LangText = new Dictionary<string, string[]>
        {
            ["24 HOUR CLOCK"] = new[] { "24-STUNDEN-UHR", "HORLOGE 24 H", "RELOJ DE 24 H", "24-ЧАСОВОЙ ФОРМАТ" },
            ["ACCENT COLOUR"] = new[] { "AKZENTFARBE", "COULEUR D'ACCENT", "COLOR DE ACENTO", "ЦВЕТ АКЦЕНТА" },
            ["THEME COLOUR"] = new[] { "FARBTHEMA", "COULEUR DU THÈME", "COLOR DEL TEMA", "ЦВЕТ ТЕМЫ" },
            ["BACKGROUND IMAGE"] = new[] { "HINTERGRUNDBILD", "IMAGE DE FOND", "IMAGEN DE FONDO", "ФОНОВОЕ ИЗОБРАЖЕНИЕ" },
            ["ACTION"] = new[] { "AKTION", "ACTION", "ACCIÓN", "ДЕЙСТВИЕ" },
            ["ACTION LOG"] = new[] { "AKTIONSLOG", "JOURNAL", "REGISTRO", "ЖУРНАЛ" },
            ["ACTIONS"] = new[] { "AKTIONEN", "ACTIONS", "ACCIONES", "ДЕЙСТВИЯ" },
            ["ADD STAFF"] = new[] { "TEAM HINZUFÜGEN", "AJOUTER STAFF", "AÑADIR STAFF", "ДОБАВИТЬ" },
            ["ADMIN"] = new[] { "ADMIN", "ADMIN", "ADMIN", "АДМИН" },
            ["ADMINS"] = new[] { "ADMINS", "ADMINS", "ADMINS", "АДМИНЫ" },
            ["ADMINS ONLY"] = new[] { "NUR ADMINS", "ADMINS SEULS", "SOLO ADMINS", "ТОЛЬКО АДМИНЫ" },
            ["AFK"] = new[] { "AFK", "AFK", "AFK", "AFK" },
            ["ALERT SOUND"] = new[] { "ALARMTON", "SON D'ALERTE", "SONIDO DE AVISO", "ЗВУК" },
            ["ALL"] = new[] { "ALLE", "TOUT", "TODO", "ВСЕ" },
            ["ALL PLAYERS"] = new[] { "ALLE SPIELER", "TOUS LES JOUEURS", "TODOS", "ВСЕ ИГРОКИ" },
            ["ALL STAFF"] = new[] { "GANZES TEAM", "TOUT LE STAFF", "TODO EL STAFF", "ВЕСЬ ПЕРСОНАЛ" },
            ["AMMO"] = new[] { "MUNITION", "MUNITIONS", "MUNICIÓN", "ПАТРОНЫ" },
            ["AMOUNT"] = new[] { "MENGE", "QUANTITÉ", "CANTIDAD", "КОЛ-ВО" },
            ["ANNOUNCE ADMIN JOIN"] = new[] { "ADMIN-BEITRITT MELDEN", "ANNONCER LES ADMINS", "ANUNCIAR ADMINS", "ОБЪЯВЛЯТЬ АДМИНОВ" },
            ["APPEARANCE"] = new[] { "AUSSEHEN", "APPARENCE", "APARIENCIA", "ВНЕШНИЙ ВИД" },
            ["ARE YOU SURE?"] = new[] { "BIST DU SICHER?", "TU ES SÛR ?", "¿SEGURO?", "ВЫ УВЕРЕНЫ?" },
            ["AT"] = new[] { "UM", "À", "A LAS", "В" },
            ["ATTIRE"] = new[] { "KLEIDUNG", "TENUE", "ROPA", "ОДЕЖДА" },
            ["AUTO REFRESH"] = new[] { "AUTO-AKTUALISIEREN", "ACTUALISATION AUTO", "AUTO ACTUALIZAR", "АВТООБНОВЛЕНИЕ" },
            ["BACKGROUND IMAGE"] = new[] { "HINTERGRUNDBILD", "IMAGE DE FOND", "IMAGEN DE FONDO", "ФОНОВОЕ ИЗОБРАЖЕНИЕ" },
            ["BACKUP BEFORE WIPE"] = new[] { "BACKUP VOR WIPE", "SAUVEGARDE AVANT WIPE", "COPIA ANTES DEL WIPE", "БЭКАП ПЕРЕД ВАЙПОМ" },
            ["BAN"] = new[] { "BANN", "BAN", "BAN", "БАН" },
            ["BAN PLAYER"] = new[] { "SPIELER BANNEN", "BANNIR LE JOUEUR", "BANEAR JUGADOR", "ЗАБАНИТЬ" },
            ["BANNED"] = new[] { "GEBANNT", "BANNI", "BANEADO", "ЗАБАНЕН" },
            ["BANS"] = new[] { "BANNS", "BANS", "BANEOS", "БАНЫ" },
            ["BLUE"] = new[] { "BLAU", "BLEU", "AZUL", "СИНИЙ" },
            ["ORANGE"] = new[] { "ORANGE", "ORANGE", "NARANJA", "ОРАНЖЕВЫЙ" },
            ["YELLOW"] = new[] { "GELB", "JAUNE", "AMARILLO", "ЖЁЛТЫЙ" },
            ["PURPLE"] = new[] { "LILA", "VIOLET", "MORADO", "ФИОЛЕТОВЫЙ" },
            ["PINK"] = new[] { "ROSA", "ROSE", "ROSA", "РОЗОВЫЙ" },
            ["TEAL"] = new[] { "TÜRKIS", "TURQUOISE", "TURQUESA", "БИРЮЗОВЫЙ" },
            ["GREY"] = new[] { "GRAU", "GRIS", "GRIS", "СЕРЫЙ" },
            ["CUSTOM"] = new[] { "EIGENE", "PERSO", "PERSONALIZADO", "СВОЙ" },
            ["CUSTOM COLOUR"] = new[] { "EIGENE FARBE", "COULEUR PERSO", "COLOR PERSONALIZADO", "СВОЙ ЦВЕТ" },
            ["BLUR TOP BAR ON HOME"] = new[] { "OBERE LEISTE UNSCHARF", "FLOU EN HAUT (ACCUEIL)", "DESENFOCAR BARRA", "РАЗМЫТЬ ВЕРХ НА ГЛАВНОЙ" },
            ["BROADCAST"] = new[] { "RUNDRUF", "ANNONCE", "ANUNCIO", "ОБЪЯВЛЕНИЕ" },
            ["BROADCAST TO ALL"] = new[] { "AN ALLE SENDEN", "ANNONCE À TOUS", "AVISO A TODOS", "ОБЪЯВИТЬ ВСЕМ" },
            ["BUILDING BLOCKED"] = new[] { "BAU BLOCKIERT", "CONSTRUCTION BLOQUÉE", "CONSTRUCCIÓN BLOQ.", "СТРОЙКА ЗАПРЕЩЕНА" },
            ["BY"] = new[] { "VON", "PAR", "POR", "АВТОР" },
            ["CATEGORY"] = new[] { "KATEGORIE", "CATÉGORIE", "CATEGORÍA", "КАТЕГОРИЯ" },
            ["CHANGED"] = new[] { "GEÄNDERT", "MODIFIÉ", "CAMBIADO", "ИЗМЕНЕНО" },
            ["CHANGED ONLY"] = new[] { "NUR GEÄNDERTE", "MODIFIÉS SEULS", "SOLO CAMBIADOS", "ТОЛЬКО ИЗМЕНЁННЫЕ" },
            ["CHAT"] = new[] { "CHAT", "CHAT", "CHAT", "ЧАТ" },
            ["CLEAN RECORD"] = new[] { "SAUBER", "AUCUN ANTÉCÉDENT", "SIN HISTORIAL", "ЧИСТАЯ ИСТОРИЯ" },
            ["CLEAR FILTERS"] = new[] { "FILTER LÖSCHEN", "EFFACER FILTRES", "BORRAR FILTROS", "СБРОС ФИЛЬТРОВ" },
            ["CLOSE"] = new[] { "SCHLIESSEN", "FERMER", "CERRAR", "ЗАКРЫТЬ" },
            ["CLOSED"] = new[] { "GESCHLOSSEN", "FERMÉ", "CERRADO", "ЗАКРЫТО" },
            ["COMPONENTS"] = new[] { "KOMPONENTEN", "COMPOSANTS", "COMPONENTES", "КОМПОНЕНТЫ" },
            ["CONFIRM"] = new[] { "BESTÄTIGEN", "CONFIRMER", "CONFIRMAR", "ПОДТВЕРДИТЬ" },
            ["CONFIRM DANGEROUS ACTIONS"] = new[] { "GEFÄHRLICHES BESTÄTIGEN", "CONFIRMER LES ACTIONS", "CONFIRMAR ACCIONES", "ПОДТВЕРЖДАТЬ ОПАСНОЕ" },
            ["CONFIRM RESTART"] = new[] { "NEUSTART BESTÄTIGEN", "CONFIRMER REDÉMARRAGE", "CONFIRMAR REINICIO", "ПОДТВЕРЖДАТЬ РЕСТАРТ" },
            ["CONFIRM REVOKE"] = new[] { "ENTZUG BESTÄTIGEN", "CONFIRMER RETRAIT", "CONFIRMAR RETIRADA", "ПОДТВЕРЖДАТЬ ОТЗЫВ" },
            ["CONSTRUCTION"] = new[] { "BAU", "CONSTRUCTION", "CONSTRUCCIÓN", "СТРОИТЕЛЬСТВО" },
            ["CREATE GROUP"] = new[] { "GRUPPE ERSTELLEN", "CRÉER LE GROUPE", "CREAR GRUPO", "СОЗДАТЬ ГРУППУ" },
            ["CREATOR"] = new[] { "ERSTELLER", "CRÉATEUR", "CREADOR", "АВТОР" },
            ["CUSTOM BACKGROUND"] = new[] { "EIGENER HINTERGRUND", "FOND PERSONNALISÉ", "FONDO PROPIO", "СВОЙ ФОН" },
            ["DATE FORMAT"] = new[] { "DATUMSFORMAT", "FORMAT DE DATE", "FORMATO DE FECHA", "ФОРМАТ ДАТЫ" },
            ["DECAY"] = new[] { "VERFALL", "DÉGRADATION", "DETERIORO", "ГНИЕНИЕ" },
            ["DEFAULT"] = new[] { "STANDARD", "DÉFAUT", "DEFECTO", "ПО УМОЛЧ." },
            ["DEFAULT GROUP"] = new[] { "STANDARDGRUPPE", "GROUPE PAR DÉFAUT", "GRUPO POR DEFECTO", "ГРУППА ПО УМОЛЧ." },
            ["DEFAULT SORT"] = new[] { "STANDARDSORTIERUNG", "TRI PAR DÉFAUT", "ORDEN POR DEFECTO", "СОРТИРОВКА" },
            ["DELETE NOTE"] = new[] { "NOTIZ LÖSCHEN", "SUPPRIMER LA NOTE", "BORRAR NOTA", "УДАЛИТЬ ЗАМЕТКУ" },
            ["DEMOTE TO MOD"] = new[] { "ZU MOD HERABSTUFEN", "RÉTROGRADER EN MODO", "BAJAR A MOD", "ПОНИЗИТЬ ДО МОДЕРА" },
            ["DIRECT"] = new[] { "DIREKT", "DIRECT", "DIRECTO", "НАПРЯМУЮ" },
            ["DISABLE"] = new[] { "DEAKTIVIEREN", "DÉSACTIVER", "DESACTIVAR", "ОТКЛЮЧИТЬ" },
            ["DISABLED"] = new[] { "DEAKTIVIERT", "DÉSACTIVÉ", "DESACTIVADO", "ОТКЛЮЧЕНО" },
            ["DISCORD WEBHOOK"] = new[] { "DISCORD-WEBHOOK", "WEBHOOK DISCORD", "WEBHOOK DE DISCORD", "ВЕБХУК DISCORD" },
            ["DLC"] = new[] { "DLC", "DLC", "DLC", "DLC" },
            ["ELECTRICAL"] = new[] { "ELEKTRIK", "ÉLECTRIQUE", "ELECTRICIDAD", "ЭЛЕКТРИКА" },
            ["ENABLE"] = new[] { "AKTIVIEREN", "ACTIVER", "ACTIVAR", "ВКЛЮЧИТЬ" },
            ["ENABLED"] = new[] { "AKTIVIERT", "ACTIVÉ", "ACTIVADO", "ВКЛЮЧЕНО" },
            ["ERRORS"] = new[] { "FEHLER", "ERREURS", "ERRORES", "ОШИБКИ" },
            ["FAVOURITES"] = new[] { "FAVORITEN", "FAVORIS", "FAVORITOS", "ИЗБРАННОЕ" },
            ["FILTER"] = new[] { "FILTER", "FILTRE", "FILTRO", "ФИЛЬТР" },
            ["FOOD"] = new[] { "ESSEN", "NOURRITURE", "COMIDA", "ЕДА" },
            ["FULLSCREEN"] = new[] { "VOLLBILD", "PLEIN ÉCRAN", "PANTALLA COMPLETA", "ПОЛНЫЙ ЭКРАН" },
            ["FUN"] = new[] { "SPASS", "FUN", "DIVERSIÓN", "РАЗВЛЕЧЕНИЯ" },
            ["GAMEPLAY"] = new[] { "SPIELABLAUF", "GAMEPLAY", "JUEGO", "ГЕЙМПЛЕЙ" },
            ["GENERAL"] = new[] { "ALLGEMEIN", "GÉNÉRAL", "GENERAL", "ОБЩИЕ" },
            ["GIVE"] = new[] { "GEBEN", "DONNER", "DAR", "ВЫДАТЬ" },
            ["GIVE CUSTOM ITEM"] = new[] { "EIGENES ITEM GEBEN", "DONNER UN OBJET", "DAR OBJETO", "ВЫДАТЬ ПРЕДМЕТ" },
            ["GRANTED"] = new[] { "ERTEILT", "ACCORDÉE", "CONCEDIDO", "ВЫДАНО" },
            ["GRANTED ONLY"] = new[] { "NUR ERTEILTE", "ACCORDÉES SEULES", "SOLO CONCEDIDOS", "ТОЛЬКО ВЫДАННЫЕ" },
            ["GREEN"] = new[] { "GRÜN", "VERT", "VERDE", "ЗЕЛЁНЫЙ" },
            ["GROUP"] = new[] { "GRUPPE", "GROUPE", "GRUPO", "ГРУППА" },
            ["GROUP CHANGED"] = new[] { "GRUPPE GEÄNDERT", "GROUPE MODIFIÉ", "GRUPO CAMBIADO", "ГРУППА ИЗМЕНЕНА" },
            ["HELP"] = new[] { "HILFE", "AIDE", "AYUDA", "ПОМОЩЬ" },
            ["HIDE STAFF IN PLAYER LIST"] = new[] { "TEAM IN LISTE VERBERGEN", "CACHER LE STAFF", "OCULTAR STAFF", "СКРЫТЬ ПЕРСОНАЛ" },
            ["HIGH PING WARNING"] = new[] { "WARNUNG HOHER PING", "ALERTE PING ÉLEVÉ", "AVISO DE PING ALTO", "ВЫСОКИЙ ПИНГ" },
            ["HIGHLIGHT HISTORY"] = new[] { "VERLAUF MARKIEREN", "SURLIGNER HISTORIQUE", "RESALTAR HISTORIAL", "ВЫДЕЛЯТЬ ИСТОРИЮ" },
            ["HISTORY"] = new[] { "VERLAUF", "HISTORIQUE", "HISTORIAL", "ИСТОРИЯ" },
            ["HOME"] = new[] { "START", "ACCUEIL", "INICIO", "ГЛАВНАЯ" },
            ["HOOK TIME"] = new[] { "HOOK-ZEIT", "TEMPS HOOK", "TIEMPO HOOK", "ВРЕМЯ ХУКА" },
            ["IN A TEAM"] = new[] { "IM TEAM", "EN ÉQUIPE", "EN EQUIPO", "В КОМАНДЕ" },
            ["INHERITED"] = new[] { "GEERBT", "HÉRITÉE", "HEREDADO", "УНАСЛЕДОВАНО" },
            ["INVENTORY"] = new[] { "INVENTAR", "INVENTAIRE", "INVENTARIO", "ИНВЕНТАРЬ" },
            ["ITEM"] = new[] { "ITEM", "OBJET", "OBJETO", "ПРЕДМЕТ" },
            ["ITEMS"] = new[] { "ITEMS", "OBJETS", "OBJETOS", "ПРЕДМЕТЫ" },
            ["KICK"] = new[] { "KICK", "EXPULSER", "EXPULSAR", "КИК" },
            ["KICKED"] = new[] { "GEKICKT", "EXPULSÉ", "EXPULSADO", "КИКНУТ" },
            ["KICKS"] = new[] { "KICKS", "EXPULSIONS", "EXPULSIONES", "КИКИ" },
            ["LANGUAGE"] = new[] { "SPRACHE", "LANGUE", "IDIOMA", "ЯЗЫК" },
            ["LAST SEEN"] = new[] { "ZULETZT GESEHEN", "VU LE", "ÚLTIMA VEZ", "БЫЛ В СЕТИ" },
            ["LATEST REPORTS"] = new[] { "NEUESTE MELDUNGEN", "DERNIERS SIGNALEMENTS", "ÚLTIMOS REPORTES", "ПОСЛЕДНИЕ ЖАЛОБЫ" },
            ["LOG ADMIN ACTIONS"] = new[] { "ADMIN-AKTIONEN LOGGEN", "JOURNALISER LES ADMINS", "REGISTRAR ADMINS", "ЛОГ ДЕЙСТВИЙ АДМИНОВ" },
            ["LOGO IMAGE"] = new[] { "LOGOBILD", "IMAGE DU LOGO", "IMAGEN DEL LOGO", "ЛОГОТИП" },
            ["MEDICAL"] = new[] { "MEDIZIN", "MÉDICAL", "MÉDICO", "МЕДИЦИНА" },
            ["MENU SIZE"] = new[] { "MENÜGRÖSSE", "TAILLE DU MENU", "TAMAÑO DEL MENÚ", "РАЗМЕР МЕНЮ" },
            ["MISC"] = new[] { "SONSTIGES", "DIVERS", "VARIOS", "РАЗНОЕ" },
            ["MOD"] = new[] { "MOD", "MODO", "MOD", "МОДЕР" },
            ["MUTE"] = new[] { "STUMM", "MUET", "SILENCIAR", "МУТ" },
            ["MUTED"] = new[] { "STUMM", "MUET", "SILENCIADO", "В МУТЕ" },
            ["MUTES"] = new[] { "STUMMS", "MUETS", "SILENCIOS", "МУТЫ" },
            ["NAME"] = new[] { "NAME", "NOM", "NOMBRE", "ИМЯ" },
            ["NEW"] = new[] { "NEU", "NOUVEAU", "NUEVO", "НОВОЕ" },
            ["NEW GROUP"] = new[] { "NEUE GRUPPE", "NOUVEAU GROUPE", "NUEVO GRUPO", "НОВАЯ ГРУППА" },
            ["NEW PLAYERS"] = new[] { "NEUE SPIELER", "NOUVEAUX JOUEURS", "JUGADORES NUEVOS", "НОВЫЕ ИГРОКИ" },
            ["NEW REPORT ALERT"] = new[] { "NEUE MELDUNG ALARM", "ALERTE SIGNALEMENT", "AVISO DE REPORTE", "УВЕДОМЛЕНИЕ О ЖАЛОБЕ" },
            ["NONE"] = new[] { "KEINE", "AUCUN", "NINGUNO", "НЕТ" },
            ["NOT GRANTED"] = new[] { "NICHT ERTEILT", "NON ACCORDÉE", "NO CONCEDIDO", "НЕ ВЫДАНО" },
            ["NOTE"] = new[] { "NOTIZ", "NOTE", "NOTA", "ЗАМЕТКА" },
            ["NOTES"] = new[] { "NOTIZEN", "NOTES", "NOTAS", "ЗАМЕТКИ" },
            ["NOTIFICATIONS"] = new[] { "BENACHRICHTIGUNGEN", "NOTIFICATIONS", "NOTIFICACIONES", "УВЕДОМЛЕНИЯ" },
            ["OFF"] = new[] { "AUS", "NON", "NO", "ВЫКЛ" },
            ["OFFLINE"] = new[] { "OFFLINE", "HORS LIGNE", "DESCONECTADO", "НЕ В СЕТИ" },
            ["ON"] = new[] { "AN", "OUI", "SÍ", "ВКЛ" },
            ["ONLINE"] = new[] { "ONLINE", "EN LIGNE", "EN LÍNEA", "В СЕТИ" },
            ["ONLINE NOW"] = new[] { "JETZT ONLINE", "EN LIGNE", "EN LÍNEA", "СЕЙЧАС В СЕТИ" },
            ["ONLINE ONLY"] = new[] { "NUR ONLINE", "EN LIGNE SEULS", "SOLO EN LÍNEA", "ТОЛЬКО В СЕТИ" },
            ["OPEN"] = new[] { "OFFEN", "OUVERT", "ABIERTO", "ОТКРЫТО" },
            ["OPEN COMMAND"] = new[] { "ÖFFNEN-BEFEHL", "COMMANDE D'OUVERTURE", "COMANDO PARA ABRIR", "КОМАНДА ОТКРЫТИЯ" },
            ["OPTIONS"] = new[] { "OPTIONEN", "OPTIONS", "OPCIONES", "ОПЦИИ" },
            ["OTHER"] = new[] { "ANDERE", "AUTRE", "OTRO", "ДРУГОЕ" },
            ["OWNER"] = new[] { "BESITZER", "PROPRIÉTAIRE", "DUEÑO", "ВЛАДЕЛЕЦ" },
            ["PERFORMANCE"] = new[] { "LEISTUNG", "PERFORMANCES", "RENDIMIENTO", "ПРОИЗВОДИТЕЛЬНОСТЬ" },
            ["PERMISSION"] = new[] { "BERECHTIGUNG", "PERMISSION", "PERMISO", "РАЗРЕШЕНИЕ" },
            ["PERMISSIONS"] = new[] { "RECHTE", "PERMISSIONS", "PERMISOS", "ПРАВА" },
            ["PING"] = new[] { "PING", "PING", "PING", "ПИНГ" },
            ["PLAYER"] = new[] { "SPIELER", "JOUEUR", "JUGADOR", "ИГРОК" },
            ["PLAYER REPORT"] = new[] { "SPIELERMELDUNG", "SIGNALEMENT", "REPORTE", "ЖАЛОБА" },
            ["PLAYERS"] = new[] { "SPIELER", "JOUEURS", "JUGADORES", "ИГРОКИ" },
            ["PLAYERS PER PAGE"] = new[] { "SPIELER PRO SEITE", "JOUEURS PAR PAGE", "JUGADORES POR PÁGINA", "ИГРОКОВ НА СТРАНИЦЕ" },
            ["PLAYTIME"] = new[] { "SPIELZEIT", "TEMPS DE JEU", "TIEMPO DE JUEGO", "ВРЕМЯ ИГРЫ" },
            ["PLUGIN"] = new[] { "PLUGIN", "PLUGIN", "PLUGIN", "ПЛАГИН" },
            ["PLUGINS"] = new[] { "PLUGINS", "PLUGINS", "PLUGINS", "ПЛАГИНЫ" },
            ["PLUGINS & PERMISSIONS"] = new[] { "PLUGINS & RECHTE", "PLUGINS & PERMISSIONS", "PLUGINS Y PERMISOS", "ПЛАГИНЫ И ПРАВА" },
            ["PROMOTE TO ADMIN"] = new[] { "ZU ADMIN BEFÖRDERN", "PROMOUVOIR ADMIN", "SUBIR A ADMIN", "ПОВЫСИТЬ ДО АДМИНА" },
            ["QUICK ACTIONS"] = new[] { "SCHNELLAKTIONEN", "ACTIONS RAPIDES", "ACCIONES RÁPIDAS", "БЫСТРЫЕ ДЕЙСТВИЯ" },
            ["REASON"] = new[] { "GRUND", "RAISON", "MOTIVO", "ПРИЧИНА" },
            ["RECEIVED"] = new[] { "ERHALTEN", "REÇU", "RECIBIDO", "ПОЛУЧЕНО" },
            ["RECENT"] = new[] { "ZULETZT", "RÉCENTS", "RECIENTES", "НЕДАВНИЕ" },
            ["RED"] = new[] { "ROT", "ROUGE", "ROJO", "КРАСНЫЙ" },
            ["REFRESH"] = new[] { "AKTUALISIEREN", "ACTUALISER", "ACTUALIZAR", "ОБНОВИТЬ" },
            ["REFRESH INTERVAL"] = new[] { "AKTUALISIERUNGSRATE", "INTERVALLE D'ACTUALISATION", "INTERVALO", "ИНТЕРВАЛ ОБНОВЛЕНИЯ" },
            ["RELOAD"] = new[] { "NEU LADEN", "RECHARGER", "RECARGAR", "ПЕРЕЗАГРУЗИТЬ" },
            ["RELOAD ALL"] = new[] { "ALLE NEU LADEN", "TOUT RECHARGER", "RECARGAR TODO", "ПЕРЕЗАГРУЗИТЬ ВСЁ" },
            ["REMOVE STAFF"] = new[] { "AUS TEAM ENTFERNEN", "RETIRER DU STAFF", "QUITAR STAFF", "УБРАТЬ ИЗ ПЕРСОНАЛА" },
            ["REPORT"] = new[] { "MELDUNG", "SIGNALEMENT", "REPORTE", "ЖАЛОБА" },
            ["REPORTED"] = new[] { "GEMELDET", "SIGNALÉ", "REPORTADO", "ЖАЛОБА" },
            ["REPORTED BY"] = new[] { "GEMELDET VON", "SIGNALÉ PAR", "REPORTADO POR", "ОТ КОГО" },
            ["REPORTED PLAYER"] = new[] { "GEMELDETER SPIELER", "JOUEUR SIGNALÉ", "JUGADOR REPORTADO", "НА КОГО" },
            ["REPORTS"] = new[] { "MELDUNGEN", "SIGNALEMENTS", "REPORTES", "ЖАЛОБЫ" },
            ["REPORTS SHOWN"] = new[] { "ANGEZEIGTE MELDUNGEN", "SIGNALEMENTS AFFICHÉS", "REPORTES MOSTRADOS", "ПОКАЗЫВАТЬ ЖАЛОБ" },
            ["REQUIRED PERMISSION"] = new[] { "BENÖTIGTE BERECHTIGUNG", "PERMISSION REQUISE", "PERMISO NECESARIO", "НУЖНОЕ РАЗРЕШЕНИЕ" },
            ["RESET"] = new[] { "ZURÜCKSETZEN", "RÉINITIALISER", "RESTABLECER", "СБРОС" },
            ["RESET ALL SETTINGS"] = new[] { "ALLES ZURÜCKSETZEN", "TOUT RÉINITIALISER", "RESTABLECER TODO", "СБРОСИТЬ ВСЁ" },
            ["RESET TO DEFAULT"] = new[] { "AUF STANDARD", "PAR DÉFAUT", "RESTABLECER", "ПО УМОЛЧАНИЮ" },
            ["RESOURCES"] = new[] { "RESSOURCEN", "RESSOURCES", "RECURSOS", "РЕСУРСЫ" },
            ["RESTART WARNING"] = new[] { "NEUSTART-WARNUNG", "AVERTISSEMENT REDÉMARRAGE", "AVISO DE REINICIO", "ПРЕДУПРЕЖДЕНИЕ О РЕСТАРТЕ" },
            ["REVOKED ONLY"] = new[] { "NUR ENTZOGENE", "RETIRÉES SEULES", "SOLO RETIRADOS", "ТОЛЬКО ОТОЗВАННЫЕ" },
            ["ROLE"] = new[] { "ROLLE", "RÔLE", "ROL", "РОЛЬ" },
            ["SAVE"] = new[] { "SPEICHERN", "ENREGISTRER", "GUARDAR", "СОХРАНИТЬ" },
            ["SAVE BEFORE RESTART"] = new[] { "VOR NEUSTART SPEICHERN", "SAUVER AVANT REDÉMARRAGE", "GUARDAR ANTES", "СОХРАНЯТЬ ПЕРЕД РЕСТАРТОМ" },
            ["SAVE CHANGES"] = new[] { "ÄNDERUNGEN SPEICHERN", "ENREGISTRER", "GUARDAR CAMBIOS", "СОХРАНИТЬ" },
            ["SAVE CONFIG"] = new[] { "KONFIG SPEICHERN", "SAUVER LA CONFIG", "GUARDAR CONFIG", "СОХРАНИТЬ КОНФИГ" },
            ["SAVE GROUP"] = new[] { "GRUPPE SPEICHERN", "ENREGISTRER LE GROUPE", "GUARDAR GRUPO", "СОХРАНИТЬ ГРУППУ" },
            ["SAVE NOTE"] = new[] { "NOTIZ SPEICHERN", "ENREGISTRER LA NOTE", "GUARDAR NOTA", "СОХРАНИТЬ ЗАМЕТКУ" },
            ["SAVING"] = new[] { "SPEICHERN", "SAUVEGARDE", "GUARDADO", "СОХРАНЕНИЕ" },
            ["SEARCH"] = new[] { "SUCHEN", "RECHERCHE", "BUSCAR", "ПОИСК" },
            ["SECURITY"] = new[] { "SICHERHEIT", "SÉCURITÉ", "SEGURIDAD", "БЕЗОПАСНОСТЬ" },
            ["SELF"] = new[] { "SELBST", "SOI", "UNO MISMO", "СЕБЕ" },
            ["SEND"] = new[] { "SENDEN", "ENVOYER", "ENVIAR", "ОТПРАВИТЬ" },
            ["SEND WARNING"] = new[] { "VERWARNUNG SENDEN", "ENVOYER L'AVERTISSEMENT", "ENVIAR AVISO", "ОТПРАВИТЬ" },
            ["SERVER"] = new[] { "SERVER", "SERVEUR", "SERVIDOR", "СЕРВЕР" },
            ["SERVER & ADMIN"] = new[] { "SERVER & ADMIN", "SERVEUR & ADMIN", "SERVIDOR Y ADMIN", "СЕРВЕР И АДМИН" },
            ["SERVER SETTING"] = new[] { "SERVEREINSTELLUNG", "PARAMÈTRE SERVEUR", "AJUSTE DEL SERVIDOR", "НАСТРОЙКА СЕРВЕРА" },
            ["SETTING"] = new[] { "EINSTELLUNG", "PARAMÈTRE", "AJUSTE", "НАСТРОЙКА" },
            ["SETTINGS"] = new[] { "EINSTELLUNGEN", "PARAMÈTRES", "AJUSTES", "НАСТРОЙКИ" },
            ["SHOW DESCRIPTIONS"] = new[] { "BESCHREIBUNGEN ZEIGEN", "AFFICHER DESCRIPTIONS", "MOSTRAR DESCRIPCIONES", "ПОКАЗАТЬ ОПИСАНИЯ" },
            ["SHOW DISABLED"] = new[] { "DEAKTIVIERTE ZEIGEN", "AFFICHER DÉSACTIVÉS", "MOSTRAR DESACTIVADOS", "ПОКАЗАТЬ ОТКЛЮЧЁННЫЕ" },
            ["SHOW HOOK TIMES"] = new[] { "HOOK-ZEITEN ZEIGEN", "AFFICHER TEMPS HOOK", "MOSTRAR TIEMPOS", "ПОКАЗАТЬ ВРЕМЯ ХУКОВ" },
            ["SHOW LATEST REPORTS"] = new[] { "NEUESTE MELDUNGEN ZEIGEN", "DERNIERS SIGNALEMENTS", "MOSTRAR REPORTES", "ПОКАЗАТЬ ЖАЛОБЫ" },
            ["SHOW QUICK ACTIONS"] = new[] { "SCHNELLAKTIONEN ZEIGEN", "ACTIONS RAPIDES", "MOSTRAR ACCIONES", "ПОКАЗАТЬ ДЕЙСТВИЯ" },
            ["SHOW SHORTNAMES"] = new[] { "KURZNAMEN ZEIGEN", "AFFICHER NOMS COURTS", "MOSTRAR NOMBRES CORTOS", "ПОКАЗАТЬ КОРОТКИЕ ИМЕНА" },
            ["SHOW SLEEPERS"] = new[] { "SCHLÄFER ZEIGEN", "AFFICHER DORMEURS", "MOSTRAR DURMIENTES", "ПОКАЗАТЬ СПЯЩИХ" },
            ["SHOW SM BUTTON"] = new[] { "SM-KNOPF ZEIGEN", "AFFICHER BOUTON SM", "MOSTRAR BOTÓN SM", "ПОКАЗАТЬ КНОПКУ SM" },
            ["SHOW STEAM IDS"] = new[] { "STEAM-IDS ZEIGEN", "AFFICHER STEAM ID", "MOSTRAR STEAM ID", "ПОКАЗАТЬ STEAM ID" },
            ["SHOW VERSIONS"] = new[] { "VERSIONEN ZEIGEN", "AFFICHER VERSIONS", "MOSTRAR VERSIONES", "ПОКАЗАТЬ ВЕРСИИ" },
            ["SLEEPERS"] = new[] { "SCHLÄFER", "DORMEURS", "DURMIENTES", "СПЯЩИЕ" },
            ["SLEEPING"] = new[] { "SCHLÄFT", "ENDORMI", "DURMIENDO", "СПИТ" },
            ["SLOW HOOK WARNING"] = new[] { "LANGSAME HOOKS WARNEN", "ALERTE HOOK LENT", "AVISO HOOK LENTO", "МЕДЛЕННЫЕ ХУКИ" },
            ["SOLO"] = new[] { "SOLO", "SOLO", "SOLO", "СОЛО" },
            ["SORT BY"] = new[] { "SORTIEREN", "TRIER PAR", "ORDENAR", "СОРТИРОВКА" },
            ["SOURCE"] = new[] { "QUELLE", "SOURCE", "ORIGEN", "ИСТОЧНИК" },
            ["SPECTATE"] = new[] { "ZUSCHAUEN", "OBSERVER", "OBSERVAR", "НАБЛЮДАТЬ" },
            ["STAFF"] = new[] { "TEAM", "STAFF", "STAFF", "ПЕРСОНАЛ" },
            ["STAFF CHAT TAG"] = new[] { "TEAM-CHAT-TAG", "TAG DU STAFF", "ETIQUETA STAFF", "ТЕГ ПЕРСОНАЛА" },
            ["STATUS"] = new[] { "STATUS", "STATUT", "ESTADO", "СТАТУС" },
            ["STEAM ID"] = new[] { "STEAM-ID", "STEAM ID", "STEAM ID", "STEAM ID" },
            ["TEAM"] = new[] { "TEAM", "ÉQUIPE", "EQUIPO", "КОМАНДА" },
            ["TELEPORT"] = new[] { "TELEPORT", "TÉLÉPORTER", "TELETRANSPORTE", "ТЕЛЕПОРТ" },
            ["TELEPORT TO SLEEPER"] = new[] { "ZUM SCHLÄFER", "VERS LE DORMEUR", "IR AL DURMIENTE", "К СПЯЩЕМУ" },
            ["TIME"] = new[] { "ZEIT", "HEURE", "HORA", "ВРЕМЯ" },
            ["TIP"] = new[] { "TIPP", "ASTUCE", "CONSEJO", "СОВЕТ" },
            ["TOOLS"] = new[] { "WERKZEUGE", "OUTILS", "HERRAMIENTAS", "ИНСТРУМЕНТЫ" },
            ["TRAPS"] = new[] { "FALLEN", "PIÈGES", "TRAMPAS", "ЛОВУШКИ" },
            ["TYPE"] = new[] { "TYP", "TYPE", "TIPO", "ТИП" },
            ["UNBAN"] = new[] { "ENTBANNEN", "DÉBANNIR", "DESBANEAR", "РАЗБАН" },
            ["UNBANNED"] = new[] { "ENTBANNT", "DÉBANNI", "DESBANEADO", "РАЗБАНЕН" },
            ["UNMUTED"] = new[] { "ENTSTUMMT", "DÉMUTÉ", "SIN SILENCIO", "РАЗМУЧЕН" },
            ["USERS"] = new[] { "NUTZER", "UTILISATEURS", "USUARIOS", "ПОЛЬЗОВАТЕЛИ" },
            ["VALUE"] = new[] { "WERT", "VALEUR", "VALOR", "ЗНАЧЕНИЕ" },
            ["VERSION"] = new[] { "VERSION", "VERSION", "VERSIÓN", "ВЕРСИЯ" },
            ["VIEW PLAYER"] = new[] { "SPIELER ANSEHEN", "VOIR LE JOUEUR", "VER JUGADOR", "ОТКРЫТЬ ИГРОКА" },
            ["VIP"] = new[] { "VIP", "VIP", "VIP", "VIP" },
            ["WARN"] = new[] { "VERWARNEN", "AVERTIR", "ADVERTIR", "ПРЕДУПРЕДИТЬ" },
            ["WARN PLAYER"] = new[] { "SPIELER VERWARNEN", "AVERTIR LE JOUEUR", "ADVERTIR JUGADOR", "ПРЕДУПРЕДИТЬ" },
            ["WARNED"] = new[] { "VERWARNT", "AVERTI", "ADVERTIDO", "ПРЕДУПРЕЖДЁН" },
            ["WARNINGS"] = new[] { "VERWARNUNGEN", "AVERTISSEMENTS", "ADVERTENCIAS", "ПРЕДУПРЕЖДЕНИЯ" },
            ["WEAPONS"] = new[] { "WAFFEN", "ARMES", "ARMAS", "ОРУЖИЕ" },
            ["WHEN"] = new[] { "WANN", "QUAND", "CUÁNDO", "КОГДА" },
            ["WORLD"] = new[] { "WELT", "MONDE", "MUNDO", "МИР" },
            ["X"] = new[] { "X", "X", "X", "X" },
            ["YES, DO IT"] = new[] { "JA, AUSFÜHREN", "OUI, VALIDER", "SÍ, HAZLO", "ДА, ВЫПОЛНИТЬ" }
        };
        private string Translate(string t)
        {
            var l = CI("language"); if (l <= 0 || l > 4 || string.IsNullOrEmpty(t) || t.Length > 40) return t;
            string[] v; if (!LangText.TryGetValue(t.ToUpperInvariant(), out v)) return t;
            var r = v[l - 1];
            return t == t.ToUpperInvariant() ? r : r.Substring(0, 1) + r.Substring(1).ToLowerInvariant();   // "Save" stays in sentence case
        }

        // SERVER page: the convars it manages (name, category)
        private static readonly string[][] Convars =
        {
            new[] { "server.hostname", "SERVER" }, new[] { "server.description", "SERVER" }, new[] { "server.maxplayers", "SERVER" },
            new[] { "server.headerimage", "SERVER" }, new[] { "server.url", "SERVER" }, new[] { "server.worldsize", "WORLD" },
            new[] { "server.seed", "WORLD" }, new[] { "server.saveinterval", "SAVING" }, new[] { "server.tickrate", "PERFORMANCE" },
            new[] { "fps.limit", "PERFORMANCE" }, new[] { "server.pve", "GAMEPLAY" }, new[] { "server.radiation", "GAMEPLAY" },
            new[] { "server.stability", "GAMEPLAY" }, new[] { "decay.scale", "DECAY" }, new[] { "decay.upkeep", "DECAY" },
            new[] { "env.time", "TIME" }, new[] { "env.progresstime", "TIME" }, new[] { "time.daylength", "TIME" }, new[] { "time.nightlength", "TIME" },
            new[] { "server.globalchat", "CHAT" }, new[] { "antihack.enabled", "SECURITY" }, new[] { "server.secure", "SECURITY" },
        };
        private string ConvarValue(string name)
        {
            // day / night length: Rust has no convar for these, so the plugin runs them (minutes, "default" = Rust's own cycle)
            if (name == "time.daylength") return data.DayLength > 0 ? data.DayLength.ToString("0.#") : "default";
            if (name == "time.nightlength") return data.NightLength > 0 ? data.NightLength.ToString("0.#") : "default";
            if (name == "env.time") { var e = ConsoleSystem.Index.Server.Find(name); float h; return e != null && float.TryParse(e.String, out h) ? h.ToString("0.0") : "-"; }
            var c = ConsoleSystem.Index.Server.Find(name);
            return c == null ? "-" : c.String;
        }

        private List<string> StaffIds(string group)
            => permission.GetUsersInGroup(group).Select(u => u.Split(' ')[0]).ToList();
        private string RoleOf(string id)
        {
            ulong uid; ulong.TryParse(id, out uid);
            if (ServerUsers.Is(uid, ServerUsers.UserGroup.Owner)) return "OWNER";
            if (permission.UserHasGroup(id, "admin")) return "ADMIN";
            if (permission.UserHasGroup(id, "mod") || ServerUsers.Is(uid, ServerUsers.UserGroup.Moderator)) return "MOD";
            return null;
        }
        private string NameOf(string id)
        {
            ulong uid; ulong.TryParse(id, out uid);
            var bp = BasePlayer.FindByID(uid) ?? BasePlayer.FindSleeping(uid);
            if (bp != null) return bp.displayName;
            PlayerRec r; return data.Players.TryGetValue(id, out r) && !string.IsNullOrEmpty(r.Name) ? r.Name : id;
        }

        private readonly Dictionary<ulong, Vector3> lastPos = new Dictionary<ulong, Vector3>();
        private readonly Dictionary<ulong, double> lastMove = new Dictionary<ulong, double>();

        private ListSpec SpecPlayers(UiState s)
        {
            var spec = new ListSpec { Page = "players", SearchHint = "players", Yellow = "BROADCAST TO ALL", YellowCmd = "sm broadcast", Empty = "No players here" };
            spec.Sorts.AddRange(new[] { "PLAYTIME", "PING", "NAME" });
            var openReports = new HashSet<string>(data.Reports.Where(r => r.Status == "OPEN").Select(r => r.TargetId));
            var hideStaff = CB("hide_staff_in_player_list");
            Action<BasePlayer, string> add = (bp, status) =>
            {
                var id = bp.UserIDString; var rec = Rec(id, bp.displayName);
                if (hideStaff && RoleOf(id) != null) return;
                var online = status == "ONLINE" || status == "AFK";
                var ping = online && bp.net?.connection != null ? Network.Net.sv.GetAveragePing(bp.net.connection) : -1;
                var play = rec.PlaySeconds + (online ? Math.Max(0, Now - rec.LastSeen) : 0);
                var r = new Row { Id = id, Name = bp.displayName, Sid = id, Status = status, C3 = ping >= 0 ? ping + " ms" : "-",
                    C4 = $"{(int)(play / 3600)}h {(int)(play % 3600 / 60):00}m" };
                if (ping > CF("high_ping_warning")) r.C3Color = RED;
                var role = RoleOf(id);
                if (role != null) r.Tags.Add(role);
                if (bp.currentTeam != 0) r.Tags.Add("TEAM"); else r.Tags.Add("SOLO");
                if (Now - rec.FirstSeen < 86400) r.Tags.Add("NEW");
                r.Subs.Add("ALL");
                if (online) r.Subs.Add("ONLINE");
                if (status == "SLEEPING") r.Subs.Add("SLEEPERS");
                if (role != null || bp.IsAdmin) r.Subs.Add("ADMINS");
                if (rec.Muted) r.Subs.Add("MUTED");
                if (openReports.Contains(id)) r.Subs.Add("REPORTED");
                r.Filters.Add("ALL PLAYERS");
                r.Filters.Add(bp.currentTeam != 0 ? "IN A TEAM" : "SOLO");
                if (Now - rec.FirstSeen < 86400) r.Filters.Add("NEW PLAYERS");
                if (online && bp.IsBuildingBlocked()) r.Filters.Add("BUILDING BLOCKED");
                r.Hi = Opt(s, "players", "HIGHLIGHT HISTORY", true) && rec.History.Count > 0;
                r.Sort["PLAYTIME"] = -play; r.Sort["PING"] = ping < 0 ? 9999 : ping; r.Sort["NAME"] = bp.displayName;
                spec.Rows.Add(r);
            };
            foreach (var bp in BasePlayer.activePlayerList)
            {
                double lm; var afk = lastMove.TryGetValue(bp.userID, out lm) && Now - lm > 300;
                add(bp, afk ? "AFK" : "ONLINE");
            }
            foreach (var bp in BasePlayer.sleepingPlayerList) add(bp, "SLEEPING");
            foreach (var u in ServerUsers.GetAll(ServerUsers.UserGroup.Banned))
            {
                var id = u.steamid.ToString(); var rec = Rec(id, u.username);
                var r = new Row { Id = id, Name = string.IsNullOrEmpty(u.username) ? id : u.username, Sid = id, Status = "BANNED", C3 = "-",
                    C4 = $"{(int)(rec.PlaySeconds / 3600)}h {(int)(rec.PlaySeconds % 3600 / 60):00}m" };
                r.Tags.Add("BANNED"); r.Subs.Add("ALL"); r.Subs.Add("BANNED"); r.Filters.Add("ALL PLAYERS");
                r.Hi = Opt(s, "players", "HIGHLIGHT HISTORY", true) && rec.History.Count > 0;
                r.Sort["PLAYTIME"] = -rec.PlaySeconds; r.Sort["PING"] = 9999; r.Sort["NAME"] = r.Name;
                spec.Rows.Add(r);
            }
            var showSleepers = Opt(s, "players", "SHOW SLEEPERS", CB("show_sleepers"));
            foreach (var t in new[] { "ALL", "ONLINE", "SLEEPERS", "ADMINS", "BANNED", "MUTED", "REPORTED" })
                spec.Subs.Add(new[] { t, spec.Rows.Count(r => r.Subs.Contains(t) || (t == "ONLINE" && showSleepers && r.Subs.Contains("SLEEPERS"))).ToString() });
            foreach (var f in new[] { "ALL PLAYERS", "IN A TEAM", "SOLO", "NEW PLAYERS", "BUILDING BLOCKED" })
                spec.Filters.Add(new[] { f, spec.Rows.Count(r => r.Filters.Contains(f)).ToString() });
            spec.Options.Add(new[] { "SHOW STEAM IDS", CB("show_steam_ids") ? "1" : "0" });
            spec.Options.Add(new[] { "SHOW SLEEPERS", CB("show_sleepers") ? "1" : "0" });
            spec.Options.Add(new[] { "HIGHLIGHT HISTORY", "1" });
            return spec;
        }

        private ListSpec SpecItems(BasePlayer p, UiState s)
        {
            var spec = new ListSpec { Page = "items", Yellow = "GIVE CUSTOM ITEM", YellowCmd = "sm give_custom_open", Items = true, BadgeW = 100,
                Columns = new[] { "ITEM", "CATEGORY", "AMOUNT", "" }, Empty = "No items here" };
            spec.Sorts.AddRange(new[] { "NAME", "CATEGORY", "AMOUNT" });
            List<string> favs; data.Favourites.TryGetValue(p.UserIDString, out favs); favs = favs ?? new List<string>();
            Dictionary<string, double> recent; data.Recent.TryGetValue(p.UserIDString, out recent); recent = recent ?? new Dictionary<string, double>();
            foreach (var d in ItemManager.itemList)
            {
                if (d.hidden || d.displayName == null || string.IsNullOrEmpty(d.displayName.english) || d.displayName.english.StartsWith("#")) continue;
                var cat = CatOf(d); int amt;
                if (!s.Amount.TryGetValue(d.shortname, out amt)) amt = CatAmount[cat];
                var r = new Row { Id = d.shortname, Short = d.shortname, Name = d.displayName.english, Sid = d.shortname, Status = cat, ItemId = d.itemid,
                    Amount = amt, Fav = favs.Contains(d.shortname) };
                r.Subs.Add("ALL");
                if (r.Fav) r.Subs.Add("FAVOURITES");
                if (recent.ContainsKey(d.shortname)) r.Subs.Add("RECENT");
                if (d.steamDlc != null) r.Subs.Add("DLC");
                if (data.NewItems.Contains(d.shortname)) r.Subs.Add("NEW");
                r.Sort["NAME"] = r.Name; r.Sort["CATEGORY"] = cat + r.Name; r.Sort["AMOUNT"] = -amt;
                r.Sort["RECENT"] = recent.ContainsKey(d.shortname) ? recent[d.shortname] : 0d;
                spec.Rows.Add(r);
            }
            foreach (var t in new[] { "ALL", "FAVOURITES", "RECENT", "DLC", "NEW" })
                spec.Subs.Add(new[] { t, spec.Rows.Count(r => r.Subs.Contains(t)).ToString() });
            return spec;
        }

        private ListSpec SpecPlugins(UiState s)
        {
            var spec = new ListSpec { Page = "plugins", Yellow = "RELOAD ALL", YellowCmd = "sm pl reloadall", FilterTitle = "CREATOR", BadgeW = 90,
                Columns = new[] { "NAME", "STATUS", "VERSION", "HOOK TIME" }, Empty = "No plugins here" };
            spec.Sorts.AddRange(new[] { "ENABLED", "NAME", "HOOK TIME" });
            var loaded = plugins.GetAll().Where(pl => !pl.IsCorePlugin).ToList();
            foreach (var pl in loaded)
            {
                var r = new Row { Id = pl.Name, Name = pl.Name, Status = "ENABLED", C3 = pl.Version.ToString(), C4 = HookSecs(pl).ToString("0.00", CultureInfo.InvariantCulture) + "s" };
                r.Tags.Add("BY " + (pl.Author ?? "?").ToUpper());
                if (HookSecs(pl) > CF("slow_hook_warning") * 10) r.C3Color = TEXT;
                r.Subs.Add("ALL"); r.Subs.Add("ENABLED"); r.Filters.Add((pl.Author ?? "?").ToUpper());
                r.Sort["ENABLED"] = 0; r.Sort["NAME"] = pl.Name; r.Sort["HOOK TIME"] = -HookSecs(pl);
                spec.Rows.Add(r);
            }
            foreach (var name in data.DisabledPlugins.Where(n => loaded.All(pl => pl.Name != n)))
            {
                var r = new Row { Id = name, Name = name, Status = "DISABLED", C3 = "-", C4 = "-" };
                r.Subs.Add("ALL"); r.Subs.Add("DISABLED"); r.Sort["ENABLED"] = 1; r.Sort["NAME"] = name; r.Sort["HOOK TIME"] = 0d;
                spec.Rows.Add(r);
            }
            foreach (var t in new[] { "ALL", "ENABLED", "DISABLED", "ERRORS" })
                spec.Subs.Add(new[] { t, spec.Rows.Count(r => r.Subs.Contains(t)).ToString() });
            foreach (var g in spec.Rows.SelectMany(r => r.Filters).GroupBy(a => a).OrderByDescending(g => g.Count()).Take(10))
                spec.Filters.Add(new[] { g.Key, g.Count().ToString() });
            spec.Options.Add(new[] { "SHOW VERSIONS", "1" });
            spec.Options.Add(new[] { "SHOW DISABLED", "1" });
            return spec;
        }

        private ListSpec SpecPermissions(UiState s)
        {
            var spec = new ListSpec { Page = "permissions", Yellow = "RESET ALL", YellowCmd = "sm perm resetall", FilterTitle = "PLUGIN", BadgeW = 100,
                Columns = new[] { "PERMISSION", "STATUS", "SOURCE", "USERS" }, Empty = "No permissions here" };
            spec.Sorts.AddRange(new[] { "PLUGIN", "NAME", "STATUS" });
            // every group gets a tab: DEFAULT, MOD, ADMIN first, then the rest in the order they were made
            var first = new[] { "default", "mod", "admin" };
            var all = permission.GetGroups().ToList();
            foreach (var g in all) if (!data.GroupOrder.Contains(g, StringComparer.OrdinalIgnoreCase)) data.GroupOrder.Add(g);   // groups made outside the menu join at the end
            var rest = all.Where(g => !first.Contains(g.ToLower())).OrderBy(g => data.GroupOrder.FindIndex(x => x.Equals(g, StringComparison.OrdinalIgnoreCase))).ToList();
            var groups = first.Where(g => all.Contains(g, StringComparer.OrdinalIgnoreCase)).Concat(rest).ToList();
            var group = s.Sub != null && groups.Contains(s.Sub, StringComparer.OrdinalIgnoreCase) ? s.Sub : (groups.Contains("default") ? "default" : groups.FirstOrDefault());
            s.Sub = group;
            var direct = group == null ? new HashSet<string>() : new HashSet<string>(permission.GetGroupPermissions(group, false));
            foreach (var perm in permission.GetPermissions())
            {
                var plugin = perm.Split('.')[0].ToUpper();
                var has = group != null && permission.GroupHasPermission(group, perm);
                var r = new Row { Id = perm, Name = perm, Status = has ? "GRANTED" : "NOT GRANTED",
                    C3 = has ? (direct.Contains(perm) ? "DIRECT" : "INHERITED") : "-", C4 = permission.GetPermissionUsers(perm).Length.ToString() };
                r.Tags.Add(plugin); r.Filters.Add(plugin);
                r.Sort["PLUGIN"] = plugin; r.Sort["NAME"] = perm; r.Sort["STATUS"] = has ? 0 : 1;
                spec.Rows.Add(r);
            }
            foreach (var g in groups) spec.Subs.Add(new[] { g, permission.GetUsersInGroup(g).Length.ToString() });
            spec.Subs.Add(new[] { "+ NEW GROUP", "" });
            foreach (var g in spec.Rows.SelectMany(r => r.Filters).GroupBy(a => a).OrderByDescending(g => g.Count()).Take(10))
                spec.Filters.Add(new[] { g.Key, g.Count().ToString() });
            spec.Options.Add(new[] { "GRANTED ONLY", "0" });
            spec.Options.Add(new[] { "REVOKED ONLY", "0" });
            return spec;
        }

        private ListSpec SpecServer(UiState s)
        {
            var subs = new List<string[]> { new[] { "SETTINGS", Convars.Length.ToString() }, new[] { "LOOT", LootKinds.Length.ToString() }, new[] { "RESOURCES", ResRows.Length.ToString() }, new[] { "STACKS", ItemManager.itemList.Count.ToString() } };
            if (s.Sub == "STACKS") return SpecStacks(s, subs);
            if (s.Sub == "LOOT") return SpecLoot(s, subs);
            if (s.Sub == "RESOURCES") return SpecResources(s, subs);
            var spec = new ListSpec { Page = "server", Yellow = "RESET ALL", YellowCmd = "sm srv resetall", FilterTitle = "CATEGORY",
                Columns = new[] { "SETTING", "STATUS", "VALUE", "DEFAULT" } };
            spec.Sorts.AddRange(new[] { "CHANGED", "NAME", "CATEGORY" });
            foreach (var c in Convars)
            {
                var val = ConvarValue(c[0]); string orig; if (!data.ConvarOriginal.TryGetValue(c[0], out orig)) orig = val;
                if (c[0] == "env.time") orig = val;   // the clock always moves: never shown as CHANGED
                if (c[0].StartsWith("time.")) orig = "default";
                var r = new Row { Id = c[0], Name = c[0], Status = val == orig ? "DEFAULT" : "CHANGED", C3 = val, C4 = orig };
                r.Tags.Add(c[1]); r.Filters.Add(c[1]); r.Subs.Add("SETTINGS");
                r.Sort["CHANGED"] = val == orig ? 1 : 0; r.Sort["NAME"] = c[0]; r.Sort["CATEGORY"] = c[1];
                spec.Rows.Add(r);
            }
            spec.Subs = subs;
            foreach (var g in spec.Rows.SelectMany(r => r.Filters).GroupBy(a => a))
                spec.Filters.Add(new[] { g.Key, g.Count().ToString() });
            spec.Options.Add(new[] { "CHANGED ONLY", "0" });
            spec.Options.Add(new[] { "SHOW DESCRIPTIONS", "0" });
            return spec;
        }

        private ListSpec SpecAdmin(UiState s)
        {
            var spec = new ListSpec { Page = "admin", Yellow = "ADD STAFF", YellowCmd = "sm tab players", FilterTitle = "ROLE" };
            spec.Sorts.AddRange(new[] { "ROLE", "NAME", "ACTIONS" });
            var sub = s.Sub ?? "STAFF";
            spec.Columns = sub == "REPORTS" ? new[] { "REPORTED PLAYER", "STATUS", "REPORTS", "RECEIVED" }
                : (sub == "ACTION LOG" || sub == "WARNINGS" || sub == "NOTES") ? new[] { "ACTION", "TYPE", "BY", "WHEN" } : new[] { "NAME", "STATUS", "ACTIONS", "LAST SEEN" };
            var ids = new HashSet<string>(ServerUsers.GetAll(ServerUsers.UserGroup.Owner).Select(u => u.steamid.ToString()));
            ids.UnionWith(StaffIds("admin")); ids.UnionWith(StaffIds("mod"));
            ids.UnionWith(ServerUsers.GetAll(ServerUsers.UserGroup.Moderator).Select(u => u.steamid.ToString()));
            foreach (var id in ids)
            {
                var role = RoleOf(id) ?? "MOD"; var name = NameOf(id); ulong uid; ulong.TryParse(id, out uid);
                var online = BasePlayer.FindByID(uid) != null; PlayerRec rec; data.Players.TryGetValue(id, out rec);
                var actions = data.Log.Count(l => l.By == name);
                var r = new Row { Id = "staff:" + id, Name = name, Sid = id, Status = online ? "ONLINE" : "OFFLINE", C3 = actions.ToString("N0"),
                    C4 = online ? "Now" : rec != null ? Ago(rec.LastSeen) : "-" };
                r.Tags.Add(role); r.Subs.Add("STAFF");
                r.Filters.Add("ALL STAFF"); r.Filters.Add(role); r.Filters.Add(online ? "ONLINE NOW" : "OFFLINE");
                r.Sort["ROLE"] = role == "OWNER" ? 0 : role == "ADMIN" ? 1 : 2; r.Sort["NAME"] = name; r.Sort["ACTIONS"] = -actions; r.Sort["AT"] = 0d;
                spec.Rows.Add(r);
            }
            for (var i = 0; i < data.Log.Count; i++)
            {
                var l = data.Log[i];
                var r = new Row { Id = "log:" + i, Name = l.Text, Sid = l.Detail, Status = l.Type, C3 = l.By, C4 = Ago(l.At) };
                r.Subs.Add("ACTION LOG"); if (l.Type == "WARN") r.Subs.Add("WARNINGS"); if (l.Type == "NOTE") r.Subs.Add("NOTES");
                r.Sort["AT"] = l.At; r.Sort["NAME"] = l.Text; r.Sort["ROLE"] = 9; r.Sort["ACTIONS"] = 0;
                spec.Rows.Add(r);
            }
            for (var i = 0; i < data.Reports.Count; i++)
            {
                var rp = data.Reports[i];
                var r = new Row { Id = "report:" + i, Name = rp.Target, Sid = "Reported by " + rp.Reporter, Status = rp.Status,
                    C3 = data.Reports.Count(x => x.TargetId == rp.TargetId).ToString(), C4 = Ago(rp.At) };
                r.Tags.Add((rp.Reason ?? "OTHER").ToUpper()); r.Subs.Add("REPORTS");
                r.Sort["AT"] = rp.At; r.Sort["NAME"] = rp.Target; r.Sort["ROLE"] = 9; r.Sort["ACTIONS"] = 0;
                spec.Rows.Add(r);
            }
            foreach (var t in new[] { "STAFF", "ACTION LOG", "WARNINGS", "NOTES", "REPORTS" })
                spec.Subs.Add(new[] { t, spec.Rows.Count(r => r.Subs.Contains(t)).ToString() });
            foreach (var f in new[] { "ALL STAFF", "OWNER", "ADMIN", "MOD", "ONLINE NOW", "OFFLINE" })
                spec.Filters.Add(new[] { f, spec.Rows.Count(r => r.Filters.Contains(f)).ToString() });
            spec.Options.Add(new[] { "ONLINE ONLY", "0" });
            spec.Options.Add(new[] { "SHOW STEAM IDS", "1" });
            spec.Empty = sub == "ACTION LOG" ? "Nothing has been done yet" : sub == "WARNINGS" ? "No warnings given" : sub == "NOTES" ? "No staff notes" : sub == "REPORTS" ? "No reports" : "No staff";
            return spec;
        }

        #endregion

        #region SETTINGS page

        private class SDef { public string Label, Kind; public string[] Opts; public float Lo, Hi; public int Dec; public string Suf = ""; }
        private static SDef T(string l) => new SDef { Label = l, Kind = "toggle" };
        private static SDef D(string l, params string[] o) => new SDef { Label = l, Kind = "drop", Opts = o };
        private static SDef S(string l, float lo, float hi, int dec, string suf) => new SDef { Label = l, Kind = "slider", Lo = lo, Hi = hi, Dec = dec, Suf = suf };
        private static readonly Dictionary<string, SDef[]> Settings = new Dictionary<string, SDef[]>
        {
            ["GENERAL"] = new[] { D("OPEN COMMAND", "/SM", "/ADMIN", "/MENU"), T("BACKGROUND IMAGE"),
                T("SHOW LATEST REPORTS"), S("PLAYERS PER PAGE", 10, 100, 0, ""), T("AUTO REFRESH"),
                S("REFRESH INTERVAL", 1, 30, 0, "s"), T("CONFIRM DANGEROUS ACTIONS"), T("LOG ADMIN ACTIONS"), T("ANNOUNCE ADMIN JOIN") },
            // same names and order as the other plugins: THEME COLOUR, CUSTOM COLOUR, MENU SIZE, LOGO IMAGE, BACKGROUND IMAGE, then this menu's own
            ["APPEARANCE"] = new[] { D("THEME COLOUR", "RED", "GREEN", "BLUE", "ORANGE", "YELLOW", "PURPLE", "PINK", "TEAL", "GREY", "CUSTOM"), new SDef { Label = "CUSTOM COLOUR", Kind = "input" }, S("MENU SIZE", 70, 100, 0, "%"), new SDef { Label = "LOGO IMAGE", Kind = "input" }, new SDef { Label = "BACKGROUND IMAGE", Kind = "input" }, T("FULLSCREEN"), T("BLUR TOP BAR ON HOME") },
            ["HOME"] = new[] { T("SHOW QUICK ACTIONS"), T("SHOW LATEST REPORTS"), S("REPORTS SHOWN", 1, 8, 0, "") },
            ["PLAYERS"] = new[] { D("DEFAULT SORT", "PLAYTIME", "PING", "NAME"), T("SHOW STEAM IDS"), T("SHOW SLEEPERS"), S("HIGH PING WARNING", 50, 300, 0, "ms") },
            ["PLUGINS"] = new[] { T("SHOW HOOK TIMES"), S("SLOW HOOK WARNING", 0.1f, 2, 1, "s") },
            ["PERMISSIONS"] = new[] { D("DEFAULT GROUP", "DEFAULT", "VIP"), T("CONFIRM REVOKE") },
            ["SERVER"] = new[] { T("CONFIRM RESTART"), S("RESTART WARNING", 1, 15, 0, "m"), T("BACKUP BEFORE WIPE"), T("SAVE BEFORE RESTART") },
            ["ADMIN"] = new[] { D("REQUIRED PERMISSION", "SERVERMANAGER.USE", "ADMINS ONLY"), T("HIDE STAFF IN PLAYER LIST"), D("STAFF CHAT TAG", "[STAFF]", "[ADMIN]", "NONE") },
            ["NOTIFICATIONS"] = new[] { T("NEW REPORT ALERT"), T("ALERT SOUND"), new SDef { Label = "DISCORD WEBHOOK", Kind = "input" } },
            ["LANGUAGE"] = new[] { D("LANGUAGE", "ENGLISH", "DEUTSCH", "FRANCAIS", "ESPANOL", "RUSSKIY"), D("DATE FORMAT", "DD/MM/YYYY", "MM/DD/YYYY", "YYYY-MM-DD"), T("24 HOUR CLOCK") },
            ["CHAT"] = new[] { new SDef { Label = "CHAT ICON", Kind = "input" }, new SDef { Label = "CHAT PREFIX", Kind = "input" } }
                .Concat(ChatKeys.Select((k, i) => new SDef { Label = k, Kind = "chatmsg", Dec = i })).ToArray(),   // one row per chat message (ChatKeys is set up first, in part 1)
        };
        private static readonly Dictionary<string, string> SettingDesc = new Dictionary<string, string>
        {
            ["OPEN COMMAND"] = "The chat command that opens this menu.",
            ["BACKGROUND IMAGE"] = "Shows the artwork behind the menu. Turn it off to see the game world instead.",
            ["FULLSCREEN"] = "On: the menu fills the screen. Off: the same menu, a little smaller, with a gap around it.",
            ["MENU SIZE"] = "How big the menu is when FULLSCREEN is off. The gap around it gets bigger as you go lower.",
            ["SM BUTTON SLOT"] = "Which hotbar slot (1 to 6) the SM button sits under.",
            ["SHOW SM BUTTON"] = "A small SM button under your first hotbar slot that opens this menu. Click it with your inventory open.",
            ["CONFIRM DANGEROUS ACTIONS"] = "Asks before kicking, banning or wiping anything.",
            ["LOG ADMIN ACTIONS"] = "Keeps a record of everything staff do through this menu. Shown on ADMIN > ACTION LOG.",
            ["THEME COLOUR"] = "The colour of the menu: the same theme colours as the other plugins. CUSTOM uses your own colour code (CUSTOM COLOUR).",
            ["BACKGROUND IMAGE"] = "Paste the web address of your own picture (best 1920 x 1080) to use it as the menu background instead of the Rust one. Leave it empty for the default. BACKGROUND IMAGE must be on.",
            ["CUSTOM COLOUR"] = "Your own theme colour, as a colour code like #AA4735 (find one with any colour picker). Set THEME COLOUR to CUSTOM to use it.",
            ["LOGO IMAGE"] = "Paste the web address of your own logo (a square PNG, best 128 x 128) to show it in the top left. Leave it empty for the Rust logo.",
            ["DISCORD WEBHOOK"] = "Paste a Discord webhook link to get reports and bans posted to a channel.",
            ["CHAT ICON"] = "The Steam ID whose profile picture shows next to this menu's chat messages. Rust chat can't show a picture from a link, so make a Steam account with the picture you want and paste its ID. 0 = the Rust icon.",
            ["CHAT PREFIX"] = "The text in front of every chat message, in the theme colour. Leave it empty for none.",
            ["RESET ALL SETTINGS"] = "Puts every Server Manager setting back to how it was when first installed.",
        };

        // settings page sections (each replaced on its own): left list, rows, info panel
        private const int SEC_CATS = 16, SEC_ROWS = 32, SEC_INFO = 64, SEC_SET_ALL = 112;
        private void PageSettings(Ui ui, UiState s, int mask = SEC_SET_ALL)
        {
            var items = SettingItems(s);
            if ((mask & SEC_CATS) != 0) SettingCats(ui, s);
            if ((mask & SEC_ROWS) != 0)
            {
                ui.Container(UiPage, Ui.Full, "SM.S.Rows");
                ui.Text("SM.S.Rows", s.SettingsCat, 34, Ui.R(456, 104, 1200, 160), "MiddleLeft", BRIGHT);
                float y = 166;
                if (s.SettingsCat == "CHAT")
                {   // every chat message: too many rows for the page, so they scroll (fade at the bottom like the lists)
                    var CH = Math.Max(814f, items.Count * 62f) + 60; var sv = ui.Scroll("SM.S.Rows", Ui.R(440, 166, 1450 + 4 / (1840f / 1792f), 980), CH, "SM.S.Scroll", Accent());   // Rust's own scrollbar sits at 1436-1444, just right of the rows (the red bar further right is unchanged)
                    for (var i = 0; i < items.Count; i++) SettingRow(ui, items[i], 166 + i * 62, sv, CH);
                    if (Img("fade_down") != "") ui.Png("SM.S.Rows", Img("fade_down"), Ui.R(440, 908, 1432, 980), null, "0.078 0.078 0.078 1", false);
                }
                else foreach (var d in items) { SettingRow(ui, d, y); y += 62; }
                ui.Panel("SM.S.Rows", "1 1 1 0.06", Ui.R(1468 - 1f / Ui.Scale, 110, 1468 + 1f / Ui.Scale, 980));
                ui.Panel("SM.S.Rows", Accent(), Ui.R(1468 - 1f / Ui.Scale, 110, 1468 + 1f / Ui.Scale, 980));
            }
            if ((mask & SEC_INFO) != 0) SettingInfo(ui, s, items);
        }

        private void SettingCats(Ui ui, UiState s)
        {
            const string P = "SM.S.Cats"; ui.Container(UiPage, Ui.Full, P);
            ui.Panel(P, "0.102 0.098 0.090 1", Ui.R(0, 70, 400, H));   // solid dark, like Rust's side panel
            if (Img("grad_side") != "") ui.Png(P, Img("grad_side"), Ui.R(0, 70, 400, H), null, SideTint());
            if (Img("grad_left") != "") ui.Png(P, Img("grad_left"), Ui.R(400, 70, 430, H), null, "0 0 0 0.6");   // short dark fade from the panel's right edge into the page
            SearchBox(ui, s, "settings");
            foreach (var c in Settings.Keys) SettingCatButton(ui, s, c);
        }
        // each category button is its own element, so changing category only replaces the old and new buttons
        private void SettingCatButton(Ui ui, UiState s, string c)
        {
            var y = 194f + Settings.Keys.ToList().IndexOf(c) * 52;
            var on = c == s.SettingsCat;
            var name = "SM.SCat." + c + "." + (++elGen); s.ElNames["scat:" + c] = name;
            var b = FlatBtn(ui, "SM.S.Cats", on ? GREEN : SIDEROW, Ui.R(64, y, 360, y + 50), "", 15, TEXT, "sm scat " + c, name);
            ui.Text(b, c, 15, Ui.L(18, 0, 280, 50, 296, 50), "MiddleLeft", on ? BRIGHT : TEXT);
        }

        // one settings row; named so a click can replace just this row
        private void SettingRow(Ui ui, SDef d, float y, string sv = null, float ch = 0)
        {
            const float L0 = 440, R0 = 1432, RW = R0 - L0, cx1 = RW - 306, cx2 = RW - 6;
            var key = d.Kind == "chatmsg" ? "msg" + d.Dec : Slug(d.Label);
            var rowCol = Mathf.RoundToInt((y - 166) / 62) % 2 == 0 ? LROWA : LROWB;   // same colours as the PLAYERS list rows
            var r = sv != null ? ui.Panel(sv, rowCol, Ui.L(0, y - 166, RW, y - 166 + 60, 1010 + 4 / (1840f / 1792f), ch), "SM.SRow." + key) : ui.Panel("SM.S.Rows", rowCol, Ui.R(L0, y, R0, y + 60), "SM.SRow." + key);
            if (d.Kind == "chatmsg")
            {   // one chat message, laid out like every other setting: the default text on the left, your text in the box on the right (empty + ENTER = default)
                const float wx = RW - 566;   // chat boxes are wider than the other settings' (messages are long)
                var on = !MsgOff(d.Label);
                ui.Text(r, d.Label, 16, Ui.L(16, 0, wx - 14, 60, RW, 60), "MiddleLeft", on ? TEXT : MUTED);
                var mb = ui.Panel(r, BOX, Ui.L(wx, 10, cx2 - 98, 50, RW, 60));
                ui.Button(r, on ? CHK : BOX, Ui.L(cx2 - 88, 10, cx2, 50, RW, 60), on ? "ON" : "OFF", 18, on ? BRIGHT : MUTED, "sm smsgon " + d.Dec);   // turns this message on / off (right of the box)
                ui.Input(mb, MsgText(d.Label), 16, Ui.L(14, 0, 448, 40, 462, 40), "sm schat " + d.Dec, false, BRIGHT, 250, d.Label);
                return;
            }
            ui.Button(r, "0 0 0 0", Ui.L(0, 0, (key == "chat_icon" || key == "chat_prefix" ? RW - 566 : cx1) - 10, 60, RW, 60), "", 12, TEXT, "sm sinfo " + Arg(d.Label));   // stops short of the box, so clicks reach it
            ui.Text(r, d.Label, 18, Ui.L(16, 0, 600, 60, RW, 60));
            var hint = key == "custom_colour" ? "COLOUR CODE, E.G. #AA4735 (THEME COLOUR: CUSTOM)" : key == "logo_image" ? "BEST SIZE 128 × 128 PX, SQUARE PNG" : key == "custom_background" ? "BEST SIZE 1920 × 1080 PX" : null;
            if (hint != null) ui.Text(r, hint, 14, Ui.L(cx1 - 330, 0, cx1 - 14, 60, RW, 60), "MiddleRight", MUTED);
            if (d.Kind == "drop")
            {
                var bx = ui.Panel(r, BOX, Ui.L(cx1, 10, cx2, 50, RW, 60));
                var bl = ui.Button(bx, PILL, Ui.L(0, 0, 40, 40, 300, 40), "", 18, TEXT, "sm scycle " + key + " -1"); if (Img("arr_l") != "") ui.Png(bl, Img("arr_l"), Ui.L(10, 10, 30, 30, 40, 40));
                var br = ui.Button(bx, PILL, Ui.L(260, 0, 300, 40, 300, 40), "", 18, TEXT, "sm scycle " + key + " 1"); if (Img("arr_r") != "") ui.Png(br, Img("arr_r"), Ui.L(10, 10, 30, 30, 40, 40));
                ui.Text(bx, d.Opts[Mathf.Clamp(CI(key), 0, d.Opts.Length - 1)], 18, Ui.L(40, 0, 260, 40, 300, 40), "MiddleCenter", BRIGHT);
            }
            else if (d.Kind == "toggle")
            {
                var on = CB(key);
                ui.Button(r, on ? CHK : BOX, Ui.L(cx1, 10, cx2, 50, RW, 60), on ? "ON" : "OFF", 18, on ? BRIGHT : MUTED, "sm stoggle " + key);
            }
            else if (d.Kind == "slider")
            {
                var v = CF(key); var frac = Mathf.Clamp01((v - d.Lo) / (d.Hi - d.Lo));
                ui.Text(r, v.ToString(d.Dec == 0 ? "0" : "0." + new string('0', d.Dec), CultureInfo.InvariantCulture) + d.Suf, 15, Ui.L(cx1, 0, cx1 + 56, 60, RW, 60), "MiddleLeft", BRIGHT);
                var steps = SliderSteps(d.Lo, d.Hi);
                float t1 = cx1 + 57, t2 = cx2 - 22, seg = (t2 - t1) / (steps + 1);
                var tr = ui.Panel(r, CHK, Ui.L(t1, 26, t2, 34, RW, 60));
                if (frac > 0) ui.Panel(tr, Accent(), Ui.L(0, 0, frac, 1, 1, 1));
                for (var i = 0; i <= steps; i++) ui.Button(r, "0 0 0 0", Ui.L(t1 + i * seg, 14, t1 + (i + 1) * seg, 46, RW, 60), "", 12, TEXT, "sm sslide " + key + " " + i);
            }
            else if (d.Kind == "input" && (key == "chat_icon" || key == "chat_prefix"))
            {   // same wide box as the chat messages under them
                var bx = ui.Panel(r, BOX, Ui.L(RW - 566, 10, cx2, 50, RW, 60));
                ui.Input(bx, CS(key), 16, Ui.L(14, 0, 546, 40, 560, 40), "sm sinput " + key, false, BRIGHT, 40);
            }
            else if (d.Kind == "input")
            {
                var bx = ui.Panel(r, BOX, Ui.L(cx1, 10, cx2, 50, RW, 60));
                ui.Input(bx, CS(key), 16, Ui.L(14, 0, 290, 40, 300, 40), "sm sinput " + key, false, BRIGHT, 200,
                    key == "logo_image" ? "https://...  (128 × 128 PNG)" : key == "custom_background" ? "https://...  (1920 × 1080)" : null);   // the best size shows in the empty box too
            }
            else if (d.Kind == "action")
                ui.Button(r, REDDARK, Ui.L(cx1, 10, cx2, 50, RW, 60), "RESET", 18, BRIGHT, "sm saction " + key);
        }

        private void SettingInfo(Ui ui, UiState s, List<SDef> items)
        {
            var box = ui.Container(UiPage, Ui.R(1500, 110, 1880, 340), "SM.SInfo");
            var info = s.SettingsInfo ?? items.FirstOrDefault()?.Label ?? "";
            string desc; if (s.SettingsCat == "CHAT" && s.SettingsInfo == null) { info = "CHAT"; desc = "The chat icon, prefix and every chat message Server Manager sends. Type in a box and press ENTER to save it; empty + ENTER puts the default back. Words in {curly brackets} are filled in for you."; }
            else if (!SettingDesc.TryGetValue(info, out desc)) desc = "Changes how the Server Manager handles " + info.ToLower() + ".";
            ui.Text(box, info, 28, Ui.L(20, 16, 356, 60, 380, 230), "MiddleLeft", BRIGHT);
            ui.Text(box, desc, 16, Ui.L(20, 68, 356, 220, 380, 230), "UpperLeft", TEXT, false);
        }

        // sliders move in clean steps: 0-100 in 10s, 70-100 in 5s, ... (falls back to 9 steps for odd ranges)
        private static int SliderSteps(float lo, float hi)
        {
            var r = hi - lo;
            foreach (var st in new[] { 0.1f, 0.2f, 0.25f, 0.5f, 1f, 2f, 2.5f, 5f, 10f, 20f, 25f, 50f, 100f })
            {
                var n = r / st;
                if (n <= 10.001f && Math.Abs(n - Mathf.Round(n)) < 0.001f) return Math.Max(1, (int)Mathf.Round(n));
            }
            return 9;
        }

        // settings that change the look of the whole menu need a full redraw; everything else only redraws its own row
        private static readonly HashSet<string> LookSettings = new HashSet<string> { "accent_colour", "fullscreen", "menu_size", "background_image", "background_brightness", "ui_opacity", "ui_brightness", "blur_top_bar_on_home", "logo_image", "custom_background" };
        private bool HasCustomBg() => CS("custom_background").Trim().StartsWith("http", StringComparison.OrdinalIgnoreCase);
        private List<SDef> SettingItems(UiState s) => Settings[s.SettingsCat].Where(d => string.IsNullOrEmpty(s.Search) || d.Label.IndexOf(s.Search, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
        private bool RedrawSetting(BasePlayer p, UiState s, string key)
        {
            if (LookSettings.Contains(key) || s.Page != "settings" || s.SettingsCat == "CHAT") return false;
            var items = SettingItems(s); var idx = items.FindIndex(x => Slug(x.Label) == key);
            if (idx < 0) return false;
            Swap(p, "SM.SRow." + key, ui => SettingRow(ui, items[idx], 166 + idx * 62));
            return true;
        }

        #endregion

        #region Drawing

        private bool Allowed(BasePlayer p) => p != null && (p.IsAdmin || (CI("required_permission") == 0 && permission.UserHasPermission(p.UserIDString, PermUse)));

        private ListSpec SpecFor(BasePlayer p, UiState s)
        {
            switch (s.Page)
            {
                case "players": return SpecPlayers(s);
                case "items": return SpecItems(p, s);
                case "plugins": return SpecPlugins(s);
                case "permissions": return SpecPermissions(s);
                case "server": return SpecServer(s);
                case "admin": return SpecAdmin(s);
                default: return null;
            }
        }

        // level 3 = opening (everything), 2 = look changed (menu box), 1 = new page (its two tabs + page), 0 = same page:
        // mask picks which sections of the page to replace (0 = the whole page)
        private static readonly HashSet<string> DataCommands = new HashSet<string> { "p", "pl", "perm", "srv", "adm", "rep", "broadcast_send", "give_custom", "give", "fav", "saction", "qa", "loot", "gath", "stk" };
        private static readonly string[] AllPages = { "home", "players", "items", "plugins", "permissions", "server", "admin", "settings" };

        // level 3 = opening (builds every page once), 2 = look changed (rebuilds the menu box and every page),
        // 1 = changed page (shows it and hides the old one; only rebuilt if it changed or is older than 30s),
        // 0 = same page: mask picks which sections to replace (0 = the whole page)
        private void Draw(BasePlayer p, int level = 0, int mask = 0)
        {
            var s = St(p);
            Ui.Scale = MenuScale(); ApplyAccent(); Ui.Opacity = 1f; Ui.Brightness = 0.5f;
            if (!s.Open) level = 3;
            if (level == 0 && s.ShownPage != null && s.ShownPage != s.Page) level = 1;   // an action moved to another page
            if (s.Page == "home") mask = 0;
            else if (s.Page == "settings") mask &= SEC_SET_ALL;
            else mask &= SEC_ALL;
            s.Open = true;
            var ui = new Ui(); var kill = new List<string>(); var lateKill = new List<string>(); var shows = new List<object>();
            if (level >= 2)
            {
                ShellBase(ui, s, level == 3); Slots(ui, s);
                foreach (var pg in AllPages) BuildPageLayer(ui, s, p, pg, pg != s.Page);
                if (level == 3) { kill.Add(UiRoot); kill.Add(UiLaunch); } else { kill.Add("SM.Dim"); kill.Add(UiMain); }
                s.ModalDrawn = null;
            }
            else if (level == 1)
            {
                var prev = s.ShownPage ?? "";
                if ((prev == "home") != (s.Page == "home")) { kill.Add("SM.TopBack"); TopBack(ui, s.Page == "home"); }
                foreach (var lbl in new[] { prev.ToUpper(), s.Page.ToUpper() }.Distinct())
                    if (Tabs.Any(t => (string)t[0] == lbl))
                    {
                        string old; if (s.TabNames.TryGetValue(lbl, out old)) lateKill.Add(old);   // removed just after the new tab is on screen
                        TabButton(ui, s, lbl, s.Page.ToUpper());
                    }
                if ((prev == "settings") != (s.Page == "settings")) { string og; if (s.TabNames.TryGetValue("@gear", out og)) lateKill.Add(og); GearButton(ui, s); }   // the settings icon goes red / green
                // the page being left keeps its look only if nothing on it was changed
                if (prev != "" && s.Touched.Contains(prev)) s.Dirty.Add(prev);
                double built;
                var stale = s.Dirty.Contains(s.Page) || !s.Built.TryGetValue(s.Page, out built) || Now - built > 30;
                if (stale) { kill.Add("SM.Page." + s.Page); BuildPageLayer(ui, s, p, s.Page, false); }
                else shows.Add(Show("SM.Page." + s.Page, true));
                if (prev != "" && prev != s.Page) shows.Add(Show("SM.Page." + prev, false));
            }
            else
            {
                buildPage = s.Page;
                if (mask == 0) { kill.Add(UiPage); BuildPageLayer(ui, s, p, s.Page, false); }
                else
                {
                    BuildPage(ui, s, p, mask);
                    if (s.Page == "settings")
                    {
                        if ((mask & SEC_CATS) != 0) kill.Add("SM.S.Cats");
                        if ((mask & SEC_ROWS) != 0) kill.Add("SM.S.Rows");
                        if ((mask & SEC_INFO) != 0) kill.Add("SM.SInfo");
                    }
                    else for (var i = 0; i < 4; i++) if ((mask & (1 << i)) != 0) kill.Add(SecNames[i] + "." + s.Page);
                }
                s.Touched.Add(s.Page);
            }
            buildPage = s.Page;
            s.ShownPage = s.Page;
            foreach (var k in kill) CuiHelper.DestroyUi(p, k);
            CuiHelper.AddUi(p, ui.Json());
            if (shows.Count > 0) CuiHelper.AddUi(p, JsonConvert.SerializeObject(shows));
            if (level >= 2)
            {   // hide the other pages with an update as well, in case the hidden flag on creation isn't honoured
                var hide = AllPages.Where(pg => pg != s.Page).Select(pg => Show("SM.Page." + pg, false)).ToList();
                CuiHelper.AddUi(p, JsonConvert.SerializeObject(hide));
            }
            if (lateKill.Count > 0) timer.Once(0.15f, () => { if (p != null && p.IsConnected) foreach (var k in lateKill) CuiHelper.DestroyUi(p, k); });
            SendPendingRows(p, s);
            if (s.Modal != s.ModalDrawn) DrawModal(p);   // the pop-up is only redrawn when it changed
        }

        // show or hide an element that's already on screen, without re-sending it
        private static object Show(string name, bool on) => new Dictionary<string, object> { ["name"] = name, ["update"] = true, ["activeSelf"] = on, ["components"] = new List<object>() };

        // builds one page into its own layer; pages other than the open one are built with fresh filters
        private void BuildPageLayer(Ui ui, UiState s, BasePlayer p, string pg, bool hidden)
        {
            var kPage = s.Page; var kSub = s.Sub; var kCat = s.Cat; var kSearch = s.Search; var kFilters = s.Filters; var kSort = s.Sort; var kStart = s.SubStart;
            if (pg != s.Page) { s.Page = pg; s.Sub = null; s.Cat = null; s.Search = ""; s.Filters = new HashSet<string>(); s.Sort = pg == "players" ? CI("default_sort") : 0; s.SubStart = 0; }
            buildPage = pg;
            var c = ui.Container("SM.Slot.Page", Ui.Full, UiPage);
            if (hidden) ui.SetActive(c, false);
            try { BuildPage(ui, s, p, 0); }
            catch (Exception ex) { PrintError($"page {pg}: {ex.Message}"); }
            s.Page = kPage; s.Sub = kSub; s.Cat = kCat; s.Search = kSearch; s.Filters = kFilters; s.Sort = kSort; s.SubStart = kStart;
            buildPage = s.Page;
            s.Built[pg] = Now; s.Dirty.Remove(pg); s.Touched.Remove(pg);
        }

        private void BuildPage(Ui ui, UiState s, BasePlayer p, int mask)
        {
            if (s.Page == "home") PageHome(ui, s, p);
            else if (s.Page == "settings") PageSettings(ui, s, mask == 0 ? SEC_SET_ALL : mask);
            else { var spec = SpecFor(p, s); if (spec != null) ListPage(ui, s, spec, p, mask == 0 ? SEC_ALL : mask); }
        }

        private float MenuScale() => CB("fullscreen") ? 1f : Mathf.Clamp(CF("menu_size"), 70f, 100f) / 100f;

        // replace one element: remove it, add its new version under the same parent
        private void Swap(BasePlayer p, string name, Action<Ui> build)
        {
            Ui.Scale = MenuScale(); ApplyAccent(); Ui.Opacity = 1f; Ui.Brightness = 0.5f;
            var ui = new Ui(); build(ui);
            CuiHelper.DestroyUi(p, name);
            CuiHelper.AddUi(p, ui.Json());
        }

        // Dark SM button under the first hotbar slot (Rust's hotbar is centred at the bottom of the screen).
        // Positions are on Rust's 1280x720 UI canvas, measured from the bottom middle; it can be clicked whenever Rust shows a cursor (inventory open).
        // the hotbar button was removed (menus open with chat commands only); this just clears one left over from an older version
        private void ShowLauncher(BasePlayer p) { if (p != null && p.IsConnected) CuiHelper.DestroyUi(p, UiLaunch); }

        private void Close(BasePlayer p)
        {
            var s = St(p); s.Open = false; s.Modal = null; s.ModalDrawn = null; s.ShownPage = null;
            CuiHelper.DestroyUi(p, UiModal);
            CuiHelper.DestroyUi(p, UiRoot);
            ShowLauncher(p);
        }

        private void DrawModal(BasePlayer p)
        {
            CuiHelper.DestroyUi(p, UiModal);
            var m = St(p).Modal; St(p).ModalDrawn = m; if (m == null) return;
            Ui.Scale = MenuScale(); ApplyAccent(); Ui.Opacity = 1f; Ui.Brightness = 0.5f;
            var ui = new Ui();
            ui.Panel(UiMain, "0 0 0 0.004", Ui.R(0, 0, W, H, true), UiModal);   // no darkening; just enough to stop clicks reaching the page behind   // no cursor here: the root already has it, and re-adding one moves the mouse   // inside the menu box, so it shrinks with it
            // pop-up body: dark at the top fading into the accent colour, like the side panel on the pages
            var box = ui.Panel(UiModal, "0.102 0.098 0.090 1", Ui.R(540, 240, 1380, 840, true));
            Func<float, float, float, float, Dictionary<string, object>> B = (x1, y1, x2, y2) => Ui.L(x1, y1, x2, y2, 840, 600);
            if (Img("grad_side") != "") ui.Png(box, Img("grad_side"), B(0, 0, 840, 510), null, SideTint());   // same dark-into-accent fade as the side panel; follows ACCENT COLOUR

            // measure the body so it can be centred like the preview
            var gridActs = m.Grid ? m.Actions : new List<string[]>();
            // text keeps its full size while the box shrinks with MENU SIZE, so lines hold fewer letters and need more room
            var k = 1f / Ui.Scale;
            Func<string, int, int> lines = (t, per) => string.IsNullOrEmpty(t) ? 0 : t.Split('\n').Sum(l => Math.Max(1, (int)Math.Ceiling(l.Length / (double)(per * Ui.Scale))));
            float h = 0;
            if (m.Kicker != "") h += 20 * k;
            h += 46 * k;
            if (m.Sub != "") h += 10 + lines(m.Sub, 80) * 24 * k;
            if (m.Info.Count > 0) h += 22 + 58;
            var secH = m.Sections.Sum(sec => 13 + (20 + lines(sec[1], 90) * 23) * k);
            // anything too tall for the pop-up scrolls instead of running into the footer
            var scroll = m.ScrollSections || h + secH + (m.CycleLabels.Count > 0 || m.HasInput ? 22 + m.CycleLabels.Count * 62 + (m.HasInput ? 82 : 0) : 0) + (gridActs.Count > 0 ? 24 + GridRows(gridActs) * 62 - 6 : 0) > 510 - 34 - 24;
            if (!scroll) h += secH;
            if (m.CycleLabels.Count > 0 || m.HasInput) h += 22 + m.CycleLabels.Count * 62 + (m.HasInput ? 82 : 0);
            if (gridActs.Count > 0) h += 24 + GridRows(gridActs) * 62 - 6;
            float y = scroll ? 34 : 34 + Math.Max(0, (510 - 34 - 24 - h) / 2);

            if (m.Kicker != "") { ui.Text(box, m.Kicker, 15, B(44, y, 796, y + 20 * k), "MiddleLeft", MUTED); y += 20 * k; }
            ui.Text(box, m.Title.ToUpper(), 40, B(44, y, 796, y + 46 * k), "MiddleLeft", BRIGHT); y += 46 * k;
            if (m.Sub != "") { var hh = lines(m.Sub, 80) * 24 * k; y += 10; ui.Text(box, m.Sub, 18, B(44, y, 796, y + hh), "UpperLeft", TEXT, false); y += hh; }
            if (m.Info.Count > 0)
            {
                y += 22; float cw = (752 - 2 * (m.Info.Count - 1)) / (float)m.Info.Count;
                for (var i = 0; i < m.Info.Count; i++)
                {
                    var x = 44 + i * (cw + 2);
                    var ib = ui.Panel(box, SIDEROW, B(x, y, x + cw, y + 58));
                    ui.Text(ib, m.Info[i][0], 13, Ui.L(14, 6, cw - 6, 24, cw, 58), "MiddleLeft", MUTED);
                    // long values (a Steam ID) get a smaller font so they stay on one line
                    var val = m.Info[i][1] ?? ""; var vs = Mathf.Clamp((int)((cw - 28) * Ui.Scale / Math.Max(1, val.Length * 0.6f)), 10, 19);
                    var vt = ui.Text(ib, val, vs, Ui.L(14, 26, cw - 6, 54, cw, 58), "MiddleLeft", BRIGHT);
                    ui.NoWrap(vt);   // never break a value onto a second line
                }
                y += 58;
            }
            if (scroll && m.Sections.Count > 0)
            {   // long lists (History): sections scroll inside the pop-up, with the same scrollbar as the lists
                y += 13;
                var hs = m.Sections.Select(sec => (20 + lines(sec[1], 90) * 23) * k + 13).ToList();
                var CH = Math.Max(496 - y, hs.Sum());
                var fades = CH > 496 - y + 1; if (fades) CH += 56;   // runs past the bottom: a fade, and room to scroll the last line clear of it
                var sv = ui.Scroll(box, B(44, y, 812, 496), CH, "SM.MScroll", Accent());
                if (fades && Img("fade_down") != "") ui.Png(box, Img("fade_down"), B(44, 440, 806, 496), null, PopFadeTint(496 / 510f), false);
                float cy = 0;
                for (var i = 0; i < m.Sections.Count; i++)
                {
                    var sec = m.Sections[i]; var lh = lines(sec[1], 90) * 23 * k;
                    ui.Text(sv, sec[0], 15, Ui.L(0, cy, 752, cy + 20 * k, 768, CH), "MiddleLeft", BRIGHT);
                    ui.Text(sv, sec[1], 17, Ui.L(0, cy + 20 * k, 752, cy + 20 * k + lh, 768, CH), "UpperLeft", TEXT, false);
                    cy += hs[i];
                }
                y = 496;
            }
            else foreach (var sec in m.Sections)
            {
                y += 13; ui.Text(box, sec[0], 15, B(44, y, 796, y + 20 * k), "MiddleLeft", BRIGHT); y += 20 * k;
                var hh = lines(sec[1], 90) * 23 * k; ui.Text(box, sec[1], 17, B(44, y, 796, y + hh), "UpperLeft", TEXT, false); y += hh;
            }
            if (m.CycleLabels.Count > 0 || m.HasInput)
            {
                y += 22;
                for (var i = 0; i < m.CycleLabels.Count; i++)
                {
                    var row = ui.Panel(box, SIDEROW, B(44, y, 796, y + 60));
                    ui.Text(row, m.CycleLabels[i], 18, Ui.L(16, 0, 400, 60, 752, 60));
                    var bx = ui.Panel(row, GREY, Ui.L(446, 10, 746, 50, 752, 60));
                    var bl = ui.Button(bx, PILL, Ui.L(0, 0, 40, 40, 300, 40), "", 18, TEXT, "sm mcycle " + i + " -1"); if (Img("arr_l") != "") ui.Png(bl, Img("arr_l"), Ui.L(10, 10, 30, 30, 40, 40));
                    var br = ui.Button(bx, PILL, Ui.L(260, 0, 300, 40, 300, 40), "", 18, TEXT, "sm mcycle " + i + " 1"); if (Img("arr_r") != "") ui.Png(br, Img("arr_r"), Ui.L(10, 10, 30, 30, 40, 40));
                    var vals = m.CycleValues[i];
                    ui.Text(bx, vals.Count == 0 ? "-" : vals[Mathf.Clamp(m.CycleIndex[i], 0, vals.Count - 1)], 18, Ui.L(40, 0, 260, 40, 300, 40), "MiddleCenter", BRIGHT);
                    y += 62;
                }
                if (m.HasInput)
                {
                    var ib = ui.Panel(box, GREY, B(44, y, 796, y + 56));
                    if (string.IsNullOrEmpty(m.InputText)) ui.Text(ib, m.InputHint, 18, Ui.L(18, 0, 700, 56, 752, 56), "MiddleRight", MUTED, false);
                    ui.Input(ib, m.InputText, 20, Ui.L(18, 0, 734, 56, 752, 56), "sm msubmit", false, BRIGHT, 200);
                    y += 56;
                    // Rust only sends what was typed when Enter is pressed
                    ui.Text(box, "Press ENTER to confirm", 14, B(44, y + 6, 796, y + 26), "MiddleLeft", MUTED, false); y += 26;
                }
            }
            if (gridActs.Count > 0)
            {
                y += 24;
                var col = 0;
                for (var i = 0; i < gridActs.Count; i++)
                {   // two per row; a "wide" action (4th value) or one left alone at the end takes the whole row
                    var full = GridWide(gridActs, i, col);
                    if (full && col == 1) { y += 62; col = 0; }
                    float x1 = full ? 44 : 44 + col * 379, x2 = full ? 796 : x1 + 373;
                    ui.Button(box, KindColor(gridActs[i][1]), B(x1, y, x2, y + 56), gridActs[i][0].ToUpper(), 19, BRIGHT, gridActs[i][2]);
                    if (full || col == 1) { y += 62; col = 0; } else col = 1;
                }
            }
            // footer: CLOSE + (forms / yes-no) the main buttons, main action on the far right
            ui.Panel(box, TOPBAR, B(0, 510, 840, 600));   // footer: same as the menu's top bar
            if (Img("grad_top") != "") ui.Png(box, Img("grad_top"), B(0, 510, 840, 600), null, "0.102 0.110 0.110 1");
            var foot = m.Grid ? new List<string[]>() : m.Actions;
            float fx = 820;
            for (var i = foot.Count - 1; i >= 0; i--)
            {
                ui.Button(box, KindColor(foot[i][1]), B(fx - 240, 530, fx, 580), foot[i][0].ToUpper(), 19, foot[i][1] == "primary" ? BRIGHT : BRIGHT, foot[i][2]);
                fx -= 248;
            }
            ui.Button(box, GREY, B(fx - 190, 530, fx, 580), "CLOSE", 19, BRIGHT, "sm mclose");
            CuiHelper.AddUi(p, ui.Json());
        }
        // the pop-up body's colour at height f (0 top, 1 bottom of the fading part): dark into the accent, like the side panel
        private string PopFadeTint(float f)
        {
            var c = ThemeRgb(CI("accent_colour"), CS("custom_colour")); var w = Mathf.Clamp01((f - 0.3f) / 0.55f * 0.73f);
            return Fm(0.102f * (1 - w) + c[0] * 0.265f * w) + " " + Fm(0.098f * (1 - w) + c[1] * 0.265f * w) + " " + Fm(0.090f * (1 - w) + c[2] * 0.265f * w) + " 1";
        }
        private static string KindColor(string k) => k == "good" ? GREEN : k == "danger" ? RED : k == "primary" ? GREEN : BTN;   // main pop-up button is green, like Rust's

        private void Pop(BasePlayer p, Modal m) { St(p).Modal = m; DrawModal(p); }
        private static string Hex6(string col) { var v = col.Split(' '); Func<int, string> h = i => Mathf.Clamp(Mathf.RoundToInt(float.Parse(v[i], CultureInfo.InvariantCulture) * 255), 0, 255).ToString("x2"); return h(0) + h(1) + h(2); }   // "r g b a" -> rrggbb
        private void Msg(BasePlayer p, string text)
        {
            if (string.IsNullOrEmpty(text)) return;   // a message turned off
            ulong id; if (!ulong.TryParse(CS("chat_icon").Trim(), out id)) id = 0;   // the Steam ID whose picture shows next to the message (0 = Rust icon)
            var pre = CS("chat_prefix");
            p.SendConsoleCommand("chat.add", 2, id, (string.IsNullOrEmpty(pre) ? "" : $"<color=#{Hex6(AccentTint())}>{pre}</color> ") + text);
        }
        private bool Confirm(BasePlayer p, string question, string yesCmd)
        {
            if (!CB("confirm_dangerous_actions")) return false;
            Pop(p, new Modal { Kicker = "CONFIRM", Title = "Are you sure?", Sub = question,
                Sections = { new[] { "TIP", "You can turn this check off in SETTINGS > GENERAL > CONFIRM DANGEROUS ACTIONS." } },
                Actions = { new[] { "Yes, do it", "danger", yesCmd } } });
            return true;
        }

        #endregion

        #region Action log

        private void Act(BasePlayer by, string type, string text, string detail = "", string target = "")
        {
            if (!CB("log_admin_actions")) return;
            data.Log.Add(new LogEntry { Type = type, Text = text, Detail = detail ?? "", Target = target, By = by?.displayName ?? "Server", At = Now });
            if (data.Log.Count > 1000) data.Log.RemoveAt(0);
            if (CB("debug_mode")) Puts($"[{type}] {text} {detail}");
        }
        private void History(string id, string name, string what, string why, BasePlayer by)
        {
            var rec = Rec(id, name);
            rec.History.Insert(0, new HistEntry { Date = DateTime.Now.ToString("dd MMM yyyy").ToUpper(), What = what, Why = why ?? "Done from the Server Manager", By = by?.displayName ?? "Server" });
            var t = new Dictionary<string, string[]> { ["BANNED"] = new[] { "BAN", "Banned " }, ["UNBANNED"] = new[] { "UNBAN", "Unbanned " }, ["KICKED"] = new[] { "KICK", "Kicked " },
                ["MUTED"] = new[] { "MUTE", "Muted " }, ["UNMUTED"] = new[] { "MUTE", "Unmuted " }, ["WARNED"] = new[] { "WARN", "Warned " }, ["NOTE"] = new[] { "NOTE", "Note on " },
                ["GROUP CHANGED"] = new[] { "GROUP", "Changed group of " } };
            string[] tt; if (!t.TryGetValue(what, out tt)) tt = new[] { what, what + " " };
            Act(by, tt[0], tt[1] + name, why, name);
        }

        #endregion

        #region Commands

        [ChatCommand("sm")] private void ChatSm(BasePlayer p, string c, string[] a) => OpenFromChat(p, 0);
        [ChatCommand("admin")] private void ChatAdmin(BasePlayer p, string c, string[] a) => OpenFromChat(p, 1);
        [ChatCommand("menu")] private void ChatMenu(BasePlayer p, string c, string[] a) => OpenFromChat(p, 2);
        private void OpenFromChat(BasePlayer p, int which)
        {
            if (CI("open_command") != which) return;
            if (!Allowed(p)) { Msg(p, Cm("You don't have permission to use this.")); return; }
            if (!St(p).Open) StartHome(St(p));
            Draw(p);
        }
        // opening the menu always starts on HOME, with every page back to its defaults
        private void StartHome(UiState s)
        {
            s.Page = "home"; s.Sub = null; s.SubStart = 0; s.Cat = null; s.Filters.Clear(); s.Search = ""; s.Modal = null;
            s.SettingsCat = "GENERAL"; s.SettingsInfo = null; s.Opts.Clear(); s.Sort = 0;
        }

        [ConsoleCommand("sm")]
        private void CmdSm(ConsoleSystem.Arg arg)
        {
            var p = (arg.Connection?.player as BasePlayer);
            if (p == null || !Allowed(p)) return;
            var a = arg.Args == null ? new string[0] : arg.Args.Select(x => x.ToString()).ToArray();
            Handle(p, a, false);
        }

        private void Handle(BasePlayer p, string[] a, bool waited)
        {
            if (p == null || !p.IsConnected || a.Length == 0) return;
            var s = St(p);
            buildPage = s.Page;
            // A pop-up button and its text box reach the server as two separate commands, and the button can arrive first.
            // If a button needs the typed text and it isn't here yet, wait a moment for it.
            var cmdLine = "sm " + string.Join(" ", a);
            if (!waited && s.Modal != null && s.Modal.HasInput && string.IsNullOrEmpty(s.Modal.InputText) && s.Modal.Actions.Any(x => x[2] == cmdLine))
            { timer.Once(0.35f, () => Handle(p, a, true)); return; }
            var rest = a.Length > 1 ? string.Join(" ", a.Skip(1).ToArray()) : "";
            var level = 0;
            var mask = SEC_SUBS | SEC_LEFT | SEC_LIST;   // what to redraw after a change to the data (bans, plugins, groups, ...)
            string id = a.Length > 2 ? a[2] : (a.Length > 1 ? a[1] : "");
            try
            {
                switch (a[0])
                {
                    case "open": StartHome(s); Draw(p, 3); return;
                    case "close": Close(p); return;
                    case "mclose": if (s.Modal != null) s.Modal.Cancelled = true; s.Modal = null; DrawModal(p); return;
                    case "tab":
                        if (a[1] == "settings" && s.Page == "settings") a[1] = "home";   // the settings icon again: close SETTINGS, back to HOME
                        if (a[1] != s.Page)
                        {   // leaving a page puts it back to its defaults (sub-tab/group, category, filters, options, search, sort);
                            // if anything was changed it's rebuilt the next time it's shown
                            var lp = s.Page;
                            var changed = s.Sub != null || s.Cat != null || s.Filters.Count > 0 || s.Search != "" || s.SubStart != 0
                                || s.Sort != (lp == "players" ? CI("default_sort") : 0) || (lp == "settings" && s.SettingsCat != "GENERAL") || s.Opts.ContainsKey(lp);
                            s.Opts.Remove(lp); s.SettingsCat = "GENERAL";
                            if (changed) s.Touched.Add(lp);
                        }
                        s.Page = a[1]; s.Sub = null; s.SubStart = 0; s.Cat = null; s.Filters.Clear(); s.Search = ""; s.Modal = null; s.SettingsInfo = null;
                        s.Sort = s.Page == "players" ? CI("default_sort") : 0; level = 1; break;
                    case "sub":
                        s.Sub = s.Page == "permissions" ? rest : UnArg(rest);
                        if (s.Page == "server") { s.Cat = null; s.Search = ""; s.Sort = 0; s.Filters.Clear(); }   // SETTINGS / LOOT / RESOURCES are different lists
                        mask = SEC_ALL; break;
                    case "newgroup":
                        Pop(p, new Modal { Kicker = "PERMISSIONS", Title = "New group", Sub = "Name the new permission group. It starts with no permissions.", HasInput = true, InputHint = "e.g. builders", Actions = { new[] { "Create group", "primary", "sm perm newgroup" } } }); return;
                    case "cat":
                        {
                            var prevCat = string.IsNullOrEmpty(s.Cat) ? "ALL" : s.Cat;
                            var cv = UnArg(rest); s.Cat = s.Page == "server" && s.Sub == "LOOT" ? cv : cv == "ALL" || s.Cat == cv ? null : cv;
                            var newCat = string.IsNullOrEmpty(s.Cat) ? "ALL" : s.Cat;
                            if (s.Page != "items") { mask = SEC_LEFT | SEC_LIST; break; }
                            // only the old and new category buttons (plus SORT BY when it switches to/from NAME) and the item list change
                            Ui.Scale = MenuScale(); ApplyAccent(); Ui.Opacity = 1f; Ui.Brightness = 0.5f;
                            var spec = SpecFor(p, s); var ui = new Ui(); var late = new List<string>();
                            foreach (var c in new[] { prevCat, newCat }.Distinct())
                            { string old; if (s.ElNames.TryGetValue("cat:" + c, out old)) late.Add(old); ItemCatButton(ui, s, spec, c); }
                            if ((prevCat == "ALL") != (newCat == "ALL")) { string old; if (s.ElNames.TryGetValue("isort", out old)) late.Add(old); ItemSortButton(ui, s, spec); }
                            ListRows(ui, s, spec);
                            CuiHelper.DestroyUi(p, "SM.S.List." + s.Page);
                            CuiHelper.AddUi(p, ui.Json());
                            timer.Once(0.15f, () => { if (p != null && p.IsConnected) foreach (var k in late) CuiHelper.DestroyUi(p, k); });
                        }
                        return;
                    case "filt": var f = UnArg(rest); if (!s.Filters.Remove(f)) s.Filters.Add(f); mask = SEC_LEFT | SEC_LIST; break;
                    case "opt":
                        var o = UnArg(rest); var spec0 = SpecFor(p, s);
                        if (spec0 != null && spec0.Kind != null && (o == "CUSTOM LOOT" || o == "REFILL ON SAVE" || o == "INCLUDE BONUS HITS"))
                        {   // server settings, not just how the list looks
                            if (o == "CUSTOM LOOT") { if (string.IsNullOrEmpty(s.Cat)) { Msg(p, Cm("Pick a container on the left first.")); return; }
                                if (LootCustom(s.Cat)) data.Loot[s.Cat].Custom = false; else EditTable(s.Cat);
                                LootChanged(s.Cat); Msg(p, Cm(LootCustom(s.Cat) ? "The {box} now uses your custom loot." : "The {box} is back to Rust's own loot.", "box", s.Cat.ToLower())); }
                            else if (o == "REFILL ON SAVE") { data.LootRefill = !data.LootRefill; SaveData(); }
                            else { data.GatherBonus = !data.GatherBonus; SaveData(); }
                            mask = SEC_LEFT | SEC_LIST; break;
                        }
                        var def = spec0?.Options.FirstOrDefault(x => x[0] == o); var cur = Opt(s, s.Page, o, def == null ? s.Page == "items" : def[1] == "1");
                        SetOpt(s, s.Page, o, !cur); mask = SEC_LEFT | SEC_LIST; break;
                    case "sort":
                        var sp = SpecFor(p, s);
                        if (s.Page == "items" && ((s.Sub ?? "ALL") != "ALL" || !string.IsNullOrEmpty(s.Cat))) { Msg(p, Cm("Inside a tab or category, items are sorted by name.")); return; }
                        if (sp != null && sp.Sorts.Count > 0) s.Sort = (s.Sort + 1) % sp.Sorts.Count; mask = SEC_LEFT | SEC_LIST; break;
                    case "subpage": s.SubStart += int.Parse(a[1]); mask = SEC_SUBS; break;
                    case "search": s.Search = rest.Trim(); mask = s.Page == "settings" ? SEC_ROWS | SEC_INFO : SEC_LIST; break;
                    case "search_clear":
                        {   // swap only the search box (to empty it), then redraw the list
                            s.Search = ""; var pg = s.Page;
                            Swap(p, "SM.Search." + pg, ui => SearchBox(ui, s, pg));
                            mask = pg == "settings" ? SEC_ROWS | SEC_INFO : SEC_LIST; break;
                        }
                    case "clear": s.Filters.Clear(); s.Search = ""; s.Cat = null; break;
                    case "refresh": break;
                    case "help": Pop(p, HelpModal()); return;
                    case "minput": if (s.Modal != null) s.Modal.InputText = rest; return;
                    case "msubmit":
                        {   // Enter in a pop-up's text box: keep the text, then run the pop-up's main button
                            // (after a short wait, so clicking CLOSE straight after typing cancels instead)
                            var mm = s.Modal; if (mm == null) return;
                            mm.InputText = rest;
                            var main = mm.Actions.LastOrDefault(); if (main == null) return;
                            timer.Once(0.25f, () => { if (p != null && St(p).Modal == mm && !mm.Cancelled) Handle(p, main[2].Split(' ').Skip(1).ToArray(), true); });
                        }
                        return;
                    case "mcycle":
                        if (s.Modal != null) { var i = int.Parse(a[1]); var n = s.Modal.CycleValues[i].Count; if (n > 0) s.Modal.CycleIndex[i] = (s.Modal.CycleIndex[i] + int.Parse(a[2]) + n) % n; DrawModal(p); }
                        return;
                    case "qa":
                        ToggleQuick(p, s, a[1]);
                        { var title = QaTitles.First(t => t.ToLower() == a[1]); var y = 138 + Array.IndexOf(QaTitles, title) * 62;
                          Swap(p, "SM.QA." + a[1], ui => QaRow(ui, p, s, title, y)); }
                        return;
                    case "report": OpenReport(p, s, int.Parse(a[1])); return;
                    case "rep": ReportAction(p, s, a[1], int.Parse(a[2])); if (s.Modal != null) return; break;
                    case "broadcast": Pop(p, new Modal { Kicker = "PLAYERS", Title = "Broadcast to all", Sub = "Sends a message to everyone online. It shows in chat and as a pop-up on their screen.", HasInput = true, InputHint = "Type your message...", Actions = { new[] { "Send", "primary", "sm broadcast_send" } } }); return;
                    case "broadcast_send":
                        var msg = s.Modal?.InputText?.Trim(); s.Modal = null;
                        if (string.IsNullOrEmpty(msg)) { Msg(p, Cm("Message was empty.")); break; }
                        Server.Broadcast(msg);
                        foreach (var bp in BasePlayer.activePlayerList) ShowTip(bp, msg);
                        Act(p, "BROADCAST", "Sent to " + BasePlayer.activePlayerList.Count + " players", msg); break;
                    case "gear": Gear(p, s, a[1], a[2]); return;
                    case "p": PlayerAction(p, s, a[1], a[2]); break;
                    case "pl": PluginAction(p, s, a[1], a.Length > 2 ? a[2] : ""); break;
                    case "perm": PermAction(p, s, a[1], a.Length > 2 ? a[2] : ""); break;
                    case "srv": ServerAction(p, s, a[1], a.Length > 2 ? a[2] : ""); break;
                    case "loot": if (LootAction(p, s, a)) return; mask = SEC_SUBS | SEC_LEFT | SEC_LIST; break;
                    case "gath": if (GatherAction(p, s, a)) return; mask = SEC_LEFT | SEC_LIST; break;
                    case "stk": if (StackAction(p, s, a)) return; mask = SEC_LEFT | SEC_LIST; break;
                    case "adm": AdminAction(p, s, a[1], a.Length > 2 ? a[2] : ""); break;
                    case "amt":
                        { var def2 = ItemManager.FindItemDefinition(a[1]); if (def2 == null) return; int cur2;
                          if (!s.Amount.TryGetValue(a[1], out cur2)) cur2 = CatAmount[CatOf(def2)];
                          var j = Array.IndexOf(Amounts, cur2); if (j < 0) j = 0; s.Amount[a[1]] = Amounts[Mathf.Clamp(j + int.Parse(a[2]), 0, Amounts.Length - 1)];
                          var iid = a[1]; var amt = s.Amount[iid];
                          if (s.Sort != 2) { Swap(p, "SM.Amt." + iid, ui => AmtPicker(ui, "SM.Row." + iid, iid, amt)); return; } }
                        mask = SEC_LIST; break;
                    case "fav":
                        { List<string> favs; if (!data.Favourites.TryGetValue(p.UserIDString, out favs)) data.Favourites[p.UserIDString] = favs = new List<string>();
                          if (!favs.Remove(a[1])) favs.Add(a[1]);
                          var iid = a[1]; var on = favs.Contains(iid);
                          if ((s.Sub ?? "ALL") != "FAVOURITES") { Swap(p, "SM.Fav." + iid, ui => FavStar(ui, "SM.Row." + iid, iid, on)); return; } }
                        mask = SEC_SUBS | SEC_LIST; break;
                    case "give": GiveSelf(p, s, a[1]); if ((s.Sub ?? "ALL") != "RECENT") return; mask = SEC_LIST; break;   // nothing on screen changes unless RECENT is open
                    case "give_custom_open": Pop(p, new Modal { Kicker = "ITEMS", Title = "Give custom item", Sub = "Type any item shortname, including ones not in this list.", HasInput = true, InputHint = "e.g. rifle.ak", Actions = { new[] { "Give", "primary", "sm give_custom" } } }); return;
                    case "give_custom":
                        { var sn = s.Modal?.InputText?.Trim().ToLower(); s.Modal = null;
                          if (string.IsNullOrEmpty(sn) || ItemManager.FindItemDefinition(sn) == null) { Msg(p, Cm("\"{item}\" is not a known item shortname.", "item", sn)); break; }
                          GiveSelf(p, s, sn); }
                        break;
                    // settings
                    case "scat":
                        {   // swap just the old and new category buttons (new ones drawn first, old removed a moment later, so nothing blinks), then the rows
                            var prevSc = s.SettingsCat; s.SettingsCat = a[1]; s.SettingsInfo = null;
                            Ui.Scale = MenuScale(); ApplyAccent(); Ui.Opacity = 1f; Ui.Brightness = 0.5f;
                            var ui = new Ui(); var late = new List<string>();
                            foreach (var c in new[] { prevSc, a[1] }.Where(x => x != null && Settings.ContainsKey(x)).Distinct())
                            { string old; if (s.ElNames.TryGetValue("scat:" + c, out old)) late.Add(old); SettingCatButton(ui, s, c); }
                            CuiHelper.AddUi(p, ui.Json());
                            timer.Once(0.15f, () => { if (p != null && p.IsConnected) foreach (var k in late) CuiHelper.DestroyUi(p, k); });
                            mask = SEC_ROWS | SEC_INFO; break;
                        }
                    case "sinfo": s.SettingsInfo = UnArg(rest); Swap(p, "SM.SInfo", ui => SettingInfo(ui, s, SettingItems(s))); return;
                    case "stoggle": cfg[a[1]] = !CB(a[1]);
                        if (a[1] == "show_sm_button") foreach (var bp in BasePlayer.activePlayerList) ShowLauncher(bp);   // shows (or removes) it for everyone with the menu closed
                        if (a[1] == "fullscreen") cfg["menu_size"] = CB("fullscreen") ? 100f : 90f;   // fullscreen = 100%, turning it off goes to 90%
                        SaveCfg(); if (RedrawSetting(p, s, a[1])) return; level = 2; break;
                    case "scycle":
                        { var d = Settings.Values.SelectMany(x => x).First(x => Slug(x.Label) == a[1]);
                          cfg[a[1]] = (CI(a[1]) + int.Parse(a[2]) + d.Opts.Length) % d.Opts.Length; SaveCfg();
                          if (a[1] == "sm_button_slot") foreach (var bp in BasePlayer.activePlayerList) ShowLauncher(bp);   // moves it for everyone with the menu closed
                          if (a[1] != "language" && RedrawSetting(p, s, a[1])) return; level = 2; }   // new language: redraw the whole menu
                        break;
                    case "sslide":
                        { var d = Settings.Values.SelectMany(x => x).First(x => Slug(x.Label) == a[1]);
                          var v = d.Lo + (d.Hi - d.Lo) * int.Parse(a[2]) / SliderSteps(d.Lo, d.Hi); cfg[a[1]] = (float)Math.Round(v, d.Dec);
                          if (a[1] == "menu_size") cfg["fullscreen"] = CF("menu_size") >= 99.5f;   // 100% is fullscreen
                          SaveCfg(); if (RedrawSetting(p, s, a[1])) return; level = 2; }
                        break;
                    case "schat":
                        {   // SETTINGS > CHAT: your own text for one chat message (empty = the default); typed text arrives on ENTER
                            int i; if (a.Length < 2 || !int.TryParse(a[1], out i) || i < 0 || i >= ChatKeys.Length) return;
                            var t = a.Length > 2 ? string.Join(" ", a.Skip(2).ToArray()).Trim() : "";
                            cfg["msg: " + ChatKeys[i]] = t == "" ? ChatKeys[i] : t; SaveCfg();
                            if (t != "") return;   // the box already shows what was typed
                            level = 2; break;
                        }
                    case "smsgon":
                        {   // SETTINGS > CHAT: a message's ON / OFF button
                            int i; if (a.Length < 2 || !int.TryParse(a[1], out i) || i < 0 || i >= ChatKeys.Length) return;
                            cfg["off: " + ChatKeys[i]] = !MsgOff(ChatKeys[i]); SaveCfg();
                            level = 2; break;
                        }
                    case "sinput":
                        if (a[1] == "custom_colour") { cfg[a[1]] = HexOk(a.Length > 2 ? string.Join(" ", a.Skip(2).ToArray()) : "") ?? CS("custom_colour"); SaveCfg(); level = 2; break; }   // a colour code like #AA4735: the menu drawn again in it
                        cfg[a[1]] = a.Length > 2 ? string.Join(" ", a.Skip(2).ToArray()) : ""; SaveCfg();
                        if (a[1] != "logo_image" && a[1] != "custom_background") return;   // the box already shows what was typed
                        level = 2; break;   // new logo: redraw the menu so the top bar shows it
                    case "saction":
                        if (a[1] == "reset_all_settings") { if (a.Length < 3 && Confirm(p, "Put every setting back to default?", "sm saction reset_all_settings yes")) return;
                            cfg = new Dictionary<string, object>(CfgDefaults); SaveCfg(); s.Modal = null; Msg(p, Cm("All settings reset.")); }
                        break;
                }
            }
            catch (Exception ex) { PrintError($"sm {string.Join(" ", a)}: {ex.Message}"); }
            // actions that change server data (bans, groups, plugins, ...) make the other pages out of date
            if (DataCommands.Contains(a[0])) foreach (var pg in AllPages) if (pg != s.Page) s.Dirty.Add(pg);
            Draw(p, level, mask);
        }

        private void ShowTip(BasePlayer bp, string text)
        {
            bp.SendConsoleCommand("gametip.showgametip", text);
            timer.Once(5f, () => { if (bp != null && bp.IsConnected) bp.SendConsoleCommand("gametip.hidegametip"); });
        }

        private Modal HelpModal() => new Modal
        {
            Kicker = "HELP", Title = "Server Manager", Sub = "by BᴏᴛᴛʟᴇOꜰLᴇᴀɴ. Everything you do here is saved in ADMIN > ACTION LOG.",
            Sections =
            {
                new[] { "HOME", "Quick actions for Give items, Godmode, Noclip and Invisible. Click a report to open it." },
                new[] { "PLAYERS", "Use the gear on a player to teleport, change group, check history, mute, add a note, warn, kick or ban." },
                new[] { "ITEMS", "Pick a category, set the amount with the arrows and press + to give it to yourself. Star items for FAVOURITES." },
                new[] { "PLUGINS & PERMISSIONS", "Enable, disable or reload plugins. Pick a group tab to grant or revoke permissions." },
                new[] { "SERVER & ADMIN", "Change server settings. Manage staff, and see the action log, warnings, notes and reports." },
                new[] { "SETTINGS", "The green gear (top right) changes how this menu looks and works." },
            }
        };

        #endregion

        #region Quick actions (godmode / noclip / invisible)

        private readonly HashSet<ulong> godmode = new HashSet<ulong>();
        private bool IsToggleOn(BasePlayer p, UiState s, string key)
        {
            if (key == "godmode") return godmode.Contains(p.userID);
            if (key == "noclip") return s.Toggles.Contains("noclip");
            if (key == "invisible") return p.limitNetworking;   // built in: no Vanish plugin needed
            return false;
        }
        private static bool GridWide(List<string[]> acts, int i, int col) => (acts[i].Length > 3 && acts[i][3] == "wide") || (col == 0 && i == acts.Count - 1);
        private static int GridRows(List<string[]> acts)
        {
            int rows = 0, col = 0;
            for (var i = 0; i < acts.Count; i++)
            {
                var full = GridWide(acts, i, col);
                if (full && col == 1) col = 0;
                if (full || col == 1) { rows++; col = 0; } else col = 1;
            }
            return rows;
        }
        private void ToggleQuick(BasePlayer p, UiState s, string key)
        {
            var on = !IsToggleOn(p, s, key);
            if (key == "godmode") { if (on) godmode.Add(p.userID); else godmode.Remove(p.userID); }
            else if (key == "noclip") { if (on) s.Toggles.Add("noclip"); else s.Toggles.Remove("noclip"); p.SendConsoleCommand("noclip"); }
            else if (key == "invisible") { p.limitNetworking = on; p.SendNetworkUpdateImmediate(); }   // other players stop receiving you
            var label = char.ToUpper(key[0]) + key.Substring(1);
            Act(p, key.ToUpper(), label + (on ? " on" : " off"));
        }

        private object OnEntityTakeDamage(BaseCombatEntity entity, HitInfo info)
        {
            var bp = entity as BasePlayer;
            if (bp != null && godmode.Contains(bp.userID)) return true;
            return null;
        }

        #endregion

        #region Gear pop-ups and actions

        private void Gear(BasePlayer p, UiState s, string page, string id)
        {
            switch (page)
            {
                case "players": PlayerGear(p, id); break;
                case "plugins":
                    var pl = plugins.Find(id); var on = pl != null;
                    Pop(p, new Modal { Kicker = "PLUGIN", Title = id, Grid = true,
                        Info = { new[] { "CREATOR", on ? pl.Author : "-" }, new[] { "STATUS", on ? "ENABLED" : "DISABLED" }, new[] { "VERSION", on ? pl.Version.ToString() : "-" },
                                 new[] { "HOOK TIME", on ? HookSecs(pl).ToString("0.00", CultureInfo.InvariantCulture) + "s" : "-" } },
                        Actions = { new[] { "Reload", "", "sm pl reload " + id, "wide" },
                                    new[] { "Enable", "good", "sm pl enable " + id }, new[] { "Disable", "danger", "sm pl disable " + id } } });
                    break;
                case "permissions":
                    var has = permission.GroupHasPermission(s.Sub, id);
                    Pop(p, new Modal { Kicker = "PERMISSION", Title = id, Grid = true,   // same layout as the PLUGINS pop-up
                        Info = { new[] { "PLUGIN", id.Split('.')[0].ToUpper() }, new[] { "GROUP", s.Sub.ToUpper() }, new[] { "STATUS", has ? "GRANTED" : "NOT GRANTED" },
                                 new[] { "USERS", permission.GetPermissionUsers(id).Length.ToString() } },
                        Actions = { new[] { "Grant", "good", "sm perm grant " + id }, new[] { "Revoke", "danger", "sm perm revoke " + id } } });
                    break;
                case "server":
                    var val = ConvarValue(id); string orig; if (!data.ConvarOriginal.TryGetValue(id, out orig)) orig = val;
                    Pop(p, new Modal { Kicker = "SERVER SETTING", Title = id, Grid = true,   // same layout as the PLUGINS pop-up
                        Sub = id == "time.daylength" ? "Real minutes from sunrise to sunset (1 to 1440), or default. Rust's own day is about 50." : id == "time.nightlength" ? "Real minutes from sunset to sunrise (1 to 1440), or default. Rust's own night is about 10." : id == "env.time" ? "The hour of the day, 0 to 24 (e.g. 12 for midday)." : "",
                        HasInput = true, InputText = val,
                        Info = { new[] { "CATEGORY", Convars.First(c => c[0] == id)[1] }, new[] { "STATUS", val == orig ? "DEFAULT" : "CHANGED" }, new[] { "VALUE", val }, new[] { "DEFAULT", orig } },
                        Actions = { new[] { "Reset to default", "", "sm srv reset " + id }, new[] { "Save", "good", "sm srv save " + id } } });
                    break;
                case "admin": AdminGear(p, s, id); break;
            }
        }

        private void PlayerGear(BasePlayer p, string id)
        {
            ulong uid; ulong.TryParse(id, out uid);
            var bp = BasePlayer.FindByID(uid); var banned = ServerUsers.Is(uid, ServerUsers.UserGroup.Banned);
            var rec = Rec(id); var name = NameOf(id);
            var ping = bp != null && bp.net?.connection != null ? Network.Net.sv.GetAveragePing(bp.net.connection) + " ms" : "-";
            var m = new Modal { Kicker = "PLAYER", Title = name, Grid = true,
                Info = { new[] { "STEAM ID", id }, new[] { "STATUS", banned ? "BANNED" : bp != null ? "ONLINE" : "SLEEPING" }, new[] { "PING", ping },
                         new[] { "PLAYTIME", $"{(int)(rec.PlaySeconds / 3600)}h {(int)(rec.PlaySeconds % 3600 / 60):00}m" } } };
            if (bp == null)
            {
                if (banned) m.Sub = "This player is banned and cannot join the server.";
                m.Actions.Add(new[] { "Teleport to sleeper", "", "sm p tpsleeper " + id });
                m.Actions.Add(new[] { "History", "", "sm p history " + id });
                m.Actions.Add(banned ? new[] { "Unban", "good", "sm p unban " + id } : new[] { "Ban", "danger", "sm p ban " + id });
            }
            else
            {
                m.Actions.Add(new[] { "Teleport to", "", "sm p tp " + id }); m.Actions.Add(new[] { "Group", "", "sm p group " + id });
                m.Actions.Add(new[] { "History", "", "sm p history " + id }); m.Actions.Add(new[] { rec.Muted ? "Unmute" : "Mute", "", "sm p mute " + id });
                m.Actions.Add(new[] { "Note", "", "sm p note " + id }); m.Actions.Add(new[] { "Warn", "", "sm p warn " + id });
                m.Actions.Add(new[] { "Kick", "danger", "sm p kick " + id }); m.Actions.Add(new[] { "Ban", "danger", "sm p ban " + id });
            }
            Pop(p, m);
        }

        private void PlayerAction(BasePlayer p, UiState s, string act, string id)
        {
            ulong uid; ulong.TryParse(id, out uid);
            var bp = BasePlayer.FindByID(uid); var name = NameOf(id); var rec = Rec(id);
            var input = s.Modal?.InputText?.Trim();
            switch (act)
            {
                case "tp": if (bp != null) { p.Teleport(bp.transform.position); Act(p, "TELEPORT", "Teleported to " + name, "", name); } s.Modal = null; break;
                case "tpsleeper":
                    var sl = BasePlayer.FindSleeping(uid); if (sl != null) { p.Teleport(sl.transform.position); Act(p, "TELEPORT", "Teleported to " + name + "'s sleeper", "", name); }
                    else Msg(p, Cm("{player} has no sleeper on the map.", "player", name)); s.Modal = null; break;
                case "history":
                    var secs = rec.History.Take(100).Select(h => new[] { h.Date + "  -  " + h.What, h.Why + ". By " + h.By + "." }).ToList();
                    if (secs.Count == 0) secs.Add(new[] { "CLEAN RECORD", "No bans, kicks, mutes, warnings or notes for this player." });
                    Func<string, string> cnt = w => rec.History.Count(h => h.What == w).ToString();
                    var hm = new Modal { Kicker = "HISTORY", Title = name, ScrollSections = true, Info = { new[] { "BANS", cnt("BANNED") }, new[] { "KICKS", cnt("KICKED") }, new[] { "MUTES", cnt("MUTED") },
                        new[] { "WARNINGS", cnt("WARNED") }, new[] { "NOTES", cnt("NOTE") } } };
                    hm.Sections.AddRange(secs); s.Modal = hm; break;
                case "group":
                    var groups = permission.GetGroups().ToList();
                    var curG = permission.GetUserGroups(id).FirstOrDefault(g => g != "default") ?? "default";
                    var order = new List<string> { curG }; order.AddRange(groups.Where(g => g != curG));
                    s.Modal = new Modal { Kicker = name, Title = "Group", Sub = $"{name} is in the {curG.ToUpper()} group. Pick a new group to change what they can use.",
                        CycleLabels = { "GROUP" }, CycleValues = { order }, CycleIndex = { 0 }, Actions = { new[] { "Save group", "primary", "sm p group_set " + id } } };
                    break;
                case "group_set":
                    var ng = s.Modal.CycleValues[0][s.Modal.CycleIndex[0]]; var old = permission.GetUserGroups(id).FirstOrDefault(g => g != "default") ?? "default";
                    if (ng != old) { if (old != "default") permission.RemoveUserGroup(id, old); permission.AddUserGroup(id, ng); History(id, name, "GROUP CHANGED", $"Moved from {old.ToUpper()} to {ng.ToUpper()}", p); }
                    s.Modal = null; break;
                case "mute":
                    rec.Muted = !rec.Muted; History(id, name, rec.Muted ? "MUTED" : "UNMUTED", null, p);
                    if (bp != null) Msg(bp, rec.Muted ? Cm("You have been muted by staff.") : Cm("You have been unmuted.")); s.Modal = null; break;
                case "note": s.Modal = new Modal { Kicker = name, Title = "Note", Sub = "Notes are only seen by staff. They show up in this player's history.", HasInput = true, InputHint = "e.g. Was asked to stop door camping", Actions = { new[] { "Save note", "primary", "sm p note_save " + id } } }; break;
                case "note_save": if (string.IsNullOrEmpty(input)) { Msg(p, Cm("Note was empty.")); break; } History(id, name, "NOTE", input, p); s.Modal = null; break;
                case "warn": s.Modal = new Modal { Kicker = name, Title = "Warn player", Sub = "They get the warning on screen and in chat. It is saved in their history.", HasInput = true, InputHint = "Reason, e.g. Spamming chat", Actions = { new[] { "Send warning", "primary", "sm p warn_send " + id } } }; break;
                case "warn_send":
                    if (string.IsNullOrEmpty(input)) { Msg(p, Cm("Give a reason for the warning.")); break; }
                    if (bp != null) { Msg(bp, Cm("<color=#e8a92b>Warning from staff:</color> {reason}", "reason", input)); ShowTip(bp, "Warning: " + input); }
                    History(id, name, "WARNED", input, p); s.Modal = null; break;
                case "kick": if (Confirm(p, $"Kick {name} from the server?", "sm p kick_yes " + id)) return; goto case "kick_yes";
                case "kick_yes": if (bp != null) { History(id, name, "KICKED", null, p); bp.Kick("Kicked by staff"); } s.Modal = null; break;
                case "ban": if (Confirm(p, $"Ban {name}? They will be kicked and cannot rejoin.", "sm p ban_yes " + id)) return; goto case "ban_yes";
                case "ban_yes":
                    ServerUsers.Set(uid, ServerUsers.UserGroup.Banned, name, "Banned with Server Manager"); ServerUsers.Save();
                    History(id, name, "BANNED", null, p); if (bp != null) bp.Kick("Banned"); s.Modal = null; break;
                case "unban": ServerUsers.Remove(uid); ServerUsers.Save(); History(id, name, "UNBANNED", null, p); s.Modal = null; break;
            }
            SaveData();
        }

        private void PluginAction(BasePlayer p, UiState s, string act, string name)
        {
            s.Modal = null;
            switch (act)
            {
                case "reload": if (name == Name) { Msg(p, Cm("Server Manager can't reload itself from its own menu.")); return; } Interface.Oxide.ReloadPlugin(name); Act(p, "PLUGIN", name + " reloaded"); break;
                case "enable": if (plugins.Find(name) != null) { Msg(p, Cm("{plugin} is already enabled.", "plugin", name)); return; } data.DisabledPlugins.Remove(name); Interface.Oxide.LoadPlugin(name); Act(p, "PLUGIN", name + " enabled"); break;
                case "disable":
                    if (name == Name) { Msg(p, Cm("Server Manager can't disable itself.")); return; }
                    if (plugins.Find(name) == null) { Msg(p, Cm("{plugin} is already disabled.", "plugin", name)); return; }
                    if (!data.DisabledPlugins.Contains(name)) data.DisabledPlugins.Add(name); Interface.Oxide.UnloadPlugin(name); Act(p, "PLUGIN", name + " disabled"); break;
                case "config": Msg(p, Cm("Config file: {plugin}.json in your config folder (oxide/config or carbon/configs)", "plugin", name)); break;
                case "reloadall":
                    if (Confirm(p, "Reload every plugin?", "sm pl reloadall_yes")) return; goto case "reloadall_yes";
                case "reloadall_yes":
                    var list = plugins.GetAll().Where(x => !x.IsCorePlugin && x.Name != Name).Select(x => x.Name).ToList();
                    foreach (var n in list) Interface.Oxide.ReloadPlugin(n);
                    Act(p, "PLUGIN", $"Reloaded {list.Count} plugins"); break;
            }
            SaveData();
        }

        private void PermAction(BasePlayer p, UiState s, string act, string perm)
        {
            var input = s.Modal?.InputText?.Trim(); s.Modal = null;
            switch (act)
            {
                case "grant":
                    if (permission.GroupHasPermission(s.Sub, perm)) { Msg(p, Cm("{group} already has {permission}.", "group", s.Sub.ToUpper(), "permission", perm)); break; }
                    goto case "toggle";
                case "revoke":
                    if (!permission.GroupHasPermission(s.Sub, perm)) { Msg(p, Cm("{group} doesn't have {permission}.", "group", s.Sub.ToUpper(), "permission", perm)); break; }
                    goto case "toggle";
                case "toggle":
                    if (permission.GroupHasPermission(s.Sub, perm))
                    {
                        if (CB("confirm_revoke") && Confirm(p, $"Revoke {perm} from {s.Sub.ToUpper()}?", "sm perm revoke_yes " + perm)) return;
                        goto case "revoke_yes";
                    }
                    permission.GrantGroupPermission(s.Sub, perm, null); Act(p, "PERMISSION", $"{perm} granted to {s.Sub}"); break;
                case "revoke_yes": permission.RevokeGroupPermission(s.Sub, perm); Act(p, "PERMISSION", $"{perm} revoked from {s.Sub}"); break;
                case "resetall":
                    if (Confirm(p, "Put every group's permissions back to how they were when Server Manager was installed? Groups made since then lose all their permissions.", "sm perm resetall_yes")) return;
                    goto case "resetall_yes";
                case "resetall_yes":
                    {   // every group: back to the permissions it had when Server Manager was first installed
                        int n = 0;
                        foreach (var grp in permission.GetGroups())
                        {
                            List<string> want; if (!data.PermSnapshot.TryGetValue(grp.ToLower(), out want)) want = new List<string>();
                            var have = permission.GetGroupPermissions(grp, false);
                            foreach (var x in have.Where(x => !want.Contains(x))) { permission.RevokeGroupPermission(grp, x); n++; }
                            foreach (var x in want.Where(x => !have.Contains(x))) { permission.GrantGroupPermission(grp, x, null); n++; }
                        }
                        Act(p, "PERMISSION", $"All permissions reset ({n} changed)"); break;
                    }
                case "newgroup":
                    if (string.IsNullOrEmpty(input)) { Msg(p, Cm("No name given.")); return; }
                    var g = input.ToLower().Replace(" ", "_");
                    if (permission.GroupExists(g)) { Msg(p, Cm("Group \"{group}\" already exists.", "group", g)); return; }
                    permission.CreateGroup(g, input, 0); data.GroupOrder.RemoveAll(x => x.Equals(g, StringComparison.OrdinalIgnoreCase)); data.GroupOrder.Add(g); s.Sub = g; s.KeepSelVisible = true; Act(p, "PERMISSION", $"Created group \"{g.ToUpper()}\""); break;
                case "save": Msg(p, Cm("Permissions are saved automatically.")); break;
                case "delgroup":
                    {
                        if (!permission.GroupExists(perm)) { Msg(p, Cm("Group \"{group}\" doesn't exist.", "group", perm)); return; }
                        if (perm.Equals("default", StringComparison.OrdinalIgnoreCase) || perm.Equals("admin", StringComparison.OrdinalIgnoreCase) || perm.Equals("mod", StringComparison.OrdinalIgnoreCase)) { Msg(p, Cm("DEFAULT, MOD and ADMIN can't be removed.")); return; }
                        var users = permission.GetUsersInGroup(perm).Length;
                        if (Confirm(p, $"Remove the {perm.ToUpper()} group? {users} player(s) in it will lose its permissions.", "sm perm delgroup_yes " + perm)) return;
                        goto case "delgroup_yes";
                    }
                case "delgroup_yes":
                    if (permission.RemoveGroup(perm)) { data.GroupOrder.RemoveAll(x => x.Equals(perm, StringComparison.OrdinalIgnoreCase)); if (string.Equals(s.Sub, perm, StringComparison.OrdinalIgnoreCase)) s.Sub = null; Act(p, "PERMISSION", $"Removed group \"{perm.ToUpper()}\""); }
                    else Msg(p, Cm("Couldn't remove \"{group}\".", "group", perm));
                    break;
            }
            SaveData();
        }

        private void ServerAction(BasePlayer p, UiState s, string act, string name)
        {
            var input = s.Modal?.InputText; s.Modal = null;
            switch (act)
            {
                case "save":
                    if (input == null) return;
                    if (name.StartsWith("time."))
                    {
                        float m; var t = input.Trim().ToLower();
                        if (t == "default" || t == "0" || t == "") m = 0;
                        else if (!float.TryParse(t, out m) || m < 1 || m > 1440) { Msg(p, Cm("Type the minutes (1 to 1440), or default.")); break; }
                        if (name == "time.daylength") data.DayLength = m; else data.NightLength = m;
                        ApplyDayNight(); Act(p, "SETTING", $"{name} set to {ConvarValue(name)}"); break;
                    }
                    ConsoleSystem.Run(ConsoleSystem.Option.Server.Quiet(), name, input.Trim());
                    Act(p, "SETTING", $"{name} set to {ConvarValue(name)}"); break;
                case "reset":
                    if (name == "time.daylength") { data.DayLength = 0; ApplyDayNight(); Act(p, "SETTING", name + " reset"); break; }
                    if (name == "time.nightlength") { data.NightLength = 0; ApplyDayNight(); Act(p, "SETTING", name + " reset"); break; }
                    string orig; if (data.ConvarOriginal.TryGetValue(name, out orig)) ConsoleSystem.Run(ConsoleSystem.Option.Server.Quiet(), name, orig);
                    Act(p, "SETTING", name + " reset"); break;
                case "writecfg": ConsoleSystem.Run(ConsoleSystem.Option.Server.Quiet(), "server.writecfg"); Act(p, "SETTING", "Server config saved"); break;
                case "resetall":
                    if (Confirm(p, "Put every server setting back to how it was when Server Manager was installed?", "sm srv resetall_yes")) return;
                    goto case "resetall_yes";
                case "resetall_yes":
                    {   // every setting on the SERVER page back to its first-seen value (day / night lengths back to Rust's own)
                        int n = 0;
                        foreach (var kv in data.ConvarOriginal) { if (kv.Key.StartsWith("time.") || kv.Key == "env.time" || ConvarValue(kv.Key) == kv.Value) continue; ConsoleSystem.Run(ConsoleSystem.Option.Server.Quiet(), kv.Key, kv.Value); n++; }
                        if (data.DayLength > 0 || data.NightLength > 0) { data.DayLength = data.NightLength = 0; ApplyDayNight(); n++; }
                        Act(p, "SETTING", $"All server settings reset ({n} changed)"); act = "reset"; break;
                    }
            }
            if (act == "save" || act == "reset") ConsoleSystem.Run(ConsoleSystem.Option.Server.Quiet(), "server.writecfg");   // every change is written to the server's config straight away, so it stays after a restart
            SaveData();
        }

        private void AdminGear(BasePlayer p, UiState s, string id)
        {
            if (id.StartsWith("log:"))
            {
                var l = data.Log[int.Parse(id.Substring(4))];
                var li = int.Parse(id.Substring(4));
                var m = new Modal { Kicker = l.Type == "NOTE" ? "NOTE" : "ACTION LOG", Title = l.Text, Sub = l.Detail, Grid = true, Info = { new[] { "TYPE", l.Type }, new[] { "BY", l.By }, new[] { "WHEN", Ago(l.At) } } };
                if (l.Type == "NOTE") m.Actions.Add(new[] { "Delete note", "danger", "sm adm delnote " + li });
                Pop(p, m); return;
            }
            if (id.StartsWith("report:")) { OpenReport(p, s, int.Parse(id.Substring(7))); return; }
            var sid = id.Substring(6); var role = RoleOf(sid) ?? "MOD"; var name = NameOf(sid);
            var acts = data.Log.Count(x => x.By == name);
            var info = new List<string[]> { new[] { "ROLE", role }, new[] { "STATUS", BasePlayer.FindByID(ulong.Parse(sid)) != null ? "ONLINE" : "OFFLINE" }, new[] { "ACTIONS", acts.ToString() } };
            if (role == "OWNER") { Pop(p, new Modal { Kicker = "STAFF", Title = name, Sub = "The owner cannot be changed from the menu.", Grid = true, Info = info }); return; }
            var mm = new Modal { Kicker = "STAFF", Title = name, Grid = true, Info = info };
            if (role == "MOD") mm.Actions.Add(new[] { "Promote to ADMIN", "primary", "sm adm promote " + sid });
            if (role == "ADMIN") mm.Actions.Add(new[] { "Demote to MOD", "", "sm adm demote " + sid });
            mm.Actions.Add(new[] { "Remove staff", "danger", "sm adm remove " + sid });
            Pop(p, mm);
        }

        private void AdminAction(BasePlayer p, UiState s, string act, string sid)
        {
            var name = string.IsNullOrEmpty(sid) ? "" : NameOf(sid);
            switch (act)
            {
                case "promote": permission.RemoveUserGroup(sid, "mod"); permission.AddUserGroup(sid, "admin"); Act(p, "STAFF", name + " is now admin"); s.Modal = null; break;
                case "demote": if (!permission.GroupExists("mod")) permission.CreateGroup("mod", "Mod", 0); permission.RemoveUserGroup(sid, "admin"); permission.AddUserGroup(sid, "mod"); Act(p, "STAFF", name + " is now mod"); s.Modal = null; break;
                case "remove": if (Confirm(p, $"Remove {name} from staff?", "sm adm remove_yes " + sid)) return; goto case "remove_yes";
                case "remove_yes": permission.RemoveUserGroup(sid, "admin"); permission.RemoveUserGroup(sid, "mod"); Act(p, "STAFF", name + " removed from staff"); s.Modal = null; break;
                case "delnote":
                    if (Confirm(p, "Delete this note? It is removed from the notes list, the action log and the player's history.", "sm adm delnote_yes " + sid)) return;
                    goto case "delnote_yes";
                case "delnote_yes":
                    {
                        int li; if (!int.TryParse(sid, out li) || li < 0 || li >= data.Log.Count || data.Log[li].Type != "NOTE") { s.Modal = null; break; }
                        var note = data.Log[li]; data.Log.RemoveAt(li);
                        foreach (var rec in data.Players.Values.Where(x => x.Name == note.Target))
                            rec.History.RemoveAll(h => h.What == "NOTE" && h.Why == note.Detail);
                        Msg(p, Cm("Note deleted.")); s.Modal = null;
                    }
                    break;
                case "add_open":
                    var staff = new HashSet<string>(StaffIds("admin").Concat(StaffIds("mod")));
                    var names = BasePlayer.activePlayerList.Where(x => !staff.Contains(x.UserIDString)).Take(30).ToList();
                    s.Modal = new Modal { Kicker = "ADMIN", Title = "Add staff", Sub = "Pick a player and the role they should get.",
                        CycleLabels = { "PLAYER", "ROLE" }, CycleValues = { names.Select(x => x.displayName).ToList(), new List<string> { "MOD", "ADMIN" } },
                        CycleIndex = { 0, 0 }, Actions = { new[] { "Add staff", "primary", "sm adm add" } } };
                    s.Modal.Info.Clear(); addCandidates[p.userID] = names.Select(x => x.UserIDString).ToList();
                    break;
                case "add":
                    List<string> cands; if (s.Modal == null || !addCandidates.TryGetValue(p.userID, out cands) || cands.Count == 0) { s.Modal = null; Msg(p, Cm("No players to add.")); break; }
                    var who = cands[s.Modal.CycleIndex[0]]; var rl = s.Modal.CycleValues[1][s.Modal.CycleIndex[1]].ToLower();
                    if (!permission.GroupExists(rl)) permission.CreateGroup(rl, rl, 0);
                    permission.AddUserGroup(who, rl); Act(p, "STAFF", $"{NameOf(who)} added as {rl}"); s.Modal = null; break;
            }
            SaveData();
        }
        private readonly Dictionary<ulong, List<string>> addCandidates = new Dictionary<ulong, List<string>>();

        private void OpenReport(BasePlayer p, UiState s, int i)
        {
            if (i < 0 || i >= data.Reports.Count) return;
            var r = data.Reports[i];
            s.Page = "admin"; s.Sub = "REPORTS";
            s.Modal = new Modal { Kicker = "PLAYER REPORT", Title = r.Target, Sub = "\"" + r.Message + "\"", Grid = true,
                Info = { new[] { "REPORTED BY", r.Reporter }, new[] { "REASON", (r.Reason ?? "OTHER").ToUpper() }, new[] { "RECEIVED", Ago(r.At) }, new[] { "STATUS", r.Status } },
                Actions = { new[] { "View player", "", "sm rep view " + i }, new[] { "Spectate", "", "sm rep spectate " + i }, new[] { "Teleport to", "", "sm rep tp " + i },
                            new[] { "Warn player", "", "sm rep warn " + i }, new[] { r.Status == "OPEN" ? "Close report" : "Reopen report", r.Status == "OPEN" ? "good" : "", "sm rep close " + i },
                            new[] { "Ban player", "danger", "sm rep ban " + i } } };
            Draw(p);
        }

        private void ReportAction(BasePlayer p, UiState s, string act, int i)
        {
            var r = data.Reports[i]; ulong uid; ulong.TryParse(r.TargetId, out uid); var bp = BasePlayer.FindByID(uid);
            s.Modal = null;
            switch (act)
            {
                case "view": s.Page = "players"; s.Sub = "ALL"; s.Search = r.Target; s.Filters.Clear(); break;
                case "spectate": if (bp != null) { p.SendConsoleCommand("spectate", r.TargetId); Act(p, "SPECTATE", "Spectating " + r.Target, "", r.Target); } break;
                case "tp": if (bp != null) { p.Teleport(bp.transform.position); Act(p, "TELEPORT", "Teleported to " + r.Target, "", r.Target); } break;
                case "warn": if (bp != null) { Msg(bp, Cm("<color=#e8a92b>Warning from staff:</color> please follow the server rules.")); ShowTip(bp, "Warning from staff"); }
                    History(r.TargetId, r.Target, "WARNED", (r.Reason ?? "other").ToLower() + " report from " + r.Reporter, p); break;
                case "close": r.Status = r.Status == "OPEN" ? "CLOSED" : "OPEN"; Act(p, "REPORT", r.Status == "CLOSED" ? "Report closed" : "Report reopened", r.Target); break;
                case "ban": if (Confirm(p, $"Ban {r.Target} and close this report?", "sm rep ban_yes " + i)) return; goto case "ban_yes";
                case "ban_yes": ServerUsers.Set(uid, ServerUsers.UserGroup.Banned, r.Target, "Banned from a report"); ServerUsers.Save();
                    History(r.TargetId, r.Target, "BANNED", "From a " + (r.Reason ?? "other").ToLower() + " report", p); if (bp != null) bp.Kick("Banned"); r.Status = "CLOSED"; break;
            }
            SaveData();
        }

        private void GiveSelf(BasePlayer p, UiState s, string shortname)
        {
            var def = ItemManager.FindItemDefinition(shortname); if (def == null) return;
            int amt; if (!s.Amount.TryGetValue(shortname, out amt)) amt = CatAmount[CatOf(def)];
            var item = ItemManager.CreateByItemID(def.itemid, amt);
            if (item == null) return;
            p.GiveItem(item, BaseEntity.GiveItemReason.PickedUp);
            Dictionary<string, double> recent; if (!data.Recent.TryGetValue(p.UserIDString, out recent)) data.Recent[p.UserIDString] = recent = new Dictionary<string, double>();
            recent[shortname] = Now;
            Act(p, "GIVE", $"Gave {amt} x {def.displayName.english} to you");
        }

        #endregion

        #region Hooks

        // the rest of a long list, a packet of 100 rows at a time, so the menu opens straight away and nothing is cut off
        private void SendPendingRows(BasePlayer p, UiState s)
        {
            if (s.PendingRows.Count == 0) return;
            var chunks = s.PendingRows.ToList(); s.PendingRows.Clear();
            var gen = s.PendingGen;
            for (var i = 0; i < chunks.Count; i++)
            {
                var c = chunks[i];
                timer.Once(0.05f * (i + 1), () =>
                {
                    if (p == null || !p.IsConnected || s.PendingGen != gen) return;   // a newer redraw replaced this list
                    var u = new Ui(); c(u); CuiHelper.AddUi(p, u.Json());
                });
            }
        }

        private void Init()
        {
            permission.RegisterPermission(PermUse, this);
        }

        // The staff group is called "mod". An old "moderator" group is copied over (permissions, players, parent) and then removed.
        private void MoveModeratorToMod()
        {
            if (!permission.GroupExists("moderator")) return;   // only default and admin to start with: "mod" is made when someone is first made a mod
            if (!permission.GroupExists("mod")) permission.CreateGroup("mod", "Mod", 0);
            foreach (var perm in permission.GetGroupPermissions("moderator", false)) permission.GrantGroupPermission("mod", perm, null);
            foreach (var u in permission.GetUsersInGroup("moderator"))
            {
                var id = u.Split(' ')[0];   // entries look like "76561198000000000 (Name)"
                permission.AddUserGroup(id, "mod");
            }
            var parent = permission.GetGroupParent("moderator");
            if (!string.IsNullOrEmpty(parent) && parent != "moderator") permission.SetGroupParent("mod", parent);
            permission.RemoveGroup("moderator");
            Puts("Moved the moderator group to mod.");
        }

        private void OnServerInitialized()
        {
            LoadCfg(); LoadData(); StoreImages(); Ui.Tr = Translate;
            ApplyDayNight(); timer.Every(5f, ApplyDayNight);   // re-checked every 5 s so the speed switches at sunrise and sunset
            MoveModeratorToMod();
            // NEW items: anything not in the list saved last time
            var now = ItemManager.itemList.Select(d => d.shortname).ToList();
            if (data.KnownItems.Count > 0) { var fresh = now.Except(data.KnownItems).ToList(); if (fresh.Count > 0) data.NewItems = fresh; }
            data.KnownItems = now;
            foreach (var c in Convars) if (!data.ConvarOriginal.ContainsKey(c[0])) data.ConvarOriginal[c[0]] = ConvarValue(c[0]);
            ApplyStacks();
            if (data.PermSnapshot == null) data.PermSnapshot = new Dictionary<string, List<string>>();
            if (data.PermSnapshot.Count == 0) foreach (var g in permission.GetGroups()) data.PermSnapshot[g.ToLower()] = permission.GetGroupPermissions(g, false).ToList();   // first run: what RESET ALL goes back to
            foreach (var bp in BasePlayer.activePlayerList) { Rec(bp.UserIDString, bp.displayName).LastSeen = Now; lastMove[bp.userID] = Now; }
            foreach (var bp in BasePlayer.activePlayerList) ShowLauncher(bp);
            SaveData();
            timer.Every(60f, () =>
            {
                foreach (var bp in BasePlayer.activePlayerList)
                {
                    Vector3 last; var pos = bp.transform.position;
                    if (!lastPos.TryGetValue(bp.userID, out last) || Vector3.Distance(last, pos) > 0.5f) lastMove[bp.userID] = Now;
                    lastPos[bp.userID] = pos;
                }
            });
            timer.Every(5f, () =>
            {
                if (!CB("auto_refresh")) return;
                foreach (var bp in BasePlayer.activePlayerList)
                {
                    UiState s; if (states.TryGetValue(bp.userID, out s) && s.Open && s.Page == "home") { buildPage = "home"; Swap(bp, "SM.Stats", ui => StatsLine(ui)); }
                }
            });
        }

        // DAY / NIGHT LENGTH: the sky's clock is sped up or slowed down for each half, like the Time Of Day plugins do
        private float vanillaDayLen = -1; private bool vanillaCurve = true;
        private void ApplyDayNight()
        {
            var sky = TOD_Sky.Instance; if (sky == null || sky.Components == null || sky.Components.Time == null) return;
            var t = sky.Components.Time;
            if (vanillaDayLen < 0) { vanillaDayLen = t.DayLengthInMinutes; vanillaCurve = t.UseTimeCurve; }
            if (data.DayLength <= 0 && data.NightLength <= 0) { t.UseTimeCurve = vanillaCurve; t.DayLengthInMinutes = vanillaDayLen; return; }
            float rise = sky.SunriseTime, set = sky.SunsetTime, h = sky.Cycle.Hour;
            if (set <= rise) return;
            var day = h >= rise && h < set;
            var mins = day ? (data.DayLength > 0 ? data.DayLength : 50f) : (data.NightLength > 0 ? data.NightLength : 10f);   // Rust's own split is about 50 / 10
            var hours = day ? set - rise : 24f - (set - rise);
            t.UseTimeCurve = false;
            t.DayLengthInMinutes = mins * 24f / hours;   // minutes a full 24 h would take at this half's speed
        }

        private void Unload()
        {
            RestoreStacks();
            var sky = TOD_Sky.Instance; if (vanillaDayLen > 0 && sky != null && sky.Components?.Time != null) { sky.Components.Time.DayLengthInMinutes = vanillaDayLen; sky.Components.Time.UseTimeCurve = vanillaCurve; }
            foreach (var bp in BasePlayer.activePlayerList) { CuiHelper.DestroyUi(bp, UiModal); CuiHelper.DestroyUi(bp, UiRoot); CuiHelper.DestroyUi(bp, UiLaunch); }
            SaveData();
        }

        private void OnServerSave() => SaveData();

        private void OnPlayerConnected(BasePlayer bp)
        {
            var rec = Rec(bp.UserIDString, bp.displayName); rec.LastSeen = Now; lastMove[bp.userID] = Now;
            timer.Once(5f, () => ShowLauncher(bp));   // after the HUD has loaded
            if (CB("announce_admin_join") && RoleOf(bp.UserIDString) != null) Server.Broadcast($"{bp.displayName} ({RoleOf(bp.UserIDString).ToLower()}) has joined.");
        }

        private void OnPlayerDisconnected(BasePlayer bp, string reason)
        {
            var rec = Rec(bp.UserIDString, bp.displayName);
            rec.PlaySeconds += Math.Max(0, Now - rec.LastSeen); rec.LastSeen = Now;
            godmode.Remove(bp.userID);
        }

        private object OnPlayerChat(BasePlayer bp, string message, ConVar.Chat.ChatChannel channel)
        {
            PlayerRec rec;
            if (bp != null && data.Players.TryGetValue(bp.UserIDString, out rec) && rec.Muted) { Msg(bp, Cm("You are muted.")); return true; }
            return null;
        }

        private void OnPlayerReported(BasePlayer reporter, string targetName, string targetId, string subject, string message, string type)
        {
            data.Reports.Add(new Report { Reporter = reporter?.displayName ?? "?", ReporterId = reporter?.UserIDString, Target = targetName, TargetId = targetId,
                Reason = type, Message = string.IsNullOrEmpty(message) ? subject : message, At = Now });
            if (data.Reports.Count > 200) data.Reports.RemoveAt(0);
            SaveData();
            if (!CB("new_report_alert")) return;
            foreach (var bp in BasePlayer.activePlayerList.Where(Allowed))
            {
                Msg(bp, Cm("New report: {reporter} reported {player} ({reason}).", "reporter", reporter?.displayName, "player", targetName, "reason", type));
                if (CB("alert_sound")) Effect.server.Run("assets/prefabs/locks/keypad/effects/lock.code.lock.prefab", bp.transform.position);
            }
            var hook = CS("discord_webhook");
            if (!string.IsNullOrEmpty(hook) && hook.StartsWith("https://"))
                webrequest.Enqueue(hook, JsonConvert.SerializeObject(new { content = $"**Report:** {reporter?.displayName} reported {targetName} ({type}): {message}" }),
                    (code, resp) => { }, this, Oxide.Core.Libraries.RequestMethod.POST, new Dictionary<string, string> { ["Content-Type"] = "application/json" });
        }

        #endregion

        #region SERVER > LOOT and SERVER > RESOURCES

        // ---- data (saved with the rest of Server Manager's data) ----
        private class LootEntry { public string Short; public int Chance, Min, Max; public bool On = true; }   // On = false: kept (with its numbers) but never spawns
        private class LootTable { public bool Custom; public List<LootEntry> Items = new List<LootEntry>(); }

        // container label -> Rust prefab short names
        private static readonly string[][] LootKinds =
        {
            new[] { "WOODEN CRATE", "crate_normal_2" },
            new[] { "MILITARY CRATE", "crate_normal" },
            new[] { "ELITE CRATE", "crate_elite" },
            new[] { "TOOL CRATE", "crate_tools" },
            new[] { "FOOD BOX", "foodbox", "crate_normal_2_food" },
            new[] { "BARREL", "loot_barrel_1", "loot_barrel_2", "loot-barrel-1", "loot-barrel-2" },
            new[] { "OIL BARREL", "oil_barrel" },
            new[] { "AIRDROP", "supply_drop" },
            new[] { "HELI CRATE", "heli_crate" },
            new[] { "BRADLEY CRATE", "bradley_crate" },
            new[] { "LOCKED CRATE", "codelockedhackablecrate", "codelockedhackablecrate_oilrig" },
        };
        private static readonly int[] LootChances = { 1, 2, 3, 4, 5, 6, 8, 10, 12, 15, 18, 20, 25, 30, 40, 50, 60, 75, 90, 100 };
        private static readonly int[] LootAmounts = { 1, 2, 3, 4, 5, 8, 10, 15, 20, 25, 30, 40, 50, 60, 80, 100, 120, 150, 200, 250, 500, 1000 };
        private static readonly float[] GatherMults = { 0.25f, 0.5f, 1f, 1.5f, 2f, 3f, 4f, 5f, 10f, 20f, 50f, 100f };

        // RESOURCES rows: category, source, item short name, item name
        private static readonly string[][] ResRows =
        {
            new[] { "GATHERING", "Trees", "wood", "Wood" }, new[] { "GATHERING", "Stone Nodes", "stones", "Stones" }, new[] { "GATHERING", "Metal Nodes", "metal.ore", "Metal Ore" },
            new[] { "GATHERING", "Metal Nodes (HQM)", "hq.metal.ore", "High Quality Metal Ore" }, new[] { "GATHERING", "Sulfur Nodes", "sulfur.ore", "Sulfur Ore" },
            new[] { "PICKUPS", "Hemp", "cloth", "Cloth" }, new[] { "PICKUPS", "Wood Piles", "wood", "Wood" }, new[] { "PICKUPS", "Stone Pickups", "stones", "Stones" },
            new[] { "PICKUPS", "Metal Pickups", "metal.ore", "Metal Ore" }, new[] { "PICKUPS", "Sulfur Pickups", "sulfur.ore", "Sulfur Ore" },
            new[] { "PICKUPS", "Corn", "corn", "Corn" }, new[] { "PICKUPS", "Pumpkins", "pumpkin", "Pumpkin" },
            new[] { "ANIMALS", "Animals", "leather", "Leather" }, new[] { "ANIMALS", "Animals", "fat.animal", "Animal Fat" }, new[] { "ANIMALS", "Animals", "bone.fragments", "Bone Fragments" },
            new[] { "QUARRIES", "Stone Quarry", "stones", "Stones" }, new[] { "QUARRIES", "Sulfur Quarry", "sulfur.ore", "Sulfur Ore" },
            new[] { "QUARRIES", "HQM Quarry", "hq.metal.ore", "High Quality Metal Ore" }, new[] { "QUARRIES", "Pump Jack", "crude.oil", "Crude Oil" },
            new[] { "EXCAVATOR", "Excavator", "stones", "Stones" }, new[] { "EXCAVATOR", "Excavator", "sulfur.ore", "Sulfur Ore" },
            new[] { "EXCAVATOR", "Excavator", "metal.ore", "Metal Ore" }, new[] { "EXCAVATOR", "Excavator", "hq.metal.ore", "High Quality Metal Ore" },
        };
        private static readonly string[] ResCats = { "GATHERING", "PICKUPS", "ANIMALS", "QUARRIES", "EXCAVATOR" };

        private static string LootLabelOf(string prefab)
        {
            foreach (var k in LootKinds) for (var i = 1; i < k.Length; i++) if (k[i] == prefab) return k[0];
            return null;
        }
        private float GatherMult(string source, string shortname)
        {
            float m; return data.Gather != null && data.Gather.TryGetValue(source + "|" + shortname, out m) ? m : 1f;
        }
        private static string MultText(float m) => "x" + m.ToString("0.##", CultureInfo.InvariantCulture);

        // ---- Rust's own loot, read from the container prefab (so a custom table starts from what Rust would give) ----
        private readonly Dictionary<string, List<LootEntry>> vanillaLoot = new Dictionary<string, List<LootEntry>>();
        private static object GetF(object o, string name)
        {
            if (o == null) return null;
            for (var t = o.GetType(); t != null; t = t.BaseType)
            {
                var f = t.GetField(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly);
                if (f != null) return f.GetValue(o);
            }
            return null;
        }
        private static float GetNum(object o, string name, float def) { var v = GetF(o, name); try { return v == null ? def : Convert.ToSingle(v); } catch { return def; } }

        // chance a single draw from this spawn gives each item, and its amount range
        private static void WalkSpawn(object spawn, double p, Dictionary<string, double[]> acc, int depth)
        {
            if (spawn == null || depth > 12 || p <= 0) return;
            var sub = GetF(spawn, "subSpawn") as Array;
            if (sub != null && sub.Length > 0)
            {
                double total = 0; foreach (var e in sub) total += Math.Max(0, GetNum(e, "weight", 0));
                if (total <= 0) return;
                foreach (var e in sub) WalkSpawn(GetF(e, "category"), p * Math.Max(0, GetNum(e, "weight", 0)) / total, acc, depth + 1);
                return;
            }
            var items = GetF(spawn, "items") as Array; if (items == null) return;
            foreach (var ia in items)
            {
                var def = GetF(ia, "itemDef") as ItemDefinition; if (def == null) continue;
                float amt = GetNum(ia, "amount", 1), max = GetNum(ia, "maxAmount", 0); if (max < amt) max = amt;
                var bp = GetF(def, "spawnAsBlueprint") is bool && (bool)GetF(def, "spawnAsBlueprint");   // Rust drops these as a blueprint, not the item
                var key = bp ? "blueprintbase" : def.shortname; if (bp) { amt = 1; max = 1; }
                double[] v; if (!acc.TryGetValue(key, out v)) acc[key] = v = new double[] { 0, amt, max };
                v[0] += p; v[1] = Math.Min(v[1], amt); v[2] = Math.Max(v[2], max);
            }
        }
        private List<LootEntry> VanillaLoot(string label)
        {
            List<LootEntry> list; if (vanillaLoot.TryGetValue(label, out list)) return list;
            list = new List<LootEntry>(); vanillaLoot[label] = list;
            try
            {
                var kind = LootKinds.FirstOrDefault(k => k[0] == label); if (kind == null) return list;
                LootContainer lc = null;
                for (var i = 1; i < kind.Length && lc == null; i++)
                {
                    var path = GameManifest.Current.entities.FirstOrDefault(x => x.EndsWith("/" + kind[i] + ".prefab", StringComparison.OrdinalIgnoreCase));
                    var go = path == null ? null : GameManager.server.FindPrefab(path);
                    if (go != null) lc = go.GetComponent<LootContainer>();
                }
                if (lc == null) return list;
                var chance = new Dictionary<string, double>(); var range = new Dictionary<string, double[]>();
                Action<object, double, int> add = (spawn, p, draws) =>
                {
                    var acc = new Dictionary<string, double[]>(); WalkSpawn(spawn, 1, acc, 0);
                    foreach (var kv in acc)
                    {
                        var c = 1 - Math.Pow(1 - Math.Min(1, kv.Value[0] * p), Math.Max(1, draws));
                        double prev; chance[kv.Key] = chance.TryGetValue(kv.Key, out prev) ? 1 - (1 - prev) * (1 - c) : c;
                        double[] r; if (!range.TryGetValue(kv.Key, out r)) range[kv.Key] = new[] { kv.Value[1], kv.Value[2] }; else { r[0] = Math.Min(r[0], kv.Value[1]); r[1] = Math.Max(r[1], kv.Value[2]); }
                    }
                };
                add(GetF(lc, "lootDefinition"), 1, (int)GetNum(lc, "maxDefinitionsToSpawn", 1));
                var slots = GetF(lc, "LootSpawnSlots") as Array;
                if (slots != null) foreach (var sl in slots) add(GetF(sl, "definition"), GetNum(sl, "probability", 1), (int)GetNum(sl, "numberToSpawn", 1));
                var scrap = (int)GetNum(lc, "scrapAmount", 0);
                if (scrap > 0) { chance["scrap"] = 1; range["scrap"] = new double[] { scrap, scrap }; }
                foreach (var kv in chance.OrderByDescending(x => x.Value))
                {
                    var r = range[kv.Key];
                    list.Add(new LootEntry { Short = kv.Key, Chance = Mathf.Clamp(Mathf.RoundToInt((float)kv.Value * 100), 1, 100), Min = Math.Max(1, (int)Math.Round(r[0])), Max = Math.Max(1, (int)Math.Round(r[1])) });
                }
            }
            catch (Exception ex) { PrintWarning("Couldn't read Rust's loot for " + label + ": " + ex.Message); }
            return list;
        }
        // the table shown for a container: your saved one, or Rust's own
        private List<LootEntry> LootRows(string label)
        {
            LootTable t; if (data.Loot != null && data.Loot.TryGetValue(label, out t) && t.Items != null && (t.Custom || t.Items.Count > 0)) return t.Items;
            return VanillaLoot(label);
        }
        private bool LootCustom(string label) { LootTable t; return data.Loot != null && data.Loot.TryGetValue(label, out t) && t.Custom; }
        // editing a container starts its own table (from Rust's) and switches it to custom loot
        private LootTable EditTable(string label)
        {
            if (data.Loot == null) data.Loot = new Dictionary<string, LootTable>();
            LootTable t; if (!data.Loot.TryGetValue(label, out t) || t.Items == null || (!t.Custom && t.Items.Count == 0))
                data.Loot[label] = t = new LootTable { Items = VanillaLoot(label).Select(e => new LootEntry { Short = e.Short, Chance = e.Chance, Min = e.Min, Max = e.Max }).ToList() };
            t.Custom = true;
            return t;
        }

        // ---- list specs ----
        private ListSpec SpecLoot(UiState s, List<string[]> subs)
        {   // like the Welcome Menu shop editor: every item, ENABLED ones spawn in the selected container, DISABLED ones don't
            if (string.IsNullOrEmpty(s.Cat) || !LootKinds.Any(k => k[0] == s.Cat)) s.Cat = LootKinds[0][0];
            var spec = new ListSpec { Page = "server", Kind = "loot", Yellow = "REFILL CRATES", YellowCmd = "sm loot refill", FilterTitle = "CONTAINER",
                Columns = new[] { "ITEM", "CATEGORY", "CHANCE", "MIN", "MAX", "STATUS" }, Empty = "No items match." };
            spec.Sorts.AddRange(new[] { "ENABLED", "NAME", "CHANCE" });
            spec.Subs = subs; spec.Cats.AddRange(LootKinds.Select(k => k[0]));
            var ci = Array.FindIndex(LootKinds, k => k[0] == s.Cat);
            var table = LootRows(s.Cat).GroupBy(e => e.Short).ToDictionary(g => g.Key, g => g.First());
            var defs = new List<ItemDefinition>(); var bpDef = ItemManager.FindItemDefinition("blueprintbase"); if (bpDef != null) defs.Add(bpDef);
            defs.AddRange(ItemManager.itemList.Where(d => d != null && d.shortname != "blueprintbase"));
            foreach (var def in defs)
            {
                LootEntry e; table.TryGetValue(def.shortname, out e);
                var on = e != null && e.On; int ch = e?.Chance ?? 10, mn = e?.Min ?? 1, mx = e?.Max ?? 1;
                var bp = def.shortname == "blueprintbase"; var nm = bp ? "Blueprint (random)" : def.displayName.english;
                var r = new Row { Id = ci + ":" + def.shortname, Name = nm, Sid = def.shortname, Short = def.shortname, ItemId = def.itemid,
                    Status = bp ? "BLUEPRINT" : def.category.ToString().ToUpper(), C3 = ch + "%", C4 = mn + "-" + mx, Hi = !on };
                r.Subs.Add("LOOT"); var n = nm.ToLower();
                r.Sort["ENABLED"] = (on ? "0" : "1") + (1000 - ch).ToString("0000") + n; r.Sort["NAME"] = n; r.Sort["CHANCE"] = (1000 - (on ? ch : 0)).ToString("0000") + n;
                spec.Rows.Add(r);
            }
            spec.Options.Add(new[] { "CUSTOM LOOT", "0" }); spec.Options.Add(new[] { "ENABLED ONLY", "0" }); spec.Options.Add(new[] { "SHOW SHORTNAMES", "1" });
            return spec;
        }
        private ListSpec SpecResources(UiState s, List<string[]> subs)
        {
            var spec = new ListSpec { Page = "server", Kind = "resources", Yellow = "SET ALL", YellowCmd = "sm gath setall", FilterTitle = "SOURCE",
                Columns = new[] { "SOURCE", "GIVES", "TYPE", "MULTIPLIER" } };
            spec.Sorts.AddRange(new[] { "SOURCE", "NAME", "MULTIPLIER" });
            spec.Subs = subs; spec.Cats.AddRange(ResCats);
            for (var i = 0; i < ResRows.Length; i++)
            {
                var q = ResRows[i]; var def = ItemManager.FindItemDefinition(q[2]); var m = GatherMult(q[1], q[2]);
                var r = new Row { Id = i.ToString(), Name = q[1], Sid = q[2], Short = q[2], ItemId = def == null ? 0 : def.itemid, Status = q[0], C3 = MultText(m), C4 = q[3] };
                r.Subs.Add("RESOURCES"); r.Sort["SOURCE"] = q[0] + q[1].ToLower(); r.Sort["NAME"] = q[1].ToLower(); r.Sort["MULTIPLIER"] = -m;
                spec.Rows.Add(r);
            }
            spec.Options.Add(new[] { "SHOW SHORTNAMES", "1" }); spec.Options.Add(new[] { "INCLUDE BONUS HITS", "1" }); spec.Options.Add(new[] { "CHANGED ONLY", "0" });
            return spec;
        }
        // options that are server settings (or per container), not just how the list looks
        private bool KindOpt(UiState s, ListSpec spec, string o)
        {
            if (o == "CUSTOM LOOT") return !string.IsNullOrEmpty(s.Cat) && LootCustom(s.Cat);
            if (o == "REFILL ON SAVE") return data.LootRefill;
            if (o == "INCLUDE BONUS HITS") return data.GatherBonus;
            var d = spec.Options.FirstOrDefault(x => x[0] == o); return Opt(s, spec.Page, o, d != null && d[1] == "1");
        }

        // ---- drawing ----
        private void KindSidebar(Ui ui, UiState s, ListSpec spec, string P)
        {
            var srt = FlatBtn(ui, P, SORTBOX, Ui.R(64, 170, 360, 220), "", 16, TEXT, "sm sort");
            ui.Text(srt, "SORT BY", 16, Ui.L(18, 0, 150, 50, 296, 50));
            ui.Text(srt, spec.Sorts[Math.Min(s.Sort, spec.Sorts.Count - 1)], 12, Ui.L(150, 0, 282, 50, 296, 50), "MiddleRight", MUTED);
            ui.Text(P, spec.FilterTitle, 17, Ui.R(64, 238, 300, 264));
            float y = 274;
            var loot0 = spec.Kind == "loot"; float rh = spec.Kind == "stacks" ? 32 : 40, step = spec.Kind == "stacks" ? 34 : 42;
            foreach (var c in (loot0 ? new string[0] : new[] { "ALL" }).Concat(spec.Cats))
            {
                var on = c == "ALL" ? string.IsNullOrEmpty(s.Cat) : s.Cat == c;
                var cnt = loot0 ? LootRows(c).Count(e => e.On) : c == "ALL" ? spec.Rows.Count : spec.Rows.Count(r => r.Status == c);
                var b = FlatBtn(ui, P, on ? GREEN : SIDEROW, Ui.R(64, y, 360, y + rh), "", 15, TEXT, "sm cat " + Arg(c));
                ui.Text(b, c + (spec.Kind == "loot" && c != "ALL" && LootCustom(c) ? "  •" : ""), 15, Ui.L(18, 0, 220, rh, 296, rh), "MiddleLeft", on ? BRIGHT : TEXT);
                var chip = ui.Panel(b, on ? "0 0 0 0.25" : "0 0 0 0", Ui.L(236, (rh - 22) / 2, 282, (rh + 22) / 2, 296, rh));
                ui.Text(chip, cnt.ToString(), 12, Ui.Full, "MiddleCenter", on ? GREENTX : MUTED);
                y += step;
            }
            var oy = y + 14;
            ui.Text(P, "OPTIONS", 17, Ui.R(64, oy, 300, oy + 26));
            for (var i = 0; i < spec.Options.Count; i++)
            {
                var yy = oy + 36 + i * 40; var o = spec.Options[i]; var on = KindOpt(s, spec, o[0]);
                var cb = ui.Button(P, on ? GREEN : CHK, Ui.R(64, yy, 96, yy + 32), "", 12, TEXT, "sm opt " + Arg(o[0]));
                if (on && Img("tick") != "") ui.Png(cb, Img("tick"), Ui.L(4, 4, 28, 28, 32, 32));
                ui.Text(P, o[0], 15, Ui.R(106, yy, 360, yy + 32));
            }
            var loot = spec.Kind == "loot";
            ui.Button(P, GREY, Ui.R(64, 948, 236, 992), loot ? "VANILLA" : "DEFAULTS", 17, TEXT, loot ? "sm loot vanilla" : spec.Kind == "stacks" ? "sm stk defaults" : "sm gath defaults");
            ui.Button(P, GREY, Ui.R(240, 948, 360, 992), "REFRESH", 17, TEXT, "sm refresh");
        }

        private void KindPicker(Ui ui, string row, string id, string field, float x1, float x2, string value, string cmd, string valueColor = null)
        {
            var w = x2 - x1;
            var ap = ui.Panel(row, BOX, Ui.L(x1, 15, x2, 55, 1416, 70), "SM.Pk." + field + "." + id);
            var bl = ui.Button(ap, BTN, Ui.L(0, 0, 40, 40, w, 40), "", 18, TEXT, cmd + " " + id + " " + field + " -1"); if (Img("arr_l") != "") ui.Png(bl, Img("arr_l"), Ui.L(10, 10, 30, 30, 40, 40));
            var br = ui.Button(ap, BTN, Ui.L(w - 40, 0, w, 40, w, 40), "", 18, TEXT, cmd + " " + id + " " + field + " 1"); if (Img("arr_r") != "") ui.Png(br, Img("arr_r"), Ui.L(10, 10, 30, 30, 40, 40));
            ui.Text(ap, value, 16, Ui.L(40, 0, w - 40, 40, w, 40), "MiddleCenter", valueColor ?? BRIGHT);
        }
        private void KindRow(Ui ui, ListSpec spec, Row r, string rr, bool showSid)
        {
            if (spec.Kind == "loot" && r.Hi)
            {   // disabled (like the shop editor): the category sits under a red layer; the photo, name and DISABLED button stay on top
                var b0 = ui.Panel(rr, BTN, Ui.L(580, 26, 700, 44, 1416, 70)); ui.Text(b0, r.Status, 11, Ui.Full, "MiddleCenter", PILLTX);
                ui.Panel(rr, "0.43 0.13 0.09 0.70", Ui.Full);
            }
            ui.ItemIcon(rr, r.ItemId, Ui.L(20, 9, 72, 61, 1416, 70));
            ui.Text(rr, r.Name, 21, Ui.L(84, 6, 600, 38, 1416, 70), "MiddleLeft", BRIGHT);
            if (showSid) ui.Text(rr, r.Sid, 13, Ui.L(88, 40, 600, 62, 1416, 70), "MiddleLeft", MUTED);
            if (spec.Kind == "stacks")
            {
                var bs = ui.Panel(rr, BTN, Ui.L(580, 26, 700, 44, 1416, 70)); ui.Text(bs, r.Status, 11, Ui.Full, "MiddleCenter", PILLTX);
                ui.Text(rr, StackText(r.C4), 17, Ui.L(730, 0, 870, 70, 1416, 70), "MiddleCenter", MUTED);
                StackPickers(ui, rr, r.Id, int.Parse(r.C3), int.Parse(r.C4));
            }
            else if (spec.Kind == "loot")
            {
                if (!r.Hi) { var badge = ui.Panel(rr, BTN, Ui.L(580, 26, 700, 44, 1416, 70)); ui.Text(badge, r.Status, 11, Ui.Full, "MiddleCenter", PILLTX); }
                var mm = r.C4.Split('-');
                if (!r.Hi) LootPickers(ui, rr, r.Id, r.C3, mm[0], mm[1]);   // disabled: red row, no pickers (like the shop editor)
                ui.Button(rr, r.Hi ? "0.70 0.23 0.15 0.95" : GREEN, Ui.L(1260, 15, 1400, 55, 1416, 70), r.Hi ? "DISABLED" : "ENABLED", 17, BRIGHT, "sm loot on " + r.Id);
            }
            else
            {
                ui.Text(rr, r.C4, 17, Ui.L(640, 0, 980, 70, 1416, 70), "MiddleLeft", TEXT);
                var badge = ui.Panel(rr, BTN, Ui.L(1000, 26, 1140, 44, 1416, 70)); ui.Text(badge, r.Status, 11, Ui.Full, "MiddleCenter", PILLTX);
                KindPicker(ui, rr, r.Id, "mult", 1190, 1350, r.C3, "sm gath pk", r.C3 == "x1" ? BRIGHT : GREENTX);
            }
        }
        private void LootPickers(Ui ui, string rr, string id, string chance, string min, string max)
        {
            KindPicker(ui, rr, id, "chance", 740, 900, chance, "sm loot pk");
            KindPicker(ui, rr, id, "min", 920, 1060, min, "sm loot pk");
            KindPicker(ui, rr, id, "max", 1080, 1220, max, "sm loot pk");
        }

        // ---- commands: sm loot <act> ..., sm gath <act> ... ----
        private static int Step(int[] list, int v, int d)
        {
            var j = Array.IndexOf(list, v); if (j < 0) { j = Array.FindIndex(list, x => x >= v); if (j < 0) j = list.Length - 1; else if (d > 0) j--; }
            return list[Mathf.Clamp(j + d, 0, list.Length - 1)];
        }
        // returns true when only the changed picker was swapped (nothing else to redraw)
        private bool LootAction(BasePlayer p, UiState s, string[] a)
        {
            var act = a.Length > 1 ? a[1] : "";
            switch (act)
            {
                case "pk":
                    {   // sm loot pk <ci:short> <field> <dir>
                        var id = a[2]; var ci = int.Parse(id.Split(':')[0]); var sn = id.Substring(id.IndexOf(':') + 1); var label = LootKinds[ci][0];
                        var t = EditTable(label); var e = t.Items.FirstOrDefault(x => x.Short == sn); if (e == null) return false;
                        var d = int.Parse(a[4]);
                        if (a[3] == "chance") e.Chance = Step(LootChances, e.Chance, d);
                        else if (a[3] == "min") { e.Min = Step(LootAmounts, e.Min, d); if (e.Min > e.Max) e.Max = e.Min; }
                        else { e.Max = Step(LootAmounts, e.Max, d); if (e.Max < e.Min) e.Min = e.Max; }
                        LootChanged(label);
                        var row = "SM.Row." + id; string c3 = e.Chance + "%", mn = e.Min.ToString(), mx = e.Max.ToString();   // only the pickers redraw (the row keeps its place until the list is redrawn)
                        Swap(p, "SM.Pk.chance." + id, ui => KindPicker(ui, row, id, "chance", 740, 900, c3, "sm loot pk"));
                        Swap(p, "SM.Pk.min." + id, ui => KindPicker(ui, row, id, "min", 920, 1060, mn, "sm loot pk"));
                        Swap(p, "SM.Pk.max." + id, ui => KindPicker(ui, row, id, "max", 1080, 1220, mx, "sm loot pk"));
                        return true;
                    }
                case "on":
                    {   // sm loot on <ci:short>: ENABLED <-> DISABLED (a new item starts at 10%, 1 to 1)
                        var id = a[2]; var ci = int.Parse(id.Split(':')[0]); var sn = id.Substring(id.IndexOf(':') + 1); var label = LootKinds[ci][0];
                        var t = EditTable(label); var e = t.Items.FirstOrDefault(x => x.Short == sn);
                        if (e == null) t.Items.Add(e = new LootEntry { Short = sn, Chance = 10, Min = 1, Max = 1, On = true }); else e.On = !e.On;
                        LootChanged(label);
                        var def = ItemManager.FindItemDefinition(sn); var nm = sn == "blueprintbase" ? "Blueprints" : def == null ? sn : def.displayName.english;
                        Msg(p, Cm(e.On ? "{item} enabled: it can spawn in the {box}." : "{item} disabled: it won't spawn in the {box}.", "item", nm, "box", label.ToLower()));
                        return false;
                    }
                case "refill":
                    if (string.IsNullOrEmpty(s.Cat)) return true;
                    lootRefillDue.Add(s.Cat); var n = RefillDue();
                    Msg(p, Cm("Refilling {count} {box} on the map.", "count", n.ToString(), "box", s.Cat.ToLower()));
                    return true;
                case "vanilla":
                    {
                        var q = "Put the " + s.Cat.ToLower() + " back to Rust's own loot? Your changes to it are lost.";
                        if (Confirm(p, q, "sm loot vanilla_yes")) return true;
                        goto case "vanilla_yes";
                    }
                case "vanilla_yes":
                    s.Modal = null;
                    if (data.Loot == null) data.Loot = new Dictionary<string, LootTable>();
                    foreach (var k in LootKinds.Select(x => x[0]).Where(x => string.IsNullOrEmpty(s.Cat) || x == s.Cat).ToList()) { if (data.Loot.Remove(k)) LootChanged(k); }
                    Act(p, "SETTING", string.IsNullOrEmpty(s.Cat) ? "All loot back to vanilla" : s.Cat.ToLower() + " loot back to vanilla");
                    return false;
            }
            return false;
        }
        private bool GatherAction(BasePlayer p, UiState s, string[] a)
        {
            if (data.Gather == null) data.Gather = new Dictionary<string, float>();
            switch (a.Length > 1 ? a[1] : "")
            {
                case "pk":
                    {   // sm gath pk <row> mult <dir>
                        var i = int.Parse(a[2]); var q = ResRows[i]; var key = q[1] + "|" + q[2];
                        var m = GatherMult(q[1], q[2]); var j = Array.IndexOf(GatherMults, m); if (j < 0) j = Array.IndexOf(GatherMults, 1f);
                        m = GatherMults[Mathf.Clamp(j + int.Parse(a[4]), 0, GatherMults.Length - 1)];
                        if (Math.Abs(m - 1f) < 0.001f) data.Gather.Remove(key); else data.Gather[key] = m;
                        SaveData();
                        if (s.Sort == 2 || KindOpt(s, SpecResources(s, new List<string[]>()), "CHANGED ONLY")) return false;
                        var id = a[2]; var txt = MultText(m);
                        Swap(p, "SM.Pk.mult." + id, ui => KindPicker(ui, "SM.Row." + id, id, "mult", 1190, 1350, txt, "sm gath pk", txt == "x1" ? BRIGHT : GREENTX));
                        return true;
                    }
                case "setall":
                    Pop(p, new Modal { Kicker = "RESOURCES", Title = "Set all multipliers", Sub = "Sets every resource in the list (or the selected source) to the same multiplier.",
                        CycleLabels = { "MULTIPLIER" }, CycleValues = { GatherMults.Select(MultText).ToList() }, CycleIndex = { Array.IndexOf(GatherMults, 2f) },
                        Actions = { new[] { "Set all", "primary", "sm gath setall_yes" } } });
                    return true;
                case "setall_yes":
                    {
                        if (s.Modal == null) return false;
                        var m = GatherMults[s.Modal.CycleIndex[0]]; s.Modal = null;
                        foreach (var q in ResRows.Where(q => string.IsNullOrEmpty(s.Cat) || q[0] == s.Cat))
                        { if (Math.Abs(m - 1f) < 0.001f) data.Gather.Remove(q[1] + "|" + q[2]); else data.Gather[q[1] + "|" + q[2]] = m; }
                        SaveData(); Act(p, "SETTING", (string.IsNullOrEmpty(s.Cat) ? "All resources" : s.Cat.ToLower()) + " set to " + MultText(m));
                        return false;
                    }
                case "defaults":
                    if (Confirm(p, "Put every resource back to x1 (Rust's normal amounts)?", "sm gath defaults_yes")) return true;
                    goto case "defaults_yes";
                case "defaults_yes":
                    s.Modal = null; data.Gather.Clear(); SaveData(); Act(p, "SETTING", "All resources back to x1"); return false;
            }
            return false;
        }

        // ---- applying the loot ----
        private readonly HashSet<string> lootRefillDue = new HashSet<string>();
        private void LootChanged(string label)
        {
            SaveData();   // new crates use it straight away; REFILL CRATES refills the ones already on the map
        }
        private int RefillDue()
        {
            var labels = new HashSet<string>(lootRefillDue); lootRefillDue.Clear();
            var list = BaseNetworkable.serverEntities.OfType<LootContainer>().Where(c => c != null && !c.IsDestroyed && labels.Contains(LootLabelOf(c.ShortPrefabName))).ToList();
            var i = 0;
            timer.Repeat(0.1f, list.Count / 100 + 1, () =>
            {
                for (var n = 0; n < 100 && i < list.Count; n++, i++)
                {
                    var c = list[i]; if (c == null || c.IsDestroyed || c.inventory == null) continue;
                    try { ClearInv(c.inventory); c.SpawnLoot(); } catch { }
                }
            });
            return list.Count;
        }
        private static void ClearInv(ItemContainer inv)
        {
            foreach (var it in inv.itemList.ToList()) { it.RemoveFromContainer(); it.Remove(); }
            ItemManager.DoRemoves();
        }
        // a blueprint of a random item players can research (what Rust's crates drop)
        private List<int> bpTargets;
        private Item RandomBlueprint()
        {
            if (bpTargets == null)
                bpTargets = ItemManager.itemList.Where(d => { var bp = GetF(d, "Blueprint"); return bp != null && GetF(bp, "isResearchable") is bool && (bool)GetF(bp, "isResearchable") && !(GetF(bp, "defaultBlueprint") is bool && (bool)GetF(bp, "defaultBlueprint")); })
                    .Select(d => d.itemid).ToList();
            if (bpTargets.Count == 0) return null;
            var it = ItemManager.CreateByName("blueprintbase", 1); if (it == null) return null;
            var target = bpTargets[UnityEngine.Random.Range(0, bpTargets.Count)];
            var pr = typeof(Item).GetProperty("blueprintTarget"); if (pr != null && pr.CanWrite) pr.SetValue(it, target, null);
            else { var f = typeof(Item).GetField("blueprintTarget"); if (f != null) f.SetValue(it, target); }
            return it;
        }
        private object OnLootSpawn(LootContainer c)
        {
            if (c == null || c.inventory == null) return null;
            var label = LootLabelOf(c.ShortPrefabName); if (label == null) return null;
            LootTable t; if (data.Loot == null || !data.Loot.TryGetValue(label, out t) || !t.Custom || t.Items == null) return null;
            var inv = c.inventory;
            ClearInv(inv);
            var on = t.Items.Where(e => e.On).ToList(); if (on.Count == 0) return true;   // everything disabled: an empty crate
            var picked = on.Where(e => UnityEngine.Random.Range(0, 100) < e.Chance).ToList();
            if (picked.Count == 0) picked.Add(on.OrderByDescending(e => e.Chance).First());   // never an empty crate
            if (inv.capacity < picked.Count) inv.capacity = picked.Count;
            foreach (var e in picked)
            {
                var n = UnityEngine.Random.Range(Math.Max(1, e.Min), Math.Max(1, e.Max) + 1);
                if (e.Short == "blueprintbase") { for (var b = 0; b < n; b++) { var bp = RandomBlueprint(); if (bp != null && !bp.MoveToContainer(inv)) bp.Remove(); } continue; }
                var it = ItemManager.CreateByName(e.Short, n);
                if (it != null && !it.MoveToContainer(inv)) it.Remove();
            }
            return true;
        }

        // ---- applying the resources ----
        private void ScaleItem(Item item, string source)
        {
            if (item == null || item.info == null || source == null) return;
            var m = GatherMult(source, item.info.shortname); if (Math.Abs(m - 1f) < 0.001f) return;
            item.amount = Math.Max(1, Mathf.RoundToInt(item.amount * m));
        }
        private static string DispenserSource(ResourceDispenser d, Item item)
        {
            if (d == null) return null;
            var type = d.gatherType.ToString();
            if (type == "Tree") return "Trees";
            if (type == "Flesh") return "Animals";
            var ent = d.GetComponent<BaseEntity>(); var pf = ent == null ? "" : ent.ShortPrefabName ?? "";
            if (pf.Contains("sulfur")) return "Sulfur Nodes";
            if (pf.Contains("metal")) return item != null && item.info != null && item.info.shortname == "hq.metal.ore" ? "Metal Nodes (HQM)" : "Metal Nodes";
            if (pf.Contains("stone")) return "Stone Nodes";
            return null;
        }
        private void OnDispenserGather(ResourceDispenser d, BaseEntity e, Item item) => ScaleItem(item, DispenserSource(d, item));
        private void OnDispenserBonus(ResourceDispenser d, BasePlayer p, Item item) { if (data.GatherBonus) ScaleItem(item, DispenserSource(d, item)); }
        private readonly HashSet<int> scaledPickups = new HashSet<int>();
        private object OnCollectiblePickup(CollectibleEntity c, BasePlayer p)
        {
            if (c == null || c.itemList == null || data.Gather == null || data.Gather.Count == 0) return null;
            if (!scaledPickups.Add(c.GetInstanceID())) return null;   // a pickup that failed (full inventory) isn't multiplied twice
            var pf = c.ShortPrefabName ?? "";
            var src = pf.Contains("hemp") ? "Hemp" : pf.Contains("corn") ? "Corn" : pf.Contains("pumpkin") ? "Pumpkins" : pf.Contains("sulfur") ? "Sulfur Pickups"
                : pf.Contains("metal") ? "Metal Pickups" : pf.Contains("stone") ? "Stone Pickups" : pf.Contains("wood") ? "Wood Piles" : null;
            if (src == null) return null;
            foreach (var ia in c.itemList) { if (ia == null || ia.itemDef == null) continue; ia.amount = Math.Max(1f, (float)Math.Round(ia.amount * GatherMult(src, ia.itemDef.shortname))); }
            return null;
        }
        private void OnGrowableGathered(GrowableEntity g, Item item, BasePlayer p)
        {
            if (item == null || item.info == null) return;
            var sn = item.info.shortname;
            ScaleItem(item, sn == "cloth" ? "Hemp" : sn == "corn" ? "Corn" : sn == "pumpkin" ? "Pumpkins" : null);
        }
        private void OnQuarryGather(MiningQuarry q, Item item)
        {
            if (item == null || item.info == null) return;
            var sn = item.info.shortname;
            ScaleItem(item, sn == "crude.oil" ? "Pump Jack" : sn == "hq.metal.ore" ? "HQM Quarry" : sn == "sulfur.ore" ? "Sulfur Quarry" : sn == "stones" ? "Stone Quarry" : null);
        }
        private void OnExcavatorGather(ExcavatorArm arm, Item item) => ScaleItem(item, "Excavator");

        // ---- SERVER > STACKS ----
        private readonly Dictionary<string, int> vanillaStacks = new Dictionary<string, int>();
        private static readonly int[] StackSteps = { 1, 2, 3, 4, 5, 6, 8, 10, 12, 15, 16, 20, 24, 25, 30, 32, 40, 50, 64, 75, 80, 100, 128, 150, 200, 250, 256, 300, 400, 500, 512, 600, 750,
            1000, 1500, 2000, 2500, 3000, 4000, 5000, 7500, 10000, 15000, 20000, 25000, 50000, 100000, 250000, 500000, 1000000 };
        private static string StackText(string v) { int n; return int.TryParse(v, out n) ? n.ToString("N0", CultureInfo.GetCultureInfo("en-GB")) : v; }
        private int VanillaStack(ItemDefinition d) { int v; if (!vanillaStacks.TryGetValue(d.shortname, out v)) vanillaStacks[d.shortname] = v = d.stackable; return v; }   // Rust's own size, noted before we first change it
        private void ApplyStacks()
        {   // remember Rust's own sizes once, then set yours
            foreach (var d in ItemManager.itemList) if (d != null && !vanillaStacks.ContainsKey(d.shortname)) vanillaStacks[d.shortname] = d.stackable;
            if (data.Stacks == null) data.Stacks = new Dictionary<string, int>();
            foreach (var d in ItemManager.itemList) { if (d == null) continue; int v; d.stackable = data.Stacks.TryGetValue(d.shortname, out v) && v > 0 ? v : VanillaStack(d); }
        }
        private void RestoreStacks() { foreach (var d in ItemManager.itemList) { int v; if (d != null && vanillaStacks.TryGetValue(d.shortname, out v)) d.stackable = v; } }
        private ListSpec SpecStacks(UiState s, List<string[]> subs)
        {
            var spec = new ListSpec { Page = "server", Kind = "stacks", Yellow = "MULTIPLY", YellowCmd = "sm stk setcat", FilterTitle = "CATEGORY",
                Columns = new[] { "ITEM", "CATEGORY", "DEFAULT", "MULTIPLIER", "STACK SIZE" }, Empty = "No items match." };
            spec.Sorts.AddRange(new[] { "NAME", "STACK SIZE", "CATEGORY" });
            spec.Subs = subs; spec.Cats.AddRange(ItemCats);
            foreach (var d in ItemManager.itemList)
            {
                if (d == null) continue;
                var def = VanillaStack(d); var cur = d.stackable; var cat = CatOf(d);
                var r = new Row { Id = "s:" + d.shortname, Name = d.displayName.english, Sid = d.shortname, Short = d.shortname, ItemId = d.itemid, Status = cat, C3 = cur.ToString(), C4 = def.ToString() };   // "s:" keeps the row name apart from the ITEMS page's
                r.Subs.Add("STACKS"); r.Sort["NAME"] = r.Name.ToLower(); r.Sort["STACK SIZE"] = -cur; r.Sort["CATEGORY"] = cat + r.Name.ToLower();
                spec.Rows.Add(r);
            }
            spec.Options.Add(new[] { "SHOW SHORTNAMES", "1" }); spec.Options.Add(new[] { "CHANGED ONLY", "0" });
            return spec;
        }
        private static readonly float[] StackMults = { 0.5f, 1f, 1.5f, 2f, 3f, 4f, 5f, 10f, 20f, 50f, 100f };
        private static string StackMultText(int cur, int def) => "x" + (def > 0 ? Math.Round((double)cur / def, 2) : 1).ToString(CultureInfo.InvariantCulture);
        // per item: a multiplier of Rust's own size, and the exact stack size
        private void StackPickers(Ui ui, string row, string id, int cur, int def)
        {
            var col = cur == def ? BRIGHT : GREENTX;
            KindPicker(ui, row, id, "smult", 920, 1080, StackMultText(cur, def), "sm stk pk", col);
            KindPicker(ui, row, id, "stack", 1150, 1370, StackText(cur.ToString()), "sm stk pk", col);
        }
        private void SetStack(ItemDefinition d, int v)
        {
            v = Mathf.Clamp(v, 1, 1000000);
            if (v == VanillaStack(d)) data.Stacks.Remove(d.shortname); else data.Stacks[d.shortname] = v;
            d.stackable = v;
        }
        private bool StackAction(BasePlayer p, UiState s, string[] a)
        {
            if (data.Stacks == null) data.Stacks = new Dictionary<string, int>();
            switch (a.Length > 1 ? a[1] : "")
            {
                case "pk":
                    {   // sm stk pk s:<short> stack|smult <dir>
                        var d = ItemManager.FindItemDefinition(a[2].StartsWith("s:") ? a[2].Substring(2) : a[2]); if (d == null) return true;
                        if (a[3] == "smult")
                        {
                            var dv0 = VanillaStack(d);
                            if (dv0 <= 1) { Msg(p, Cm("{item} doesn't stack in Rust, so a multiplier does nothing. Use the stack size arrows.", "item", d.displayName.english)); return true; }
                            var x = (float)d.stackable / dv0; var mi = Array.FindIndex(StackMults, m => m >= x - 0.001f); if (mi < 0) mi = StackMults.Length - 1;
                            else if (Math.Abs(StackMults[mi] - x) > 0.001f && int.Parse(a[4]) > 0) mi--;
                            SetStack(d, Mathf.RoundToInt(dv0 * StackMults[Mathf.Clamp(mi + int.Parse(a[4]), 0, StackMults.Length - 1)])); SaveData();
                            if (s.Sort == 1 || Opt(s, "server", "CHANGED ONLY", false)) return false;
                            var id0 = a[2]; var cur0 = d.stackable;
                            Swap(p, "SM.Pk.smult." + id0, ui => KindPicker(ui, "SM.Row." + id0, id0, "smult", 920, 1080, StackMultText(cur0, dv0), "sm stk pk", cur0 == dv0 ? BRIGHT : GREENTX));
                            Swap(p, "SM.Pk.stack." + id0, ui => KindPicker(ui, "SM.Row." + id0, id0, "stack", 1150, 1370, StackText(cur0.ToString()), "sm stk pk", cur0 == dv0 ? BRIGHT : GREENTX));
                            return true;
                        }
                        var steps = StackSteps.Contains(VanillaStack(d)) ? StackSteps : StackSteps.Concat(new[] { VanillaStack(d) }).OrderBy(x => x).ToArray();   // Rust's own size is always a stop
                        var cur = d.stackable; var j = Array.IndexOf(steps, cur);
                        if (j < 0) { j = Array.FindIndex(steps, x => x >= cur); if (j < 0) j = steps.Length - 1; else if (int.Parse(a[4]) > 0) j--; }
                        SetStack(d, steps[Mathf.Clamp(j + int.Parse(a[4]), 0, steps.Length - 1)]); SaveData();
                        if (s.Sort == 1 || Opt(s, "server", "CHANGED ONLY", false)) return false;
                        var id = a[2]; var now = d.stackable; var dv = VanillaStack(d);
                        Swap(p, "SM.Pk.smult." + id, ui => KindPicker(ui, "SM.Row." + id, id, "smult", 920, 1080, StackMultText(now, dv), "sm stk pk", now == dv ? BRIGHT : GREENTX));
                        Swap(p, "SM.Pk.stack." + id, ui => KindPicker(ui, "SM.Row." + id, id, "stack", 1150, 1370, StackText(now.ToString()), "sm stk pk", now == dv ? BRIGHT : GREENTX));
                        return true;
                    }
                case "setcat":
                    Pop(p, new Modal { Kicker = "STACKS", Title = "Multiply " + (string.IsNullOrEmpty(s.Cat) ? "all" : s.Cat.ToLower()) + " stack sizes",
                        Sub = "Multiplies Rust's own stack size for every item " + (string.IsNullOrEmpty(s.Cat) ? "in the game" : "in " + s.Cat.ToLower()) + ". Items that don't stack in Rust (weapons, clothes, tools) stay at 1.",
                        CycleLabels = { "MULTIPLIER" }, CycleValues = { new List<string> { "x1", "x2", "x3", "x5", "x10", "x20", "x50", "x100" } }, CycleIndex = { 1 },
                        Actions = { new[] { "Multiply", "primary", "sm stk setcat_yes" } } });
                    return true;
                case "setcat_yes":
                    {
                        if (s.Modal == null) return false;
                        var x = int.Parse(s.Modal.CycleValues[0][s.Modal.CycleIndex[0]].Substring(1)); s.Modal = null;
                        foreach (var d in ItemManager.itemList.Where(d => d != null && (string.IsNullOrEmpty(s.Cat) || CatOf(d) == s.Cat)))
                        { var v = VanillaStack(d); SetStack(d, v > 1 ? v * x : 1); }
                        SaveData(); Act(p, "SETTING", (string.IsNullOrEmpty(s.Cat) ? "All items" : s.Cat.ToLower()) + " stack sizes set to x" + x);
                        return false;
                    }
                case "defaults":
                    if (Confirm(p, "Put " + (string.IsNullOrEmpty(s.Cat) ? "every item" : "every " + s.Cat.ToLower() + " item") + " back to Rust's own stack size?", "sm stk defaults_yes")) return true;
                    goto case "defaults_yes";
                case "defaults_yes":
                    s.Modal = null;
                    foreach (var d in ItemManager.itemList.Where(d => d != null && (string.IsNullOrEmpty(s.Cat) || CatOf(d) == s.Cat))) SetStack(d, VanillaStack(d));
                    SaveData(); Act(p, "SETTING", "Stack sizes back to Rust's defaults"); return false;
            }
            return false;
        }

        #endregion

        #region Embedded images (generated)

        private static readonly Dictionary<string, string> Images = new Dictionary<string, string>
        {
            ["bg_top"] = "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",
            ["grad_bottom"] = "iVBORw0KGgoAAAANSUhEUgAAAAQAAAEACAYAAACUF9fcAAAApUlEQVR4Xu1Wyw7AIAjDPf7/k108bFFrbEbg1t4kpSgCWmqt1uMYVmYyTFCCRigfykcHlYPKQeXwQt2gbth1w2VmpWeAASqoMQYj11i6gAY3nPNOwQUYKYZ2ng9tAVGAEeHCRR2Mez6LQwNcUkRTojhuLuIqeVnyKFwjgsFbzMHgrZ7CgEnH5xhnOET3E5fP0+VM/inKNVIYDlH+h+GPFtdwMCLCPrBTBraWZtFPAAAAAElFTkSuQmCC",
            ["grad_left"] = "iVBORw0KGgoAAAANSUhEUgAAAQAAAAAECAYAAABhlOHEAAAAgElEQVR4Xu2UWQqAMAxE1fvfyLsZKRiIQzbFLzvvq7OkLtCuIrIvdwR0RNRDP9M2q9aaez3MrO5m0Qz6He11hpf5mj/t4Zynj+vZX3Szvd5k0Uz1zlU+vrXT6fwT2xlEM16GntW6zjzsKNV5sYRnemsedkLID+EFQMjE8AIgZGJOk421BVA0iUEAAAAASUVORK5CYII=",
            ["grad_side"] = "iVBORw0KGgoAAAANSUhEUgAAAAQAAAEACAYAAACUF9fcAAAAvElEQVR4Xu2XQQ6FMAhE8ev9r9wfN6ZI4zMT1C5gpxlmBqQNLq016+PnnszqxSmqQT6qH9WPLmocYBw2M1uyO8akGYjwbQNphgqTMkJwyqQzIVyBw2rdy6F1Rrg53Tk+SmHZRxCBVFB5h2MWlbW/2O4NHVsXEMGHwCGkfCQbnO6dP2J4boXiOOWd8jNUMji4H4wQzgtb51tbkOVagqygwtYzruCgwrKcMiWHsBnw6iQirlcW/m/g3ZI5AuIPNwsHKsVTttEAAAAASUVORK5CYII=",
            ["grad_top"] = "iVBORw0KGgoAAAANSUhEUgAAAAQAAAEACAYAAACUF9fcAAAAj0lEQVR4Xu2WwQqAMAxDq/j/n2xlt5UdCqFprbO3yfKSjCE7VPWWac55MQb4cImIRkP9HDm2FJcIaBEDsN1LQmnrQ/8ddoDzACTLX2phANBPSyLKURg50CIX/1r2CQZ0KZSY11ZhDvNAGzlygkW4NGYA0d8ioeTwoZvvoNQHoH0kEUkXRmOo3yWnHJCDL3kAJBXGfRL3RZkAAAAASUVORK5CYII=",
            ["grad_tab"] = "iVBORw0KGgoAAAANSUhEUgAAAAQAAABACAYAAAA9ONYEAAAAWUlEQVR4XrWTSQoAIAwD6/L/L1e8iJrDQNDeLMk0hVoyM/bqEVHuRkXFC4vB4GCGwrBwdIFy4wuUx75QNDwYUcjYLwxejoPNL7JqPgwoTxEFWziYMAzLse0AujAEfSFVpU4AAAAASUVORK5CYII=",
            ["grad_logo"] = "iVBORw0KGgoAAAANSUhEUgAAAAQAAABACAYAAAA9ONYEAAAARUlEQVR4XmP8//8/AzJgYWBgYEQWYEKRZmAgRwUZhpKhhbBLB4uhZLiDGlqGtRkYniMsQEaCIWwoYRVYrUURJM5hg0ELANQNBAVIew17AAAAAElFTkSuQmCC",
            ["grad_close"] = "iVBORw0KGgoAAAANSUhEUgAAAAQAAABACAYAAAA9ONYEAAAAPklEQVR4XmP8//8/AzJgQuExMDCwMDAwMFJbBU0MHdZOJyPE6KOFGqGO4VLCAjSxlrChhB1Gn1Cnhi3U8AsArmQD9cT+5uMAAAAASUVORK5CYII=",
            ["fade_down"] = "iVBORw0KGgoAAAANSUhEUgAAAAQAAABACAYAAAA9ONYEAAAAZUlEQVR4XrWRSw6AIAwFARX0/geu6Q7eLBpJ7Y7J+5S0mtlZpvHHo+D+roAFYIQtUGSArrUAaIktVxi6oYAFAJfLUCD00M9BEVuQkQGaLoZQKH4BVfdACxTpYKn08ZssLRsKWABesQoE8OPwS20AAAAASUVORK5CYII=",
            ["grad_btn"] = "iVBORw0KGgoAAAANSUhEUgAAAAQAAABACAYAAAA9ONYEAAAAQUlEQVR4XmNkYGBIZkACLAwMDP/RBf5RQcXQMZQavh3WZtDEc4PFUDLcQQ0t1DCDcBbDsAW/tYwMDAxMyHkfAwAAvEo9/XSmQF0AAAAASUVORK5CYII=",
            ["grad_modal"] = "iVBORw0KGgoAAAANSUhEUgAAAAQAAACACAYAAAAs0MiwAAAAXElEQVR4Xt2UMQoAIAwDK/j/H2tcxQ4FSVrRUdK7dNAGALadbmbjvJiEhATKKCZhvAK96FE0wtA6Rg60yBJvm5OIX3ZOD4bF/YUMqGNILAxoEeNCKxkpgsbabxMLlduD+/wlSLYAAAAASUVORK5CYII=",
            ["grad_sub"] = "iVBORw0KGgoAAAANSUhEUgAAAAQAAAAgCAYAAAA1zNleAAAANUlEQVR4XmP8//9/NwMSYGFgYPhDUOAvQRWEzRggFb8JOp0mKjAMHSwCv5DDg/H////IfAYADuwkencsYQgAAAAASUVORK5CYII=",
            ["grad_row"] = "iVBORw0KGgoAAAANSUhEUgAAAIAAAAAECAYAAABGHzcFAAAANklEQVR4XmP8//8/BwMC/EdikwLorY8QoLd7yLWPECDXXKL1MRFywSgY3mA0AYxwMJoARjgAAMIeCwU++4lkAAAAAElFTkSuQmCC",
            ["bg"] = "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",
            ["logo"] = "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",
            ["gear"] = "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",
            ["arr_l"] = "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAD10lEQVR4Xu2aTWsTQRjHZ2a3odmYmt2gVhCLFKWCzUEaD0KPUsRzT56t+Cn6PdqDF0/9AGJuBaFQUgRTa5O+v1kqNtndhnZDu5lHnpANsdJXdnY3Or9DT2Uz//8888x/ZpcQiUQikUgkEolE8j9CoyYaAHBMjBAClFIuenz4Q5GhKZ5MT0+jCQAAwscn/AcuC4qllEKpVErfv3c7t770fRgrAADUyz6jY/FmulAo6JvrxdnD6j5sby7vF4vzWRQl0oTQe0Bz5jmK13u6c1pCy1YqlWNNS8QIAbN66IwMDAzmvf/ze5ZDXQJ/iL/ZnYtrWtY0LVdVu2K1Wq1OCNV7EtrHxcUvz3E5jI+P+z7e0CrgL/FxLWtZlssYa6x5SilxXff47t3e2OHR0cc7vX2vsElin/CzCkJpMBeJR+r1umsYeswyrdlflZ3XfopuJ/AKuIx4zrmbSqVU5+gobx7URjKZjCli9hHf19R5XEm884f4xhZ57sOvSWAGXFm83Zp5FO979/cIxICoig9kCURZvHADoi5eqAGdIF6YAZ0iXogBGFexa3vZ/nTCQ1r7PG51AXX7s/A1CTbDCp+ZmTH0nu5PmO3b423UxAupAOT+vVsfkj3JrG3bJ162b4rn6XRadRwnb9o/vYQndJ+/CN9ywNTUlIJpbWu19Iwx5WW5XKlTSru8AQAA17Q4M01z+thlLzKZYYy3oYr3tQJGR0cbD+yKsYSiNHw9HV1BVVUCBJb6+/vtubk5NEdIvL0KvlUA9jb8U1zZ+Vyv84Vk8obKOa97g6GUKgcHVZ42jLHNtdLk0NDQCZ5FvHvAsPD1NOiVNF5lJRNajhCiO47DGWMtowHATacN1TStyQf9j8cAQEHzRB12LsLPCsBZ5tgL8AqratkjhBIzHo8zznnrMEMpVcvliqvrqTfrq4sTlFKsktAqwdcKaGt4KqXULc5/ySb1mzkC0a0EXyugbb27eJM7MPg0XzWjXQlCDECwAjrBBGEGdIoJQg3oBBOEGxB1EwIxIMomCNkGzwMb4zW2SO91ue/ROXADGoeES5hACDkxDKPLtq2JvgcDb/+J9wJXyQl4rsKXpKlUamxjrfgeo7KI7wUC6wGnOSsnAAAeo/HWCBhjiuPUiOuefL0o01+XUJZAO2csB1dRFJZIJJhdPRh7+PDJZBTuDoThfQCBZ4cf2yvlvd0N2Ntdh7Xlb2+8niHsx6NCy4TifHZjbdFeXVp4F4T4yDjb7Al4RZZfLRQebZXL5Wbnd0VOUug94DTNTo/7PX4MIeylaKQJ+5pMIpFIJBKJRCL5D/gNdC2JwL4oSjYAAAAASUVORK5CYII=",
            ["arr_r"] = "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAADpUlEQVR4Xu2aTU8TQRjHd3a3hC19260h8SUgYLTGiBcaExK98iW8eKhe/QZw8UsUE09e4AOQHkxJPClEEgqxUgoSIuHAdktftg3szpgHdrGiGIGZ7RDnd2lCw27/v3l7ZnYlSSAQCAQCgUAgELCEEIJYXv+iyBf9x/NACDm6j//JE8wFQMvPz8/LG4VCP0II8yaBqQBCiIoQIgM3+zNKJLRWLBbSngSVp17ABAgPF94orWR2dzbJ7s438n173SwWPqe94cCFBCY9ALo5QsgplVYykWgs22q1caPRcCQJGVE9ngMJ8L0vqZtQF+CFx+trhVfRvkjWtm3XdV2kKIrabrddiUg6TxKoC/BR1dAjTeuVMMauLMuIECIhhJRWq4V5kkBdgDfJodvDqefVajVrGEaPJEmHvhhZlmWeJFAX4ANDYXAo9dKyrGnD0EOEEIdHCUwEwNJ3XPcQZWjk/gvLqk4nk4bKowQmAgBPAhQ+XEtgJuCqSGAq4CpIYC6AdwmBCOBZQmACeJUQqIDLSpiZmVFo7xu6dkrjnRDBpsndLH/J6noiY5oVByF0skvEGGNN06CRrHrTnkilHi74ew1aIgLvAT6n64T9au0NFEsQ+lTF6IZCqh6L9L3N5/NwvgC1BbWG65qAzuGwuLgYGhy+lzErlWwsFpUJIW6HBKVebziKIj9I3bn1xPs7td9N7UKXAI2NjR2Wy+U4ktBdxznaMpxuYeS6WDo8wE34cnZ29hK3+5Wunsr443l5+YPeo+JcJKKnTdPEsGPs2FQdJpNGqNFozA2M3PsE3R/mDVoGuibgZ/hlXY/35jRNg/COLMudk6CTSCRC9Vp9YXtn7xmt0J10ZQj8Hj6crlarfwqvtmx7waq1J8bHxyuTk5OwasBOkxqB94BzhW8dhx8dHbVoL38nkyw1lf/AucPvsw0PBCaAx/CBCeA1fCACeA7PXADv4ZkKuArhmQnwqjW8DEVODIqcv6zzsNQFMNufBfU6wAtPlpbyCSOuzWlhLW1ZZxQ5XQ7PrAcAN64Pv0voiceVinUAzwX9FsD4qLxVeQjPRMDU1NTRTq5ima9r+7W9cDjcA88HEULchQeoHSx04k+A8EJEtE/LSRLSbbt5AM8J7Sb78pYL/Gf/IGF7q7TXrO+Rrc3iR5gY4Qfy9qoME07eEvm6+rRcWn1fLBav/TfhfaClYWWA8zz4pHmeRwMmc8BpvO4O98K09/MCgUAgEAgEAoFAcBF+ABVhl23+DIi2AAAAAElFTkSuQmCC",
            ["tick"] = "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAFTUlEQVR4Xu1ZTW/jVBSNncRpsNOkqdptxQ9gR0cwC2YD6oIlbNghpHYkVvMDEOJnILpBYtcFuwoNMCpCLEbTsmG2SFWrfiep/d6zn2M79kPH8kNpmrZpPmaa6B3Japsq9jv3vnvOvc+5nIKCgoKCgoKCgoKCgoKCwjRBCKFN03rHCkleCKGP9cbTAEn66OhoEevd2trKT8O6xwIhRAE3sm37qyAIjgkhH+Bv+flMQwiRZrrRaKwGQcCCIBBhGIa2ba9nQSjObAAk+cvLy/fa7fal7/uCEBK5rpskSSIopTIIsyeMsuYdx1ngnP8Tx7FwHKfDGMPPhDEWdzodBOFblMJMuQPI48rIvxJCpOQppSCcXoQQXGH2v2+ychhIGB+0hchMapqW5PP5zXK5vEopjXRdv0JOCBGbplnknP+bJMlP2feSQfTgwQYgI5EHecbYD5ZlfUYp7WiadkXoIAClUinf6XTsKIq+qNfrB7kcYqaJqQ5ALpeS79i2/Z1lWeuMsUjTtNQCJSB+hmGALWeMrdVqtT2IJYI2CPkHiy6vXw/DUIA8ISTpqXvsjAh132w2vwSZvb296bdBSd5xnI+RYSh8L/ksECl5x3Gezkwj1NPoNDnnIB93Zz5T/ZQ8IeT7UcmP3DRkHp0KzqDC0w9Z7ca2bb9bLpf/1jRtwff9RNf1K0KdJEmnWq0WOOebpmluZDsmHvbZIwUA5LsFB8o9zELkfeD1hmH8ahjG+67rxr12lyRJXK1W867rvrQs6zFijjFgmGdKDG2DiDzIt1qtx77vb+/v79ewkPuOp9Lrj4+P3zEM43m5XL6RvGVZed/3d+M4/jQjP9KuGxpSqLKhpAHWvu+/RAazmhwosCAv78UY+zETtai35h3HiaMoEpzzi9PT0+X7PGPs6CaPoQQTmeM4ARbPOX91cHAwcBDkvSBmmahdIw8RhBgGQdBsNpuP7tPmjh1yeyPzkjwhRA4lqTL7vj9QELrs7im+hxa3j9qngw7sELY4quKPhGwo0SilH/m+30TmQb570Y4zWBAk+VartQ5yruve2Ohgyuua9690gm8UsKmdnZ0CIeQFMmbbdoBxtE+93roTpNefnZ192G63E6g9Rtre+1BK0+mOEPJskpkf2AalWjPGFnVd3zZN8xF2gK7r17Iivbrdbu9eXFysrays2Fn5wCZj1HKlUvkljuNaFEX48IpoCiE68/PzBdd1NyuVyshePzbIIPTM5tdqF9nsVw7AycnJEtQcqg51v2kHwRWk4E3ygGMgu5KQPl+r1exGo7GGDKMrQ8Z7o4ydgR0yNze3ury8/FwIYZ6fn1u1Wm3bMIwlz/PQ6PR2eWh0CvB6SunXssscpdG5CwOXQDdk5wbLAzmQvKscKKV/5HK5aH5+/hNYW78ur1Kp5IMgeB2G4RMEubfTnASGCoBsRNAJDhiExDRNHG3lOOf9+vukXC7j/zbn/Em9Xn8tZ4NJkO7G0AG4bxCEEOkhRR/BS4rFYi6fzxNK6drS0tLumyIP3EsDeoEdgG0KlYfa36YJIN6HvIAMIPuMsY2MfBFOMenM/69r43jQfTRBIp2adD0ulUoFz/M2FhYWNrMB65qgTgVkmwxNQDt802DTdZSdNkw48wPBWTnOSkvqriDIHgGnvZmWzM7LjJ63OOlOwCss2GR2pZMjpfQ3KaSTbHTeCmQQDg8P677v/wnCAAYfwPO8vwghi/Ktz1tZ5KTRdTKktdvtz8Mw/NnzvN89z3uGoSrL/lhE+MHitq39ULb9xDOQEZXbHKfH+H3oU1wFBQUFBQUFBQUFBYVx4D+i+9yX64vedwAAAABJRU5ErkJggg==",
            ["xmark"] = "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAE8ElEQVR4Xu2awW4jNRjHx5NJmkmmSVPRInFo34HdckBoVWm1LPAa7PYhuPEWsDwBD4AEB9QKLrAtaDmthIS67QGlmXYzY09iT5IZo29kV7Np0mY8Tioh/045NF/9/W3//flzLMtgMBgMBoPBYDAYDOXhnNucc1Q+0k0455VlxdYCJC8D6R5oPp7u2Fo4PDx0IFCv1/vQ9/0P4HNeEFUgWZlwFEVfdbvd93XF1gbnPEve9/2HjLHhYDB4FQRBp+xARfIViEMI+YZzzimlv52fn2+Wja2NXPJ7jLG3w+EQxsmHw+HLs7MzZRGmkn8BMcMwZDpiawNMScx8lnwcxzwIgiQMw7GYLSURZiWPMR5hjCF+FhsEzq2ypZjurcj97fv+gziOr5OHQeYHSmkxEebM/FjGzceOouh3jPF7eZ8oyrVrF0EkD7Px0PO8X5Mk6VBKU9u2r+PZtu2EYTip1+t729vbP8F2QAiltxmjMDsbIZQQQl54nvccYzxBCGUeI6lUKk4QBKNms/kR5/z7o6MjWIlKuSh9CQxemNClZVmvXde1ILlpEYuIsGjyQJqmSaPRqDHGrhBCX+/v7ydyTEVREgAhlAnQ6XTedLvdx4yx41ar5aRpOlERoWDyab1eh4KoH0XR561W6xfLgiHdnIClI5czLG/Y62BOYFL5/XqXJyyy53MxEjBaMFzf9/fEKnxne6wcVRGkg5+cnFTFOS+PunkCLiV5LccHiABLEFYCGB4YHxggeMD0jMA2abfbDqX0mDH2ZHNzMySEfOd53rNZhif2fOq6LqyWPiHk6dbW1jHUHwihG1uuKFoEEEuxsAiEkCPO+d+tVuvgPpIHtAmgIELaaDTsarVqhWH4zhEqSdPlzbxEqwBFReCcw9HJEUJZRZlnFclrXwGSIp4wi1UlDyjVAXchK77d3d1+r9d7CnUCGB8kdtd30zTlnueB4QW6DW8WSxEgW1qi7AURfN//jFL6s+u6cLefKwLUEbVazUqS5A3G+LFOt5/H0gQQQE7Ozs7O2/F4/I/jOOA5WRU5B+44jjUejy8ZY6/F39y5asqg3QRzmUNsebHJzvl5bj9tfu1226aU/jEajZ5sbGz0paeUSXSlK2BGbZ8VOfnb4twB2bYdhmHiuu6DtbW1hW6RZdC+BYpcbLLW0QxPsG27UvQqrYpWAYokD25frVYRFEOzTociV+kyaBOgYPJps9lEk8nkX0rpn7Dn4Y4/ncgqRNAiQNHk4WKTJEnftu0v1tfXP2GMnbTb7YpqP6EMpQVQSV7e6jzP+wshRHu93qe5YkmpqXIv6GhmqPYTyrTctZB/noIGpujbKzUzVETQ1RZX2gIieXRxceENBoNv53VvgUUuNrfcHeZuB9d19xzH+RHa4vB/VN8LlQQQFV5aq9X2Go3GwWAwgMeKUlfaIiLobIsrI5ctxvhLONOjKJoEQZCWbWAush2gSILmKKX0EmP8SHiR6mSqI2e93+8/lyJAvQ/PY2W6t/NEIIRcJz/VGV598rlLT9b4lCIQQkaMsdKt67wIYHii5R6XEXZpyBdijPEz8Sga6OjbSxGghQ7P4hA7jmNfR2ztSBGCIDjwfX9fOHPpRwspwunp6Qal9Ierq6uPdcXWztRPZLTty+kjTscvTyTaGyLCGKHTq7WBkRPhft4BDQaDwWAwGAwGg+H/xH/yVBcH9H4AJwAAAABJRU5ErkJggg==",
            ["star_on"] = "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",
            ["star_off"] = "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",
        };

        #endregion
    }
}
