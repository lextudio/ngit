#!/usr/bin/env pwsh
# Converts JGit to C#: into NGit/ and NGit.Ssh/, one folder for each namespace, and their resources. Needs git, a JDK 25 and, beside this
# checkout, those of https://github.com/lextudio/sharpen, which has the converter, and https://github.com/lextudio/sshd-sharp, whose
# gen/convert.ps1 ran before: SSH is written against its Java sources.
#
#   gen/convert.ps1 [-Sharpen folder] [-Sshd folder]
#
# sources.json names the commit of JGit, what is left out of it (leftOut) and what has a counterpart written in C# (replaced). jgit.patch holds
# the changes of the Java sources, stubs/ and stubs-ssh/ the Java side of what exists in C# only. The work is done in gen/work.
param([string]$Sharpen = "$PSScriptRoot/../../sharpen", [string]$Sshd = "$PSScriptRoot/../../sshd-sharp")
$ErrorActionPreference = 'Stop'
Import-Module "$Sharpen/converter/Converter.psm1" -Force
$work = "$PSScriptRoot/work"
$target = [IO.Path]::GetFullPath("$PSScriptRoot/../NGit")
$sources = [IO.File]::ReadAllText("$PSScriptRoot/sources.json") | ConvertFrom-Json

Get-Sources $sources.repository $sources.commit "$PSScriptRoot/jgit.patch" "$work/jgit"
Clear-Folder "$work/java"
foreach ($module in $sources.modules) { Copy-Folder "$work/jgit/$module/src" "$work/java" '*.java' }
Remove-Listed "$work/java/org/eclipse/jgit" $sources.leftOut
foreach ($file in [IO.Directory]::GetFiles("$work/java", 'package-info.java', [IO.SearchOption]::AllDirectories)) { [IO.File]::Delete($file) }
Invoke-Javac "$PSScriptRoot/stubs" "$work/stubs" '.'

function Write-Converted([string]$target, [string[]]$modules) {
    foreach ($folder in [IO.Directory]::GetDirectories($target, 'NGit*') + "$target/resources") { if ([IO.Directory]::Exists($folder)) { [IO.Directory]::Delete($folder, $true) } }
    Copy-Converted "$work/cs" $target
    foreach ($module in $modules) { Copy-Folder "$work/jgit/$module/resources" "$target/resources" '*.properties' }
    Write-Host "$([IO.Directory]::GetFiles($target, '*.cs', [IO.SearchOption]::AllDirectories).Length) files in $target"
}
$roots = @{ 'org.eclipse.jgit' = 'NGit'; 'org.eclipse.jgit.lib' = 'NGit' }

Convert-Java "$work/java" "$work/stubs" $roots "$work/cs"
Write-Converted $target $sources.modules

# SSH, with the sources of the two libraries that it uses.
$ssh = $sources.ssh
if (-not [IO.Directory]::Exists("$Sshd/gen/work/java")) { throw "Run gen/convert.ps1 in $Sshd first." }
Copy-Folder "$Sshd/gen/work/java" "$work/java" '*.java'
Copy-Folder "$work/jgit/$($ssh.module)/src" "$work/java" '*.java'
Remove-Listed "$work/java/org/eclipse/jgit" $ssh.leftOut
Copy-Folder "$PSScriptRoot/stubs-ssh" "$work/java" '*.java'
foreach ($file in [IO.Directory]::GetFiles("$work/java", 'package-info.java', [IO.SearchOption]::AllDirectories)) { [IO.File]::Delete($file) }
# The stubs give way to the libraries that SSHD is compiled with.
Clear-Folder "$work/library"
Copy-Folder "$Sshd/gen/work/library" "$work/library" '*.class'
foreach ($file in [IO.Directory]::GetFiles("$work/stubs", '*.class', [IO.SearchOption]::AllDirectories)) {
    $copy = "$work/library/$([IO.Path]::GetRelativePath("$work/stubs", $file))"
    [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($copy))
    if (-not [IO.File]::Exists($copy)) { [IO.File]::Copy($file, $copy) }
}
# SshdSharp has properties for the getters and setters of sshd.
Convert-Java "$work/java" "$work/library" ($roots + @{ 'org.apache.sshd' = 'SshdSharp' }) "$work/cs" $ssh.packages 'org.apache.sshd'
Remove-Listed "$work/cs/org/eclipse/jgit" $ssh.replaced.ForEach({ [IO.Path]::ChangeExtension($_, '.cs') })
Write-Converted ([IO.Path]::GetFullPath("$PSScriptRoot/../NGit.Ssh")) $ssh.module
