using System;
using System.IO;
using Microsoft.Xna.Framework;
using SrTerraria.Content.Items;
using SrTerraria.Content.Tiles;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace SrTerraria;

/// <summary>
/// Entry point and server-safe multiplayer packet dispatcher for Shattered Realms v1.0.0.
/// Enforces per-packet exact lengths, server cooldowns, whoAmI validation, and zero client-trusted item spawning.
/// </summary>
public sealed class SrTerraria : Mod
{
    public const byte PacketCastRuneStaff = 1;
    public const byte PacketCastRuneStaffFx = 2;
    public const byte PacketPhoenixBurstFx = 3;
    public const byte PacketTablePulse = 4;
    public const byte PacketTablePulseFx = 5;

    public const byte StaffFlame = 1;
    public const byte StaffFrost = 2;
    public const byte StaffWall = 3;
    public const byte StaffVine = 4;
    public const byte StaffRift = 5;

    private const float MaxCastRangePixels = 960f;
    private const float MaxTableInteractPixels = 256f;
    private const ulong StaffCastCooldownTicks = 15UL;
    private const ulong TablePulseCooldownTicks = 30UL;

    private static ulong[]? _lastStaffCastTick;
    private static ulong[]? _lastTablePulseTick;

    public static SrTerraria? Instance { get; private set; }

    public override void Load()
    {
        Instance = this;
        _lastStaffCastTick = new ulong[Main.maxPlayers];
        _lastTablePulseTick = new ulong[Main.maxPlayers];
    }

    public override void Unload()
    {
        SrTerrariaConfig.ClearInstance();
        SrTerrariaClientConfig.ClearInstance();
        _lastStaffCastTick = null;
        _lastTablePulseTick = null;
        Instance = null;
    }

    /// <summary>
    /// Sends a client-captured cursor target to the server for authoritative rune execution.
    /// </summary>
    public static void SendStaffCast(byte staffId, Vector2 targetWorld)
    {
        if (Instance is null || Main.netMode != NetmodeID.MultiplayerClient)
        {
            return;
        }

        ModPacket packet = Instance.GetPacket();
        packet.Write(PacketCastRuneStaff);
        packet.Write(staffId);
        packet.Write(targetWorld.X);
        packet.Write(targetWorld.Y);
        packet.Send();
    }

    /// <summary>
    /// Broadcasts visual dust FX to connected clients after authoritative server execution.
    /// </summary>
    public static void BroadcastStaffFx(byte staffId, Vector2 targetWorld)
    {
        if (Instance is null || Main.netMode != NetmodeID.Server)
        {
            return;
        }

        ModPacket packet = Instance.GetPacket();
        packet.Write(PacketCastRuneStaffFx);
        packet.Write(staffId);
        packet.Write(targetWorld.X);
        packet.Write(targetWorld.Y);
        packet.Send(toClient: -1);
    }

    /// <summary>
    /// Broadcasts Phoenix Ash ember-burst visual FX to connected clients after server verification.
    /// </summary>
    public static void BroadcastPhoenixBurstFx(Vector2 originWorld, int ignoreClient = -1)
    {
        if (Instance is null || Main.netMode != NetmodeID.Server)
        {
            return;
        }

        ModPacket packet = Instance.GetPacket();
        packet.Write(PacketPhoenixBurstFx);
        packet.Write(originWorld.X);
        packet.Write(originWorld.Y);
        packet.Send(toClient: -1, ignoreClient: ignoreClient);
    }

    /// <summary>
    /// Requests a server-validated holographic pulse on a placed Astral Sandbox Table.
    /// </summary>
    public static void SendTablePulse(int topLeftX, int topLeftY)
    {
        if (Instance is null || Main.netMode != NetmodeID.MultiplayerClient)
        {
            return;
        }

        if (topLeftX < short.MinValue || topLeftX > short.MaxValue || topLeftY < short.MinValue || topLeftY > short.MaxValue)
        {
            return;
        }

        ModPacket packet = Instance.GetPacket();
        packet.Write(PacketTablePulse);
        packet.Write((short)topLeftX);
        packet.Write((short)topLeftY);
        packet.Send();
    }

    private static void BroadcastTablePulseFx(short topLeftX, short topLeftY, int ignoreClient = -1)
    {
        if (Instance is null || Main.netMode != NetmodeID.Server)
        {
            return;
        }

        ModPacket packet = Instance.GetPacket();
        packet.Write(PacketTablePulseFx);
        packet.Write(topLeftX);
        packet.Write(topLeftY);
        packet.Send(toClient: -1, ignoreClient: ignoreClient);
    }

    public override void HandlePacket(BinaryReader reader, int whoAmI)
    {
        try
        {
            if (reader.BaseStream.CanSeek && reader.BaseStream.Length - reader.BaseStream.Position < 1)
            {
                return;
            }

            byte msgType = reader.ReadByte();
            switch (msgType)
            {
                case PacketCastRuneStaff:
                    HandleCastRuneStaffPacket(reader, whoAmI);
                    break;
                case PacketCastRuneStaffFx:
                    HandleCastRuneStaffFxPacket(reader);
                    break;
                case PacketPhoenixBurstFx:
                    HandlePhoenixBurstFxPacket(reader);
                    break;
                case PacketTablePulse:
                    HandleTablePulsePacket(reader, whoAmI);
                    break;
                case PacketTablePulseFx:
                    HandleTablePulseFxPacket(reader);
                    break;
            }
        }
        catch (EndOfStreamException)
        {
            // Ignore malformed truncated packets safely.
        }
    }

    private static bool HasRemainingBytes(BinaryReader reader, int exactRequired) =>
        !reader.BaseStream.CanSeek || (reader.BaseStream.Length - reader.BaseStream.Position) >= exactRequired;

    private static void HandleCastRuneStaffPacket(BinaryReader reader, int whoAmI)
    {
        if (!HasRemainingBytes(reader, 9))
        {
            return;
        }

        byte staffId = reader.ReadByte();
        float tx = reader.ReadSingle();
        float ty = reader.ReadSingle();

        if (Main.netMode != NetmodeID.Server || !float.IsFinite(tx) || !float.IsFinite(ty))
        {
            return;
        }

        if (whoAmI < 0 || whoAmI >= Main.maxPlayers)
        {
            return;
        }

        ulong now = Main.GameUpdateCount;
        if (_lastStaffCastTick != null && now >= _lastStaffCastTick[whoAmI] && now - _lastStaffCastTick[whoAmI] < StaffCastCooldownTicks)
        {
            return;
        }

        Player caster = Main.player[whoAmI];
        if (!caster.active || caster.dead || !HeldItemMatchesStaff(caster, staffId))
        {
            return;
        }

        var targetWorld = new Vector2(tx, ty);
        if (Vector2.Distance(caster.Center, targetWorld) > MaxCastRangePixels)
        {
            return;
        }

        if (_lastStaffCastTick != null)
        {
            _lastStaffCastTick[whoAmI] = now;
        }

        DispatchStaffEffect(staffId, caster, targetWorld, runLogic: true, runFx: false);
        BroadcastStaffFx(staffId, targetWorld);
    }

    private static void HandleCastRuneStaffFxPacket(BinaryReader reader)
    {
        if (!HasRemainingBytes(reader, 9))
        {
            return;
        }

        byte staffId = reader.ReadByte();
        float tx = reader.ReadSingle();
        float ty = reader.ReadSingle();

        if (Main.netMode != NetmodeID.MultiplayerClient || Main.dedServ || !float.IsFinite(tx) || !float.IsFinite(ty))
        {
            return;
        }

        if (staffId < StaffFlame || staffId > StaffRift)
        {
            return;
        }

        DispatchStaffEffect(staffId, Main.LocalPlayer, new Vector2(tx, ty), runLogic: false, runFx: true);
    }

    private static void HandlePhoenixBurstFxPacket(BinaryReader reader)
    {
        if (!HasRemainingBytes(reader, 8))
        {
            return;
        }

        float ox = reader.ReadSingle();
        float oy = reader.ReadSingle();

        if (Main.netMode != NetmodeID.MultiplayerClient || Main.dedServ || !float.IsFinite(ox) || !float.IsFinite(oy))
        {
            return;
        }

        var origin = new Vector2(ox, oy);
        for (int i = 0; i < 20; i++)
        {
            Dust.NewDust(origin - new Vector2(24f, 24f), 48, 48, DustID.Torch, Scale: 1.5f);
        }
    }

    private static void HandleTablePulsePacket(BinaryReader reader, int whoAmI)
    {
        if (!HasRemainingBytes(reader, 4))
        {
            return;
        }

        short tileX = reader.ReadInt16();
        short tileY = reader.ReadInt16();

        if (Main.netMode != NetmodeID.Server || whoAmI < 0 || whoAmI >= Main.maxPlayers)
        {
            return;
        }

        ulong now = Main.GameUpdateCount;
        if (_lastTablePulseTick != null && now >= _lastTablePulseTick[whoAmI] && now - _lastTablePulseTick[whoAmI] < TablePulseCooldownTicks)
        {
            return;
        }

        Player player = Main.player[whoAmI];
        if (!player.active || player.dead || !WorldGen.InWorld(tileX, tileY, 4))
        {
            return;
        }

        Tile tile = Main.tile[tileX, tileY];
        if (!tile.HasTile
            || tile.TileType != ModContent.TileType<AstralSandboxTableTile>()
            || tile.TileFrameX != 0
            || tile.TileFrameY != 0)
        {
            return;
        }

        Vector2 tableCenter = new Vector2((tileX + 1.5f) * 16f, (tileY + 1f) * 16f);
        if (Vector2.Distance(player.Center, tableCenter) > MaxTableInteractPixels)
        {
            return;
        }

        if (_lastTablePulseTick != null)
        {
            _lastTablePulseTick[whoAmI] = now;
        }

        if (TileEntity.ByPosition.TryGetValue(new Point16(tileX, tileY), out TileEntity? te) &&
            te is AstralSandboxTableEntity tableEntity)
        {
            tableEntity.RecordInteraction();
            NetMessage.SendData(MessageID.TileEntitySharing, number: tableEntity.ID, number2: tileX, number3: tileY);
        }

        BroadcastTablePulseFx(tileX, tileY, ignoreClient: whoAmI);
    }

    private static void HandleTablePulseFxPacket(BinaryReader reader)
    {
        if (!HasRemainingBytes(reader, 4))
        {
            return;
        }

        short tileX = reader.ReadInt16();
        short tileY = reader.ReadInt16();

        if (Main.netMode != NetmodeID.MultiplayerClient || Main.dedServ || !WorldGen.InWorld(tileX, tileY, 4))
        {
            return;
        }

        AstralSandboxTableTile.SpawnHologramPulseDust(tileX, tileY);
    }

    private static bool HeldItemMatchesStaff(Player caster, byte staffId)
    {
        ModItem? modItem = caster.HeldItem?.ModItem;
        return staffId switch
        {
            StaffFlame => modItem is FlameRuneStaff,
            StaffFrost => modItem is FrostRuneStaff,
            StaffWall => modItem is WallRuneStaff,
            StaffVine => modItem is VineRuneStaff,
            StaffRift => modItem is RiftRuneStaff,
            _ => false,
        };
    }

    private static void DispatchStaffEffect(byte staffId, Player caster, Vector2 targetWorld, bool runLogic, bool runFx)
    {
        switch (staffId)
        {
            case StaffFlame:
                FlameRuneStaff.ExecuteAt(caster, targetWorld, runLogic, runFx);
                break;
            case StaffFrost:
                FrostRuneStaff.ExecuteAt(caster, targetWorld, runLogic, runFx);
                break;
            case StaffWall:
                WallRuneStaff.ExecuteAt(caster, targetWorld, runLogic, runFx);
                break;
            case StaffVine:
                VineRuneStaff.ExecuteAt(caster, targetWorld, runLogic, runFx);
                break;
            case StaffRift:
                RiftRuneStaff.ExecuteAt(caster, targetWorld, runLogic, runFx);
                break;
        }
    }
}
