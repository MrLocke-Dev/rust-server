// BoxSort - by BᴏᴛᴛʟᴇOꜰLᴇᴀɴ (works on Oxide/uMod and Carbon)
// Sort the items in a box with one click. Built from "BoxSort Preview.html": a panel over the box's loot screen
// (covering Rust's LOOT heading) with the sort picker and a SORT button, in the same look as AutoUpgrade, framing the box's slots.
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
    [Info("BoxSort", "BᴏᴛᴛʟᴇOꜰLᴇᴀɴ", "0.4.2")]
    [Description("Sort the items in player-placed boxes with one click: by name, category or amount, with part stacks merged")]
    public class BoxSort : RustPlugin
    {
        #region Config

        private const string PermUse = "boxsort.use", PermAdmin = "boxsort.admin";
        private class Configuration
        {
            [JsonProperty("Need the boxsort.use permission (false = anyone who can open the box)")] public bool NeedPermission = false;
            [JsonProperty("Admin command (opens the settings with an example box)")] public string AdminCommand = "bsa";
            [JsonProperty("Default sort (0 name, 1 category, 2 amount)")] public int DefaultSort = 1;
            [JsonProperty("Merge part stacks when sorting")] public bool MergeStacks = true;
            [JsonProperty("Boxes with the panel (name: on)")] public Dictionary<string, bool> Boxes = new Dictionary<string, bool>();
            [JsonProperty("Theme colour (0 red, 1 green, 2 blue, 3 orange, 4 yellow, 5 purple, 6 pink, 7 teal, 8 grey, 9 custom)")] public int Theme = 0;
            [JsonProperty("Custom theme colour (colour code, used when the theme is CUSTOM)")] public string CustomColour = "#AA4735";
            [JsonProperty("Logo image (web address of a square PNG, best 128 x 128; empty = the default logo)")] public string Logo = "";
            [JsonProperty("Language (0 English, 1 Deutsch, 2 Français, 3 Español, 4 Русский)")] public int Language = 0;
            [JsonProperty("Players see the settings icon (to pick their own language)")] public bool PlayerSettingsIcon = true;
            [JsonProperty("Chat icon (Steam ID whose profile picture shows next to messages, 0 = Rust icon)")] public string ChatIcon = "0";
            [JsonProperty("Chat prefix")] public string ChatPrefix = "[Box Sort]";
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
            if (config.Boxes == null) config.Boxes = new Dictionary<string, bool>();
            foreach (var k in BoxNames) if (!config.Boxes.ContainsKey(k)) config.Boxes[k] = true;
            foreach (var k in ChatKeys) if (!config.Messages.ContainsKey(k)) config.Messages[k] = k;
            config.DefaultSort = Mathf.Clamp(config.DefaultSort, 0, 2);
            SaveConfig();
        }
        protected override void SaveConfig() => Config.WriteObject(config, true);

        private static readonly string[] ChatKeys =
        {
            "Sorted {count} items by {mode}.",
            "Merged {count} stacks.",
            "This box is empty.",
            "Only admins can use this.",
            "It needs fuel to turn on.",
            "Put something in the input to recycle.",
            "Your inventory is full.",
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
        #region Language

        private static readonly string[] LangNames = { "ENGLISH", "DEUTSCH", "FRANÇAIS", "ESPAÑOL", "РУССКИЙ" };
        private static readonly Dictionary<string, string[]> LangText = new Dictionary<string, string[]>
        {
            ["Sort this box"] = new[] { "Diese Kiste sortieren", "Trier cette boîte", "Ordenar esta caja", "Сортировать ящик" },
            ["SORT"] = new[] { "SORTIEREN", "TRIER", "ORDENAR", "СОРТ." },
            ["TURN ON"] = new[] { "EINSCHALTEN", "ALLUMER", "ENCENDER", "ВКЛЮЧИТЬ" },
            ["TURN OFF"] = new[] { "AUSSCHALTEN", "ÉTEINDRE", "APAGAR", "ВЫКЛЮЧИТЬ" },
            ["Submit"] = new[] { "Absenden", "Envoyer", "Enviar", "Отправить" },
            ["Swap"] = new[] { "Tauschen", "Échanger", "Cambiar", "Сменить" },
            ["Controls"] = new[] { "Steuerung", "Commandes", "Controles", "Управление" },
            ["Input"] = new[] { "Eingabe", "Entrée", "Entrada", "Вход" },
            ["Output"] = new[] { "Ausgabe", "Sortie", "Salida", "Выход" },
            ["EFFICIENCY"] = new[] { "EFFIZIENZ", "EFFICACITÉ", "EFICIENCIA", "ЭФФЕКТИВНОСТЬ" },
            ["SEC"] = new[] { "SEK", "S", "S", "СЕК" },
            ["Turn On"] = new[] { "Einschalten", "Allumer", "Encender", "Включить" },
            ["Turn Off"] = new[] { "Ausschalten", "Éteindre", "Apagar", "Выключить" },
            ["RECYCLER"] = new[] { "RECYCLER", "RECYCLEUR", "RECICLADOR", "ПЕРЕРАБОТЧИК" },
            ["The Recycler is off. Input items to recycle and switch it on."] = new[] { "Der Recycler ist aus. Lege Gegenstände ein und schalte ihn ein.", "Le recycleur est éteint. Ajoutez des objets à recycler et allumez-le.", "El reciclador está apagado. Añade objetos para reciclar y enciéndelo.", "Переработчик выключен. Положите предметы и включите его." },
            ["The Recycler is on. It stops by itself when there is nothing left to recycle."] = new[] { "Der Recycler läuft. Er stoppt von selbst, wenn nichts mehr zu recyceln ist.", "Le recycleur est allumé. Il s'arrête tout seul quand il n'y a plus rien à recycler.", "El reciclador está encendido. Se detiene solo cuando no queda nada que reciclar.", "Переработчик включён. Он остановится сам, когда перерабатывать будет нечего." },
            ["Put something in the input to recycle."] = new[] { "Lege zuerst etwas zum Recyceln ein.", "Mettez d'abord quelque chose à recycler.", "Pon primero algo para reciclar.", "Сначала положите что-нибудь для переработки." },
            ["TAKE ALL"] = new[] { "ALLES NEHMEN", "TOUT PRENDRE", "TOMAR TODO", "ЗАБРАТЬ ВСЁ" },
            ["Your inventory is full."] = new[] { "Dein Inventar ist voll.", "Votre inventaire est plein.", "Tu inventario está lleno.", "Ваш инвентарь заполнен." },
            ["LOOT CRATES"] = new[] { "BEUTEKISTEN", "CAISSES DE BUTIN", "CAJAS DE BOTÍN", "ЯЩИКИ С ДОБЫЧЕЙ" },
            ["DROPPED BAGS"] = new[] { "FALLENGELASSENE TASCHEN", "SACS TOMBÉS", "BOLSAS CAÍDAS", "ВЫПАВШИЕ СУМКИ" },
            ["Loot"] = new[] { "Beute", "Butin", "Botín", "Добыча" },
            ["LIGHTS"] = new[] { "LICHTER", "LUMIÈRES", "LUCES", "СВЕТИЛЬНИКИ" },
            ["Press this button to submit the contents. You cannot undo this."] = new[] { "Mit diesem Knopf wird der Inhalt abgeschickt. Das lässt sich nicht rückgängig machen.", "Ce bouton envoie le contenu. Impossible d'annuler.", "Este botón envía el contenido. No se puede deshacer.", "Эта кнопка отправит содержимое. Отменить нельзя." },
            ["DEPOSIT"] = new[] { "EINWURF", "DÉPÔT", "DEPÓSITO", "ВЛОЖИТЬ" },
            ["Press SUBMIT to send what's in the slots. You can't undo this."] = new[] { "ABSENDEN schickt den Inhalt ab. Das lässt sich nicht rückgängig machen.", "ENVOYER envoie le contenu. Impossible d'annuler.", "ENVIAR manda el contenido. No se puede deshacer.", "ОТПРАВИТЬ отправит содержимое. Отменить нельзя." },
            ["SWAP"] = new[] { "TAUSCHEN", "ÉCHANGER", "CAMBIAR", "СМЕНИТЬ" },
            ["FUEL"] = new[] { "BRENNSTOFF", "COMBUSTIBLE", "COMBUSTIBLE", "ТОПЛИВО" },
            ["INPUT"] = new[] { "EINGABE", "ENTRÉE", "ENTRADA", "ВХОД" },
            ["OUTPUT"] = new[] { "AUSGABE", "SORTIE", "SALIDA", "ВЫХОД" },
            ["CONTROLS"] = new[] { "STEUERUNG", "COMMANDES", "CONTROLES", "УПРАВЛЕНИЕ" },
            ["OUTFIT"] = new[] { "OUTFIT", "TENUE", "ATUENDO", "КОМПЛЕКТ" },
            ["It needs fuel to turn on."] = new[] { "Zum Einschalten braucht es Brennstoff.", "Il faut du combustible pour l'allumer.", "Necesita combustible para encenderse.", "Нужно топливо, чтобы включить." },
            ["NAME"] = new[] { "NAME", "NOM", "NOMBRE", "ИМЯ" },
            ["CATEGORY"] = new[] { "KATEGORIE", "CATÉGORIE", "CATEGORÍA", "КАТЕГОРИЯ" },
            ["AMOUNT"] = new[] { "MENGE", "QUANTITÉ", "CANTIDAD", "КОЛ-ВО" },
            ["{0} / {1} SLOTS"] = new[] { "{0} / {1} PLÄTZE", "{0} / {1} CASES", "{0} / {1} HUECOS", "{0} / {1} ЯЧЕЕК" },
            ["SETTINGS"] = new[] { "EINSTELLUNGEN", "PARAMÈTRES", "AJUSTES", "НАСТРОЙКИ" },
            ["GENERAL"] = new[] { "ALLGEMEIN", "GÉNÉRAL", "GENERAL", "ОБЩИЕ" },
            ["LANGUAGE"] = new[] { "SPRACHE", "LANGUE", "IDIOMA", "ЯЗЫК" },
            ["DEFAULT LANGUAGE"] = new[] { "STANDARDSPRACHE", "LANGUE PAR DÉFAUT", "IDIOMA PREDETERMINADO", "ЯЗЫК ПО УМОЛЧАНИЮ" },
            ["For players who haven't picked one"] = new[] { "Für Spieler, die keine gewählt haben", "Pour les joueurs qui n'en ont pas choisi", "Para jugadores que no han elegido", "Для игроков, которые не выбрали язык" },
            ["APPEARANCE"] = new[] { "AUSSEHEN", "APPARENCE", "APARIENCIA", "ВНЕШНИЙ ВИД" },
            ["THEME COLOUR"] = new[] { "FARBTHEMA", "COULEUR DU THÈME", "COLOR DEL TEMA", "ЦВЕТ ТЕМЫ" },
            ["CUSTOM COLOUR"] = new[] { "EIGENE FARBE", "COULEUR PERSO", "COLOR PERSONALIZADO", "СВОЙ ЦВЕТ" },
            ["LOGO IMAGE"] = new[] { "LOGO-BILD", "IMAGE DU LOGO", "IMAGEN DEL LOGO", "ЛОГОТИП" },
            ["SORTING"] = new[] { "SORTIEREN", "TRI", "ORDENACIÓN", "СОРТИРОВКА" },
            ["DEFAULT SORT"] = new[] { "STANDARD-SORTIERUNG", "TRI PAR DÉFAUT", "ORDEN PREDETERMINADO", "СОРТИРОВКА ПО УМОЛЧАНИЮ" },
            ["MERGE STACKS"] = new[] { "STAPEL ZUSAMMENFÜHREN", "FUSIONNER LES PILES", "UNIR MONTONES", "ОБЪЕДИНЯТЬ СТОПКИ" },
            ["BOXES"] = new[] { "KISTEN", "BOÎTES", "CAJAS", "ЯЩИКИ" },
            ["CHAT"] = new[] { "CHAT", "CHAT", "CHAT", "ЧАТ" },
            ["CHAT ICON"] = new[] { "CHAT-SYMBOL", "ICÔNE DU CHAT", "ICONO DEL CHAT", "ИКОНКА ЧАТА" },
            ["CHAT PREFIX"] = new[] { "CHAT-PRÄFIX", "PRÉFIXE DU CHAT", "PREFIJO DEL CHAT", "ПРЕФИКС ЧАТА" },
            ["Steam ID (0 = Rust icon)"] = new[] { "Steam-ID (0 = Rust-Symbol)", "ID Steam (0 = icône Rust)", "ID de Steam (0 = icono de Rust)", "Steam ID (0 = значок Rust)" },
            ["Text in front of every message"] = new[] { "Text vor jeder Nachricht", "Texte devant chaque message", "Texto delante de cada mensaje", "Текст перед каждым сообщением" },
            ["CLOSE"] = new[] { "SCHLIESSEN", "FERMER", "CERRAR", "ЗАКРЫТЬ" },
            ["Sorted {count} items by {mode}."] = new[] { "{count} Gegenstände nach {mode} sortiert.", "{count} objets triés par {mode}.", "{count} objetos ordenados por {mode}.", "Отсортировано предметов: {count} ({mode})." },
            ["Merged {count} stacks."] = new[] { "{count} Stapel zusammengeführt.", "{count} piles fusionnées.", "{count} montones unidos.", "Объединено стопок: {count}." },
            ["This box is empty."] = new[] { "Diese Kiste ist leer.", "Cette boîte est vide.", "Esta caja está vacía.", "Этот ящик пуст." },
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
            ["PLAYER SETTINGS ICON"] = new[] { "EINSTELLUNGS-SYMBOL FÜR SPIELER", "ICÔNE DES PARAMÈTRES (JOUEURS)", "ICONO DE AJUSTES (JUGADORES)", "ЗНАЧОК НАСТРОЕК ДЛЯ ИГРОКОВ" },
            ["Players can pick their language from it"] = new[] { "Spieler können dort ihre Sprache wählen", "Les joueurs y choisissent leur langue", "Los jugadores eligen ahí su idioma", "Игроки выбирают там свой язык" },
            ["Only admins can use this."] = new[] { "Nur Admins können das benutzen.", "Seuls les admins peuvent utiliser ceci.", "Solo los admins pueden usar esto.", "Это могут использовать только админы." },
        };
        private Dictionary<ulong, int> playerLang = new Dictionary<ulong, int>();
        private int useLang = -1;   // the language of what's being drawn / sent right now (set by Use)
        private void Use(BasePlayer p) { int l; useLang = p != null && playerLang.TryGetValue(p.userID, out l) ? l : -1; }
        private int LangOf(BasePlayer p) { int l; return p != null && playerLang.TryGetValue(p.userID, out l) ? Mathf.Clamp(l, 0, 4) : Mathf.Clamp(config.Language, 0, 4); }
        private void SaveLangs() => Interface.Oxide.DataFileSystem.WriteObject("BoxSort_Languages", playerLang);
        private string T(string s) { string[] t; var l = Mathf.Clamp(useLang >= 0 ? useLang : config.Language, 0, 4); return l > 0 && LangText.TryGetValue(s, out t) ? t[l - 1] : s; }

        #endregion
        #region Boxes and sorting

        // the boxes that get the panel: player-placed ones with Rust's plain 6-wide loot grid (never loot crates; the locker has its own screen)
        // every storage box in the game gets the panel. Boxes with Rust's normal 6-wide grid get the full panel round their slots;
        // the composter, small refinery and locker have their own screens, so they get the bar on top of their screen instead.
        // Not: furnaces / ovens / campfires, the tool cupboard (Auto Upgrade's panel), shops, recyclers, benches, loot crates, turrets and fuel tanks.
        private static readonly string[] BoxNames = { "LARGE WOODEN BOX", "SMALL WOODEN BOX", "STORAGE BARREL", "COFFIN", "FRIDGE", "SMALL STASH", "DROP BOX", "MAILBOX",
            "VENDING MACHINE", "LOCKER", "COMPOSTER", "CAMPFIRE", "BARBEQUE", "FURNACE", "LARGE FURNACE", "SMALL REFINERY", "LIGHTS", "RECYCLER", "LOOT CRATES", "DROPPED BAGS", "OTHER FIRES", "VEHICLE STORAGE", "OTHER STORAGE" };
        private static readonly Dictionary<string, string> BoxOf = new Dictionary<string, string>
        {
            ["box.wooden.large"] = "LARGE WOODEN BOX", ["woodbox_deployed"] = "SMALL WOODEN BOX",
            ["storage_barrel_b"] = "STORAGE BARREL", ["storage_barrel_c"] = "STORAGE BARREL",
            ["coffinstorage"] = "COFFIN", ["fridge.deployed"] = "FRIDGE", ["small_stash_deployed"] = "SMALL STASH",
            ["dropbox.deployed"] = "DROP BOX", ["mailbox.deployed"] = "MAILBOX", ["vendingmachine.deployed"] = "VENDING MACHINE",
            ["locker.deployed"] = "LOCKER", ["composter"] = "COMPOSTER", ["refinery_small_deployed"] = "SMALL REFINERY",
            ["campfire"] = "CAMPFIRE", ["bbq.deployed"] = "BARBEQUE", ["furnace"] = "FURNACE", ["furnace.large"] = "LARGE FURNACE",
        };
        private static readonly Dictionary<string, string> BoxTitle = new Dictionary<string, string>
        { ["LARGE WOODEN BOX"] = "Large Wooden Box", ["SMALL WOODEN BOX"] = "Small Wooden Box", ["STORAGE BARREL"] = "Storage Barrel", ["COFFIN"] = "Coffin", ["FRIDGE"] = "Fridge",
          ["SMALL STASH"] = "Small Stash", ["DROP BOX"] = "Drop Box", ["MAILBOX"] = "Mailbox", ["VENDING MACHINE"] = "Vending Machine Storage", ["LOCKER"] = "Locker",
          ["COMPOSTER"] = "Composter", ["SMALL REFINERY"] = "Small Refinery", ["CAMPFIRE"] = "Camp Fire", ["BARBEQUE"] = "Barbeque", ["FURNACE"] = "Furnace", ["LARGE FURNACE"] = "Large Furnace", ["RECYCLER"] = "Recycler" };
        private static readonly HashSet<string> NotStorage = new HashSet<string>
        { "BuildingPrivlidge", "NPCVendingMachine", "ShopFront", "ResearchTable", "RepairBench", "MixingTable", "Workbench",
          "LiquidContainer", "FlameTurret", "GunTrap", "SlotMachine", "BigWheelBettingTerminal", "CardTable", "IndustrialCrafter", "FuelGenerator" };
        private static readonly HashSet<string> Vehicles = new HashSet<string> { "BaseVehicle", "BaseVehicleModule", "BaseBoat", "BaseRidableAnimal", "BaseSubmarine" };
        // the box's slots: storage boxes, and things like the electric wall cabinet and vending machine that keep theirs another way
        private static readonly Dictionary<Type, Func<BaseEntity, ItemContainer>> invGetters = new Dictionary<Type, Func<BaseEntity, ItemContainer>>();
        private static ItemContainer Inv(BaseEntity e)
        {
            if (e == null) return null;
            var sc = e as StorageContainer;   // normal boxes: Rust's own field, no guessing
            if (sc != null && sc.inventory != null) return sc.inventory;
            Func<BaseEntity, ItemContainer> get;
            var type = e.GetType();
            if (!invGetters.TryGetValue(type, out get)) invGetters[type] = get = FindInv(type);
            try { return get?.Invoke(e); } catch { return null; }
        }
        // other things (electric wall cabinet, vending machine...) keep their slots as a field or a property; find it once per type
        private static Func<BaseEntity, ItemContainer> FindInv(Type type)
        {
            const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            var all = new List<Func<BaseEntity, ItemContainer>>(); Func<BaseEntity, ItemContainer> named = null;
            for (var t = type; t != null && t != typeof(object); t = t.BaseType)
            {
                foreach (var p in t.GetProperties(F | BindingFlags.DeclaredOnly))
                {
                    if (!typeof(ItemContainer).IsAssignableFrom(p.PropertyType) || p.GetIndexParameters().Length > 0 || !p.CanRead) continue;
                    var pp = p; Func<BaseEntity, ItemContainer> g = x => pp.GetValue(x, null) as ItemContainer;
                    if (named == null && p.Name.ToLower().Contains("inventory")) named = g; all.Add(g);
                }
                foreach (var f in t.GetFields(F | BindingFlags.DeclaredOnly))
                {
                    if (!typeof(ItemContainer).IsAssignableFrom(f.FieldType)) continue;
                    var ff = f; Func<BaseEntity, ItemContainer> g = x => ff.GetValue(x) as ItemContainer;
                    if (named == null && f.Name.ToLower().Contains("inventory")) named = g; all.Add(g);
                }
            }
            foreach (var i in type.GetInterfaces())   // e.g. Rust's IItemContainerEntity.inventory
                foreach (var p in i.GetProperties())
                    if (typeof(ItemContainer).IsAssignableFrom(p.PropertyType) && p.GetIndexParameters().Length == 0)
                    { var pp = p; Func<BaseEntity, ItemContainer> g = x => pp.GetValue(x, null) as ItemContainer; if (named == null) named = g; all.Add(g); }
            if (named != null) return named;
            if (all.Count == 0) return null;
            return x => { foreach (var g in all) { try { var c = g(x); if (c != null) return c; } catch { } } return null; };
        }
        private static bool IsA(object o, HashSet<string> names) { for (var t = o?.GetType(); t != null; t = t.BaseType) if (names.Contains(t.Name)) return true; return false; }
        // lanterns, tuna can lamps, ceiling lights, jack-o-lanterns...: a fire with just a fuel slot (Rust shows them as a plain one-slot "Loot" screen)
        private static readonly string[] LightWords = { "lantern", "tunalight", "tuna", "light", "candle", "lamp", "torchholder", "chineselantern", "jackolantern" };
        private static bool IsLight(BaseEntity e)
        {   // Rust shows these with its plain "Loot" screen, not the oven one, even though they're ovens inside
            var inv = Inv(e); if (inv == null || inv.capacity > 6) return false;
            var pf = (e.ShortPrefabName ?? "").ToLower();
            if (LightWords.Any(w => pf.Contains(w))) return true;
            var panel = (Field(e, "panelName") as string ?? "").ToLower();
            if (IsA(e, OvenType) && panel != "" && !panel.Contains("furnace") && !panel.Contains("oven") && !panel.Contains("campfire") && !panel.Contains("bbq") && !panel.Contains("refinery") && !panel.Contains("fire")) return true;
            for (var t = e.GetType(); t != null; t = t.BaseType) if (t.Name.Contains("Lantern") || t.Name.Contains("Light")) return true;
            return IsA(e, OvenType) && inv.capacity <= 1;
        }
        private static object Field(object o, string name)
        {
            try { for (var t = o?.GetType(); t != null; t = t.BaseType) { var f = t.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly); if (f != null) return f.GetValue(o); } } catch { }
            return null;
        }
        private static string WhyNot(BaseEntity e)
        {   // null = it gets the panel; otherwise the reason it doesn't (shown to admins in the server console, once per box type)
            if (e == null || e.IsDestroyed || Inv(e) == null) return "no inventory";
            var pf = e.ShortPrefabName ?? "";
            if (BoxOf.ContainsKey(pf) || IsLight(e) || IsA(e, LootType) || IsA(e, BagType)) return null;
            if (Inv(e).capacity < 2) return "only " + Inv(e).capacity + " slot";
            for (var t = e.GetType(); t != null; t = t.BaseType) if (NotStorage.Contains(t.Name)) return "it is a " + t.Name;
            if (pf.Contains("fuel") || pf.Contains("ammo")) return "fuel / ammo slot";
            if (IsA(e, OvenType) && (OvenSlots(e, "fuelSlots") < 1 || OvenSlots(e, "inputSlots") < 1)) return "no fuel / input slots (its screen isn't the usual one)";
            return null;
        }
        private static string RawKind(BaseEntity e)
        {
            if (WhyNot(e) != null) return null;
            string k; if (BoxOf.TryGetValue(e.ShortPrefabName ?? "", out k)) return k;
            if (IsA(e, RecyclerType)) return "RECYCLER";
            if (IsA(e, LootType)) return "LOOT CRATES";
            if (IsA(e, BagType)) return "DROPPED BAGS";
            if (IsLight(e)) return "LIGHTS";
            if (IsA(e, OvenType)) return "OTHER FIRES";
            for (var par = e.GetParentEntity(); par != null; par = par.GetParentEntity()) if (IsA(par, Vehicles)) return "VEHICLE STORAGE";
            return "OTHER STORAGE";
        }
        private string KindOf(BaseEntity e)
        {
            var k = RawKind(e); if (k == null) return null;
            bool on; return config.Boxes.TryGetValue(k, out on) && on ? k : null;
        }
        private static readonly HashSet<string> OvenType = new HashSet<string> { "BaseOven" };
        private static readonly HashSet<string> RecyclerType = new HashSet<string> { "Recycler" };
        private static readonly HashSet<string> LootType = new HashSet<string> { "LootContainer" };              // crates, barrels, airdrops, hackable crates, food boxes...
        private static readonly HashSet<string> BagType = new HashSet<string> { "DroppedItemContainer" };      // death bags and dropped backpacks
        // TAKE ALL by the settings icon: loot, and the recycler's output
        private static bool HasTakeAll(BaseEntity e) => e != null && (IsA(e, LootType) || IsA(e, BagType) || IsA(e, RecyclerType));
        private static readonly Dictionary<string, int[]> OvenLayout = new Dictionary<string, int[]>
        {   // fuel, input, output: as Rust's screens show them
            ["campfire"] = new[] { 1, 1, 2 }, ["furnace"] = new[] { 1, 2, 3 }, ["furnace.large"] = new[] { 2, 5, 10 },
            ["bbq.deployed"] = new[] { 1, 3, 4 }, ["refinery_small_deployed"] = new[] { 1, 1, 3 },
        };
        private static int OvenSlots(object o, string field)
        {
            try
            {
                for (var t = o.GetType(); t != null; t = t.BaseType)
                {
                    var f = t.GetField(field, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic); if (f != null) { var v = Convert.ToInt32(f.GetValue(o)); if (v > 0) return v; break; }
                    var pr = t.GetProperty(field, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic); if (pr != null) { var v = Convert.ToInt32(pr.GetValue(o, null)); if (v > 0) return v; break; }
                }
            }
            catch { }
            int[] known; var pf = (o as BaseEntity)?.ShortPrefabName ?? "";
            if (!OvenLayout.TryGetValue(pf, out known)) return 0;
            return field == "fuelSlots" ? known[0] : field == "inputSlots" ? known[1] : known[2];
        }
        private bool BarOnly(BaseEntity e, BasePlayer p = null) => KindOf(e) != null && ShapeOf(e, p) != null;

        // screens that aren't the 6-wide grid (fires and furnaces, the composter, the locker): the panel covers the whole screen and draws its
        // labels again on top; only Rust's slots and buttons show through (so items drag and TURN ON / Swap work as normal). Measured from Rust at 1080p.
        private class Shape { public bool NoSort; /* one-slot screens (lanterns): no SORT or sort-by */
 public float Top, Bottom; public readonly List<float[]> Holes = new List<float[]>(), Lines = new List<float[]>(), Bars = new List<float[]>(); public readonly List<object[]> Labels = new List<object[]>(), Buttons = new List<object[]>(); public readonly List<float[]> Cards = new List<float[]>(); }
        private static void SlotRow(Shape s, int n, float top, out float c1, out float c2)
        {   // up to 5 slots, centred like Rust's (87 wide, 93 apart)
            float w = n * 93 - 6, x = 1533.5f - w / 2; c1 = x + 43.5f; c2 = x + w - 43.5f;
            for (var i = 0; i < n; i++) s.Holes.Add(new[] { x + i * 93, top, x + i * 93 + 87, top + 87 });
        }
        private static void Join(Shape s, float c1, float c2, float y1, float y2)
        {   // Rust's bracket and arrow from one row down to the next
            const float L = 2;
            if (c2 - c1 > 1) { s.Lines.Add(new[] { c1 - 1, y1, c1 + 1, y1 + 14 }); s.Lines.Add(new[] { c2 - 1, y1, c2 + 1, y1 + 14 }); s.Lines.Add(new[] { c1 - 1, y1 + 13, c2 + 1, y1 + 13 + L }); y1 += 13; }
            s.Lines.Add(new[] { 1532.5f, y1, 1534.5f, y2 - 10 });
            s.Labels.Add(new object[] { "▼", 1523.5f, y2 - 16, 1543.5f, y2 + 2, 13, "MiddleCenter" });
        }
        // screens that aren't the 6-wide grid: the panel covers the whole screen with Auto Upgrade's background, Rust's slots show through,
        // and everything else Rust draws there (its words, bars, arrows and buttons) is drawn again in the same place, in our design.
        // All of it measured from Rust at 1080p.
        private static void Arrow(Shape s, float c1, float c2, float bottom, float tip)
        {   // Rust's bracket from a row of slots and the arrow down to the next row
            if (c2 - c1 > 1)
            {
                s.Lines.Add(new[] { c1 - 1, bottom + 18, c1 + 1, bottom + 34 }); s.Lines.Add(new[] { c2 - 1, bottom + 18, c2 + 1, bottom + 34 });
                s.Lines.Add(new[] { c1 - 1, bottom + 32, c2 + 1, bottom + 34 });
                s.Lines.Add(new[] { 1532.5f, bottom + 33, 1534.5f, tip - 9 });
            }
            else s.Lines.Add(new[] { 1532.5f, bottom + 18, 1534.5f, tip - 9 });
            s.Labels.Add(new object[] { "▼", 1523.5f, tip - 15, 1543.5f, tip + 3, 14, "MiddleCenter" });
        }
        private Shape ShapeOf(BaseEntity e, BasePlayer viewer = null)
        {
            var k = RawKind(e); if (k == null) return null;
            var s = new Shape();
            if (k == "LOCKER")
            {
                s.Top = 222; s.Bottom = 916;
                for (var set = 0; set < 3; set++)
                {
                    float t = 299 + 208.5f * set;
                    for (var i = 0; i < 7; i++) { float x = 1252 + 81 * i; s.Holes.Add(new[] { x, t, x + 75, t + 75 }); s.Holes.Add(new[] { x, t + 81, x + 75, t + 156 }); }
                    s.Bars.Add(new[] { 1247, t + 165, 1821, set == 2 ? 916 : t + 199 });   // Rust's Swap bar, edge to edge
                    s.Buttons.Add(new object[] { new[] { 1433f, t + 168, 1622, t + 197 }, "swap " + set });
                }
                return s;
            }
            if (k == "COMPOSTER")
            {
                float c1, c2, d1, d2; s.Top = 441; s.Bottom = 926;
                s.Labels.Add(new object[] { "INPUT", 1285f, 555f, 1500f, 580f, 16, "MiddleLeft" }); SlotRow(s, 5, 590, out c1, out c2);
                s.Labels.Add(new object[] { "OUTPUT", 1285f, 723f, 1500f, 748f, 16, "MiddleLeft" }); SlotRow(s, 3, 758, out d1, out d2);
                Arrow(s, c1, c2, 676, 741);
                s.Holes.Add(new[] { 1300f, 861, 1722, 882 }); s.Holes.Add(new[] { 1732f, 855, 1765, 889 });   // Rust's progress bar and its icon (they only show)
                return s;
            }
            if (k == "DROP BOX" && !DropOwner(e, viewer))
            {   // someone posting into a drop box
                s.Top = 607; s.Bottom = 916;
                for (var i = 0; i < 4; i++) s.Holes.Add(new[] { 1357f + 90 * i, 683, 1441f + 90 * i, 767 });
                s.Bars.Add(new[] { 1247f, 776, 1821, 808 }); s.Labels.Add(new object[] { "Controls", 1263f, 776f, 1500f, 808f, 16, "MiddleLeft" });
                s.Bars.Add(new[] { 1247f, 811, 1821, 916 });
                s.Labels.Add(new object[] { "Press this button to submit the contents. You cannot undo this.", 1462f, 823f, 1808f, 904f, 16, "MiddleCenter" });
                if (DropSubmit(e) != null) s.Buttons.Add(new object[] { new[] { 1261f, 823, 1452, 904 }, "submit" }); else s.Holes.Add(new[] { 1259f, 821, 1455, 906 });
                return s;
            }
            if (IsA(e, RecyclerType))
            {   // Rust's screen: RECYCLER title, Input bar 485-517, 6 input slots 529-616, Output bar 631-662 (efficiency on the right), 6 output slots 674-761,
                // Controls bar 776-808, then Turn On (1261-1453 x 823-904) and its sentence (1462-1808)
                s.Top = 485 - BARH; s.Bottom = 916; s.NoSort = true;   // input and output share one container: sorting would mix them
                s.Bars.Add(new[] { 1247f, 485, 1821, 517 }); s.Labels.Add(new object[] { "Input", 1263f, 485f, 1500f, 517f, 18, "MiddleLeft" });
                s.Bars.Add(new[] { 1247f, 631, 1821, 662 }); s.Labels.Add(new object[] { "Output", 1263f, 631f, 1500f, 662f, 18, "MiddleLeft" });
                s.Labels.Add(new object[] { RecyclerRate(e), 1500f, 631f, 1805f, 662f, 18, "MiddleRight", GREENTX });
                for (var i = 0; i < 6; i++) { float x = 1258 + 93 * i; s.Holes.Add(new[] { x, 529, x + 87, 616 }); s.Holes.Add(new[] { x, 674, x + 87, 761 }); }
                s.Bars.Add(new[] { 1247f, 776, 1821, 808 }); s.Labels.Add(new object[] { "Controls", 1263f, 776f, 1500f, 808f, 18, "MiddleLeft" });
                s.Bars.Add(new[] { 1247f, 811, 1821, 916 });
                var on = IsOn(e);
                s.Labels.Add(new object[] { on ? "The Recycler is on. It stops by itself when there is nothing left to recycle." : "The Recycler is off. Input items to recycle and switch it on.", 1462f, 823f, 1808f, 904f, 16, "MiddleCenter" });
                s.Buttons.Add(new object[] { new[] { 1261f, 823, 1453, 904 }, "recycle" });
                return s;
            }
            if (IsLight(e))
            {   // Rust's screen: LOOT title, a "Loot" bar 1249-1819 x 788-820, then the fuel slot(s) centred below at 830-914 (84 wide)
                s.Top = 820 - BARH; s.Bottom = 925;   // our top bar sits over Rust's LOOT title and "Loot" bar
                int n = Math.Max(1, Math.Min(Inv(e).capacity, OvenSlots(e, "fuelSlots") > 0 ? OvenSlots(e, "fuelSlots") : 1)); float w = 84 * n + 6 * (n - 1), x0 = 1534 - w / 2;
                for (var i = 0; i < n; i++) s.Holes.Add(new[] { x0 + 90 * i, 830, x0 + 90 * i + 84, 914 });
                s.NoSort = n <= 1;
                return s;
            }
            if (IsA(e, OvenType))
            {
                int fuel = OvenSlots(e, "fuelSlots"), input = OvenSlots(e, "inputSlots"), output = OvenSlots(e, "outputSlots");
                bool big = output > 5 || input > 5 || fuel > 5;
                float ft = big ? 299 : 407, it = big ? 467 : 575, ot = big ? 643 : 743, a1, a2, b1, b2, c1, c2, x1, x2;
                s.Top = (big ? 247 : 355) - BARH; s.Bottom = 916;
                s.Labels.Add(new object[] { "FUEL", 1285f, ft - 35, 1500f, ft - 11, 16, "MiddleLeft" }); SlotRow(s, Math.Min(5, fuel), ft, out a1, out a2);
                s.Labels.Add(new object[] { "INPUT", 1285f, it - 35, 1500f, it - 11, 16, "MiddleLeft" }); SlotRow(s, Math.Min(5, input), it, out b1, out b2);
                s.Labels.Add(new object[] { "OUTPUT", 1285f, (big ? 612 : ot - 23) - 12, 1500f, (big ? 612 : ot - 23) + 12, 16, "MiddleLeft" }); SlotRow(s, Math.Min(5, output), ot, out c1, out c2);
                for (var r = 1; r * 5 < output; r++) SlotRow(s, Math.Min(5, output - r * 5), ot + 93 * r, out x1, out x2);
                Arrow(s, a1, a2, ft + 87, it - 17); Arrow(s, b1, b2, it + 87, big ? 618 : ot - 17);
                s.Bars.Add(new[] { 1247f, 868, 1821, 916 }); s.Labels.Add(new object[] { "CONTROLS", 1261f, 868f, 1500f, 915f, 18, "MiddleLeft" });
                if (Method(e, "StartCooking") != null && Method(e, "StopCooking") != null) s.Buttons.Add(new object[] { new[] { 1687f, 868, 1821, 915 }, "oven" });
                else s.Holes.Add(new[] { 1684f, 868, 1818, 915 });
                return s;
            }
            return null;
        }
        // drop boxes: the owner sees the storage (a normal 2-row box); everyone else sees the deposit slots and Submit
        private static bool DropOwner(BaseEntity e, BasePlayer p)
        {
            if (p == null) return true;
            try { var m = e.GetType().GetMethod("PlayerIsOwner", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new[] { typeof(BasePlayer) }, null); if (m != null) return (bool)m.Invoke(e, new object[] { p }); } catch { }
            return e.OwnerID == p.userID;
        }
        private static MethodInfo DropSubmit(object box)
        {   // Rust's own "submit what's in the slots" (takes the player)
            foreach (var m in box.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (m.Name.IndexOf("Submit", StringComparison.OrdinalIgnoreCase) < 0) continue;
                var ps = m.GetParameters(); if (ps.Length == 1 && ps[0].ParameterType == typeof(BasePlayer)) return m;
            }
            return null;
        }
        // our own buttons call the same things Rust's buttons do (found by name, so a Rust update can't stop the plugin compiling)
        private static MethodInfo Method(object o, string name) { try { return o?.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null); } catch { return null; } }
        private static bool IsOn(object o) { try { var m = Method(o, "IsOn"); return m != null && (bool)m.Invoke(o, null); } catch { return false; } }
        private static MethodInfo LockerEquip(object locker)
        {   // Rust's own "equip this row" on the locker: takes the row number and the player
            if (locker == null) return null;
            foreach (var m in locker.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (m.Name.IndexOf("Equip", StringComparison.OrdinalIgnoreCase) < 0) continue;
                var ps = m.GetParameters();
                if (ps.Length == 2 && ps.Any(x => x.ParameterType == typeof(int)) && ps.Any(x => x.ParameterType == typeof(BasePlayer))) return m;
            }
            return null;
        }
        // "50% EFFICIENCY, 5 SEC": read from the recycler (safe zone / radtown / normal) the way Rust works it out, found by name so updates can't break the build
        private static string RecyclerRate(BaseEntity r)
        {
            float eff = -1, secs = -1;
            try
            {
                foreach (var m in r.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                {
                    if (m.GetParameters().Length != 0 || m.ReturnType != typeof(float)) continue;
                    if (eff < 0 && m.Name.IndexOf("Efficiency", StringComparison.OrdinalIgnoreCase) >= 0) eff = (float)m.Invoke(r, null);
                    else if (secs < 0 && (m.Name.IndexOf("Duration", StringComparison.OrdinalIgnoreCase) >= 0 || m.Name.IndexOf("RecycleTime", StringComparison.OrdinalIgnoreCase) >= 0)) secs = (float)m.Invoke(r, null);
                }
            }
            catch { }
            if (eff < 0)
            {
                var safe = false; try { var m = Method(r, "InSafeZone"); if (m != null) safe = (bool)m.Invoke(r, null); } catch { }
                var f = Field(r, safe ? "safezoneRecycleEfficiency" : "recycleEfficiency") ?? Field(r, "recycleEfficiency");
                eff = f is float ? (float)f : 0.5f;
            }
            if (secs < 0) { var f = Field(r, "recycleTime") ?? Field(r, "recycleDuration"); secs = f is float ? (float)f : 5f; }
            return "RATE " + Mathf.RoundToInt(eff * 100) + "|" + secs.ToString("0.#", CultureInfo.InvariantCulture);   // the panel writes it out in the player's language
        }
        private void TakeAll(BasePlayer p, BaseEntity box)
        {   // everything into the player's inventory (recycler: just the output); what doesn't fit stays where it is
            var inv = Inv(box); if (inv == null || p?.inventory == null) return;
            var rec = IsA(box, RecyclerType); int took = 0, left = 0;
            foreach (var it in inv.itemList.ToList())
            {
                if (it == null || rec && it.position < 6) continue;
                var before = it.amount;
                if (it.MoveToContainer(p.inventory.containerMain) || it.MoveToContainer(p.inventory.containerBelt)) { took++; continue; }
                if (it.amount < before) took++;
                left++;
            }
            if (left > 0) Reply(p, Cm("Your inventory is full."));
        }
        private void ToggleRecycler(BasePlayer p, BaseEntity r)
        {
            var on = IsOn(r);
            if (!on && (Inv(r)?.itemList.All(i => i == null || i.position > 5) ?? true)) { Reply(p, Cm("Put something in the input to recycle.")); return; }
            try { Method(r, on ? "StopRecycling" : "StartRecycling")?.Invoke(r, null); } catch { }
        }
        private object OnRecyclerToggle(BaseEntity r, BasePlayer by)
        {   // Rust's own switch or ours: redraw for everyone looking
            NextTick(() => { foreach (var kv in viewing.ToList()) if (kv.Value == r) { var q = BasePlayer.FindByID(kv.Key); if (q != null) Draw(q, r); } });
            return null;
        }
        private void ToggleOven(BasePlayer p, BaseEntity oven)
        {
            var on = IsOn(oven);
            try { Method(oven, on ? "StopCooking" : "StartCooking")?.Invoke(oven, null); } catch { }
            if (!on) timer.Once(0.5f, () => { if (p != null && oven != null && !oven.IsDestroyed && !IsOn(oven)) Reply(p, Cm("It needs fuel to turn on.")); });
        }
        private void Swap(BasePlayer p, BaseEntity locker, int row)
        {   // swap what the player wears and holds with one locker row (Rust's own locker code if we can find it, otherwise the same thing done here)
            var m = LockerEquip(locker);
            if (m != null) { try { m.Invoke(locker, m.GetParameters()[0].ParameterType == typeof(int) ? new object[] { row, p } : new object[] { p, row }); return; } catch { } }
            var inv = Inv(locker); var wear = p?.inventory?.containerWear; var belt = p?.inventory?.containerBelt;
            if (inv == null || wear == null || belt == null) return;
            int start = row * 14; bool pack = wear.capacity >= 8;   // newer Rust: the row's second line starts with the backpack slot, then the 6 belt slots
            var pairs = new List<object[]>();
            for (var i = 0; i < 7; i++) pairs.Add(new object[] { start + i, wear, i });
            for (var j = 0; j < 7; j++)
            {
                if (pack && j == 0) pairs.Add(new object[] { start + 7, wear, 7 });
                else if (pack) pairs.Add(new object[] { start + 7 + j, belt, j - 1 });
                else if (j < belt.capacity) pairs.Add(new object[] { start + 7 + j, belt, j });
            }
            Func<ItemContainer, int, Item> at = (c, pos) => c.itemList.FirstOrDefault(x => x != null && x.position == pos);
            var moves = new List<object[]>();   // item, to container, to slot
            foreach (var pr in pairs)
            {
                int ls = (int)pr[0], ps = (int)pr[2]; var pc = (ItemContainer)pr[1];
                var li = at(inv, ls); var pi = at(pc, ps);
                if (li != null) moves.Add(new object[] { li, pc, ps });
                if (pi != null) moves.Add(new object[] { pi, inv, ls });
            }
            foreach (var mv in moves) ((Item)mv[0]).RemoveFromContainer();
            foreach (var mv in moves)
            {
                var it = (Item)mv[0]; var to = (ItemContainer)mv[1];
                if (it.MoveToContainer(to, (int)mv[2], false) || it.MoveToContainer(to, -1, false)) continue;
                if (it.MoveToContainer(p.inventory.containerMain, -1, true)) continue;   // never lost: into the player's inventory, or dropped at their feet
                it.Drop(p.transform.position + Vector3.up, Vector3.zero);
            }
            inv.MarkDirty(); wear.MarkDirty(); belt.MarkDirty();
        }
        private object OnOvenToggle(BaseEntity oven, BasePlayer by)
        {   // someone turned it on or off (our button or Rust's): everyone looking at it sees the new state
            NextTick(() => { foreach (var kv in viewing.ToList()) if (kv.Value == oven) { var q = BasePlayer.FindByID(kv.Key); if (q != null) Draw(q, oven); } });
            return null;
        }

        // the panel's area minus the holes, as rectangles (screen pixels)
        private static List<float[]> Cut(float x1, float y1, float x2, float y2, List<float[]> holes)
        {
            var ys = new SortedSet<float> { y1, y2 };
            foreach (var h in holes) { if (h[1] > y1 && h[1] < y2) ys.Add(h[1]); if (h[3] > y1 && h[3] < y2) ys.Add(h[3]); }
            var yl = ys.ToList(); var outR = new List<float[]>();
            for (var i = 0; i + 1 < yl.Count; i++)
            {
                float a = yl[i], b = yl[i + 1], x = x1;
                foreach (var h in holes.Where(h => h[1] < b && h[3] > a).OrderBy(h => h[0])) { if (h[0] > x) outR.Add(new[] { x, a, h[0], b }); x = Math.Max(x, h[2]); }
                if (x < x2) outR.Add(new[] { x, a, x2, b });
            }
            return outR;
        }
        // the panel's title: the box's own name, as Rust shows it ("Industrial Storage Vertical Barrel")
        private static Dictionary<string, string> deployName;
        // the prefab an item places (found by name, so it keeps working whatever Rust calls its deploy component)
        private static string DeployPath(ItemDefinition d)
        {
            if (d == null) return null;
            try
            {
                foreach (var c in d.GetComponents<Component>())
                {
                    if (c == null) continue;
                    var f = c.GetType().GetField("entityPrefab"); var r = f?.GetValue(c); if (r == null) continue;
                    var t = r.GetType(); var v = t.GetProperty("resourcePath")?.GetValue(r, null) ?? t.GetField("resourcePath")?.GetValue(r);
                    if (v is string) return (string)v;
                }
            }
            catch { }
            return null;
        }
        private static string TitleOf(BaseEntity e)
        {
            string k = RawKind(e), t; if (k != null && k != "OTHER STORAGE" && k != "VEHICLE STORAGE" && BoxTitle.TryGetValue(k, out t)) return t;
            if (deployName == null)
            {
                deployName = new Dictionary<string, string>();
                foreach (var d in ItemManager.itemList)
                {
                    var path = DeployPath(d);
                    if (!string.IsNullOrEmpty(path) && !deployName.ContainsKey(path)) deployName[path] = d.displayName?.english ?? d.shortname;
                }
            }
            if (e != null && e.PrefabName != null && deployName.TryGetValue(e.PrefabName, out t)) return t;
            if (k != null && BoxTitle.TryGetValue(k, out t)) return t;
            var n = (e?.ShortPrefabName ?? "storage").Replace(".deployed", "").Replace("_deployed", "").Replace('_', ' ').Replace('.', ' ').Trim();
            return CultureInfo.InvariantCulture.TextInfo.ToTitleCase(n.ToLowerInvariant());
        }
        private static readonly string[] Modes = { "NAME", "CATEGORY", "AMOUNT" };
        private readonly Dictionary<ulong, int> modeOf = new Dictionary<ulong, int>();   // each player's picked sort (until the server restarts)
        private int ModeOf(BasePlayer p) { int m; return p != null && modeOf.TryGetValue(p.userID, out m) ? m : config.DefaultSort; }

        // two stacks can be merged when Rust would stack them: same item and skin, nothing inside, no condition or blueprint data, same name
        private static bool Stacks(Item a, Item b) =>
            a.info == b.info && a.skin == b.skin && a.info.stackable > 1 && !a.hasCondition && a.contents == null && b.contents == null
            && a.instanceData == null && b.instanceData == null && a.name == b.name;
        private static string NameOf(Item i) => !string.IsNullOrEmpty(i.name) ? i.name : i.info.displayName?.english ?? i.info.shortname;
        private static int Compare(Item a, Item b, int mode)
        {
            var n = string.Compare(NameOf(a), NameOf(b), StringComparison.OrdinalIgnoreCase);
            if (mode == 1) { var c = ((int)a.info.category).CompareTo((int)b.info.category); if (c != 0) return c; }   // Rust's own category order
            if (mode == 2) { var c = b.amount.CompareTo(a.amount); return c != 0 ? c : n; }
            return n != 0 ? n : b.amount.CompareTo(a.amount);
        }
        // merge part stacks (MERGE STACKS), then put everything back in order from the first slot
        private void SortBox(BasePlayer p, BaseEntity box)
        {
            var c = Inv(box); if (c == null) return;
            var mode = ModeOf(p); var merged = 0;
            if (box.ShortPrefabName == "dropbox.deployed" && !DropOwner(box, p)) return;   // posting into someone's drop box: nothing to sort
            var ownSlots = BarOnly(box, p);   // locker / composter / refinery: Rust puts each item in a slot that takes it (fuel in the fuel slot and so on)
            var items = c.itemList.Where(i => i != null).OrderBy(i => i.position).ToList();
            if (items.Count == 0) { Reply(p, Cm("This box is empty.")); return; }
            if (config.MergeStacks)
                for (var x = 0; x < items.Count; x++)
                {   // later part stacks go into earlier ones of the same thing
                    var it = items[x]; if (it.amount <= 0 || it.parent != c) continue;
                    for (var y = x + 1; y < items.Count; y++)
                    {
                        var o = items[y]; if (o.amount <= 0 || o.parent != c || !Stacks(it, o)) continue;
                        var room = it.MaxStackable() - it.amount; if (room <= 0) break;
                        var m = Math.Min(room, o.amount); it.amount += m; it.MarkDirty();
                        if (m >= o.amount) { o.RemoveFromContainer(); o.Remove(); merged++; } else { o.amount -= m; o.MarkDirty(); }
                    }
                }
            var left = c.itemList.Where(i => i != null && i.amount > 0).ToList();
            left.Sort((a, b) => Compare(a, b, mode));
            foreach (var it in left) it.RemoveFromContainer();
            for (var i = 0; i < left.Count; i++)
            {   // back in, in order (anything that won't go back in its slot goes in any free one; it never disappears)
                var it = left[i];
                if ((!ownSlots && it.MoveToContainer(c, i, false)) || it.MoveToContainer(c, -1, false)) continue;
                it.Drop(box.transform.position + Vector3.up * 1.2f, Vector3.zero);
            }
            c.MarkDirty(); ItemManager.DoRemoves();
            var msg = Cm("Sorted {count} items by {mode}.", "count", left.Count, "mode", T(Modes[mode]).ToLowerInvariant());
            if (merged > 0) { var mm = Cm("Merged {count} stacks.", "count", merged); msg = string.IsNullOrEmpty(msg) ? mm : string.IsNullOrEmpty(mm) ? msg : msg + " " + mm; }
            Reply(p, msg);
        }
        private bool IsAdmin(BasePlayer p) => p.IsAdmin || permission.UserHasPermission(p.UserIDString, PermAdmin);
        private bool CanUse(BasePlayer p) => !config.NeedPermission || p.IsAdmin || permission.UserHasPermission(p.UserIDString, PermUse);

        // /bsa's example box: the same messy box as the preview (sorted for real in memory, nothing in the world changes)
        private class Fake { public string Sh; public int N; }
        private static List<Fake> Messy() => new[] { "wood:300", "", "ammo.rifle:30", "hatchet:1", "", "stones:450", "cloth:40", "sulfur:1000", "", "bandage:2", "wood:700", "scrap:85",
            "ammo.rifle:64", "", "charcoal:250", "hoodie:1", "stones:1000", "", "cloth:60", "can.beans:3", "metal.fragments:400", "", "metal.ore:120", "rifle.ak:1",
            "sulfur:350", "bandage:1", "", "hammer:1", "lowgradefuel:80", "ammo.pistol:50", "metal.fragments:600", "gears:2", "", "scrap:40", "syringe.medical:1", "charcoal:750" }
            .Select(s => s == "" ? null : new Fake { Sh = s.Split(':')[0], N = int.Parse(s.Split(':')[1]) }).ToList();
        private readonly Dictionary<ulong, List<Fake>> fakes = new Dictionary<ulong, List<Fake>>();
        private void SortFake(BasePlayer p)
        {
            List<Fake> f; if (!fakes.TryGetValue(p.userID, out f)) return;
            var mode = ModeOf(p); var list = f.Where(x => x != null).Select(x => new Fake { Sh = x.Sh, N = x.N }).ToList(); var merged = 0;
            if (config.MergeStacks)
            {
                var outl = new List<Fake>();
                foreach (var it in list)
                {
                    var d = ItemManager.FindItemDefinition(it.Sh); var max = d != null ? d.stackable : 1; var left = it.N;
                    if (max > 1) foreach (var o in outl) { if (o.Sh != it.Sh || o.N >= max || left <= 0) continue; var m = Math.Min(max - o.N, left); o.N += m; left -= m; }
                    if (left > 0) outl.Add(new Fake { Sh = it.Sh, N = left }); else merged++;
                }
                list = outl;
            }
            Func<Fake, string> nm = x => ItemManager.FindItemDefinition(x.Sh)?.displayName?.english ?? x.Sh;
            Func<Fake, int> cat = x => (int)(ItemManager.FindItemDefinition(x.Sh)?.category ?? ItemCategory.Misc);
            list.Sort((a, b) =>
            {
                var n = string.Compare(nm(a), nm(b), StringComparison.OrdinalIgnoreCase);
                if (mode == 1) { var c = cat(a).CompareTo(cat(b)); if (c != 0) return c; }
                if (mode == 2) { var c = b.N.CompareTo(a.N); return c != 0 ? c : n; }
                return n != 0 ? n : b.N.CompareTo(a.N);
            });
            fakes[p.userID] = Enumerable.Range(0, 48).Select(i => i < list.Count ? list[i] : null).ToList();
            var msg = Cm("Sorted {count} items by {mode}.", "count", list.Count, "mode", T(Modes[mode]).ToLowerInvariant());
            if (merged > 0) { var mm = Cm("Merged {count} stacks.", "count", merged); msg = string.IsNullOrEmpty(msg) ? mm : string.IsNullOrEmpty(mm) ? msg : msg + " " + mm; }
            Reply(p, msg);
        }

        #endregion

        #region Hooks

        private void Init()
        {
            permission.RegisterPermission(PermUse, this); permission.RegisterPermission(PermAdmin, this);
            if (cmd != null && !string.IsNullOrEmpty(config.AdminCommand)) cmd.AddChatCommand(config.AdminCommand.TrimStart('/'), this, (BasePlayer p, string c, string[] args) => OpenVirtual(p));
            try { playerLang = Interface.Oxide.DataFileSystem.ReadObject<Dictionary<ulong, int>>("BoxSort_Languages") ?? new Dictionary<ulong, int>(); } catch { playerLang = new Dictionary<ulong, int>(); }
        }
        private void OnServerInitialized()
        {
            foreach (var kv in Images)
                try { img[kv.Key] = FileStorage.server.StoreByCrc(CommunityEntity.ServerInstance.net.ID, FileStorage.Type.png, Convert.FromBase64String(kv.Value)).ToString(); }
                catch (Exception ex) { PrintWarning($"Could not store image {kv.Key}: {ex.Message}"); }
            timer.Every(1f, WatchOnOff);
        }
        // recyclers stop by themselves when empty and fires when the fuel runs out: keep Turn On / Turn Off right for whoever is looking
        private readonly Dictionary<ulong, bool> lastOn = new Dictionary<ulong, bool>();
        private void WatchOnOff()
        {
            foreach (var kv in viewing.ToList())
            {
                var e = kv.Value; if (e == null || e.IsDestroyed || !(IsA(e, RecyclerType) || IsA(e, OvenType))) { lastOn.Remove(kv.Key); continue; }
                var on = IsOn(e); bool was;
                if (lastOn.TryGetValue(kv.Key, out was) && was != on) { var q = BasePlayer.FindByID(kv.Key); if (q != null) Draw(q, e); }
                lastOn[kv.Key] = on;
            }
        }
        private void Unload() { foreach (var p in BasePlayer.activePlayerList) Hide(p); }

        private readonly Dictionary<ulong, BaseEntity> viewing = new Dictionary<ulong, BaseEntity>();
        private readonly HashSet<ulong> settingsOpen = new HashSet<ulong>();
        private readonly HashSet<ulong> virt = new HashSet<ulong>();   // admins in /bsa (the example box)
        private bool IsVirt(BasePlayer p) => p != null && virt.Contains(p.userID);
        // /bsa (admins): the only way into the admin settings. Opens the settings pop-up with an example box on the right,
        // so theme, language and the sort can be seen as they change (nothing in the world is touched).
        private void OpenVirtual(BasePlayer p)
        {
            if (p == null) return;
            if (!IsAdmin(p)) { Use(p); Reply(p, Cm("Only admins can use this.")); return; }
            Hide(p);
            virt.Add(p.userID); fakes[p.userID] = Messy().Concat(Enumerable.Repeat<Fake>(null, 12)).ToList();
            settingsOpen.Add(p.userID);
            Show(p, null); Pop(p, true);
        }
        private readonly HashSet<string> reported = new HashSet<string>();
        // admins only: why a box has no panel, in their chat and the server console (once per box type), so it can be sent to me as it is
        private void AdminNote(BasePlayer p, string msg) { Puts(msg); p.ChatMessage("<color=#e0a030>[BoxSort admin]</color> " + msg); }
        private void OnLootEntity(BasePlayer p, BaseEntity e)
        {
            var box = e; if (p == null || e == null) return;
            if (Inv(box) == null) { var key = "type:" + e.GetType().Name; if (IsAdmin(p) && reported.Add(key)) AdminNote(p, $"No panel on '{e.ShortPrefabName}' ({e.GetType().Name}): it has no item slots"); return; }
            if (IsVirt(p)) Hide(p);   // a real box opened: the normal panel instead
            if (KindOf(box) == null)
            {   // admins: say once in the server console why a box has no panel, so it's easy to report
                var why = WhyNot(box) ?? "turned off in /bsa"; var key = (box.ShortPrefabName ?? "?") + why;
                if (IsAdmin(p) && reported.Add(key)) AdminNote(p, $"No panel on '{box.ShortPrefabName}' ({box.GetType().Name}, {Inv(box)?.capacity ?? 0} slots): {why}");
                return;
            }
            if (!CanUse(p)) return;
            viewing[p.userID] = box; NextTick(() => { BaseEntity b; if (p != null && viewing.TryGetValue(p.userID, out b) && b == box) Show(p, box); });
        }
        private void OnLootEntityEnd(BasePlayer p, BaseCombatEntity e) { if (p != null && viewing.ContainsKey(p.userID)) Hide(p); }
        private void OnPlayerDisconnected(BasePlayer p) { if (p != null) Hide(p); }
        // the SORT button goes grey when the box is empty (and green again when something goes in)
        private void OnItemAddedToContainer(ItemContainer c, Item i) => Changed(c);
        private void OnItemRemovedFromContainer(ItemContainer c, Item i) => Changed(c);
        private readonly HashSet<ulong> pending = new HashSet<ulong>();
        private void Changed(ItemContainer c)
        {
            var box = c?.entityOwner as BaseEntity; if (box == null || box.net == null || viewing.Count == 0) return;
            var id = box.net.ID.Value; if (!pending.Add(id)) return;
            NextTick(() =>
            {
                pending.Remove(id);
                foreach (var kv in viewing.ToList()) if (kv.Value == box) { var q = BasePlayer.FindByID(kv.Key); if (q != null) Draw(q, box); }
            });
        }

        [ConsoleCommand("bs")]
        private void CmdBs(ConsoleSystem.Arg arg)
        {
            var p = arg.Player(); if (p == null || arg.Args == null || arg.Args.Length == 0) return;
            var a = arg.Args.Select(x => x.ToString()).ToArray();
            BaseEntity box; viewing.TryGetValue(p.userID, out box);
            var inVirt = IsVirt(p) && IsAdmin(p);
            if (box == null && !inVirt) return;
            if (box != null && (box.IsDestroyed || KindOf(box) == null)) { Hide(p); return; }
            Use(p);
            var rest = string.Join(" ", a.Skip(2).ToArray()).Trim();
            switch (a[0])
            {
                case "vclose": Hide(p); return;   // /bsa's X
                case "sort": if (inVirt) SortFake(p); else SortBox(p, box); Draw(p, box); return;
                case "take": if (box != null && !inVirt && HasTakeAll(box)) { TakeAll(p, box); NextTick(() => Draw(p, box)); } return;
                case "recycle": if (box != null && !inVirt) { ToggleRecycler(p, box); NextTick(() => Draw(p, box)); } return;
                case "oven": if (box != null && !inVirt) { ToggleOven(p, box); NextTick(() => Draw(p, box)); } return;
                case "submit": if (box != null && !inVirt) { try { DropSubmit(box)?.Invoke(box, new object[] { p }); } catch { } NextTick(() => Draw(p, box)); } return;
                case "swap": { int r; if (box != null && !inVirt && a.Length > 1 && int.TryParse(a[1], out r)) Swap(p, box, r); } return;
                case "mode": modeOf[p.userID] = (ModeOf(p) + (a.Length > 1 && a[1] == "-1" ? 2 : 1)) % 3; Draw(p, box); return;
                case "set": if (!inVirt && !config.PlayerSettingsIcon) return; if (!settingsOpen.Remove(p.userID)) settingsOpen.Add(p.userID); Pop(p, true); Draw(p, box); return;
                case "close": if (inVirt) { Hide(p); return; } settingsOpen.Remove(p.userID); Pop(p); Draw(p, box); return;   // /bsa: CLOSE closes the example box too
                case "mylang":
                    {   // anyone: their own language (players: only while the settings icon is on)
                        if ((!inVirt && !config.PlayerSettingsIcon) || a.Length < 2) return;
                        playerLang[p.userID] = (LangOf(p) + (a[1] == "-1" ? -1 : 1) + 5) % 5; SaveLangs();
                        Show(p, box); Pop(p); return;
                    }
            }
            if (!inVirt) return;   // the rest is the admins' settings (/bsa)
            switch (a[0])
            {
                case "opt":
                    {   // the pickers and ON / OFF buttons: everything drawn again for everyone looking
                        if (a.Length < 2) return; var dir = a.Length > 2 && a[2] == "-1" ? -1 : 1;
                        if (a[1] == "lang") config.Language = (Mathf.Clamp(config.Language, 0, 4) + dir + 5) % 5;
                        else if (a[1] == "theme") config.Theme = (Mathf.Clamp(config.Theme, 0, ThemeNames.Length - 1) + dir + ThemeNames.Length) % ThemeNames.Length;
                        else if (a[1] == "sort") { config.DefaultSort = (config.DefaultSort + dir + 3) % 3; modeOf.Clear(); }
                        else if (a[1] == "merge") config.MergeStacks = !config.MergeStacks;
                        else if (a[1] == "picon") { config.PlayerSettingsIcon = !config.PlayerSettingsIcon; if (!config.PlayerSettingsIcon) settingsOpen.RemoveWhere(id => !virt.Contains(id)); }
                        else if (a[1] == "box" && a.Length > 2) { int i; if (!int.TryParse(a[2], out i) || i < 0 || i >= BoxNames.Length) return; config.Boxes[BoxNames[i]] = !config.Boxes[BoxNames[i]]; HideOff(); }
                        else return;
                        SaveConfig(); Redraw(); return;
                    }
                case "text":
                    {   // CHAT ICON / CHAT PREFIX / CUSTOM COLOUR / LOGO IMAGE, typed in the pop-up (Rust sends it on ENTER); empty puts the default back
                        if (a.Length < 2) return; var def = new Configuration();
                        if (a[1] == "icon") { ulong id; config.ChatIcon = rest == "" ? "0" : ulong.TryParse(rest, out id) && (id == 0 || id > 76561197960265728UL) ? rest : config.ChatIcon; }
                        else if (a[1] == "prefix") config.ChatPrefix = rest == "" ? def.ChatPrefix : rest;
                        else if (a[1] == "colour") { config.CustomColour = HexOk(rest) ?? config.CustomColour; SaveConfig(); Redraw(); return; }
                        else if (a[1] == "logo") { config.Logo = rest.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? rest : ""; SaveConfig(); Redraw(); return; }
                        else return;
                        SaveConfig(); var saved = a[1] == "icon" ? config.ChatIcon : config.ChatPrefix;
                        if (saved != rest) PopInput(p, a[1], saved, "bs text " + a[1], a[1] == "icon" ? 17 : 40); return;   // only that box (no jump back to the top)
                    }
                case "msgoff":
                    {   // a chat message's ON / OFF button: only that button is drawn again
                        int k; if (a.Length < 2 || !int.TryParse(a[1], out k) || k < 0 || k >= ChatKeys.Length) return;
                        if (!config.MessagesOff.Remove(ChatKeys[k])) config.MessagesOff.Add(ChatKeys[k]); SaveConfig(); PopMsgOn(p, k); return;
                    }
                case "msg":
                    {   // a chat message (ENTER); empty puts the default back
                        int k; if (a.Length < 2 || !int.TryParse(a[1], out k) || k < 0 || k >= ChatKeys.Length) return;
                        config.Messages[ChatKeys[k]] = rest == "" || rest == T(ChatKeys[k]) ? ChatKeys[k] : rest; SaveConfig(); if (rest == "") PopInput(p, "m" + k, MsgText(ChatKeys[k]), "bs msg " + k, 250, T(ChatKeys[k])); return;
                    }
            }
        }
        // a box type turned off: anyone looking at one loses the panel
        private void HideOff() { foreach (var kv in viewing.ToList()) if (KindOf(kv.Value) == null) { var q = BasePlayer.FindByID(kv.Key); if (q != null) Hide(q); } }
        // after a settings change: everything drawn again (and the pop-up back on top for anyone who has it open)
        private void Redraw()
        {
            foreach (var id in virt.ToList()) { var q = BasePlayer.FindByID(id); if (q == null) continue; Show(q, null); if (settingsOpen.Contains(id)) Pop(q); }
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
        private const float FadeIn = 0.1f;   // fades in with Rust's inventory screen; on close it goes at once, like Rust's
        private const float PX = 1247, PW = 574, M = 11, BARH = 74, TY = 9;   // the panel: 11 wider than the box's slot grid each side; the top bar covers Rust's LOOT heading
        private const float SX = 1258, S = 87, SG = 6;                         // Rust's slots: 6 across, 87 wide, 6 apart; the bottom row ends at 912
        private const string UiBg = "BS.Bg", UiUnder = "BS.Under", UiPop = "BS.Pop";
        private readonly Dictionary<ulong, int> gen = new Dictionary<ulong, int>();
        private readonly Dictionary<string, string> img = new Dictionary<string, string>();
        private string Img(string k) { string v; return img.TryGetValue(k, out v) ? v : ""; }
        // the box's rows decide where the panel goes: Rust stacks the rows up from the bottom of the screen
        private static int Rows(BaseEntity box) => box == null || Inv(box) == null ? 8 : box.ShortPrefabName == "dropbox.deployed" ? 2 : Mathf.Clamp(Mathf.CeilToInt(Slots(box) / 6f), 1, 8);
        // loot crates shrink their container to what spawned and show the rest as locked (checkered) slots: Rust's screen still has all of them
        private static int Slots(BaseEntity box)
        {
            var c = Inv(box)?.capacity ?? 0;
            if (IsA(box, LootType)) { var f = Field(box, "inventorySlots"); if (f is int && (int)f > c) c = (int)f; if (c < 12) c = 12; }   // Rust's loot screen is never less than 2 rows
            return c;
        }
        private static float SlotTop(int rows) => 919 - 93 * rows;
        private static float PanelTop(int rows) => SlotTop(rows) - M - BARH;
        private static float PanelH(int rows) => 912 + M - PanelTop(rows);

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
        private static readonly string SlotUnder = Rgb(26, 25, 23), CardCol = "0.2 0.2 0.21 0.80";   // Auto Upgrade's cards (Rust's menu row colour)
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
            viewing.Remove(p.userID); settingsOpen.Remove(p.userID); virt.Remove(p.userID); fakes.Remove(p.userID);
            CuiHelper.DestroyUi(p, UiPop); CuiHelper.DestroyUi(p, UiBg); CuiHelper.DestroyUi(p, UiUnder);
        }

        // the parts that never change while the box is open: the frame round the slots and the top bar
        private void Show(BasePlayer p, BaseEntity box)
        {
            Use(p);
            CuiHelper.DestroyUi(p, UiBg); CuiHelper.DestroyUi(p, UiUnder);
            var isVirt = IsVirt(p); var rows = isVirt ? 8 : Rows(box); var shape = isVirt ? null : ShapeOf(box, p); var bar = shape != null;
            float PY = bar ? shape.Top : PanelTop(rows), PH = bar ? shape.Bottom - shape.Top : PanelH(rows), Y0 = SlotTop(rows) - PY, X0 = SX - PX, x1 = X0 + 6 * S + 5 * SG, y1 = Y0 + rows * S + (rows - 1) * SG;
            Func<float, float, float, float, Dictionary<string, object>> P = (a, b, c, d) => Cui.L(a, b, c, d, PW, PH);
            var ui = new Cui("BS.s") { Fade = FadeIn };
            if (isVirt) ui.Add("Overlay", UiBg, Cui.Screen(PX, PY, PX + PW, PY + PH), new Dictionary<string, object> { ["type"] = "NeedsCursor" });   // /bsa: no loot screen, so it brings the mouse itself
            else ui.Add("Overlay", UiBg, Cui.Screen(PX, PY, PX + PW, PY + PH));
            // the frame round the slots (edges and the gaps between slots, never the slots: items drag as normal), coloured by height
            Action<float, float, float, float> piece = (a, b, c, d) =>
            {
                const int seg = 8;
                for (var i = 0; i < seg; i++) { float s1 = b + (d - b) * i / seg, s2 = b + (d - b) * (i + 1) / seg; ui.Box(UiBg, GradAt((s1 + s2) / 2 / PH), P(a, s1, c, s2 + (i < seg - 1 ? 1f : 0))); }
            };
            if (!bar) {
            piece(0, BARH, PW, Y0); piece(0, Y0, X0, y1); piece(x1, Y0, PW, y1); piece(0, y1, PW, PH);
            for (var i = 1; i < 6; i++) piece(X0 + i * (S + SG) - SG, Y0, X0 + i * (S + SG), y1);
            for (var j = 1; j < rows; j++) ui.Box(UiBg, GradAt((Y0 + j * (S + SG)) / PH), P(X0, Y0 + j * (S + SG) - SG, x1, Y0 + j * (S + SG)));
            }
            else
            {   // the whole screen, with holes for Rust's slots and buttons, and its labels drawn again
                // each piece overlaps its neighbours by a pixel, so no see-through hairlines show where pieces meet (Rust rounds every edge to the screen)
                foreach (var r in Cut(PX, PY + BARH, PX + PW, PY + PH, shape.Holes))
                {
                    float a1 = Mathf.Max(0, r[0] - PX - 1), b1 = Mathf.Max(BARH - 1, r[1] - PY - 1), a2 = Mathf.Min(PW, r[2] - PX + 1), b2 = Mathf.Min(PH, r[3] - PY + 1);
                    if (b2 - b1 > 40) piece(a1, b1, a2, b2); else ui.Box(UiBg, GradAt(((b1 + b2) / 2) / PH), P(a1, b1, a2, b2));
                }
                foreach (var b in shape.Bars)
                {   // the bars behind the buttons: the same colour as the bottom (footer) of the plugins' pop-ups
                    foreach (var r in Cut(b[0], b[1], b[2], b[3], shape.Holes)) { var rr = r; TopGrad(ui, UiBg, (ga, gb) => P(rr[0] - PX, ga, rr[2] - PX, gb), rr[1] - PY, rr[3] - PY); }
                }
                foreach (var l in shape.Lines) ui.Box(UiBg, MUTED, P(l[0] - PX, l[1] - PY, l[2] - PX, l[3] - PY));
                foreach (var t in shape.Labels) ui.Text(UiBg, ((string)t[0]).StartsWith("OUTFIT ") ? T("OUTFIT") + ((string)t[0]).Substring(6) : ((string)t[0]).StartsWith("RATE ") ? ((string)t[0]).Substring(5).Split('|')[0] + "% " + T("EFFICIENCY") + ", " + ((string)t[0]).Split('|')[1] + " " + T("SEC") : T((string)t[0]), (int)t[5], P((float)t[1] - PX, (float)t[2] - PY, (float)t[3] - PX, (float)t[4] - PY), t.Length > 7 ? (string)t[7] : (string)t[0] == "▼" ? MUTED : TEXT, (string)t[6]);
            }
            // top bar: logo tile with the theme glow, title and the box's name
            TopGrad(ui, UiBg, (a, b) => P(0, a, PW, b), 0, BARH); ui.Box(UiBg, "1 1 1 0.06", P(0, BARH - 1, PW, BARH));
            ui.Box(UiBg, AccA(.25f), P(0, 0, 58, BARH));
            var tile = ui.Box(UiBg, AccA(.95f), P(13, 12 + TY, 45, 44 + TY));
            if (!string.IsNullOrEmpty(config.Logo)) ui.Url(tile, config.Logo.Trim(), Cui.L(0, 0, 1, 1, 1, 1)); else ui.Png(tile, Img("logo"), Cui.L(0, 0, 1, 1, 1, 1));   // LOGO IMAGE: your own, or the default logo
            float gx = isVirt ? 44 : 0, tx2 = PW - 58 - gx - 92 - 6 - 160 - 4;   // the text stops short of the sort controls
            ui.Text(UiBg, "BOX SORT", 22, P(70, 7 + TY, tx2, 31 + TY), BRIGHT);
            string title = isVirt ? "Large Wooden Box" : TitleOf(box);
            ui.Text(UiBg, title ?? "", 14, P(70, 30 + TY, tx2, 50 + TY), BRIGHT, "MiddleLeft", false);
            // behind the whole panel, in Rust's "Under" layer (below the loot screen, so dragging works): gives the slots an even dark background
            if (!isVirt) { ui.Add("Under", UiUnder, Cui.Screen(PX, PY, PX + PW, PY + PH)); ui.Box(UiUnder, SlotUnder, Cui.L(0, 0, 1, 1, 1, 1)); }
            Draw(p, box, ui);   // the buttons go in the same message, so everything appears together
            CuiHelper.AddUi(p, ui.Json());
        }

        // the parts that change: the sort picker, SORT (grey when the box is empty), the settings icon, /bsa's X and example items
        private void Draw(BasePlayer p, BaseEntity box, Cui into = null)
        {
            var isVirt = IsVirt(p);
            if (p == null || (box == null && !isVirt) || (box != null && box.IsDestroyed)) return;
            Use(p); int g0; gen.TryGetValue(p.userID, out g0); var old = "BS.D" + g0; var name = "BS.D" + (g0 + 1); gen[p.userID] = g0 + 1;
            var ui = into ?? new Cui(name); if (into != null) ui.Prefix(name);
            ui.Add(UiBg, name, Cui.L(0, 0, 1, 1, 1, 1));
            var rows = isVirt ? 8 : Rows(box); var shp = isVirt ? null : ShapeOf(box, p); float PH = shp != null ? shp.Bottom - shp.Top : PanelH(rows), Y0 = SlotTop(rows) - PanelTop(rows), X0 = SX - PX;
            Func<float, float, float, float, Dictionary<string, object>> P = (a, b, c, d) => Cui.L(a, b, c, d, PW, PH);
            var grad = Img("grad_btn"); var gear = isVirt || config.PlayerSettingsIcon; var open = gear && settingsOpen.Contains(p.userID);
            float gx = isVirt ? 44 : 0;
            if (isVirt) { var xb = ui.Button(name, AccShade(.47f), P(PW - 52, 9 + TY, PW - 12, 47 + TY), "✕", 18, BRIGHT, "bs vclose", grad); }   // /bsa: the X closes it
            if (gear)
            {   // the settings icon (admins in /bsa: all the settings; players: their language): green, red while open
                var gb = ui.Button(name, open ? AccShade(.47f) : GREEN, P(PW - 52 - gx, 9 + TY, PW - 12 - gx, 47 + TY), "", 12, BRIGHT, "bs set", grad);
                ui.Png(gb, Img("gear"), Cui.L(10, 9, 30, 29, 40, 38));
            }
            List<Fake> f = null; if (isVirt) fakes.TryGetValue(p.userID, out f);
            var any = isVirt ? f != null && f.Any(x => x != null) : Inv(box) != null && Inv(box).itemList.Count > 0;
            var take = !isVirt && HasTakeAll(box);
            if (take)
            {   // TAKE ALL next to the settings icon (green when there's something to take)
                float tx2b = PW - 58 - gx, tx1b = tx2b - 120;
                var canTake = IsA(box, RecyclerType) ? Inv(box) != null && Inv(box).itemList.Any(i => i != null && i.position >= 6) : any;
                if (canTake) ui.Button(name, GREEN, P(tx1b, 9 + TY, tx2b, 47 + TY), T("TAKE ALL"), 18, BRIGHT, "bs take", grad);
                else { ui.Box(name, GREY, P(tx1b, 9 + TY, tx2b, 47 + TY)); ui.Text(name, T("TAKE ALL"), 18, P(tx1b, 9 + TY, tx2b, 47 + TY), MUTED, "MiddleCenter"); }
            }
            if (!take && (shp == null || !shp.NoSort))
            {
                float sx2 = PW - 58 - gx, sx1 = sx2 - 92;
                if (any) ui.Button(name, GREEN, P(sx1, 9 + TY, sx2, 47 + TY), T("SORT"), 18, BRIGHT, "bs sort", grad);
                else { ui.Box(name, GREY, P(sx1, 9 + TY, sx2, 47 + TY)); ui.Text(name, T("SORT"), 18, P(sx1, 9 + TY, sx2, 47 + TY), MUTED, "MiddleCenter"); }   // empty box: nothing to sort
                float px2 = sx1 - 6, px1 = px2 - 160;   // ‹ sort mode › (wide enough for the longest translation)
                var pk = ui.Box(name, GREY, P(px1, 9 + TY, px2, 47 + TY));
                Arrow(ui, pk, Cui.L(0, 0, 34, 38, 160, 38), -1, "bs mode -1");
                ui.Text(pk, T(Modes[ModeOf(p)]), 13, Cui.L(34, 0, 126, 38, 160, 38), BRIGHT, "MiddleCenter");
                Arrow(ui, pk, Cui.L(126, 0, 160, 38, 160, 38), 1, "bs mode 1");
            }
            if (shp != null)
                foreach (var b in shp.Buttons)
                {   // our own TURN ON / OFF and Swap, in the panel's colours
                    var r = (float[])b[0]; var cmd = (string)b[1]; Func<float, float, float, float, Dictionary<string, object>> Q = (x1, y1, x2, y2) => P(x1 - PX, y1 - shp.Top, x2 - PX, y2 - shp.Top);
                    if (cmd == "oven") { var on = IsOn(box); ui.Button(name, on ? AccA(.95f) : GREEN, Q(r[0], r[1], r[2], r[3]), T(on ? "TURN OFF" : "TURN ON"), 18, BRIGHT, "bs oven", grad); }
                    else if (cmd == "recycle") { var on = IsOn(box); ui.Button(name, on ? AccA(.95f) : GREEN, Q(r[0], r[1], r[2], r[3]), T(on ? "Turn Off" : "Turn On"), 26, BRIGHT, "bs recycle", grad); }
                    else if (cmd == "submit") ui.Button(name, GREEN, Q(r[0], r[1], r[2], r[3]), T("Submit"), 26, BRIGHT, "bs submit", grad);
                    else ui.Button(name, GREEN, Q(r[0], r[1], r[2], r[3]), T("Swap"), 20, BRIGHT, "bs " + cmd, grad);
                }
            if (isVirt && f != null)
                for (var i = 0; i < rows * 6; i++)
                {   // /bsa: no Rust slots here, so the example box's slots and items are drawn
                    float x = X0 + (i % 6) * (S + SG), y = Y0 + (i / 6) * (S + SG);
                    ui.Box(name, ROW, P(x, y, x + S, y + S));
                    var it = i < f.Count ? f[i] : null; if (it == null) continue;
                    var d = ItemManager.FindItemDefinition(it.Sh); if (d == null) continue;
                    ui.Icon(name, d.itemid, P(x + 8, y + 4, x + S - 8, y + S - 17));
                    if (it.N > 1) ui.Text(name, "x" + it.N.ToString("N0", CultureInfo.InvariantCulture), 20, P(x, y + S - 28, x + S - 5, y + S - 1), BRIGHT, "MiddleRight");
                }
            if (into != null) return;
            CuiHelper.AddUi(p, ui.Json());
            CuiHelper.DestroyUi(p, old);
        }

        // the settings pop-up: 672 x 480 in the middle of the screen, the same as the other plugins'
        private void PopMsgOn(BasePlayer p, int k)
        {   // a message's ON / OFF button and its text colour, drawn again (no jump back to the top of the list)
            if (p == null || !settingsOpen.Contains(p.userID)) return; Use(p);
            var on = !MsgOff(ChatKeys[k]); var ui = new Cui("BS.mo");
            ui.Text("BS.mr." + k, T(ChatKeys[k]), 14, Cui.L(13, 0, 500, 40, 602, 84), on ? TEXT : MUTED, "MiddleLeft", true, "BS.mt." + k);
            ui.Button("BS.mr." + k, on ? Rgb(64, 64, 61) : Rgb(20, 21, 23), Cui.L(514, 8, 594, 36, 602, 84), on ? "ON" : "OFF", 14, on ? BRIGHT : MUTED, "bs msgoff " + k, null, "BS.mo." + k);
            CuiHelper.DestroyUi(p, "BS.mt." + k); CuiHelper.DestroyUi(p, "BS.mo." + k); CuiHelper.AddUi(p, ui.Json());
        }
        private static Dictionary<string, object> InRect(string key) { var w = key.StartsWith("m") ? 586f : 354f; return Cui.L(8, 0, w - 8, 32, w, 32); }   // 8 in from each side of its box
        private void PopInput(BasePlayer p, string key, string value, string cmd, int limit, string placeholder = null)
        {   // puts a text box's saved value back (after an empty or refused entry)
            if (p == null || !settingsOpen.Contains(p.userID)) return; Use(p);
            var n = "BS.in." + key; var ui = new Cui("BS.in");
            ui.Input("BS.ib." + key, value, 14, InRect(key), cmd, limit, placeholder, n);
            CuiHelper.DestroyUi(p, n); CuiHelper.AddUi(p, ui.Json());
        }
        // players: a small pop-up with just LANGUAGE (same look as the admins' one)
        private void PopPlayer(BasePlayer p, bool opening)
        {
            const float BW = 672, BODY = 184, BH = BODY + 72, Y = 540 - BH / 2;
            var ui = new Cui("BS.p") { Fade = opening ? FadeIn : 0 };
            ui.Add("Overlay", UiPop, new Dictionary<string, object> { ["type"] = "UnityEngine.UI.Image", ["color"] = "0 0 0 0.004" }, Cui.L(0, 0, 1, 1, 1, 1), new Dictionary<string, object> { ["type"] = "NeedsCursor" });
            var bx = ui.Add(UiPop, null, Cui.Screen(624, Y, 624 + BW, Y + BH));
            Func<float, float, float, float, Dictionary<string, object>> B = (x1, y1, x2, y2) => Cui.L(x1, y1, x2, y2, BW, BH);
            const int bands = 12; for (var i = 0; i < bands; i++) { float b1 = BODY * i / bands, b2 = BODY * (i + 1) / bands + 0.5f; ui.Box(bx, GradAt((b1 + b2) / 2 / BODY), B(0, b1, BW, Mathf.Min(BODY, b2))); }
            TopGrad(ui, bx, (a, b) => B(0, a, BW, b), BODY, BH);
            ui.Text(bx, "BOX SORT", 15, B(35, 30, 640, 44), MUTED);
            ui.Text(bx, T("SETTINGS"), 40, B(35, 46, 637, 84), BRIGHT);
            var r = ui.Box(bx, ROW, B(35, 112, 637, 156));
            Func<float, float, float, float, Dictionary<string, object>> RL = (x1, y1, x2, y2) => Cui.L(x1, y1, x2, y2, 602, 44);
            ui.Text(r, T("LANGUAGE"), 16, RL(13, 0, 330, 44), TEXT);
            var pk = ui.Box(r, GREY, RL(354, 6, 594, 38));
            Arrow(ui, pk, Cui.L(0, 0, 32, 32, 240, 32), -1, "bs mylang -1");
            ui.Text(pk, LangNames[LangOf(p)], 16, Cui.L(32, 0, 208, 32, 240, 32), BRIGHT, "MiddleCenter");
            Arrow(ui, pk, Cui.L(208, 0, 240, 32, 240, 32), 1, "bs mylang 1");
            ui.Button(bx, GREY, B(504, BODY + 16, 656, BODY + 56), T("CLOSE"), 19, BRIGHT, "bs close", Img("grad_btn"));
            CuiHelper.AddUi(p, ui.Json());
        }
        private void Pop(BasePlayer p, bool opening = false)
        {
            CuiHelper.DestroyUi(p, UiPop);
            if (p == null || !settingsOpen.Contains(p.userID)) return;
            Use(p);
            if (!IsAdmin(p) || !IsVirt(p)) { PopPlayer(p, opening); return; }   // on a real box everyone gets LANGUAGE; the admin settings are /bsa
            const float BW = 672, BH = 480, LB = 396, LW = 622;
            var ui = new Cui("BS.p") { Fade = opening ? FadeIn : 0 };
            ui.Add("Overlay", UiPop, new Dictionary<string, object> { ["type"] = "UnityEngine.UI.Image", ["color"] = "0 0 0 0.004" }, Cui.L(0, 0, 1, 1, 1, 1), new Dictionary<string, object> { ["type"] = "NeedsCursor" });
            var bx = ui.Add(UiPop, null, Cui.Screen(624, 300, 624 + BW, 300 + BH));
            Func<float, float, float, float, Dictionary<string, object>> B = (x1, y1, x2, y2) => Cui.L(x1, y1, x2, y2, BW, BH);
            const int bands = 24; for (var i = 0; i < bands; i++) { float b1 = 408f * i / bands, b2 = 408f * (i + 1) / bands + 0.5f; ui.Box(bx, GradAt((b1 + b2) / 2 / 408f), B(0, b1, BW, Mathf.Min(408, b2))); }
            TopGrad(ui, bx, (a, b) => B(0, a, BW, b), 408, BH);
            ui.Text(bx, "BOX SORT", 15, B(35, 30, 640, 44), MUTED);
            ui.Text(bx, T("SETTINGS"), 40, B(35, 46, 637, 84), BRIGHT);
            // the list, in the same order as every plugin: GENERAL, APPEARANCE, its own (SORTING, BOXES), CHAT last
            float h = 26 + 3 * 46 + 8 + 26 + 3 * 46 + 8 + 26 + 2 * 46 + 8 + 26 + BoxNames.Length * 46 + 8 + 26 + 2 * 46 + ChatKeys.Length * 86;
            var vis = LB - 96; var fades = h > vis + 1; var CH = Math.Max(vis, h) + (fades ? 45 : 0);
            var sv = ui.Scroll(bx, B(35, 96, 35 + LW + 0.01f, LB), CH, AccA(.95f));
            Func<float, float, float, float, Dictionary<string, object>> S = (x1, y1, x2, y2) => Cui.L(x1, y1, x2, y2, LW, CH);
            Func<float, float, float, float, Dictionary<string, object>> RL = (x1, y1, x2, y2) => Cui.L(x1, y1, x2, y2, 602, 44);
            float y = 0;
            Action<string> head = t => { ui.Text(sv, T(t), 15, S(0, y, 602, y + 22), BRIGHT); y += 26; };
            Func<string> row = () => { var r = ui.Box(sv, ROW, S(0, y, 602, y + 44)); y += 46; return r; };
            Action<string, string, string, string> picker = (r, show, left, right) =>
            {   // ‹ value ›
                var pk = ui.Box(r, GREY, RL(354, 6, 594, 38));
                Arrow(ui, pk, Cui.L(0, 0, 32, 32, 240, 32), -1, left);
                ui.Text(pk, show, 16, Cui.L(32, 0, 208, 32, 240, 32), BRIGHT, "MiddleCenter");
                Arrow(ui, pk, Cui.L(208, 0, 240, 32, 240, 32), 1, right);
            };
            Action<string, bool, string> toggle = (r, on, cmd) => ui.Button(r, on ? Rgb(64, 64, 61) : Rgb(20, 21, 23), RL(354, 6, 594, 38), on ? "ON" : "OFF", 16, on ? BRIGHT : MUTED, cmd, null);
            Action<string, string, string> label2 = (r, a, b) => { ui.Text(r, T(a), 16, RL(13, 2, 340, 28), TEXT); ui.Text(r, b, 11, RL(13, 26, 340, 42), MUTED, "MiddleLeft", true); };
            head("GENERAL");
            var rr = row(); ui.Text(rr, T("LANGUAGE"), 16, RL(13, 0, 330, 44), TEXT); picker(rr, LangNames[LangOf(p)], "bs mylang -1", "bs mylang 1");   // the admin's own
            rr = row(); label2(rr, "DEFAULT LANGUAGE", T("For players who haven't picked one")); picker(rr, LangNames[Mathf.Clamp(config.Language, 0, 4)], "bs opt lang -1", "bs opt lang 1");
            rr = row(); label2(rr, "PLAYER SETTINGS ICON", T("Players can pick their language from it")); toggle(rr, config.PlayerSettingsIcon, "bs opt picon");   // off: players get no settings icon
            y += 8; head("APPEARANCE");
            rr = row(); ui.Text(rr, T("THEME COLOUR"), 16, RL(13, 0, 330, 44), TEXT); picker(rr, T(ThemeNames[Mathf.Clamp(config.Theme, 0, ThemeNames.Length - 1)]), "bs opt theme -1", "bs opt theme 1");
            rr = row(); ui.Text(rr, T("CUSTOM COLOUR"), 16, RL(13, 2, 230, 28), TEXT); ui.Text(rr, "e.g. #AA4735 (THEME COLOUR: CUSTOM)", 11, RL(13, 26, 230, 42), MUTED);
            { var ib = ui.Box(rr, Rgb(20, 21, 23), RL(240, 6, 594, 38), "BS.ib.colour"); ui.Input(ib, config.CustomColour ?? "", 14, InRect("colour"), "bs text colour", 7, null, "BS.in.colour"); }
            rr = row(); ui.Text(rr, T("LOGO IMAGE"), 16, RL(13, 2, 230, 28), TEXT); ui.Text(rr, "https://...  (128 × 128 PNG)", 11, RL(13, 26, 230, 42), MUTED);
            { var ib = ui.Box(rr, Rgb(20, 21, 23), RL(240, 6, 594, 38), "BS.ib.logo"); ui.Input(ib, config.Logo ?? "", 14, InRect("logo"), "bs text logo", 250, null, "BS.in.logo"); }
            y += 8; head("SORTING");
            rr = row(); ui.Text(rr, T("DEFAULT SORT"), 16, RL(13, 0, 330, 44), TEXT); picker(rr, T(Modes[config.DefaultSort]), "bs opt sort -1", "bs opt sort 1");
            rr = row(); ui.Text(rr, T("MERGE STACKS"), 16, RL(13, 0, 330, 44), TEXT); toggle(rr, config.MergeStacks, "bs opt merge");
            y += 8; head("BOXES");
            for (var i = 0; i < BoxNames.Length; i++) { bool on; config.Boxes.TryGetValue(BoxNames[i], out on); rr = row(); ui.Text(rr, BoxNames[i], 16, RL(13, 0, 330, 44), TEXT); toggle(rr, on, "bs opt box " + i); }
            y += 8; head("CHAT");
            foreach (var c in new[] { new[] { "CHAT ICON", "Steam ID (0 = Rust icon)", config.ChatIcon, "icon", "17" }, new[] { "CHAT PREFIX", "Text in front of every message", config.ChatPrefix, "prefix", "40" } })
            {   // click, type, ENTER (Rust only sends typed text on ENTER); the hint under the name
                rr = row(); ui.Text(rr, T(c[0]), 16, RL(13, 2, 230, 28), TEXT); ui.Text(rr, T(c[1]), 11, RL(13, 26, 230, 42), MUTED);
                var ib = ui.Box(rr, Rgb(20, 21, 23), RL(240, 6, 594, 38), "BS.ib." + c[3]);
                ui.Input(ib, c[2], 14, InRect(c[3]), "bs text " + c[3], int.Parse(c[4]), null, "BS.in." + c[3]);
            }
            for (var k = 0; k < ChatKeys.Length; k++)
            {   // the default message on top, your text in the box under it (ENTER saves, empty puts the default back)
                var mr = ui.Box(sv, ROW, S(0, y, 602, y + 84), "BS.mr." + k);
                var on = !MsgOff(ChatKeys[k]);
                ui.Text(mr, T(ChatKeys[k]), 14, Cui.L(13, 0, 500, 40, 602, 84), on ? TEXT : MUTED, "MiddleLeft", true, "BS.mt." + k);
                ui.Button(mr, on ? Rgb(64, 64, 61) : Rgb(20, 21, 23), Cui.L(514, 8, 594, 36, 602, 84), on ? "ON" : "OFF", 14, on ? BRIGHT : MUTED, "bs msgoff " + k, null, "BS.mo." + k);
                var mb = ui.Box(mr, Rgb(20, 21, 23), Cui.L(8, 44, 594, 76, 602, 84), "BS.ib.m" + k);
                ui.Input(mb, MsgText(ChatKeys[k]), 14, InRect("m" + k), "bs msg " + k, 250, T(ChatKeys[k]), "BS.in.m" + k);
                y += 86;
            }
            if (fades)
            {   // the list runs past the bottom: fade into the body colour at that height
                var bc = GradAt(LB / 408f).Split(' '); const int fb = 9;
                for (var i = 0; i < fb; i++) ui.Box(bx, bc[0] + " " + bc[1] + " " + bc[2] + " " + Fm((i + 1f) / fb), B(35, LB - 45 + 45f * i / fb, 637, LB - 45 + 45f * (i + 1) / fb));
            }
            ui.Button(bx, GREY, B(504, 424, 656, 464), T("CLOSE"), 19, BRIGHT, "bs close", Img("grad_btn"));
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
