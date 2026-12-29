[CmdletBinding()]
param(
    [string] $DependencySource = 'https://api.nuget.org/v3/index.json'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$check = Join-Path $root ('artifacts/release-check/' + [Guid]::NewGuid().ToString('N'))
$feed = Join-Path $check 'packages'
New-Item -ItemType Directory -Force $feed | Out-Null
$oldHome = $env:DOTNET_CLI_HOME
$oldPackages = $env:NUGET_PACKAGES
$oldTelemetry = $env:DOTNET_CLI_TELEMETRY_OPTOUT
$oldCertificate = $env:DOTNET_GENERATE_ASPNET_CERTIFICATE
$oldToolsPath = $env:DOTNET_ADD_GLOBAL_TOOLS_TO_PATH
$env:DOTNET_CLI_HOME = Join-Path $check 'cli-home'
$env:NUGET_PACKAGES = Join-Path $check 'nuget'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
$env:DOTNET_ADD_GLOBAL_TOOLS_TO_PATH = 'false'

function Invoke-DotNetCommand {
    param([string[]] $Arguments)
    & dotnet @Arguments
    if ($LASTEXITCODE -ne 0) { throw "dotnet failed with exit code $LASTEXITCODE" }
}

try {
    $escapedFeed = [System.Security.SecurityElement]::Escape($feed)
    $escapedSource = [System.Security.SecurityElement]::Escape($DependencySource)
    $config = Join-Path $check 'NuGet.Config'
    [IO.File]::WriteAllText($config, @"
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="torch" value="$escapedFeed" />
    <add key="dependencies" value="$escapedSource" />
  </packageSources>
</configuration>
"@)
    foreach ($project in 'src/Torch/Torch.csproj', 'tools/Torch.Tool/Torch.Tool.csproj', 'templates/Torch.Templates.csproj') {
        Invoke-DotNetCommand @('pack', (Join-Path $root $project), '-c', 'Release', '-o', $feed,
            "-p:RestoreConfigFile=$config", '-p:NuGetAudit=false', '--disable-build-servers', '-m:1')
    }
    $toolDir = Join-Path $check 'tools'
    Invoke-DotNetCommand @('tool', 'install', 'Torch.Tool', '--version', '0.1.0', '--tool-path', $toolDir, '--configfile', $config)
    Invoke-DotNetCommand @('new', 'install', (Join-Path $feed 'Torch.Templates.0.1.0.nupkg'))
    $game = Join-Path $check 'VerificationGame'
    Invoke-DotNetCommand @('new', 'torch-game', '-n', 'VerificationGame', '-o', $game)
    $tool = Join-Path $toolDir 'torch'
    if ($IsWindows) { $tool += '.exe' }
    $rid = [System.Runtime.InteropServices.RuntimeInformation]::RuntimeIdentifier
    & $tool publish (Join-Path $game 'VerificationGame.csproj') $rid (Join-Path $check 'published')
    if ($LASTEXITCODE -ne 0) { throw 'Publish failed.' }
    & $tool doctor (Join-Path $check 'published') $rid
    if ($LASTEXITCODE -ne 0) { throw 'Native library validation failed.' }
    & $tool assets verify (Join-Path $check 'published/assets')
    if ($LASTEXITCODE -ne 0) { throw 'Asset validation failed.' }
    Write-Host "Release verification passed. Output: $check"
}
finally {
    $env:DOTNET_CLI_HOME = $oldHome
    $env:NUGET_PACKAGES = $oldPackages
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = $oldTelemetry
    $env:DOTNET_GENERATE_ASPNET_CERTIFICATE = $oldCertificate
    $env:DOTNET_ADD_GLOBAL_TOOLS_TO_PATH = $oldToolsPath
}
