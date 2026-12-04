<#
.SYNOPSIS
  Résume un rapport XML d'appcert.exe : résultat global, tests FAILED/WARNING avec leurs messages.
.DESCRIPTION
  Format lu : <REPORT OVERALL_RESULT="PASS|FAIL"> / <REQUIREMENTS> / <REQUIREMENT TITLE> / <TEST NAME DESCRIPTION> /
  <RESULT>PASS|FAIL|WARNING</RESULT> / <MESSAGES><MESSAGE TEXT=.../>. Fichier UTF-16 accepté.
  Code de sortie : 0 si résultat global PASS, 1 sinon.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Path,
    [switch]$ShowWarnings = $true
)
$ErrorActionPreference = 'Stop'
if (-not (Test-Path -LiteralPath $Path)) { throw "Rapport introuvable : $Path" }
$xml = [xml]::new()
try { $xml.Load((Resolve-Path -LiteralPath $Path).Path) }
catch { $xml.LoadXml(((Get-Content -LiteralPath $Path -Raw) -replace '^[^<]*<\?xml[^>]*\?>', '')) }  # repli : fichier sans BOM
$report = $xml.DocumentElement

function Get-Text($node) { if ($node) { ($node.InnerText -replace '\s+', ' ').Trim() } else { '' } }

$overall = $report.GetAttribute('OVERALL_RESULT')
$tests = foreach ($req in $xml.SelectNodes('//REQUIREMENT')) {
    foreach ($t in $req.SelectNodes('TEST')) {
        [pscustomobject]@{
            Requirement = $req.GetAttribute('TITLE')
            Name        = $t.GetAttribute('NAME')
            Result      = (Get-Text $t.SelectSingleNode('RESULT')).ToUpperInvariant()
            Messages    = @($t.SelectNodes('.//MESSAGE') | ForEach-Object { $_.GetAttribute('TEXT') } | Where-Object { $_ })
            MessageText = $(if ($m = $t.SelectSingleNode('MESSAGES')) { $m.GetAttribute('TEXT') })
        }
    }
}
$tests = @($tests)
$counts = $tests | Group-Object Result | ForEach-Object { "$($_.Name)=$($_.Count)" }

Write-Host "Résultat global : $overall"
Write-Host ("Tests : {0} ({1})" -f $tests.Count, ($counts -join ', '))
$bad = @($tests | Where-Object { $_.Result -eq 'FAIL' -or $_.Result -eq 'FAILED' -or ($ShowWarnings -and $_.Result -eq 'WARNING') })
foreach ($t in $bad) {
    Write-Host ''
    Write-Host ("[{0}] {1}  ({2})" -f $t.Result, $t.Name, $t.Requirement)
    $msgs = @($t.Messages)
    if ($t.MessageText) { $msgs = @($t.MessageText) + $msgs }
    foreach ($m in ($msgs | Select-Object -Unique)) { Write-Host "    - $m" }
}
if ($overall -eq 'PASS') { exit 0 } else { exit 1 }

