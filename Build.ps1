param(
    [Parameter(Mandatory = $true)]
    [string]$GameDir,

    [string]$CnoDllPath,

    [string]$OutputDir = (Join-Path $PSScriptRoot 'out')
)

$ErrorActionPreference = 'Stop'
if (!(Test-Path -LiteralPath $GameDir -PathType Container)) {
    throw "Game folder not found: $GameDir"
}
$GameDir = (Resolve-Path -LiteralPath $GameDir).Path
$managed = Join-Path $GameDir 'NuclearOption_Data\Managed'
$bep = Join-Path $GameDir 'BepInEx'

if (!$CnoDllPath) {
    $plugins = Join-Path $bep 'plugins'
    $CnoDllPath = Join-Path $plugins 'CNO-EVIL\CNOEVIL.dll'
    if (Test-Path -LiteralPath $plugins -PathType Container) {
        $candidates = @(Get-ChildItem -LiteralPath $plugins -Recurse -File -Filter 'CNOEVIL.dll')
        if ($candidates.Count -gt 1) {
            throw 'Multiple copies of CNOEVIL.dll found. Use -CnoDllPath to select CNO-EVIL 1.1.7.1.'
        }
        if ($candidates.Count -eq 1) {
            $CnoDllPath = $candidates[0].FullName
        }
    }
}
if (Test-Path -LiteralPath $CnoDllPath -PathType Leaf) {
    $cnoVersion = [Reflection.AssemblyName]::GetAssemblyName((Resolve-Path -LiteralPath $CnoDllPath).Path).Version
    if ($cnoVersion -lt [version]'1.1.7.1') {
        throw "Expected CNO-EVIL 1.1.7.1 or later, found $cnoVersion."
    }
}

$references = @(
    'mscorlib.dll'
    'System.dll'
    'System.Core.dll'
    'netstandard.dll'
    'Assembly-CSharp.dll'
    'UniTask.dll'
    'Mirage.dll'
    'UnityEngine.dll'
    'UnityEngine.CoreModule.dll'
    'UnityEngine.PhysicsModule.dll'
    'UnityEngine.IMGUIModule.dll'
    'UnityEngine.InputLegacyModule.dll'
    'UnityEngine.TextRenderingModule.dll'
    'UnityEngine.UIModule.dll'
    'UnityEngine.UI.dll'
    'Unity.TextMeshPro.dll'
) | ForEach-Object { Join-Path $managed $_ }
$references += Join-Path $bep 'core\BepInEx.dll'
$references += Join-Path $bep 'core\0Harmony.dll'
$references += $CnoDllPath
$missing = @($references | Where-Object { !(Test-Path -LiteralPath $_ -PathType Leaf) })
if ($missing.Count) {
    throw ("Required files are missing. Check -GameDir and the BepInEx and CNO-EVIL installations." +
        [Environment]::NewLine + ($missing -join [Environment]::NewLine))
}

$dotnet = Get-Command dotnet -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
if (!$dotnet) {
    throw 'Install a .NET SDK and make sure dotnet is on PATH.'
}
$sdk = & $dotnet.Source --list-sdks | Select-Object -Last 1
if ($LASTEXITCODE -ne 0 -or $sdk -notmatch '^([^ ]+) \[(.+)\]$') {
    throw 'Install a .NET SDK with the Roslyn C# compiler.'
}
$compiler = Join-Path (Join-Path $Matches[2] $Matches[1]) 'Roslyn\bincore\csc.dll'
if (!(Test-Path -LiteralPath $compiler -PathType Leaf)) {
    throw "Roslyn compiler not found: $compiler"
}

New-Item -ItemType Directory -Path $OutputDir -Force | Out-Null
$output = Join-Path (Resolve-Path -LiteralPath $OutputDir).Path 'CnoCustomMfd.dll'
$arguments = @('-nologo', '-target:library', '-optimize+', '-deterministic+', '-nostdlib+',
    '-warnaserror+', '-utf8output', ('-out:' + $output))
$arguments += $references | ForEach-Object { '-r:' + (Resolve-Path -LiteralPath $_).Path }
$arguments += Get-ChildItem -LiteralPath $PSScriptRoot -File -Filter '*.cs' | ForEach-Object FullName
& $dotnet.Source $compiler @arguments
if ($LASTEXITCODE -ne 0) {
    throw "C# compilation failed (exit code $LASTEXITCODE)."
}
Get-Item -LiteralPath $output
