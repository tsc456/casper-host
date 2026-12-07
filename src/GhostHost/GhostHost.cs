using System;
using System.IO;
using Terraria;

// Anfitrion virtual para clientes Nintendo Switch. Solo envia datos al que entra; no crea jugador en el servidor.
public static class GhostHost
{
    public const int GhostSlot = 0;

    static bool Enabled
    {
        get { return !File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ghosthost.off")); }
    }

    public static bool IsGhostSlot(int slot)
    {
        return slot == GhostSlot && Enabled;
    }

    static void Prepare()
    {
        Player p = Main.player[GhostSlot];
        p.name = "Anfitrion";
        p.UserData = new PlatformUser("ghosthost", PlatformUser.Platform.Unknown_PC, string.Empty, true);
    }

    public static void OnSynced(int plr)
    {
        try
        {
            if (!Enabled || plr == GhostSlot) return;
            if (Main.player[plr].UserData.PlatformId != PlatformUser.Platform.Nintendo) return;
            for (int i = 1; i < 255; i++)
            {
                if (i != plr && Netplay.Clients[i].State == 10 && Netplay.DoesPlayerSlotCountAsAHost(i)) return;
            }
            Prepare();
            NetMessage.SendData(14, plr, -1, null, GhostSlot, 1f);
            NetMessage.SendData(4, plr, -1, null, GhostSlot);
            NetMessage.SendData(164, plr, -1, null, GhostSlot);
            NetMessage.SendData(13, plr, -1, null, GhostSlot);
            Console.WriteLine("[GhostHost] anfitrion virtual enviado al jugador " + plr + " (Switch)");
        }
        catch (Exception e)
        {
            Console.WriteLine("[GhostHost] error: " + e);
        }
    }
}
