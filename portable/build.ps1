param([Parameter(Mandatory=$true)][string]$Engine,[Parameter(Mandatory=$true)][string]$Output)
$ErrorActionPreference='Stop'
$Engine=(Resolve-Path -LiteralPath $Engine).Path
if((Get-FileHash -LiteralPath $Engine).Hash -ne 'c02775756c60431ca63405f7b49ebbbb99a49d94287c5e70dfa6dbe5a14bb1c0'){throw 'Unexpected B binary'}
$csc="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
New-Item -ItemType Directory -Force -Path $Output | Out-Null
& $csc /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:System.Web.Extensions.dll /r:Microsoft.VisualBasic.dll "/resource:$Engine,engine" "/resource:$PSScriptRoot\..\examples\radiance.yaml,profile" "/out:$Output\Qwen4-Lab.exe" "$PSScriptRoot\Launcher.cs"
if($LASTEXITCODE){throw 'Compiler failed'}
