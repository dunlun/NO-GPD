param([string]$Game = 'E:\SteamLibrary\steamapps\common\Nuclear Option')
$ErrorActionPreference = 'Stop'
$out = (New-Item -ItemType Directory -Force "$PSScriptRoot\bin").FullName
$compiler = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $compiler /nologo "/out:$out\Test.exe" "$PSScriptRoot\Points.cs" "$PSScriptRoot\Test.cs" "$PSScriptRoot\Compatibility.cs"
if ($LASTEXITCODE) { throw 'Test build failed' }
& "$out\Test.exe"
if ($LASTEXITCODE) { throw 'Tests failed' }
$modules = 'mscorlib','System','System.Core','netstandard','UnityEngine','UnityEngine.CoreModule',
    'UnityEngine.InputLegacyModule','UnityEngine.PhysicsModule','UnityEngine.IMGUIModule',
    'UnityEngine.UI','UnityEngine.UIModule','Unity.TextMeshPro','UnityEngine.TextRenderingModule',
    'Mirage','Mirage.SocketLayer','UniTask','Assembly-CSharp'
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
    $seeker = $gameAssembly.MainModule.GetType('OpticalSeekerBomb')
    $base = $gameAssembly.MainModule.GetType('MissileSeeker')
    $init = $seeker.Methods | Where-Object { $_.FullName -eq 'System.Void OpticalSeekerBomb::Initialize(Unit,GlobalPosition)' }
    if (!$init -or $init.Parameters[0].Name -ne 'target' -or
        $seeker.BaseType.FullName -ne $base.FullName -or
        $base.Fields.FullName -notcontains 'Missile MissileSeeker::missile' -or
        $seeker.Fields.FullName -notcontains 'GlobalPosition OpticalSeekerBomb::knownPos' -or
        $seeker.Fields.FullName -notcontains 'UnityEngine.Vector3 OpticalSeekerBomb::knownVel') {
        throw 'Game seeker API changed; review the Harmony hook.'
    }
    Write-Host 'Verified optical seeker hook signature and fields'
} finally { $gameAssembly.Dispose() }
foreach ($name in $profiles.Keys) {
    $folder = (New-Item -ItemType Directory -Force "$out\$name").FullName
    $dll = "$folder\NO-GPD.dll"
    & $compiler /nologo /noconfig /nostdlib /target:library "/define:$($profiles[$name])" "/out:$dll" @refs "$PSScriptRoot\Points.cs" "$PSScriptRoot\Plugin.cs" "$PSScriptRoot\Profile.cs" "$PSScriptRoot\Compatibility.cs"
    if ($LASTEXITCODE) { throw "Plugin build failed: $name" }

    # Verify the compiled plugin without launching Unity or loading either add-on.
    $assembly = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($dll)
    try {
        $module = $assembly.MainModule
        $label = $module.GetType('Profile').Fields[0].Constant
        if ($label -ne $name) { throw "Profile mismatch: $label vs $name" }
        $attrs = $module.GetType('GroundPointDesignator').CustomAttributes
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
    Write-Host "Verified and packaged $zip"
}
Copy-Item "$out\Vanilla\NO-GPD.dll" "$out\NO-GPD.dll" -Force
