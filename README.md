# gcOverlay

A small Windows overlay for Dota2 that shows, for every player in your match, how their recent games went, and how likely they are to be a **booster** or **carried by a booster**.

Author: **Vladyslav Dubov**

![The overlay](docs/images/overlay.png)

*Sample players: open Options and press Shift+Tab to see them.*

## How it works

- In your own match the players appear **right after picks** (strategy time). Valve hides them during picks.
- While **spectating**, they appear from the first second of the draft.
- Each player card shows: hero, nickname (their current Steam name), links to Steam / Dotabuff / OpenDota (a small lock means the profile is hidden there), the official **rank medal** with the estimated MMR ("~3620 mmr", or the leaderboard place "№1240" for Immortals), their last normal games as squares (filled = win, hollow = loss; 10 by default, up to 50; hover for the details), and two scores:
  - **booster %**: signs like a very high win rate, playing far above their rank, few matches, a new Steam account.
  - **carried %**: often queues with a likely booster, wins much more with them, plays below their rank.
- Players who recently queued together are tagged **party 1** to **party 4**, one color per party. Only players on the same team count.
- Your own card has a yellow frame and is scored like everyone else's.
- **Hold Ctrl** over a player, or **click** them, to see their last games, with links to each match. A long list scrolls. With a STRATZ token it also shows the player's **Trophy level** as STRATZ last saw it, so "119+" means at least 119.
- Long nicknames are cut with "…"; hover them for the full text.
- **Event and custom games** (such as Midway of Madness) share their player list only when you spectate them with **Watch Game**. Otherwise the overlay says so.

![The games list](docs/images/details-list.png)

The scores are hints, not proof. Each one lists its reasons.

**Safe to use:** gcOverlay reads no game memory and injects nothing. It uses only Valve's official game data feed (Game State Integration), the Steam Web API, OpenDota and STRATZ. It never blocks keys, so Shift+Tab still opens the Steam overlay.

## What you need

- Windows 10 or 11, 64-bit.
- Dota2 in **Borderless Window** mode: Settings → Video → Display mode. In Exclusive Fullscreen, Windows can't show the overlay over the game; Options → Overlay says so while Dota2 is set that way.
- A free **Steam Web API key**, for your own matches. Your Steam account must have spent at least $5 in the store.
- Optional: a free **STRATZ token**. With it, players are compared with others on the same hero **at the same rank** (without it, only on the same hero), and you also get the Trophy level, the leaderboard place and STRATZ's smurf flag.
- Optional: an **OpenDota key**, only if you hit OpenDota's free limit (3,000 calls a day).

No Dota Plus or any other subscription is needed.

## Install

1. Download `gcOverlay-Setup-<version>.exe` from the [Releases](https://github.com/Dimoniada/claude-dota2-gcOverlay/releases) page. It is the only official download.
2. Run it. It first asks for the language; the installer and gcOverlay both use it, and you can change it later in Options. It installs for your Windows user only, no admin rights needed.
   From version 1.5 the installer and the app are code-signed: Windows shows **Open Source Developer Vladyslav Dubov** as the publisher. The certificate is new and has no reputation with Windows yet, so SmartScreen may still warn at first: choose **More info → Run anyway**.
3. In the welcome window, click **Install game data feed** if it says "Not installed", then **restart Dota2**. If you skip it, the overlay reminds you when you open it.

![Welcome window](docs/images/first-run.png)

## Set up

Open Options from the tray icon: double-click it, or right-click it and choose **Options**. The tray menu also has **Show or hide overlay** and **Check for updates...**. Options opens on its own; press **Shift+Tab** to show an example overlay next to it while you change its look.

**General:** gcOverlay speaks English, Español (Latinoamérica), Português (Brasil), Русский, Українська and 简体中文. The installer asks which one to use; you can change it later under **Language**, and it switches at once.

**Data sources:** paste your keys and press **Check** next to each one. "✓ Works" in green means it's fine.

| Key | Get it at | What it's for |
|---|---|---|
| Steam Web API key | [steamcommunity.com/dev/apikey](https://steamcommunity.com/dev/apikey) (any domain name, e.g. `gcOverlay`) | Finding the players in your own matches; Steam profile facts; players' current Steam names (without it, some names may differ from Dota2's scoreboard) |
| STRATZ token (optional) | [stratz.com/api](https://stratz.com/api) | Comparing players at the same rank; Trophy level, leaderboard place, smurf flag |
| OpenDota key (optional) | [opendota.com/api-keys](https://www.opendota.com/api-keys) | More OpenDota calls than the free limit |

![Data sources](docs/images/options-data-sources.png)

Keys are stored encrypted on your PC and sent only to their own service. Paste them only into gcOverlay downloaded from this repository.

**Overlay:**

- **Show or hide overlay:** Shift+Tab, the same keys as the Steam overlay. Works in game or while Options is open.
- **Details key:** Ctrl.
- **Show automatically in loaded match:** off by default. When on, the overlay opens by itself as soon as you've loaded into a match, your own or one you spectate, and stays open until you close it or leave the match. In your own match the other players appear right after picks (Valve hides them during picks), then each one shows its loading progress.
- **Games to analyze** (1–50), **Size** and **Transparency** (0–80%).

![Overlay options](docs/images/options-overlay.png)

**Update:** with **Autoupdate** on (the default), gcOverlay checks GitHub at start and every 6 hours. A new version is downloaded quietly and installed only when you're not in a match and Options and the welcome window are closed; it then restarts and says "Updated to X". It installs only releases that GitHub marks as unchangeable (immutable) and only if the file's SHA-256 matches the one GitHub publishes. With Autoupdate off, **Check for updates...** (in Options → Update or the tray menu) offers **Install X** instead. Version 1.0 can only tell you about a new version, so from 1.0 install the latest version by hand once.

Changes apply at once. **Save** keeps them, together with where you put the windows; **Cancel** undoes everything.

## Use

- In your match, after picks: press **Shift+Tab**.
- While spectating: press Shift+Tab any time.
- Drag the overlay to move it. Esc or × closes it.
- If it says "Game data feed isn't installed", install it in Options → Data sources and restart Dota2.

## Uninstall

Settings → Apps → **Dota2 gcOverlay** → Uninstall. It also removes the game data feed file from Dota2's folder, and asks whether to delete your settings.

## Build from source

You need the .NET 10 SDK and, for the installer, Inno Setup 7.

```powershell
dotnet test
powershell -ExecutionPolicy Bypass -File build\build-release.ps1
```

The installer is written to `artifacts\installer`. GitHub Actions builds the same installer on every push to `main` (`.github/workflows/build.yml`); see [docs/releasing.md](docs/releasing.md) for releases.

## How it was made

gcOverlay was built mainly by AI ([Claude Code](https://claude.com/claude-code)) in one evening, with a human deciding what to build, reviewing every screen and testing it in real Dota2 matches.

## Support the project

If it helps you, you can support it from Options → Update, or via [Wise](https://wise.com/pay/me/vladyslavd28).

## License

[MIT](LICENSE): free to use, change and share, as long as the copyright notice stays.

gcOverlay is not affiliated with Valve, Dotabuff, OpenDota or STRATZ.
