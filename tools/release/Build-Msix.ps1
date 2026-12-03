<#
.SYNOPSIS
  Produit les MSIX Release (App, Ext) signés avec un certificat de test, pour WACK. Aucune élévation.
.DESCRIPTION
  1. Certificat auto-signé (créé si absent) dans Cert:\CurrentUser\My, sujet = Publisher des manifestes ;
     .cer exporté dans artifacts/wack/xRate-test.cer.
  2. dotnet build -c Release avec GenerateAppxPackageOnBuild, signature MSBuild désactivée (les csproj ne sont pas modifiés).
  3. signtool sign /fd SHA256 sur chaque .msix ; contrôle par Get-AuthenticodeSignature.
  Sorties : artifacts/msix/<Projet>-<Plateforme>/*.msix. Le certificat n'étant pas approuvé, la signature
  affichera « UnknownError » (NotTrusted) tant qu'il n'est pas dans TrustedPeople (fait par Run-Wack.ps1).
  N'utilise que la configuration Release.
#>
[CmdletBinding()]
param(
    [ValidateSet('App', 'Ext', 'All')][string]$Project = 'All',
    [ValidateSet('x64', 'ARM64')][string]$Platform = 'x64'
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'lib\Dotnet.ps1')
. (Join-Path $PSScriptRoot 'lib\TestCertificate.ps1')

$dotnet = Get-DotnetPath
$root = Get-RepoRoot
$wackDir = Join-Path $root 'artifacts\wack'
$cerPath = Join-Path $wackDir 'xRate-test.cer'

$publishers = @(@('src\xRate.App', 'src\xRateExt') | ForEach-Object { Get-ManifestPublisher (Join-Path $root "$_\Package.appxmanifest") } | Select-Object -Unique)
if ($publishers.Count -ne 1) { throw "Publisher différent entre les manifestes : $($publishers -join ' | ')" }
$cert = Get-OrNewTestCertificate -Subject $publishers[0] -CerPath $cerPath
Write-Host "Certificat : $($cert.Thumbprint) ($($cert.Subject)) -> $cerPath"
$signtool = Get-SignToolPath

$projects = if ($Project -eq 'All') { 'App', 'Ext' } else { , $Project }
$failed = $false
foreach ($pr in $projects) {
    $t = Get-PublishTarget -Project $pr -Platform $Platform
    $out = Join-Path $root "artifacts\msix\$($t.Name)"
    if (Test-Path -LiteralPath $out) { Remove-Item -LiteralPath $out -Recurse -Force }
    New-Item -ItemType Directory -Force -Path $out | Out-Null
    $log = Join-Path $out 'build.log'
    Write-Host "=== $($t.Name) : build + paquet"
    # Dossier de sortie MSBuild : barre oblique finale obligatoire.
    $pkgDir = ($out.TrimEnd('\') + '\')
    $props = @('-c', 'Release', "-p:Platform=$Platform", "-p:RuntimeIdentifier=$($t.Rid)",
        '-p:GenerateAppxPackageOnBuild=true', '-p:AppxPackageSigningEnabled=false', '-p:AppxBundle=Never',
        "-p:AppxPackageDir=$pkgDir", '-p:UapAppxPackageBuildMode=SideloadOnly', '-p:PublishProfile=')
    if ($pr -eq 'App') { $props += '-p:SelfContained=true' }  # PublishTrimmed (Release) exige un déploiement autonome
    & $dotnet build $t.Csproj @props -nologo -v:m 2>&1 | Tee-Object -FilePath $log | Select-Object -Last 15
    if ($LASTEXITCODE -ne 0) { Write-Error "Build KO : $($t.Name) (journal : $log)"; $failed = $true; continue }

    $msix = Get-ChildItem -LiteralPath $out -Recurse -Include *.msix, *.msixbundle | Select-Object -First 1
    if (-not $msix) { Write-Error "Aucun .msix produit pour $($t.Name) (journal : $log)"; $failed = $true; continue }

    & $signtool sign /fd SHA256 /sha1 $cert.Thumbprint /s My $msix.FullName
    if ($LASTEXITCODE -ne 0) { Write-Error "signtool sign KO : $($msix.FullName)"; $failed = $true; continue }

    $sig = Get-AuthenticodeSignature -LiteralPath $msix.FullName
    Write-Host ("MSIX : {0}`n  signataire : {1}`n  statut : {2} (attendu non approuvé : UnknownError/NotTrusted tant que le .cer n'est pas dans TrustedPeople)" -f
        $msix.FullName, $sig.SignerCertificate.Subject, $sig.Status)
    if ($sig.SignerCertificate.Thumbprint -ne $cert.Thumbprint) { Write-Error "Signature inattendue sur $($msix.Name)"; $failed = $true }
}
if ($failed) { exit 1 }
