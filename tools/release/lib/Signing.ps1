# Release signing: PFX import into Cert:\CurrentUser\My, signtool with an RFC 3161 timestamp, cleanup.
# Dot-sourced by Build-GitHubRelease.ps1. Requires lib\TestCertificate.ps1 (Get-SignToolPath). Use pwsh 7.

$script:CodeSigningEku = '1.3.6.1.5.5.7.3.3'

# Imports a PFX into Cert:\CurrentUser\My so that signtool can sign by thumbprint: the password never appears on a
# command line. Returns the certificate. Remove it with Remove-ImportedSigningCertificate.
function Import-SigningPfx {
    param(
        [Parameter(Mandatory)][string]$PfxPath,
        [Parameter(Mandatory)][securestring]$Password
    )
    $flags = [System.Security.Cryptography.X509Certificates.X509KeyStorageFlags]'UserKeySet, PersistKeySet'
    $cert = [System.Security.Cryptography.X509Certificates.X509Certificate2]::new($PfxPath, $Password, $flags)
    $store = [System.Security.Cryptography.X509Certificates.X509Store]::new('My', 'CurrentUser')
    $store.Open('ReadWrite')
    try { $store.Add($cert) } finally { $store.Close() }
    return $cert
}

# Removes a certificate from Cert:\CurrentUser\My together with its private key.
function Remove-ImportedSigningCertificate {
    param([Parameter(Mandatory)][string]$Thumbprint)
    $path = "Cert:\CurrentUser\My\$Thumbprint"
    if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path -DeleteKey -Force }
}

# Checks that a certificate can sign the packages: private key, code signing EKU, validity, subject = manifest Publisher.
function Assert-SigningCertificate {
    param(
        [Parameter(Mandatory)][System.Security.Cryptography.X509Certificates.X509Certificate2]$Certificate,
        [Parameter(Mandatory)][string]$Publisher
    )
    if (-not $Certificate.HasPrivateKey) { throw "Certificate $($Certificate.Thumbprint) has no private key." }
    if ($Certificate.Subject -cne $Publisher) {
        throw "Certificate subject '$($Certificate.Subject)' differs from the manifest Publisher '$Publisher': Windows would refuse the package."
    }
    $now = Get-Date
    if ($Certificate.NotBefore -gt $now -or $Certificate.NotAfter -lt $now) {
        throw "Certificate $($Certificate.Thumbprint) is not valid now ($($Certificate.NotBefore) - $($Certificate.NotAfter))."
    }
    $eku = $Certificate.Extensions | Where-Object { $_ -is [System.Security.Cryptography.X509Certificates.X509EnhancedKeyUsageExtension] }
    if (-not ($eku -and ($eku.EnhancedKeyUsages | Where-Object Value -eq $script:CodeSigningEku))) {
        throw "Certificate $($Certificate.Thumbprint) lacks the code signing usage ($script:CodeSigningEku)."
    }
    if ($Certificate.NotAfter -lt $now.AddDays(60)) {
        Write-Warning "The signing certificate expires on $($Certificate.NotAfter): renew it (New-ReleaseCertificate.ps1)."
    }
}

# Signs a file (SHA256) with a certificate of Cert:\CurrentUser\My. With a timestamp URL, adds an RFC 3161 timestamp
# (so that the signature stays valid after the certificate expires), retrying because timestamp servers are flaky.
# Returns $true on success.
function Invoke-CodeSign {
    param(
        [Parameter(Mandatory)][string]$Path,
        [Parameter(Mandatory)][string]$Thumbprint,
        [string]$TimestampUrl
    )
    $signtool = Get-SignToolPath
    $signArgs = @('sign', '/fd', 'SHA256', '/sha1', $Thumbprint, '/s', 'My')
    if ($TimestampUrl) { $signArgs += @('/tr', $TimestampUrl, '/td', 'SHA256') }
    for ($attempt = 1; $attempt -le 3; $attempt++) {
        & $signtool @signArgs $Path | Out-Host
        if ($LASTEXITCODE -eq 0) { return $true }
        if (-not $TimestampUrl -or $attempt -eq 3) { break }
        Write-Warning "signtool failed (attempt $attempt), retrying in 10 s: $Path"
        Start-Sleep -Seconds 10
    }
    Write-Error "signtool sign failed: $Path" -ErrorAction Continue
    return $false
}

# Checks the Authenticode signature of a signed package: expected signer and, when required, a timestamp.
# Status is UnknownError/NotTrusted as long as the self-signed certificate is not trusted on this machine.
function Test-PackageSignature {
    param(
        [Parameter(Mandatory)][string]$Path,
        [Parameter(Mandatory)][string]$Thumbprint,
        [switch]$RequireTimestamp
    )
    $sig = Get-AuthenticodeSignature -LiteralPath $Path
    Write-Host ("  {0}: signer {1}, status {2}, timestamp {3}" -f (Split-Path -Leaf $Path), $sig.SignerCertificate.Subject, $sig.Status,
        $(if ($sig.TimeStamperCertificate) { $sig.TimeStamperCertificate.Subject } else { 'none' }))
    if (-not $sig.SignerCertificate -or $sig.SignerCertificate.Thumbprint -ne $Thumbprint) { Write-Error "Unexpected signer on $Path" -ErrorAction Continue; return $false }
    if ($sig.Status -notin 'Valid', 'UnknownError', 'NotTrusted') { Write-Error "Invalid signature on ${Path}: $($sig.Status) $($sig.StatusMessage)" -ErrorAction Continue; return $false }
    if ($RequireTimestamp -and -not $sig.TimeStamperCertificate) { Write-Error "No timestamp on $Path" -ErrorAction Continue; return $false }
    return $true
}
