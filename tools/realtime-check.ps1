<#
Asks Steam's live stats (GetRealtimeStats) about the game server Dota last connected to, and prints
what came back: match ID, game mode, how many players per team, and whether heroes are known.

  powershell -ExecutionPolicy Bypass -File tools\realtime-check.ps1

Needs Dota's -condebug launch option (the server ID is read from console.log) and your Steam Web API key,
which it asks for here and never saves. Run it while the game you're in or watching is still going.
#>
param(
    [string]$ServerId,
    [string]$DotaFolder = 'd:\steam\steamapps\common\dota 2 beta'
)

$ErrorActionPreference = 'Stop'

if (-not $ServerId) {
    $log = Join-Path $DotaFolder 'game\dota\console.log'
    if (-not (Test-Path $log)) { throw "No console.log at $log. Is -condebug on?" }
    $hits = Select-String -Path $log -Pattern '(?:connecting to MatchID (\d+) at ServerID|StartWatchingGame request SteamID:)\s*(\[A:1:\d+:\d+\])'
    if (-not $hits) { throw 'No server line in console.log yet. Start or watch a game first.' }
    $last = $hits | Select-Object -Last 1
    $ServerId = $last.Matches[0].Groups[2].Value
    Write-Host ("Last server line: {0}" -f $last.Line.Trim())
}

if ($ServerId -notmatch '^\[A:1:(\d+):(\d+)\]$') { throw "Server ID must look like [A:1:123:456], got $ServerId" }
$server = (([uint64]1) -shl 56) -bor (([uint64]4) -shl 52) -bor (([uint64]$Matches[2]) -shl 32) -bor ([uint64]$Matches[1])
Write-Host "Server $ServerId = $server"

$secure = Read-Host 'Steam Web API key (not saved)' -AsSecureString
$key = [Runtime.InteropServices.Marshal]::PtrToStringBSTR([Runtime.InteropServices.Marshal]::SecureStringToBSTR($secure))

$url = "https://api.steampowered.com/IDOTA2MatchStats_570/GetRealtimeStats/v1/?key=$key&server_steam_id=$server"
try {
    $r = Invoke-WebRequest -UseBasicParsing -Uri $url -TimeoutSec 20
}
catch {
    $response = $_.Exception.Response
    $status = $response.StatusCode.value__
    Write-Host "Steam answered with an error: HTTP $status" -ForegroundColor Red
    if ($response) {
        $text = (New-Object IO.StreamReader($response.GetResponseStream())).ReadToEnd()
        if ($text) { Write-Host ('Steam says: ' + $text.Substring(0, [Math]::Min(300, $text.Length))) }
    }
    return
}
finally {
    $key = $null
}

Write-Host "HTTP $($r.StatusCode), $($r.Content.Length) bytes"
$data = $r.Content | ConvertFrom-Json
$m = $data.match
if (-not $m) { Write-Host 'No "match" in the answer.' -ForegroundColor Yellow; Write-Host ($r.Content.Substring(0, [Math]::Min(300, $r.Content.Length))); return }
Write-Host ("match id {0}, game mode {1}, lobby type {2}, game time {3}" -f $m.matchid, $m.game_mode, $m.lobby_type, $m.game_time)
foreach ($t in @($data.teams)) {
    $players = @($t.players)
    $withHero = @($players | Where-Object { $_.heroid -gt 0 }).Count
    Write-Host ("team {0}: {1} players, {2} with a hero" -f $t.team_number, $players.Count, $withHero)
}
if (-not $data.teams) { Write-Host 'No "teams" in the answer.' -ForegroundColor Yellow }
