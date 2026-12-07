# casper-host 👻

**English** · [Español](README.es.md)

Lets a **Nintendo Switch** join a **Terraria 1.4.6.2 dedicated server**.

It patches *your own copy* of `TerrariaServer.exe` so that, when a Switch joins, the server sends it a **virtual host** (a "ghost"). Nothing is added to the world: no extra player, no effect on bosses or mobs.

> *The tool itself is called `ghosthost-patcher`. Its messages are currently printed in Spanish.*

## The problem

Terraria 1.4.6 added crossplay, but the Switch refuses dedicated servers with *"You can't join this world. Make sure you're connected to the host player's world"* (in Spanish: *«Asegúrate de estar conectado al mundo del jugador anfitrión»*). The Switch downloads the whole world and then **its own client closes the connection**.

![Without the patch: the Switch connects, receives the world, sees no host player and closes the connection](docs/img/diagram-problem.svg)

**Why:** the Switch requires information about some player flagged as **host**. The server only flags a player that connects from `127.0.0.1` (the one doing *Host & Play*). A dedicated server never has one.

## What the patch does

When a **Switch** joins and there is no real host, the server sends **only to that client** the data of a virtual host (slot 0, `host = true`). It is just information sent to that one client:

![With casper-host: the server also sends a virtual host (message 164, host = true) and the Switch joins the world](docs/img/diagram-solution.svg)

- No player is created on the server: it doesn't count for bosses, life scaling or mobs.
- Other players (PC, mobile, Xbox, PlayStation) see nothing different.
- Slot 0 is reserved, so real players start at slot 1: with `maxplayers=9` there is room for **8 real players**.

## Requirements

- Terraria dedicated server **exactly 1.4.6.2** (the patcher refuses any other version).
- You don't need .NET installed: the patcher is self-contained (Linux x64 and Windows x64).
- Not compatible with TShock or tModLoader.

## Quick start

1. **Stop the server.** (Screenshots below are real output from a stock 1.4.6.2 server that was patched and restarted.)

   ![Stock server 1.4.6.2 running before the patch](docs/img/paso1-servidor-original.svg)
2. Download the patcher from the *Releases* page and run it on your `TerrariaServer.exe`:
   ```bash
   # Linux
   chmod +x ghosthost-patcher-linux-x64
   ./ghosthost-patcher-linux-x64 /path/to/server/TerrariaServer.exe

   # Windows
   ghosthost-patcher-win-x64.exe C:\path\to\server\TerrariaServer.exe
   ```
   First `--check` (changes nothing), then the patch itself:

   ![--check on the stock server](docs/img/paso2-check.svg)
   ![Patching: backup, patched file and GhostHost.dll](docs/img/paso3-parche.svg)
3. Start the server again. It runs normally on 7777 (TCP and UDP):

   ![Patched server running](docs/img/paso5-corriendo.svg)

   When a Switch joins, the console prints `[GhostHost] anfitrion virtual enviado al jugador N (Switch)`.

The patcher saves a copy as `TerrariaServer.exe.original` (it never overwrites an existing one) and copies `GhostHost.dll` next to the server.

## Safety

It checks the **version** and the **structure** of the methods it edits, refuses to patch twice, keeps a backup and can restore it:

![A second patch attempt is refused (exit code 3)](docs/img/paso4-verificar.svg)

![--restore brings back the original](docs/img/paso6-restore.svg)

| Option | Effect |
|---|---|
| `--check` | Only reports version and state; changes nothing. |
| `--restore` | Brings back the original `.exe` and removes `GhostHost.dll`. |
| `--force` | Skips the **version** check (the structure check stays). At your own risk. |

Exit codes: `0` ok · `1` error · `2` unsupported version · `3` already patched · `4` unexpected structure.

**Disable without reinstalling:** create an empty file named `ghosthost.off` next to the server. Delete it to enable again.

**Updates:** updating the server replaces `TerrariaServer.exe` and **removes the patch**; run the patcher again. If an update changes the code the patch edits, the patcher will refuse and the patch must be adapted to the new version. If the change is in the **Switch client**, there is nothing to do from the server side.

## How it works

The patcher uses [Mono.Cecil](https://github.com/jbevain/cecil) to make 3 IL edits to your `TerrariaServer.exe`:

1. `Netplay.FindNextOpenClientSlot`: starts searching from slot 1.
2. `Netplay.DoesPlayerSlotCountAsAHost`: returns `true` for slot 0 while the virtual host is active.
3. `NetMessage.SyncConnectedPlayer`: at the end calls `GhostHost.OnSynced`, which sends the Switch messages 14, 4, 164 (with `host = true`) and 13 about slot 0.

`GhostHost.dll` (code in this repo, `src/GhostHost`) is embedded inside the patcher.

## Build from source

You need the .NET 10 SDK and **your own copy** of the server (`TerrariaServer.exe` and `FNA.dll`, version 1.4.6.2), because `GhostHost` is compiled against it:

```bash
# Linux / macOS (or WSL / Git Bash on Windows)
./build.sh /path/to/your/server
```
```powershell
# Windows (PowerShell)
.\build.ps1 C:\path\to\your\server
```

Either script produces **both** binaries, whatever system you build on: `dist/ghosthost-patcher-linux-x64` and `dist/ghosthost-patcher-win-x64.exe`.

## Testing status

- Tested on **Linux (Ubuntu) with Mono**, server 1.4.6.2, with **one** Switch: it joins and plays.
- With several Switches: by design each one receives the virtual host separately (one logical host); **not tested in practice**.
- **Windows**: the patcher builds but has not been run, and `build.ps1` has not been run either (`build.sh` is the tested one). `GhostHost.dll` targets .NET 4.0, so it should work with the Windows server.
- The patched output is byte-for-byte identical to the server verified with the Switch.

## About the images

The two diagrams were **generated** for this README. The terminal images (`paso*.svg`) are SVG renders of **real output**, captured on 2026-12-07 from a stock 1.4.6.2 server that was patched and restarted (paths shortened to `…/server/` and the user name replaced by `USER`; nothing else changed). There are no photos or screenshots of a Switch.

## Disclaimer

Independent project, **not affiliated with Re-Logic or Nintendo**. It contains and distributes no Terraria code: it modifies locally the executable you already own. The patch makes the server send host data to a Switch client to get past a check in the game; use it at your own responsibility and review the terms that apply to you. An update to Terraria or to Terraria Server can break the patch at any time. The intention is for casper-host to be updated with every Terraria and Terraria Server update.

## License

MIT (see `LICENSE`). It covers only the code in this repository; Terraria belongs to Re-Logic.
