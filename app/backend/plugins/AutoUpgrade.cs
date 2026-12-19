// AutoUpgrade - by BᴏᴛᴛʟᴇOꜰLᴇᴀɴ (works on Oxide/uMod and Carbon)
// Upgrade a whole base from its tool cupboard, paid with what's in the cupboard. Built from "AutoUpgrade Preview.html":
// a panel over the cupboard's upkeep box, in the same look as Welcome Menu's left panel, framing the cupboard's slots.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json;
using Oxide.Core;
using Oxide.Game.Rust.Cui;
using UnityEngine;

namespace Oxide.Plugins
{
    [Info("AutoUpgrade", "BᴏᴛᴛʟᴇOꜰLᴇᴀɴ", "0.7.4")]
    [Description("Upgrade the whole base from the tool cupboard, paid from the cupboard, a few blocks at a time")]
    public class AutoUpgrade : RustPlugin
    {
        #region Config

        private const string PermUse = "autoupgrade.use", PermAdmin = "autoupgrade.admin";
        private class Configuration
        {
            [JsonProperty("Need the autoupgrade.use permission (false = anyone authorised on the cupboard)")] public bool NeedPermission = true;
            [JsonProperty("Admin command (opens the panel anywhere, for the base you're standing in)")] public string AdminCommand = "aua";
            [JsonProperty("Keep the cupboard's toolbox row empty (it's under the panel, so things put there couldn't be taken out)")] public bool NoTools = true;
            [JsonProperty("Default speed (blocks upgraded per second)")] public int DefaultSpeed = 10;
            [JsonProperty("Group speeds (permission group: blocks per second)")] public Dictionary<string, int> Speeds = new Dictionary<string, int>();
            [JsonProperty("Skip blocks that were damaged in the last seconds (Rust's own rule is 30)")] public float AttackedSeconds = 30f;
            [JsonProperty("Theme colour (0 red, 1 green, 2 blue, 3 orange, 4 yellow, 5 purple, 6 pink, 7 teal, 8 grey, 9 custom)")] public int Theme = 0;
            [JsonProperty("Custom theme colour (colour code, used when the theme is CUSTOM)")] public string CustomColour = "#AA4735";
            [JsonProperty("Logo image (web address of a square PNG, best 128 x 128; empty = the AutoUpgrade logo)")] public string Logo = "";
            [JsonProperty("Background image (web address, best 1148 x 878 PNG/JPG; shown above the cupboard slots; empty = the theme colour)")] public string Background = "";
            [JsonProperty("Language (0 English, 1 Deutsch, 2 Français, 3 Español, 4 Русский)")] public int Language = 0;
            [JsonProperty("Players can pick their own language (settings icon)")] public bool PlayerLanguage = true;
            [JsonProperty("Group discounts (permission group: percent off, 100 = free)")] public Dictionary<string, int> Discounts = new Dictionary<string, int>();
            [JsonProperty("Chat icon (Steam ID whose profile picture shows next to messages, 0 = Rust icon)")] public string ChatIcon = "0";
            [JsonProperty("Chat prefix")] public string ChatPrefix = "[Auto Upgrade]";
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
            if (config.Messages == null) config.Messages = new Dictionary<string, string>();
            if (config.MessagesOff == null) config.MessagesOff = new List<string>();
            if (config.Discounts == null) config.Discounts = new Dictionary<string, int>();
            foreach (var k in ChatKeys) if (!config.Messages.ContainsKey(k)) config.Messages[k] = k;
            if (config.Speeds == null) config.Speeds = new Dictionary<string, int>();
            config.DefaultSpeed = Mathf.Clamp(config.DefaultSpeed, 1, 100);
            SaveConfig();
        }
        protected override void SaveConfig() => Config.WriteObject(config, true);

        private static readonly string[] ChatKeys =
        {
            "Upgrading {count} blocks to {grade}.",
            "Finished: {count} blocks upgraded to {grade}.",
            "Stopped: the cupboard ran out of {item}. {count} blocks were upgraded.",
            "Stopped: {count} blocks were upgraded.",
            "{count} blocks were skipped (recently damaged or something in the way).",
            "Only admins can use this.",
        };
        // each chat message has an ON / OFF button in the settings pop-up: turned off, it isn't sent
        private bool MsgOff(string def) => config.MessagesOff != null && config.MessagesOff.Contains(def);
        private string MsgText(string def) { string t; return !config.Messages.TryGetValue(def, out t) || string.IsNullOrEmpty(t) || t == def ? T(def) : t; }
        private string Cm(string def, params object[] kv)
        {
            if (MsgOff(def)) return "";
            string t; if (!config.Messages.TryGetValue(def, out t) || string.IsNullOrEmpty(t) || t == def) t = T(def);   // messages you haven't changed follow the language
            for (var i = 0; i + 1 < kv.Length; i += 2) t = t.Replace("{" + kv[i] + "}", Convert.ToString(kv[i + 1]));
            return t;
        }
        private void Reply(BasePlayer p, string m)
        {
            if (p == null || !p.IsConnected || string.IsNullOrEmpty(m)) return;   // (empty: a message turned off)
            var c = Acc(); ulong id; if (!ulong.TryParse(config.ChatIcon, out id)) id = 0;
            var pre = string.IsNullOrEmpty(config.ChatPrefix) ? "" : $"<color=#{(int)(c[0] * 255):x2}{(int)(c[1] * 255):x2}{(int)(c[2] * 255):x2}>{config.ChatPrefix}</color> ";
            p.SendConsoleCommand("chat.add", 2, id, pre + m);
        }

        #endregion

        #region Language: the panel, the settings pop-up and the default chat messages (settings > PANEL > LANGUAGE)

        private static readonly string[] LangNames = { "ENGLISH", "DEUTSCH", "FRANÇAIS", "ESPAÑOL", "РУССКИЙ" };
        private static readonly Dictionary<string, string[]> LangText = new Dictionary<string, string[]>
        {
            ["Upgrade the whole base, paid from this cupboard"] = new[] { "Die ganze Basis verbessern, bezahlt aus diesem Schrank", "Améliorer toute la base, payé par cette armoire", "Mejora toda la base, pagado con este armario", "Улучшить всю базу за счёт этого шкафа" },
            ["BASE"] = new[] { "BASIS", "BASE", "BASE", "БАЗА" },
            ["{0} BLOCKS"] = new[] { "{0} BLÖCKE", "{0} BLOCS", "{0} BLOQUES", "{0} БЛОКОВ" },
            ["WOOD"] = new[] { "HOLZ", "BOIS", "MADERA", "ДЕРЕВО" },
            ["STONE"] = new[] { "STEIN", "PIERRE", "PIEDRA", "КАМЕНЬ" },
            ["METAL"] = new[] { "METALL", "MÉTAL", "METAL", "МЕТАЛЛ" },
            ["HQM"] = new[] { "HQM", "HQM", "HQM", "МВК" },
            ["UPGRADING"] = new[] { "WIRD VERBESSERT", "AMÉLIORATION", "MEJORANDO", "УЛУЧШЕНИЕ" },
            ["ALL BLOCKS"] = new[] { "ALLE BLÖCKE", "TOUS LES BLOCS", "TODOS LOS BLOQUES", "ВСЕ БЛОКИ" },
            ["{0} OR BETTER"] = new[] { "{0} ODER BESSER", "{0} OU MIEUX", "{0} O MEJOR", "{0} ИЛИ ЛУЧШЕ" },
            ["TC HAS {0}"] = new[] { "IM SCHRANK {0}", "ARMOIRE : {0}", "EL ARMARIO TIENE {0}", "В ШКАФУ {0}" },
            ["SHORT BY {0}"] = new[] { "ES FEHLEN {0}", "IL MANQUE {0}", "FALTAN {0}", "НЕ ХВАТАЕТ {0}" },
            ["NOT ENOUGH"] = new[] { "ZU WENIG", "PAS ASSEZ", "NO ALCANZA", "НЕДОСТАТОЧНО" },
            ["UPGRADE"] = new[] { "VERBESSERN", "AMÉLIORER", "MEJORAR", "УЛУЧШИТЬ" },
            ["STOP"] = new[] { "STOPP", "ARRÊTER", "PARAR", "СТОП" },
            ["UPKEEP / 24H"] = new[] { "UNTERH. / 24H", "ENTRET. / 24H", "MANT. / 24H", "СОДЕРЖ. / 24Ч" },
            ["PROTECTED {0}"] = new[] { "GESCHÜTZT {0}", "PROTÉGÉ {0}", "PROTEGIDO {0}", "ЗАЩИЩЕНО {0}" },
            ["CUPBOARD"] = new[] { "SCHRANK", "ARMOIRE", "ARMARIO", "ШКАФ" },
            ["{0} / 24 SLOTS"] = new[] { "{0} / 24 PLÄTZE", "{0} / 24 EMPLACEMENTS", "{0} / 24 HUECOS", "{0} / 24 ЯЧЕЕК" },
            ["Out of {0}: put more in, then UPGRADE again"] = new[] { "Kein {0} mehr: mehr hineinlegen, dann erneut VERBESSERN", "Plus de {0} : ajoutez-en, puis AMÉLIORER à nouveau", "Sin {0}: pon más y vuelve a MEJORAR", "Закончилось: {0}. Добавьте ещё и снова УЛУЧШИТЬ" },
            ["FREE"] = new[] { "GRATIS", "GRATUIT", "GRATIS", "БЕСПЛАТНО" },
            ["SETTINGS"] = new[] { "EINSTELLUNGEN", "PARAMÈTRES", "AJUSTES", "НАСТРОЙКИ" },
            ["PANEL"] = new[] { "PANEL", "PANNEAU", "PANEL", "ПАНЕЛЬ" },
            ["LANGUAGE"] = new[] { "SPRACHE", "LANGUE", "IDIOMA", "ЯЗЫК" },
            ["THEME COLOUR"] = new[] { "FARBTHEMA", "COULEUR DU THÈME", "COLOR DEL TEMA", "ЦВЕТ ТЕМЫ" },
            ["RED"] = new[] { "ROT", "ROUGE", "ROJO", "КРАСНЫЙ" },
            ["GREEN"] = new[] { "GRÜN", "VERT", "VERDE", "ЗЕЛЁНЫЙ" },
            ["BLUE"] = new[] { "BLAU", "BLEU", "AZUL", "СИНИЙ" },
            ["CHAT"] = new[] { "CHAT", "CHAT", "CHAT", "ЧАТ" },
            ["CHAT ICON"] = new[] { "CHAT-SYMBOL", "ICÔNE DU CHAT", "ICONO DEL CHAT", "ИКОНКА ЧАТА" },
            ["CHAT PREFIX"] = new[] { "CHAT-PRÄFIX", "PRÉFIXE DU CHAT", "PREFIJO DEL CHAT", "ПРЕФИКС ЧАТА" },
            ["Steam ID (0 = Rust icon)"] = new[] { "Steam-ID (0 = Rust-Symbol)", "ID Steam (0 = icône Rust)", "ID de Steam (0 = icono de Rust)", "Steam ID (0 = значок Rust)" },
            ["Text in front of every message"] = new[] { "Text vor jeder Nachricht", "Texte devant chaque message", "Texto delante de cada mensaje", "Текст перед каждым сообщением" },
            ["MESSAGES"] = new[] { "NACHRICHTEN", "MESSAGES", "MENSAJES", "СООБЩЕНИЯ" },
            ["CLOSE"] = new[] { "SCHLIESSEN", "FERMER", "CERRAR", "ЗАКРЫТЬ" },
            ["Upgrading {count} blocks to {grade}."] = new[] { "{count} Blöcke werden auf {grade} verbessert.", "Amélioration de {count} blocs en {grade}.", "Mejorando {count} bloques a {grade}.", "Улучшение {count} блоков до {grade}." },
            ["Finished: {count} blocks upgraded to {grade}."] = new[] { "Fertig: {count} Blöcke auf {grade} verbessert.", "Terminé : {count} blocs améliorés en {grade}.", "Listo: {count} bloques mejorados a {grade}.", "Готово: {count} блоков улучшено до {grade}." },
            ["Stopped: the cupboard ran out of {item}. {count} blocks were upgraded."] = new[] { "Gestoppt: im Schrank ist kein {item} mehr. {count} Blöcke wurden verbessert.", "Arrêté : l'armoire n'a plus de {item}. {count} blocs ont été améliorés.", "Detenido: el armario se quedó sin {item}. Se mejoraron {count} bloques.", "Остановлено: в шкафу закончилось: {item}. Улучшено блоков: {count}." },
            ["Stopped: {count} blocks were upgraded."] = new[] { "Gestoppt: {count} Blöcke wurden verbessert.", "Arrêté : {count} blocs ont été améliorés.", "Detenido: se mejoraron {count} bloques.", "Остановлено: улучшено блоков: {count}." },
            ["{count} blocks were skipped (recently damaged or something in the way)."] = new[] { "{count} Blöcke wurden übersprungen (kürzlich beschädigt oder etwas im Weg).", "{count} blocs ont été ignorés (endommagés récemment ou quelque chose gêne).", "Se omitieron {count} bloques (dañados hace poco o algo en medio).", "Пропущено блоков: {count} (недавно повреждены или что-то мешает)." },
            ["GROUPS"] = new[] { "GRUPPEN", "GROUPES", "GRUPOS", "ГРУППЫ" },
            ["DISCOUNT"] = new[] { "RABATT", "RÉDUCTION", "DESCUENTO", "СКИДКА" },
            ["SPEED"] = new[] { "TEMPO", "VITESSE", "VELOCIDAD", "СКОРОСТЬ" },
            ["{0} / S"] = new[] { "{0} / S", "{0} / S", "{0} / S", "{0} / С" },
            ["Blocks upgraded per second. Players get the biggest discount and the fastest speed from their groups."] = new[] { "Verbesserte Blöcke pro Sekunde. Spieler bekommen den größten Rabatt und das schnellste Tempo ihrer Gruppen.", "Blocs améliorés par seconde. Les joueurs ont la plus grosse réduction et la vitesse la plus rapide de leurs groupes.", "Bloques mejorados por segundo. Los jugadores reciben el mayor descuento y la mayor velocidad de sus grupos.", "Блоков в секунду. Игроки получают самую большую скидку и самую высокую скорость своих групп." },
            ["DEFAULT LANGUAGE"] = new[] { "STANDARDSPRACHE", "LANGUE PAR DÉFAUT", "IDIOMA PREDETERMINADO", "ЯЗЫК ПО УМОЛЧАНИЮ" },
            ["PLAYER SETTINGS ICON"] = new[] { "EINSTELLUNGS-SYMBOL FÜR SPIELER", "ICÔNE DES PARAMÈTRES (JOUEURS)", "ICONO DE AJUSTES (JUGADORES)", "ЗНАЧОК НАСТРОЕК ДЛЯ ИГРОКОВ" },
            ["Players can pick their language from it"] = new[] { "Spieler können dort ihre Sprache wählen", "Les joueurs y choisissent leur langue", "Los jugadores eligen ahí su idioma", "Игроки выбирают там свой язык" },
            ["For players who haven't picked one"] = new[] { "Für Spieler, die keine gewählt haben", "Pour les joueurs qui n'en ont pas choisi", "Para jugadores que no han elegido", "Для игроков, которые не выбрали язык" },
            ["DECAYING"] = new[] { "VERFÄLLT", "SE DÉGRADE", "DETERIORÁNDOSE", "ГНИЁТ" },
            ["DONE"] = new[] { "FERTIG", "FAIT", "HECHO", "ГОТОВО" },
            ["NO BASE HERE"] = new[] { "KEINE BASIS HIER", "PAS DE BASE ICI", "NO HAY BASE AQUÍ", "ЗДЕСЬ НЕТ БАЗЫ" },
            ["Stand in a base to see it here"] = new[] { "Stell dich in eine Basis, um sie hier zu sehen", "Placez-vous dans une base pour la voir ici", "Ponte dentro de una base para verla aquí", "Встаньте в базе, чтобы увидеть её здесь" },
            ["Only admins can use this."] = new[] { "Nur Admins können das benutzen.", "Seuls les admins peuvent utiliser ceci.", "Solo los admins pueden usar esto.", "Это могут использовать только админы." },
            ["BACKGROUND IMAGE"] = new[] { "HINTERGRUNDBILD", "IMAGE DE FOND", "IMAGEN DE FONDO", "ФОНОВОЕ ИЗОБРАЖЕНИЕ" },
            ["ORANGE"] = new[] { "ORANGE", "ORANGE", "NARANJA", "ОРАНЖЕВЫЙ" },
            ["YELLOW"] = new[] { "GELB", "JAUNE", "AMARILLO", "ЖЁЛТЫЙ" },
            ["PURPLE"] = new[] { "LILA", "VIOLET", "MORADO", "ФИОЛЕТОВЫЙ" },
            ["PINK"] = new[] { "ROSA", "ROSE", "ROSA", "РОЗОВЫЙ" },
            ["TEAL"] = new[] { "TÜRKIS", "TURQUOISE", "TURQUESA", "БИРЮЗОВЫЙ" },
            ["GREY"] = new[] { "GRAU", "GRIS", "GRIS", "СЕРЫЙ" },
            ["CUSTOM"] = new[] { "EIGENE", "PERSO", "PERSONALIZADO", "СВОЙ" },
            ["CUSTOM COLOUR"] = new[] { "EIGENE FARBE", "COULEUR PERSO", "COLOR PERSONALIZADO", "СВОЙ ЦВЕТ" },
            ["APPEARANCE"] = new[] { "AUSSEHEN", "APPARENCE", "APARIENCIA", "ВНЕШНИЙ ВИД" },
            ["LOGO IMAGE"] = new[] { "LOGO-BILD", "IMAGE DU LOGO", "IMAGEN DEL LOGO", "ЛОГОТИП" },
            ["GENERAL"] = new[] { "ALLGEMEIN", "GÉNÉRAL", "GENERAL", "ОБЩИЕ" },
        };
        // each player can pick their own language (the settings icon); players who haven't use the server's default
        private Dictionary<ulong, int> playerLang = new Dictionary<ulong, int>();
        private int useLang = -1;   // the language of what's being drawn / sent right now (set by Use)
        private void Use(BasePlayer p) { int l; useLang = p != null && playerLang.TryGetValue(p.userID, out l) ? l : -1; }
        private int LangOf(BasePlayer p) { int l; return p != null && playerLang.TryGetValue(p.userID, out l) ? Mathf.Clamp(l, 0, 4) : Mathf.Clamp(config.Language, 0, 4); }
        private void SaveLangs() => Interface.Oxide.DataFileSystem.WriteObject("AutoUpgrade_Languages", playerLang);
        private string T(string s) { string[] t; var l = Mathf.Clamp(useLang >= 0 ? useLang : config.Language, 0, 4); return l > 0 && LangText.TryGetValue(s, out t) ? t[l - 1] : s; }
        private string T(string s, object a) => T(s).Replace("{0}", Convert.ToString(a, CultureInfo.InvariantCulture));

        #endregion

        #region Grades, costs, the cupboard

        private static readonly BuildingGrade.Enum[] Targets = { BuildingGrade.Enum.Wood, BuildingGrade.Enum.Stone, BuildingGrade.Enum.Metal, BuildingGrade.Enum.TopTier };
        private static readonly string[] GradeLabel = { "WOOD", "STONE", "METAL", "HQM" };
        private static readonly string[] GradeRes = { "wood", "stones", "metal.fragments", "metal.refined" };
        private const BindingFlags F = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        private static object Get(object o, string name)
        {
            if (o == null) return null; var t = o.GetType();
            var fi = t.GetField(name, F); if (fi != null) return fi.GetValue(o);
            var pi = t.GetProperty(name, F); return pi != null ? pi.GetValue(o, null) : null;
        }
        // what one block costs to go to a grade (Rust's own numbers for that block), cached by block type + grade
        private readonly Dictionary<long, List<KeyValuePair<int, int>>> costCache = new Dictionary<long, List<KeyValuePair<int, int>>>();
        private List<KeyValuePair<int, int>> Cost(BuildingBlock b, BuildingGrade.Enum g)
        {
            var key = (long)b.prefabID * 16 + (int)g;
            List<KeyValuePair<int, int>> res; if (costCache.TryGetValue(key, out res)) return res;
            res = new List<KeyValuePair<int, int>>();
            try
            {
                object cg = null;
                var gm = typeof(BuildingBlock).GetMethod("GetGrade", F, null, new[] { typeof(BuildingGrade.Enum), typeof(ulong) }, null);
                if (gm != null) cg = gm.Invoke(b, new object[] { g, 0UL });
                if (cg == null)
                {
                    var grades = Get(b.blockDefinition, "grades") as Array;
                    if (grades != null) foreach (var x in grades) { var gb = Get(x, "gradeBase"); if (gb != null && (BuildingGrade.Enum)Get(gb, "type") == g && Convert.ToUInt64(Get(gb, "skin") ?? 0UL) == 0) { cg = x; break; } }
                }
                IEnumerable<ItemAmount> list = null;
                if (cg != null)
                {
                    var cm = cg.GetType().GetMethods(F).FirstOrDefault(m => m.Name == "CostToBuild");
                    if (cm != null) list = cm.Invoke(cg, cm.GetParameters().Length == 1 ? new object[] { BuildingGrade.Enum.None } : new object[0]) as IEnumerable<ItemAmount>;
                    if (list == null) list = Get(cg, "costToBuild") as IEnumerable<ItemAmount>;
                }
                if (list != null) foreach (var a in list) if (a.itemDef != null) res.Add(new KeyValuePair<int, int>(a.itemDef.itemid, Mathf.CeilToInt(a.amount)));
            }
            catch (Exception ex) { PrintWarning("Reading a block's cost: " + ex.Message); }
            costCache[key] = res; return res;
        }
        private static int Has(BuildingPrivlidge tc, int itemId) => tc == null || tc.inventory == null ? 0 : tc.inventory.itemList.Where(i => i.info.itemid == itemId).Sum(i => i.amount);
        private static bool CanGo(BuildingBlock b, BuildingGrade.Enum g) => b != null && !b.IsDestroyed && b.grade < g;
        private List<BuildingBlock> Blocks(BuildingPrivlidge tc) { var bld = tc?.GetBuilding(); return bld == null ? new List<BuildingBlock>() : bld.buildingBlocks.Where(b => b != null && !b.IsDestroyed).ToList(); }
        private class Need { public int Blocks; public Dictionary<int, int> Items = new Dictionary<int, int>(); }
        private Need Needed(BuildingPrivlidge tc, BuildingGrade.Enum g, List<BuildingBlock> all, int disc)
        {
            var n = new Need(); var raw = new Dictionary<int, int>();
            foreach (var b in all) if (CanGo(b, g)) { n.Blocks++; foreach (var c in Cost(b, g)) { int v; raw.TryGetValue(c.Key, out v); raw[c.Key] = v + c.Value; } }
            foreach (var kv in raw) { var v = Pay(kv.Value, disc); if (v > 0) n.Items[kv.Key] = v; }
            return n;
        }
        // the player's discount: the biggest of their permission groups' (admins set them with the settings icon)
        private int Discount(BasePlayer p)
        {
            var best = 0;
            foreach (var g in permission.GetUserGroups(p.UserIDString)) { int d; if (config.Discounts.TryGetValue(g, out d)) best = Math.Max(best, d); }
            return Mathf.Clamp(best, 0, 100);
        }
        // the player's speed: the fastest of their groups' (blocks per second; groups not set use the default)
        private static readonly int[] SpeedOpts = { 1, 2, 5, 10, 15, 20, 30, 50, 100 };
        private int GroupSpeed(string g) { int s; return config.Speeds.TryGetValue(g, out s) ? Mathf.Clamp(s, 1, 100) : config.DefaultSpeed; }
        private int Speed(BasePlayer p)
        {
            var best = config.DefaultSpeed;
            foreach (var g in permission.GetUserGroups(p.UserIDString)) best = Math.Max(best, GroupSpeed(g));
            return best;
        }
        private static int Pay(int amount, int disc) => disc >= 100 ? 0 : Mathf.CeilToInt(amount * (100 - disc) / 100f);
        private bool IsAdmin(BasePlayer p) => p.IsAdmin || permission.UserHasPermission(p.UserIDString, PermAdmin);

        #endregion

        #region Upgrading (a few blocks each step)

        private class Job { public int Disc, Per; public BuildingPrivlidge Tc; public BuildingGrade.Enum Grade; public ulong By; public Queue<BuildingBlock> Todo; public int Done, Total, Skipped; public Timer T; }
        private readonly Dictionary<ulong, Job> jobs = new Dictionary<ulong, Job>();   // by cupboard
        private static ulong Id(BaseEntity e) => e != null && e.net != null ? e.net.ID.Value : 0;
        private void StartJob(BasePlayer p, BuildingPrivlidge tc, int gi)
        {
            Use(p);
            if (jobs.ContainsKey(Id(tc))) return;
            var g = Targets[gi]; var all = Blocks(tc);
            var center = tc.transform.position;
            var list = all.Where(b => CanGo(b, g)).OrderBy(b => (b.transform.position - center).sqrMagnitude).ToList();   // nearest the cupboard first
            if (list.Count == 0) return;
            var disc = Discount(p); var need = Needed(tc, g, all, disc);
            if (need.Items.Any(kv => Has(tc, kv.Key) < kv.Value)) return;   // the panel shows NOT ENOUGH
            var rate = Speed(p);   // up to 10 a second: one block at a time; faster: a few every tenth of a second
            var job = new Job { Per = rate >= 10 ? Mathf.CeilToInt(rate / 10f) : 1, Disc = disc, Tc = tc, Grade = g, By = p.userID, Todo = new Queue<BuildingBlock>(list), Total = list.Count };
            jobs[Id(tc)] = job;
            Reply(p, Cm("Upgrading {count} blocks to {grade}.", "count", list.Count, "grade", GradeLabel[gi]));
            job.T = timer.Every(rate >= 10 ? 0.1f : 1f / rate, () => Step(job, gi));
            Refresh(tc);
        }
        private void Step(Job job, int gi)
        {
            var tc = job.Tc;
            if (tc == null || tc.IsDestroyed) { EndJob(job, null); return; }
            var by = BasePlayer.FindByID(job.By) ?? BasePlayer.FindSleeping(job.By);
            for (var k = 0; k < job.Per && job.Todo.Count > 0; k++)
            {
                var b = job.Todo.Peek();
                if (!CanGo(b, job.Grade)) { job.Todo.Dequeue(); job.Total = Math.Max(job.Done, job.Total - 1); continue; }
                if (b.SecondsSinceAttacked < config.AttackedSeconds || b.IsUpgradeBlocked()) { job.Todo.Dequeue(); job.Skipped++; continue; }
                if (Interface.CallHook("OnStructureUpgrade", b, by, job.Grade, 0UL) != null) { job.Todo.Dequeue(); job.Skipped++; continue; }   // other plugins (raid block etc.) can say no
                var cost = Cost(b, job.Grade).Select(c => new KeyValuePair<int, int>(c.Key, Pay(c.Value, job.Disc))).Where(c => c.Value > 0).ToList();   // with the starter's discount
                var shortOf = cost.FirstOrDefault(c => Has(tc, c.Key) < c.Value);
                if (shortOf.Value > 0) { EndJob(job, ItemManager.FindItemDefinition(shortOf.Key)?.displayName.english ?? "resources"); return; }
                foreach (var c in cost) tc.inventory.Take(null, c.Key, c.Value);
                job.Todo.Dequeue();
                b.ChangeGradeAndSkin(job.Grade, 0, true, true);   // Rust's own upgrade: health, upkeep, the sound and effect
                job.Done++;
            }
            if (job.Todo.Count == 0) { EndJob(job, null); return; }
            Refresh(tc);
        }
        private void EndJob(Job job, string outOf)
        {
            job.T?.Destroy(); jobs.Remove(job.Tc != null ? Id(job.Tc) : 0);
            var p = BasePlayer.FindByID(job.By); var gl = GradeLabel[Array.IndexOf(Targets, job.Grade)]; Use(p);
            if (outOf != null) Reply(p, Cm("Stopped: the cupboard ran out of {item}. {count} blocks were upgraded.", "item", outOf.ToLower(), "count", job.Done));
            else if (job.Todo.Count == 0) Reply(p, Cm("Finished: {count} blocks upgraded to {grade}.", "count", job.Done, "grade", gl));
            else Reply(p, Cm("Stopped: {count} blocks were upgraded.", "count", job.Done));
            if (job.Skipped > 0) Reply(p, Cm("{count} blocks were skipped (recently damaged or something in the way).", "count", job.Skipped));
            if (job.Tc != null && !job.Tc.IsDestroyed) { if (outOf != null) lastMsg[Id(job.Tc)] = "Out of " + outOf.ToLower() + ": put more in, then UPGRADE again"; Refresh(job.Tc); }
        }
        private readonly Dictionary<ulong, string> lastMsg = new Dictionary<ulong, string>();

        #endregion

        #region Hooks

        private void Init()
        {
            permission.RegisterPermission(PermUse, this); permission.RegisterPermission(PermAdmin, this);
            if (cmd != null && !string.IsNullOrEmpty(config.AdminCommand)) cmd.AddChatCommand(config.AdminCommand.TrimStart('/'), this, (BasePlayer p, string c, string[] args) => OpenVirtual(p));
            try { playerLang = Interface.Oxide.DataFileSystem.ReadObject<Dictionary<ulong, int>>("AutoUpgrade_Languages") ?? new Dictionary<ulong, int>(); } catch { playerLang = new Dictionary<ulong, int>(); }
        }
        private void OnServerInitialized()
        {
            watch = timer.Every(0.5f, Watch);
            foreach (var kv in Images)
                try { img[kv.Key] = FileStorage.server.StoreByCrc(CommunityEntity.ServerInstance.net.ID, FileStorage.Type.png, Convert.FromBase64String(kv.Value)).ToString(); }
                catch (Exception ex) { PrintWarning($"Could not store image {kv.Key}: {ex.Message}"); }
        }
        private void Unload()
        {
            foreach (var j in jobs.Values.ToList()) j.T?.Destroy();
            foreach (var p in BasePlayer.activePlayerList) Hide(p);
        }
        private bool CanUse(BasePlayer p) => !config.NeedPermission || p.IsAdmin || permission.UserHasPermission(p.UserIDString, PermUse);
        private readonly Dictionary<ulong, BuildingPrivlidge> viewing = new Dictionary<ulong, BuildingPrivlidge>();
        private readonly HashSet<ulong> settingsOpen = new HashSet<ulong>();   // admins with the settings pop-up open
        // /aua (admins): the only way into the admin settings. Opens the settings pop-up with a fake cupboard on the right
        // (example base and contents, nothing real is used or paid), so theme, language and discounts can be seen as they change.
        // Opening a real cupboard is the same for admins as for players (the settings icon there is LANGUAGE only).
        private readonly Dictionary<ulong, BuildingPrivlidge> virt = new Dictionary<ulong, BuildingPrivlidge>();
        private bool IsVirt(BasePlayer p) => p != null && virt.ContainsKey(p.userID);
        private void OpenVirtual(BasePlayer p)
        {
            if (p == null) return;
            if (!IsAdmin(p)) { Use(p); Reply(p, Cm("Only admins can use this.")); return; }
            Hide(p);
            virt[p.userID] = null;   // a fake cupboard (example contents), so the settings can be tried out on it
            settingsOpen.Add(p.userID);   // opens onto the settings pop-up
            Show(p, null); Pop(p, true);
        }
        private void RefreshFake() { foreach (var id in virt.Keys.ToList()) { var q = BasePlayer.FindByID(id); if (q != null) Draw(q, null); } }
        private void OnLootEntity(BasePlayer p, BaseEntity e)
        {
            if (p != null && e is BuildingPrivlidge && IsVirt(p)) Hide(p);   // a real cupboard opened: the normal panel instead
            var tc = e as BuildingPrivlidge; if (p == null || tc == null || !CanUse(p) || !tc.IsAuthed(p)) return;
            viewing[p.userID] = tc; EmptyToolbox(p, tc); NextTick(() => { if (p != null && viewing.ContainsKey(p.userID)) Show(p, tc); });
        }
        private void OnLootEntityEnd(BasePlayer p, BaseCombatEntity e) { if (p != null && e is BuildingPrivlidge) Hide(p); }
        private void OnPlayerDisconnected(BasePlayer p) { if (p != null) Hide(p); }
        private void OnEntityKill(BuildingPrivlidge tc) { Job j; if (tc != null && jobs.TryGetValue(Id(tc), out j)) EndJob(j, null); }
        // the cupboard's contents changed: redraw for whoever is looking (once per tick)
        private readonly HashSet<ulong> dirty = new HashSet<ulong>();
        private void OnItemAddedToContainer(ItemContainer c, Item i) { Changed(c); KickTool(c, i); }
        // the cupboard's toolbox row (slots 24 to 28: building plans, hammers, wire tools...) sits under the panel, so while the
        // plugin is on nothing can go there: it couldn't be taken back out. Anything that's in there already goes back to the player.
        private const int ToolSlot = 24;
        private object CanAcceptItem(ItemContainer c, Item i, int pos)
        {
            if (!config.NoTools || !(c?.entityOwner is BuildingPrivlidge) || pos < ToolSlot) return null;
            return ItemContainer.CanAcceptResult.CannotAccept;
        }
        private void KickTool(ItemContainer c, Item i)
        {   // got in without picking a slot (shift-click): back to the player looking at the cupboard
            var tc = c?.entityOwner as BuildingPrivlidge; if (!config.NoTools || tc == null || i == null || i.position < ToolSlot) return;
            NextTick(() =>
            {
                if (i == null || i.parent != c || i.position < ToolSlot) return;
                var who = viewing.Where(kv => kv.Value == tc).Select(kv => BasePlayer.FindByID(kv.Key)).FirstOrDefault(q => q != null);
                if (who != null) who.GiveItem(i); else i.Drop(tc.transform.position + Vector3.up, Vector3.zero);
            });
        }
        private void EmptyToolbox(BasePlayer p, BuildingPrivlidge tc)
        {   // opened with things already in the toolbox row (from before the plugin): give them to the player
            if (!config.NoTools || tc.inventory == null) return;
            foreach (var it in tc.inventory.itemList.Where(x => x.position >= ToolSlot).ToList()) p.GiveItem(it);
        }
        // stacking onto a stack or taking part of one doesn't fire the add / remove hooks, so the open cupboards are also checked
        // twice a second and redrawn when their contents changed
        private readonly Dictionary<ulong, long> lastSig = new Dictionary<ulong, long>();
        private Timer watch;
        private static long Sig(BuildingPrivlidge tc) { long s = 0; if (tc.inventory != null) foreach (var i in tc.inventory.itemList) s = s * 31 + i.info.itemid * 7919L + i.amount * 13L + i.position; return s; }
        private void Watch()
        {
            foreach (var tc in viewing.Values.Where(t => t != null && !t.IsDestroyed).Distinct().ToList())
            {
                var id = Id(tc); var s = Sig(tc); long old;
                if (lastSig.TryGetValue(id, out old) && old != s && !jobs.ContainsKey(id)) { lastMsg.Remove(id); Refresh(tc); }
                lastSig[id] = s;
            }
        }
        private void Changed(ItemContainer c)
        {
            var tc = c?.entityOwner as BuildingPrivlidge; if (tc == null || jobs.ContainsKey(Id(tc)) || !viewing.ContainsValue(tc)) return;
            var id = Id(tc); if (dirty.Add(id)) NextTick(() => { dirty.Remove(id); lastMsg.Remove(id); Refresh(tc); });
        }

        [ConsoleCommand("au")]
        private void CmdAu(ConsoleSystem.Arg arg)
        {
            var p = arg.Player(); if (p == null || arg.Args == null || arg.Args.Length == 0) return;
            var a = arg.Args.Select(x => x.ToString()).ToArray();   // (newer Rust gives the arguments as StringView, not string)
            BuildingPrivlidge tc; var inVirt = IsVirt(p) && IsAdmin(p);
            if (!viewing.TryGetValue(p.userID, out tc) && inVirt) tc = virt[p.userID];
            var ok = tc != null && !tc.IsDestroyed && CanUse(p) && (inVirt || tc.IsAuthed(p));
            if (!ok && !inVirt) return;
            if (a[0] == "vclose") { Hide(p); return; }   // the virtual panel's X
            int gi;
            if (ok && a[0] == "up" && a.Length > 1 && int.TryParse(a[1], out gi) && gi >= 0 && gi < 4) { lastMsg.Remove(Id(tc)); StartJob(p, tc, gi); }
            else if (ok && a[0] == "stop") { Job j; if (jobs.TryGetValue(Id(tc), out j)) EndJob(j, null); }
            if (a[0] == "up" || a[0] == "stop") return;
            var admin = IsAdmin(p) && inVirt;   // admin settings only through /aua
            switch (a[0])
            {   // the settings icon: everyone (players get LANGUAGE only)
                case "set": if (!admin && !config.PlayerLanguage) return; if (!settingsOpen.Remove(p.userID)) settingsOpen.Add(p.userID); Pop(p, true); Draw(p, tc); return;
                case "close": if (inVirt) { Hide(p); return; }   // /aua: CLOSE closes the panel too
                    settingsOpen.Remove(p.userID); Pop(p); Draw(p, tc); return;
                case "mylang":
                    {   // the player's own language: their panel, the pop-up and their chat messages
                        if ((!admin && !config.PlayerLanguage) || a.Length < 2) return;
                        playerLang[p.userID] = (LangOf(p) + (a[1] == "-1" ? -1 : 1) + 5) % 5; SaveLangs();
                        Show(p, tc); Pop(p); return;
                    }
            }
            if (!admin) return;   // the rest is the admins' settings
            var rest = string.Join(" ", a.Skip(2).ToArray()).Trim();
            switch (a[0])
            {
                case "opt":
                    {   // LANGUAGE / THEME COLOUR: the whole panel is drawn again for everyone looking
                        if (a.Length < 3) return; var dir = a[2] == "-1" ? -1 : 1;
                        if (a[1] == "lang") config.Language = (Mathf.Clamp(config.Language, 0, 4) + dir + 5) % 5;
                        else if (a[1] == "picon") { config.PlayerLanguage = !config.PlayerLanguage; if (!config.PlayerLanguage) settingsOpen.RemoveWhere(id => !virt.ContainsKey(id)); }   // PLAYER SETTINGS ICON
                        else if (a[1] == "theme") config.Theme = (Mathf.Clamp(config.Theme, 0, ThemeNames.Length - 1) + dir + ThemeNames.Length) % ThemeNames.Length;
                        else return;
                        SaveConfig(); Redraw(); return;
                    }
                case "text":
                    {   // CHAT ICON / CHAT PREFIX, typed in the pop-up (Rust sends it on ENTER); empty puts the default back
                        if (a.Length < 2) return; var def = new Configuration();
                        if (a[1] == "icon") { ulong id; config.ChatIcon = rest == "" ? "0" : ulong.TryParse(rest, out id) && (id == 0 || id > 76561197960265728UL) ? rest : config.ChatIcon; }
                        else if (a[1] == "prefix") config.ChatPrefix = rest == "" ? def.ChatPrefix : rest;
                        else if (a[1] == "colour") { config.CustomColour = HexOk(rest) ?? config.CustomColour; SaveConfig(); Redraw(); return; }   // a colour code like #AA4735
                        else if (a[1] == "logo") { config.Logo = rest.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? rest : ""; SaveConfig(); Redraw(); return; }   // your own logo in the top bar
                        else if (a[1] == "bg") { config.Background = rest.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? rest : ""; SaveConfig(); Redraw(); return; }   // the panels drawn again with it
                        else return;
                        SaveConfig(); var saved = a[1] == "icon" ? config.ChatIcon : config.ChatPrefix;
                        if (saved != rest) PopInput(p, a[1], saved, "au text " + a[1], a[1] == "icon" ? 17 : 40); return;   // only that box, and only if it was empty or refused   // only that box (no jump back to the top)
                    }
                case "msgoff":
                    {   // a chat message's ON / OFF button: only that button is drawn again
                        int k; if (a.Length < 2 || !int.TryParse(a[1], out k) || k < 0 || k >= ChatKeys.Length) return;
                        if (!config.MessagesOff.Remove(ChatKeys[k])) config.MessagesOff.Add(ChatKeys[k]); SaveConfig(); PopMsgOn(p, k); return;
                    }
                case "msg":
                    {   // a chat message (ENTER); empty puts the default back
                        int k; if (a.Length < 2 || !int.TryParse(a[1], out k) || k < 0 || k >= ChatKeys.Length) return;
                        config.Messages[ChatKeys[k]] = rest == "" || rest == T(ChatKeys[k]) ? ChatKeys[k] : rest; SaveConfig(); if (rest == "") PopInput(p, "m" + k, MsgText(ChatKeys[k]), "au msg " + k, 250, T(ChatKeys[k])); return;
                    }
                case "disc":
                    {   // 5% steps, 0 to 100 (100 = free)
                        if (a.Length < 3 || !permission.GroupExists(a[1])) return;
                        int d; config.Discounts.TryGetValue(a[1], out d);
                        config.Discounts[a[1]] = Mathf.Clamp(d + (a[2] == "-1" ? -5 : 5), 0, 100); SaveConfig();
                        foreach (var t in viewing.Values.Distinct().ToList()) Refresh(t);
                        RefreshFake();   // the fake cupboard shows the new discount too
                        foreach (var id in settingsOpen.ToList()) PopDisc(BasePlayer.FindByID(id), a[1]); return;   // only that value (no jump back to the top)
                    }
                case "speed":
                    {   // blocks per second, through the speed steps (1 to 100)
                        if (a.Length < 3 || !permission.GroupExists(a[1])) return;
                        var i = Array.IndexOf(SpeedOpts, GroupSpeed(a[1])); if (i < 0) i = Array.IndexOf(SpeedOpts, 10);
                        config.Speeds[a[1]] = SpeedOpts[Mathf.Clamp(i + (a[2] == "-1" ? -1 : 1), 0, SpeedOpts.Length - 1)]; SaveConfig();
                        foreach (var id in settingsOpen.ToList()) PopSpeed(BasePlayer.FindByID(id), a[1]); return;
                    }
            }
        }
        // after a theme or language change: everything drawn again (and the pop-up back on top for admins who have it open)
        private void Redraw()
        {
            foreach (var kv in virt.Where(v => v.Value == null).ToList())
            {   // virtual panels away from a base
                var q = BasePlayer.FindByID(kv.Key); if (q == null) continue;
                Show(q, null); if (settingsOpen.Contains(q.userID)) Pop(q);
            }
            foreach (var kv in viewing.ToList())
            {
                var q = BasePlayer.FindByID(kv.Key); if (q == null || kv.Value == null || kv.Value.IsDestroyed) continue;
                Show(q, kv.Value); if (settingsOpen.Contains(q.userID)) Pop(q);
            }
        }

        #endregion

        #region UI

        // Rust's inventory screen is laid out on 1920 x 1080 and scales with the screen's height, centred: so everything here
        // hangs from the bottom-middle of the screen with offsets on Rust's 1280 x 720 canvas, and lines up at any screen size.
        private const float K = 720f / 1080f;
        private const float FadeIn = 0.1f;   // fades in with Rust's inventory screen (about 0.1s); on close it goes at once, like Rust's (a fade-out only kept it on screen longer)
        private const float PX = 1247, PY = 108, PW = 574, PH = 816, M = 11, GAP = 6, BH = 74, TY = 9;   // PY 108: the top bar covers Rust's LOOT heading; BH: the top bar's height, TY: its contents' offset   // the box: 11 wider than the cupboard's slot grid each side
        private const float SX = 1258, SY = 547, S = 87, SG = 6;                         // Rust's slots: 6 x 4, 87 wide, 6 apart
        private const string UiBg = "AU.Bg", UiUnder = "AU.Under", UiPop = "AU.Pop";
        private readonly Dictionary<ulong, int> gen = new Dictionary<ulong, int>();
        private readonly Dictionary<string, string> img = new Dictionary<string, string>();
        private string Img(string k) { string v; return img.TryGetValue(k, out v) ? v : ""; }

        private static readonly float[][] AccentRgb = { new[] { 0.667f, 0.278f, 0.208f }, new[] { 0.365f, 0.447f, 0.220f }, new[] { 0.16f, 0.44f, 0.80f }, new[] { 0.80f, 0.42f, 0.12f }, new[] { 0.80f, 0.63f, 0.15f }, new[] { 0.48f, 0.30f, 0.72f }, new[] { 0.75f, 0.30f, 0.50f }, new[] { 0.13f, 0.56f, 0.53f }, new[] { 0.42f, 0.44f, 0.47f } };
        private static readonly string[] ThemeNames = { "RED", "GREEN", "BLUE", "ORANGE", "YELLOW", "PURPLE", "PINK", "TEAL", "GREY", "CUSTOM" };
        // theme colours: RED, GREEN, BLUE, ORANGE, YELLOW, PURPLE, PINK, TEAL, GREY, then CUSTOM (your own colour code, e.g. #AA4735)
        private static float[] HexRgb(string h)
        {
            h = (h ?? "").Trim().TrimStart('#'); int v;
            if (h.Length != 6 || !int.TryParse(h, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v)) return null;
            return new[] { ((v >> 16) & 255) / 255f, ((v >> 8) & 255) / 255f, (v & 255) / 255f };
        }
        private static string HexOk(string h) { var c = HexRgb(h); return c == null ? null : "#" + ((h ?? "").Trim().TrimStart('#')).ToUpperInvariant(); }
        private float[] ThemeRgb(int i, string custom) => i >= AccentRgb.Length ? (HexRgb(custom) ?? AccentRgb[0]) : AccentRgb[Mathf.Clamp(i, 0, AccentRgb.Length - 1)];

        private float[] Acc() => ThemeRgb(config.Theme, config.CustomColour);
        private string AccA(float a) { var c = Acc(); return Col(c[0], c[1], c[2], a); }
        private string AccShade(float k) { var c = Acc(); return Col(c[0] * k, c[1] * k, c[2] * k); }   // the X button's red, in the theme colour
        private static string Col(float r, float g, float b, float a = 1f) => Fm(r) + " " + Fm(g) + " " + Fm(b) + " " + Fm(a);
        private static string Rgb(int r, int g, int b, float a = 1f) => Col(r / 255f, g / 255f, b / 255f, a);
        private static string Fm(float v) => v.ToString("0.####", CultureInfo.InvariantCulture);
        // Rust draws see-through colours lighter than a browser does: correct them so they match the preview
        private static string Cc(string c)
        {
            var v = c.Split(' '); float a;
            if (v.Length < 4 || !float.TryParse(v[3], NumberStyles.Float, CultureInfo.InvariantCulture, out a) || a <= 0 || a >= 1) return c;
            return v[0] + " " + v[1] + " " + v[2] + " " + Fm(1f - Mathf.Pow(1f - a, 2.2f));
        }
        private static readonly string BRIGHT = Rgb(242, 242, 242), TEXT = Rgb(222, 219, 214), MUTED = Rgb(158, 158, 153), GREEN = Rgb(93, 114, 56), GREENTX = Rgb(204, 235, 128),
            GREY = Rgb(34, 34, 34), ROW = Rgb(41, 40, 39), REDTX = Rgb(230, 80, 62), NOTENOUGH = Rgb(74, 32, 26);
        // Welcome Menu's left panel: dark at the top, into the theme colour at the bottom (drawn in bands: Rust's UI has no gradients)
        // the dark area behind the panel (see Show): the colour Rust's blur gets under the cupboard slots
        private static readonly string SlotUnder = Rgb(26, 25, 23);
        private string GradAt(float t)
        {
            var c = Acc(); float a = Mathf.Clamp01((t - 0.3f) / 0.7f);
            return Col(Mathf.Lerp(26 / 255f, c[0] * .265f, a), Mathf.Lerp(25 / 255f, c[1] * .265f, a), Mathf.Lerp(23 / 255f, c[2] * .265f, a));
        }

        private class Cui
        {
            public readonly List<object> E = new List<object>(); private int n; private string pre;
            public float Fade;   // fades in over this many seconds (like Rust's own screens), 0 = at once
            public Cui(string pre) { this.pre = pre; }
            public void Prefix(string p) { pre = p; }
            public string Add(string parent, string name, params object[] comps)
            {
                name = name ?? pre + "." + (++n);
                if (Fade > 0) foreach (var c in comps.OfType<Dictionary<string, object>>())
                    { var t = c.ContainsKey("type") ? c["type"] as string : null; if (t == "UnityEngine.UI.Image" || t == "UnityEngine.UI.RawImage" || t == "UnityEngine.UI.Text" || t == "UnityEngine.UI.Button") c["fadeIn"] = Fade; }
                E.Add(new Dictionary<string, object> { ["name"] = name, ["parent"] = parent, ["components"] = comps.Where(c => c != null).ToList() }); return name;
            }
            public static Dictionary<string, object> L(float x1, float y1, float x2, float y2, float w, float h) => new Dictionary<string, object>
            { ["type"] = "RectTransform", ["anchormin"] = Fm(x1 / w) + " " + Fm(1 - y2 / h), ["anchormax"] = Fm(x2 / w) + " " + Fm(1 - y1 / h), ["offsetmin"] = "0 0", ["offsetmax"] = "0 0" };
            public static Dictionary<string, object> Screen(float x1, float y1, float x2, float y2) => new Dictionary<string, object>   // a 1920x1080 box, from the bottom-middle
            { ["type"] = "RectTransform", ["anchormin"] = "0.5 0", ["anchormax"] = "0.5 0", ["offsetmin"] = Fm((x1 - 960) * K) + " " + Fm((1080 - y2) * K), ["offsetmax"] = Fm((x2 - 960) * K) + " " + Fm((1080 - y1) * K) };
            public string Box(string p, string col, Dictionary<string, object> r, string name = null) => Add(p, name, new Dictionary<string, object> { ["type"] = "UnityEngine.UI.Image", ["color"] = Cc(col) }, r);
            public void Text(string p, string t, float px, Dictionary<string, object> r, string col, string align = "MiddleLeft", bool bold = true, string name = null)
                => Add(p, name, new Dictionary<string, object> { ["type"] = "UnityEngine.UI.Text", ["text"] = t, ["fontSize"] = Mathf.Max(6, Mathf.RoundToInt(px * K)), ["font"] = bold ? "robotocondensed-bold.ttf" : "robotocondensed-regular.ttf", ["align"] = align, ["color"] = Cc(col), ["verticalOverflow"] = "Overflow" }, r);   // Overflow: Unity skips text that's a little taller than its box
            public void Png(string p, string png, Dictionary<string, object> r, string tint = "1 1 1 1") { if (!string.IsNullOrEmpty(png)) Add(p, null, new Dictionary<string, object> { ["type"] = "UnityEngine.UI.RawImage", ["png"] = png, ["color"] = tint }, r); }
            public void Url(string p, string url, Dictionary<string, object> r) => Add(p, null, new Dictionary<string, object> { ["type"] = "UnityEngine.UI.RawImage", ["url"] = url, ["color"] = "1 1 1 1" }, r);   // a picture from a web address (Rust downloads it)
            public void Icon(string p, int itemId, Dictionary<string, object> r, float a = 1f) => Add(p, null, new Dictionary<string, object> { ["type"] = "UnityEngine.UI.Image", ["itemid"] = itemId, ["color"] = "1 1 1 " + Fm(a) }, r);
            public string Button(string p, string col, Dictionary<string, object> r, string label, float px, string tcol, string cmd, string grad, string name = null)
            {   // 25% brighter on hover, a little darker at the top (like the other plugins' buttons)
                var b = Add(p, name, new Dictionary<string, object> { ["type"] = "UnityEngine.UI.Button", ["color"] = Cc(col), ["command"] = cmd ?? "", ["normalColor"] = "0.8 0.8 0.8 1", ["highlightedColor"] = "1 1 1 1", ["pressedColor"] = "0.7 0.7 0.7 1", ["selectedColor"] = "0.8 0.8 0.8 1", ["colorMultiplier"] = 1.25f, ["fadeDuration"] = 0.08f }, r);
                if (!string.IsNullOrEmpty(grad)) Add(b, null, new Dictionary<string, object> { ["type"] = "UnityEngine.UI.RawImage", ["png"] = grad, ["color"] = "1 1 1 1" }, L(0, 0, 1, 1, 1, 1));
                Text(b, label, px, L(0, 0, 1, 1, 1, 1), tcol, "MiddleCenter"); return b;
            }
            public void Input(string p, string text, float px, Dictionary<string, object> r, string cmd, int limit, string placeholder = null, string name = null)
            {   // click, type, ENTER: Rust runs the command with the text
                var i = Add(p, name, new Dictionary<string, object> { ["type"] = "UnityEngine.UI.InputField", ["text"] = text ?? "", ["fontSize"] = Mathf.RoundToInt(px * K), ["font"] = "robotocondensed-bold.ttf", ["align"] = "MiddleLeft", ["color"] = BRIGHT, ["characterLimit"] = limit, ["command"] = cmd, ["needsKeyboard"] = true }, r);
                if (placeholder != null && string.IsNullOrEmpty(text)) Add(i, null, new Dictionary<string, object> { ["type"] = "UnityEngine.UI.Text", ["text"] = placeholder, ["fontSize"] = Mathf.RoundToInt(px * K), ["font"] = "robotocondensed-bold.ttf", ["align"] = "MiddleLeft", ["color"] = MUTED, ["placeholderParentId"] = i }, L(0, 0, 1, 1, 1, 1));
            }
            public string Scroll(string p, Dictionary<string, object> r, float contentH, string handle)   // Rust's scroll view, with its own draggable scrollbar on the right
                => Add(p, null, new Dictionary<string, object> { ["type"] = "UnityEngine.UI.Image", ["color"] = "0 0 0 0.004" }, new Dictionary<string, object>
                {
                    ["type"] = "UnityEngine.UI.ScrollView", ["vertical"] = true, ["horizontal"] = false, ["movementType"] = "Clamped", ["verticalNormalizedPosition"] = 1f,
                    ["scrollSensitivity"] = 40f, ["inertia"] = true, ["decelerationRate"] = 0.135f,
                    ["contentTransform"] = new Dictionary<string, object> { ["anchormin"] = "0 1", ["anchormax"] = "1 1", ["offsetmin"] = "0 -" + Fm(contentH * K), ["offsetmax"] = "0 0" },
                    ["verticalScrollbar"] = new Dictionary<string, object> { ["invert"] = false, ["autoHide"] = false, ["size"] = 5f * K, ["handleSprite"] = "assets/content/ui/ui.background.tga", ["trackSprite"] = "assets/content/ui/ui.background.tga",
                        ["handleColor"] = handle, ["highlightColor"] = handle, ["pressedColor"] = handle, ["trackColor"] = Cc("1 1 1 0.06") }
                }, r);
            public string Json() => JsonConvert.SerializeObject(E);
        }
        private static Dictionary<string, object> P(float x1, float y1, float x2, float y2) => Cui.L(x1, y1, x2, y2, PW, PH);
        // the menus' top bar: a little lighter at the top (same colours as Server Manager's top bar), drawn in bands
        private static void TopGrad(Cui ui, string parent, Func<float, float, Dictionary<string, object>> rect, float y1, float y2)
        {
            const int n = 6;
            for (var i = 0; i < n; i++)
            {
                float t = (i + .5f) / n, a = y1 + (y2 - y1) * i / n, b = y1 + (y2 - y1) * (i + 1) / n + (i < n - 1 ? 0.5f : 0);
                ui.Box(parent, Rgb(Mathf.RoundToInt(Mathf.Lerp(26, 21, t)), Mathf.RoundToInt(Mathf.Lerp(28, 21, t)), Mathf.RoundToInt(Mathf.Lerp(28, 21, t))), rect(a, Mathf.Min(y2, b)));   // solid, so Rust's LOOT heading under it doesn't show through
            }
        }
        // ‹ › buttons: Server Manager's arrow pictures on its grey (CHK)
        private void Arrow(Cui ui, string parent, Dictionary<string, object> r, int dir, string cmd)
        {
            var b = ui.Button(parent, Rgb(64, 64, 61), r, "", 12, BRIGHT, cmd, null);
            var png = Img(dir < 0 ? "arr_l" : "arr_r"); if (png != "") ui.Png(b, png, Cui.L(8, 8, 24, 24, 32, 32)); else ui.Text(b, dir < 0 ? "‹" : "›", 20, Cui.L(0, 0, 1, 1, 1, 1), BRIGHT, "MiddleCenter");
        }

        private void Hide(BasePlayer p)
        {
            viewing.Remove(p.userID); settingsOpen.Remove(p.userID); virt.Remove(p.userID);
            CuiHelper.DestroyUi(p, UiPop); CuiHelper.DestroyUi(p, UiBg); CuiHelper.DestroyUi(p, UiUnder);
        }
        private void Refresh(BuildingPrivlidge tc) { foreach (var kv in viewing.ToList()) if (kv.Value == tc) { var p = BasePlayer.FindByID(kv.Key); if (p != null) Draw(p, tc); } }

        // the parts that never change while the cupboard is open: background, top bar, the frame round the slots, the tiles behind them
        private void Show(BasePlayer p, BuildingPrivlidge tc)
        {
            Use(p);
            CuiHelper.DestroyUi(p, UiBg); CuiHelper.DestroyUi(p, UiUnder);
            var ui = new Cui("AU.s") { Fade = FadeIn }; var isVirt = IsVirt(p);
            if (isVirt) ui.Add("Overlay", UiBg, Cui.Screen(PX, PY, PX + PW, PY + PH), new Dictionary<string, object> { ["type"] = "NeedsCursor" });   // /aua: no inventory screen, so it brings the mouse itself
            else ui.Add("Overlay", UiBg, Cui.Screen(PX, PY, PX + PW, PY + PH));
            // background down to the slots, in bands
            float top = SY - PY; const int bands = 30;
            for (var i = 0; i < bands; i++) { float b1 = top * i / bands, b2 = top * (i + 1) / bands + 0.5f; ui.Box(UiBg, GradAt((b1 + b2) / 2 / PH), P(0, b1, PW, Mathf.Min(top, b2))); }
            // the frame round the slots (edges and the gaps between slots, never the slots), coloured by height
            float X0 = SX - PX, Y0 = SY - PY, x1 = X0 + 6 * S + 5 * SG, y1 = Y0 + 4 * S + 3 * SG;
            Action<float, float, float, float> piece = (a, b, c, d) =>
            {
                const int seg = 8;
                for (var i = 0; i < seg; i++) { float s1 = b + (d - b) * i / seg, s2 = b + (d - b) * (i + 1) / seg; ui.Box(UiBg, GradAt((s1 + s2) / 2 / PH), P(a, s1, c, s2 + (i < seg - 1 ? 0.5f : 0))); }
            };
            piece(0, Y0, X0, y1); piece(x1, Y0, PW, y1);
            ui.Box(UiBg, GradAt(1f), P(0, y1, PW, PH));
            for (var i = 1; i < 6; i++) piece(X0 + i * (S + SG) - SG, Y0, X0 + i * (S + SG), y1);
            for (var j = 1; j < 4; j++) ui.Box(UiBg, GradAt((Y0 + j * (S + SG)) / PH), P(X0, Y0 + j * (S + SG) - SG, x1, Y0 + j * (S + SG)));
            // BACKGROUND IMAGE: your own picture over the part above the cupboard slots (574 x 439 on a 1080p screen: make it
            // 1148 x 878 so it stays sharp). Not over the slots: that would cover them and stop dragging.
            if (!string.IsNullOrEmpty(config.Background)) ui.Url(UiBg, config.Background.Trim(), P(0, 0, PW, top));
            // top bar: logo tile with the red glow, title + subtitle
            TopGrad(ui, UiBg, (a, b) => P(0, a, PW, b), 0, BH); ui.Box(UiBg, "1 1 1 0.06", P(0, BH - 1, PW, BH));
            ui.Box(UiBg, AccA(.25f), P(0, 0, 58, BH));
            var tile = ui.Box(UiBg, AccA(.95f), P(13, 12 + TY, 45, 44 + TY));
            if (!string.IsNullOrEmpty(config.Logo)) ui.Url(tile, config.Logo.Trim(), Cui.L(0, 0, 1, 1, 1, 1)); else ui.Png(tile, Img("logo"), Cui.L(0, 0, 1, 1, 1, 1));   // LOGO IMAGE: your own, or the AutoUpgrade logo
            ui.Text(UiBg, "AUTO UPGRADE", 22, P(70, 7 + TY, 460, 31 + TY), BRIGHT);
            ui.Text(UiBg, T("Upgrade the whole base, paid from this cupboard"), 14, P(70, 30 + TY, 460, 50 + TY), BRIGHT, "MiddleLeft", false);
            // behind the whole panel, in Rust's "Under" layer (below the inventory, so dragging works): Rust's inventory blur picks up
            // what's under it, so with only small tiles behind the slots the bright world in the gaps blurred into the slots' edges.
            // One dark area the size of the panel gives the slots an even background instead.
            if (!isVirt)
            {
                ui.Add("Under", UiUnder, Cui.Screen(PX, PY, PX + PW, PY + PH));   // exactly the panel's size (bigger showed as a dark halo round it)
                ui.Box(UiUnder, SlotUnder, Cui.L(0, 0, 1, 1, 1, 1));
            }
            Draw(p, tc, ui);   // the cards etc. go in the same message, so everything appears together
            CuiHelper.AddUi(p, ui.Json());
        }

        // the parts that change: the cards, upkeep, the cupboard heading (drawn new, then the old ones removed: no blink)
        // how long the base is protected: Rust caches it, so ask for a fresh number when there's a way to (after things go in or out)
        private static readonly MethodInfo ProtForce = typeof(BuildingPrivlidge).GetMethod("GetProtectedMinutes", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance, null, new[] { typeof(bool) }, null);
        private float Protected(BuildingPrivlidge tc)
        {
            try { if (ProtForce != null) return Convert.ToSingle(ProtForce.Invoke(tc, new object[] { true })); } catch { }
            return tc.GetProtectedMinutes();
        }
        // /aua's fake cupboard: the same example base as the preview (60 blocks: 8 twig, 26 wood, 26 stone) and its cupboard
        private static readonly int[] FakeBlocks = Enumerable.Repeat(0, 8).Concat(Enumerable.Repeat(1, 26)).Concat(Enumerable.Repeat(2, 26)).ToArray();
        private static readonly int[] FakeCost = { 200, 300, 200, 25 };   // per wall-sized block
        private static readonly KeyValuePair<string, int>[] FakeSlots = new[] { "wood", "wood", "wood", "wood", "wood", "wood", "stones", "stones", "stones", "stones", "stones", "stones", "stones", "stones", "stones", "metal.fragments", "metal.fragments" }
            .Select(s => new KeyValuePair<string, int>(s, 1000)).Concat(new[] { new KeyValuePair<string, int>("metal.fragments", 500), new KeyValuePair<string, int>("metal.refined", 100), new KeyValuePair<string, int>("metal.refined", 100) }).ToArray();
        private static readonly Dictionary<string, int> FakeUpkeep = new Dictionary<string, int> { ["wood"] = 30, ["stones"] = 60, ["metal.fragments"] = 40, ["metal.refined"] = 5 };
        private static int FakeHas(string shortname) => FakeSlots.Where(s => s.Key == shortname).Sum(s => s.Value);
        private Need FakeNeed(int gi, int resId, int disc)
        {
            var n = new Need { Blocks = FakeBlocks.Count(b => b < gi + 1) };
            var c = Pay(n.Blocks * FakeCost[gi], disc); if (c > 0 && resId != 0) n.Items[resId] = c;
            return n;
        }
        private void Draw(BasePlayer p, BuildingPrivlidge tc, Cui into = null)
        {
            var isVirt = IsVirt(p);
            if (p == null || (tc == null && !isVirt) || (tc != null && tc.IsDestroyed)) return;
            Use(p); int g0; gen.TryGetValue(p.userID, out g0); var old = "AU.D" + g0; var name = "AU.D" + (g0 + 1); gen[p.userID] = g0 + 1;
            var ui = into ?? new Cui(name); if (into != null) ui.Prefix(name);   // redraws: no fade (they swap in place)
            ui.Add(UiBg, name, Cui.L(0, 0, 1, 1, 1, 1));
            var fake = tc == null;   // /aua: the fake cupboard (example numbers)
            var all = Blocks(tc); Job job = null; if (tc != null) jobs.TryGetValue(Id(tc), out job);
            var admin = IsAdmin(p) && isVirt; var gear = admin || config.PlayerLanguage; var open = gear && settingsOpen.Contains(p.userID); var disc = Discount(p);   // admin settings only through /aua
            ui.Text(name, $"<size={Mathf.RoundToInt(13 * K)}><color=#aaa59e>{T("BASE")}</color></size>  " + T("{0} BLOCKS", fake ? FakeBlocks.Length : all.Count), 16, P(PW - 240 - (isVirt ? 44 : 0), 0, PW - (gear ? 62 : 14) - (isVirt ? 44 : 0), BH), BRIGHT, "MiddleRight");
            if (isVirt) ui.Button(name, AccShade(.47f), P(PW - 52, 9 + TY, PW - 12, 47 + TY), "✕", 18, BRIGHT, "au vclose", Img("grad_btn"));   // /aua: the X closes it (the red X, like the other plugins)
            if (gear)
            {   // the settings icon (admins: all the settings; players: their language): green, red while open (like the other plugins)
                float gx = isVirt ? 44 : 0;
                var gb = ui.Button(name, open ? AccShade(.47f) : GREEN, P(PW - 52 - gx, 9 + TY, PW - 12 - gx, 47 + TY), "", 12, BRIGHT, "au set", Img("grad_btn"));
                ui.Png(gb, Img("gear"), Cui.L(10, 9, 30, 29, 40, 38));
            }
            float CW = (PW - 2 * M - 3 * GAP) / 4, CH = 250, cy = BH + M;   // 24px taller than before: the panel grew to cover LOOT
            var grad = Img("grad_btn");
            for (var i = 0; i < 4; i++)
            {
                float x = M + i * (CW + GAP); var g = Targets[i];
                var resId = ItemManager.FindItemDefinition(GradeRes[i])?.itemid ?? 0;
                var nd = fake ? FakeNeed(i, resId, disc) : Needed(tc, g, all, disc);
                int cost; nd.Items.TryGetValue(resId, out cost); var have = fake ? FakeHas(GradeRes[i]) : Has(tc, resId);
                var ok = fake ? have >= cost : nd.Items.All(kv => Has(tc, kv.Key) >= kv.Value); var mine = job != null && job.Grade == g;
                Func<float, float, float, float, Dictionary<string, object>> C = (a, b, c2, d) => P(x + a, cy + b, x + c2, cy + d);
                ui.Box(name, ROW, C(0, 0, CW, CH));
                ui.Box(name, "0 0 0 0.25", C(0, 0, CW, 32));
                ui.Text(name, T(GradeLabel[i]), 14, C(10, 0, CW - 10, 32), TEXT);
                if (disc > 0 && nd.Blocks > 0) { ui.Box(name, Rgb(93, 114, 56, .55f), C(CW - 52, 7, CW - 8, 25)); ui.Text(name, disc >= 100 ? T("FREE") : "-" + disc + "%", 12, C(CW - 52, 7, CW - 8, 25), GREENTX, "MiddleCenter"); }   // the player's group discount
                if (resId != 0) ui.Icon(name, resId, C(CW / 2 - 36, 38 + 12, CW / 2 + 36, 110 + 12), nd.Blocks > 0 ? 1f : 0.4f);
                if (mine)
                {
                    ui.Text(name, T("UPGRADING"), 13, C(10, 116 + 12, CW - 10, 136 + 12), MUTED);
                    ui.Text(name, $"{job.Done} / {job.Total}", 24, C(10, 134 + 12, CW - 10, 162 + 12), BRIGHT);
                    ui.Box(name, "1 1 1 0.06", C(10, 166 + 12, CW - 10, 176 + 12));
                    if (job.Done > 0) ui.Box(name, AccA(.95f), C(10, 166 + 12, 10 + (CW - 20) * Mathf.Clamp01((float)job.Done / Math.Max(1, job.Total)), 176 + 12));
                    ui.Button(name, AccShade(.47f), C(10, CH - 42, CW - 10, CH - 8), T("STOP"), 17, BRIGHT, "au stop", grad);
                }
                else if (nd.Blocks == 0)
                {   // nothing left below this grade
                    ui.Text(name, T("ALL BLOCKS"), 13, C(10, 116 + 12, CW - 10, 136 + 12), MUTED);
                    ui.Text(name, T("{0} OR BETTER", T(GradeLabel[i])), 12, C(10, 134 + 12, CW - 10, 162 + 12), MUTED);
                    ui.Box(name, Rgb(93, 114, 56, .35f), C(10, CH - 42, CW - 10, CH - 8));
                    ui.Text(name, T("DONE"), 17, C(10, CH - 42, CW - 10, CH - 8), GREENTX, "MiddleCenter");
                }
                else
                {
                    ui.Text(name, T("{0} BLOCKS", nd.Blocks), 13, C(10, 116 + 12, CW - 10, 136 + 12), MUTED);
                    ui.Text(name, "x" + cost.ToString("N0", CultureInfo.InvariantCulture), 26, C(10, 134 + 12, CW - 10, 164 + 12), ok ? BRIGHT : REDTX);   // red if the cupboard is short
                    ui.Text(name, ok ? T("TC HAS {0}", have.ToString("N0", CultureInfo.InvariantCulture)) : T("SHORT BY {0}", Math.Max(0, cost - have).ToString("N0", CultureInfo.InvariantCulture)), 12, C(10, 164 + 12, CW - 10, 182 + 12), ok ? MUTED : REDTX);
                    if (!ok) { ui.Box(name, NOTENOUGH, C(10, CH - 42, CW - 10, CH - 8)); ui.Text(name, T("NOT ENOUGH"), 15, C(10, CH - 42, CW - 10, CH - 8), REDTX, "MiddleCenter"); }
                    else if (job != null) { ui.Box(name, GREY, C(10, CH - 42, CW - 10, CH - 8)); ui.Text(name, T("UPGRADE"), 17, C(10, CH - 42, CW - 10, CH - 8), MUTED, "MiddleCenter"); }
                    else ui.Button(name, GREEN, C(10, CH - 42, CW - 10, CH - 8), T("UPGRADE"), 17, BRIGHT, fake ? "" : "au up " + i, grad);   // (the fake cupboard's does nothing)
                }
            }
            // upkeep per 24 hours + how long the base is protected (Rust's own numbers)
            float ry = cy + CH + GAP, RW = PW - 2 * M;
            ui.Box(name, ROW, P(M, ry, PW - M, ry + 42));
            ui.Text(name, T("UPKEEP / 24H"), 15, P(M + 14, ry, M + 120, ry + 42), TEXT);
            var up = new List<ItemAmount>(); float mins = 0;
            if (fake) foreach (var u in FakeUpkeep) { var d = ItemManager.FindItemDefinition(u.Key); if (d != null) up.Add(new ItemAmount(d, u.Value)); }
            else try { tc.CalculateUpkeepCostAmounts(up); mins = Protected(tc); } catch { }
            if (fake) mins = FakeUpkeep.Min(u => FakeHas(u.Key) / (float)u.Value) * 24f * 60f;   // how long the fake cupboard's contents last
            float ux = M + 120;
            foreach (var a in up.Where(a => a.itemDef != null && a.amount > 0).Take(4))
            {
                ui.Icon(name, a.itemDef.itemid, P(ux, ry + 10, ux + 22, ry + 32));
                ui.Text(name, "x" + Mathf.CeilToInt(a.amount).ToString("N0", CultureInfo.InvariantCulture), 15, P(ux + 25, ry, ux + 80, ry + 42), BRIGHT);
                ux += 72;
            }
            var safe = mins > 0; int h = Mathf.FloorToInt(mins / 60f);
            ui.Box(name, safe ? Rgb(93, 114, 56, .35f) : Rgb(170, 52, 38, .35f), P(M + RW - 150, ry + 6, M + RW - 6, ry + 36));
            ui.Text(name, safe ? T("PROTECTED {0}", $"{(h >= 24 ? h / 24 + "d " : "")}{h % 24}h") : T("DECAYING"), 14, P(M + RW - 150, ry + 6, M + RW - 6, ry + 36), safe ? GREENTX : Rgb(250, 120, 100), "MiddleCenter");
            // the cupboard heading
            string msg = null; if (tc != null) lastMsg.TryGetValue(Id(tc), out msg);
            var used = fake ? FakeSlots.Length : tc.inventory == null ? 0 : tc.inventory.itemList.Count(i => i.position < 24);
            if (isVirt)
            {   // /aua: no Rust slots here, so the cupboard's 24 slots are drawn (to look at: items go in and out at the cupboard itself)
                float X0 = SX - PX, Y0 = SY - PY;
                for (var j = 0; j < 4; j++) for (var i = 0; i < 6; i++)
                {
                    float sx = X0 + i * (S + SG), sy = Y0 + j * (S + SG);
                    ui.Box(name, ROW, P(sx, sy, sx + S, sy + S));
                    var n = j * 6 + i; if (n >= FakeSlots.Length) continue;
                    var d = ItemManager.FindItemDefinition(FakeSlots[n].Key); if (d == null) continue;
                    ui.Icon(name, d.itemid, P(sx + 8, sy + 4, sx + S - 8, sy + S - 17));
                    ui.Text(name, "x" + FakeSlots[n].Value.ToString("N0", CultureInfo.InvariantCulture), 20, P(sx, sy + S - 28, sx + S - 5, sy + S - 1), BRIGHT, "MiddleRight");
                }
            }
            ui.Text(name, T("CUPBOARD"), 17, P(M + 6, ry + 46, 300, SY - PY), TEXT);
            ui.Text(name, msg != null ? (tc == null ? msg : T("Out of {0}: put more in, then UPGRADE again", msg)) : T("{0} / 24 SLOTS", used), msg != null ? 13 : 15, P(PW - 330, ry + 46, PW - M - 6, SY - PY), msg != null && tc != null ? REDTX : MUTED, "MiddleRight", msg == null);
            if (into != null) return;
            CuiHelper.AddUi(p, ui.Json());
            CuiHelper.DestroyUi(p, old);
        }

        // admins: the settings pop-up (the settings icon), the same pop-up as Skip Night's settings: 672 x 480, in the middle of the screen
        // a change inside the list only redraws that one value (the whole pop-up drawn again would jump the list back to the top)
        private void PopDisc(BasePlayer p, string g) { int d; config.Discounts.TryGetValue(g, out d); PopVal(p, g, d >= 100 ? T("FREE") : d + "%", d > 0 ? GREENTX : MUTED); }
        private void PopSpeed(BasePlayer p, string g) { var v = GroupSpeed(g); PopVal(p, "s." + g, T("{0} / S", v), v != config.DefaultSpeed ? GREENTX : MUTED); }
        private const float PkW = 174;   // the two small pickers on a group's row
        private void PopMsgOn(BasePlayer p, int k)
        {   // a message's ON / OFF button and its text colour, drawn again (no jump back to the top of the list)
            if (p == null || !settingsOpen.Contains(p.userID)) return; Use(p);
            var on = !MsgOff(ChatKeys[k]); var ui = new Cui("AU.mo");
            ui.Text("AU.mr." + k, T(ChatKeys[k]), 14, Cui.L(13, 0, 500, 40, 602, 84), on ? TEXT : MUTED, "MiddleLeft", true, "AU.mt." + k);
            ui.Button("AU.mr." + k, on ? Rgb(64, 64, 61) : Rgb(20, 21, 23), Cui.L(514, 8, 594, 36, 602, 84), on ? "ON" : "OFF", 14, on ? BRIGHT : MUTED, "au msgoff " + k, null, "AU.mo." + k);
            CuiHelper.DestroyUi(p, "AU.mt." + k); CuiHelper.DestroyUi(p, "AU.mo." + k); CuiHelper.AddUi(p, ui.Json());
        }
        private void PopVal(BasePlayer p, string key, string text, string col)
        {
            if (p == null || !settingsOpen.Contains(p.userID)) return; Use(p);
            var n = "AU.pv." + key; var ui = new Cui("AU.pv");
            ui.Text("AU.pk." + key, text, 15, Cui.L(32, 0, PkW - 32, 32, PkW, 32), col, "MiddleCenter", true, n);
            CuiHelper.DestroyUi(p, n); CuiHelper.AddUi(p, ui.Json());
        }
        private static Dictionary<string, object> InRect(string key) { var w = key.StartsWith("m") ? 586f : 354f; return Cui.L(8, 0, w - 8, 32, w, 32); }   // 8 in from each side of its box
        private void PopInput(BasePlayer p, string key, string value, string cmd, int limit, string placeholder = null)
        {   // puts a text box's saved value back (after an empty or refused entry)
            if (p == null || !settingsOpen.Contains(p.userID)) return; Use(p);
            var n = "AU.in." + key; var ui = new Cui("AU.in");
            ui.Input("AU.ib." + key, value, 14, InRect(key), cmd, limit, placeholder, n);
            CuiHelper.DestroyUi(p, n); CuiHelper.AddUi(p, ui.Json());
        }
        // players: a small pop-up with just LANGUAGE (same look as the admins' one)
        private void PopPlayer(BasePlayer p, bool opening)
        {
            const float BW = 672, BODY = 184, BH = BODY + 72, Y = 540 - BH / 2;
            var ui = new Cui("AU.p") { Fade = opening ? FadeIn : 0 };
            ui.Add("Overlay", UiPop, new Dictionary<string, object> { ["type"] = "UnityEngine.UI.Image", ["color"] = "0 0 0 0.004" }, Cui.L(0, 0, 1, 1, 1, 1), new Dictionary<string, object> { ["type"] = "NeedsCursor" });
            var box = ui.Add(UiPop, null, Cui.Screen(624, Y, 624 + BW, Y + BH));
            Func<float, float, float, float, Dictionary<string, object>> B = (x1, y1, x2, y2) => Cui.L(x1, y1, x2, y2, BW, BH);
            const int bands = 12; for (var i = 0; i < bands; i++) { float b1 = BODY * i / bands, b2 = BODY * (i + 1) / bands + 0.5f; ui.Box(box, GradAt((b1 + b2) / 2 / BODY), B(0, b1, BW, Mathf.Min(BODY, b2))); }
            TopGrad(ui, box, (a, b) => B(0, a, BW, b), BODY, BH);
            ui.Text(box, "AUTO UPGRADE", 15, B(35, 30, 640, 44), MUTED);
            ui.Text(box, T("SETTINGS"), 40, B(35, 46, 637, 84), BRIGHT);
            var r = ui.Box(box, ROW, B(35, 112, 637, 156));
            Func<float, float, float, float, Dictionary<string, object>> RL = (x1, y1, x2, y2) => Cui.L(x1, y1, x2, y2, 602, 44);
            ui.Text(r, T("LANGUAGE"), 16, RL(13, 0, 330, 44), TEXT);
            var pk = ui.Box(r, GREY, RL(354, 6, 594, 38));
            Arrow(ui, pk, Cui.L(0, 0, 32, 32, 240, 32), -1, "au mylang -1");
            ui.Text(pk, LangNames[LangOf(p)], 16, Cui.L(32, 0, 208, 32, 240, 32), BRIGHT, "MiddleCenter");
            Arrow(ui, pk, Cui.L(208, 0, 240, 32, 240, 32), 1, "au mylang 1");
            ui.Button(box, GREY, B(504, BODY + 16, 656, BODY + 56), T("CLOSE"), 19, BRIGHT, "au close", Img("grad_btn"));
            CuiHelper.AddUi(p, ui.Json());
        }
        private void Pop(BasePlayer p, bool opening = false)
        {
            CuiHelper.DestroyUi(p, UiPop);
            if (p == null || !settingsOpen.Contains(p.userID)) return;
            Use(p);
            if (!IsAdmin(p) || !IsVirt(p)) { PopPlayer(p, opening); return; }   // on a real cupboard everyone gets LANGUAGE; the admin settings are /aua
            const float BW = 672, BH = 480, LB = 396, LW = 622;   // the list: 35 to 657 across (rows 602 wide, the scrollbar in the gap on the right), 96 to 396 down
            var ui = new Cui("AU.p") { Fade = opening ? FadeIn : 0 };
            ui.Add("Overlay", UiPop, new Dictionary<string, object> { ["type"] = "UnityEngine.UI.Image", ["color"] = "0 0 0 0.004" }, Cui.L(0, 0, 1, 1, 1, 1), new Dictionary<string, object> { ["type"] = "NeedsCursor" });   // no darkening, just stops clicks reaching the game
            var box = ui.Add(UiPop, null, Cui.Screen(624, 300, 624 + BW, 300 + BH));
            Func<float, float, float, float, Dictionary<string, object>> B = (x1, y1, x2, y2) => Cui.L(x1, y1, x2, y2, BW, BH);
            const int bands = 24; for (var i = 0; i < bands; i++) { float b1 = 408f * i / bands, b2 = 408f * (i + 1) / bands + 0.5f; ui.Box(box, GradAt((b1 + b2) / 2 / 408f), B(0, b1, BW, Mathf.Min(408, b2))); }   // dark into the theme colour
            TopGrad(ui, box, (a, b) => B(0, a, BW, b), 408, BH);   // footer: same as the menus' top bar
            ui.Text(box, "AUTO UPGRADE", 15, B(35, 30, 640, 44), MUTED);
            ui.Text(box, T("SETTINGS"), 40, B(35, 46, 637, 84), BRIGHT);
            // the list: PANEL, CHAT, GROUP DISCOUNTS, MESSAGES
            var groups = permission.GetGroups().OrderBy(g => g).ToList();
            float h = 26 + 2 * 46 + 8 + 26 + 4 * 46 + 8 + 26 + 22 + 18 + groups.Count * 46 + 8 + 26 + 2 * 46 + ChatKeys.Length * 86;
            var vis = LB - 96; var fades = h > vis + 1; var CH = Math.Max(vis, h) + (fades ? 45 : 0);   // room for the last row to scroll clear of the fade
            var sv = ui.Scroll(box, B(35, 96, 35 + LW + 0.01f, LB), CH, AccA(.95f));
            Func<float, float, float, float, Dictionary<string, object>> S = (x1, y1, x2, y2) => Cui.L(x1, y1, x2, y2, LW, CH);
            Func<float, float, float, float, Dictionary<string, object>> RL = (x1, y1, x2, y2) => Cui.L(x1, y1, x2, y2, 602, 44);
            float y = 0;
            Action<string> head = t => { ui.Text(sv, T(t), 15, S(0, y, 602, y + 22), BRIGHT); y += 26; };
            Func<string> row = () => { var r = ui.Box(sv, ROW, S(0, y, 602, y + 44)); y += 46; return r; };
            Action<string, float, float, string, string, string, string, string> picker = (r, x1, x2, show, col, left, right, key) =>
            {   // ‹ value › like the other pop-ups
                var w = x2 - x1; var pk = ui.Box(r, GREY, RL(x1, 6, x2, 38), key == null ? null : "AU.pk." + key);
                Arrow(ui, pk, Cui.L(0, 0, 32, 32, w, 32), -1, left);
                ui.Text(pk, show, w < 200 ? 15 : 16, Cui.L(32, 0, w - 32, 32, w, 32), col, "MiddleCenter", true, key == null ? null : "AU.pv." + key);
                Arrow(ui, pk, Cui.L(w - 32, 0, w, 32, w, 32), 1, right);
            };
            head("GENERAL");   // sections in the same order as every plugin: GENERAL, APPEARANCE, own (GROUPS), CHAT last
            var rr = row(); ui.Text(rr, T("LANGUAGE"), 16, RL(13, 0, 330, 44), TEXT); picker(rr, 354, 594, LangNames[LangOf(p)], BRIGHT, "au mylang -1", "au mylang 1", null);   // the admin's own
            rr = row(); ui.Text(rr, T("DEFAULT LANGUAGE"), 16, RL(13, 2, 340, 28), TEXT); ui.Text(rr, T("For players who haven't picked one"), 11, RL(13, 26, 340, 42), MUTED);
            picker(rr, 354, 594, LangNames[Mathf.Clamp(config.Language, 0, 4)], BRIGHT, "au opt lang -1", "au opt lang 1", null);
            rr = row(); ui.Text(rr, T("PLAYER SETTINGS ICON"), 16, RL(13, 2, 340, 28), TEXT); ui.Text(rr, T("Players can pick their language from it"), 11, RL(13, 26, 340, 42), MUTED);   // off: players get no settings icon on the cupboard
            ui.Button(rr, config.PlayerLanguage ? Rgb(64, 64, 61) : Rgb(20, 21, 23), RL(354, 6, 594, 38), config.PlayerLanguage ? "ON" : "OFF", 14, config.PlayerLanguage ? BRIGHT : MUTED, "au opt picon 1", null, "AU.picon");
            y += 8; head("APPEARANCE");   // same names and order as the other plugins: THEME COLOUR, CUSTOM COLOUR, BACKGROUND IMAGE
            rr = row(); ui.Text(rr, T("THEME COLOUR"), 16, RL(13, 0, 330, 44), TEXT); picker(rr, 354, 594, T(ThemeNames[Mathf.Clamp(config.Theme, 0, ThemeNames.Length - 1)]), BRIGHT, "au opt theme -1", "au opt theme 1", null);
            rr = row(); ui.Text(rr, T("CUSTOM COLOUR"), 16, RL(13, 2, 230, 28), TEXT); ui.Text(rr, "e.g. #AA4735 (THEME COLOUR: CUSTOM)", 11, RL(13, 26, 230, 42), MUTED);   // your own colour code
            { var ib = ui.Box(rr, Rgb(20, 21, 23), RL(240, 6, 594, 38), "AU.ib.colour"); ui.Input(ib, config.CustomColour ?? "", 14, InRect("colour"), "au text colour", 7, null, "AU.in.colour"); }
            rr = row(); ui.Text(rr, T("LOGO IMAGE"), 16, RL(13, 2, 230, 28), TEXT); ui.Text(rr, "https://...  (128 × 128 PNG)", 11, RL(13, 26, 230, 42), MUTED);   // your own logo in the top bar
            { var ib = ui.Box(rr, Rgb(20, 21, 23), RL(240, 6, 594, 38), "AU.ib.logo"); ui.Input(ib, config.Logo ?? "", 14, InRect("logo"), "au text logo", 250, null, "AU.in.logo"); }
            rr = row(); ui.Text(rr, T("BACKGROUND IMAGE"), 16, RL(13, 2, 230, 28), TEXT); ui.Text(rr, "https://...  (1148 × 878)", 11, RL(13, 26, 230, 42), MUTED);   // your own picture above the slots
            { var ib = ui.Box(rr, Rgb(20, 21, 23), RL(240, 6, 594, 38), "AU.ib.bg"); ui.Input(ib, config.Background ?? "", 14, InRect("bg"), "au text bg", 250, null, "AU.in.bg"); }
            y += 8; head("GROUPS");
            ui.Text(sv, T("Blocks upgraded per second. Players get the biggest discount and the fastest speed from their groups."), 12, S(0, y - 4, 602, y + 16), MUTED, "MiddleLeft", false); y += 22;
            ui.Text(sv, T("DISCOUNT"), 12, S(238, y - 2, 412, y + 14), MUTED, "MiddleCenter"); ui.Text(sv, T("SPEED"), 12, S(420, y - 2, 594, y + 14), MUTED, "MiddleCenter"); y += 18;
            foreach (var g in groups)
            {   // every permission group on the server: discount in 5% steps, speed in blocks per second
                int d; config.Discounts.TryGetValue(g, out d); var sp = GroupSpeed(g);
                rr = row(); ui.Text(rr, g.ToUpper(), 16, RL(13, 0, 230, 44), TEXT);
                picker(rr, 238, 412, d >= 100 ? T("FREE") : d + "%", d > 0 ? GREENTX : MUTED, "au disc " + g + " -1", "au disc " + g + " 1", g);
                picker(rr, 420, 594, T("{0} / S", sp), sp != config.DefaultSpeed ? GREENTX : MUTED, "au speed " + g + " -1", "au speed " + g + " 1", "s." + g);
            }
            y += 8; head("CHAT");
            foreach (var c in new[] { new[] { "CHAT ICON", "Steam ID (0 = Rust icon)", config.ChatIcon, "icon", "17" }, new[] { "CHAT PREFIX", "Text in front of every message", config.ChatPrefix, "prefix", "40" } })
            {   // click, type, ENTER (Rust only sends typed text on ENTER); the hint under the name
                rr = row(); ui.Text(rr, T(c[0]), 16, RL(13, 2, 230, 28), TEXT); ui.Text(rr, T(c[1]), 11, RL(13, 26, 230, 42), MUTED);
                var ib = ui.Box(rr, Rgb(20, 21, 23), RL(240, 6, 594, 38), "AU.ib." + c[3]);
                ui.Input(ib, c[2], 14, InRect(c[3]), "au text " + c[3], int.Parse(c[4]), null, "AU.in." + c[3]);
            }
            for (var k = 0; k < ChatKeys.Length; k++)
            {   // the default message on top, your text in the box under it (ENTER saves, empty puts the default back)
                var mr = ui.Box(sv, ROW, S(0, y, 602, y + 84), "AU.mr." + k);
                var on = !MsgOff(ChatKeys[k]);
                ui.Text(mr, T(ChatKeys[k]), 14, Cui.L(13, 0, 500, 40, 602, 84), on ? TEXT : MUTED, "MiddleLeft", true, "AU.mt." + k);
                ui.Button(mr, on ? Rgb(64, 64, 61) : Rgb(20, 21, 23), Cui.L(514, 8, 594, 36, 602, 84), on ? "ON" : "OFF", 14, on ? BRIGHT : MUTED, "au msgoff " + k, null, "AU.mo." + k);   // turns this message on / off
                var mb = ui.Box(mr, Rgb(20, 21, 23), Cui.L(8, 44, 594, 76, 602, 84), "AU.ib.m" + k);
                ui.Input(mb, MsgText(ChatKeys[k]), 14, InRect("m" + k), "au msg " + k, 250, T(ChatKeys[k]), "AU.in.m" + k);
                y += 86;
            }
            if (fades)
            {   // the list runs past the bottom: fade into the body colour at that height, like the side panels
                var bc = GradAt(LB / 408f).Split(' '); const int fb = 9;
                for (var i = 0; i < fb; i++) ui.Box(box, bc[0] + " " + bc[1] + " " + bc[2] + " " + Fm((i + 1f) / fb), B(35, LB - 45 + 45f * i / fb, 637, LB - 45 + 45f * (i + 1) / fb));
            }
            ui.Button(box, GREY, B(504, 424, 656, 464), T("CLOSE"), 19, BRIGHT, "au close", Img("grad_btn"));
            CuiHelper.AddUi(p, ui.Json());
        }

        #endregion
        private static readonly Dictionary<string, string> Images = new Dictionary<string, string>
        {
            ["logo"] = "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",
            ["grad_btn"] = "iVBORw0KGgoAAAANSUhEUgAAAAQAAABACAYAAAA9ONYEAAAAQUlEQVR4XmNkYGBIZkACLAwMDP/RBf5RQcXQMZQavh3WZtDEc4PFUDLcQQ0t1DCDcBbDsAW/tYwMDAxMyHkfAwAAvEo9/XSmQF0AAAAASUVORK5CYII=",
            ["gear"] = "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",
            ["arr_l"] = "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAD10lEQVR4Xu2aTWsTQRjHZ2a3odmYmt2gVhCLFKWCzUEaD0KPUsRzT56t+Cn6PdqDF0/9AGJuBaFQUgRTa5O+v1kqNtndhnZDu5lHnpANsdJXdnY3Or9DT2Uz//8888x/ZpcQiUQikUgkEolE8j9CoyYaAHBMjBAClFIuenz4Q5GhKZ5MT0+jCQAAwscn/AcuC4qllEKpVErfv3c7t770fRgrAADUyz6jY/FmulAo6JvrxdnD6j5sby7vF4vzWRQl0oTQe0Bz5jmK13u6c1pCy1YqlWNNS8QIAbN66IwMDAzmvf/ze5ZDXQJ/iL/ZnYtrWtY0LVdVu2K1Wq1OCNV7EtrHxcUvz3E5jI+P+z7e0CrgL/FxLWtZlssYa6x5SilxXff47t3e2OHR0cc7vX2vsElin/CzCkJpMBeJR+r1umsYeswyrdlflZ3XfopuJ/AKuIx4zrmbSqVU5+gobx7URjKZjCli9hHf19R5XEm884f4xhZ57sOvSWAGXFm83Zp5FO979/cIxICoig9kCURZvHADoi5eqAGdIF6YAZ0iXogBGFexa3vZ/nTCQ1r7PG51AXX7s/A1CTbDCp+ZmTH0nu5PmO3b423UxAupAOT+vVsfkj3JrG3bJ162b4rn6XRadRwnb9o/vYQndJ+/CN9ywNTUlIJpbWu19Iwx5WW5XKlTSru8AQAA17Q4M01z+thlLzKZYYy3oYr3tQJGR0cbD+yKsYSiNHw9HV1BVVUCBJb6+/vtubk5NEdIvL0KvlUA9jb8U1zZ+Vyv84Vk8obKOa97g6GUKgcHVZ42jLHNtdLk0NDQCZ5FvHvAsPD1NOiVNF5lJRNajhCiO47DGWMtowHATacN1TStyQf9j8cAQEHzRB12LsLPCsBZ5tgL8AqratkjhBIzHo8zznnrMEMpVcvliqvrqTfrq4sTlFKsktAqwdcKaGt4KqXULc5/ySb1mzkC0a0EXyugbb27eJM7MPg0XzWjXQlCDECwAjrBBGEGdIoJQg3oBBOEGxB1EwIxIMomCNkGzwMb4zW2SO91ue/ROXADGoeES5hACDkxDKPLtq2JvgcDb/+J9wJXyQl4rsKXpKlUamxjrfgeo7KI7wUC6wGnOSsnAAAeo/HWCBhjiuPUiOuefL0o01+XUJZAO2csB1dRFJZIJJhdPRh7+PDJZBTuDoThfQCBZ4cf2yvlvd0N2Ntdh7Xlb2+8niHsx6NCy4TifHZjbdFeXVp4F4T4yDjb7Al4RZZfLRQebZXL5Wbnd0VOUug94DTNTo/7PX4MIeylaKQJ+5pMIpFIJBKJRCL5D/gNdC2JwL4oSjYAAAAASUVORK5CYII=",
            ["arr_r"] = "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAADpUlEQVR4Xu2aTU8TQRjHd3a3hC19260h8SUgYLTGiBcaExK98iW8eKhe/QZw8UsUE09e4AOQHkxJPClEEgqxUgoSIuHAdktftg3szpgHdrGiGIGZ7RDnd2lCw27/v3l7ZnYlSSAQCAQCgUAgELCEEIJYXv+iyBf9x/NACDm6j//JE8wFQMvPz8/LG4VCP0II8yaBqQBCiIoQIgM3+zNKJLRWLBbSngSVp17ABAgPF94orWR2dzbJ7s438n173SwWPqe94cCFBCY9ALo5QsgplVYykWgs22q1caPRcCQJGVE9ngMJ8L0vqZtQF+CFx+trhVfRvkjWtm3XdV2kKIrabrddiUg6TxKoC/BR1dAjTeuVMMauLMuIECIhhJRWq4V5kkBdgDfJodvDqefVajVrGEaPJEmHvhhZlmWeJFAX4ANDYXAo9dKyrGnD0EOEEIdHCUwEwNJ3XPcQZWjk/gvLqk4nk4bKowQmAgBPAhQ+XEtgJuCqSGAq4CpIYC6AdwmBCOBZQmACeJUQqIDLSpiZmVFo7xu6dkrjnRDBpsndLH/J6noiY5oVByF0skvEGGNN06CRrHrTnkilHi74ew1aIgLvAT6n64T9au0NFEsQ+lTF6IZCqh6L9L3N5/NwvgC1BbWG65qAzuGwuLgYGhy+lzErlWwsFpUJIW6HBKVebziKIj9I3bn1xPs7td9N7UKXAI2NjR2Wy+U4ktBdxznaMpxuYeS6WDo8wE34cnZ29hK3+5Wunsr443l5+YPeo+JcJKKnTdPEsGPs2FQdJpNGqNFozA2M3PsE3R/mDVoGuibgZ/hlXY/35jRNg/COLMudk6CTSCRC9Vp9YXtn7xmt0J10ZQj8Hj6crlarfwqvtmx7waq1J8bHxyuTk5OwasBOkxqB94BzhW8dhx8dHbVoL38nkyw1lf/AucPvsw0PBCaAx/CBCeA1fCACeA7PXADv4ZkKuArhmQnwqjW8DEVODIqcv6zzsNQFMNufBfU6wAtPlpbyCSOuzWlhLW1ZZxQ5XQ7PrAcAN64Pv0voiceVinUAzwX9FsD4qLxVeQjPRMDU1NTRTq5ima9r+7W9cDjcA88HEULchQeoHSx04k+A8EJEtE/LSRLSbbt5AM8J7Sb78pYL/Gf/IGF7q7TXrO+Rrc3iR5gY4Qfy9qoME07eEvm6+rRcWn1fLBav/TfhfaClYWWA8zz4pHmeRwMmc8BpvO4O98K09/MCgUAgEAgEAoFAcBF+ABVhl23+DIi2AAAAAElFTkSuQmCC",
        };
    }
}
