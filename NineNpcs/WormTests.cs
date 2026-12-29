using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using static NineNpcs.SelfTest;

namespace NineNpcs;

// Isolated test process only. Drive the real NPC.AI, not a mock allocator.
internal static class WormTests {
    const int Cap = NineNpcs.Limit;
    static readonly IEntitySource Source = new EntitySource_Misc("NineNpcsTest");

    static void Fill(int free) {
        for (int i = 0; i <= Cap; i++)
            Main.npc[i] = new NPC { whoAmI=i, active=i<Cap-free, type=NPCID.BlueSlime };
    }

    static int Spawn(int type, int start=1) => NPC.NewNPC(Source,6400,3200,type,start,Target:0);

    static void CheckChain(int first, int count, int tail) {
        int current=first;
        for (int k=1; k<count; k++) {
            var n=Main.npc[current];
            int next=(int)n.ai[0];
            Assert(next>0 && next<Cap && Main.npc[next].active && Main.npc[next].ai[1]==current,
                $"Chain link {current} -> {next} at {k}/{count}");
            current=next;
        }
        Assert(Main.npc[current].type==tail && Main.npc[current].ai[0]==0, $"Expected tail at {current}");
        Assert(!Main.npc[Cap].active && Main.npc[Cap].ai.All(v=>v==0) && Main.npc[Cap].realLife==-1, "Sentinel written");
    }

    static void Drive(int slot, int count) {
        // Most worms create all parts in one call. EoW grows from each newly created body.
        for (int step=0; step<count-1; step++) {
            var npc=Main.npc[slot];
            if (npc.ai[0]==0) npc.AI();
            slot=(int)npc.ai[0];
            Assert(slot>0 && slot<Cap, $"Missing link from {npc.whoAmI} to {slot}, step {step}/{count}");
        }
    }

    static void Trial(Mod owner, string name, int head, int tail, int count) {
        Fill(count-1);
        var original=Main.npc.ToArray();
        NPC.SpawnBoss(6400,3200,head,0);
        Assert(Main.npc.SequenceEqual(original) && !Main.npc[Cap].active, name+" partial spawn when short by one");

        Fill(count);
        int start=Cap-count;
        int first=Spawn(head);
        Assert(first==start, name+" head "+first);
        Assert(Spawn(NPCID.GreenSlime)==Cap, name+" reservation was stolen");
        Drive(first,count);
        CheckChain(first,count,tail);
        NetworkTests.TestChain(start,count);
        Assert(Main.npc.Take(start).All(n=>n.active && n.type==NPCID.BlueSlime) &&
               Main.npc.Take(Cap).All(n=>n.active), name+" damaged population");
        owner.Logger.Info($"CHAIN PASSED {name} mode={Main.GameMode} {count} parts, slots {start}..998");
    }

    internal static void Run(Mod owner) {
        bool menu=Main.gameMenu, daylight=Main.dayTime;
        int mode=Main.GameMode;
        double surface=Main.worldSurface;
        var player=Main.player[0];
        var slots=Main.npc;
        try {
            Main.gameMenu=false;
            Main.dayTime=false;
            Main.worldSurface=300; // Player at Y=200 tiles, inside Aquatic Scourge's surface band.
            Main.npc=new NPC[Cap+1];
            Main.player[0]=new Player { whoAmI=0, active=true, position=new Vector2(6400,3200), ZoneCorrupt=true };
            foreach(int difficulty in new[]{0,1,2}) {
                Main.GameMode=difficulty;
                Trial(owner,"EaterOfWorlds",NPCID.EaterofWorldsHead,NPCID.EaterofWorldsTail,difficulty==0?67:72);
            }
            Main.GameMode=0;
            Trial(owner,"Destroyer",NPCID.TheDestroyer,NPCID.TheDestroyerTail,82);
            if (ModLoader.TryGetMod("CalamityMod",out var c)) {
                int Id(string name) => c.Find<ModNPC>(name).Type;
                Trial(owner,"DevourerOfGods",Id("DevourerofGodsHead"),Id("DevourerofGodsTail"),102);
                Trial(owner,"DesertScourge",Id("DesertScourgeHead"),Id("DesertScourgeTail"),17);
                CalamitySpawns.Test(c);
                Trial(owner,"StormWeaver",Id("StormWeaverHead"),Id("StormWeaverTail"),31);
                Trial(owner,"AquaticScourge",Id("AquaticScourgeHead"),Id("AquaticScourgeTail"),31);
                Trial(owner,"Thanatos",Id("ThanatosHead"),Id("ThanatosTail"),102);
                TestAstrum(owner,Id("AstrumDeusHead"),Id("AstrumDeusTail"));
            }
            if (ModLoader.TryGetMod("ThoriumMod",out var t)) {
                int Id(string name) => t.Find<ModNPC>(name).Type;
                Trial(owner,"FrostWurm",Id("FrostWurmHead"),Id("FrostWurmTail"),24);
                Trial(owner,"VoltEel",Id("VoltEelHead"),Id("VoltEelTail"),18);
                Trial(owner,"Moray",Id("MorayHead"),Id("MorayTail"),9);
            }
            Fill(67+82);
            int eater=Spawn(NPCID.EaterofWorldsHead);
            int mech=Spawn(NPCID.TheDestroyer);
            Assert(eater==850 && mech==851 && Spawn(NPCID.EaterofWorldsHead)==Cap,"Double booking");
            Drive(mech,82);
            Drive(eater,67);
            CheckChain(eater,67,NPCID.EaterofWorldsTail);
            CheckChain(mech,82,NPCID.TheDestroyerTail);

            Fill(67);
            int last=Spawn(NPCID.EaterofWorldsHead,998);
            Assert(last==998,"High starting index ignored");
            Drive(last,67);
            CheckChain(last,67,NPCID.EaterofWorldsTail);
            Fill(67);
            CheckDespawn();
            Fill(67);
            Main.npc[0].active=false;
            int zeroTest=Spawn(NPCID.EaterofWorldsHead);
            Assert(Spawn(NPCID.GreenSlime,0)==0,"Unused zero slot lost");
            Drive(zeroTest,67);
            CheckChain(zeroTest,67,NPCID.EaterofWorldsTail);
            Assert(Spawn(NPCID.GreenSlime,-1)==Cap && Spawn(NPCID.GreenSlime,Cap+5)==Cap, "Invalid start");
            owner.Logger.Info("WORMS PASSED: insufficient capacity, exact fit, interleaved summons, wrap and despawn");
        }
        finally {
            Main.npc=slots;
            Main.player[0]=player;
            Main.GameMode=mode;
            Main.gameMenu=menu;
            Main.dayTime=daylight;
            Main.worldSurface=surface;
        }

        static void CheckDespawn() {
            int id=Spawn(NPCID.EaterofWorldsHead);
            Assert(id<Cap,"Missing despawn test head");
            Main.npc[id].active=false;
            Assert(Spawn(NPCID.EaterofWorldsHead)==id,"Stale reservation");
            Main.npc[id].active=false;
        }
    }

    static void TestAstrum(Mod owner,int head,int tail) {
        Fill(52);
        Assert(Spawn(head)==Cap,"Astrum missing split margin");
        Fill(53);
        int first=Spawn(head);
        Assert(first==946,"Astrum head");
        Drive(first,51);
        CheckChain(first,51,tail);
        NetworkTests.TestChain(first,51);
        Assert(Spawn(NPCID.BlueSlime)==Cap,"Astrum split slots were stolen");
        var root=Main.npc[first];
        root.life=root.lifeMax/3;
        for (int tick=0;tick<185 && root.life>0;tick++) root.AI();
        int[] heads=Main.npc.Where(n=>n.active && n.type==head && n!=root).Select(n=>n.whoAmI).ToArray();
        Assert(heads.Length==2,"Astrum split heads "+heads.Length);
        foreach (int slot in heads) {
            Drive(slot,26);
            CheckChain(slot,26,tail);
        }
        Assert(Main.npc.Take(Cap).All(n=>n.active),"Astrum split population");
        owner.Logger.Info("ASTRUM PASSED: 51 parts and split into two chains of 26");
    }
}
