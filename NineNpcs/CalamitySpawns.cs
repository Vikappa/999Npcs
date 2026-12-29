using System;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Mono.Cecil;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using Terraria;
using Terraria.ModLoader;

namespace NineNpcs;

// Only installed after the Calamity MVID check. The sentinel is inside Main.npc
// for vanilla compatibility, but must never become a boss or receive its AI.
internal static class CalamitySpawns {
    const string Utils = "CalamityMod.CalamityUtils";

    static void Require(ILContext il, bool ok) {
        if (!ok) throw new InvalidDataException("999Npcs: spawn Calamity non riconosciuto in " + il.Method.FullName);
    }

    static void GuardIndices(ILContext il, int count, bool returnsNpc=false) {
        var calls=il.Body.Instructions.Where(i => i.OpCode.Code==Code.Call &&
            i.Operand is MethodReference { Name:"NewNPC", DeclaringType.FullName:"Terraria.NPC",
                ReturnType.MetadataType:MetadataType.Int32, Parameters.Count:10 }).ToArray();
        Require(il, calls.Length==count && !il.Body.HasExceptionHandlers &&
            il.Method.ReturnType.FullName==(returnsNpc ? "Terraria.NPC" : "System.Void"));
        foreach (var call in calls) {
            // These audited sites have just the returned int on the stack.
            Require(il, call.Next?.OpCode.Code is Code.Stloc_1 or Code.Stloc or Code.Stloc_S);
            var c=new ILCursor(il).Goto(call,MoveType.After);
            var ok=c.DefineLabel();
            c.Emit(OpCodes.Dup);
            c.Emit(OpCodes.Ldc_I4,NineNpcs.Limit);
            c.Emit(OpCodes.Blt_Un,ok);
            c.Emit(OpCodes.Pop);
            if (returnsNpc) c.Emit(OpCodes.Ldnull);
            c.Emit(OpCodes.Ret);
            c.MarkLabel(ok);
        }
    }

    static Instruction[] BossCalls(ILContext il, int count) {
        var calls=il.Body.Instructions.Where(i => i.OpCode.Code==Code.Call &&
            i.Operand is MethodReference { Name:"SpawnBossBetter", DeclaringType.FullName:Utils,
                ReturnType.FullName:"Terraria.NPC" }).ToArray();
        Require(il,calls.Length==count && !il.Body.HasExceptionHandlers &&
            il.Method.ReturnType.MetadataType==MetadataType.Void);
        return calls;
    }

    static void GuardRitual(ILContext il, bool draedon) {
        // Draedon's first call sets Ares.exoMechdusa. His other branches
        // already guard or discard the result. The SCal ritual stores an NPC
        // then dereferences it when the alternate summon is selected.
        var call=BossCalls(il,draedon?5:1)[0];
        Require(il,draedon ? call.Next?.Operand is GenericInstanceMethod { Name:"ModNPC",
            DeclaringType.FullName:Utils } && call.Next.Next?.Next?.Operand is FieldReference
                { Name:"exoMechdusa", DeclaringType.Name:"AresBody" } :
            call.Next?.OpCode.Code==Code.Stloc_2);
        var c=new ILCursor(il).Goto(call,MoveType.After);
        var present=c.DefineLabel();
        c.Emit(OpCodes.Dup);
        c.Emit(OpCodes.Brtrue,present);
        c.Emit(OpCodes.Pop);
        c.Emit(OpCodes.Ret);
        c.MarkLabel(present);
    }

    static void GuardAres(ILContext il) {
        GuardIndices(il,4); // The four weapons.
        foreach (var call in BossCalls(il,3)) {
            // Apollo, Artemis and Thanatos. If the optional spawn fails, skip
            // only its ModNPC<T>().exoMechdusa assignment, not armsSpawned.
            var convert=call.Next;
            var store=convert?.Next?.Next;
            Require(il,convert?.OpCode.Code==Code.Call &&
                convert.Operand is GenericInstanceMethod { Name:"ModNPC", DeclaringType.FullName:Utils } method &&
                convert.Next.OpCode.Code==Code.Ldc_I4_1 && store?.OpCode.Code==Code.Stfld &&
                store.Operand is FieldReference { Name:"exoMechdusa", FieldType.MetadataType:MetadataType.Boolean } flag &&
                flag.DeclaringType.FullName==method.GenericArguments.Single().FullName && store.Next!=null);
            var c=new ILCursor(il).Goto(call,MoveType.After);
            var present=c.DefineLabel();
            c.Emit(OpCodes.Dup);
            c.Emit(OpCodes.Brtrue,present);
            c.Emit(OpCodes.Pop);
            c.Emit(OpCodes.Br,store.Next);
            c.MarkLabel(present);
        }
    }

    internal static void Install(Mod cal) {
        void Patch(string type, string name, ILContext.Manipulator apply) {
            var method=cal.Code.GetType(type,true).GetMethod(name) ?? throw new MissingMethodException(type,name);
            MonoModHooks.Modify(method,apply);
        }
        Patch(Utils,"SpawnBossBetter",il => GuardIndices(il,1,returnsNpc:true));
        Patch("CalamityMod.Projectiles.Boss.DeusRitualDrama","AI",il => GuardIndices(il,1));
        // Two split heads, then the body and tail paths.
        Patch("CalamityMod.NPCs.AstrumDeus.AstrumDeusHead","AI",il => GuardIndices(il,4));
        Patch("CalamityMod.NPCs.ExoMechs.Ares.AresBody","AI",GuardAres);
        Patch("CalamityMod.NPCs.ExoMechs.Draedon","SummonExoMech",il => GuardRitual(il,true));
        Patch("CalamityMod.Projectiles.Boss.SCalRitualDrama","SummonSCal",il => GuardRitual(il,false));
    }

    // Called by WormTests only with the isolated server's pool filled to capacity.
    internal static void Test(Mod cal) {
        var spawn=cal.Code.GetType(Utils,true).GetMethod("SpawnBossBetter");
        var sentinel=Main.npc[NineNpcs.Limit];
        var before=Main.npc.ToArray();
        SelfTest.Assert(before.Take(NineNpcs.Limit).All(n=>n.active),"SpawnBossBetter needs a full pool");
        var result=spawn.Invoke(null,new object[]{new Vector2(6400,3200),cal.Find<ModNPC>("Crabulon").Type,
            null,0f,0f,0f,0f});
        SelfTest.Assert(result==null && Main.npc.SequenceEqual(before) && !sentinel.active &&
            sentinel.ai.All(v=>v==0),"SpawnBossBetter returned an invalid boss or modified the sentinel");
    }
}
