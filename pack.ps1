#!/usr/bin/env pwsh
# Makes the packages in artifacts/packages: pack.ps1 [-Tag v8.1.0-preview.1]
param([string]$Tag)

$ErrorActionPreference = 'Stop'
$dotnet = $env:DOTNET ? $env:DOTNET : 'dotnet'
$output = "$PSScriptRoot/artifacts/packages"
if ([IO.Directory]::Exists($output)) { [IO.Directory]::Delete($output, $true) }
foreach ($project in 'NGit/NGit.csproj', 'NGit.Ssh/NGit.Ssh.csproj', 'NGit.Gpg/NGit.Gpg.csproj', 'LeXtudio.EmbeddedGit/LeXtudio.EmbeddedGit.csproj') {
    & $dotnet pack "$PSScriptRoot/$project" -c Release -o $output '-nologo' '-v:q'
    if ($LASTEXITCODE -ne 0) { throw "$project was not packed." }
}
$version = ([xml][IO.File]::ReadAllText("$PSScriptRoot/NGit/NGit.csproj")).SelectSingleNode('//Version').InnerText
if ($Tag -and $Tag -cne "v$version") { throw "The tag $Tag is not that of version $version." }
foreach ($file in [IO.Directory]::GetFiles($output, '*.nupkg')) {
    if (-not [IO.File]::Exists([IO.Path]::ChangeExtension($file, '.snupkg'))) { throw "$file has no symbols." }
    "$([IO.Path]::GetFileName($file)): $([Math]::Round([IO.FileInfo]::new($file).Length / 1KB)) KB"
}
