param(
    [Parameter(Mandatory,Position=0)][string]$Path,
    [switch]$PassThru
)
$ErrorActionPreference = 'Stop'
$file = (Get-Item -LiteralPath $Path).FullName
function ReadFlight {
    if ($file -notmatch '\.(7z|zip)$') {
        Get-Content -LiteralPath $file -Encoding UTF8
        return
    }
    # Player.log often duplicates every BepInEx event. Read only one stream.
    $files = @(tar.exe -tf $file)
    if ($LASTEXITCODE) { throw 'Unable to list archive' }
    foreach ($name in 'LogOutput.log','Player.log') {
        $entries = @($files | Where-Object { ($_ -split '[/\\]')[-1] -eq $name })
        if (!$entries.Count) { continue }
        if ($entries.Count -ne 1 -or $entries[0] -match '^[-@]|[*?\[]') {
            throw 'Select an individual log instead of this archive.'
        }
        tar.exe -xOf $file -- $entries[0]
        if ($LASTEXITCODE) { throw 'Unable to read archived log' }
        return
    }
    throw 'No LogOutput.log or Player.log found'
}

$rows = [Collections.Generic.List[object]]::new()
$sessions = [Collections.Generic.List[object]]::new()
$flights = [Collections.Generic.List[object]]::new()
$run = $flight = $null
$version = $hotas = $null
$byId = @{}
$legacy = @{}
$session = 0
$aircraft = $weapon = '?'
$assignments = $unresolved = $duplicates = 0
foreach ($line in (ReadFlight | Where-Object { $_ -match 'Ground Point Designator|NO-HOTAS' })) {
    if ($line -match 'Loading \[Ground Point Designator ([^\]]+)\]') {
        $version = $Matches[1]
        $run = $flight = $null
        continue
    }
    if ($line -match 'Loading \[NO-HOTAS ([^\]]+)\]') {
        if ($run) { $run.HOTAS = $Matches[1] }
        else { $hotas = $Matches[1] }
        continue
    }
    if ($line -match 'HOTAS mod buttons: (.+)') {
        if ($run) {
            $run.GpdButtons = @($Matches[1] -split ',\s*' | Where-Object { $_ -like 'GPD *' } | Sort-Object -Unique).Count
        }
        continue
    }
    if ($line -notmatch 'Ground Point Designator\]') { continue }
    $text = ($line -split 'Ground Point Designator\]\s*',2)[1]
    if ($text -match '^NO-GPD profile: (.+)') {
        $session++
        $run = [pscustomobject]@{
            Session=$session; Version=$version; Profile=$Matches[1]; HOTAS=$hotas; GpdButtons=$null
            ReleaseHooks=$false; Optical=$false; Laser=$false; Atlatl=$false; WarningsOrErrors=0
        }
        $sessions.Add($run)
        $flight = $version = $hotas = $null
        $legacy = @{}
        $aircraft = $weapon = '?'
    }
    if ($run) {
        if ($line -match '\[(Warning|Error|Fatal)\s*:\s*Ground Point Designator\]') { $run.WarningsOrErrors++ }
        if ($text -like 'Native Select, target camera and single-player release hooks ready*') { $run.ReleaseHooks = $true }
        if ($text -eq 'Optical native point updates ready') { $run.Optical = $true }
        if ($text -eq 'Laser native point timing ready') { $run.Laser = $true }
        if ($text -eq 'AGM-76 Atlatl point hooks ready') { $run.Atlatl = $true }
    }
    if ($text -match '^Point controls active: (.+)') {
        $aircraft = $Matches[1]
        $flight = [pscustomobject]@{
            Session=$session; Aircraft=$aircraft; Font=$null; Placed=0; Saved=0; Assignments=0
        }
        $flights.Add($flight)
        $legacy = @{}
        $weapon = '?'
    }
    if ($flight) {
        if ($text -match '^Marker font: (.+)') { $flight.Font = $Matches[1] }
        if ($text -match '^GPD: Placed G\d+') { $flight.Placed++ }
        if ($text -eq 'GPD: Marker settings saved') { $flight.Saved++ }
    }
    if ($text -match '^Local release: (.+?) / ') { $weapon = $Matches[1]; continue }
    $id = $null
    if ($text -match '; shot=(\d+); weapon=([^;]+)') {
        $id = "${session}:$($Matches[1])"
        $code = $Matches[2]
    }
    if ($text -match '^GPD: Assigned (G\d+) ') {
        $point = $Matches[1]
        if ($id) {
            if ($byId.ContainsKey($id)) { $duplicates++; continue }
            $byId[$id] = [pscustomobject]@{
                Aircraft=$aircraft; Point=$point; Shot=$id; Weapon=$code
                Event='Open'; Metres=$null; Reason=''; Match='ID'
            }
            $rows.Add($byId[$id])
        } else {
            # Until all overlapping shots finish, any earlier weapon might
            # still be in flight. Never assume release order equals impact order.
            if (!$legacy[$point]) { $legacy[$point] = @{Count=0; Codes=@{}} }
            $legacy[$point].Count++
            $legacy[$point].Codes[$weapon] = $true
        }
        $weapon = '?'
        $assignments++
        if ($flight) { $flight.Assignments++ }
        $unresolved++
        continue
    }
    $distance = $null
    $reason = ''
    if ($text -match '^(G\d+)\s+(Terrain|Armor|Detonation)\s+\|\s+(\d+(?:[.,]\d+)?) m from point') {
        $point, $kind = $Matches[1], $Matches[2]
        $distance = [double]($Matches[3] -replace ',','.')
    } elseif ($text -match '^Tracking ended without recorded detonation: (G\d+);.*; reason=([^;]+)') {
        $point, $reason = $Matches[1], $Matches[2]
        $kind = 'Lost'
    } else { continue }
    if ($id -and $byId.ContainsKey($id)) {
        $row = $byId[$id]
        if ($row.Event -ne 'Open') { $duplicates++; continue }
        if ($row.Point -ne $point -or $row.Weapon -ne $code) { throw "Conflicting metadata for $id" }
        $row.Event, $row.Metres, $row.Reason = $kind, $distance, $reason
        $unresolved--
        continue
    }
    $matchType = 'No assignment'
    if (!$id) {
        $code = '?'
        $group = $legacy[$point]
        if ($group) {
            $code = ($group.Codes.Keys | Sort-Object) -join ' / '
            $matchType = if ($group.Codes.Count -gt 1) { 'Ambiguous' } else { 'Inferred' }
            $group.Count--
            if (!$group.Count) { $legacy.Remove($point) }
            $unresolved--
        }
    }
    $row = [pscustomobject]@{
        Aircraft=$aircraft; Point=$point; Shot=$id; Weapon=$code
        Event=$kind; Metres=$distance; Reason=$reason; Match=$matchType
    }
    $rows.Add($row)
    if ($id) { $byId[$id] = $row }
}
if (!$rows.Count -and !$assignments -and !$sessions.Count -and !$flights.Count) { throw 'No NO-GPD flight records found' }
$values = @($rows | Where-Object { $null -ne $_.Metres } | ForEach-Object Metres | Sort-Object)
$median = $null
if ($values.Count) {
    $mid = $values.Count -shr 1
    $median = ($values[$mid] + $values[$values.Count-1-$mid]) / 2
}
$summary = [pscustomobject]@{
    Assignments=$assignments; Detonations=$values.Count
    TrackingLost=@($rows | Where-Object Event -eq Lost).Count; Unresolved=$unresolved
    Ambiguous=@($rows | Where-Object Match -eq Ambiguous).Count
    Within10m=@($values | Where-Object { $_ -le 10 }).Count
    MedianMetres=$median; DuplicateIDs=$duplicates
}
if ($PassThru) {
    return [pscustomobject]@{
        Summary=$summary; Rows=$rows.ToArray(); Sessions=$sessions.ToArray(); Flights=$flights.ToArray()
    }
}
$sessions | Format-Table -AutoSize -Wrap
$flights | Format-Table -AutoSize -Wrap
if (!$assignments -and !$rows.Count) { Write-Output 'No assignments or outcomes recorded.'; return }
$summary | Format-List
$rows | Format-Table -AutoSize -Wrap
