using System.IO;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace SrTerraria.Content.Tiles;

/// <summary>
/// TileEntity bound to the 3x2 placed Astral Sandbox Table, tracking interactions across saves and multiplayer sync.
/// </summary>
public sealed class AstralSandboxTableEntity : ModTileEntity
{
    public int InteractionCount { get; private set; }

    public void RecordInteraction()
    {
        if (InteractionCount < int.MaxValue)
        {
            InteractionCount++;
        }
    }

    public override bool IsTileValidForEntity(int x, int y)
    {
        if (!WorldGen.InWorld(x, y, 2))
        {
            return false;
        }

        Tile tile = Main.tile[x, y];
        return tile.HasTile
            && tile.TileType == ModContent.TileType<AstralSandboxTableTile>()
            && tile.TileFrameX == 0
            && tile.TileFrameY == 0;
    }

    public override int Hook_AfterPlacement(int i, int j, int type, int style, int direction, int alternate)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            // Sync the 3x2 tile square BEFORE requesting TileEntity placement so the server validates the tile.
            NetMessage.SendTileSquare(Main.myPlayer, i, j, 3, 2);
            NetMessage.SendData(MessageID.TileEntityPlacement, number: i, number2: j, number3: Type);
            return -1;
        }

        return Place(i, j);
    }

    public override void OnNetPlace()
    {
        if (Main.netMode == NetmodeID.Server)
        {
            NetMessage.SendData(MessageID.TileEntitySharing, number: ID, number2: Position.X, number3: Position.Y);
        }
    }

    public override void SaveData(TagCompound tag)
    {
        tag["interactions"] = InteractionCount;
    }

    public override void LoadData(TagCompound tag)
    {
        int loaded = tag.ContainsKey("interactions") ? tag.GetInt("interactions") : 0;
        InteractionCount = loaded < 0 ? 0 : loaded;
    }

    public override void NetSend(BinaryWriter writer)
    {
        writer.Write(InteractionCount);
    }

    public override void NetReceive(BinaryReader reader)
    {
        try
        {
            if (reader.BaseStream.CanSeek && reader.BaseStream.Length - reader.BaseStream.Position < 4)
            {
                return;
            }

            int count = reader.ReadInt32();
            InteractionCount = count < 0 ? 0 : count;
        }
        catch (EndOfStreamException)
        {
            // Ignore malformed truncated TileEntity sync packets safely.
        }
    }
}
