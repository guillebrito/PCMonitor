param(
    [switch]$Apk,
    [switch]$Install,
    [switch]$Run,
    [string]$Device = ''
)

$ErrorActionPreference = 'Stop'
$Root = $PSScriptRoot
if ([string]::IsNullOrEmpty($Root)) { $Root = (Get-Location).Path }

$IndexSrc = Join-Path $Root 'index.html'
$IndexAsset = Join-Path $Root 'android\app\src\main\assets\index.html'
$UiSrc = Join-Path $Root 'ui'
$UiAsset = Join-Path $Root 'android\app\src\main\assets\ui'
$SrcDir = Join-Path $Root 'src'
$ExeOut = Join-Path $Root 'PCMonitor.exe'
$Csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'

Write-Host '[1/4] Validando JavaScript en ui\*.js e index.html...' -ForegroundColor Cyan
if (Test-Path $UiSrc) {
    $JsFiles = Get-ChildItem -Path $UiSrc -Filter '*.js' | Sort-Object Name
    foreach ($jf in $JsFiles) {
        node --check $jf.FullName
        if ($LASTEXITCODE -ne 0) { throw "Error de sintaxis JS en $($jf.Name)" }
    }
}
$TmpJs = Join-Path ([System.IO.Path]::GetTempPath()) 'pcmonitor_check_js.js'
node -e "const fs=require('fs'),h=fs.readFileSync(process.argv[1],'utf8'),m=[...h.matchAll(/<script[^>]*>([\s\S]*?)<\/script>/gi)].filter(x=>x[1].trim().length>0);fs.writeFileSync(process.argv[2],m.map(x=>x[1]).join('\n;\n'));" $IndexSrc $TmpJs
if ($LASTEXITCODE -ne 0) { throw 'Error extrayendo script de index.html' }
if ((Test-Path $TmpJs) -and ((Get-Item $TmpJs).Length -gt 0)) {
    node --check $TmpJs
    if ($LASTEXITCODE -ne 0) { throw 'Error de sintaxis JS en index.html' }
}
Remove-Item -Force -ErrorAction SilentlyContinue $TmpJs

Write-Host '[2/4] Sincronizando index.html y ui\* hacia Android assets...' -ForegroundColor Cyan
Copy-Item -Force $IndexSrc $IndexAsset
if (Test-Path $UiSrc) {
    if (-not (Test-Path $UiAsset)) { New-Item -ItemType Directory -Force -Path $UiAsset | Out-Null }
    Copy-Item -Force (Join-Path $UiSrc '*') $UiAsset -Recurse
}

Write-Host '[3/4] Compilando PCMonitor.exe desde src\*.cs...' -ForegroundColor Cyan
$RunningProcs = Get-Process PCMonitor -ErrorAction SilentlyContinue
if ($RunningProcs) {
    $RunningProcs | Stop-Process -Force
    $RunningProcs | Wait-Process -Timeout 5 -ErrorAction SilentlyContinue
    Start-Sleep -Milliseconds 400
}

$NvOrphans = Get-CimInstance Win32_Process -Filter "Name = 'nvidia-smi.exe'" -ErrorAction SilentlyContinue |
    Where-Object { $_.CommandLine -like '*--query-gpu*' }
if ($NvOrphans) {
    foreach ($p in $NvOrphans) {
        Stop-Process -Id $p.ProcessId -Force -ErrorAction SilentlyContinue
    }
    Start-Sleep -Milliseconds 300
}

$CsFiles = Get-ChildItem -Path $SrcDir -Filter '*.cs' -Recurse | Sort-Object FullName | ForEach-Object { $_.FullName }
if (-not $CsFiles -or $CsFiles.Count -eq 0) { throw "No se encontraron archivos .cs en $SrcDir" }

& $Csc /nologo /target:winexe /optimize+ "/out:$ExeOut" `
    /r:System.dll `
    /r:System.Core.dll `
    /r:System.Drawing.dll `
    /r:System.Management.dll `
    /r:System.Windows.Forms.dll `
    /r:System.Runtime.dll `
    '/r:C:\Windows\Microsoft.NET\Framework64\v4.0.30319\System.Runtime.WindowsRuntime.dll' `
    '/r:C:\Windows\System32\WinMetadata\Windows.Media.winmd' `
    '/r:C:\Windows\System32\WinMetadata\Windows.Foundation.winmd' `
    '/r:C:\Windows\System32\WinMetadata\Windows.Storage.winmd' `
    $CsFiles
if ($LASTEXITCODE -ne 0) { throw "Error compilando PCMonitor.exe (exit $LASTEXITCODE)" }
Write-Host "OK -> $ExeOut" -ForegroundColor Green

if ($Apk -or $Install) {
    Write-Host '[4/4] Compilando APK Android...' -ForegroundColor Cyan
    $env:JAVA_HOME = 'C:\Android\jdk17'
    $env:ANDROID_HOME = 'C:\Android\Sdk'
    Push-Location (Join-Path $Root 'android')
    try {
        & 'C:\Android\gradle\bin\gradle.bat' assembleDebug --no-daemon
        if ($LASTEXITCODE -ne 0) { throw "Error compilando APK (exit $LASTEXITCODE)" }
    }
    finally { Pop-Location }

    if ($Install) {
        $Adb = 'C:\Android\Sdk\platform-tools\adb.exe'
        $ApkPath = Join-Path $Root 'android\app\build\outputs\apk\debug\app-debug.apk'
        $AdbArgs = @()
        if ($Device) { $AdbArgs += '-s', $Device }
        & $Adb @AdbArgs install -r $ApkPath
        if ($LASTEXITCODE -ne 0) { throw 'Error instalando APK via ADB' }
        try { & $Adb @AdbArgs shell appops set com.guillebrito.pcmonitor WRITE_SETTINGS allow 2>$null } catch { }
        & $Adb @AdbArgs shell run-as com.guillebrito.pcmonitor rm -f files/cached_index.html
        & $Adb @AdbArgs shell am force-stop com.guillebrito.pcmonitor
        & $Adb @AdbArgs shell am start -n com.guillebrito.pcmonitor/.MainActivity
        Write-Host 'OK -> APK instalado y abierto' -ForegroundColor Green
    }
}

if ($Run) {
    Write-Host 'Iniciando PCMonitor.exe en segundo plano...' -ForegroundColor Cyan
    Invoke-CimMethod -ClassName Win32_Process -MethodName Create -Arguments @{ CommandLine = $ExeOut; CurrentDirectory = $Root } | Out-Null
    Start-Sleep -Seconds 1
    Write-Host 'OK -> PCMonitor.exe ejecutándose' -ForegroundColor Green
}
