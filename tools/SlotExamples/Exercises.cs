using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Mono.Cecil.Cil;
using System.Runtime.CompilerServices;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace SlotExamples;

// A separate test mod. No reference to NineNpcs and no special case for it in the scanner.
public sealed class Exercises : ModSystem {
    public override void Load() {
        // A pre-existing hook adds padding outside the loop. It must remain valid.
        var target = typeof(Exercises).GetMethod(nameof(Reverse), BindingFlags.Static | BindingFlags.NonPublic);
        MonoModHooks.Modify(target, il => il.Body.Instructions.Insert(0, Instruction.Create(OpCodes.Nop)));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static int Reverse() {
        int count=0;
        for (int i=199; i>=0; i--) if (Main.npc[i].active) count++;
        return count;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static int ReverseByField() {
        int count=0;
        for (int i=Main.maxNPCs-1; i>=0; --i) if (Main.npc[i].active) count++;
        return count;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static int Inclusive() {
        int count=0;
        for (int i=0; i<=199; ++i) if (Main.npc[i].active) count++;
        for (int i=0; i<=Main.maxNPCs-1; ++i) if (Main.npc[i].active) count++;
        return count;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static int ReverseMixed(bool[] other) {
        int count=0;
        for (int i=199; i>=0; i--) if (Main.npc[i].active && other[i]) count++;
        return count;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static int ProjectileCount() {
        int count=0;
        for (int i=0; i<Main.maxNPCs; i++) if (Main.projectile[i]!=null) count++;
        return count;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static int Target(NPC n) => n.HasNPCTarget ? n.TranslatedTargetIndex : -1;

    [MethodImpl(MethodImplOptions.NoInlining)]
    static bool ShortIndex(short slot) {
        if (slot<0 || slot>=Main.maxNPCs) return false;
        return Main.npc[slot].active;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static bool UnsignedShortIndex(ushort slot) {
        if (slot>=200) return false;
        return Main.npc[slot].active;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static bool InclusiveIndex(int slot) {
        if ((uint)slot>199u) return false;
        return Main.npc[slot].active;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static bool InclusiveField(int slot) {
        if (slot<0 || slot>Main.maxNPCs-1) return false;
        return Main.npc[slot].active;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static bool BytePacket(BinaryReader reader) {
        int slot=reader.ReadByte();
        if ((uint)slot>=200u) return false;
        return Main.npc[slot].active;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static bool GuardedMask(int slot, bool[] mask) {
        if ((uint)slot>=200u) return false;
        return Main.npc[slot].active && mask[slot];
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static int CountUnsignedWithMask(bool[] mask) {
        int count=0;
        for (int i=0; (uint)i<200u; i++) if (Main.npc[i].active && mask[i]) count++;
        return count;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static int CountByNpcId(bool[] mask) {
        int count=0;
        for (int i=0; i<200; i++) {
            NPC n=Main.npc[i];
            if (n.active && mask[n.whoAmI]) count++;
        }
        return count;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static int CopyActive(NPC[] output) {
        int count=0;
        for (int i=0; i<Main.maxNPCs; i++) {
            NPC n=Main.npc[i];
            if (n.active) output[count++]=n;
        }
        return count;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static int SecondaryMask(bool[] mask) {
        int count=0, position=0;
        for (int i=199; i>=0; i--) {
            if (!Main.npc[i].active) continue;
            if (mask[position]) count++;
            position++;
        }
        return count;
    }
    [MethodImpl(MethodImplOptions.NoInlining)]
    static int CountLegacy() {
        int count=0;
        for (int i=0; i<200; i++) if (Main.npc[i].active) count++;
        return count;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static int CountByField() {
        int count=0;
        for (int i=0; i<Main.maxNPCs; i++) if (Main.npc[i].active) count++;
        return count;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static int CountWithFixedTable(bool[] mask) {
        int count=0;
        for (int i=0; i<200; i++) if (Main.npc[i].active && mask[i]) count++;
        return count;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static bool IsLive(int i) {
        if (i<0 || i>=Main.maxNPCs) return false;
        return Main.npc[i].active;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static bool TrySpawn() {
        int id = NPC.NewNPC(new EntitySource_Misc("SlotExamples"),1600,1600,1);
        if (id == 200) return false;
        return true;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static bool SpawnWithMask(bool[] mask) {
        int id = NPC.NewNPC(new EntitySource_Misc("SlotExamples"),1600,1600,1);
        if (id >= 200) return false;
        return mask[id];
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static bool SpawnBelowLimit() =>
        NPC.NewNPC(new EntitySource_Misc("SlotExamples"),1600,1600,1) < Main.maxNPCs;

    [MethodImpl(MethodImplOptions.NoInlining)]
    static bool Timing(int duration) => Main.npc[0].active && duration < 200;

    [MethodImpl(MethodImplOptions.NoInlining)]
    static int Scratch(NPC n) {
        var table = new int[200];
        if (n.active) table[n.whoAmI]=42;
        return table[n.whoAmI];
    }

    static int SizeWithIndex(int[] table, int index) => table.Length + index;

    [MethodImpl(MethodImplOptions.NoInlining)]
    static void EscapingTable(NPC n, int[] output) {
        int[] table=new int[200];
        output[0]=SizeWithIndex(table,n.whoAmI);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static int Narrow(NPC n) {
        int count=(byte)n.whoAmI;
        for (int i=0; i<200; i++) if (Main.npc[i].active) count++;
        return count;
    }

    public override void PostSetupRecipes() {
        if (!Main.dedServ || Environment.GetEnvironmentVariable("NINENPCS_CI") != "1" ||
            !Environment.GetCommandLineArgs().Contains("-testservermodloading")) return;
        var slots = Main.npc;
        int net = Main.netMode;
        try {
            Main.netMode=2;
            Main.npc = Enumerable.Range(0,1000).Select(i => new NPC { whoAmI=i, active=i<999 }).ToArray();
            int a=CountLegacy(), b=CountByField(), c=CountWithFixedTable(Enumerable.Repeat(true,200).ToArray());
            if (a!=999 || b!=999 || c!=200 || !Timing(199) || Timing(200))
                throw new Exception($"Invalid counts legacy={a}, field={b}, mask={c}");
            if (Scratch(Main.npc[998])!=42 || Narrow(Main.npc[256])!=200)
                throw new Exception("Unsafe array or narrowing rule");
            int reverse=Reverse(), backwards=ReverseByField(), through=Inclusive();
            if (reverse!=999 || backwards!=999 || through!=1998)
                throw new Exception($"Range {reverse}/{backwards}/{through}");
            if (ReverseMixed(Enumerable.Repeat(true,200).ToArray())!=200 ||
                ProjectileCount()!=Main.projectile.Take(200).Count(p=>p!=null))
                throw new Exception("Unrelated counter expanded");
            var mask=Enumerable.Repeat(true,200).ToArray();
            if (!GuardedMask(199,mask) || GuardedMask(200,mask) ||
                CountUnsignedWithMask(mask)!=200 || CountByNpcId(mask)!=200 ||
                CopyActive(new NPC[200])!=200 || SecondaryMask(mask)!=200)
                throw new Exception("A fixed table was indexed beyond the original cap");
            using (var reader = new BinaryReader(new MemoryStream(new byte[]{199,200,255})))
                if (!BytePacket(reader) || BytePacket(reader) || BytePacket(reader))
                    throw new Exception("Byte packet accepted a reserved index");
            int[] output=new int[1];
            EscapingTable(Main.npc[0],output);
            if (output[0]!=200) throw new Exception("Escaping table resized");
            foreach (int i in new[]{199,200,255,256,998,999}) {
                Main.npc[0].target=300+i;
                if (Target(Main.npc[0])!=(i<999?i:-1) || ShortIndex((short)i)!=(i<999) || UnsignedShortIndex((ushort)i)!=(i<999))
                    throw new Exception($"Mod target/Int16 {i} => {Target(Main.npc[0])}");
            }
            foreach(int i in new[]{int.MinValue,-1,0,199,200,201,255,256,998,999,1000,int.MaxValue}) {
                bool expected=i>=0 && i<999;
                if (IsLive(i)!=expected || InclusiveIndex(i)!=expected || InclusiveField(i)!=expected)
                    throw new Exception($"Guard {i}");
            }
            Main.npc[200].active=false;
            if (!TrySpawn() || !Main.npc[200].active || TrySpawn()) throw new Exception("Spawn sentinel");
            Main.npc[200].active=false;
            if (SpawnWithMask(mask) || !Main.npc[200].active) throw new Exception("Spawn mask expanded");
            Main.npc[998].active=false;
            if (!SpawnBelowLimit() || !Main.npc[998].active || SpawnBelowLimit()) throw new Exception("Direct spawn comparison");
            Mod.Logger.Info("PATTERNS PASSED: forward, reverse, inclusive, NOP, targets, Int16/UInt16, guard, spawn, scratch, byte packet, parallel arrays, aliases, projectile and duration");
        }
        finally { Main.netMode=net; Main.npc=slots; }
    }
}
