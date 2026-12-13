<#
.SYNOPSIS
    Makes a dated zip backup of the Business Empire project.

.DESCRIPTION
    Copies the parts of the project that matter (Assets, Packages, ProjectSettings,
    Blender sources and Docs) into one zip in the repo's Backups folder.
    Library/, Temp/ and Logs/ are skipped because Unity rebuilds them.
    The Backups folder is in .gitignore, so backups never go to GitHub.

.PARAMETER Destination
    Where to save backups. Default: <repo>\Backups
    Tip: point this at another drive or a cloud-synced folder for extra safety.

.PARAMETER Keep
    How many most-recent backups to keep. 0 (default) keeps all of them.

.EXAMPLE
    .\Tools\Backup-Project.ps1
    .\Tools\Backup-Project.ps1 -Destination "D:\TycoonBackups" -Keep 30
#>
param(
    [string]$Destination = "",
    [int]$Keep = 0
)

$ErrorActionPreference = "Stop"

$RepoRoot    = Split-Path -Parent $PSScriptRoot
$ProjectRoot = Join-Path $RepoRoot "BusinessEmpire"
if ([string]::IsNullOrWhiteSpace($Destination)) { $Destination = Join-Path $RepoRoot "Backups" }

if (-not (Test-Path $ProjectRoot)) { throw "Unity project not found at $ProjectRoot" }
New-Item -ItemType Directory -Force -Path $Destination | Out-Null

$Stamp   = Get-Date -Format "yyyy-MM-dd_HHmm"
$ZipPath = Join-Path $Destination "BusinessEmpire_$Stamp.zip"

$Items = @(
    (Join-Path $ProjectRoot "Assets"),
    (Join-Path $ProjectRoot "Packages"),
    (Join-Path $ProjectRoot "ProjectSettings"),
    (Join-Path $RepoRoot "Blender"),
    (Join-Path $RepoRoot "Docs"),
    (Join-Path $RepoRoot "README.md"),
    (Join-Path $RepoRoot ".gitignore"),
    (Join-Path $RepoRoot ".gitattributes")
) | Where-Object { Test-Path $_ }

Write-Host "Backing up to $ZipPath ..."
Compress-Archive -Path $Items -DestinationPath $ZipPath -CompressionLevel Optimal

$SizeMB = [math]::Round((Get-Item $ZipPath).Length / 1MB, 1)
Write-Host "Done: $ZipPath ($SizeMB MB)" -ForegroundColor Green

if ($Keep -gt 0) {
    $Old = Get-ChildItem $Destination -Filter "BusinessEmpire_*.zip" |
           Sort-Object LastWriteTime -Descending | Select-Object -Skip $Keep
    foreach ($f in $Old) {
        Write-Host "Removing old backup $($f.Name)"
        Remove-Item $f.FullName
    }
}
