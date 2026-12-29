using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using Mono.Cecil;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Localization;

namespace NineNpcs;

// All endpoints have this mod (ModSide.Both). Dedicated player fields stay bytes.
internal static class Network {
    const int Cap = NineNpcs.Limit;
    static readonly ConditionalWeakTable<object, List<int>> attacks = new();
    sealed class Parent { public int Slot = Cap; }
    static readonly ConditionalWeakTable<object, Parent> parents = new();

    public static bool HasNPC(NPC n) => n.target >= 300 && n.target < 300 + Cap;
    public static int Translate(NPC n) => HasNPC(n) ? n.target - 300 : n.target;

    public static void WriteKey(BinaryWriter w, int index) {
        if ((uint)index > Cap) throw new InvalidDataException("Invalid NPC key " + index);
        w.Write((ushort)index);
    }

    public static int ReadKey(BinaryReader r) {
        int value = r.ReadUInt16();
        return value <= Cap ? value : throw new InvalidDataException("Invalid NPC key " + value);
    }

    // A null NPC reference, a list length and a mandatory array index have
    // different upper bounds. Never hand a nullable key to Main.npc[...].
    internal static bool TryReadSlot(BinaryReader r, out int slot) => (slot = r.ReadUInt16()) < Cap;
    public static int ReadSlot(BinaryReader r) => TryReadSlot(r, out int slot)
        ? slot : throw new InvalidDataException("Invalid NPC slot " + slot);

    public static void WriteNpc(BinaryWriter w, NPC n) => WriteKey(w, n?.whoAmI ?? Cap);
    public static NPC ReadNpc(BinaryReader r, bool nullOnInactive) {
        int slot = ReadKey(r);
        if (slot == Cap) return null;
        NPC n = Main.npc[slot];
        return nullOnInactive && !n.active ? null : n;
    }

    public static int[] ReadIllusion(BinaryReader r, int originalCount) {
        return new[] { ReadSlot(r), (int)r.ReadByte() };
    }

    // The original fields remain intact. Each live mod instance owns its extended indices.
    public static int GetParent(object obj) => parents.TryGetValue(obj, out var p) ? p.Slot : Cap;
    public static void SetParent(object obj, int index) => parents.GetOrCreateValue(obj).Slot = index;
    public static List<int> AttackList(object obj) => attacks.GetOrCreateValue(obj);
    public static void SendAttacks(BinaryWriter writer, object obj) {
        var list = AttackList(obj);
        WriteKey(writer, list.Count);
        foreach (int slot in list) WriteKey(writer, slot);
    }
    public static void ReceiveAttacks(BinaryReader reader, object obj) {
        var list = AttackList(obj);
        int count = ReadKey(reader);
        var incoming = new int[count];
        for (int i=0; i<count; i++) incoming[i] = ReadSlot(reader);
        list.Clear();
        list.AddRange(incoming);
    }

    static void Call(ILContext il, Instruction site, string method) {
        site.OpCode = OpCodes.Call;
        site.Operand = il.Method.Module.ImportReference(typeof(Network).GetMethod(method)!);
    }
    static void Nop(Instruction site) {
        site.OpCode = OpCodes.Nop;
        site.Operand = null;
    }
    static void Need(bool condition, ILContext il) {
        if (!condition) throw new InvalidDataException("Unexpected IL: " + il.Method.Name);
    }
    static void Writer(ILContext il, Instruction write) {
        Need(write.Operand is MethodReference { Name: "Write" } m && m.Parameters[0].ParameterType.FullName=="System.Byte",il);
        Call(il,write,nameof(WriteKey));
    }
    static void Reader(ILContext il, Instruction read, int local=-1, bool required=false) {
        Need(read.Operand is MethodReference { Name:"ReadByte", DeclaringType.FullName:"System.IO.BinaryReader" },il);
        if (local>=0) {
            Need(il.Body.Variables[local].VariableType.MetadataType == MetadataType.Byte,il);
            il.Body.Variables[local].VariableType=il.Method.Module.TypeSystem.Int32;
        }
        Call(il,read,required ? nameof(ReadSlot) : nameof(ReadKey));
    }

    internal static bool Rewrite(ILContext il, Instruction site, string key) {
        switch (key) {
            case "get_HasNPCTarget": case "get_TranslatedTargetIndex":
                Need(site.Operand is MethodReference { DeclaringType.FullName:"Terraria.NPC" } getter && getter.Name == key, il);
                Call(il,site,key=="get_HasNPCTarget" ? nameof(HasNPC) : nameof(Translate)); return true;
            case "ReadNpc": case "WriteNpc":
                Need(site.Operand is MethodReference { DeclaringType.FullName:"CalamityMod.CalamityUtils" } helper &&
                    (key=="ReadNpc" ? helper.Name=="ReadNPC" : helper.Name=="WriteWhoAmI" && helper.Parameters[^1].ParameterType.FullName=="Terraria.NPC"), il);
                Call(il,site,key); return true;
            case "thorParent": {
                Need(site.Operand is FieldReference { Name:"spawnedWhoAmI" },il);
                if (site.OpCode.Code==Code.Stfld) {
                    if (site.Previous.OpCode.Code==Code.Conv_U1) Nop(site.Previous);
                    else Reader(il,site.Previous);
                    Call(il,site,nameof(SetParent));
                }
                else {
                    if (site.Next.Operand is MethodReference {Name:"Write"}) Writer(il,site.Next);
                    if (site.Next.Operand is 255) site.Next.Operand=Cap;
                    Call(il,site,nameof(GetParent));
                }
                return true;
            }
            case "brain": {
                Need(site.Operand is FieldReference { Name:"AttackList" },il);
                var code = il.Body.Instructions;
                if (il.Method.Name.Contains("SendExtraAI") || il.Method.Name.Contains("ReceiveExtraAI")) {
                    if (site.OpCode.Code==Code.Stfld || site.Next.Operand is MethodReference {Name:"ToArray"}) {
                        bool receive = site.OpCode.Code==Code.Stfld;
                        int pos=code.Count-(receive?10:12);
                        Need(code[pos].OpCode.Code==Code.Ldarg_2 && code[^1].OpCode.Code==Code.Ret,il);
                        code[pos+1].OpCode=OpCodes.Ldarg_0;
                        code[pos+1].Operand=null;
                        Call(il,code[pos+2],receive?nameof(ReceiveAttacks):nameof(SendAttacks));
                        for(int k=pos+3;k<code.Count-1;k++) Nop(code[k]);
                    }
                    return true;
                }
                Call(il,site,nameof(AttackList));
                var current = site.Next;
                for (int k=0; k<10 && current!=null; k++, current=current.Next) {
                    if (current.OpCode.Code==Code.Conv_U1) Nop(current);
                    if (current.Operand is MethodReference mr && mr.DeclaringType.FullName=="System.Collections.Generic.List`1<System.Byte>") {
                        Need(mr.Name is "Clear" or "Add" or "Remove" or "Contains" or "RemoveAt" or "get_Item" or "get_Count",il);
                        current.Operand=il.Method.Module.ImportReference(typeof(List<int>).GetMethod(mr.Name)!);
                        return true;
                    }
                }
                throw new InvalidDataException("AttackList call not recognized");
            }
        }
        return false;
    }

    internal static void Install(Mod owner) {
        if (ModLoader.TryGetMod("CalamityMod", out var c)) {
            var module=c.Code.ManifestModule;
            // Direct entry points in addition to the pre-JITed callers of the short helpers.
            MonoModHooks.Modify(module.ResolveMethod(0x060002e3), il => {
                var code=il.Body.Instructions;
                Need(code[6].OpCode.Code==Code.Conv_U1,il);
                Nop(code[6]);
                il.Body.Variables[0].VariableType=il.Method.Module.TypeSystem.Int32;
                Writer(il,code[10]);
            });
            // Calamity already stores this value in an Int32 local.
            MonoModHooks.Modify(module.ResolveMethod(0x060002e8), il => Reader(il,il.Body.Instructions[1]));
            MonoModHooks.Modify(module.ResolveMethod(0x06002e43), il => {
                var code=il.Body.Instructions;
                Need(code[7].OpCode.Code==Code.Conv_U1,il);
                Nop(code[7]);
                Writer(il,code[8]);
            });
            MonoModHooks.Modify(module.ResolveMethod(0x06002e44), il => {
                var code=il.Body.Instructions;
                Need(code[2].Operand is MethodReference {Name:"ReadBytes"} && code[7].OpCode.Code==Code.Ldelem_U1 && code[13].OpCode.Code==Code.Ldelem_U1,il);
                Call(il,code[2],nameof(ReadIllusion));
                il.Body.Variables[0].VariableType = new ArrayType(il.Method.Module.TypeSystem.Int32);
                code[7].OpCode=code[13].OpCode=OpCodes.Ldelem_I4;
            });
        }
        if (ModLoader.TryGetMod("ThoriumMod",out var t)) {
            var module=t.Code.ManifestModule;
            // Sender and receiver positions are pinned to Thorium 1.7.3.0's MVID.
            foreach (var (token, pos) in new[]{ (0x06007e37,30), (0x06004a6a,25), (0x06001f9f,43),
                                                  (0x0600011c,3), (0x0600016a,8) }) {
                MonoModHooks.Modify(module.ResolveMethod(token), il => {
                    var site=il.Body.Instructions[pos];
                    Need(site.OpCode.Code==Code.Conv_U1 && site.Previous.Operand is FieldReference {Name:"whoAmI"},il);
                    Nop(site);
                    Writer(il,site.Next);
                });
            }
            // NPCAIFromPacket checks the bound after reading all AI fields.
            // Preserve its normal false return for a missing NPC.
            MonoModHooks.Modify(module.ResolveMethod(0x0600011b), il => Reader(il,il.Body.Instructions[1],0));
            foreach (var (token,pos,local) in new[]{ (0x06000176,6,-1), (0x0600017c,4,1), (0x0600017b,10,3), (0x06000169,1,0) })
                MonoModHooks.Modify(module.ResolveMethod(token), il => Reader(il,il.Body.Instructions[pos],local,required:true));
        }
    }
}

public sealed class MimicSync : ModSystem {
    // These messages begin with a mandatory 16-bit NPC slot on this build.
    // This excludes NPC *types*, optional targets, and mixed entity messages.
    static bool RequiresSlot(int type) => type is MessageID.SyncNPC or MessageID.DamageNPC
        or MessageID.AddNPCBuff or MessageID.NPCBuffs or MessageID.UniqueTownNPCInfoSyncRequest
        or MessageID.BugCatching or MessageID.SyncExtraValue or MessageID.TeleportNPCThroughPortal
        or MessageID.RequestNPCBuffRemoval;

    public override bool HijackGetData(ref byte messageType, ref BinaryReader reader, int playerNumber) {
        if (!RequiresSlot(messageType)) return false;
        var stream = reader.BaseStream;
        long start = stream.Position;
        try {
            return stream.Length - start < sizeof(ushort) || !Network.TryReadSlot(reader, out _);
        }
        finally { stream.Position = start; }
    }

    public override bool HijackSendData(int whoAmI, int msgType, int remoteClient, int ignoreClient, NetworkText text, int number, float number2, float number3, float number4, int number5, int number6, int number7) {
        // Some callers unconditionally send SyncNPC with NewNPC's return
        // value even when allocation failed. Never serialize the sentinel.
        if (RequiresSlot(msgType)) return (uint)number >= NineNpcs.Limit;
        // Vanilla packet 51 carries an 8-bit entity number. Only subtype 4 uses an NPC.
        if (Main.netMode != NetmodeID.Server || msgType != MessageID.MiscDataSync || number2 != 4f || (uint)number < 256) return false;
        if ((uint)number < NineNpcs.Limit) {
            var packet=Mod.GetPacket();
            packet.Write((byte)1);
            Network.WriteKey(packet,number);
            packet.Send(remoteClient,ignoreClient);
        }
        return true;
    }
}
