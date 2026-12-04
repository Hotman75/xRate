# Certificat de test auto-signé pour signer les MSIX de WACK. Dot-sourcé par Build-Msix.ps1 et Run-Wack.ps1.
# Aucune élévation : le certificat vit dans Cert:\CurrentUser\My (utiliser pwsh 7, le lecteur Cert: est cassé en 5.1).

function Get-ManifestPublisher {
    param([Parameter(Mandatory)][string]$ManifestPath)
    $xml = [xml](Get-Content -LiteralPath $ManifestPath -Raw)
    return $xml.Package.Identity.Publisher
}

# Nom attribué au certificat créé ici ; seul un certificat portant ce nom est réutilisé (jamais un autre certificat
# de l'utilisateur au même sujet, ex. un vrai certificat de signature).
$script:XRateTestCertFriendlyName = 'xRate test (WACK)'

function Get-OrNewTestCertificate {
    param(
        [Parameter(Mandatory)][string]$Subject,
        [Parameter(Mandatory)][string]$CerPath
    )
    $now = Get-Date
    $cert = Get-ChildItem Cert:\CurrentUser\My |
        Where-Object { $_.FriendlyName -ceq $script:XRateTestCertFriendlyName -and $_.Subject -ceq $Subject -and $_.HasPrivateKey -and $_.NotAfter -gt $now.AddDays(7) } |
        Sort-Object NotAfter -Descending | Select-Object -First 1
    if (-not $cert) {
        Write-Host "Création du certificat de test : $Subject"
        $cert = New-SelfSignedCertificate -Type Custom -Subject $Subject -KeyUsage DigitalSignature `
            -FriendlyName $script:XRateTestCertFriendlyName -CertStoreLocation 'Cert:\CurrentUser\My' `
            -KeyExportPolicy NonExportable -NotAfter $now.AddYears(1) `
            -TextExtension @('2.5.29.37={text}1.3.6.1.5.5.7.3.3', '2.5.29.19={text}')
    }
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $CerPath) | Out-Null
    Export-Certificate -Cert $cert -FilePath $CerPath -Force | Out-Null
    return $cert
}

function Get-SignToolPath {
    $kits = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\bin'
    $found = Get-ChildItem $kits -Directory -ErrorAction SilentlyContinue | Where-Object { $_.Name -match '^\d+\.\d+\.\d+\.\d+$' } | Sort-Object { [version]($_.Name -replace '[^\d.]', '') } -Descending |
        ForEach-Object { Join-Path $_.FullName 'x64\signtool.exe' } | Where-Object { Test-Path $_ } | Select-Object -First 1
    if ($found) { return $found }
    $cmd = Get-Command signtool.exe -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    throw 'signtool.exe introuvable (Windows SDK).'
}
