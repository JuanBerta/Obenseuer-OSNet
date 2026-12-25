# OS/Net — an in-game operating system for Obenseuer

BepInEx 6 (Unity.Mono) mod. Stand next to a computer and **hold I** (0.6 s) to boot OS/Net. Esc or I closes it.

The window has a tab column on the left (Home plus every app) in the game's amber-on-dark style; Home shows your accounts, quick actions and what each app does.

## Devices
- **Computers** you place or find: Old Computer (slow, basic apps), PC / Laptop / All-in-One, Gaming PC (fastest). Need power.
- **Internet Cafe**: pay per hour (20 OC by default).
- **Phones / tablet** you carry: limited apps, need battery.
- Walking away, a power cut or the cafe hour running out closes OS/Net.

## Apps
- **O-Market** — order items and furniture from shops, delivered by mail. Remote fee on top of the shop price. The search box also finds shops by what they sell.
- **Trader** — see what every shop pays for what you carry and sell by courier (worse rate + courier fee).
- **Bank** — balance, OC↔RM exchange, loans (limited to what the game's own bank would lend you) paid back through the game's invoices; shortcut to Bank Inventory's item bank.
- **Mail** — order confirmations, parcels on the way, bills and scams (opening attachments can give you a virus).
- **Stalburg Exchange** — shares in 9 city companies; prices move daily with the news and your own sales; weekly dividends.
- **Job board** — delivery jobs for a reward.
- **News** — daily headlines that hint at tomorrow's stock moves.
- **Tenement** — your apartments, residents and rent.
- **Links** — Fast Travel, Loot Map and Bank Inventory shortcuts (if installed).
- **Dark web** (Computers 7, computer only) — shady goods for RM, fence stolen items; deals can be traced (fraud crime).
- **System** — device, Computers skill unlocks, virus cleaning.

Uses the game's **Computers** skill: actions train it a little (daily cap); levels unlock features. Everything is configurable in `BepInEx/config/JuanBerta.Obenseuer.OSNet.cfg`.

## Install
Put `OSNet.dll` and `osnet-data.json` in `BepInEx/plugins/OSNet/`. Per-character data is saved in `BepInEx/config/OSNet/`.

## License
MIT, see [LICENSE](LICENSE).
