<#
.SYNOPSIS
  Summarizes an appcert.exe XML report: overall result, FAILED/WARNING tests with their messages.
.DESCRIPTION
  Format read: <REPORT OVERALL_RESULT="PASS|FAIL"> / <REQUIREMENTS> / <REQUIREMENT TITLE> / <TEST NAME DESCRIPTION> /
  <RESULT>PASS|FAIL|WARNING</RESULT> / <MESSAGES><MESSAGE TEXT=.../>. UTF-16 files are accepted.
  Exit code: 0 if the overall result is PASS, 1 otherwise.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Path,
    [switch]$ShowWarnings = $true
)
$ErrorActionPreference = 'Stop'
if (-not (Test-Path -LiteralPath $Path)) { throw "Report not found: $Path" }
$xml = [xml]::new()
try { $xml.Load((Resolve-Path -LiteralPath $Path).Path) }
catch { $xml.LoadXml(((Get-Content -LiteralPath $Path -Raw) -replace '^[^<]*<\?xml[^>]*\?>', '')) }  # fallback: file without BOM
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

Write-Host "Overall result: $overall"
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

