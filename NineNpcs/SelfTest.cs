using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace NineNpcs;

internal static class SelfTest {
    internal static void Assert(bool condition, string message) {
        if (!condition) throw new InvalidDataException(message);
    }

    static void CheckMods(Mod owner) {
        for (int i = 0; i < NineNpcs.Limit; i++) {
            var n = Main.npc[i];
            using var packet=owner.GetPacket();
            var stream=packet.BaseStream;
            using var reader=new BinaryReader(stream, System.Text.Encoding.UTF8, true);
            long start=stream.Position;
            if (ModLoader.TryGetMod("CalamityMod", out var c)) {
                var module = c.Code.ManifestModule;
                module.ResolveMethod(0x060002e3).Invoke(null, new object[]{ packet, n });
                Assert(stream.Position == start+2,"Calamity packet width");
                stream.Position = start;
                var decoded=module.ResolveMethod(0x060002e8).Invoke(null,new object[]{ reader, true });
                Assert(ReferenceEquals(decoded,n) && stream.Position==stream.Length, "Calamity decode " + i);
            }
            if (ModLoader.TryGetMod("ThoriumMod",out var t)) {
                var module=t.Code.ManifestModule;
                start=stream.Position;
                module.ResolveMethod(0x0600011c).Invoke(null, new object[]{ packet, n, 3f, true, 0f, false, 0f, false, 0f, false });
                stream.Position=start;
                object[] args={reader,null};
                bool ok=(bool)module.ResolveMethod(0x0600011b).Invoke(null,args);
                Assert(ok && ReferenceEquals(args[1],n) && stream.Position==stream.Length, "Thorium decode " + i);
            }
        }
        owner.Logger.Info("Packet checks OK for loaded mod helpers, 999 slots");
    }

    // The second headless process starts with completely empty slots.
    // Only the framed SyncNPC payload crosses the process boundary.
    const string Frames = "NineNpcs.SyncNPC.bin";
    // Test harness only. A listener exists solely under the explicit CI gates
    // in PostSetupRecipes. The normal mod uses tML's transport exclusively.
    static Stream OpenFrames(bool receive) {
        string rendezvous = Environment.GetEnvironmentVariable("NINENPCS_TEST_PORT_FILE");
        if (string.IsNullOrEmpty(rendezvous)) {
            string path = Path.Combine(Main.SavePath, Frames);
            return receive ? File.OpenRead(path) : new FileStream(path, FileMode.CreateNew);
        }
        Socket socket;
        if (receive) {
            socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            socket.Connect(IPAddress.Loopback, int.Parse(File.ReadAllText(rendezvous)));
        }
        else {
            using var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start(1);
            File.WriteAllText(rendezvous, ((IPEndPoint)listener.LocalEndpoint).Port.ToString());
            socket = listener.AcceptSocket();
        }
        socket.ReceiveTimeout = socket.SendTimeout = 30000;
        return new BufferedStream(new NetworkStream(socket, true));
    }
    static void Replay(Mod owner) {
        Main.netMode = 1;
        using var reader = new BinaryReader(OpenFrames(true));
        Assert(Compatibility.Matches(reader), "Server and client NPC configurations differ");
        var incoming = new MessageBuffer { whoAmI = 256 };
        for (int i=0; i<NineNpcs.Limit; i++) {
            int length=reader.ReadUInt16();
            Assert(length>=10 && length<=incoming.readBuffer.Length,"SyncNPC length");
            reader.BaseStream.ReadExactly(incoming.readBuffer,2,length-2);
            incoming.GetData(2,length-2,out int kind);
            var n=Main.npc[i];
            int type=i==998 ? 4 : 1;
            if (i==996 && ModLoader.TryGetMod("CalamityMod",out var c)) type=c.Find<ModNPC>("Crabulon").Type;
            if (i==997 && ModLoader.TryGetMod("ThoriumMod",out var t)) type=t.Find<ModNPC>("LichHeadless").Type;
            Assert(kind==23 && n.active && n.whoAmI==i && n.type==type && n.target==300+i && n.life>0,
                $"SyncNPC replay slot {i}, type={n.type}, target={n.target}");
        }
        Assert(reader.BaseStream.ReadByte()==-1 && !Main.npc[NineNpcs.Limit].active, "Unconsumed records");
        owner.Logger.Info("REPLAY PASSED: 999 NPCs reconstructed from server frames");
    }

    static void CheckNativeSync(Mod owner) {
        using var frames = new BinaryWriter(OpenFrames(false));
        Compatibility.Write(frames);
        var old = NetMessage.buffer;
        int previous = Main.netMode;
        var outgoing = new MessageBuffer { whoAmI = 256 };
        var incoming = new MessageBuffer { whoAmI = 256 };
        try {
            NetMessage.buffer=new MessageBuffer[257];
            Array.Fill(NetMessage.buffer, outgoing);
            for (int i = 0; i < NineNpcs.Limit; i++) {
                Main.netMode = 2;
                NPC source=Main.npc[i];
                source.target=300+i;
                NetMessage.SendData(23,number:i);
                int length=BitConverter.ToUInt16(outgoing.writeBuffer,0);
                Assert(length>=10 && outgoing.writeBuffer[2]==23 && BitConverter.ToUInt16(outgoing.writeBuffer,3)==i, "SyncNPC encode " + i);
                frames.Write(outgoing.writeBuffer,0,length);
                Array.Copy(outgoing.writeBuffer,incoming.readBuffer,length);
                Main.npc[i]=new NPC { whoAmI=i };
                Main.netMode = 1;
                incoming.GetData(2,length-2,out int kind);
                var actual=Main.npc[i];
                Assert(kind==23 && actual.active && actual.type==source.type && actual.target==source.target && actual.life==source.life,
                    "SyncNPC decode " + i);
                Main.npc[i]=source;
            }
        }
        finally { Main.netMode=previous; NetMessage.buffer=old; }
        owner.Logger.Info("SyncNPC packet checks OK, 999 slots");
    }

    internal static void Run(Mod owner) {
        NineNpcs.Check();
        var original = Main.npc;
        int net = Main.netMode;
        try {
            Main.npc = new NPC[NineNpcs.Limit + 1];
            for (int i=0; i<Main.npc.Length; i++) Main.npc[i] = new NPC { whoAmI = i };
            if (Environment.GetEnvironmentVariable("NINENPCS_REPLAY")=="1") {
                Replay(owner);
                return;
            }
            var source = new EntitySource_Misc("NineNpcsTest");
            Main.netMode = 2;
            WormTests.Run(owner);
            int Spawn(int type) => NPC.NewNPC(source, 1600, 1600, type);
            for (int i=0; i<NineNpcs.Limit; i++) {
                int slot = Spawn(i == 998 ? 4 : 1);
                Assert(slot==i && Main.npc[i].active && Main.npc[i].whoAmI==i, $"NewNPC {i} -> {slot}");
            }
            Assert(Spawn(1)==999 && !Main.npc[999].active, "Spawn beyond capacity");
            Assert(Main.npc[998].boss && NPC.FindFirstNPC(4)==998 && NPC.CountNPCS(1)==998, "Boss lookup");
            int active = 0;
            foreach (NPC n in Main.ActiveNPCs) active++;
            Assert(active==999, $"Main.ActiveNPCs count {active}");
            foreach (int i in new[]{199,200,201,255,256,512,998}) {
                Main.npc[0].target = Main.npc[i].WhoAmIToTargettingIndex;
                // Reflection forces the two real engine entry points even when this test was JITed before Load.
                bool valid = (bool)typeof(NPC).GetProperty(nameof(NPC.HasNPCTarget)).GetValue(Main.npc[0]);
                int translated=(int)typeof(NPC).GetProperty(nameof(NPC.TranslatedTargetIndex)).GetValue(Main.npc[0]);
                Assert(valid && translated == i && Network.Translate(Main.npc[0]) == i, $"NPC.target {i} -> {translated}");
            }
            foreach (var (modName, name, slot) in new[] { ("CalamityMod", "Crabulon", 996), ("ThoriumMod", "LichHeadless", 997) }) {
                if (!ModLoader.TryGetMod(modName, out var mod)) continue;
                int type = mod.Find<ModNPC>(name).Type;
                Main.npc[slot].active = false;
                Assert(Spawn(type)==slot && Main.npc[slot].type==type && Main.npc[slot].boss, $"{modName}/{name} in slot {slot}");
                owner.Logger.Info($"{modName}/{name} active in slot {slot}");
            }
            Assert(Projectile.perIDStaticNPCImmunity.All(row=>row.Length==999), "Static immunity");
            var shot = new Projectile();
            Assert(shot.localNPCImmunity.Length==999 && new Player().meleeNPCHitCooldown.Length==999, "Entity arrays");
            CheckMods(owner);
            NetworkTests.Run(owner);
            CheckNativeSync(owner);
            owner.Logger.Info("SELFTEST PASSED: 999 NPCs, boss at 998, overflow sentinel, targeting");
        }
        finally { Main.npc = original; Main.netMode = net; }
    }
}
