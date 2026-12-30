#!/usr/bin/env pwsh
# Converts JGit to C#: into NGit/, one folder for each namespace, and NGit/resources. Needs git and a JDK 25.
#
#   gen/convert.ps1
#
# sources.json names the commit of JGit, what is left out of it, and the Java parser of Eclipse, from Maven Central. jgit.patch holds the changes
# of the Java sources. The work is done in gen/work.
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath("$PSScriptRoot/..")
$work = "$PSScriptRoot/work"
$sources = [IO.File]::ReadAllText("$PSScriptRoot/sources.json") | ConvertFrom-Json

function Invoke-Program([string]$program) {
    & $program @args | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "$program $($args[0..2] -join ' ') failed." }
}

function Clear-Folder([string]$folder) {
    if ([IO.Directory]::Exists($folder)) { [IO.Directory]::Delete($folder, $true) }
    [void][IO.Directory]::CreateDirectory($folder)
}

function Copy-Folder([string]$from, [string]$to, [string]$files) {
    foreach ($file in [IO.Directory]::GetFiles($from, $files, [IO.SearchOption]::AllDirectories)) {
        $copy = "$to/$([IO.Path]::GetRelativePath($from, $file))"
        [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($copy))
        [IO.File]::Copy($file, $copy)
    }
}

function Get-JavaFiles([string]$folder) { return [IO.Directory]::GetFiles($folder, '*.java', [IO.SearchOption]::AllDirectories) }

<# Compiles Java files. Their names go into a file, because a command line cannot hold as many. #>
function Invoke-Javac([string[]]$files, [string]$output, [string]$classPath) {
    Clear-Folder $output
    [IO.File]::WriteAllLines("$work/files.txt", $files.ForEach({ '"' + $_.Replace('\', '/') + '"' }))
    Invoke-Program javac '-nowarn' '-Xlint:none' '-proc:none' '-encoding' 'UTF-8' '-d' $output '-cp' $classPath "@$work/files.txt"
}

$jars = "$work/jars"
[void][IO.Directory]::CreateDirectory($jars)
foreach ($jar in $sources.jars) {
    $file = "$jars/$([IO.Path]::GetFileName($jar.path))"
    if (-not [IO.File]::Exists($file)) { Invoke-WebRequest "https://repo1.maven.org/maven2/$($jar.path)" -OutFile $file }
    if ((Get-FileHash $file -Algorithm SHA256).Hash -ine $jar.sha256) { throw "$file is not the file that sources.json names." }
}

Write-Host 'JGit'
$jgit = "$work/jgit"
if (-not [IO.Directory]::Exists("$jgit/.git")) { Invoke-Program git init '-q' $jgit }
Invoke-Program git '-C' $jgit fetch '-q' '--depth' '1' $sources.repository $sources.commit
Invoke-Program git '-C' $jgit '-c' 'core.autocrlf=false' checkout '-q' '--force' $sources.commit
Invoke-Program git '-C' $jgit clean '-fdxq'
Invoke-Program git '-C' $jgit apply "$PSScriptRoot/jgit.patch"
# All modules go into one folder of sources.
$java = "$work/java"
Clear-Folder $java
foreach ($module in $sources.modules) { Copy-Folder "$jgit/$module/src" $java '*.java' }
foreach ($path in $sources.leftOut.ForEach({ "$java/org/eclipse/jgit/$_" })) {
    if ([IO.Directory]::Exists($path)) { [IO.Directory]::Delete($path, $true) }
    elseif ([IO.File]::Exists($path)) { [IO.File]::Delete($path) }
    else { throw "JGit has no $path any more. Update sources.json." }
}
foreach ($file in [IO.Directory]::GetFiles($java, 'package-info.java', [IO.SearchOption]::AllDirectories)) { [IO.File]::Delete($file) }

Write-Host 'The converter'
Invoke-Javac (Get-JavaFiles "$PSScriptRoot/stubs") "$work/stubs" $jars
$parser = [IO.Directory]::GetFiles($jars, '*.jar') -join [IO.Path]::PathSeparator
Invoke-Javac (Get-JavaFiles "$PSScriptRoot/src") "$work/converter" $parser
$converter = "$work/converter$([IO.Path]::PathSeparator)$parser"
# Newer words of Java become older ones, in place. The result is still Java, which javac checks.
Invoke-Program java '-Xmx6g' '-cp' $converter ngit.gen.Desugar $java "$work/stubs"
Invoke-Javac (Get-JavaFiles $java) "$work/checked" "$work/stubs"
Clear-Folder "$work/cs"
Invoke-Program java '-Xmx8g' '-cp' $converter ngit.gen.Translator $java "$work/cs" "$work/stubs"

$target = "$root/NGit"
foreach ($folder in [IO.Directory]::GetDirectories($target, 'NGit*') + "$target/resources") { if ([IO.Directory]::Exists($folder)) { [IO.Directory]::Delete($folder, $true) } }
$files = [IO.Directory]::GetFiles("$work/cs", '*.cs', [IO.SearchOption]::AllDirectories)
foreach ($file in $files) {
    $text = [IO.File]::ReadAllText($file)
    if ($text -cnotmatch '(?m)^namespace ([\w.]+);') {
        if (($text -creplace '(?s)/\*.*?\*/').Trim()) { throw "$file has no namespace." }
        continue  # an annotation, of which nothing is left
    }
    $folder = "$target/$($Matches[1])"
    [void][IO.Directory]::CreateDirectory($folder)
    [IO.File]::Copy($file, "$folder/$([IO.Path]::GetFileName($file))")
}
foreach ($module in $sources.modules) { Copy-Folder "$jgit/$module/resources" "$target/resources" '*.properties' }
Write-Host "$([IO.Directory]::GetFiles($target, '*.cs', [IO.SearchOption]::AllDirectories).Length) files in $target"
