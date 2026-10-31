$ErrorActionPreference='Stop'
& (Join-Path $PSScriptRoot 'build.ps1')
Push-Location $PSScriptRoot
try{
 $exe=Join-Path $PSScriptRoot 'build\DesktopPrivacy.exe'
 foreach($mode in @('--minimize-test','--feature-test','--self-test','--window-test')){$p=Start-Process $exe -ArgumentList $mode -WindowStyle Hidden -Wait -PassThru;if($p.ExitCode -ne 0){throw "Test failed: $mode"};Write-Output ("PASS: $mode")}
 $compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
 if(-not (Test-Path -LiteralPath $compiler)){$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'}
 & $compiler /nologo ('/out:'+(Join-Path $PSScriptRoot 'build\JobTests.exe')) (Join-Path $PSScriptRoot 'src\CloseOnGuardExit.cs') (Join-Path $PSScriptRoot 'tests\JobTests.cs')
 if($LASTEXITCODE -ne 0){throw 'Job tests did not compile.'}
 $p=Start-Process (Join-Path $PSScriptRoot 'build\JobTests.exe') -WindowStyle Hidden -Wait -PassThru
 if($p.ExitCode -ne 0){throw 'Windows job-object tests failed.'}
 Write-Output 'PASS: isolated Windows job-object tests (disposable processes only).'
}finally{Pop-Location}
