using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.GameContent.UI.Elements;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.Config;
using Terraria.ModLoader.Config.UI;
using Terraria.UI;
using Terraria.UI.Chat;

namespace NineNpcs;

// "Info mondo" page. Defining a ModConfig makes tModLoader show the Config button
// for this mod in "Gestisci mod" and in the Mod Configuration list. The page also
// opens in game through "/npc999 info", where the world data is live: the config
// menu itself is only reachable from the main menu, without a world.
// The config stores nothing; WorldInfoElement draws the current world every frame.
public sealed class WorldInfoConfig : ModConfig {
    // Assigned by tModLoader (ConfigManager.Add) and cleared when the mod unloads.
    public static WorldInfoConfig Instance;

    public override ConfigScope Mode => ConfigScope.ClientSide;

    public override LocalizedText DisplayName =>
        Language.GetOrRegister("Mods.NineNpcs.Configs.WorldInfo.DisplayName", () => "Info mondo");

    // Host member only: the custom element draws the whole page and ignores the value.
    [CustomModConfigItem(typeof(WorldInfoElement))]
    public string Info { get; set; } = "";
}

public sealed class WorldInfoElement : ConfigElement {
    const float Edge = 10f;
    const float RowHeight = 18f;
    const float TitleHeight = 26f;
    const float Gap = 6f;
    const float RowScale = 0.85f;
    const float TopOffset = 34f;   // space reserved for the base label
    const float BottomMargin = 16f;
    const int NameLimit = 26;

    static readonly string[] ModColors = { "7fd4ff", "ffb86c", "ff7ab2", "a6e3a1", "cba6f7", "f9e2af" };

    public WorldInfoElement() {
        Height.Set(200f, 0f);
    }

    public override void OnBind() {
        base.OnBind();
        TextDisplayFunction = () => "Info mondo 999Npcs";
        SyncHeight();
    }

    public override void Update(GameTime gameTime) {
        base.Update(gameTime);
        SyncHeight();
    }

    // The page captures the element height when it binds, but NPCs spawn and
    // despawn while it stays open, so the height follows the live census. The
    // container is resized too: the config list lays items out by container height.
    void SyncHeight() {
        // No world: 3 hint lines, gap, mod state line, "Adattamenti:" and up to
        // three adaptation lines (tModLoader + Calamity + Thorium).
        float desired = TopOffset + 8f * RowHeight + Gap + BottomMargin;
        if (HasWorld()) {
            int total = 0;
            var mods = new HashSet<string>(StringComparer.Ordinal);
            NPC[] slots = Main.npc;
            for (int i = 0; i < slots.Length && i < NineNpcs.Limit; i++)
                if (slots[i] is not null && slots[i].active) {
                    total++;
                    mods.Add(SourceMod(slots[i]));
                }
            // Mondo title+5 rows, NPC title+3 rows, Elenco title+hint, census rows.
            desired = TopOffset + TitleHeight + 5f * RowHeight + Gap
                + TitleHeight + 3f * RowHeight + Gap
                + TitleHeight + RowHeight
                + (total + mods.Count) * RowHeight + BottomMargin;
        }
        if (Math.Abs(Height.Pixels - desired) < 0.5f)
            return;
        Height.Pixels = desired;
        if (Parent is not null)
            Parent.Height.Pixels = desired;
    }

    static bool HasWorld() => !Main.gameMenu && Main.npc is not null;

    protected override void DrawSelf(SpriteBatch spriteBatch) {
        // Base draws the settings-panel background and the TextDisplayFunction label.
        base.DrawSelf(spriteBatch);
        CalculatedStyle area = GetDimensions();
        var font = FontAssets.ItemStack.Value;
        float x = area.X + Edge;
        float y = area.Y + TopOffset;
        if (!HasWorld()) {
            DrawNoWorld(spriteBatch, font, x, ref y);
            return;
        }

        DrawTitle(spriteBatch, font, x, ref y, "Mondo");
        DrawLine(spriteBatch, font, x, ref y, "Nome:", Clip(Main.worldName, 48));
        DrawLine(spriteBatch, font, x, ref y, "Dimensione:", $"{Main.maxTilesX} × {Main.maxTilesY}");
        DrawLine(spriteBatch, font, x, ref y, "Difficoltà:", Difficulty());
        string seed = "n/d";
        if (Main.ActiveWorldFileData is { HasValidSeed: true } world)
            seed = Clip(world.SeedText, 40);
        DrawLine(spriteBatch, font, x, ref y, "Seed:", seed);
        DrawLine(spriteBatch, font, x, ref y, "Ora:", Clock());
        y += Gap;

        DrawTitle(spriteBatch, font, x, ref y, "NPC");
        NPC[] slots = Main.npc;
        var active = new List<NPC>();
        var byMod = new Dictionary<string, int>(StringComparer.Ordinal);
        int town = 0, bosses = 0;
        for (int i = 0; i < slots.Length && i < NineNpcs.Limit; i++) {
            NPC n = slots[i];
            if (n is null || !n.active)
                continue;
            active.Add(n);
            if (n.townNPC) town++;
            if (n.boss) bosses++;
            string mod = SourceMod(n);
            byMod[mod] = byMod.GetValueOrDefault(mod) + 1;
        }
        DrawLine(spriteBatch, font, x, ref y, "Attivi:", $"{active.Count} / {NineNpcs.Limit}");
        DrawLine(spriteBatch, font, x, ref y, "Cittadini:", $"{town}   Boss: {bosses}");
        DrawLine(spriteBatch, font, x, ref y, "Provenienza:", "");
        foreach (KeyValuePair<string, int> entry in byMod.OrderByDescending(e => e.Value).ThenBy(e => e.Key, StringComparer.OrdinalIgnoreCase)) {
            string text = $"[c/{ModColor(entry.Key)}:{entry.Key}]  [c/ffffff:{entry.Value}]";
            DrawText(spriteBatch, font, x + 24f, y, text);
            y += RowHeight;
        }
        y += Gap;

        DrawTitle(spriteBatch, font, x, ref y, "Elenco NPC");
        DrawText(spriteBatch, font, x + 8f, y, "[c/9a9a9a:Slot, nome e mod di provenienza (rotellina per scorrere).]");
        y += RowHeight;
        float listY = y;
        Rectangle? view = Viewport();
        int row = 0;
        foreach (NPC n in active) {
            float rowY = listY + row * RowHeight;
            row++;
            // Cull rows outside the scrollable viewport: the census can reach 999.
            if (view is null || rowY + RowHeight >= view.Value.Y && rowY <= view.Value.Bottom)
                DrawRow(spriteBatch, font, x, rowY, n);
        }
    }

    void DrawNoWorld(SpriteBatch spriteBatch, DynamicSpriteFont font, float x, ref float y) {
        DrawLine(spriteBatch, font, x, ref y, "", "Nessun mondo attivo in questo momento.");
        DrawLine(spriteBatch, font, x, ref y, "", "Entra in un mondo e digita /npc999 info per i dati live.");
        DrawLine(spriteBatch, font, x, ref y, "", "Il pulsante Config in Gestisci mod apre questa pagina.");
        y += Gap;
        Mod mod = WorldInfoConfig.Instance?.Mod ?? ModLoader.GetMod("NineNpcs");
        DrawLine(spriteBatch, font, x, ref y, "999Npcs:", $"{mod?.Version} · {NineNpcs.Limit} slot · stato: {(NineNpcs.Ready ? "attiva" : "in caricamento")}");
        DrawLine(spriteBatch, font, x, ref y, "Adattamenti:", "");
        DrawText(spriteBatch, font, x + 24f, y, "[c/ffffff:tModLoader]");
        y += RowHeight;
        foreach (string name in new[] { "CalamityMod", "ThoriumMod" })
            if (ModLoader.TryGetMod(name, out Mod loaded)) {
                DrawText(spriteBatch, font, x + 24f, y, $"[c/ffffff:{loaded.Name} {loaded.Version}]");
                y += RowHeight;
            }
    }

    void DrawRow(SpriteBatch spriteBatch, DynamicSpriteFont font, float x, float y, NPC n) {
        string name = Clip(n.TypeName, NameLimit);
        string mod = SourceMod(n);
        DrawText(spriteBatch, font, x, y, $"[c/9a9a9a:#{n.whoAmI:D3}]  [c/ffffff:{name}]");
        string markers = "";
        if (n.boss) markers += " [c/ff6b6b:· boss]";
        if (n.townNPC) markers += " [c/69db7c:· cittadino]";
        float tailX = x + 42f + font.MeasureString(name).X * RowScale + 12f;
        DrawText(spriteBatch, font, tailX, y, $"[c/{ModColor(mod)}:{mod}]{markers}");
    }

    static void DrawTitle(SpriteBatch spriteBatch, DynamicSpriteFont font, float x, ref float y, string text) {
        ChatManager.DrawColorCodedStringWithShadow(spriteBatch, font, $"[c/8fb4ff:{text}]", new Vector2(x, y), Color.White, 0f, Vector2.Zero, Vector2.One);
        y += TitleHeight;
    }

    static void DrawLine(SpriteBatch spriteBatch, DynamicSpriteFont font, float x, ref float y, string label, string value) {
        string text = label.Length == 0
            ? $"[c/ffffff:{value}]"
            : $"[c/9a9a9a:{label}]  [c/ffffff:{value}]";
        DrawText(spriteBatch, font, x + 8f, y, text);
        y += RowHeight;
    }

    static void DrawText(SpriteBatch spriteBatch, DynamicSpriteFont font, float x, float y, string text) {
        ChatManager.DrawColorCodedStringWithShadow(spriteBatch, font, text, new Vector2(x, y), Color.White, 0f, Vector2.Zero, new Vector2(RowScale));
    }

    static string SourceMod(NPC n) {
        Mod mod = n.ModNPC?.Mod ?? ModContent.GetModNPC(n.type)?.Mod;
        // DisplayNameClean: chat tags removed, stable for layout and colors.
        return mod?.DisplayNameClean ?? "vanilla";
    }

    static string ModColor(string mod) =>
        mod.Equals("vanilla", StringComparison.OrdinalIgnoreCase)
            ? "9a9a9a"
            : ModColors[(uint)mod.GetHashCode() % (uint)ModColors.Length];

    static string Difficulty() {
        var mode = Main.GameModeInfo;
        if (mode.IsJourneyMode) return "Journey";
        if (mode.IsMasterMode) return "Master";
        if (mode.IsExpertMode) return "Expert";
        return "Classica";
    }

    static string Clock() {
        int minutes = (int)((Main.time % 54000.0) * 1440.0 / 54000.0);
        int total = 4 * 60 + 30 + minutes;
        string text = $"{total / 60 % 24:D2}:{total % 60:D2} · {(Main.dayTime ? "Giorno" : "Notte")}";
        if (Main.bloodMoon) text += " · Luna di sangue";
        if (Main.eclipse) text += " · Eclissi";
        if (Main.raining) text += " · Piove";
        return Clip(text, 56);
    }

    // Rows are positioned in accumulated UI coordinates; the nearest scrollable
    // list gives the visible window. Null only if the element is used outside one.
    Rectangle? Viewport() {
        for (UIElement ancestor = this; ancestor is not null; ancestor = ancestor.Parent)
            if (ancestor is UIList list)
                return list.GetInnerDimensions().ToRectangle();
        return null;
    }

    static string Clip(string text, int max) {
        if (string.IsNullOrEmpty(text))
            return "";
        return text.Length <= max ? text : text.Substring(0, max - 1) + "...";
    }
}