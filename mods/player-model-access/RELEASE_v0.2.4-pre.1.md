# Player Model Access 0.2.4-pre.1

The multiplayer character picker now follows the server's model settings from the first join. Previously a player could see hidden models if their own config differed or they had never run the mod before.

## Installation

Install `PlayerModelAccess_v0.2.4-pre.1.zip` on both the server and clients, replacing the previous PMA ZIP. Keep the existing server config and restart the server. Requires PlayerModelLib 1.23.8 or later.

Per-player grants still work. Reopen character selection with `.charsel` after granting or revoking access. Joining a server leaves singleplayer preferences untouched. Existing characters keep their selected models.

## Testing

Tested in Vintage Story 1.22.7 on dedicated servers with connected clients using PlayerModelLib 1.25.0 and 1.26.1. Covered first joins, conflicting local settings, hidden Seraph, individual grants and revocations across those runs. Also checked singleplayer selection with 1.26.1.

Installer SHA-256 `35ba025afa27f45904bb7177e69ecfd2df59ca97ba4c25a8fc62e3c99d55e1fb`
