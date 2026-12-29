using System.IO.Compression;
using System.Text;
using Mono.Cecil;
using Mono.Cecil.Cil;

// Indizi da rivedere manualmente, non un test di compatibilità.
// Legge solo i metadati e l'IL. Non esegue il codice delle mod.
static class ModInspection {
    static bool scan;
    static void InspectLimits(ModuleDefinition dll, string mod) {
        int reads=0, bytes=0, literals=0;
        foreach (var m in dll.GetTypes().SelectMany(t => t.Methods).Where(m => m.HasBody)) {
            var il=m.Body.Instructions;
            bool npc=il.Any(i=>i.Operand is MemberReference r &&
                (r.DeclaringType?.FullName=="Terraria.NPC" || r.DeclaringType?.FullName=="Terraria.Main" &&
                 (r.Name is "npc" or "maxNPCs" or "get_ActiveNPCs")));
            if(!npc) continue;
            foreach(var i in il) {
                string kind;
                if(i.OpCode.Code==Code.Ldsfld && i.Operand is FieldReference { Name:"maxNPCs", DeclaringType.FullName:"Terraria.Main" }) {
                    kind="Main.maxNPCs"; reads++;
                }
                else if (i.OpCode.Code==Code.Conv_U1 && i.Previous?.Operand is FieldReference { Name:"whoAmI" } &&
                    (i.Previous.Operand is FieldReference { DeclaringType.FullName:"Terraria.NPC" } ||
                     i.Previous.Previous?.OpCode.Code==Code.Ldelem_Ref ||
                     i.Previous.Previous?.Operand is MethodReference { ReturnType.FullName:"Terraria.NPC" })) {
                    kind="possible NPC index to byte"; bytes++;
                }
                else if (i.Operand is 200 or 200f && (i.Next?.OpCode.FlowControl==FlowControl.Cond_Branch || i.Next?.OpCode.Code==Code.Newarr)) {
                    kind="possible limit 200"; literals++;
                }
                else continue;
                Console.WriteLine($"  {kind}  {m.DeclaringType.FullName}::{m.Name} IL_{i.Offset:x4}");
                if (Environment.GetEnvironmentVariable("NINENPCS_TRACE")=="1") {
                    if (i.Next?.Operand is Instruction startOfLoop && startOfLoop.Offset < i.Offset) {
                        var loop = il.SkipWhile(op=>op!=startOfLoop).TakeWhile(op=>op!=i);
                        foreach(var op in loop) Console.WriteLine(op);
                    }
                    int at = il.IndexOf(i);
                    Console.WriteLine(string.Join(" ", il.Skip(Math.Max(0,at-6)).Take(12).Select(op =>
                        op.Operand is MemberReference mr ? mr.DeclaringType?.Name+"."+mr.Name :
                        op.Operand is Instruction dest ? op.OpCode+"->"+dest.Offset.ToString("x4") :
                        op.OpCode+(op.Operand==null?"":"."+op.Operand))));
                }
            }
        }
        Console.WriteLine($"{mod}  maxNPCs={reads}  possible byte={bytes}  possible limit={literals}");
    }

    public static void Run(string file, string dest) {
        if (file.EndsWith(".dll")) {
            using var mod = ModuleDefinition.ReadModule(file);
            Analyze(mod, dest, "tModLoader");
            return;
        }
        using var input = File.OpenRead(file);
        using var reader = new BinaryReader(input);
        if (Encoding.ASCII.GetString(reader.ReadBytes(4)) != "TMOD")
            throw new InvalidDataException(file);
        string loader = reader.ReadString();
        input.Seek(20 + 256 + 4, SeekOrigin.Current);
        string name = reader.ReadString();
        string version = reader.ReadString();
        Console.WriteLine($"{name} {version} (tML {loader})");
        int count = reader.ReadInt32();
        if (count is <= 0 or > 500000) throw new InvalidDataException(file);
        long offset = 0, pos = -1;
        int size = 0, compressed = 0;
        for (int i = 0; i < count; i++) {
            string entry = reader.ReadString();
            int raw = reader.ReadInt32(), stored = reader.ReadInt32();
            if (raw < 0 || stored < 0) throw new InvalidDataException(entry);
            if (entry == name + ".dll") (pos, size, compressed) = (offset, raw, stored);
            offset += stored;
        }
        if (input.Position + offset != input.Length) throw new InvalidDataException(file);
        if (pos == -1) {
            Console.WriteLine("  DLL principale assente");
            return;
        }
        if (size > 128 << 20 || compressed > 128 << 20) throw new InvalidDataException(file);
        input.Seek(pos, SeekOrigin.Current);
        byte[] image = reader.ReadBytes(compressed);
        if (compressed != size) {
            using var decoder = new DeflateStream(new MemoryStream(image), CompressionMode.Decompress);
            image = new byte[size];
            decoder.ReadExactly(image);
        }
        using var dll = ModuleDefinition.ReadModule(new MemoryStream(image));
        Analyze(dll, dest, name);
    }

    static void Analyze(ModuleDefinition dll, string root, string mod) {
        if (scan) { InspectLimits(dll, mod); return; }
        var methods = dll.GetTypes().SelectMany(t => t.Methods).Where(m => m.HasBody).ToArray();
        using var report = new StreamWriter(Path.Combine(root,".test",mod+".txt"));
        var file = new List<string>{dll.Mvid.ToString()};
        var sites = File.ReadLines(Path.Combine(root,"tools",mod=="tModLoader"?"engine.txt":mod+".txt"))
            .Where(s => s.Trim()!="" && !s.StartsWith('#')).Select(x=>x.Split(' ')).ToLookup(x=>x[0]);
        int matched=0, fields=0;
        foreach(var m in methods) {
            var key=m.DeclaringType.FullName+"::"+m.Name;
            int idx=0;
            var list=new List<string>();
            var il=m.Body.Instructions;
            bool npc=il.Any(i=>i.Operand is MemberReference mr && (mr.Name is "npc" or "NewNPC" or "whoAmI" or "maxNPCs" or "ActiveNPCs" or "GetNPC"));
            string at=$"{key} 0x{m.MetadataToken.ToInt32():x8}";
            foreach (var i in il) {
                if(i.OpCode.Code==Code.Ldsfld && i.Operand is FieldReference { Name:"maxNPCs", DeclaringType.FullName:"Terraria.Main" }) {
                    fields++;
                    list.Add($"{idx}:field");
                }
                if(i.OpCode.Code is Code.Ldc_I4 or Code.Ldc_R4) {
                    var value=i.Operand.ToString()+(i.OpCode.Code==Code.Ldc_R4?"f":"");
                    foreach (var row in sites[key])
                        if(Convert.ToInt32(row[1],16)==i.Offset && row[2]==value) {
                            matched++; list.Add($"{idx}:{value}");
                        }
                }
                if(mod!="tModLoader" && (npc && (i.Operand is 200 or 200f) && (i.Next?.OpCode.FlowControl==FlowControl.Cond_Branch || i.Next?.OpCode.Code==Code.Newarr)
                    || i.Operand is FieldReference { Name:"spawnedWhoAmI" or "AttackList" }
                    || i.OpCode.Code==Code.Conv_U1 && i.Previous?.Operand is FieldReference { Name:"whoAmI" or "maxNPCs" })) {
                    var text=string.Join(" ",il.Skip(Math.Max(0,idx-5)).Take(10).Select(k=>k==i?"["+k.OpCode+" "+k.Operand+"]":k.Operand is MemberReference mr?mr.DeclaringType?.Name+"."+mr.Name:k.OpCode.ToString()));
                    report.WriteLine($"{at} {i.Offset:x4} {idx} {text}");
                }
                if(i.OpCode.Code is Code.Call or Code.Callvirt && i.Operand is MethodReference mr2) {
                    if(mr2.DeclaringType.FullName=="Terraria.NPC" && mr2.Name is "get_HasNPCTarget" or "get_TranslatedTargetIndex")
                        list.Add($"{idx}:{mr2.Name}");
                    if(mr2.DeclaringType.FullName=="CalamityMod.CalamityUtils" && mr2.Name=="WriteWhoAmI" &&
                        mr2.Parameters.Last().ParameterType.FullName=="Terraria.NPC") list.Add($"{idx}:WriteNpc");
                    if(mr2.DeclaringType.FullName=="CalamityMod.CalamityUtils" && mr2.Name=="ReadNPC") list.Add($"{idx}:ReadNpc");
                }
                if(mod=="ThoriumMod" && !m.IsConstructor && i.Operand is FieldReference { Name:"spawnedWhoAmI" })
                    list.Add($"{idx}:thorParent");
                if(mod=="CalamityMod" && !m.IsConstructor && i.Operand is FieldReference { Name:"AttackList", DeclaringType.Name:"BrainOfCthulhuAI" })
                    list.Add($"{idx}:brain");
                if (mod=="ThoriumMod" && m.DeclaringType.Name=="ThoriumNetHandler" &&
                    m.Name is "OnHitEmpowermentsAction" or "ItemHitNPCAction" or "ProjectileHitNPCAction" or "NPCAIFromPacket" or "NoSwingWastedBossKillAction"
                    && i.Operand is MethodReference { Name:"ReadByte" })
                    report.WriteLine($"READER {at} {i.Offset:x4} {idx} {i.Next}");
                idx++;
            }
            if(mod!="tModLoader" && (m.Name is "NPCAIToPacket" or "NPCAIFromPacket" or "WriteWhoAmI" or "ReadNPC" or "SpawnBrainNoMessage" || m.DeclaringType.Name.Contains("BrainIllusionHitPacket") || m.DeclaringType.Name=="BrainOfCthulhuAI" && m.Name is "SendExtraAI" or "ReceiveExtraAI")
                || mod=="tModLoader" && (m.Name is "GetAvailableNPCSlot" or "get_ActiveNPCs")) {
                report.WriteLine($"== {at} {m.FullName}");
                foreach(var i in il) report.WriteLine(i);
            }
            if(list.Count>0)file.Add($"{m.MetadataToken.ToInt32()} {key} {string.Join(" ",list)}");
        }
        Console.WriteLine($"{mod} {dll.Mvid} {matched} constants, {fields} reads, {file.Count-1} methods");
        if(matched!=sites.Sum(g=>g.Count()))throw new Exception("Mismatched positions");
        File.WriteAllLines(Path.Combine(root,"NineNpcs",mod+".txt"),file);
    }

    public static void Main(string[] args) {
        if (args[0]=="--scan") {
            scan=true;
            foreach(var input in args.Skip(1))Run(input, "");
            return;
        }
        Directory.CreateDirectory(Path.Combine(args[0],".test"));
        foreach(var input in args.Skip(1))Run(input,args[0]);
    }
}
