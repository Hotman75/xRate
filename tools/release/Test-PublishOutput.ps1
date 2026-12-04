<#
.SYNOPSIS
  Checks a trimmed publish folder (App or Ext): architecture, required files, languages, Debug binaries.
.DESCRIPTION
  Checks, for the -Path folder:
   - <exe> at the root, PE machine 0x8664 (x64) / 0xAA64 (ARM64);
   - App: Microsoft.Windows.ApplicationModel.Background.UniversalBGTask.dll at the root, same machine;
   - at least one .winmd at the root;
   - resources.pri present and containing, for the application own resources (ms-resource://<id>/Resources/*),
     the 7 languages en-US, fr-FR, de-DE, es-ES, pt-BR, ja-JP, zh-Hans (makepri.exe dump from the Windows SDK);
   - no .pdb other than those of the xRate* assemblies (portable, normal in Release) and the one shipped by its NuGet package,
     of Microsoft.CommandPalette.Extensions;
   - no xRate* assembly compiled with DebuggableAttribute.DisableOptimizations (= Debug binary).
  Exit code 0 if everything is OK, 1 otherwise.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Path,
    [Parameter(Mandatory)][ValidateSet('App', 'Ext')][string]$Project,
    [Parameter(Mandatory)][ValidateSet('x64', 'ARM64')][string]$Platform
)
$ErrorActionPreference = 'Stop'

$expectedMachine = if ($Platform -eq 'x64') { 0x8664 } else { 0xAA64 }
$exeName = if ($Project -eq 'App') { 'xRate.App.exe' } else { 'xRateExt.exe' }
$languages = 'EN-US', 'FR-FR', 'DE-DE', 'ES-ES', 'PT-BR', 'JA-JP', 'ZH-HANS'
$errors = New-Object System.Collections.Generic.List[string]
function Fail([string]$m) { $script:errors.Add($m); Write-Host "  FAIL  $m" -ForegroundColor Red }
function Pass([string]$m) { Write-Host "  OK  $m" }

function Get-PeMachine([string]$File) {
    $fs = [IO.File]::OpenRead($File)
    try {
        $br = New-Object IO.BinaryReader($fs)
        $fs.Position = 0x3C
        $peOffset = $br.ReadInt32()
        $fs.Position = $peOffset
        if ($br.ReadUInt32() -ne 0x00004550) { return $null }
        return [int]$br.ReadUInt16()
    } finally { $fs.Dispose() }
}

# True if the managed assembly carries DebuggableAttribute with DisableOptimizations (0x100).
function Test-DebugAssembly([string]$File) {
    $fs = [IO.File]::OpenRead($File)
    try {
        $pe = New-Object System.Reflection.PortableExecutable.PEReader($fs)
        if (-not $pe.HasMetadata) { return $false }
        $md = [System.Reflection.Metadata.PEReaderExtensions]::GetMetadataReader($pe)
        foreach ($h in $md.GetAssemblyDefinition().GetCustomAttributes()) {
            $ca = $md.GetCustomAttribute($h)
            if ($ca.Constructor.Kind -ne [System.Reflection.Metadata.HandleKind]::MemberReference) { continue }
            $mr = $md.GetMemberReference([System.Reflection.Metadata.MemberReferenceHandle]$ca.Constructor)
            $tr = $md.GetTypeReference([System.Reflection.Metadata.TypeReferenceHandle]$mr.Parent)
            if ($md.GetString($tr.Name) -ne 'DebuggableAttribute') { continue }
            $blob = $md.GetBlobBytes($ca.Value)
            # Prolog 0x0001 (2 bytes), then:
            #  - ctor (bool isJITTrackingEnabled, bool isJITOptimizerDisabled): 2 booleans + NumNamed (2) = 6 bytes;
            #    isJITOptimizerDisabled = blob[3] ;
            #  - ctor (DebuggingModes): int32 + NumNamed (2) = 8 bytes; DisableOptimizations = bit 0x100.
            if ($blob.Length -eq 6) { return $blob[3] -ne 0 }
            if ($blob.Length -ge 8) { return (([BitConverter]::ToInt32($blob, 2)) -band 0x100) -ne 0 }
        }
        return $false
    } finally { $fs.Dispose() }
}

function Find-MakePri {
    $cmd = Get-Command makepri.exe -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    $kits = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\bin'
    if (Test-Path $kits) {
        $hit = Get-ChildItem $kits -Directory | Sort-Object { try { [version]$_.Name } catch { [version]'0.0' } } -Descending |
            ForEach-Object { Join-Path $_.FullName 'x64\makepri.exe' } | Where-Object { Test-Path $_ } | Select-Object -First 1
        if ($hit) { return $hit }
    }
    return $null
}

$Path = (Resolve-Path -LiteralPath $Path).Path
Write-Host "Checking $Project/${Platform}: $Path"

# 1. exe and UniversalBGTask
$exe = Join-Path $Path $exeName
if (-not (Test-Path -LiteralPath $exe)) { Fail "$exeName missing at the root" }
else {
    $m = Get-PeMachine $exe
    if ($m -eq $expectedMachine) { Pass ("$exeName machine 0x{0:X}" -f $m) } else { Fail ("$exeName machine 0x{0:X}, expected 0x{1:X}" -f $m, $expectedMachine) }
}
if ($Project -eq 'App') {
    $bg = Join-Path $Path 'Microsoft.Windows.ApplicationModel.Background.UniversalBGTask.dll'
    if (-not (Test-Path -LiteralPath $bg)) { Fail 'UniversalBGTask.dll missing at the root' }
    else {
        $m = Get-PeMachine $bg
        if ($m -eq $expectedMachine) { Pass ("UniversalBGTask.dll machine 0x{0:X}" -f $m) } else { Fail ("UniversalBGTask.dll machine 0x{0:X}, expected 0x{1:X}" -f $m, $expectedMachine) }
    }
}

# 2. winmd
$winmd = @(Get-ChildItem -LiteralPath $Path -Filter *.winmd -File)
if ($winmd.Count -gt 0) { Pass "$($winmd.Count) .winmd at the root" } else { Fail 'no .winmd at the root' }

# 3. resources.pri and languages
$pri = Join-Path $Path 'resources.pri'
if (-not (Test-Path -LiteralPath $pri)) { Fail 'resources.pri missing' }
else {
    $makepri = Find-MakePri
    if (-not $makepri) { Fail 'makepri.exe not found (Windows SDK)' }
    else {
        $tmp = Join-Path ([IO.Path]::GetTempPath()) ("xrate-pri-" + [guid]::NewGuid().ToString('N'))
        New-Item -ItemType Directory -Path $tmp | Out-Null
        try {
            & $makepri dump /if $pri /of (Join-Path $tmp 'dump') /o | Out-Null
            $xmlPath = Join-Path $tmp 'dump.xml'
            if ($LASTEXITCODE -ne 0 -or -not (Test-Path $xmlPath)) { Fail 'makepri dump failed' }
            else {
                [xml]$x = Get-Content -LiteralPath $xmlPath -Raw
                $own = @($x.SelectNodes('//NamedResource') | Where-Object { $_.uri -match '^ms-resource://[^/]+/Resources/[^/]+$' })
                if ($own.Count -eq 0) { Fail 'no own resource (Resources/*) in resources.pri' }
                else {
                    $found = @{}
                    foreach ($n in $own) {
                        foreach ($c in $n.Candidate) {
                            if ($c.qualifiers -match 'Language-([A-Za-z-]+)') { $found[$Matches[1].ToUpperInvariant()] = $true }
                        }
                    }
                    $missing = @($languages | Where-Object { -not $found.ContainsKey($_) })
                    if ($missing.Count -eq 0) { Pass "resources.pri: 7 languages over $($own.Count) own resources" }
                    else { Fail "resources.pri: missing languages: $($missing -join ', ')" }
                }
            }
        } finally { Remove-Item -LiteralPath $tmp -Recurse -Force -ErrorAction SilentlyContinue }
    }
}

# 4. pdb and Debug binaries
$pdb = @(Get-ChildItem -LiteralPath $Path -Recurse -Filter *.pdb -File | Where-Object { $_.Name -notlike 'xRate*' -and $_.Name -ne 'Microsoft.CommandPalette.Extensions.pdb' })
if ($pdb.Count -eq 0) { Pass 'no .pdb outside xRate* (and Microsoft.CommandPalette.Extensions.pdb, shipped by its NuGet package)' } else { Fail "unexpected pdb: $(($pdb | Select-Object -First 5 -ExpandProperty Name) -join ', ')" }

$debugBins = @()
foreach ($f in Get-ChildItem -LiteralPath $Path -File -Filter 'xRate*' | Where-Object { $_.Extension -in '.dll', '.exe' }) {
    try { if (Test-DebugAssembly $f.FullName) { $debugBins += $f.Name } } catch { }
}
if ($debugBins.Count -eq 0) { Pass 'no Debug xRate* assembly (DisableOptimizations)' } else { Fail "assemblies built in Debug: $($debugBins -join ', ')" }

if ($errors.Count -gt 0) { Write-Host "$Project/${Platform}: $($errors.Count) check(s) failed" -ForegroundColor Red; exit 1 }
Write-Host "$Project/${Platform}: checks OK"
exit 0
