<#
.SYNOPSIS
  Contrôle d'un dossier de publication trimée (App ou Ext) : architecture, fichiers requis, langues, binaires Debug.
.DESCRIPTION
  Vérifie, pour le dossier -Path :
   - <exe> à la racine, machine PE 0x8664 (x64) / 0xAA64 (ARM64) ;
   - App : Microsoft.Windows.ApplicationModel.Background.UniversalBGTask.dll à la racine, même machine ;
   - au moins un .winmd à la racine ;
   - resources.pri présent et contenant, pour les ressources propres à l'application (ms-resource://<id>/Resources/*),
     les 7 langues en-US, fr-FR, de-DE, es-ES, pt-BR, ja-JP, zh-Hans (makepri.exe dump du Windows SDK) ;
   - aucun .pdb autre que ceux des assemblies xRate* (portables, normaux en Release) et celui, livré par son NuGet,
     de Microsoft.CommandPalette.Extensions ;
   - aucun assembly xRate* compilé avec DebuggableAttribute.DisableOptimizations (= binaire Debug).
  Code de sortie 0 si tout est OK, 1 sinon.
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
function Fail([string]$m) { $script:errors.Add($m); Write-Host "  KO  $m" -ForegroundColor Red }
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

# Vrai si l'assembly managé porte DebuggableAttribute avec DisableOptimizations (0x100).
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
            # Prolog 0x0001 (2 octets), puis :
            #  - ctor (bool isJITTrackingEnabled, bool isJITOptimizerDisabled) : 2 booléens + NumNamed (2) = 6 octets ;
            #    isJITOptimizerDisabled = blob[3] ;
            #  - ctor (DebuggingModes) : int32 + NumNamed (2) = 8 octets ; DisableOptimizations = bit 0x100.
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
Write-Host "Contrôle $Project/$Platform : $Path"

# 1. exe et UniversalBGTask
$exe = Join-Path $Path $exeName
if (-not (Test-Path -LiteralPath $exe)) { Fail "$exeName absent à la racine" }
else {
    $m = Get-PeMachine $exe
    if ($m -eq $expectedMachine) { Pass ("$exeName machine 0x{0:X}" -f $m) } else { Fail ("$exeName machine 0x{0:X}, attendu 0x{1:X}" -f $m, $expectedMachine) }
}
if ($Project -eq 'App') {
    $bg = Join-Path $Path 'Microsoft.Windows.ApplicationModel.Background.UniversalBGTask.dll'
    if (-not (Test-Path -LiteralPath $bg)) { Fail 'UniversalBGTask.dll absente de la racine' }
    else {
        $m = Get-PeMachine $bg
        if ($m -eq $expectedMachine) { Pass ("UniversalBGTask.dll machine 0x{0:X}" -f $m) } else { Fail ("UniversalBGTask.dll machine 0x{0:X}, attendu 0x{1:X}" -f $m, $expectedMachine) }
    }
}

# 2. winmd
$winmd = @(Get-ChildItem -LiteralPath $Path -Filter *.winmd -File)
if ($winmd.Count -gt 0) { Pass "$($winmd.Count) .winmd à la racine" } else { Fail 'aucun .winmd à la racine' }

# 3. resources.pri et langues
$pri = Join-Path $Path 'resources.pri'
if (-not (Test-Path -LiteralPath $pri)) { Fail 'resources.pri absent' }
else {
    $makepri = Find-MakePri
    if (-not $makepri) { Fail 'makepri.exe introuvable (Windows SDK)' }
    else {
        $tmp = Join-Path ([IO.Path]::GetTempPath()) ("xrate-pri-" + [guid]::NewGuid().ToString('N'))
        New-Item -ItemType Directory -Path $tmp | Out-Null
        try {
            & $makepri dump /if $pri /of (Join-Path $tmp 'dump') /o | Out-Null
            $xmlPath = Join-Path $tmp 'dump.xml'
            if ($LASTEXITCODE -ne 0 -or -not (Test-Path $xmlPath)) { Fail 'makepri dump a échoué' }
            else {
                [xml]$x = Get-Content -LiteralPath $xmlPath -Raw
                $own = @($x.SelectNodes('//NamedResource') | Where-Object { $_.uri -match '^ms-resource://[^/]+/Resources/[^/]+$' })
                if ($own.Count -eq 0) { Fail 'aucune ressource propre (Resources/*) dans resources.pri' }
                else {
                    $found = @{}
                    foreach ($n in $own) {
                        foreach ($c in $n.Candidate) {
                            if ($c.qualifiers -match 'Language-([A-Za-z-]+)') { $found[$Matches[1].ToUpperInvariant()] = $true }
                        }
                    }
                    $missing = @($languages | Where-Object { -not $found.ContainsKey($_) })
                    if ($missing.Count -eq 0) { Pass "resources.pri : 7 langues sur $($own.Count) ressources propres" }
                    else { Fail "resources.pri : langues absentes : $($missing -join ', ')" }
                }
            }
        } finally { Remove-Item -LiteralPath $tmp -Recurse -Force -ErrorAction SilentlyContinue }
    }
}

# 4. pdb et binaires Debug
$pdb = @(Get-ChildItem -LiteralPath $Path -Recurse -Filter *.pdb -File | Where-Object { $_.Name -notlike 'xRate*' -and $_.Name -ne 'Microsoft.CommandPalette.Extensions.pdb' })
if ($pdb.Count -eq 0) { Pass 'aucun .pdb hors xRate* (et Microsoft.CommandPalette.Extensions.pdb, livré par son NuGet)' } else { Fail "pdb inattendus : $(($pdb | Select-Object -First 5 -ExpandProperty Name) -join ', ')" }

$debugBins = @()
foreach ($f in Get-ChildItem -LiteralPath $Path -File -Filter 'xRate*' | Where-Object { $_.Extension -in '.dll', '.exe' }) {
    try { if (Test-DebugAssembly $f.FullName) { $debugBins += $f.Name } } catch { }
}
if ($debugBins.Count -eq 0) { Pass 'aucun assembly xRate* Debug (DisableOptimizations)' } else { Fail "assemblies compilés en Debug : $($debugBins -join ', ')" }

if ($errors.Count -gt 0) { Write-Host "$Project/$Platform : $($errors.Count) contrôle(s) KO" -ForegroundColor Red; exit 1 }
Write-Host "$Project/$Platform : contrôles OK"
exit 0
