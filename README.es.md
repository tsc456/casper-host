# casper-host 👻

[English](README.md) · **Español**

Permite que una **Nintendo Switch** se una a un **servidor dedicado de Terraria 1.4.6.2**.

Parchea *tu propia copia* de `TerrariaServer.exe` para que, cuando entre una Switch, el servidor le envíe un **anfitrión virtual** (un "fantasma"). No se agrega nada al mundo: ni jugador extra, ni efecto en jefes o mobs.

> *La herramienta se llama `ghosthost-patcher`. Sus mensajes se imprimen en español.*

## El problema

Terraria 1.4.6 trae crossplay, pero la Switch rechaza los servidores dedicados con *«No puedes unirte a este mundo. Asegúrate de estar conectado al mundo del jugador anfitrión»*. La Switch descarga el mundo completo y, al final, **el propio cliente cierra la conexión**.

![Sin parche: la Switch se conecta, recibe el mundo, no ve ningún jugador anfitrión y cierra la conexión](docs/img/diagram-problem.svg)

**La causa:** la Switch exige haber recibido información de algún jugador marcado como **anfitrión**. El servidor solo marca así a un jugador que se conecta desde `127.0.0.1` (el que hace *Host & Play*). Un dedicado nunca tiene uno.

## Qué hace el parche

Cuando entra una **Switch** y no hay un anfitrión real, el servidor le envía **solo a ella** los datos de un anfitrión virtual (slot 0, `host = true`). Es solo información hacia ese cliente:

![Con casper-host: el servidor envía además un anfitrión virtual (mensaje 164, host = true) y la Switch entra al mundo](docs/img/diagram-solution.svg)

- No se crea ningún jugador en el servidor: no cuenta para jefes, escalado de vida ni mobs.
- Los demás jugadores (PC, móviles, Xbox, PlayStation) no ven nada distinto.
- El slot 0 queda reservado, así que los jugadores reales empiezan en el 1: con `maxplayers=9` caben **8 reales**.

## Requisitos

- Servidor dedicado de Terraria **1.4.6.2 exacto** (el parcheador se niega con otra versión).
- No hace falta tener .NET instalado: el parcheador es autocontenido (Linux x64 y Windows x64).
- No es compatible con TShock ni tModLoader.

## Inicio rápido

1. **Detén el servidor.** (Las capturas de abajo son salida real de un servidor 1.4.6.2 original que se parcheó y se reinició.)

   ![Servidor 1.4.6.2 original corriendo antes del parche](docs/img/paso1-servidor-original.svg)
2. Descarga el parcheador de la sección *Releases* y ejecútalo sobre tu `TerrariaServer.exe`:
   ```bash
   # Linux
   chmod +x ghosthost-patcher-linux-x64
   ./ghosthost-patcher-linux-x64 /ruta/al/servidor/TerrariaServer.exe

   # Windows
   ghosthost-patcher-win-x64.exe C:\ruta\al\servidor\TerrariaServer.exe
   ```
   Primero `--check` (no cambia nada) y luego el parche:

   ![--check sobre el servidor original](docs/img/paso2-check.svg)
   ![Parcheo: respaldo, archivo parcheado y GhostHost.dll](docs/img/paso3-parche.svg)
3. Inicia el servidor de nuevo. Corre normal en el 7777 (TCP y UDP):

   ![Servidor parcheado corriendo](docs/img/paso5-corriendo.svg)

   Cuando entre una Switch, la consola imprime `[GhostHost] anfitrion virtual enviado al jugador N (Switch)`.

El parcheador guarda una copia como `TerrariaServer.exe.original` (no la pisa si ya existe) y copia `GhostHost.dll` junto al servidor.

## Seguridad

Comprueba la **versión** y la **estructura** de los métodos que edita, se niega a parchear dos veces, guarda un respaldo y puede restaurarlo:

![Un segundo intento de parche se rechaza (código de salida 3)](docs/img/paso4-verificar.svg)

![--restore devuelve el original](docs/img/paso6-restore.svg)

| Opción | Efecto |
|---|---|
| `--check` | Solo informa versión y estado; no cambia nada. |
| `--restore` | Vuelve al `.exe` original y borra `GhostHost.dll`. |
| `--force` | Salta la comprobación de **versión** (la de estructura se mantiene). Bajo tu riesgo. |

Códigos de salida: `0` ok · `1` error · `2` versión no soportada · `3` ya parcheado · `4` estructura inesperada.

**Desactivar sin reinstalar:** crea un archivo vacío llamado `ghosthost.off` junto al servidor. Bórralo para reactivarlo.

**Actualizaciones:** actualizar el servidor reemplaza `TerrariaServer.exe` y **elimina el parche**; hay que volver a ejecutar el parcheador. Si una actualización cambia el código que el parche edita, el parcheador se negará y habrá que adaptar el parche a la versión nueva. Si el cambio está en el **cliente de la Switch**, no hay nada que hacer desde el servidor.

## Cómo funciona

El parcheador usa [Mono.Cecil](https://github.com/jbevain/cecil) para hacer 3 cambios de IL en tu `TerrariaServer.exe`:

1. `Netplay.FindNextOpenClientSlot`: empieza a buscar desde el slot 1.
2. `Netplay.DoesPlayerSlotCountAsAHost`: devuelve `true` para el slot 0 mientras el anfitrión virtual esté activo.
3. `NetMessage.SyncConnectedPlayer`: al final llama a `GhostHost.OnSynced`, que envía a la Switch los mensajes 14, 4, 164 (con `host = true`) y 13 sobre el slot 0.

`GhostHost.dll` (código de este repo, `src/GhostHost`) se incrusta dentro del parcheador.

## Compilar desde el código

Necesitas el SDK de .NET 10 y **tu propia copia** del servidor (`TerrariaServer.exe` y `FNA.dll`, versión 1.4.6.2), porque `GhostHost` se compila contra ella:

```bash
# Linux / macOS (o WSL / Git Bash en Windows)
./build.sh /ruta/a/tu/servidor
```
```powershell
# Windows (PowerShell)
.\build.ps1 C:\ruta\a\tu\servidor
```

Cualquiera de los dos scripts genera **ambos** binarios, sea cual sea el sistema donde compiles: `dist/ghosthost-patcher-linux-x64` y `dist/ghosthost-patcher-win-x64.exe`.

## Estado de las pruebas

- Probado en **Linux (Ubuntu) con Mono**, servidor 1.4.6.2, con **una** Switch: entra y juega.
- Con varias Switch: por diseño cada una recibe el anfitrión virtual por separado (un único anfitrión lógico); **no probado en la práctica**.
- **Windows**: el parcheador compila, pero no se ha ejecutado, y `build.ps1` tampoco (el probado es `build.sh`). `GhostHost.dll` es .NET 4.0, así que debería funcionar con el servidor de Windows.
- El resultado del parcheo es byte a byte idéntico al servidor verificado con la Switch.

## Sobre las imágenes

Los dos diagramas fueron **generados** para este README. Las imágenes de terminal (`paso*.svg`) son renders SVG de **salida real**, capturada el 2026-12-07 de un servidor 1.4.6.2 original que se parcheó y se reinició (rutas acortadas a `…/server/` y el usuario reemplazado por `USER`; nada más cambió). No hay fotos ni capturas de una Switch.

## Aviso

Proyecto independiente, **no afiliado a Re-Logic ni a Nintendo**. No incluye ni distribuye código de Terraria: modifica localmente el ejecutable que ya posees. El parche hace que el servidor envíe datos de anfitrión a un cliente Switch para sortear una comprobación del juego; úsalo bajo tu propia responsabilidad y revisa los términos de uso que te apliquen. Una actualización de Terraria o de Terraria Server puede romper el parche en cualquier momento. Se espera que casper-host se actualice con cada actualización de Terraria y de Terraria Server.

## Licencia

MIT (ver `LICENSE`). Cubre solo el código de este repositorio; Terraria pertenece a Re-Logic.
