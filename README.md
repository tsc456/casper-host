# casper-host 👻

*(el parcheador se llama `ghosthost-patcher`)*

Permite que una **Nintendo Switch** se una a un **servidor dedicado de Terraria 1.4.6.2**.

> **English summary:** patches *your own copy* of the Terraria dedicated server (`TerrariaServer.exe`, v1.4.6.2) so that, when a Switch joins, the server sends it a *virtual host* (message 164 with `host = true`). Nothing is added to the world: no extra player, no effect on bosses or mobs. This repo contains **no Re-Logic code**; the patcher edits the executable you already own. Self-contained binaries for Linux/Windows go in the GitHub Releases.

## El problema

Terraria 1.4.6 trae crossplay, pero la Switch rechaza los servidores dedicados con *"No puedes unirte a este mundo. Asegúrate de estar conectado al mundo del jugador anfitrión"*. La Switch descarga el mundo completo y, al final, **el propio cliente cierra la conexión**.

La causa: la Switch exige haber recibido información de algún jugador marcado como **anfitrión**. El servidor solo marca así a un jugador que se conecta desde `127.0.0.1` (el que hace *Host & Play*). Un dedicado nunca tiene uno.

## Qué hace el parche

Cuando entra una **Switch** y no hay un anfitrión real, el servidor le envía **solo a ella** los datos de un anfitrión virtual (slot 0, `host = true`). Es solo información hacia ese cliente:

- No se crea ningún jugador en el servidor: no cuenta para jefes, escalado de vida ni mobs.
- Los demás jugadores (PC, móviles, Xbox, PlayStation) no ven nada distinto.
- El slot 0 queda reservado, así que los jugadores reales empiezan en el 1: con `maxplayers=9` caben **8 reales**.

## Requisitos

- Servidor dedicado de Terraria **1.4.6.2 exacto** (el parcheador se niega con otra versión).
- Los `.exe` del servidor son .NET (Mono en Linux/macOS, .NET Framework en Windows). No hace falta instalar .NET para usar el parcheador: es autocontenido.
- No es compatible con TShock ni tModLoader.

## Uso

1. **Detén el servidor.**
2. Descarga el parcheador de la sección *Releases* y ejecútalo sobre tu `TerrariaServer.exe`:
   ```
   # Linux
   chmod +x ghosthost-patcher-linux-x64
   ./ghosthost-patcher-linux-x64 /ruta/al/servidor/TerrariaServer.exe

   # Windows
   ghosthost-patcher-win-x64.exe C:\ruta\al\servidor\TerrariaServer.exe
   ```
3. Inicia el servidor. Cuando entre una Switch verás en la consola:
   ```
   [GhostHost] anfitrion virtual enviado al jugador N (Switch)
   ```

El parcheador guarda una copia como `TerrariaServer.exe.original` (no la pisa si ya existe) y copia `GhostHost.dll` junto al servidor.

| Opción | Efecto |
|---|---|
| `--check` | Solo informa versión y estado; no cambia nada. |
| `--restore` | Vuelve al `.exe` original y borra `GhostHost.dll`. |
| `--force` | Salta la comprobación de **versión** (la de estructura se mantiene). Bajo tu riesgo. |

Códigos de salida: `0` ok · `1` error · `2` versión no soportada · `3` ya parcheado · `4` estructura inesperada.

**Desactivar sin reinstalar:** crea un archivo vacío llamado `ghosthost.off` junto al servidor. Bórralo para reactivarlo.

**Actualizaciones:** actualizar el servidor reemplaza `TerrariaServer.exe` y **elimina el parche**; hay que volver a ejecutar el parcheador (y que soporte la versión nueva).

## Cómo funciona (resumen)

El parcheador usa [Mono.Cecil](https://github.com/jbevain/cecil) para hacer 3 cambios de IL en tu `TerrariaServer.exe`:

1. `Netplay.FindNextOpenClientSlot`: empieza a buscar desde el slot 1.
2. `Netplay.DoesPlayerSlotCountAsAHost`: devuelve `true` para el slot 0 mientras el anfitrión virtual esté activo.
3. `NetMessage.SyncConnectedPlayer`: al final llama a `GhostHost.OnSynced`, que envía a la Switch los mensajes 14, 4, 164 (con `host = true`) y 13 sobre el slot 0.

`GhostHost.dll` (código de este repo, `src/GhostHost`) se incrusta dentro del parcheador. La documentación completa del diagnóstico está en la memoria técnica.

## Compilar desde el código

Necesitas el SDK de .NET 10 y **tu propia copia** del servidor (`TerrariaServer.exe` y `FNA.dll`, versión 1.4.6.2), porque `GhostHost` se compila contra ella:

```
./build.sh /ruta/a/tu/servidor
# genera dist/ghosthost-patcher-linux-x64 y dist/ghosthost-patcher-win-x64.exe
```

## Estado de las pruebas

- Probado en **Linux (Ubuntu) con Mono**, servidor 1.4.6.2, con **una** Switch: entra y juega.
- Con varias Switch: por el código cada una recibe el anfitrión virtual por separado (un único anfitrión lógico); **no probado en la práctica**.
- **Windows**: el parcheador compila, pero no se ha probado. `GhostHost.dll` es .NET 4.0, así que debería funcionar con el servidor de Windows.
- El resultado del parcheo es byte a byte idéntico al servidor verificado con la Switch.

## Aviso

Proyecto independiente, **no afiliado a Re-Logic ni a Nintendo**. No incluye ni distribuye código de Terraria: modifica localmente el ejecutable que ya posees. El parche hace que el servidor envíe datos de anfitrión a un cliente Switch para sortear una comprobación del juego; úsalo bajo tu propia responsabilidad y revisa los términos de uso que te apliquen. Un parche de Terraria puede romperlo en cualquier momento.

## Licencia

MIT (ver `LICENSE`). Cubre solo el código de este repositorio; Terraria pertenece a Re-Logic.
