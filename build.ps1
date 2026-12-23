param([string]$Game = 'E:\SteamLibrary\steamapps\common\Nuclear Option')
$ErrorActionPreference = 'Stop'
$out = (New-Item -ItemType Directory -Force "$PSScriptRoot\bin").FullName
$compiler = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $compiler /nologo "/out:$out\Test.exe" "$PSScriptRoot\Points.cs" "$PSScriptRoot\Test.cs"
if ($LASTEXITCODE) { throw 'Test build failed' }
& "$out\Test.exe"
if ($LASTEXITCODE) { throw 'Tests failed' }
$modules = 'mscorlib','System','System.Core','netstandard','UnityEngine','UnityEngine.CoreModule',
    'UnityEngine.InputLegacyModule','UnityEngine.PhysicsModule','UnityEngine.IMGUIModule',
    'UnityEngine.UI','UnityEngine.UIModule','Unity.TextMeshPro','UnityEngine.TextRenderingModule',
    'Mirage','Mirage.SocketLayer','UniTask','Assembly-CSharp'
$refs = $modules | ForEach-Object { "/reference:$Game\NuclearOption_Data\Managed\$_.dll" }
$refs += "/reference:$Game\BepInEx\core\BepInEx.dll"
& $compiler /nologo /noconfig /nostdlib /target:library "/out:$out\NO-GPD.dll" @refs "$PSScriptRoot\Points.cs" "$PSScriptRoot\Plugin.cs"
if ($LASTEXITCODE) { throw 'Plugin build failed' }
[Reflection.AssemblyName]::GetAssemblyName("$out\NO-GPD.dll").Name
