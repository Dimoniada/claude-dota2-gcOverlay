<#
Records everything Dota 2 sends through Game State Integration, next to a running gcOverlay.

  powershell -ExecutionPolicy Bypass -File tools\gsi-recorder.ps1          # install the feed file and record
  powershell -ExecutionPolicy Bypass -File tools\gsi-recorder.ps1 -Remove  # delete the feed file again

Dota reads feed files only when it starts, so restart Dota once after the first run.
Recordings go to recordings\gsi-<date>-<time>.jsonl (git-ignored: they contain other players' names and IDs).
Stop recording with Ctrl+C.
#>
param(
    [int]$Port = 52799,
    [string]$DotaFolder,
    [switch]$Remove
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$feedName = 'gamestate_integration_gcoverlay_recorder.cfg'

function Find-DotaFolder {
    $steam = (Get-ItemProperty 'HKCU:\Software\Valve\Steam' -ErrorAction SilentlyContinue).SteamPath
    if (-not $steam) { return $null }
    $libraries = @($steam)
    $vdf = Join-Path $steam 'steamapps\libraryfolders.vdf'
    if (Test-Path $vdf) {
        $libraries += [regex]::Matches((Get-Content $vdf -Raw), '"path"\s+"([^"]+)"') | ForEach-Object { $_.Groups[1].Value -replace '\\\\', '\' }
    }
    foreach ($library in $libraries | Select-Object -Unique) {
        $candidate = Join-Path $library 'steamapps\common\dota 2 beta'
        if (Test-Path $candidate) { return $candidate }
    }
    return $null
}

if (-not $DotaFolder) { $DotaFolder = Find-DotaFolder }
if (-not $DotaFolder -or -not (Test-Path $DotaFolder)) {
    throw 'Dota 2 folder not found. Pass it with -DotaFolder "D:\SteamLibrary\steamapps\common\dota 2 beta".'
}

$cfgFolder = Join-Path $DotaFolder 'game\dota\cfg\gamestate_integration'
$feedFile = Join-Path $cfgFolder $feedName

if ($Remove) {
    if (Test-Path $feedFile) { Remove-Item $feedFile; "Removed $feedFile" } else { "Nothing to remove: $feedFile" }
    return
}

$feed = @"
"gcOverlay recorder"
{
	"uri"		"http://127.0.0.1:$Port/"
	"timeout"	"5.0"
	"buffer"	"0.1"
	"throttle"	"0.5"
	"heartbeat"	"30.0"
	"data"
	{
		"provider"	"1"
		"map"		"1"
		"player"	"1"
		"hero"		"1"
		"draft"		"1"
		"events"	"1"
		"buildings"	"1"
		"abilities"	"0"
		"items"		"0"
		"wearables"	"0"
		"minimap"	"0"
	}
}
"@
New-Item -ItemType Directory -Force $cfgFolder | Out-Null
$isNew = -not (Test-Path $feedFile)
[IO.File]::WriteAllText($feedFile, $feed.Replace("`r`n", "`n").Replace("`n", "`r`n"))
if ($isNew) {
    Write-Host "Feed file written to $feedFile" -ForegroundColor Yellow
    Write-Host 'Restart Dota 2 once so it reads it, then start a game.' -ForegroundColor Yellow
}

$recordings = Join-Path $repo 'recordings'
New-Item -ItemType Directory -Force $recordings | Out-Null
$out = Join-Path $recordings ('gsi-{0:yyyyMMdd-HHmmss}.jsonl' -f (Get-Date))
$writer = New-Object IO.StreamWriter($out, $true, (New-Object Text.UTF8Encoding $false))
$writer.AutoFlush = $true

$listener = New-Object Net.Sockets.TcpListener([Net.IPAddress]::Loopback, $Port)
$listener.Start()
Write-Host "Recording to $out (port $Port). Ctrl+C to stop." -ForegroundColor Green

$count = 0
$last = ''
try {
    while ($true) {
        $client = $listener.AcceptTcpClient()
        try {
            $stream = $client.GetStream()
            $header = New-Object IO.MemoryStream
            $tail = 0
            while ($tail -ne 0x0D0A0D0A) {
                $b = $stream.ReadByte()
                if ($b -lt 0) { throw 'connection closed inside the headers' }
                $header.WriteByte([byte]$b)
                $tail = ($tail -shl 8) -bor $b
            }
            $length = 0
            if ([Text.Encoding]::ASCII.GetString($header.ToArray()) -match '(?im)^Content-Length:\s*(\d+)') { $length = [int]$Matches[1] }
            $bytes = New-Object byte[] $length
            $read = 0
            while ($read -lt $length) {
                $n = $stream.Read($bytes, $read, $length - $read)
                if ($n -le 0) { break }
                $read += $n
            }
            $body = [Text.Encoding]::UTF8.GetString($bytes, 0, $read) -replace '[\r\n]+', ' '
            $response = [Text.Encoding]::ASCII.GetBytes("HTTP/1.1 200 OK`r`nContent-Length: 0`r`nConnection: close`r`n`r`n")
            $stream.Write($response, 0, $response.Length)

            $writer.WriteLine(('{{"at":"{0:o}","body":{1}}}' -f (Get-Date), $body))
            $count++

            $summary = @(
                ([regex]::Match($body, '"map":\s*\{\s*"name":\s*"([^"]*)"')).Groups[1].Value
                ([regex]::Match($body, '"customgamename":\s*"([^"]*)"')).Groups[1].Value
                ([regex]::Match($body, '"game_state":\s*"([^"]*)"')).Groups[1].Value
                ([regex]::Match($body, '"matchid":\s*"([^"]*)"')).Groups[1].Value
            ) -join ' | '
            $sections = ([regex]::Matches($body, '"(provider|map|player|hero|draft|events|buildings|allplayers|team\d)":\s*') | ForEach-Object { $_.Groups[1].Value } | Select-Object -Unique) -join ','
            $now = "$summary || $sections"
            if ($now -ne $last) {
                Write-Host ('{0:HH:mm:ss}  #{1}  map | custom game | state | match: {2}' -f (Get-Date), $count, $now)
                $last = $now
            }
        }
        catch {
            Write-Host "Skipped one message: $($_.Exception.Message)" -ForegroundColor DarkYellow
        }
        finally {
            $client.Close()
        }
    }
}
finally {
    $listener.Stop()
    $writer.Dispose()
    Write-Host "Saved $count messages to $out"
}
