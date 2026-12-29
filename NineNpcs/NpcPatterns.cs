using System.Collections.Generic;
using Mono.Cecil;
using Mono.Cecil.Cil;
using MonoMod.Cil;

namespace NineNpcs;

// Match only an index whose use is visible in the method. Run the same checks
// on the live IL, since other mods can also modify it during a reload.
internal static class NpcPatterns {
    internal readonly record struct Site(int Index, string Kind, int Delta = 0);
    static bool IsMain(Instruction i, string name) =>
        i?.OpCode.Code == Code.Ldsfld && i.Operand is FieldReference f &&
        f.DeclaringType.FullName == "Terraria.Main" && f.Name == name;
    static int Read(Instruction i) => i?.OpCode.Code switch {
        Code.Ldloc_0 => 0, Code.Ldloc_1 => 1, Code.Ldloc_2 => 2, Code.Ldloc_3 => 3,
        Code.Ldloc or Code.Ldloc_S => ((VariableDefinition)i.Operand).Index, _ => -1
    };
    static int Store(Instruction i) => i?.OpCode.Code switch {
        Code.Stloc_0 => 0, Code.Stloc_1 => 1, Code.Stloc_2 => 2, Code.Stloc_3 => 3,
        Code.Stloc or Code.Stloc_S => ((VariableDefinition)i.Operand).Index, _ => -1
    };
    static bool ByRef(Instruction i, int slot) => i.OpCode.Code is Code.Ldloca or Code.Ldloca_S &&
        ((VariableDefinition)i.Operand).Index == slot;
    static Instruction Target(Instruction i) => i.Operand is ILLabel label ? label.Target : i.Operand as Instruction;
    static bool Access(Instruction i, int slot) =>
        IsMain(i?.Previous, "npc") && Read(i) == slot && i.Next?.OpCode.Code == Code.Ldelem_Ref;
    static bool EntityId(Instruction i) => i?.OpCode.Code == Code.Ldfld &&
        i.Operand is FieldReference { Name:"whoAmI", DeclaringType.FullName:"Terraria.Entity" };

    enum Scan { Unknown, Npcs, Projectiles }

    // E.g. output[count++] = npc and mask[count++] use a different local
    // from the loop variable but are equally bounded by the original cap.
    static bool SafeElement(Instruction op, int slot, ref HashSet<int> otherIndices) {
        var index=op.Previous;
        switch (op.OpCode.Code) {
            case Code.Stelem_I or Code.Stelem_I1 or Code.Stelem_I2 or Code.Stelem_I4 or Code.Stelem_I8
                or Code.Stelem_R4 or Code.Stelem_R8 or Code.Stelem_Ref or Code.Stelem_Any:
                // Only a one-instruction value leaves the index unambiguous.
                if (index?.OpCode.StackBehaviourPop!=StackBehaviour.Pop0) return false;
                index=index.Previous;
                break;
            case Code.Ldelem_I or Code.Ldelem_I1 or Code.Ldelem_I2 or Code.Ldelem_I4 or Code.Ldelem_I8
                or Code.Ldelem_U1 or Code.Ldelem_U2 or Code.Ldelem_U4 or Code.Ldelem_R4 or Code.Ldelem_R8
                or Code.Ldelem_Ref or Code.Ldelem_Any or Code.Ldelema:
                if (Read(index)==slot) return true; // Classify checks the array itself.
                break;
            default: return true;
        }
        if (index?.OpCode.Code is >=Code.Ldc_I4_M1 and <=Code.Ldc_I4 ||
            index?.Operand is FieldReference { DeclaringType.FullName:"Terraria.NPC", Name:"type" }) return true;
        int local=Read(index);
        if (local<0 || local==slot) return false;
        (otherIndices ??= new()).Add(local);
        return true;
    }

    // Reject parallel tables, escaping indices, address taking and narrow counters.
    // Some mods use maxNPCs while scanning projectiles. Preserve that behavior.
    static Scan Classify(Instruction start, Instruction check, int slot, bool reverse) {
        var store = check.Previous;
        if (Store(store) != slot || store.Previous?.OpCode.Code != (reverse ? Code.Sub : Code.Add) ||
            store.Previous.Previous?.OpCode.Code != Code.Ldc_I4_1 ||
            Read(store.Previous.Previous.Previous) != slot) return Scan.Unknown;
        var step = store.Previous.Previous.Previous;
        var result = Scan.Unknown;
        HashSet<int> otherIndices=null;
        for (var i=start; i!=step; i=i.Next) {
            // A second table may be indexed by Main.npc[i].whoAmI, even through
            // a local NPC alias. Only allow the explicit self-exclusion below.
            if (i==null || i==check || Store(i)==slot || ByRef(i,slot) || EntityId(i) ||
                !SafeElement(i,slot,ref otherIndices)) return Scan.Unknown;
            if (Read(i)!=slot) continue;
            if (i.Next?.OpCode.Code is Code.Ldarg_0 or Code.Ldarg_1 or Code.Ldarg_2 or Code.Ldarg_3 or Code.Ldarg_S &&
                EntityId(i.Next.Next) &&
                i.Next.Next.Next?.OpCode.Code is Code.Beq or Code.Beq_S or Code.Bne_Un or Code.Bne_Un_S) {
                i=i.Next.Next;
                continue;
            }
            Scan access = Access(i,slot) ? Scan.Npcs :
                IsMain(i.Previous,"projectile") && i.Next?.OpCode.Code==Code.Ldelem_Ref ? Scan.Projectiles : Scan.Unknown;
            if (access==Scan.Unknown || result!=Scan.Unknown && result!=access) return Scan.Unknown;
            result=access;
        }
        // Other indices must be invariant throughout the whole loop.
        if (otherIndices!=null) {
            for (var i=start; i!=step; i=i.Next) {
                if (otherIndices.Contains(Store(i))) return Scan.Unknown;
                if (i.OpCode.Code is Code.Ldloca or Code.Ldloca_S &&
                    otherIndices.Contains(((VariableDefinition)i.Operand).Index)) return Scan.Unknown;
            }
        }
        return result;
    }

    static bool Escapes(Instruction branch, int slot) {
        for (var i=branch.Next; i!=null && Store(i)!=slot; i=i.Next)
            if (Read(i)==slot || ByRef(i,slot)) return true;
        return false;
    }

    // 0..limit-1, 0..199 inclusive, or 0..Main.maxNPCs-1 inclusive.
    static Scan Forward(Instruction limit, Instruction value, int slot, bool inclusive) {
        var branch=value.Next;
        if (branch==null) return Scan.Unknown;
        if (inclusive ? branch.OpCode.Code is not (Code.Ble or Code.Ble_S or Code.Ble_Un or Code.Ble_Un_S)
                      : branch.OpCode.Code is not (Code.Blt or Code.Blt_S or Code.Blt_Un or Code.Blt_Un_S))
            return Scan.Unknown;
        var start=Target(branch);
        var entry=start?.Previous;
        if (entry?.OpCode.Code is not (Code.Br or Code.Br_S) || Target(entry)!=limit.Previous ||
            Store(entry.Previous)!=slot || entry.Previous.Previous?.OpCode.Code!=Code.Ldc_I4_0 ||
            Escapes(branch,slot)) return Scan.Unknown;
        return Classify(start,limit.Previous,slot,false);
    }

    // for (int i = 199 or Main.maxNPCs - 1; i >= 0; --i) ...
    static Scan Reverse(MethodBody body, Instruction value) {
        var store=value.Next;
        int local=Store(store);
        if (local<0 || local>=body.Variables.Count || body.Variables[local].VariableType.MetadataType!=MetadataType.Int32 ||
            store.Next?.OpCode.Code is not (Code.Br or Code.Br_S)) return Scan.Unknown;
        var check=Target(store.Next);
        if (Read(check)!=local || check.Next?.OpCode.Code!=Code.Ldc_I4_0) return Scan.Unknown;
        var branch=check.Next.Next;
        if (branch?.OpCode.Code is not (Code.Bge or Code.Bge_S) ||
            Target(branch)!=store.Next.Next || Escapes(branch,local)) return Scan.Unknown;
        return Classify(store.Next.Next,check,local,true);
    }

    static bool Spawn(Instruction i) => i?.OpCode.Code == Code.Call &&
        i.Operand is MethodReference { Name:"NewNPC", DeclaringType.FullName:"Terraria.NPC",
            ReturnType.MetadataType:MetadataType.Int32 };

    static ParameterDefinition Argument(MethodBody body, Instruction value) {
        if (value.OpCode.Code is Code.Ldarg or Code.Ldarg_S) return (ParameterDefinition)value.Operand;
        int arg=value.OpCode.Code switch {
            Code.Ldarg_0 => 0, Code.Ldarg_1 => 1, Code.Ldarg_2 => 2, Code.Ldarg_3 => 3,
            _ => -1
        };
        if (body.Method.HasThis) arg--;
        return arg<0 || arg>=body.Method.Parameters.Count ? null : body.Method.Parameters[arg];
    }

    static TypeReference SourceType(MethodBody body, Instruction value) {
        if (value==null) return null;
        int local = Read(value);
        if (local>=0 && local<body.Variables.Count) return body.Variables[local].VariableType;
        return Argument(body,value)?.ParameterType;
    }

    static bool NpcId(MethodBody body, Instruction i) => EntityId(i) &&
        (SourceType(body,i.Previous)?.FullName=="Terraria.NPC" ||
         i.Previous?.Operand is MethodReference { ReturnType.FullName:"Terraria.NPC" } or
             FieldReference { FieldType.FullName:"Terraria.NPC" } ||
         (i.Previous?.OpCode.Code==Code.Ldelem_Ref && IsMain(i.Previous.Previous?.Previous,"npc")));

    static bool WideIndex(TypeReference type) => type?.MetadataType is
        MetadataType.Int32 or MetadataType.Int16 or MetadataType.UInt16 or MetadataType.UInt32;

    // A scratch array is safe to enlarge only when the method owns it and
    // every use is a direct NPC-indexed element access. Never resize a field.
    static bool Scratch(MethodBody body, Instruction limit) {
        if (limit.Next.OpCode.Code!=Code.Newarr) return false;
        int local=Store(limit.Next.Next);
        if (local<0) return false;
        bool used=false;
        foreach (var i in body.Instructions) {
            if (ByRef(i,local) || Store(i)==local && i!=limit.Next.Next) return false;
            if (Read(i)!=local) continue;
            if (SourceType(body,i.Next)?.FullName!="Terraria.NPC" || !EntityId(i.Next.Next)) return false;
            var op=i.Next.Next.Next;
            if (op?.OpCode.Code is not (Code.Ldelem_I4 or Code.Ldelem_Ref or Code.Ldelem_U1 or Code.Ldelem_R4 or Code.Ldelema)
                && (op?.OpCode.StackBehaviourPop!=StackBehaviour.Pop0 ||
                    op.Next?.OpCode.Code is not (Code.Stelem_I4 or Code.Stelem_Ref or Code.Stelem_I1 or Code.Stelem_R4))) return false;
            used=true;
        }
        return used;
    }

    // A guard may protect additional tables, writes to byte packets or even a
    // loop which failed Classify. Prove every other use is Main.npc[index].
    static bool OnlyNpcUses(MethodBody body, Instruction index, Instruction lower=null) {
        int slot=Read(index);
        var arg=Argument(body,index);
        if (slot<0 && arg==null) return false;
        bool assigned=false;
        foreach (var i in body.Instructions) {
            if (i==index || i==lower) continue;
            if (NpcId(body,i)) return false;
            if (slot>=0) {
                if (ByRef(i,slot)) return false;
                if (Store(i)==slot) {
                    // Even an int local can come from ReadByte() with 255 as
                    // the original packet's "no NPC" sentinel.
                    if (assigned) return false;
                    assigned=true;
                    var source=i.Previous;
                    var type=source?.Operand switch {
                        MethodReference m => m.ReturnType,
                        FieldReference f => f.FieldType,
                        _ => SourceType(body,source)
                    };
                    if (!WideIndex(type)) return false;
                }
                if (Read(i)!=slot) continue;
            } else {
                if (i.Operand==arg && i.OpCode.Code is Code.Ldarga or Code.Ldarga_S or Code.Starg or Code.Starg_S)
                    return false;
                if (Argument(body,i)!=arg) continue;
            }
            if (!IsMain(i.Previous,"npc") || i.Next?.OpCode.Code!=Code.Ldelem_Ref) return false;
        }
        return assigned || arg!=null;
    }

    // Accept either a branch to rejection or an early return. The index being
    // validated has to be the exact argument/local used to access Main.npc.
    static bool Guard(MethodBody body, Instruction limit, Instruction value, bool inclusive) {
        var index = limit.Previous;
        var type=SourceType(body,index);
        if (!WideIndex(type) || value.Next==null) return false;
        bool Same(Instruction i) => i?.OpCode.Code == index.OpCode.Code && Equals(i.Operand,index.Operand);
        var branch=value.Next;
        var op=branch.OpCode.Code;
        bool reject=inclusive ? op is Code.Bgt or Code.Bgt_S or Code.Bgt_Un or Code.Bgt_Un_S
                              : op is Code.Bge or Code.Bge_S or Code.Bge_Un or Code.Bge_Un_S;
        bool accept=inclusive ? op is Code.Ble or Code.Ble_S or Code.Ble_Un or Code.Ble_Un_S
                              : op is Code.Blt or Code.Blt_S or Code.Blt_Un or Code.Blt_Un_S;
        if (!reject && !accept) return false;
        var access = reject ? branch.Next : Target(branch);
        if (!IsMain(access,"npc") || !Same(access.Next) || access.Next.Next?.OpCode.Code!=Code.Ldelem_Ref)
            return false;
        if (!reject && branch.Next?.OpCode.Code != Code.Ret && branch.Next?.Next?.OpCode.Code != Code.Ret) return false;
        if (op is Code.Bge_Un or Code.Bge_Un_S or Code.Blt_Un or Code.Blt_Un_S or
                  Code.Bgt_Un or Code.Bgt_Un_S or Code.Ble_Un or Code.Ble_Un_S ||
            type.MetadataType==MetadataType.UInt16)
            return OnlyNpcUses(body,index);
        var lower=index.Previous;
        return lower?.OpCode.Code is Code.Blt or Code.Blt_S && lower.Previous?.OpCode.Code == Code.Ldc_I4_0 &&
            Same(lower.Previous.Previous) && Target(lower) == (reject ? Target(branch) : branch.Next) &&
            OnlyNpcUses(body,index,lower.Previous.Previous);
    }

    static bool SpawnGuard(MethodBody body, Instruction bound, int slot) {
        if (bound.Next?.OpCode.Code is not (Code.Beq or Code.Beq_S or Code.Bne_Un or Code.Bne_Un_S
            or Code.Blt or Code.Blt_S or Code.Bge or Code.Bge_S or Code.Ceq or Code.Clt or Code.Clt_Un)) return false;
        return Spawn(bound.Previous) || slot >= 0 && Store(bound.Previous.Previous) == slot &&
            Spawn(bound.Previous.Previous.Previous) && OnlyNpcUses(body,bound.Previous);
    }

    static bool TargetGetter(Instruction i) => i?.OpCode.Code is Code.Call or Code.Callvirt &&
        i.Operand is MethodReference { DeclaringType.FullName:"Terraria.NPC",
            Name:"get_HasNPCTarget" or "get_TranslatedTargetIndex" };

    internal static List<Site> Find(MethodBody body, out int review) {
        review = 0;
        var sites = new List<Site>();
        var code = body.Instructions;
        bool npc = false;
        for (int k = 0; k < code.Count; k++) {
            var i = code[k];
            if (IsMain(i,"npc") || IsMain(i,"maxNPCs") || Spawn(i) || NpcId(body,i) || TargetGetter(i)) npc=true;
            if (i.OpCode.Code is Code.Conv_U1 or Code.Conv_I1 or Code.Conv_Ovf_U1 or Code.Conv_Ovf_I1
                or Code.Conv_Ovf_U1_Un or Code.Conv_Ovf_I1_Un &&
                (NpcId(body,i.Previous) || Spawn(i.Previous) || TargetGetter(i.Previous))) {
                review++;
                return sites; // Preserve the entire method if the index is explicitly narrowed.
            }
        }
        if (!npc) return sites;
        for (int k = 0; k+1 < code.Count; k++) {
            var i = code[k];
            if (TargetGetter(i)) {
                sites.Add(new(k, ((MethodReference)i.Operand).Name));
                continue;
            }
            bool field=IsMain(i,"maxNPCs");
            bool last=i.OpCode.Code==Code.Ldc_I4 && i.Operand is 199;
            bool minusOne=field && i.Next.OpCode.Code==Code.Ldc_I4_1 && i.Next.Next?.OpCode.Code==Code.Sub;
            if (!field && !last && !(i.OpCode.Code==Code.Ldc_I4 && i.Operand is 200)) continue;
            int slot=Read(i.Previous);
            bool integer=slot>=0 && slot<body.Variables.Count &&
                body.Variables[slot].VariableType.MetadataType==MetadataType.Int32;
            bool inclusive=last || minusOne;
            var value=minusOne ? i.Next.Next : i;
            var scan=integer ? Forward(i,value,slot,inclusive) : Scan.Unknown;
            if (scan==Scan.Projectiles) continue;
            if (scan==Scan.Npcs) {
                sites.Add(new(k, inclusive ? "inclusive" : "loop", last ? -1 : 0));
                continue;
            }
            if (inclusive) {
                scan=Reverse(body,value);
                if (scan==Scan.Npcs) sites.Add(new(k, "reverse", last ? -1 : 0));
                else if (scan==Scan.Unknown && Guard(body,i,value,true))
                    sites.Add(new(k,"guard",last ? -1 : 0));
                else if (scan==Scan.Unknown && (field || value.Next?.OpCode.FlowControl==FlowControl.Cond_Branch))
                    review++;
                continue;
            }
            if (Scratch(body,i)) { sites.Add(new(k,"scratch")); continue; }
            if (k==0) { if (field || i.Next.OpCode.Code==Code.Newarr) review++; continue; }
            if (SpawnGuard(body,i,slot))
                sites.Add(new(k, "spawn"));
            // A guard followed immediately by the corresponding Main.npc[slot].
            // Never change a packet's encoding or widen a byte in an unknown protocol.
            else if (Guard(body,i,value,false))
                sites.Add(new(k, "guard"));
            else if (field || i.Next.OpCode.FlowControl == FlowControl.Cond_Branch || i.Next.OpCode.Code == Code.Newarr)
                review++;
        }
        return sites;
    }
}
