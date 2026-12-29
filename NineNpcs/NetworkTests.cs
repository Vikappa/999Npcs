using System;
using System.IO;
using System.Linq;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using static NineNpcs.SelfTest;

namespace NineNpcs;

// Called only by the isolated -testservermodloading harness.
internal static class NetworkTests {
    const int Cap = NineNpcs.Limit;

    internal static void Run(Mod owner) {
        TestFrames();
        TestKeys();
        if (ModLoader.TryGetMod("CalamityMod", out var c)) TestCalamity(c);
        if (ModLoader.TryGetMod("ThoriumMod", out var t)) TestThorium(t);
        owner.Logger.Info("Network boundary checks OK: sentinel, damage, minion target, player hurt/death, projectile cooldown, loaded mod ExtraAI");
    }

    // Reconstruct a real worm in an empty range, in join order, without
    // relying on the server's previously initialized NPCs on the reader side.
    internal static void TestChain(int start, int count) {
        var old = NetMessage.buffer;
        var server = Main.npc;
        int mode = Main.netMode;
        var sender = new MessageBuffer { whoAmI = 256 };
        var receiver = new MessageBuffer { whoAmI = 256 };
        var client = (NPC[])server.Clone();
        for (int i=start; i<start+count; i++) client[i] = new NPC { whoAmI = i };
        try {
            NetMessage.buffer = new MessageBuffer[257];
            Array.Fill(NetMessage.buffer, sender);
            for (int i=start; i<start+count; i++) {
                Main.npc = server;
                Main.netMode = NetmodeID.Server;
                NetMessage.SendData(MessageID.SyncNPC, number:i);
                int length = BitConverter.ToUInt16(sender.writeBuffer, 0);
                Assert(length > 3 && sender.writeBuffer[2] == MessageID.SyncNPC &&
                    BitConverter.ToUInt16(sender.writeBuffer, 3) == i, "Missing segment packet " + i);
                Array.Copy(sender.writeBuffer, receiver.readBuffer, length);
                Main.npc = client;
                Main.netMode = NetmodeID.MultiplayerClient;
                receiver.GetData(2, length-2, out int type);
                Assert(type == MessageID.SyncNPC && client[i].active && client[i].type == server[i].type &&
                    client[i].whoAmI == i && client[i].ai.SequenceEqual(server[i].ai), "Segment sync " + i);
            }
        }
        finally {
            Main.npc = server;
            Main.netMode = mode;
            NetMessage.buffer = old;
        }
    }

    static void TestFrames() {
        var old = NetMessage.buffer;
        var outgoing = new MessageBuffer { whoAmI = 256 };
        try {
            NetMessage.buffer = new MessageBuffer[257];
            Array.Fill(NetMessage.buffer, outgoing);
            NetMessage.SendData(MessageID.SyncNPC, number:Cap-1);
            Assert(outgoing.writeBuffer[2] == MessageID.SyncNPC &&
                BitConverter.ToUInt16(outgoing.writeBuffer, 3) == Cap-1, "Last legal SyncNPC");
            var incoming = new MessageBuffer { whoAmI = 256 };
            int length = BitConverter.ToUInt16(outgoing.writeBuffer, 0);
            Array.Copy(outgoing.writeBuffer, incoming.readBuffer, length);
            BitConverter.TryWriteBytes(incoming.readBuffer.AsSpan(3), (ushort)Cap);
            Main.netMode = NetmodeID.MultiplayerClient;
            incoming.GetData(2, length - 2, out _);
            Main.netMode = NetmodeID.Server;
            Assert(!Main.npc[Cap].active, "Received SyncNPC activated sentinel");
            Array.Clear(outgoing.writeBuffer);
            foreach (int slot in new[] { -1, Cap, Cap+1 }) {
                NetMessage.SendData(MessageID.SyncNPC, number:slot);
                Assert(BitConverter.ToUInt16(outgoing.writeBuffer, 0) == 0, "Invalid SyncNPC emitted " + slot);
            }
            TestCombat(outgoing.writeBuffer);
        }
        finally { NetMessage.buffer = old; }

        var filter = ModContent.GetInstance<MimicSync>();
        bool Blocked(byte kind, params byte[] payload) {
            using var stream = new MemoryStream(payload);
            var reader = new BinaryReader(stream);
            bool blocked = filter.HijackGetData(ref kind, ref reader, 256);
            Assert(stream.Position == 0, "Packet reader moved");
            return blocked;
        }
        foreach (byte kind in new byte[] { MessageID.SyncNPC, MessageID.DamageNPC, MessageID.AddNPCBuff,
            MessageID.NPCBuffs, MessageID.UniqueTownNPCInfoSyncRequest, MessageID.BugCatching,
            MessageID.SyncExtraValue, MessageID.TeleportNPCThroughPortal, MessageID.RequestNPCBuffRemoval }) {
            foreach (ushort slot in new ushort[] { 0, 199, 200, 255, 256, Cap-1, Cap, Cap+1, ushort.MaxValue })
                Assert(Blocked(kind, BitConverter.GetBytes(slot)) == (slot >= Cap), $"Packet {kind} slot {slot}");
            Assert(Blocked(kind, 1), "Truncated NPC key");
        }
        Assert(!Blocked(MessageID.SpawnBossUseLicenseStartEvent, 255, 255), "Non-slot packet blocked");
    }

    static void TestCombat(byte[] frame) {
        const int head = Cap - 2, segment = Cap - 1;
        var oldHead = Main.npc[head];
        var oldSegment = Main.npc[segment];
        var oldTarget = Main.player[0].MinionAttackTargetNPC;
        int mode = Main.netMode;
        var incoming = new MessageBuffer { whoAmI = 256 };
        void Replay(int type) {
            int length = BitConverter.ToUInt16(frame, 0);
            Assert(length > 3 && frame[2] == type, "Missing combat packet " + type);
            Array.Copy(frame, incoming.readBuffer, length);
            Main.netMode = NetmodeID.MultiplayerClient;
            incoming.GetData(2, length-2, out int decoded);
            Assert(decoded == type, "Combat packet type " + type);
            Main.netMode = NetmodeID.Server;
        }
        try {
            // Use isolated vanilla instances and the same realLife relationship as a worm.
            foreach (int slot in new[] { head, segment }) {
                var npc = Main.npc[slot] = new NPC { whoAmI = slot };
                npc.SetDefaults(NPCID.BlueSlime);
                npc.active = true;
                npc.life = npc.lifeMax = 100;
            }
            Main.npc[segment].realLife = head;
            int lowLife = Main.npc[segment & 255].life;
            var hit = new NPC.HitInfo { Damage = 7, SourceDamage = 7, DamageType = DamageClass.Generic, HideCombatText = true };
            NetMessage.SendStrikeNPC(Main.npc[segment], in hit);
            Replay(MessageID.DamageNPC);
            Assert(Main.npc[segment].life == 93 && Main.npc[head].life == 93 && Main.npc[segment & 255].life == lowLife,
                "Segmented damage applied to wrong NPC");
            Main.player[0].MinionAttackTargetNPC = segment;
            NetMessage.SendData(MessageID.MinionAttackTargetUpdate, number:0);
            Main.player[0].MinionAttackTargetNPC = -1;
            Replay(MessageID.MinionAttackTargetUpdate);
            Assert(Main.player[0].MinionAttackTargetNPC == segment, "Minion target truncated");
            var reason = PlayerDeathReason.ByNPC(segment);
            NetMessage.SendPlayerHurt(0, new Player.HurtInfo { Damage = 7, SourceDamage = 7, DamageSource = reason });
            using var reader = new BinaryReader(new MemoryStream(frame));
            reader.BaseStream.Position = 6; // length, message type, marker, player, flags
            Assert(frame[2] == MessageID.PlayerHurtV2 && PlayerDeathReason.FromReader(reader).SourceNPCIndex == segment, "Hurt source truncated");
            NetMessage.SendPlayerDeath(0, reason, 7, 1, false);
            reader.BaseStream.Position = 4; // length, message type, player
            Assert(frame[2] == MessageID.PlayerDeathV2 && PlayerDeathReason.FromReader(reader).SourceNPCIndex == segment, "Death source truncated");
            var shot = new Projectile();
            shot.localNPCImmunity[segment] = 10;
            shot.ResetLocalNPCHitImmunity();
            Assert(shot.localNPCImmunity[segment] == 0, "Projectile cooldown not reset");
        }
        finally {
            Main.npc[head] = oldHead;
            Main.npc[segment] = oldSegment;
            Main.player[0].MinionAttackTargetNPC = oldTarget;
            Main.netMode = mode;
        }
    }

    static void TestKeys() {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        using var reader = new BinaryReader(stream);
        Network.WriteNpc(writer, null);
        Network.WriteKey(writer, Cap);
        writer.Write(ushort.MaxValue);
        Network.WriteKey(writer, Cap-1);
        writer.Write((byte)254);
        stream.Position = 0;
        Assert(Network.ReadNpc(reader, false) == null, "Null NPC");
        Assert(!Network.TryReadSlot(reader, out _) && !Network.TryReadSlot(reader, out _), "Invalid required NPC slot accepted");
        Assert(Network.ReadIllusion(reader, 2).SequenceEqual(new[] {Cap-1, 254}) &&
            stream.Position == stream.Length, "Illusion NPC / player widths");
    }

    static void TestCalamity(Mod mod) {
        var module = mod.Code.ManifestModule;
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        using var reader = new BinaryReader(stream);
        module.ResolveMethod(0x060002e3).Invoke(null, new object[] { writer, null });
        stream.Position = 0;
        Assert(stream.Length == 2 && reader.ReadUInt16() == Cap, "Calamity null key");
        stream.Position = 0;
        Assert(module.ResolveMethod(0x060002e8).Invoke(null, new object[] { reader, false }) == null,
            "Calamity null decode");
        long offset = stream.Position;
        var instance = Main.npc[996].ModNPC;
        module.ResolveMethod(0x060002e2).Invoke(null, new object[] { writer, instance });
        stream.Position = offset;
        var generic = ((System.Reflection.MethodInfo)module.ResolveMethod(0x060002e6)).MakeGenericMethod(instance.GetType());
        Assert(ReferenceEquals(generic.Invoke(null, new object[] { reader, true }), instance) &&
            stream.Position == stream.Length, "Calamity generic ReadModNPC");

        // Exercise the real BrainOfCthulhuAI ExtraAI methods, including the
        // fields preceding the attack list.
        var send = module.ResolveMethod(0x0600351a);
        var receive = module.ResolveMethod(0x0600351b);
        object Brain() {
            var obj = Activator.CreateInstance(send.DeclaringType);
            var npc = new NPC();
            npc.ai[0] = 3; // CreeperSwipes
            send.DeclaringType.GetProperty("NPC").SetValue(obj, npc);
            return obj;
        }
        var source = Brain();
        var destination = Brain();
        Network.AttackList(source).AddRange(Enumerable.Range(0, Cap));
        long start = stream.Position;
        send.Invoke(source, new object[] { null, writer });
        stream.Position = start;
        receive.Invoke(destination, new object[] { null, reader });
        Assert(stream.Position == stream.Length && Network.AttackList(destination).SequenceEqual(Enumerable.Range(0, Cap)),
            "Calamity Brain ExtraAI indices and length");
    }

    static void TestThorium(Mod mod) {
        foreach (string name in new[] { "CorpsePetal", "CorpseWeed" }) {
            var type = mod.Find<ModNPC>(name).GetType();
            var source = (ModNPC)Activator.CreateInstance(type);
            var destination = (ModNPC)Activator.CreateInstance(type);
            Assert(Network.GetParent(source) == Cap, name + " initial parent");
            foreach (int slot in new[] { 255, 256, Cap-1, Cap }) {
                Network.SetParent(source, slot);
                using var stream = new MemoryStream();
                using var writer = new BinaryWriter(stream);
                using var reader = new BinaryReader(stream);
                source.SendExtraAI(writer);
                stream.Position = 0;
                destination.ReceiveExtraAI(reader);
                Assert(stream.Position == stream.Length && Network.GetParent(destination) == slot,
                    $"Thorium {name} parent {slot}");
            }
        }
    }
}
