using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Microsoft.Xna.Framework;
using Mono.Cecil;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using Terraria;
using Terraria.ModLoader;

namespace NineNpcs;

// No mutation of the initonly Main.maxNPCs field. Consumers are adapted at load time.
public sealed class NineNpcs : Mod {
    public const int Limit = 999;
    internal static bool Ready;
    bool expanded;

    public override void Load() {
        if (Main.maxNPCs != 200 || Main.npc?.Length != 201 || ModLoader.HasMod("CrowdedTerraria"))
            throw new InvalidOperationException("999Npcs richiede tModLoader originale, senza altri modificatori degli slot.");
        foreach (var name in new[] { "CalamityMod", "ThoriumMod" })
            if (ModLoader.TryGetMod(name, out Mod mod)) CheckVersion(name, mod.Code);
        CheckVersion("tModLoader", typeof(Main).Assembly);
        expanded = true;
        Resize(Limit);
        Install("tModLoader", typeof(Main).Assembly);
        foreach (var name in new[] { "CalamityMod", "ThoriumMod" }) {
            if (!ModLoader.TryGetMod(name, out Mod mod)) continue;
            Logger.Info($"{name} {mod.Version}");
            Install(name, mod.Code);
        }
        Network.Install(this);
        if (ModLoader.TryGetMod("CalamityMod",out var cal)) CalamitySpawns.Install(cal);
    }

    string[] CheckVersion(string name, Assembly assembly) {
        string[] lines = Encoding.UTF8.GetString(GetFileBytes(name + ".txt"))
            .Split(new[]{'\r','\n'}, StringSplitOptions.RemoveEmptyEntries);
        if (Guid.Parse(lines[0]) != assembly.ManifestModule.ModuleVersionId)
            throw new NotSupportedException($"999Npcs: versione di {name} non verificata. Richiesti tML 2026.10.3.1, Calamity 2.2.4 e Thorium 1.7.3.0 se presenti.");
        return lines;
    }

    void Install(string name, Assembly assembly) {
        var module = assembly.ManifestModule;
        int hooked = 0;
        foreach (var row in CheckVersion(name, assembly).Skip(1)) {
            var data = row.Split(' ');
            var method = module.ResolveMethod(int.Parse(data[0]));
            if (method.ContainsGenericParameters) {
                Logger.Warn("Open generic method not hooked: " + data[1]);
                continue;
            }
            try {
                MonoModHooks.Modify(method, il => {
                    var code = il.Body.Instructions;
                    foreach (string entry in data.Skip(2)) {
                        var pair = entry.Split(':');
                        int index = int.Parse(pair[0]);
                        var at = code[index];
                        if (Network.Rewrite(il, at, pair[1])) continue;
                        if (pair[1] == "field") {
                            if (at.OpCode.Code != Mono.Cecil.Cil.Code.Ldsfld || at.Operand is not FieldReference f ||
                                f.Name != "maxNPCs" || f.DeclaringType.FullName != "Terraria.Main")
                                throw new InvalidDataException(data[1] + " maxNPCs " + entry);
                            at.OpCode = OpCodes.Ldc_I4;
                            at.Operand = Limit;
                        }
                        else if (pair[1] == "200f") {
                            if (at.OpCode.Code != Mono.Cecil.Cil.Code.Ldc_R4 || at.Operand is not 200f)
                                throw new InvalidDataException(data[1] + " " + entry);
                            at.Operand = (float)Limit;
                        }
                        else {
                            int literal = int.Parse(pair[1]);
                            if (at.OpCode.Code != Mono.Cecil.Cil.Code.Ldc_I4 || at.Operand is not int value || value != literal)
                                throw new InvalidDataException($"{data[1]} {entry}: {at}");
                            at.Operand = Limit + literal - 200;
                        }
                    }
                });
                hooked++;
            }
            catch(Exception e) {
                throw new InvalidOperationException($"999Npcs: errore durante l'adattamento di {data[1]}", e);
            }
        }
        Logger.Info($"{name}: {hooked} hooks");
    }

    // tML disposes our detours immediately before Mod.Unload.
    public override void Unload() {
        Ready = false;
        Compatibility.Clear();
        if (expanded) Resize(200);
        expanded = false;
    }

    static void Resize(int size) {
        var slots = Main.npc;
        int old = slots.Length;
        Array.Resize(ref slots, size + 1);
        for(int i = Math.Min(old - 1, size); i <= size; i++)
            slots[i] = new NPC { whoAmI = i };
        Main.npc = slots;
        Array.Resize(ref NPC.lazyNPCOwnedProjectileSearchArray, size);
        foreach (var player in Main.player)
            if (player != null) Array.Resize(ref player.meleeNPCHitCooldown, size);
        foreach (var shot in Main.projectile)
            if (shot != null) Array.Resize(ref shot.localNPCImmunity, size);
        foreach (var row in Enumerable.Range(0, Projectile.perIDStaticNPCImmunity.Length))
            Array.Resize(ref Projectile.perIDStaticNPCImmunity[row], size);
        if (size == 200) return;
        foreach (var mod in ModLoader.Mods)
            foreach (var template in mod.GetContent<ModProjectile>())
                if (template.Projectile != null) Array.Resize(ref template.Projectile.localNPCImmunity, size);
    }

    public override void HandlePacket(BinaryReader reader, int whoAmI) {
        if (Main.netMode != Terraria.ID.NetmodeID.MultiplayerClient || reader.ReadByte()!=1) return;
        int slot=Network.ReadKey(reader);
        if (slot>=256 && slot<Limit && Main.npc[slot].active)
            Main.npc[slot].BigMimicSpawnSmoke();
    }

    public override void PostSetupContent() {
        // All packages are open now, even when a mod loads after NineNpcs.
        Compatibility.Install(this);
        Check();
        Ready = true;
    }

    public override object Call(params object[] args) {
        if (args is ["GetNpcLimit"]) return Limit;
        if (args is ["GetNpcChainSize", int type]) return ModContent.GetInstance<WormSpawns>().Size(type);
        if (args is ["IsValidNpcSlot", int slot]) return (uint)slot < Limit;
        return base.Call(args);
    }

    internal static void Check() {
        if (Main.npc.Length != Limit + 1 || Main.npc.Any(n => n == null) || Main.npc[Limit].active ||
            new Player().meleeNPCHitCooldown.Length < Limit || new Projectile().localNPCImmunity.Length < Limit ||
            NPC.lazyNPCOwnedProjectileSearchArray.Length < Limit ||
            Projectile.perIDStaticNPCImmunity.Any(row => row == null || row.Length < Limit))
            throw new InvalidOperationException("999Npcs: capacità degli array incoerente.");
    }
}

public sealed class SlotSystem : ModSystem {
    public override void OnWorldLoad() => NineNpcs.Check();

    public override void NetSend(BinaryWriter writer) => Compatibility.Write(writer);
    public override void NetReceive(BinaryReader reader) {
        if (Compatibility.Matches(reader)) return;
        const string reason = "999Npcs: capacità o adattamenti diversi dal server. Controlla le versioni delle mod.";
        Mod.Logger.Error(reason);
        Main.statusText = reason;
        Netplay.Disconnect = true;
    }

    public override void PostSetupRecipes() {
        // Only tML's explicit server-side mod test. Never runs on a live server or world.
        if (Main.dedServ && Environment.GetEnvironmentVariable("NINENPCS_CI") == "1"
            && Environment.GetCommandLineArgs().Contains("-testservermodloading")) {
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);
            NetSend(writer);
            var data = stream.ToArray();
            bool Accepted() => Compatibility.Matches(new BinaryReader(new MemoryStream(data)));
            if (data.Length != 35 || !Accepted()) throw new InvalidDataException("Impronta di rete");
            for (int length=0; length<data.Length; length++)
                if (Compatibility.Matches(new BinaryReader(new MemoryStream(data,0,length))))
                    throw new InvalidDataException("Impronta di rete troncata accettata");
            foreach (int i in new[] {0, 1, 34}) {
                data[i] ^= 1;
                if (Accepted()) throw new InvalidDataException("Impronta di rete incompatibile accettata");
                data[i] ^= 1;
            }
            Mod.Logger.Info("Network configuration checks OK");
            SelfTest.Run(Mod);
        }
    }
}

public sealed class Census : ModCommand {
    public override string Command => "npc999";
    // Chat makes the command run client-side in multiplayer too, where the
    // config UI exists; World|Console keeps single player and the server console.
    public override CommandType Type => CommandType.World | CommandType.Console | CommandType.Chat;
    public override string Description => "Conta gli NPC. /npc999 info apre Info mondo. /npc999 compat mostra gli adattamenti locali.";
    public override void Action(CommandCaller caller, string input, string[] args) {
        if (args.Length > 0 && args[0].Equals("compat", StringComparison.OrdinalIgnoreCase)) {
            caller.Reply("999Npcs · 999 slot · analisi locale delle mod");
            foreach (var row in Compatibility.Report) caller.Reply(row);
            caller.Reply("Il conteggio indica i casi rilevati. La compatibilità completa richiede prove in partita.");
            return;
        }
        if (args.Length > 0 && (args[0].Equals("info", StringComparison.OrdinalIgnoreCase) || args[0].Equals("menu", StringComparison.OrdinalIgnoreCase))) {
            OpenInfo(caller);
            return;
        }
        int count = 0, bosses = 0;
        foreach (NPC n in Main.ActiveNPCs) {
            count++;
            if (n.boss) bosses++;
        }
        caller.Reply($"999Npcs · {count} / {NineNpcs.Limit} NPC · {bosses} boss");
    }

    static void OpenInfo(CommandCaller caller) {
        // The config UI needs the game interface: a dedicated server has none.
        if (Main.dedServ) {
            caller.Reply("Info mondo: il menu richiede l'interfaccia di gioco, non un server dedicato.", Color.Orange);
            return;
        }
        if (WorldInfoConfig.Instance is null) {
            caller.Reply("999Npcs: config del menu non disponibile.", Color.Red);
            return;
        }
        caller.Reply("999Npcs: apro Info mondo...");
        WorldInfoConfig.Instance.Open();
    }
}
