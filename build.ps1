param([switch]$Test)
$ErrorActionPreference='Stop'
$here=$PSScriptRoot
$csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if(!(Test-Path -LiteralPath $csc)){throw '.NET Framework C# compiler not found.'}
& $csc /nologo /target:winexe "/out:$here\ShenduCatCodex.exe" "/win32icon:$here\BlackCat.ico" /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Net.Http.dll /r:System.Web.Extensions.dll /r:System.Security.dll "$here\Main.cs"
if($LASTEXITCODE -ne 0){throw 'Compile error'}
if($Test){
    $x=Start-Process -FilePath "$here\ShenduCatCodex.exe" -ArgumentList '--selftest' -WindowStyle Hidden -Wait -PassThru
    if($x.ExitCode -ne 0){throw "Self-test failed: $($x.ExitCode)"}
    'PASS: profiles, routing isolation, context overrides, storage switch, config merge'
}