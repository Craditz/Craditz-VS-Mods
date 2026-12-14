# Player Model Access

[Download 0.2.4-pre.1](https://github.com/Craditz/Craditz-VS-Mods/releases/tag/player-model-access-v0.2.4-pre.1) · [Release notes](RELEASE_v0.2.4-pre.1.md) · [Build notes](../../BUILD.md)

Choose which PlayerModelLib models players can select in Vintage Story 1.22.x. Install the same version on the server and clients with PlayerModelLib 1.23.8 or later.

## Configure the picker

Start the server once to generate `ModConfig/PlayerModelAccess.json`. Find the model by its `InternalName`, set `Enabled` to `false`, then restart the server. New models start enabled. Keep at least one choice available for players who have no individual grants. The integrated server uses the local config in singleplayer.

## Individual access

Use PML's commands to grant or revoke an exception for a hidden model.

```text
/player <name> enablePlayerModel <model-code>
/player <name> disablePlayerModel <model-code>
```

Reopen selection with `.charsel`. Changing the list leaves existing characters alone. PMA filters the normal picker and does not validate custom selection packets.
