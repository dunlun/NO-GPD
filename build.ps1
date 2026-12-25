param([string]$Game = 'E:\SteamLibrary\steamapps\common\Nuclear Option',
    [string]$Compiler = "$env:LOCALAPPDATA\Temp\opencode\gpd-roslyn\tasks\net472\csc.exe")
$ErrorActionPreference = 'Stop'
$out = (New-Item -ItemType Directory -Force "$PSScriptRoot\bin").FullName
if (!(Test-Path $Compiler)) { throw 'Set -Compiler to Roslyn csc.exe (Microsoft.Net.Compilers.Toolset 4.8.0, tasks/net472).' }
& $compiler /nologo "/out:$out\Test.exe" "$PSScriptRoot\Points.cs" "$PSScriptRoot\Test.cs" "$PSScriptRoot\Compatibility.cs" "$PSScriptRoot\ImpactWatch.cs" "$PSScriptRoot\Readout.cs"
if ($LASTEXITCODE) { throw 'Test build failed' }
& "$out\Test.exe"
if ($LASTEXITCODE) { throw 'Tests failed' }
& "$PSScriptRoot\TestFlightReport.ps1"
$modules = 'mscorlib','System','System.Core','netstandard','UnityEngine','UnityEngine.CoreModule',
    'UnityEngine.InputLegacyModule','UnityEngine.PhysicsModule','UnityEngine.IMGUIModule',
    'UnityEngine.UI','UnityEngine.UIModule','Unity.TextMeshPro','UnityEngine.TextRenderingModule',
    'Mirage','Mirage.SocketLayer','UniTask','Rewired_Core','Unity.Collections','Assembly-CSharp'
$refs = $modules | ForEach-Object { "/reference:$Game\NuclearOption_Data\Managed\$_.dll" }
$refs += "/reference:$Game\BepInEx\core\BepInEx.dll"
$refs += "/reference:$Game\BepInEx\core\0Harmony.dll"
$dist = (New-Item -ItemType Directory -Force "$PSScriptRoot\dist").FullName
$profiles = [ordered]@{
    'Vanilla' = 'VANILLA'
    'Aryx' = 'ARYX'
    'CNO-EVIL' = 'CNO'
    'Aryx-CNO-EVIL' = 'ARYX;CNO'
}
$null = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$Game\BepInEx\core\Mono.Cecil.dll"))
$gameAssembly = [Mono.Cecil.AssemblyDefinition]::ReadAssembly("$Game\NuclearOption_Data\Managed\Assembly-CSharp.dll")
try {
    $module = $gameAssembly.MainModule
    $missile = $module.GetType('Missile')
    $hud = $module.GetType('CombatHUD')
    $markers = $module.GetType('NuclearOption.PhysicalHUD.PhysicalHUDMarkerManager')
    foreach ($field in 'jobHandle','activeMarkers','markerSizeFactor','markerScaleMultiplier','cachedSelectedColor') {
        if ($markers.Fields.Name -notcontains $field) { throw "Missing native marker field: $field" }
    }
    $hmd = $module.GetType('NuclearOption.PhysicalHUD.PhysicalHMDCenter')
    if ($markers.Methods.Name -notcontains 'Refresh' -or
        $hmd.Methods.Name -notcontains 'UpdateTargetInfo' -or
        $hmd.Fields.FullName -notcontains 'TMPro.TextMeshPro NuclearOption.PhysicalHUD.PhysicalHMDCenter::targetInfo' -or
        $hud.Methods.FullName -notcontains 'System.Boolean CombatHUD::ShowTargetInfo()') {
        throw 'Native marker rendering or target text API changed'
    }
    $selector = $module.GetType('TargetListSelector')
    $item = $module.GetType('TargetListSelector_UnitItem')
    if ($selector.Fields.Name -notcontains 'container' -or $selector.Fields.Name -notcontains 'unitPrefab' -or
        $item.Fields.Name -notcontains 'unitName' -or $item.Fields.Name -notcontains 'unitDist') {
        throw 'Target list layout fields changed'
    }
    $marker = $module.GetType('TargetMarker')
    if ($hud.Fields.FullName -notcontains 'TMPro.TextMeshProUGUI CombatHUD::targetInfo' -or
        $marker.Fields.FullName -notcontains 'UnityEngine.UI.Text TargetMarker::infoName' -or
        $marker.Fields.FullName -notcontains 'UnityEngine.UI.Text TargetMarker::infoRange') {
        throw 'Native marker text fields changed'
    }
    $screen = $module.GetType('TargetScreenUI')
    if ($module.GetType('TargetCam').Fields.Name -notcontains 'targetScreenUI' -or
        $screen.Methods.FullName -notcontains 'System.Void TargetScreenUI::ToggleInfoDisplay(System.Boolean)') {
        throw 'Target display API changed'
    }
    foreach ($field in 'cam','scaleVector','bottomLeft','targetBoxSprite','targetLockBox','displayingInfo','typeText','noLock',
        'pilotText','distance','heading','altitude','rel_altitude','gridText','magText','modeText',
        'bearingText','bearingImg','speed','rel_speed') {
        if ($screen.Fields.Name -notcontains $field) { throw "Missing target screen field: $field" }
    }
    $frame = $module.GetType('TargetCam').Methods | Where-Object Name -eq GetPositionAndSize
    $detonate = $missile.Methods | Where-Object Name -eq Detonate
    if (($frame.Parameters.Name -join ',') -ne 'targets,position,size' -or
        ($detonate.Parameters.Name -join ',') -ne 'normal,hitArmor,hitTerrain') {
        throw 'Camera or detonation signature changed'
    }
    $select = $hud.Methods | Where-Object Name -eq TargetSelect
    if ($missile.Methods.FullName -notcontains 'System.Void Missile::LocalStart()' -or
        $missile.Fields.FullName -notcontains 'MissileSeeker Missile::seeker' -or
        $missile.Fields.FullName -notcontains 'Unit Missile::target' -or
        $select.Parameters[0].Name -ne 'paint' -or
        $hud.Methods.Name -notcontains 'DeselectLast' -or
        $hud.Methods.FullName -notcontains 'System.Void CombatHUD::DeselectAll(System.Boolean)' -or
        $module.GetType('DynamicMap').Methods.Name -notcontains 'SelectFromMap') {
        throw 'Game API changed; review the Harmony hooks.'
    }
    if ($module.GetType('WeaponManager').Methods.FullName -notcontains 'System.Void WeaponManager::Fire()') {
        throw 'Weapon release API changed'
    }
    foreach ($type in 'OpticalSeeker','OpticalSeekerBomb','LaserSeeker','OpticalSeekerCruiseMissile') {
        $fields = $module.GetType($type).Fields.FullName
        if ($fields -notcontains "GlobalPosition ${type}::knownPos" -or
            $fields -notcontains "UnityEngine.Vector3 ${type}::knownVel") { throw "Changed seeker: $type" }
    }
    foreach ($name in 'HUDBombingState','NuclearOption.PhysicalHUD.PhysicalHUDBombingState') {
        $state = $module.GetType($name)
        $update = $state.Methods | Where-Object Name -eq UpdateWeaponDisplay
        $loop = @($update.Body.Instructions | Where-Object {$_.OpCode.Name -eq 'ldarg.2'})
        if ($loop.Count -ne 1 -or $loop[0].Next.Operand.Name -ne 'GetEnumerator' -or
            $loop[0].Previous.Previous.OpCode.Name -ne 'ldc.i4.0' -or
            $loop[0].Previous.Previous.Previous.Previous.Operand.FullName -ne 'UnityEngine.Vector3 UnityEngine.Vector3::get_zero()' -or
            $state.Fields.FullName -notcontains "WeaponStation ${name}::weaponStation" -or
            $state.Fields.Name -notcontains 'averageTargetPosition') { throw "Changed bombing target loop: $name" }
        foreach ($store in $loop[0].Previous, $loop[0].Previous.Previous.Previous) {
            $index = switch ($store.OpCode.Name) {
                'stloc.1' {1}
                'stloc.2' {2}
                'stloc.s' {$store.Operand.Index}
                'stloc' {$store.Operand.Index}
                default {throw "Changed bombing local: $name"}
            }
            $expected = if ($store -eq $loop[0].Previous) {'System.Int32'} else {'UnityEngine.Vector3'}
            if ($update.Body.Variables[$index].VariableType.FullName -ne $expected) {
                throw "Changed bombing accumulator: $name"
            }
        }
    }
    foreach ($name in 'HUDMissileState','NuclearOption.PhysicalHUD.PhysicalHUDMissileState') {
        $state = $module.GetType($name)
        $text = $state.Methods | Where-Object Name -eq DisplayText
        if (@($text.Body.Instructions | Where-Object {$_.Operand.Name -eq 'get_Count'}).Count -ne 2 -or
            $state.Methods.Name -notcontains 'ResetRange') { throw "Changed display checks: $name" }
        foreach ($field in 'minTargetDist','maxTargetDist','maxTargetAngle','maxRange','noEscapeRange','weaponStation','prefabMissile') {
            if ($state.Fields.Name -notcontains $field) { throw "Missing $name field $field" }
        }
    }
    $optical = $module.GetType('OpticalSeeker')
    $send = $optical.Methods | Where-Object Name -eq SendTargetInfo
    $calc = $optical.Methods | Where-Object Name -eq CalcDistAndTimeToTarget
    $guard = @($send.Body.Instructions | Where-Object {
        $_.Operand.Name -eq 'op_Inequality' -and $_.Previous.OpCode.Name -eq 'ldnull' -and
        $_.Previous.Previous.Operand.FullName -eq 'Unit MissileSeeker::targetUnit' -and
        $_.Next.OpCode.Name -like 'brfalse*'
    })
    if ($guard.Count -ne 1 -or $optical.Methods.FullName -notcontains 'System.Void OpticalSeeker::SlowChecks()' -or
        $calc.FullName -ne 'System.Void OpticalSeeker::CalcDistAndTimeToTarget()' -or $calc.IsStatic -or
        $module.GetType('MissileSeeker').Fields.FullName -notcontains 'Missile MissileSeeker::missile' -or
        $optical.Fields.FullName -notcontains 'System.Single OpticalSeeker::targetDist') {
        throw 'Optical point update API changed'
    }
    foreach ($field in 'targetDist','timeToTarget') {
        if (!($calc.Body.Instructions | Where-Object {$_.OpCode.Name -eq 'stfld' -and $_.Operand.Name -eq $field})) {
            throw "Optical seeker no longer updates $field"
        }
    }
    $laser = $module.GetType('LaserSeeker').Methods | Where-Object Name -eq SendTargetInfo
    $laserGuard = @($laser.Body.Instructions | Where-Object {
        $_.Operand.Name -eq 'op_Inequality' -and $_.Previous.OpCode.Name -eq 'ldnull' -and
        $_.Previous.Previous.Operand.FullName -eq 'Unit MissileSeeker::targetUnit' -and
        $_.Next.OpCode.Name -like 'brfalse*'
    })
    if ($laserGuard.Count -ne 1) { throw 'Laser seeker point check changed' }
    foreach ($field in 'targetDist','timeToTarget') {
        if (!($laser.Body.Instructions | Where-Object {
            $_.Offset -gt $laserGuard[0].Offset -and $_.Offset -lt $laserGuard[0].Next.Operand.Offset -and
            $_.OpCode.Name -eq 'stfld' -and $_.Operand.Name -eq $field
        })) { throw "Laser timing block changed: $field" }
    }
    $bomb = $module.GetType('OpticalSeekerBomb').Methods | Where-Object Name -eq SlowChecks
    if ($bomb.Body.Instructions.Operand.Name -notcontains 'knownPos' -or
        $bomb.Body.Instructions.Operand.Name -notcontains 'timeToTarget') {throw 'Bomb timing changed'}
    Write-Host 'Verified optical, laser and conventional bomb timing paths'
    $cruise = $module.GetType('OpticalSeekerCruiseMissile')
    $slow = $cruise.Methods | Where-Object Name -eq SlowChecks
    if (@($slow.Body.Instructions | Where-Object {$_.Operand.Name -eq 'op_Equality'}).Count -ne 1 -or
        $cruise.Methods.Name -notcontains 'PreTerminalMode' -or
        $cruise.Fields.Name -notcontains 'aimPos' -or $cruise.Fields.Name -notcontains 'terminalRange') {
        throw 'Cruise seeker API changed'
    }
    Write-Host 'Verified release, seeker, selection and target display metadata'
} finally { $gameAssembly.Dispose() }
Add-Type -AssemblyName System.IO.Compression.FileSystem
foreach ($name in $profiles.Keys) {
    $folder = (New-Item -ItemType Directory -Force "$out\$name").FullName
    $dll = "$folder\NO-GPD.dll"
    & $compiler /nologo /noconfig /nostdlib /target:library "/define:$($profiles[$name])" "/out:$dll" @refs "$PSScriptRoot\Points.cs" "$PSScriptRoot\Plugin.cs" "$PSScriptRoot\Profile.cs" "$PSScriptRoot\Compatibility.cs" "$PSScriptRoot\ImpactWatch.cs" "$PSScriptRoot\PointMonitor.cs" "$PSScriptRoot\Readout.cs" "$PSScriptRoot\PointList.cs" "$PSScriptRoot\NativeDisplay.cs" "$PSScriptRoot\NativeMarkers.cs" "$PSScriptRoot\Glide.cs"
    if ($LASTEXITCODE) { throw "Plugin build failed: $name" }

    # Verify the compiled plugin without launching Unity or loading either add-on.
    $assembly = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($dll)
    try {
        $module = $assembly.MainModule
        $label = $module.GetType('Profile').Fields[0].Constant
        if ($label -ne $name) { throw "Profile mismatch: $label vs $name" }
        $type = $module.GetType('GroundPointDesignator')
        $attrs = $type.CustomAttributes
        $register = $type.Methods | Where-Object Name -eq RegisterNoHotas
        if (!$register.IsPublic -or $register.IsStatic -or
            $register.FullName -cne 'System.Void GroundPointDesignator::RegisterNoHotas(System.Func`3<System.String,System.String,System.Func`1<System.Boolean>>)' -or
            $module.AssemblyReferences.Name -match 'Hotas') { throw "Optional HOTAS interface changed: $name" }
        $buttons = @($register.Body.Instructions | Where-Object {
            $_.OpCode.Name -eq 'ldstr' -and $_.Operand -like 'GPD *'
        } | ForEach-Object Operand)
        $expectedButtons = 'Place','Cycle','Remove','Clear all','Visibility','Settings','Menu Up','Menu Down','Menu Left','Menu Right','Menu Save'
        if (($buttons -join '|') -cne ('GPD ' + ($expectedButtons -join '|GPD '))) {
            throw "Unexpected HOTAS bindings: $name"
        }
        $plugin = $attrs | Where-Object { $_.AttributeType.Name -eq 'BepInPlugin' }
        $version = $plugin.ConstructorArguments[2].Value
        $expected = @()
        if ($name -match 'Aryx') { $expected += 'AryxWeaponryExpansion' }
        if ($name -match 'CNO') { $expected += 'com.cnoevil.nuclearoption.overhaul' }
        $deps = @($attrs | Where-Object { $_.AttributeType.Name -eq 'BepInDependency' })
        if ($deps.Count -ne $expected.Count) { throw "Dependency count mismatch: $name" }
        foreach ($id in $expected) {
            # BepInEx uses a short UTF-8 identifier followed by the Int32 dependency flag.
            $blob = [byte[]](@(1,0,$id.Length) + [Text.Encoding]::UTF8.GetBytes($id) + @(1,0,0,0,0,0))
            if (!($deps | Where-Object { [BitConverter]::ToString($_.GetBlob()) -eq [BitConverter]::ToString($blob) })) {
                throw "Missing hard dependency: $id"
            }
        }
    } finally { $assembly.Dispose() }
    $zip = "$dist\NO-GPD-$version-$name.zip"
    Compress-Archive -Path $dll -DestinationPath $zip -Force
    $archive = [IO.Compression.ZipFile]::OpenRead($zip)
    try {
        if ($archive.Entries.Count -ne 1 -or $archive.Entries[0].FullName -cne 'NO-GPD.dll') {
            throw "Unexpected package layout: $name"
        }
        $stream = $archive.Entries[0].Open()
        try {
            if ((Get-FileHash -InputStream $stream).Hash -ne (Get-FileHash $dll).Hash) {
                throw "Packaged DLL mismatch: $name"
            }
        } finally { $stream.Dispose() }
    } finally { $archive.Dispose() }
    Write-Host "Verified and packaged $zip"
}
Copy-Item "$out\Vanilla\NO-GPD.dll" "$out\NO-GPD.dll" -Force
