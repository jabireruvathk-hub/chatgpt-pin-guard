$ErrorActionPreference='Stop'
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if(-not (Test-Path -LiteralPath $compiler)){$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'}
$root=$PSScriptRoot
$bin=Join-Path $root 'build'
[void](New-Item -ItemType Directory -Force -Path $bin)
$sources=Get-ChildItem -LiteralPath (Join-Path $root 'src') -Filter *.cs | Select-Object -ExpandProperty FullName
& $compiler /nologo /target:winexe ('/out:'+(Join-Path $bin 'DesktopPrivacy.exe')) /reference:System.Windows.Forms.dll /reference:System.Drawing.dll ('/win32icon:'+(Join-Path $root 'src\desktop-privacy.ico')) ('/resource:'+(Join-Path $root 'src\desktop-privacy.ico')+',GuardIcon') ('/win32manifest:'+(Join-Path $root 'src\DesktopPrivacy.manifest')) $sources
if($LASTEXITCODE -ne 0){throw 'Desktop Privacy compilation failed.'}
Write-Output ('Built '+(Join-Path $bin 'DesktopPrivacy.exe'))
