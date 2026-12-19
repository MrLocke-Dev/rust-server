// SkipNight - by BᴏᴛᴛʟᴇOꜰLᴇᴀɴ (works on Oxide/uMod and Carbon)
// Players vote to skip the night. Built from "SkipNight Preview.html", in the same look as Server Manager and Welcome Menu.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json;
using Oxide.Core;
using Oxide.Game.Rust.Cui;
using UnityEngine;

namespace Oxide.Plugins
{
    [Info("SkipNight", "BᴏᴛᴛʟᴇOꜰLᴇᴀɴ", "0.1.5")]
    [Description("Players vote to skip the night, with an in-game settings pop-up for admins")]
    public class SkipNight : RustPlugin
    {
        #region Constants and palette (same values as Server Manager)

        private const string PermAdmin = "skipnight.admin";
        private const string UiRoot = "SN.Root", UiMain = "SN.Main", UiVote = "SN.Vote";
        private const float W = 1920f, H = 1080f;
        private static string RED = "0.80 0.25 0.16 0.95";
        private const string NORED = "0.80 0.25 0.16 0.95";   // the NO button stays red whatever the theme
        private static readonly string[] ThemeNames = { "RED", "GREEN", "BLUE", "ORANGE", "YELLOW", "PURPLE", "PINK", "TEAL", "GREY", "CUSTOM" };
        private static readonly float[][] AccentRgb = { new[] { 0.667f, 0.278f, 0.208f }, new[] { 0.365f, 0.447f, 0.220f }, new[] { 0.16f, 0.44f, 0.80f }, new[] { 0.80f, 0.42f, 0.12f }, new[] { 0.80f, 0.63f, 0.15f }, new[] { 0.48f, 0.30f, 0.72f }, new[] { 0.75f, 0.30f, 0.50f }, new[] { 0.13f, 0.56f, 0.53f }, new[] { 0.42f, 0.44f, 0.47f } };   // same theme colours as Server Manager / Welcome Menu
        private float[] Acc => ThemeRgb(config.Theme, config.CustomColour);
        // theme colours: RED, GREEN, BLUE, ORANGE, YELLOW, PURPLE, PINK, TEAL, GREY, then CUSTOM (your own colour code, e.g. #AA4735)
        private static float[] HexRgb(string h)
        {
            h = (h ?? "").Trim().TrimStart('#'); int v;
            if (h.Length != 6 || !int.TryParse(h, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v)) return null;
            return new[] { ((v >> 16) & 255) / 255f, ((v >> 8) & 255) / 255f, (v & 255) / 255f };
        }
        private static string HexOk(string h) { var c = HexRgb(h); return c == null ? null : "#" + ((h ?? "").Trim().TrimStart('#')).ToUpperInvariant(); }
        private float[] ThemeRgb(int i, string custom) => i >= AccentRgb.Length ? (HexRgb(custom) ?? AccentRgb[0]) : AccentRgb[Mathf.Clamp(i, 0, AccentRgb.Length - 1)];

        private void ApplyAccent() { var c = Acc; RED = Fm(c[0]) + " " + Fm(c[1]) + " " + Fm(c[2]) + " 0.95"; }
        private string SideTint() => Fm(Acc[0] * 0.265f) + " " + Fm(Acc[1] * 0.265f) + " " + Fm(Acc[2] * 0.265f) + " 1";
        private string AccentTint() => Fm(Acc[0]) + " " + Fm(Acc[1]) + " " + Fm(Acc[2]) + " 1";
        private string FadeTintAt(float f)
        {   // the pop-up body's colour at height f: dark into the accent, like the side panels
            var w = Mathf.Clamp01((f - 0.3f) / 0.55f * 0.73f);
            return Fm(0.102f * (1 - w) + Acc[0] * .265f * w) + " " + Fm(0.098f * (1 - w) + Acc[1] * .265f * w) + " " + Fm(0.090f * (1 - w) + Acc[2] * .265f * w) + " 1";
        }
        private const string TOPBAR = "0.10 0.12 0.14 0.90",
            GREEN = "0.42 0.56 0.16 1", GREENTX = "0.80 0.92 0.50 1", PILL = "0.28 0.32 0.36 1", PILLTX = "0.70 0.72 0.74 1",
            GREY = "0.17 0.19 0.21 0.95", SIDEROW = "0.17 0.19 0.21 0.80", TEXT = "0.87 0.86 0.84 1", MUTED = "0.60 0.62 0.64 1",
            BRIGHT = "0.95 0.95 0.95 1", YELLOW = "0.91 0.66 0.17 1", YELLOWTX = "0.18 0.13 0.04 1", BTN = "0.25 0.29 0.34 1",
            CHK = "0.35 0.37 0.39 1", BOX = "0.07 0.08 0.09 0.95", LROWA = "0 0 0 0.28", LROWB = "0 0 0 0.33", ROWLINE = "0 0 0 0.15",
            HEADER = "0.06 0.07 0.08 0.92", HEADTX = "0.70 0.72 0.74 1", BLUR = "assets/content/ui/uibackgroundblur.mat";
        #endregion

        #region Config

        private class Configuration
        {
            [JsonProperty("Enabled")] public bool Enabled = true;
            [JsonProperty("Votes needed (% of online players)")] public int VotesNeeded = 60;
            [JsonProperty("Vote length (seconds)")] public int VoteLength = 30;
            [JsonProperty("Minimum players")] public int MinPlayers = 2;
            [JsonProperty("One vote per night")] public bool OneVotePerNight = true;
            [JsonProperty("Start vote at (SUNSET or HH:00)")] public string StartAt = "SUNSET";
            [JsonProperty("Skip to (HH:00)")] public string SkipTo = "08:00";
            [JsonProperty("Smooth skip")] public bool SmoothSkip = true;
            [JsonProperty("Theme colour (0 red, 1 green, 2 blue, 3 orange, 4 yellow, 5 purple, 6 pink, 7 teal, 8 grey, 9 custom)")] public int Theme = 0;
            [JsonProperty("Custom theme colour (colour code, used when the theme is CUSTOM)")] public string CustomColour = "#AA4735";
            [JsonProperty("Language (0 English, 1 Deutsch, 2 Français, 3 Español, 4 Русский)")] public int Language = 0;
            [JsonProperty("Show the SN button under the hotbar (admins)")] public bool ShowButton = false;
            [JsonProperty("SN button hotbar slot (1-6)")] public int ButtonSlot = 3;   // 1: Server Manager's SM button, 2: Welcome Menu's WM button
            [JsonProperty("Vote box position (ABOVE HOTBAR, TOP, RIGHT, LEFT)")] public string Position = "ABOVE HOTBAR";
            [JsonProperty("Sound when a vote starts")] public bool Sound = true;
            [JsonProperty("Chat messages")] public bool ChatMessages = true;
            [JsonProperty("Chat icon (Steam ID whose profile picture shows next to messages, 0 = Rust icon)")] public string ChatIcon = "0";
            [JsonProperty("Chat prefix")] public string ChatPrefix = "[Skip Night]";
            [JsonProperty("Vote box background image (web address, best 1140 x 248 PNG/JPG; empty = the theme colour)")] public string Background = "";
            [JsonProperty("Vote YES command")] public string YesCommand = "yes";
            [JsonProperty("Vote NO command")] public string NoCommand = "no";
            [JsonProperty("Settings command")] public string MenuCommand = "sna";
            [JsonProperty("Config version")] public int Version;
            [JsonProperty("Chat messages (default text: your text)")] public Dictionary<string, string> Messages = new Dictionary<string, string>();
            [JsonProperty("Chat messages turned off (default text)")] public List<string> MessagesOff = new List<string>();
        }
        private Configuration config;
        protected override void LoadDefaultConfig() => config = new Configuration();
        protected override void LoadConfig()
        {
            base.LoadConfig();
            try { config = Config.ReadObject<Configuration>(); if (config == null) throw new Exception("empty"); }
            catch (Exception ex) { PrintWarning($"Config could not be read ({ex.Message}); using the defaults."); LoadDefaultConfig(); }
            if (config.Version < 1) { if (config.MenuCommand == "skipnight") config.MenuCommand = "sna"; config.Version = 1; }
            if (config.Version < 2) { if (config.MenuCommand == "sn" || config.MenuCommand == "skipnight") config.MenuCommand = "sna"; config.Version = 2; }   // the admin command is now /sna
            if (config.Messages == null) config.Messages = new Dictionary<string, string>();
            if (config.MessagesOff == null) config.MessagesOff = new List<string>();
            foreach (var k in ChatKeys) if (!config.Messages.ContainsKey(k)) config.Messages[k] = k;   // every chat message, editable here or in the pop-up
            ApplyAccent(); SaveConfig();
        }
        protected override void SaveConfig() => Config.WriteObject(config, true);

        // the settings pop-up: section, label, kind, choices (pickers) or low/high/step/suffix (numbers), description
        private class SDef { public string Cat, Label, Kind, Suf = "", Hint; public string[] Opts; public int Lo, Hi, Step = 1, Max = 120; }
        private static readonly string[] LangNames = { "ENGLISH", "DEUTSCH", "FRANÇAIS", "ESPAÑOL", "РУССКИЙ" };
        private static readonly string[] StartOpts = { "SUNSET", "17:00", "18:00", "19:00", "20:00", "21:00" };
        private static readonly string[] SkipOpts = { "06:00", "07:00", "08:00", "09:00", "10:00" };
        private static readonly string[] PosOpts = { "ABOVE HOTBAR", "TOP", "RIGHT", "LEFT" };
        private static readonly List<SDef> Settings = new List<SDef>
        {
            // sections in the same order as every plugin: GENERAL, APPEARANCE, this plugin's own (VOTE, TIME, COMMANDS), CHAT last
            new SDef { Cat = "GENERAL", Label = "LANGUAGE", Kind = "pick", Opts = LangNames },
            new SDef { Cat = "GENERAL", Label = "POSITION", Kind = "pick", Opts = PosOpts },
            new SDef { Cat = "GENERAL", Label = "SOUND WHEN IT STARTS", Kind = "toggle" },
            new SDef { Cat = "GENERAL", Label = "CHAT MESSAGES", Kind = "toggle" },
            new SDef { Cat = "APPEARANCE", Label = "THEME COLOUR", Kind = "pick", Opts = ThemeNames },
            new SDef { Cat = "APPEARANCE", Label = "CUSTOM COLOUR", Kind = "text", Max = 7, Hint = "e.g. #AA4735 (THEME COLOUR: CUSTOM)" },
            new SDef { Cat = "APPEARANCE", Label = "BACKGROUND IMAGE", Kind = "text", Max = 250, Hint = "https://...  (1140 × 248)" },
            new SDef { Cat = "VOTE", Label = "ENABLED", Kind = "toggle" },
            new SDef { Cat = "VOTE", Label = "VOTES NEEDED", Kind = "num", Lo = 10, Hi = 100, Step = 5, Suf = "%" },
            new SDef { Cat = "VOTE", Label = "VOTE LENGTH", Kind = "num", Lo = 15, Hi = 120, Step = 5, Suf = "s" },
            new SDef { Cat = "VOTE", Label = "MINIMUM PLAYERS", Kind = "num", Lo = 1, Hi = 50 },
            new SDef { Cat = "VOTE", Label = "ONE VOTE PER NIGHT", Kind = "toggle" },
            new SDef { Cat = "TIME", Label = "START VOTE AT", Kind = "pick", Opts = StartOpts },
            new SDef { Cat = "TIME", Label = "SKIP TO", Kind = "pick", Opts = SkipOpts },
            new SDef { Cat = "TIME", Label = "SMOOTH SKIP", Kind = "toggle" },
            new SDef { Cat = "COMMANDS", Label = "VOTE YES", Kind = "text", Max = 20, Hint = "chat command" },
            new SDef { Cat = "COMMANDS", Label = "VOTE NO", Kind = "text", Max = 20, Hint = "chat command" },
            new SDef { Cat = "COMMANDS", Label = "OPEN SETTINGS", Kind = "text", Max = 20, Hint = "chat command" },
            new SDef { Cat = "CHAT", Label = "CHAT ICON", Kind = "text", Max = 17, Hint = "Steam ID (0 = Rust icon)" },
            new SDef { Cat = "CHAT", Label = "CHAT PREFIX", Kind = "text", Max = 40, Hint = "Text in front of every message" },
        };
        private string Show(SDef d)
        {
            switch (d.Label)
            {
                case "ENABLED": return config.Enabled ? "ON" : "OFF";
                case "VOTES NEEDED": return config.VotesNeeded + "%";
                case "VOTE LENGTH": return config.VoteLength + "s";
                case "MINIMUM PLAYERS": return config.MinPlayers.ToString();
                case "ONE VOTE PER NIGHT": return config.OneVotePerNight ? "ON" : "OFF";
                case "START VOTE AT": return config.StartAt;
                case "SKIP TO": return config.SkipTo;
                case "SMOOTH SKIP": return config.SmoothSkip ? "ON" : "OFF";
                case "THEME COLOUR": return ThemeNames[Mathf.Clamp(config.Theme, 0, ThemeNames.Length - 1)];
                case "CUSTOM COLOUR": return config.CustomColour ?? "";
                case "LANGUAGE": return LangNames[Mathf.Clamp(config.Language, 0, LangNames.Length - 1)];
                case "SHOW SN BUTTON": return config.ShowButton ? "ON" : "OFF";
                case "SN BUTTON SLOT": return Mathf.Clamp(config.ButtonSlot, 1, 6).ToString();
                case "POSITION": return config.Position;
                case "CHAT ICON": return config.ChatIcon;
                case "CHAT PREFIX": return config.ChatPrefix;
                case "BACKGROUND IMAGE": return config.Background ?? "";
                case "VOTE YES": return "/" + config.YesCommand;
                case "VOTE NO": return "/" + config.NoCommand;
                case "OPEN SETTINGS": return "/" + config.MenuCommand;
                case "SOUND WHEN IT STARTS": return config.Sound ? "ON" : "OFF";
                default: return config.ChatMessages ? "ON" : "OFF";
            }
        }
        private void SetText(SDef d, string v)
        {   // typed into a CHAT row (Rust sends it on ENTER); empty puts the default back
            var def = new Configuration(); v = (v ?? "").Trim();
            switch (d.Label)
            {
                case "CHAT ICON": ulong id; config.ChatIcon = v == "" ? "0" : ulong.TryParse(v, out id) && (id == 0 || id > 76561197960265728UL) ? v : config.ChatIcon; break;
                case "CHAT PREFIX": config.ChatPrefix = v == "" ? def.ChatPrefix : v; break;
                case "CUSTOM COLOUR": config.CustomColour = HexOk(v) ?? config.CustomColour; ApplyAccent(); if (vote != null) DrawVoteAll(); break;   // a colour code like #AA4735
                case "BACKGROUND IMAGE": config.Background = v.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? v : ""; if (vote != null) DrawVoteAll(); break;   // empty (or not a web address): the theme colour again
                case "VOTE YES": case "VOTE NO": case "OPEN SETTINGS":
                    {   // chat commands: letters, numbers and _ only; can't clash with each other
                        var c = new string(v.TrimStart('/').ToLower().Where(ch => char.IsLetterOrDigit(ch) || ch == '_').ToArray());
                        var cur = new[] { config.YesCommand, config.NoCommand, config.MenuCommand };
                        var i = d.Label == "VOTE YES" ? 0 : d.Label == "VOTE NO" ? 1 : 2;
                        if (c == "") c = new[] { def.YesCommand, def.NoCommand, def.MenuCommand }[i];
                        if (cur.Where((x, j) => j != i).Contains(c)) break;
                        UnregisterCmds(); if (i == 0) config.YesCommand = c; else if (i == 1) config.NoCommand = c; else config.MenuCommand = c; RegisterCmds();
                        break;
                    }
            }
            SaveConfig();
        }
        private void SetMsg(int k, string v) { v = (v ?? "").Trim(); config.Messages[ChatKeys[k]] = v == "" ? ChatKeys[k] : v; SaveConfig(); }
        private void Change(SDef d, int dir)
        {
            Func<string[], string, string> cyc = (o, cur) => { var i = Array.IndexOf(o, cur); return o[((i < 0 ? 0 : i) + dir + o.Length) % o.Length]; };
            Func<int, int> num = v => Mathf.Clamp(v + dir * d.Step, d.Lo, d.Hi);
            switch (d.Label)
            {
                case "ENABLED": config.Enabled = !config.Enabled; if (!config.Enabled && vote != null) EndVote(true); break;
                case "VOTES NEEDED": config.VotesNeeded = num(config.VotesNeeded); break;
                case "VOTE LENGTH": config.VoteLength = num(config.VoteLength); break;
                case "MINIMUM PLAYERS": config.MinPlayers = num(config.MinPlayers); break;
                case "ONE VOTE PER NIGHT": config.OneVotePerNight = !config.OneVotePerNight; break;
                case "START VOTE AT": config.StartAt = cyc(StartOpts, config.StartAt); break;
                case "SKIP TO": config.SkipTo = cyc(SkipOpts, config.SkipTo); break;
                case "SMOOTH SKIP": config.SmoothSkip = !config.SmoothSkip; break;
                case "THEME COLOUR": config.Theme = (Mathf.Clamp(config.Theme, 0, ThemeNames.Length - 1) + dir + ThemeNames.Length) % ThemeNames.Length; ApplyAccent(); if (vote != null) DrawVoteAll(); break;
                case "LANGUAGE": config.Language = (Mathf.Clamp(config.Language, 0, 4) + dir + 5) % 5; if (vote != null) DrawVoteAll(); break;
                case "SHOW SN BUTTON": config.ShowButton = !config.ShowButton; break;   // the open pop-up hides it; it shows again on CLOSE
                case "SN BUTTON SLOT": config.ButtonSlot = (Mathf.Clamp(config.ButtonSlot, 1, 6) - 1 + dir + 6) % 6 + 1; break;
                case "POSITION": config.Position = cyc(PosOpts, config.Position); if (vote != null) DrawVoteAll(); break;
                case "SOUND WHEN IT STARTS": config.Sound = !config.Sound; break;
                default: config.ChatMessages = !config.ChatMessages; break;
            }
            SaveConfig();
        }

        #endregion

        #region Vote

        private class Vote { public Dictionary<ulong, bool> Votes = new Dictionary<ulong, bool>(); public int Left; public string State = "open"; public int Online, Needed, Yes, No; }
        private Vote vote;
        private Timer voteTimer, tick, hideTimer;
        private bool votedTonight; private double nextVoteAt;
        private static double Now => DateTime.UtcNow.Subtract(new DateTime(1970, 1, 1)).TotalSeconds;
        private static float HourOf(string hhmm, float sunset) { if (hhmm == "SUNSET") return sunset - 0.5f; float h; return float.TryParse(hhmm.Split(':')[0], NumberStyles.Float, CultureInfo.InvariantCulture, out h) ? h : 20f; }
        private bool IsAdmin(BasePlayer p) => p != null && (p.IsAdmin || permission.UserHasPermission(p.UserIDString, PermAdmin));

        private void Tick()
        {   // checks the sky every couple of seconds: a vote starts when evening comes (once per night)
            var sky = TOD_Sky.Instance; if (sky == null || !config.Enabled) return;
            float h = sky.Cycle.Hour, start = HourOf(config.StartAt, sky.SunsetTime), rise = sky.SunriseTime;
            if (h >= rise + 1 && h < start - 0.1f) { votedTonight = false; return; }   // daytime: tonight's vote is still to come
            var night = h >= start || h < rise;
            if (!night || vote != null || votedTonight || Now < nextVoteAt) return;
            if (BasePlayer.activePlayerList.Count < config.MinPlayers) return;
            StartVote();
        }
        private void StartVote()
        {
            if (vote != null) return;
            hideTimer?.Destroy();
            vote = new Vote { Left = config.VoteLength };
            Count();
            DrawVoteAll();
            if (config.Sound) foreach (var p in BasePlayer.activePlayerList) Effect.server.Run("assets/bundled/prefabs/fx/invite_notice.prefab", p.transform.position);
            if (config.ChatMessages) Say(Cm("Vote to skip the night: type {yescmd} or {nocmd} ({needed}% needed, {length}s).", "yescmd", $"<color=#cceb80>/{config.YesCommand}</color>", "nocmd", $"<color=#ffd7cd>/{config.NoCommand}</color>", "needed", config.VotesNeeded, "length", config.VoteLength));
            voteTimer?.Destroy();
            voteTimer = timer.Every(1f, () =>
            {
                if (vote == null || vote.State != "open") return;
                vote.Left--; Count();
                if (vote.Yes >= vote.Needed || vote.Left <= 0) EndVote(false); else DrawVoteAll();
            });
        }
        private void Count()
        {   // players who left don't count; the YES needed follows how many are online
            var online = new HashSet<ulong>(BasePlayer.activePlayerList.Select(x => (ulong)x.userID));
            foreach (var k in vote.Votes.Keys.Where(k => !online.Contains(k)).ToList()) vote.Votes.Remove(k);
            vote.Online = online.Count; vote.Needed = Math.Max(1, Mathf.CeilToInt(online.Count * config.VotesNeeded / 100f));
            vote.Yes = vote.Votes.Count(v => v.Value); vote.No = vote.Votes.Count(v => !v.Value);
        }
        private void Cast(BasePlayer p, bool yes)
        {
            if (vote == null || vote.State != "open") { Reply(p, Cm("There's no night vote right now.")); return; }
            vote.Votes[p.userID] = yes; Count();
            if (vote.Yes >= vote.Needed) EndVote(false); else DrawVoteAll();
        }
        private void EndVote(bool cancelled)
        {
            if (vote == null) return;
            voteTimer?.Destroy(); Count();
            if (cancelled) { vote = null; foreach (var p in BasePlayer.activePlayerList) CuiHelper.DestroyUi(p, UiVote); return; }
            var passed = vote.Yes >= vote.Needed;
            vote.State = passed ? "passed" : "failed";
            if (passed || config.OneVotePerNight) votedTonight = true; else nextVoteAt = Now + 180;   // a failed vote can run again in 3 minutes
            if (config.ChatMessages) Say(passed ? Cm("Night skipped ({yes} of {online} voted YES). Good morning!", "yes", vote.Yes, "online", vote.Online, "time", config.SkipTo)
                : Cm("Not enough YES votes ({yes}/{required}). The night goes on.", "yes", vote.Yes, "no", vote.No, "required", vote.Needed));
            if (passed) SkipToMorning();
            DrawVoteAll();
            hideTimer = timer.Once(6f, () => { vote = null; foreach (var p in BasePlayer.activePlayerList) CuiHelper.DestroyUi(p, UiVote); });
        }
        private void SkipToMorning()
        {
            var sky = TOD_Sky.Instance; if (sky == null) return;
            float target = HourOf(config.SkipTo, sky.SunsetTime), from = sky.Cycle.Hour, delta = (target - from + 24f) % 24f;
            if (!config.SmoothSkip) { sky.Cycle.Hour = target; return; }
            var steps = 20; var i = 0;   // speeds the sky up over 4 seconds
            timer.Repeat(0.2f, steps, () => { i++; var h = from + delta * i / steps; if (h >= 24f) h -= 24f; if (TOD_Sky.Instance != null) TOD_Sky.Instance.Cycle.Hour = i == steps ? target : h; });
        }
        // chat messages: the default text is the key (shown in the settings pop-up); {words} are filled in
        private static readonly string[] ChatKeys =
        {
            "Vote to skip the night: type {yescmd} or {nocmd} ({needed}% needed, {length}s).",
            "Night skipped ({yes} of {online} voted YES). Good morning!",
            "Not enough YES votes ({yes}/{required}). The night goes on.",
            "There's no night vote right now.",
            "An admin skipped the night.",
            "A vote is already running.",
            "A night vote is open: type {yescmd} or {nocmd}.",
            "Night votes start in the evening. Type {yescmd} or {nocmd} when one is open.",
        };
        // each chat message has an ON / OFF button in the settings pop-up: turned off, it isn't sent
        private bool MsgOff(string def) => config.MessagesOff != null && config.MessagesOff.Contains(def);
        private string MsgText(string def) { string t; return config.Messages == null || !config.Messages.TryGetValue(def, out t) || string.IsNullOrEmpty(t) || t == def ? T(def) : t; }
        private string Cm(string def, params object[] kv)
        {
            if (MsgOff(def)) return "";
            string t; if (config.Messages == null || !config.Messages.TryGetValue(def, out t) || string.IsNullOrEmpty(t) || t == def) t = T(def);   // not changed: the default, in the chosen language
            for (var i = 0; i + 1 < kv.Length; i += 2) t = t.Replace("{" + kv[i] + "}", Convert.ToString(kv[i + 1]));
            return t;
        }
        private string Prefix() { var c = Acc; return string.IsNullOrEmpty(config.ChatPrefix) ? "" : $"<color=#{(int)(c[0] * 255):x2}{(int)(c[1] * 255):x2}{(int)(c[2] * 255):x2}>{config.ChatPrefix}</color> "; }
        private void Say(string m) { foreach (var p in BasePlayer.activePlayerList) Reply(p, m); }
        private void Reply(BasePlayer p, string m)
        {   // chat.add uses the picture of the Steam ID you set (0 = Rust's own icon), same as vanilla server messages
            if (p == null || string.IsNullOrEmpty(m)) return;   // a message turned off
            ulong id; if (!ulong.TryParse(config.ChatIcon, out id)) id = 0;
            p.SendConsoleCommand("chat.add", 2, id, Prefix() + m);
        }

        #endregion

        #region Language: every label and the default chat messages, in the language picked in the settings (PANEL > LANGUAGE)

        private static readonly Dictionary<string, string[]> LangText = new Dictionary<string, string[]>
        {
            ["SKIP THE NIGHT?"] = new[] { "NACHT ÜBERSPRINGEN?", "PASSER LA NUIT ?", "¿SALTAR LA NOCHE?", "ПРОПУСТИТЬ НОЧЬ?" },
            ["NIGHT SKIPPED"] = new[] { "NACHT ÜBERSPRUNGEN", "NUIT PASSÉE", "NOCHE SALTADA", "НОЧЬ ПРОПУЩЕНА" },
            ["VOTE FAILED"] = new[] { "ABSTIMMUNG GESCHEITERT", "VOTE ÉCHOUÉ", "VOTACIÓN FALLIDA", "ГОЛОСОВАНИЕ ПРОВАЛЕНО" },
            ["YES"] = new[] { "JA", "OUI", "SÍ", "ДА" },
            ["NO"] = new[] { "NEIN", "NON", "NO", "НЕТ" },
            ["{0}% OF PLAYERS NEEDED"] = new[] { "{0}% DER SPIELER NÖTIG", "{0}% DES JOUEURS REQUIS", "SE NECESITA EL {0}% DE JUGADORES", "НУЖНО {0}% ИГРОКОВ" },
            ["Open chat to click, or type {0} or {1}"] = new[] { "Öffne den Chat zum Klicken oder tippe {0} oder {1}", "Ouvre le chat pour cliquer, ou tape {0} ou {1}", "Abre el chat para pulsar, o escribe {0} o {1}", "Откройте чат, чтобы нажать, или введите {0} или {1}" },
            ["Good morning. Skipping to {0}."] = new[] { "Guten Morgen. Es geht weiter um {0}.", "Bonjour. On passe à {0}.", "Buenos días. Saltando a las {0}.", "Доброе утро. Переходим к {0}." },
            ["Not enough YES votes. The night goes on."] = new[] { "Nicht genug JA-Stimmen. Die Nacht geht weiter.", "Pas assez de votes OUI. La nuit continue.", "No hay suficientes votos SÍ. La noche sigue.", "Недостаточно голосов ДА. Ночь продолжается." },
            ["{0} of {1} players voted YES"] = new[] { "{0} von {1} Spielern stimmten mit JA", "{0} joueurs sur {1} ont voté OUI", "{0} de {1} jugadores votaron SÍ", "{0} из {1} игроков проголосовали ДА" },
            ["{0} YES, {1} NO"] = new[] { "{0} JA, {1} NEIN", "{0} OUI, {1} NON", "{0} SÍ, {1} NO", "{0} ДА, {1} НЕТ" },
            ["next vote tomorrow night"] = new[] { "nächste Abstimmung morgen Nacht", "prochain vote demain soir", "próxima votación mañana por la noche", "следующее голосование завтра ночью" },
            ["another vote in 3 minutes"] = new[] { "neue Abstimmung in 3 Minuten", "nouveau vote dans 3 minutes", "otra votación en 3 minutos", "новое голосование через 3 минуты" },
            ["SETTINGS"] = new[] { "EINSTELLUNGEN", "PARAMÈTRES", "AJUSTES", "НАСТРОЙКИ" },
            ["SKIP NIGHT"] = new[] { "NACHT ÜBERSPRINGEN", "PASSER LA NUIT", "SALTAR LA NOCHE", "ПРОПУСК НОЧИ" },
            ["SKIP NIGHT NOW"] = new[] { "JETZT ÜBERSPRINGEN", "PASSER MAINTENANT", "SALTAR AHORA", "ПРОПУСТИТЬ СЕЙЧАС" },
            ["START A VOTE"] = new[] { "ABSTIMMUNG STARTEN", "LANCER UN VOTE", "INICIAR VOTACIÓN", "НАЧАТЬ ГОЛОСОВАНИЕ" },
            ["CLOSE"] = new[] { "SCHLIESSEN", "FERMER", "CERRAR", "ЗАКРЫТЬ" },
            ["ON"] = new[] { "AN", "OUI", "SÍ", "ВКЛ" },
            ["OFF"] = new[] { "AUS", "NON", "NO", "ВЫКЛ" },
            ["MESSAGES"] = new[] { "NACHRICHTEN", "MESSAGES", "MENSAJES", "СООБЩЕНИЯ" },
            ["VOTE"] = new[] { "ABSTIMMUNG", "VOTE", "VOTACIÓN", "ГОЛОСОВАНИЕ" },
            ["TIME"] = new[] { "ZEIT", "HEURE", "HORA", "ВРЕМЯ" },
            ["PANEL"] = new[] { "ANZEIGE", "PANNEAU", "PANEL", "ПАНЕЛЬ" },
            ["CHAT"] = new[] { "CHAT", "CHAT", "CHAT", "ЧАТ" },
            ["COMMANDS"] = new[] { "BEFEHLE", "COMMANDES", "COMANDOS", "КОМАНДЫ" },
            ["ENABLED"] = new[] { "AKTIV", "ACTIVÉ", "ACTIVADO", "ВКЛЮЧЕНО" },
            ["VOTES NEEDED"] = new[] { "NÖTIGE STIMMEN", "VOTES REQUIS", "VOTOS NECESARIOS", "НУЖНО ГОЛОСОВ" },
            ["VOTE LENGTH"] = new[] { "DAUER DER ABSTIMMUNG", "DURÉE DU VOTE", "DURACIÓN DE LA VOTACIÓN", "ДЛИТЕЛЬНОСТЬ" },
            ["MINIMUM PLAYERS"] = new[] { "MINDESTSPIELER", "JOUEURS MINIMUM", "JUGADORES MÍNIMOS", "МИНИМУМ ИГРОКОВ" },
            ["ONE VOTE PER NIGHT"] = new[] { "EINE ABSTIMMUNG PRO NACHT", "UN VOTE PAR NUIT", "UNA VOTACIÓN POR NOCHE", "ОДНО ГОЛОСОВАНИЕ ЗА НОЧЬ" },
            ["START VOTE AT"] = new[] { "ABSTIMMUNG UM", "DÉBUT DU VOTE", "INICIAR VOTACIÓN A LAS", "НАЧАЛО ГОЛОСОВАНИЯ" },
            ["SKIP TO"] = new[] { "SPRINGEN AUF", "PASSER À", "SALTAR A", "ПЕРЕЙТИ К" },
            ["SMOOTH SKIP"] = new[] { "SANFTER ÜBERGANG", "PASSAGE FLUIDE", "SALTO SUAVE", "ПЛАВНЫЙ ПЕРЕХОД" },
            ["THEME COLOUR"] = new[] { "FARBE", "COULEUR DU THÈME", "COLOR DEL TEMA", "ЦВЕТ ТЕМЫ" },
            ["POSITION"] = new[] { "POSITION", "POSITION", "POSICIÓN", "ПОЛОЖЕНИЕ" },
            ["SOUND WHEN IT STARTS"] = new[] { "TON BEIM START", "SON AU DÉBUT", "SONIDO AL EMPEZAR", "ЗВУК ПРИ НАЧАЛЕ" },
            ["CHAT MESSAGES"] = new[] { "CHAT-NACHRICHTEN", "MESSAGES DANS LE CHAT", "MENSAJES EN EL CHAT", "СООБЩЕНИЯ В ЧАТ" },
            ["LANGUAGE"] = new[] { "SPRACHE", "LANGUE", "IDIOMA", "ЯЗЫК" },
            ["CHAT ICON"] = new[] { "CHAT-SYMBOL", "ICÔNE DU CHAT", "ICONO DEL CHAT", "ИКОНКА ЧАТА" },
            ["CHAT PREFIX"] = new[] { "CHAT-PRÄFIX", "PRÉFIXE DU CHAT", "PREFIJO DEL CHAT", "ПРЕФИКС ЧАТА" },
            ["APPEARANCE"] = new[] { "AUSSEHEN", "APPARENCE", "APARIENCIA", "ВНЕШНИЙ ВИД" },
            ["GENERAL"] = new[] { "ALLGEMEIN", "GÉNÉRAL", "GENERAL", "ОБЩИЕ" },
            ["BACKGROUND IMAGE"] = new[] { "HINTERGRUNDBILD", "IMAGE DE FOND", "IMAGEN DE FONDO", "ФОНОВОЕ ИЗОБРАЖЕНИЕ" },
            ["VOTE YES"] = new[] { "MIT JA STIMMEN", "VOTER OUI", "VOTAR SÍ", "ГОЛОС ДА" },
            ["VOTE NO"] = new[] { "MIT NEIN STIMMEN", "VOTER NON", "VOTAR NO", "ГОЛОС НЕТ" },
            ["OPEN SETTINGS"] = new[] { "EINSTELLUNGEN ÖFFNEN", "OUVRIR LES PARAMÈTRES", "ABRIR AJUSTES", "ОТКРЫТЬ НАСТРОЙКИ" },
            ["chat command"] = new[] { "Chat-Befehl", "commande de chat", "comando de chat", "команда чата" },
            ["Steam ID (0 = Rust icon)"] = new[] { "Steam-ID (0 = Rust-Symbol)", "ID Steam (0 = icône Rust)", "ID de Steam (0 = icono de Rust)", "Steam ID (0 = значок Rust)" },
            ["SUNSET"] = new[] { "SONNENUNTERGANG", "COUCHER DU SOLEIL", "ATARDECER", "ЗАКАТ" },
            ["ABOVE HOTBAR"] = new[] { "ÜBER DER LEISTE", "AU-DESSUS DE LA BARRE", "SOBRE LA BARRA", "НАД ПАНЕЛЬЮ" },
            ["TOP"] = new[] { "OBEN", "EN HAUT", "ARRIBA", "СВЕРХУ" },
            ["RIGHT"] = new[] { "RECHTS", "À DROITE", "DERECHA", "СПРАВА" },
            ["LEFT"] = new[] { "LINKS", "À GAUCHE", "IZQUIERDA", "СЛЕВА" },
            ["RED"] = new[] { "ROT", "ROUGE", "ROJO", "КРАСНЫЙ" },
            ["GREEN"] = new[] { "GRÜN", "VERT", "VERDE", "ЗЕЛЁНЫЙ" },
            ["BLUE"] = new[] { "BLAU", "BLEU", "AZUL", "СИНИЙ" },
            ["ORANGE"] = new[] { "ORANGE", "ORANGE", "NARANJA", "ОРАНЖЕВЫЙ" },
            ["YELLOW"] = new[] { "GELB", "JAUNE", "AMARILLO", "ЖЁЛТЫЙ" },
            ["PURPLE"] = new[] { "LILA", "VIOLET", "MORADO", "ФИОЛЕТОВЫЙ" },
            ["PINK"] = new[] { "ROSA", "ROSE", "ROSA", "РОЗОВЫЙ" },
            ["TEAL"] = new[] { "TÜRKIS", "TURQUOISE", "TURQUESA", "БИРЮЗОВЫЙ" },
            ["GREY"] = new[] { "GRAU", "GRIS", "GRIS", "СЕРЫЙ" },
            ["CUSTOM"] = new[] { "EIGENE", "PERSO", "PERSONALIZADO", "СВОЙ" },
            ["CUSTOM COLOUR"] = new[] { "EIGENE FARBE", "COULEUR PERSO", "COLOR PERSONALIZADO", "СВОЙ ЦВЕТ" },
            ["Vote to skip the night: type {yescmd} or {nocmd} ({needed}% needed, {length}s)."] = new[] { "Abstimmung, um die Nacht zu überspringen: tippe {yescmd} oder {nocmd} ({needed}% nötig, {length}s).", "Vote pour passer la nuit : tape {yescmd} ou {nocmd} ({needed}% requis, {length}s).", "Votación para saltar la noche: escribe {yescmd} o {nocmd} ({needed}% necesario, {length}s).", "Голосование за пропуск ночи: введите {yescmd} или {nocmd} (нужно {needed}%, {length}с)." },
            ["Night skipped ({yes} of {online} voted YES). Good morning!"] = new[] { "Nacht übersprungen ({yes} von {online} stimmten mit JA). Guten Morgen!", "Nuit passée ({yes} sur {online} ont voté OUI). Bonjour !", "Noche saltada ({yes} de {online} votaron SÍ). ¡Buenos días!", "Ночь пропущена ({yes} из {online} проголосовали ДА). Доброе утро!" },
            ["Not enough YES votes ({yes}/{required}). The night goes on."] = new[] { "Nicht genug JA-Stimmen ({yes}/{required}). Die Nacht geht weiter.", "Pas assez de votes OUI ({yes}/{required}). La nuit continue.", "No hay suficientes votos SÍ ({yes}/{required}). La noche sigue.", "Недостаточно голосов ДА ({yes}/{required}). Ночь продолжается." },
            ["There's no night vote right now."] = new[] { "Gerade läuft keine Abstimmung.", "Il n'y a pas de vote en ce moment.", "Ahora no hay ninguna votación.", "Сейчас голосования нет." },
            ["An admin skipped the night."] = new[] { "Ein Admin hat die Nacht übersprungen.", "Un admin a passé la nuit.", "Un admin ha saltado la noche.", "Админ пропустил ночь." },
            ["A vote is already running."] = new[] { "Es läuft bereits eine Abstimmung.", "Un vote est déjà en cours.", "Ya hay una votación en curso.", "Голосование уже идёт." },
            ["A night vote is open: type {yescmd} or {nocmd}."] = new[] { "Eine Abstimmung läuft: tippe {yescmd} oder {nocmd}.", "Un vote est ouvert : tape {yescmd} ou {nocmd}.", "Hay una votación abierta: escribe {yescmd} o {nocmd}.", "Идёт голосование: введите {yescmd} или {nocmd}." },
            ["Night votes start in the evening. Type {yescmd} or {nocmd} when one is open."] = new[] { "Abstimmungen starten am Abend. Tippe dann {yescmd} oder {nocmd}.", "Les votes commencent le soir. Tape {yescmd} ou {nocmd} quand un vote est ouvert.", "Las votaciones empiezan al anochecer. Escribe {yescmd} o {nocmd} cuando haya una.", "Голосования начинаются вечером. Введите {yescmd} или {nocmd}, когда оно начнётся." },
        };
        private string T(string t) { string[] v; return config == null || config.Language <= 0 || t == null || !LangText.TryGetValue(t, out v) ? t : v[Mathf.Clamp(config.Language, 1, 4) - 1]; }

        #endregion

        #region Vote box (on the HUD, no cursor: clickable whenever Rust shows one, e.g. with chat open)

        private void DrawVoteAll() { foreach (var p in BasePlayer.activePlayerList) DrawVote(p); }
        private int voteGen;
        private void DrawVote(BasePlayer p)
        {
            if (vote == null) { CuiHelper.DestroyUi(p, UiVote); return; }
            Ui.Scale = 1f; Ui.Tr = T;   // labels in the chosen language
            const float w = 570, h = 124;   // same width as Rust's 6-slot hotbar
            float x = config.Position == "ABOVE HOTBAR" ? 661 : config.Position == "LEFT" ? 24 : config.Position == "RIGHT" ? W - w - 24 : (W - w) / 2;   // the hotbar sits a little left of centre (661 to 1231)
            float y = config.Position == "ABOVE HOTBAR" ? 960 - h - 14 : config.Position == "TOP" ? 70 : 420;
            var name = UiVote; var ui = new Ui();
            var box = ui.Panel("Hud", "0.102 0.098 0.090 1", Ui.Exact(x, y, x + w, y + h), name);
            Func<float, float, float, float, Dictionary<string, object>> B = (a, b, c, d) => Ui.L(a, b, c, d, w, h);
            if (Img("grad_side") != "") ui.Png(box, Img("grad_side"), B(0, 0, w, h), null, SideTint());   // dark into the accent, like the pop-ups
            if (!string.IsNullOrEmpty(config.Background)) ui.Url(box, config.Background.Trim(), B(0, 0, w, h));   // your own picture (570 x 124 on a 1080p screen: make it 1140 x 248 so it stays sharp)
            // header: like the menu's top bar
            ui.Panel(box, TOPBAR, B(0, 0, w, 40));
            if (Img("grad_top") != "") ui.Png(box, Img("grad_top"), B(0, 0, w, 40), null, "0.102 0.110 0.110 1");
            var open = vote.State == "open"; var passed = vote.State == "passed";
            ui.Text(box, passed ? "NIGHT SKIPPED" : vote.State == "failed" ? "VOTE FAILED" : "SKIP THE NIGHT?", 19, B(16, 0, w - 90, 40), "MiddleLeft", BRIGHT);
            if (open) ui.Text(box, "0:" + Math.Max(0, vote.Left).ToString("00"), 19, B(w - 90, 0, w - 14, 40), "MiddleRight", AccentTint());
            if (open)
            {
                float bx2 = w - 16 - 2 * 108 - 6 - 8;
                var bar = ui.Panel(box, BOX, B(16, 50, bx2, 84));
                var f = Mathf.Clamp01(vote.Yes / (float)vote.Needed);
                if (f > 0) ui.Panel(bar, GREEN, Ui.L(0, 0, (bx2 - 16) * f, 34, bx2 - 16, 34));
                ui.Text(bar, $"{vote.Yes} / {vote.Needed} " + T("YES"), 16, Ui.L(10, 0, bx2 - 26, 34, bx2 - 16, 34), "MiddleLeft", BRIGHT);
                ui.Text(bar, vote.No + " " + T("NO"), 13, Ui.L(10, 0, bx2 - 26, 34, bx2 - 16, 34), "MiddleRight", MUTED);
                bool mine; var voted = vote.Votes.TryGetValue(p.userID, out mine);
                ui.Button(box, GREEN, B(w - 16 - 2 * 108 - 6, 50, w - 16 - 108 - 6, 84), (voted && mine ? "✓  " : "") + T("YES"), 18, BRIGHT, "sn vote yes");
                ui.Button(box, NORED, B(w - 16 - 108, 50, w - 16, 84), (voted && !mine ? "✓  " : "") + T("NO"), 18, BRIGHT, "sn vote no");
                ui.Text(box, T("Open chat to click, or type {0} or {1}").Replace("{0}", $"<color=#f2f2f2>/{config.YesCommand}</color>").Replace("{1}", $"<color=#f2f2f2>/{config.NoCommand}</color>"), 14, B(16, 92, w - 16, 114), "MiddleLeft", MUTED, false);
                ui.Text(box, T("{0}% OF PLAYERS NEEDED").Replace("{0}", config.VotesNeeded.ToString()), 13, B(16, 92, w - 16, 114), "MiddleRight", MUTED);
            }
            else
            {
                ui.Text(box, passed ? T("Good morning. Skipping to {0}.").Replace("{0}", config.SkipTo) : T("Not enough YES votes. The night goes on."), 17, B(16, 50, w - 16, 80), "MiddleLeft", TEXT);
                ui.Text(box, passed ? T("{0} of {1} players voted YES").Replace("{0}", vote.Yes.ToString()).Replace("{1}", vote.Online.ToString()) : T("{0} YES, {1} NO").Replace("{0}", vote.Yes.ToString()).Replace("{1}", vote.No.ToString()) + " · " + T(config.OneVotePerNight ? "next vote tomorrow night" : "another vote in 3 minutes"), 14, B(16, 86, w - 16, 110), "MiddleLeft", MUTED, false);
            }
            CuiHelper.DestroyUi(p, UiVote);
            CuiHelper.AddUi(p, ui.Json());
        }

        #endregion

        #region Settings pop-up (/sna): Server Manager's pop-up, 840 x 600 inside the 80% menu window

        // small SN button under a hotbar slot (like Server Manager's SM button) for admins, while the settings are closed; clickable with the inventory open
        // Rust's 1280x720 UI canvas, from the bottom middle: slot 1 is -199.3 to -139.3, each slot 64 further right
        private const string UiLaunch = "SN.Launch";
        // the hotbar button was removed (menus open with chat commands only); this just clears one left over from an older version
        private void ShowLauncher(BasePlayer p) { if (p != null && p.IsConnected) CuiHelper.DestroyUi(p, UiLaunch); }

        private void OpenSettings(BasePlayer p)
        {
            CuiHelper.DestroyUi(p, UiRoot); CuiHelper.DestroyUi(p, UiLaunch);
            Ui.Scale = 0.8f; Ui.NoFade = true; Ui.Tr = T;
            var ui = new Ui();
            ui.Panel("Overlay", "0 0 0 0.004", Ui.Full, UiRoot, null, true);   // no darkening; just enough to stop clicks reaching the game
            ui.Container(UiRoot, Ui.Exact(192, 108, 1728, 972), UiMain);
            var box = ui.Panel(UiMain, "0.102 0.098 0.090 1", Ui.R(540, 240, 1380, 840), "SN.Box");
            Func<float, float, float, float, Dictionary<string, object>> B = (x1, y1, x2, y2) => Ui.L(x1 * 1.25f, y1 * 1.25f, x2 * 1.25f, y2 * 1.25f, 840, 600);   // preview units (672 x 480)
            if (Img("grad_side") != "") ui.Png(box, Img("grad_side"), Ui.L(0, 0, 840, 510, 840, 600), null, SideTint());
            ui.Panel(box, TOPBAR, Ui.L(0, 510, 840, 600, 840, 600));   // footer: same as the menu's top bar
            if (Img("grad_top") != "") ui.Png(box, Img("grad_top"), Ui.L(0, 510, 840, 600, 840, 600), null, "0.102 0.110 0.110 1");
            ui.Text(box, "SKIP NIGHT", 15, B(35, 30, 640, 44), "MiddleLeft", MUTED);
            ui.Text(box, "SETTINGS", 40, B(35, 46, 637, 84), "MiddleLeft", BRIGHT);
            // every setting in one scroll list, a title per group; rows like the pop-ups' picker rows
            float y = 0; var layout = new List<KeyValuePair<float, object>>();
            foreach (var g in Settings.GroupBy(d => d.Cat)) { layout.Add(new KeyValuePair<float, object>(y, g.Key)); y += 26; foreach (var d in g) { layout.Add(new KeyValuePair<float, object>(y, d)); y += 46; } y += 8; }
            y -= 8;   // the chat messages follow CHAT ICON and CHAT PREFIX in the CHAT section (like the other plugins)
            for (var k = 0; k < ChatKeys.Length; k++) { layout.Add(new KeyValuePair<float, object>(y, k)); y += 86; }   // every chat message: the default in one row, your text in a full-size box in the row under it
            float vis = 340 - 96, CH = Math.Max(vis, y) * 1.25f; var fades = y > vis + 1; if (fades) CH += 56;   // room for the last row to scroll clear of the fade
            var sv = ui.Scroll(box, B(35, 96, 657.7f, 340), CH, "SN.List", RED);   // Rust's scrollbar (6.4 wide) sits on the right edge: centred in the gap right of the rows (637 to 672)
            Func<float, float, float, float, Dictionary<string, object>> S = (x1, y1, x2, y2) => Ui.L(x1 * 1.25f, y1 * 1.25f, x2 * 1.25f, y2 * 1.25f, 778.375f, CH);
            foreach (var it in layout)
            {
                var ry = it.Key;
                var cat = it.Value as string;
                if (cat != null) { ui.Text(sv, cat, 15, S(0, ry, 602, ry + 22), "MiddleLeft", BRIGHT); continue; }
                if (it.Value is int)
                {
                    var k = (int)it.Value; var mr = ui.Panel(sv, SIDEROW, S(0, ry, 602, ry + 84));   // one box: the default message on top, your text under it
                    var on = !MsgOff(ChatKeys[k]);
                    ui.Text(mr, ChatKeys[k], 14, Ui.L(13, 0, 500, 40, 602, 84), "MiddleLeft", on ? TEXT : MUTED);
                    ui.Button(mr, on ? CHK : BOX, Ui.L(514, 8, 594, 36, 602, 84), on ? "ON" : "OFF", 14, on ? BRIGHT : MUTED, "sn msgoff " + k);   // turns this message on / off
                    var mb = ui.Panel(mr, BOX, Ui.L(8, 44, 594, 76, 602, 84));   // same size box as the other settings' boxes
                    ui.Input(mb, MsgText(ChatKeys[k]), 14, Ui.L(8, 0, 578, 32, 586, 32), "sn msg " + k, false, BRIGHT, 250, ChatKeys[k]);
                    continue;
                }
                var d = (SDef)it.Value;
                var r = ui.Panel(sv, SIDEROW, S(0, ry, 602, ry + 44));
                Func<float, float, float, float, Dictionary<string, object>> RL = (x1, y1, x2, y2) => Ui.L(x1, y1, x2, y2, 602, 44);
                ui.Text(r, d.Label, 16, d.Kind == "text" ? RL(13, 2, 230, 28) : RL(13, 0, 330, 44), "MiddleLeft", TEXT);
                var key = Settings.IndexOf(d);
                if (d.Kind == "text")
                {   // click, type, ENTER (Rust only sends typed text on ENTER); hint under the label
                    ui.Text(r, d.Hint ?? "", 11, RL(13, 26, 230, 42), "MiddleLeft", MUTED);
                    var ib = ui.Panel(r, BOX, RL(240, 6, 594, 38));
                    ui.Input(ib, Show(d), 14, Ui.L(8, 0, 346, 32, 354, 32), "sn text " + key, false, BRIGHT, d.Max);
                    continue;
                }
                if (d.Kind == "toggle")
                {
                    var on = Show(d) == "ON";
                    ui.Button(r, on ? CHK : BOX, RL(354, 6, 594, 38), on ? "ON" : "OFF", 16, on ? BRIGHT : MUTED, "sn set " + key + " 1");
                }
                else
                {
                    var pk = ui.Panel(r, GREY, RL(354, 6, 594, 38));
                    var l = ui.Button(pk, CHK, Ui.L(0, 0, 32, 32, 240, 32), "", 12, TEXT, "sn set " + key + " -1"); if (Img("arr_l") != "") ui.Png(l, Img("arr_l"), Ui.L(8, 8, 24, 24, 32, 32));
                    ui.Text(pk, Show(d), 16, Ui.L(32, 0, 208, 32, 240, 32), "MiddleCenter", BRIGHT);
                    var rr = ui.Button(pk, CHK, Ui.L(208, 0, 240, 32, 240, 32), "", 12, TEXT, "sn set " + key + " 1"); if (Img("arr_r") != "") ui.Png(rr, Img("arr_r"), Ui.L(8, 8, 24, 24, 32, 32));
                }
            }
            if (fades && Img("fade_down") != "") ui.Png(box, Img("fade_down"), B(35, 295, 637, 340), null, FadeTintAt(340 * 1.25f / 510f), false);   // the list runs past the bottom: fade, like the side panels
            // the two actions at the bottom of the body, above the footer (like the pop-ups' action buttons)
            ui.Button(box, GREY, B(35, 352, 333, 396.8f), "SKIP NIGHT NOW", 19, BRIGHT, "sn skip");
            ui.Button(box, GREEN, B(339, 352, 637, 396.8f), "START A VOTE", 19, BRIGHT, "sn start");
            ui.Button(box, GREY, B(504, 424, 656, 464), "CLOSE", 19, BRIGHT, "sn close");
            Ui.NoFade = false;
            CuiHelper.AddUi(p, ui.Json());
        }

        [ConsoleCommand("sn")]
        private void CmdSn(ConsoleSystem.Arg arg)
        {
            var p = arg.Player(); if (p == null || arg.Args == null || arg.Args.Length == 0) return;
            var a = arg.Args.Select(x => x.ToString()).ToArray();
            switch (a[0])
            {
                case "vote": Cast(p, a.Length > 1 && a[1] == "yes"); return;
                case "close": CuiHelper.DestroyUi(p, UiRoot); foreach (var q in BasePlayer.activePlayerList) ShowLauncher(q); return;   // (also moves / removes it for the other admins after a change)
            }
            if (!IsAdmin(p)) return;   // everything below is for admins
            if (a[0] == "open") { OpenSettings(p); return; }   // the SN button under the hotbar
            switch (a[0])
            {
                case "set":
                    {
                        int i, dir; if (a.Length < 3 || !int.TryParse(a[1], out i) || !int.TryParse(a[2], out dir) || i < 0 || i >= Settings.Count) return;
                        Change(Settings[i], dir); OpenSettings(p); return;
                    }
                case "text":
                    {
                        int i; if (a.Length < 2 || !int.TryParse(a[1], out i) || i < 0 || i >= Settings.Count || Settings[i].Kind != "text") return;
                        SetText(Settings[i], string.Join(" ", a.Skip(2).ToArray())); OpenSettings(p); return;
                    }
                case "msgoff":
                    {   // a chat message's ON / OFF button
                        int k; if (a.Length < 2 || !int.TryParse(a[1], out k) || k < 0 || k >= ChatKeys.Length) return;
                        if (!config.MessagesOff.Remove(ChatKeys[k])) config.MessagesOff.Add(ChatKeys[k]); SaveConfig(); OpenSettings(p); return;
                    }
                case "msg":
                    {   // a chat message typed in the pop-up (ENTER); empty puts the default back
                        int k; if (a.Length < 2 || !int.TryParse(a[1], out k) || k < 0 || k >= ChatKeys.Length) return;
                        var t = string.Join(" ", a.Skip(2).ToArray()); SetMsg(k, t); if (t.Trim() == "") OpenSettings(p); return;
                    }
                case "skip": SkipToMorning(); votedTonight = true; if (vote != null) EndVote(true); Say(Cm("An admin skipped the night.")); return;
                case "start":
                    if (vote != null) { Reply(p, Cm("A vote is already running.")); return; }
                    CuiHelper.DestroyUi(p, UiRoot); StartVote(); return;
            }
        }

        #endregion

        #region Hooks

        private void Init()
        {
            permission.RegisterPermission(PermAdmin, this);
            RegisterCmds();
        }
        // the three chat commands can be changed in the settings pop-up, so they're registered here (and again after a change)
        private readonly List<string> regCmds = new List<string>();
        private void RegisterCmds()
        {
            cmd.AddChatCommand(config.MenuCommand, this, (BasePlayer p, string c, string[] args) =>
            {
                if (IsAdmin(p)) { OpenSettings(p); return; }
                Reply(p, Cm(vote != null && vote.State == "open" ? "A night vote is open: type {yescmd} or {nocmd}." : "Night votes start in the evening. Type {yescmd} or {nocmd} when one is open.",
                    "yescmd", "/" + config.YesCommand, "nocmd", "/" + config.NoCommand));
            });
            cmd.AddChatCommand(config.YesCommand, this, (BasePlayer p, string c, string[] args) => Cast(p, true));
            cmd.AddChatCommand(config.NoCommand, this, (BasePlayer p, string c, string[] args) => Cast(p, false));
            regCmds.Clear(); regCmds.AddRange(new[] { config.MenuCommand, config.YesCommand, config.NoCommand });
        }
        private void UnregisterCmds()
        {
            foreach (var c in regCmds) try { cmd.RemoveChatCommand(c, this); } catch { }
            regCmds.Clear();
        }
        private void OnServerInitialized() { StoreImages(); tick = timer.Every(2f, Tick); foreach (var p in BasePlayer.activePlayerList) ShowLauncher(p); }
        private void Unload()
        {
            foreach (var p in BasePlayer.activePlayerList) { CuiHelper.DestroyUi(p, UiVote); CuiHelper.DestroyUi(p, UiRoot); CuiHelper.DestroyUi(p, UiLaunch); }
        }
        private void OnPlayerConnected(BasePlayer p)
        {
            if (p == null) return;
            timer.Once(5f, () => ShowLauncher(p));   // after the HUD has loaded
            if (vote != null) timer.Once(2f, () => { if (p != null && p.IsConnected) DrawVote(p); });
        }

        #endregion

        #region Images (stored once, sent by id)

        private readonly Dictionary<string, string> img = new Dictionary<string, string>();
        // category tabs and filter rows stay flat (no button gradient)
        private string FlatBtn(Ui ui, string parent, string color, Dictionary<string, object> rect, string label, int size, string tcolor, string cmd, string name = null)
        { Ui.Flat = true; try { return ui.Button(parent, color, rect, label, size, tcolor, cmd, name); } finally { Ui.Flat = false; } }
        private void StoreImages()
        {
            foreach (var kv in Images)
            {
                try { img[kv.Key] = FileStorage.server.StoreByCrc(CommunityEntity.ServerInstance.net.ID, FileStorage.Type.png, Convert.FromBase64String(kv.Value)).ToString(); }
                catch (Exception ex) { PrintWarning($"Could not store image {kv.Key}: {ex.Message}"); }
            }
            Ui.BtnGrad = Img("grad_btn");   // the buttons' gradient
        }
        private string Img(string key) { string v; return img.TryGetValue(key, out v) ? v : ""; }
        private static string Fm(float v) => v.ToString("0.####", CultureInfo.InvariantCulture);

        #endregion

        private class Ui
        {
            public readonly List<object> E = new List<object>();
            private static int n;
            public string Name(string p = "SN") => p + "." + (++n);

            public static Dictionary<string, object> R(float x1, float y1, float x2, float y2, bool raw = false)
            {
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
                var q = name == "SN.Main" ? new[] { 0f, 0f, W, H } : Abs100(parent);
                float[] r100 = null;
                if (q != null)
                {
                    float qw = q[2] - q[0], qh = q[3] - q[1];
                    r100 = name == "SN.Main" ? q : new[] { Mathf.Round(q[0] + a[0] * qw), Mathf.Round(q[1] + a[1] * qh), Mathf.Round(q[0] + b[0] * qw), Mathf.Round(q[1] + b[1] * qh) };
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
            public static Func<string, string> Tr = t => t;   // the player's language: every label goes through this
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
            public void ItemIconTint(string parent, int itemId, Dictionary<string, object> rect, string tint)
                => Add(parent, null, new Dictionary<string, object> { ["type"] = "UnityEngine.UI.Image", ["itemid"] = itemId, ["color"] = C(tint) }, rect);
            // a text box players can select and copy (CTRL + C) but not change
            public void ReadOnly(string parent, string text, int size, Dictionary<string, object> rect, string align)
                => Add(parent, null, new Dictionary<string, object>
                {
                    ["type"] = "UnityEngine.UI.InputField", ["text"] = text ?? "", ["fontSize"] = Fs(size), ["font"] = "robotocondensed-bold.ttf",
                    ["align"] = align, ["color"] = C(BRIGHT), ["readOnly"] = true, ["characterLimit"] = 0
                }, rect);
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
                if (placeholder == null || !string.IsNullOrEmpty(text)) return;   // Rust keeps showing it over text it was given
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

        private static readonly Dictionary<string, string> Images = new Dictionary<string, string>
        {
            ["grad_side"] = "iVBORw0KGgoAAAANSUhEUgAAAAQAAAEACAYAAACUF9fcAAAAvElEQVR4Xu2XQQ6FMAhE8ev9r9wfN6ZI4zMT1C5gpxlmBqQNLq016+PnnszqxSmqQT6qH9WPLmocYBw2M1uyO8akGYjwbQNphgqTMkJwyqQzIVyBw2rdy6F1Rrg53Tk+SmHZRxCBVFB5h2MWlbW/2O4NHVsXEMGHwCGkfCQbnO6dP2J4boXiOOWd8jNUMji4H4wQzgtb51tbkOVagqygwtYzruCgwrKcMiWHsBnw6iQirlcW/m/g3ZI5AuIPNwsHKsVTttEAAAAASUVORK5CYII=",
            ["grad_top"] = "iVBORw0KGgoAAAANSUhEUgAAAAQAAAEACAYAAACUF9fcAAAAj0lEQVR4Xu2WwQqAMAxDq/j/n2xlt5UdCqFprbO3yfKSjCE7VPWWac55MQb4cImIRkP9HDm2FJcIaBEDsN1LQmnrQ/8ddoDzACTLX2phANBPSyLKURg50CIX/1r2CQZ0KZSY11ZhDvNAGzlygkW4NGYA0d8ioeTwoZvvoNQHoH0kEUkXRmOo3yWnHJCDL3kAJBXGfRL3RZkAAAAASUVORK5CYII=",
            ["fade_down"] = "iVBORw0KGgoAAAANSUhEUgAAAAQAAABACAYAAAA9ONYEAAAAZUlEQVR4XrWRSw6AIAwFARX0/geu6Q7eLBpJ7Y7J+5S0mtlZpvHHo+D+roAFYIQtUGSArrUAaIktVxi6oYAFAJfLUCD00M9BEVuQkQGaLoZQKH4BVfdACxTpYKn08ZssLRsKWABesQoE8OPwS20AAAAASUVORK5CYII=",
            ["grad_btn"] = "iVBORw0KGgoAAAANSUhEUgAAAAQAAABACAYAAAA9ONYEAAAAQUlEQVR4XmNkYGBIZkACLAwMDP/RBf5RQcXQMZQavh3WZtDEc4PFUDLcQQ0t1DCDcBbDsAW/tYwMDAxMyHkfAwAAvEo9/XSmQF0AAAAASUVORK5CYII=",
            ["arr_l"] = "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAD10lEQVR4Xu2aTWsTQRjHZ2a3odmYmt2gVhCLFKWCzUEaD0KPUsRzT56t+Cn6PdqDF0/9AGJuBaFQUgRTa5O+v1kqNtndhnZDu5lHnpANsdJXdnY3Or9DT2Uz//8888x/ZpcQiUQikUgkEolE8j9CoyYaAHBMjBAClFIuenz4Q5GhKZ5MT0+jCQAAwscn/AcuC4qllEKpVErfv3c7t770fRgrAADUyz6jY/FmulAo6JvrxdnD6j5sby7vF4vzWRQl0oTQe0Bz5jmK13u6c1pCy1YqlWNNS8QIAbN66IwMDAzmvf/ze5ZDXQJ/iL/ZnYtrWtY0LVdVu2K1Wq1OCNV7EtrHxcUvz3E5jI+P+z7e0CrgL/FxLWtZlssYa6x5SilxXff47t3e2OHR0cc7vX2vsElin/CzCkJpMBeJR+r1umsYeswyrdlflZ3XfopuJ/AKuIx4zrmbSqVU5+gobx7URjKZjCli9hHf19R5XEm884f4xhZ57sOvSWAGXFm83Zp5FO979/cIxICoig9kCURZvHADoi5eqAGdIF6YAZ0iXogBGFexa3vZ/nTCQ1r7PG51AXX7s/A1CTbDCp+ZmTH0nu5PmO3b423UxAupAOT+vVsfkj3JrG3bJ162b4rn6XRadRwnb9o/vYQndJ+/CN9ywNTUlIJpbWu19Iwx5WW5XKlTSru8AQAA17Q4M01z+thlLzKZYYy3oYr3tQJGR0cbD+yKsYSiNHw9HV1BVVUCBJb6+/vtubk5NEdIvL0KvlUA9jb8U1zZ+Vyv84Vk8obKOa97g6GUKgcHVZ42jLHNtdLk0NDQCZ5FvHvAsPD1NOiVNF5lJRNajhCiO47DGWMtowHATacN1TStyQf9j8cAQEHzRB12LsLPCsBZ5tgL8AqratkjhBIzHo8zznnrMEMpVcvliqvrqTfrq4sTlFKsktAqwdcKaGt4KqXULc5/ySb1mzkC0a0EXyugbb27eJM7MPg0XzWjXQlCDECwAjrBBGEGdIoJQg3oBBOEGxB1EwIxIMomCNkGzwMb4zW2SO91ue/ROXADGoeES5hACDkxDKPLtq2JvgcDb/+J9wJXyQl4rsKXpKlUamxjrfgeo7KI7wUC6wGnOSsnAAAeo/HWCBhjiuPUiOuefL0o01+XUJZAO2csB1dRFJZIJJhdPRh7+PDJZBTuDoThfQCBZ4cf2yvlvd0N2Ntdh7Xlb2+8niHsx6NCy4TifHZjbdFeXVp4F4T4yDjb7Al4RZZfLRQebZXL5Wbnd0VOUug94DTNTo/7PX4MIeylaKQJ+5pMIpFIJBKJRCL5D/gNdC2JwL4oSjYAAAAASUVORK5CYII=",
            ["arr_r"] = "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAADpUlEQVR4Xu2aTU8TQRjHd3a3hC19260h8SUgYLTGiBcaExK98iW8eKhe/QZw8UsUE09e4AOQHkxJPClEEgqxUgoSIuHAdktftg3szpgHdrGiGIGZ7RDnd2lCw27/v3l7ZnYlSSAQCAQCgUAgELCEEIJYXv+iyBf9x/NACDm6j//JE8wFQMvPz8/LG4VCP0II8yaBqQBCiIoQIgM3+zNKJLRWLBbSngSVp17ABAgPF94orWR2dzbJ7s438n173SwWPqe94cCFBCY9ALo5QsgplVYykWgs22q1caPRcCQJGVE9ngMJ8L0vqZtQF+CFx+trhVfRvkjWtm3XdV2kKIrabrddiUg6TxKoC/BR1dAjTeuVMMauLMuIECIhhJRWq4V5kkBdgDfJodvDqefVajVrGEaPJEmHvhhZlmWeJFAX4ANDYXAo9dKyrGnD0EOEEIdHCUwEwNJ3XPcQZWjk/gvLqk4nk4bKowQmAgBPAhQ+XEtgJuCqSGAq4CpIYC6AdwmBCOBZQmACeJUQqIDLSpiZmVFo7xu6dkrjnRDBpsndLH/J6noiY5oVByF0skvEGGNN06CRrHrTnkilHi74ew1aIgLvAT6n64T9au0NFEsQ+lTF6IZCqh6L9L3N5/NwvgC1BbWG65qAzuGwuLgYGhy+lzErlWwsFpUJIW6HBKVebziKIj9I3bn1xPs7td9N7UKXAI2NjR2Wy+U4ktBdxznaMpxuYeS6WDo8wE34cnZ29hK3+5Wunsr443l5+YPeo+JcJKKnTdPEsGPs2FQdJpNGqNFozA2M3PsE3R/mDVoGuibgZ/hlXY/35jRNg/COLMudk6CTSCRC9Vp9YXtn7xmt0J10ZQj8Hj6crlarfwqvtmx7waq1J8bHxyuTk5OwasBOkxqB94BzhW8dhx8dHbVoL38nkyw1lf/AucPvsw0PBCaAx/CBCeA1fCACeA7PXADv4ZkKuArhmQnwqjW8DEVODIqcv6zzsNQFMNufBfU6wAtPlpbyCSOuzWlhLW1ZZxQ5XQ7PrAcAN64Pv0voiceVinUAzwX9FsD4qLxVeQjPRMDU1NTRTq5ima9r+7W9cDjcA88HEULchQeoHSx04k+A8EJEtE/LSRLSbbt5AM8J7Sb78pYL/Gf/IGF7q7TXrO+Rrc3iR5gY4Qfy9qoME07eEvm6+rRcWn1fLBav/TfhfaClYWWA8zz4pHmeRwMmc8BpvO4O98K09/MCgUAgEAgEAoFAcBF+ABVhl23+DIi2AAAAAElFTkSuQmCC",
            ["moon"] = "iVBORw0KGgoAAAANSUhEUgAAAIAAAACACAYAAADDPmHLAAACzElEQVR4Xu3d4U6EMBBFYdf4/q+MwQSD67LAdGZ6pz3ffyN0Du2iMX58AAAAAAAAAAAAAAAAAACga1mWRffqtHxpXY4dQ7d52L5Mw9HQH49H6fvKVHKh3j3tDP+eUgGcbfMM/74SnwHOBg876R3gzuB5+m0+bV8Wj+HnkAzgzvDRRuoIsAyerb+NzA5gGT7aSQRgHT5Pf7vuAViHDx9dA2D4/XULoHX4bP8+ugTQOnz4SQ+A4WtJD8AD27+f1AB4+vWkBcDwNaUEwPB1pQTgifPfV3gAPP3awgOAttAAePr1hQYAfWEB8PTXEBYAaggJgKe/jpAAUAcBTM49ALb/WtwDQC0EMDnXADK2/4zvMRPXAFAPAUyOACZXMgA+B/hxC4Ch1OQWAGoqGwA7jo+yAcAHAUyudAAcA+1KB4B25QNgF2hTPgC0GSIAdgG7IQJYEYHNMAHAZqgA2AXucwtA5c+2ieAetwCUEMF1QwaA64YNgF3gmmED4NXwGtcAVD4I7rETvOcagKo1AkJ4bYoANkTwn3sAiscAR8Ix9wAqqHgkRF3zlAFUOxIij66w/xoWedERFI+u5zWMuMYS/zo2w7bYEYt8V+bDE7YDjPCDmMwYzoYedS3sAG/shxIxgLOhZwjdAUbYBY5YgrAO3PK9rmIHMLIOU034a2BkvTOIXr/wAKAtJYDoikeVsW4pAawybmYkWeuVFgARXJc1/FVqANCTHkBm3RVlr096ABwFx7KH3/UI6HGzynqtR5cdYNPrptX0XIeuAXAc9H897h7AzBH0fPI3EgHMGIHC8H/WXe08XI3ym7ZXVAYvtwPsqS2SF8X7kjkCnikuVgvV+5E8Ap5VPhJUB//7Kt5SdbZKIagPvmQAG+UQqgy+dACKIVQb/BAB7PXYFaoO/c8bV/Y5niEyhhGGPnwAr1iiGG3YAAAAAAAAAAAAAAAAmMA34C8UiN3tkyIAAAAASUVORK5CYII="
        };
    }
}
