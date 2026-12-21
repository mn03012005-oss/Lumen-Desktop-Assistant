$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$compiler='C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if(!(Test-Path $compiler)){throw 'Install .NET Framework 4.x developer tools.'}
$source=(Resolve-Path '.\LumenNative.cs').Path
$providers=(Resolve-Path '.\ProviderClient.cs').Path
$floating=(Resolve-Path '.\FloatingAssistant.cs').Path
$voice=(Resolve-Path '.\VoiceInput.cs').Path
$live=(Resolve-Path '.\LiveSession.cs').Path
$audio=(Resolve-Path '.\LiveAudio.cs').Path
$output=Join-Path $PSScriptRoot 'Lumen.exe'
& $compiler /nologo /target:winexe /platform:x64 "/out:$output" /reference:System.dll,System.Core.dll,System.Drawing.dll,System.Windows.Forms.dll,System.Web.Extensions.dll $source $providers $floating $voice $live $audio
if($LASTEXITCODE -ne 0){throw 'Compilation failed.'}
$report=Join-Path $PSScriptRoot 'test-report.txt'
$p=Start-Process -FilePath $output -ArgumentList @('--self-test',('"' + $report + '"')) -Wait -PassThru -WindowStyle Hidden
Get-Content $report
if($p.ExitCode -ne 0){throw 'Tests failed.'}
