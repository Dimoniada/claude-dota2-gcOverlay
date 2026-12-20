# Probe run: what to do

The probe is a small console program. It records what Dota 2 and Steam reveal about the players in a match, and when. Two short sessions with it decide how the overlay will find the players in your own matches.

Program: `artifacts\probe\GcOverlay.Probe.exe` (one file, nothing to install).

## 1. Get a Steam Web API key (free)

1. Open https://steamcommunity.com/dev/apikey and sign in.
2. For "Domain name", type anything, e.g. `localhost`.
3. Copy the key, a string of 32 letters and digits.

Steam only gives keys to accounts that have spent at least $5 in the Steam store.

## 2. Optional: turn on Dota's console log

In Steam: **Library**, right-click **Dota 2**, **Properties**, **General**, **Launch options**. Add `-condebug`.

This makes Dota write its console to a file, which may contain the game server's ID. You can remove it again after the test.

## 3. Start the probe

1. The recording is saved in the folder you start the probe from. We use the project's `recordings` folder; git ignores it, because recordings contain other players' Steam IDs.
2. Open PowerShell and run this one line. It works from any folder, because it switches to `recordings` first and uses the full path to the probe:

   ```powershell
   Set-Location D:\Data\Work\Vlad\Claude-Dota2-gcOverlay\recordings; & D:\Data\Work\Vlad\Claude-Dota2-gcOverlay\artifacts\probe\GcOverlay.Probe.exe
   ```

3. If Windows SmartScreen warns about an unknown app, choose **More info**, then **Run anyway**. The probe isn't signed yet.
4. The probe finds Dota and writes a small "game data feed" file into Dota's folder.
5. When it asks, **paste your Steam key** and press Enter. Nothing appears while you paste; that's on purpose, so the key never shows on screen or gets saved in PowerShell's history. The probe confirms with `(key received, 32 characters)`.
6. It then says `Recording to ...`. Leave the window open.
7. If Dota is already running, **restart it**, because Dota only reads the feed file when it starts. This is needed only once. If you close and start the probe again later, it reuses the same file, so Dota doesn't need another restart.
8. If the probe window shows a warning that payloads are being ignored, restart Dota 2.

## 4. Session A: spectate a live game

1. In Dota, open **Watch**, then **Live**, and pick a game that is still in the **draft** (hero picking).
2. Watch it from the draft until about **1 minute after the horn** (game clock 1:00).

## 5. Session B: one of your own matches

1. Queue and accept a match as usual.
2. Play through picking and strategy time until at least **1 minute after the horn**. You can leave the probe running for the rest of the match. After 2:00 on the game clock it only saves changes, such as the game ending, so the file stays small.

## 6. Stop and send the file

1. Press **Ctrl+C** in the probe window. It prints `Done. Send probe-....jsonl to Claude.`
2. Send that `.jsonl` file from the same folder.

## Good to know

- **What the file contains:**
  - the game data Dota sends during those matches;
  - your Steam profile summary;
  - live match data from Steam;
  - Dota console lines that mention lobbies or servers.

  That includes the public Steam IDs and nicknames of the players in those matches. It never contains your API key, which the probe removes before writing anything.
- **What the probe does to Dota:** the only change is the feed file in `dota 2 beta\game\dota\cfg\gamestate_integration\`. The overlay will use the same file later. It is an official Valve feature and doesn't touch the game itself, so it's safe for VAC.
- **Dota not found:** the probe says `Dota 2 not found. Is Steam installed?` and stops.
- **Port in use:** if another program already uses port 52790, the probe says so. Start it with another port, e.g. `--port 52791`.
