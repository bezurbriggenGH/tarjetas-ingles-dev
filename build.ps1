# Compila TarjetasApp.exe usando el compilador de C# incluido en Windows (.NET Framework 4.x).
$ErrorActionPreference = 'Stop'
$fw  = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$csc = Join-Path $fw 'csc.exe'
$wpf = Join-Path $fw 'WPF'
$root = $PSScriptRoot

# Si la app está abierta, cerrarla para poder sobrescribir el .exe
Get-Process TarjetasApp -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 300

& $csc /nologo /codepage:65001 /optimize+ /target:winexe /platform:anycpu `
    /out:"$root\TarjetasApp.exe" `
    /win32icon:"$root\src\app.ico" /resource:"$root\src\app.ico",app.ico `
    /lib:"$wpf" `
    /r:PresentationFramework.dll /r:PresentationCore.dll /r:WindowsBase.dll /r:System.Xaml.dll `
    /r:System.Windows.Forms.dll /r:System.Drawing.dll `
    "$root\src\TarjetasApp.cs"

if ($LASTEXITCODE -ne 0) { throw "Falló la compilación" }
Write-Host "OK -> $root\TarjetasApp.exe"
