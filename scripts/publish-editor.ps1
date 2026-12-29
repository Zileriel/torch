[CmdletBinding()]
param(
    [string] $OutputRoot = (Join-Path (Split-Path -Parent $PSScriptRoot) 'artifacts/TorchStudio-desktop')
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$output = [IO.Path]::GetFullPath((Join-Path $OutputRoot 'win-x64'))
$archive = [IO.Path]::GetFullPath((Join-Path $OutputRoot 'TorchStudio-win-x64.zip'))
if ((Test-Path $output) -and (Get-ChildItem -Force $output | Select-Object -First 1)) {
    throw "Output directory must be empty: $output"
}
if (Test-Path $archive) { throw "Archive already exists: $archive" }
New-Item -ItemType Directory -Force $output | Out-Null
& dotnet publish (Join-Path $root 'tools/Torch.Studio/Torch.Studio.csproj') -c Release -r win-x64 --self-contained true -o $output
if ($LASTEXITCODE -ne 0) { throw "Editor publish failed with exit code $LASTEXITCODE" }
if (!(Test-Path (Join-Path $output 'Torch.Studio.exe'))) { throw 'Published executable was not found.' }
Compress-Archive -Path (Join-Path $output '*') -DestinationPath $archive
Write-Output "Executable: $(Join-Path $output 'Torch.Studio.exe')"
Write-Output "Archive: $archive"
