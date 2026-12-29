using System.IO;
using Microsoft.Xna.Framework;
using SrTerraria.Content.Items;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace SrTerraria;

/// <summary>
/// Entry point and multiplayer packet dispatcher for Shattered Realms: Elemental Staves.
/// </summary>
public sealed class SrTerraria : Mod
{
    public const byte PacketCastRuneStaff = 1;
    public const byte PacketCastRuneStaffFx = 2;

    public const byte StaffFlame = 1;
    public const byte StaffFrost = 2;
    public const byte StaffWall = 3;
    public const byte StaffVine = 4;
    public const byte StaffRift = 5;

    private const float MaxCastRangePixels = 960f;

    public static SrTerraria? Instance { get; private set; }

    public override void Load()
    {
        Instance = this;
    }

    public override void Unload()
    {
        SrTerrariaConfig.ClearInstance();
        SrTerrariaClientConfig.ClearInstance();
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

    public override void HandlePacket(BinaryReader reader, int whoAmI)
    {
        if (reader.BaseStream.CanSeek && reader.BaseStream.Length - reader.BaseStream.Position < 10)
        {
            return;
        }

        byte msgType = reader.ReadByte();
        byte staffId = reader.ReadByte();
        float tx = reader.ReadSingle();
        float ty = reader.ReadSingle();

        if (!float.IsFinite(tx) || !float.IsFinite(ty))
        {
            return;
        }

        var targetWorld = new Vector2(tx, ty);

        if (msgType == PacketCastRuneStaff && Main.netMode == NetmodeID.Server)
        {
            if (whoAmI < 0 || whoAmI >= Main.maxPlayers)
            {
                return;
            }

            Player caster = Main.player[whoAmI];
            if (!caster.active || caster.dead)
            {
                return;
            }

            if (!HeldItemMatchesStaff(caster, staffId))
            {
                return;
            }

            if (Vector2.Distance(caster.Center, targetWorld) > MaxCastRangePixels)
            {
                return;
            }

            DispatchStaffEffect(staffId, caster, targetWorld, runLogic: true, runFx: false);
            BroadcastStaffFx(staffId, targetWorld);
        }
        else if (msgType == PacketCastRuneStaffFx && Main.netMode == NetmodeID.MultiplayerClient)
        {
            DispatchStaffEffect(staffId, Main.LocalPlayer, targetWorld, runLogic: false, runFx: true);
        }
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
