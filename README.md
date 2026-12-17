# Ashes of the Hollow Crown (vertical slice)

Dark-fantasy MMO. C# (.NET 8) server, Godot 4.4 (.NET) client for Windows and Linux.
Lore and design: docs/WorldBible.md

## Run the server
Requires the .NET 11 runtime (ASP.NET not needed) on your server.
1. Copy dist/server to /opt/hollow (create user `hollow` and /var/lib/hollow).
2. `sudo cp hollow-server.service /etc/systemd/system/ && sudo systemctl enable --now hollow-server`
3. Open TCP port 7777 in your firewall / forward it on your router.
Options: --port, --content, --db, --motd. Accounts and characters live in the SQLite file given by --db; back it up.

## Play
Download the newest client from the repository's Releases page (built by `.github/workflows/client.yml` on every push to main that changes the client, shared library or content), extract it and run AshesOfTheHollowCrown.exe (Windows) or AshesOfTheHollowCrown.x86_64 (Linux).
When building yourself: run dist/linux/AshesOfTheHollowCrown.x86_64 or dist/windows/AshesOfTheHollowCrown.exe
(keep the data_* folder beside it). On the title screen enter your server address (host:7777), create an account and character.
Controls: WASD move, right-mouse turn camera, click target, 1-4 abilities, 5 bread, F talk, I bag, L quests, Enter chat (/z zone, /w name msg), Esc menu.

## Build from source
`dotnet build src/Hollow.Server (needs the .NET 11 SDK; the Godot client project stays on .NET 8 because Godot 4.4 supports nothing newer)`; client: open client/ in Godot 4.4.1 .NET. Assets regenerate via tools/assetgen (python3 gen_models.py, gen_ui.py).
Test client: `dotnet run --project src/Hollow.Bot -- --class warden --name Botname --host HOST`.
Note: the Windows build is untested on real Windows; unsigned, so SmartScreen may warn.

## Third-party asset credits (all CC0)
- Poly Haven (polyhaven.com): ground/wall/cloth/leather textures, props (boulders, logs, barrels, crates etc.) and the overcast sky HDRI.
- MakeHuman (makehumancommunity.org) base mesh, skeleton and targets: character bodies.
