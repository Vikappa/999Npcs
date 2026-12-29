using System;
using System.Collections.Generic;
using System.Reflection;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace NineNpcs;

// No fixed slice of the pool is withheld. Protect only an admitted chain while
// its real AI creates the remaining parts, possibly over several updates.
public sealed class WormSpawns : ModSystem {
    const int Cap = NineNpcs.Limit;
    sealed record Family(Func<int> Size, int[] Children);
    sealed class Pending {
        public readonly Family Family;
        public readonly HashSet<NPC> Members = new();
        public NPC Head;
        public int Remaining;
        public int SplitMargin;
        public uint LastSpawn = Main.GameUpdateCount;

        public Pending(Family family, int remaining) {
            Family=family;
            Remaining=remaining;
        }
    }

    readonly Dictionary<int,Family> heads = new();
    readonly List<Pending> pending = new();
    int astrum = -1;
    int storm = -1;
    public override void Load() {
        On_NPC.NewNPC += Spawn;
        On_NPC.GetAvailableNPCSlot += Allocate;
    }
    public override void Unload() {
        On_NPC.GetAvailableNPCSlot -= Allocate;
        On_NPC.NewNPC -= Spawn;
        heads.Clear();
        astrum=storm=-1;
        ClearWorld();
    }
    public override void ClearWorld() => pending.Clear();
    internal int Size(int type) => heads.TryGetValue(type,out var family) ? family.Size() : 1;

    public override void PostSetupContent() {
        heads.Add(NPCID.EaterofWorldsHead, new(() => NPC.GetEaterOfWorldsSegmentsCount()+2,
            new int[]{NPCID.EaterofWorldsBody,NPCID.EaterofWorldsTail}));
        heads.Add(NPCID.TheDestroyer, new(() => NPC.GetDestroyerSegmentsCount()+2,
            new int[]{NPCID.TheDestroyerBody,NPCID.TheDestroyerTail}));

        void Add(Mod mod, string head, Func<int> size, params string[] children) {
            int Id(string name) => mod.Find<ModNPC>(name).Type;
            heads.Add(Id(head),new(size,Array.ConvertAll(children,Id)));
        }
        if (ModLoader.TryGetMod("ThoriumMod",out var thor)) {
            Add(thor,"FrostWurmHead",()=>24,"FrostWurmBody1","FrostWurmBody2","FrostWurmTail");
            Add(thor,"VoltEelHead",()=>18,"VoltEelBody1","VoltEelBody2","VoltEelTail");
            Add(thor,"MorayHead",()=>9,"MorayBody","MorayTail");
        }
        if (!ModLoader.TryGetMod("CalamityMod",out var cal)) return;
        // Exact Calamity 2.2.4 assembly checked by the owner. Read world flags
        // at summon time, since difficulties can change without a reload.
        FieldInfo Flag(string type,string name) => cal.Code.GetType("CalamityMod."+type,true).GetField(name)
            ?? throw new MissingFieldException(type,name);
        var rush=Flag("Events.BossRushEvent","BossRushActive");
        var death=Flag("World.CalamityWorld","death");
        var revenge=Flag("World.CalamityWorld","revenge");
        bool Death() => (bool)death.GetValue(null) || (bool)rush.GetValue(null);
        bool Revenge() => (bool)revenge.GetValue(null) || Death();
        int Count(int normal,int expert,int rev,int hard) =>
            Death() ? hard : Revenge() ? rev : Main.expertMode ? expert : normal;

        int EaterSize() {
            if (!Revenge()) return NPC.GetEaterOfWorldsSegmentsCount()+2;
            int bodies=Main.getGoodWorld ? 100 : Death() ? 57 : 62;
            // Death creates four chains including three extra heads.
            return Death() ? 4*(bodies/4+2) : bodies+2;
        }
        heads[NPCID.EaterofWorldsHead]=new(EaterSize,new int[]{
            NPCID.EaterofWorldsHead,NPCID.EaterofWorldsBody,NPCID.EaterofWorldsTail});
        Add(cal,"DevourerofGodsHead",()=>Main.zenithWorld?3:102,"DevourerofGodsBody","DevourerofGodsTail");
        Add(cal,"ThanatosHead",()=>102,"ThanatosBody1","ThanatosBody2","ThanatosTail");
        Add(cal,"AresBody",()=>5,"AresLaserCannon","AresPlasmaFlamethrower","AresTeslaCannon","AresGaussNuke");
        Add(cal,"AstrumDeusHead",()=>1+Count(50,60,70,80),"AstrumDeusBody","AstrumDeusTail");
        astrum=cal.Find<ModNPC>("AstrumDeusHead").Type;
        Add(cal,"StormWeaverHead",()=>Main.zenithWorld ? ZenithStormSize() : 1+Count(30,40,50,60),
            "StormWeaverBody","StormWeaverTail");
        var weaver=cal.Find<ModNPC>("StormWeaverHead");
        storm=weaver.Type;
        // In Zenith this AI recounts every empty slot at the first update.
        // Use the amount actually admitted, excluding other pending chains.
        MonoModHooks.Modify(weaver.GetType().GetMethod("AI"), il => {
            var cursor=new ILCursor(il);
            if (!cursor.TryGotoNext(MoveType.After,i=>i.MatchLdcI4(20),i=>i.MatchSub()))
                throw new InvalidOperationException("StormWeaverHead.AI: missing Zenith length");
            cursor.Emit(OpCodes.Ldarg_0);
            cursor.EmitDelegate<Func<int,ModNPC,int>>((vanilla,head)=>{
                foreach (var p in pending)
                    if (ReferenceEquals(p.Head,head.NPC)) return p.Remaining;
                return vanilla;
            });
        });
        Add(cal,"DesertScourgeHead",()=>2+Count(15,18,21,24)*(Main.getGoodWorld?3:1),
            "DesertScourgeBody","DesertScourgeTail");
        Add(cal,"AquaticScourgeHead",()=>Main.zenithWorld?25:1+Count(30,35,40,80),
            "AquaticScourgeBody","AquaticScourgeBodyAlt","AquaticScourgeTail");
        Add(cal,"DesertNuisanceHead",()=>Main.getGoodWorld?18:10,"DesertNuisanceBody","DesertNuisanceTail");
        Add(cal,"DesertNuisanceHeadYoung",()=>Main.getGoodWorld?18:10,"DesertNuisanceBodyYoung","DesertNuisanceTailYoung");
        Add(cal,"PrimordialWyrmHead",()=>42,"PrimordialWyrmBody","PrimordialWyrmBodyAlt","PrimordialWyrmTail");
        Add(cal,"EidolonWyrmHead",()=>42,"EidolonWyrmBody","EidolonWyrmBodyAlt","EidolonWyrmTail");
        Add(cal,"PerforatorHeadLarge",()=>Death()?28:Main.expertMode?22:16,"PerforatorBodyLarge","PerforatorTailLarge");
        Add(cal,"PerforatorHeadMedium",()=>Main.getGoodWorld?22:Death()?16:Main.expertMode?14:12,
            "PerforatorBodyMedium","PerforatorTailMedium");
        Add(cal,"PerforatorHeadSmall",()=>Death()?10:Main.expertMode?8:6,"PerforatorBodySmall","PerforatorTailSmall");
        // 52 segments and 12 pairs of arms.
        Add(cal,"SepulcherHead",()=>77,"SepulcherBody","SepulcherBodyEnergyBall","SepulcherArm","SepulcherTail");
    }

    int ZenithStormSize() {
        int free=0;
        for (int i=1;i<Cap;i++) if (!Main.npc[i].active) free++;
        return free-Prune()-20;
    }

    // Only positive slots can be links. Many AIs use zero as "not spawned".
    static bool Enough(int required, int start=1) {
        for (int i=start; i<Cap; i++)
            if (!Main.npc[i].active && --required==0) return true;
        return false;
    }

    // This is inside NPC.NewNPC, after any resident suspension hooks have
    // actually freed slots, but before SetDefaults, OnSpawn or network effects.
    // The allocator returns -1 on failure. NewNPC maps that to the public 999.
    int Allocate(On_NPC.orig_GetAvailableNPCSlot orig, int type, int start) {
        if ((uint)start>=Cap) return -1;
        if (pending.Count>0 && Main.netMode!=NetmodeID.MultiplayerClient) {
            bool usesZero=start==0 && !Main.npc[0].active &&
                (type<0 || !NPCID.Sets.SpawnFromLastEmptySlot[type]);
            if (!usesZero && !Enough(Prune()+1)) return -1;
        }
        return orig(type,start);
    }

    int Prune() {
        int held=0;
        for (int i=pending.Count-1; i>=0; i--) {
            var p=pending[i];
            // Null while orig is creating the head. Other OnSpawn callbacks
            // may reenter NewNPC before orig returns.
            if (p.Head!=null && (!p.Head.active || (uint)p.Head.whoAmI>=Cap || !ReferenceEquals(Main.npc[p.Head.whoAmI],p.Head) ||
                (p.SplitMargin==0 && unchecked(Main.GameUpdateCount-p.LastSpawn)>60) ||
                (p.SplitMargin>0 && p.Head.type!=astrum))) pending.RemoveAt(i);
            else held+=p.Remaining;
        }
        return held;
    }

    public override void PostUpdateNPCs() {
        if (pending.Count>0) Prune();
    }

    int Spawn(On_NPC.orig_NewNPC orig, IEntitySource source, int x, int y, int type,
        int start, float ai0, float ai1, float ai2, float ai3, int target) {
        int Original(int from) => orig(source,x,y,type,from,ai0,ai1,ai2,ai3,target);
        if (Main.netMode==NetmodeID.MultiplayerClient || !NineNpcs.Ready)
            return Original(start);

        int held=Prune();
        Pending chain=null;
        if (held>0 && source is EntitySource_Parent { Entity: NPC parent }) {
            foreach (var p in pending)
                if (p.Remaining>0 && p.Members.Contains(parent) && Array.IndexOf(p.Family.Children,type)>=0) {
                    chain=p;
                    break;
                }
        }
        // GetAvailableNPCSlot uses !=, not <. Out-of-range starts otherwise
        // walk off the array. Only known child requests may wrap around.
        if (chain==null && (uint)start>=Cap) return Cap;
        bool root=chain==null;
        if (root) {
            if (!heads.TryGetValue(type,out var family)) return Original(start);
            int size=family.Size();
            if (type==storm && size<3) return Cap;
            int margin=0;
            if (type==astrum) {
                // The old head is still active as Calamity frees the bodies
                // and creates two shorter worms (ten in Zenith). Keep one
                // extra seat per new head until the transition begins.
                if (source is EntitySource_Parent { Entity: NPC previous } && previous.type==astrum) {
                    pending.RemoveAll(p=>ReferenceEquals(p.Head,previous));
                    held=Prune();
                    size=1+(size-1)/(Main.zenithWorld?10:2);
                }
                else margin=Main.zenithWorld?10:2;
            }
            if (source is EntitySource_BossSpawn && start>1 && !Enough(held+size+margin,start)) start=1;
            chain=new Pending(family,size+margin-1) { SplitMargin=margin };
            pending.Add(chain);
        }
        else chain.Remaining--;

        bool success=false;
        try {
            // Keep the preferred search direction whenever possible. A high
            // head or another summon may leave all usable holes below Start.
            bool reverse=NPCID.Sets.SpawnFromLastEmptySlot[type];
            // Reverse searches exclude Start. Include slot 1 but never 0.
            if (start<=0 || start>=Cap || !Enough(1,reverse?start+1:start)) start=reverse?0:1;
            int slot=Original(start);
            if ((uint)slot>=Cap || !Main.npc[slot].active || Main.npc[slot].type!=type) return slot;
            var npc=Main.npc[slot];
            if (root) chain.Head=npc;
            chain.Members.Add(npc);
            chain.LastSpawn=Main.GameUpdateCount;
            success=true;
            return slot;
        }
        finally {
            if (!success && !root) chain.Remaining++;
            if ((!success && root) || chain.Remaining==0) pending.Remove(chain);
        }
    }
}
