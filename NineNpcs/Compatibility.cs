using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Terraria;
using Terraria.ModLoader;

namespace NineNpcs;

// No disk changes. Only assemblies belonging to the currently loaded mods are scanned.
internal static class Compatibility {
    internal static readonly List<string> Report = new();
    static byte[] signature = Array.Empty<byte>();
    const byte Protocol = 1;

    internal static void Clear() {
        Report.Clear();
        signature = Array.Empty<byte>();
    }

    internal static void Install(Mod owner) {
        Clear();
        // Include both compiled modules, even when two builds share the same
        // display version. Keep line endings and numeric signs culture-neutral.
        var shared = new StringBuilder().Append(typeof(Main).Module.ModuleVersionId).Append('\n')
            .Append(owner.Code.ManifestModule.ModuleVersionId).Append('\n');
        foreach (Mod mod in ModLoader.Mods.OrderBy(m => m.Name,StringComparer.Ordinal)) {
            if (mod == owner || mod.Name == "ModLoader" || mod.Code == typeof(Main).Assembly) continue;
            bool both = mod.Side == ModSide.Both;
            if (both) shared.Append(mod.Name).Append('/').Append(mod.Code.ManifestModule.ModuleVersionId).Append('|');
            if (mod.Name is "CalamityMod" or "ThoriumMod") {
                Report.Add(mod.Name + " · adattamento dedicato");
                continue;
            }
            int matched = 0, review = 0;
            bool modifying = false;
            try {
                using var input = new MemoryStream(mod.GetFileBytes(mod.Name + ".dll"), false);
                using var module = ModuleDefinition.ReadModule(input);
                if (module.Mvid != mod.Code.ManifestModule.ModuleVersionId)
                    throw new InvalidDataException("La DLL in esecuzione differisce dal pacchetto");
                foreach (var method in module.GetTypes().SelectMany(t => t.Methods)) {
                    if (!method.HasBody) continue;
                    List<NpcPatterns.Site> sites;
                    MethodBase target;
                    int token = method.MetadataToken.ToInt32();
                    try {
                        sites = NpcPatterns.Find(method.Body, out int uncertain);
                        review += uncertain;
                        if (uncertain>0) owner.Logger.Debug($"Da verificare {mod.Name} {method.FullName} ({uncertain})");
                        if (sites.Count == 0) continue;
                        if (method.IsConstructor || method.HasGenericParameters || method.DeclaringType.HasGenericParameters) {
                            review += sites.Count;
                            continue;
                        }
                        target = mod.Code.ManifestModule.ResolveMethod(token);
                    }
                    catch (Exception ex) when (ex is ArgumentException or BadImageFormatException or
                        TypeLoadException or FileNotFoundException or MissingMemberException or NotSupportedException) {
                        owner.Logger.Warn($"Analisi saltata {mod.Name} {method.Name} ({ex.GetType().Name})");
                        review++;
                        continue;
                    }
                    modifying = true;
                    bool applied = !target.ContainsGenericParameters && Patch(target, method, sites);
                    modifying = false;
                    if (!applied) {
                        review += sites.Count;
                        owner.Logger.Debug($"Adattamento saltato {mod.Name} {method.FullName}");
                        continue;
                    }
                    matched += sites.Count;
                    owner.Logger.Debug($"Auto {mod.Name} {method.FullName} " + string.Join(", ",sites));
                    if (both) {
                        shared.Append(token.ToString(CultureInfo.InvariantCulture)).Append(':');
                        foreach (var site in sites)
                            shared.Append(CultureInfo.InvariantCulture, $"{site.Index}/{site.Kind}/{site.Delta},");
                    }
                }
            }
            catch (Exception ex) when (!modifying) {
                owner.Logger.Warn($"Analisi incompleta per {mod.Name} ({ex.GetType().Name}) {ex.Message}");
                review++;
            }
            string row = $"{mod.Name} · {matched} adattamenti automatici · {review} da verificare";
            Report.Add(row);
            owner.Logger.Info(row);
        }
        signature = SHA256.HashData(Encoding.UTF8.GetBytes(shared.ToString()));
    }

    // Compare the freshly recognized sites after accounting for padding, without
    // relaxing opcode, bound or branch checks. Store no references to Cecil modules.
    static (NpcPatterns.Site, Code)[] Positions(Mono.Cecil.Cil.MethodBody body, List<NpcPatterns.Site> sites) {
        int cursor=0, padding=0;
        var result=new (NpcPatterns.Site, Code)[sites.Count];
        for (int k=0; k<sites.Count; k++) {
            var site=sites[k];
            while (cursor<site.Index)
                if (body.Instructions[cursor++].OpCode.Code==Code.Nop) padding++;
            result[k]=(site with { Index=site.Index-padding },body.Instructions[site.Index].OpCode.Code);
        }
        return result;
    }

    static bool Patch(MethodBase method, MethodDefinition original, List<NpcPatterns.Site> sites) {
        var expected = Positions(original.Body, sites);
        bool installed = false;
        bool rejected = false;
        MonoModHooks.Modify(method, il => {
            if (rejected) return;
            var current = NpcPatterns.Find(il.Body, out _);
            if (!expected.SequenceEqual(Positions(il.Body,current))) {
                if (installed) throw new InvalidOperationException("999Npcs: conflitto di modifiche in " + method);
                // A later hook rebuild must not activate a patch absent from the shared signature.
                rejected = true;
                return;
            }
            foreach (var site in current) {
                var instruction = il.Body.Instructions[site.Index];
                if (Network.Rewrite(il, instruction, site.Kind)) continue;
                instruction.OpCode = OpCodes.Ldc_I4;
                instruction.Operand = NineNpcs.Limit + site.Delta;
            }
            installed = true;
        });
        return installed;
    }

    internal static void Write(BinaryWriter writer) {
        writer.Write(Protocol);
        writer.Write((ushort)NineNpcs.Limit);
        writer.Write(signature);
    }

    internal static bool Matches(BinaryReader reader) {
        byte[] data = reader.ReadBytes(35);
        return data.Length == 35 && data[0] == Protocol &&
            BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(1)) == NineNpcs.Limit &&
            data.AsSpan(3).SequenceEqual(signature);
    }
}
