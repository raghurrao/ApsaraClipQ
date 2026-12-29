$ErrorActionPreference = "Stop"

$projectDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$wpfDir = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF"
$outExe = Join-Path $projectDir "Apsara Clip Queue.exe"
$tmpExe = Join-Path $projectDir "ApsaraClipQueue_tmp.exe"
$icoPath = Join-Path $projectDir "Apsara Clip Queue.ico"

if (-not (Test-Path $csc)) {
    throw "csc.exe not found at $csc"
}

$sources = @(
    (Join-Path $projectDir "src\Models.cs"),
    (Join-Path $projectDir "src\NativeMethods.cs"),
    (Join-Path $projectDir "src\AppIcon.cs"),
    (Join-Path $projectDir "src\KeyboardService.cs"),
    (Join-Path $projectDir "src\ToastWindow.cs"),
    (Join-Path $projectDir "src\SettingsWindow.cs"),
    (Join-Path $projectDir "src\MainWindow.cs"),
    (Join-Path $projectDir "src\Program.cs")
)

$refs = @(
    "/r:$wpfDir\PresentationCore.dll",
    "/r:$wpfDir\PresentationFramework.dll",
    "/r:$wpfDir\WindowsBase.dll",
    "/r:System.Xaml.dll",
    "/r:System.Windows.Forms.dll",
    "/r:System.Drawing.dll",
    "/r:System.Web.Extensions.dll"
)

Write-Host "Step 1/3: Generating Apsara Clip Queue.ico..." -ForegroundColor Cyan
& $csc /nologo /target:winexe /platform:anycpu /optimize+ "/out:$tmpExe" $refs $sources
if ($LASTEXITCODE -ne 0) { throw "Initial compile failed!" }

$genProc = Start-Process -FilePath $tmpExe -ArgumentList "--gen-icon `"$icoPath`"" -Wait -PassThru
if ($genProc.ExitCode -ne 0 -or -not (Test-Path $icoPath)) {
    throw "Icon generation failed!"
}
Remove-Item $tmpExe -Force

Write-Host "Step 2/3: Compiling Apsara Clip Queue.exe with embedded icon..." -ForegroundColor Cyan
& $csc /nologo /target:winexe /platform:anycpu /optimize+ "/win32icon:$icoPath" "/out:$outExe" $refs $sources
if ($LASTEXITCODE -ne 0) { throw "Final compile failed!" }

Write-Host "Step 3/3: Running self-tests..." -ForegroundColor Cyan
$testProc = Start-Process -FilePath $outExe -ArgumentList "--self-test" -Wait -PassThru
if ($testProc.ExitCode -ne 0) { throw "Self-test failed with exit code $($testProc.ExitCode)" }

$sizeKB = [Math]::Round((Get-Item $outExe).Length / 1KB, 1)
Write-Host "BUILD SUCCEEDED: $outExe ($sizeKB KB)" -ForegroundColor Green
