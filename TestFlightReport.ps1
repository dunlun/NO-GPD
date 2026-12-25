$ErrorActionPreference = 'Stop'
$log = [IO.Path]::GetTempFileName()
function Report([string[]]$lines) {
    $lines | ForEach-Object { "[Info   :Ground Point Designator] $_" } |
        Set-Content -LiteralPath $log -Encoding UTF8
    & "$PSScriptRoot\FlightReport.ps1" $log -PassThru
}
try {
    $r = Report @(
        'NO-GPD profile: Vanilla'
        'GPD: Assigned G01 / 1 of 1; shot=1; weapon=GPO-2P; release delta XYZ=(1, 2, 3)'
        'GPD: Assigned G01 / 1 of 1; shot=2; weapon=GPO-500'
        'G01  Terrain  |  43.7 m from point; shot=2; weapon=GPO-500; flight=4.3s'
        'G01  Terrain  |  43.7 m from point; shot=2; weapon=GPO-500; flight=4.3s'
        'Tracking ended without recorded detonation: G01; shot=1; weapon=GPO-2P; reason=projectile disabled; tracked=6.0s'
        'NO-GPD profile: Aryx'
        'GPD: Assigned G01 / 1 of 1; shot=1; weapon=PAB-125'
        'G01  Armor  |  0,0 m from point; shot=1; weapon=PAB-125; flight=8,3s'
        'GPD: Assigned G02 / 1 of 1; shot=2; weapon=PAB-250'
    )
    $s = $r.Summary
    if ($s.Assignments -ne 4 -or $s.Detonations -ne 2 -or $s.Unresolved -ne 1 -or
        $s.TrackingLost -ne 1 -or $s.DuplicateIDs -ne 1 -or $s.Within10m -ne 1 -or
        $s.MedianMetres -ne 21.85 -or $r.Rows[0].Reason -ne 'projectile disabled' -or
        $r.Rows[1].Metres -ne 43.7 -or $r.Rows[3].Event -ne 'Open') { throw 'Shot ID report failed' }
    $r = Report @(
        'Local release: GPO-2P / Auger'
        'GPD: Assigned G01 / 1 of 1'
        'Local release: GPO-500 / GPO-500'
        'GPD: Assigned G01 / 1 of 1'
        'G01  Terrain  |  43.7 m from point; flight=4.3s'
        'Local release: PAB-125 / PAB-125'
        'GPD: Assigned G01 / 1 of 1'
        'G01  Terrain  |  7.6 m from point; flight=9.6s'
        'Point controls active: next aircraft'
        'Local release: AGM-48 / AGM-48'
        'GPD: Assigned G01 / 1 of 1'
        'G01  Armor  |  0.4 m from point; flight=4.3s'
    )
    if ($r.Summary.Ambiguous -ne 2 -or $r.Summary.Unresolved -ne 1 -or
        $r.Summary.MedianMetres -ne 7.6 -or $r.Rows[2].Weapon -ne 'AGM-48') {
        throw 'Legacy report failed'
    }
    $r = Report @('GPD: Assigned G01 / 1 of 1; shot=9; weapon=PAB-125')
    if ($r.Summary.Unresolved -ne 1 -or $null -ne $r.Summary.MedianMetres) { throw 'Open shot failed' }
    @(
        '[Info : BepInEx] Loading [Ground Point Designator 0.9.6]'
        '[Info :Ground Point Designator] NO-GPD profile: Aryx-CNO-EVIL'
        '[Info :Ground Point Designator] Optical native point updates ready'
        '[Info : BepInEx] Loading [NO-HOTAS 0.10.0]'
        '[Info : NO-HOTAS] HOTAS mod buttons: GPD Place, CNO Other, GPD Menu Up, GPD Place'
        '[Info :Ground Point Designator] Point controls active: Pilot [FS-12 Revoker]'
        '[Info :Ground Point Designator] Marker font: Brass Mono Cozy'
        '[Info :Ground Point Designator] GPD: Placed G01'
        '[Info :Ground Point Designator] GPD: Marker settings saved'
        '[Info :Ground Point Designator] Point controls active: Pilot [KR-67 Ifrit]'
        '[Warning :Ground Point Designator] Example warning'
        '[Info :Ground Point Designator] NO-GPD profile: Vanilla'
    ) | Set-Content -LiteralPath $log -Encoding UTF8
    $r = & "$PSScriptRoot\FlightReport.ps1" $log -PassThru
    $run = $r.Sessions[0]
    if ($r.Rows.Count -or $r.Summary.Assignments -or $r.Sessions.Count -ne 2 -or
        $run.Version -ne '0.9.6' -or $run.HOTAS -ne '0.10.0' -or $run.GpdButtons -ne 2 -or
        !$run.Optical -or $run.Laser -or $run.WarningsOrErrors -ne 1 -or $r.Sessions[1].HOTAS -or
        $r.Flights.Count -ne 2 -or $r.Flights[0].Font -ne 'Brass Mono Cozy' -or
        $r.Flights[0].Placed -ne 1 -or $r.Flights[0].Saved -ne 1 -or $r.Flights[1].Placed) {
        throw 'Initialization report failed'
    }
    Write-Host 'Flight report tests passed'
} finally {
    Remove-Item -LiteralPath $log
}
