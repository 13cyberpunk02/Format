<#
Установка или обновление службы печати плоттера на ПК с драйвером Canon TM-300.
Служба забирает листы плоттера с сайта и печатает их через драйвер Canon.

Запуск из корня репозитория, PowerShell от имени администратора (нужен .NET SDK 10):

  .\deploy\plotter-agent\install.ps1 -ServerUrl https://192.168.0.10/ `
      -CertificatePath .\deploy\certs\server.crt -KeyPath .\agent.key

  -ServerUrl        адрес сайта
  -CertificatePath  сертификат сайта (deploy/certs/server.crt с сервера): служба будет доверять ровно ему
  -KeyPath          файл с ключом службы - копия deploy/secrets/PlotterAgent__Key с сервера
  -PrinterName      имя принтера в Windows, по умолчанию «Canon TM-300»

Повторный запуск обновляет службу; -KeyPath и -CertificatePath тогда можно не указывать.
Удаление: .\deploy\plotter-agent\install.ps1 -Uninstall
#>
[CmdletBinding()]
param(
    [string]$ServerUrl,
    [string]$CertificatePath,
    [string]$KeyPath,
    [string]$PrinterName = 'Canon TM-300',
    [string]$InstallDir = "$env:ProgramFiles\Format\PlotterAgent",
    [switch]$Uninstall
)

$ErrorActionPreference = 'Stop'
$serviceName = 'FormatPlotterAgent'
$repo = Resolve-Path (Join-Path $PSScriptRoot '..\..')

$principal = [Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw 'Запустите PowerShell от имени администратора.'
}

$service = Get-Service $serviceName -ErrorAction SilentlyContinue
if ($service -and $service.Status -ne 'Stopped') {
    Stop-Service $serviceName
    $service.WaitForStatus('Stopped', '00:00:30')
}

if ($Uninstall) {
    if ($service) { sc.exe delete $serviceName | Out-Null }
    if (Test-Path $InstallDir) { Remove-Item $InstallDir -Recurse -Force }
    Write-Host 'Служба удалена.'
    return
}

$settingsPath = Join-Path $InstallDir 'appsettings.json'
$keyFile = Join-Path $InstallDir 'agent.key'

# Настройки и ключ прошлой установки переживают обновление
$oldSettings = if (Test-Path $settingsPath) { Get-Content $settingsPath -Raw } else { $null }
$oldKey = if (Test-Path $keyFile) { Get-Content $keyFile -Raw } else { $null }

Write-Host 'Сборка службы...'
dotnet publish (Join-Path $repo 'src\Agents\Format.PlotterAgent') -c Release -o $InstallDir --nologo -v q
if ($LASTEXITCODE -ne 0) { throw 'Сборка не удалась.' }

# Берём новый образец настроек и переносим в него значения прошлой установки: так появляются новые
# параметры, а адрес сайта, отпечаток сертификата и прочее остаются прежними
$settings = Get-Content $settingsPath -Raw | ConvertFrom-Json
if ($oldSettings) {
    $old = $oldSettings | ConvertFrom-Json
    foreach ($property in $old.Agent.PSObject.Properties) {
        $settings.Agent | Add-Member -NotePropertyName $property.Name -NotePropertyValue $property.Value -Force
    }
}

if ($ServerUrl) { $settings.Agent.ServerUrl = $ServerUrl }
if ($CertificatePath) {
    $certificate = New-Object System.Security.Cryptography.X509Certificates.X509Certificate2((Resolve-Path $CertificatePath).Path)
    $settings.Agent.CertificateThumbprint = $certificate.GetCertHashString([System.Security.Cryptography.HashAlgorithmName]::SHA256)
}
$settings.Agent.PrinterName = $PrinterName

if ($settings.Agent.ServerUrl -like '*ADDRESS-OF-THE-SITE*') {
    throw 'Укажите адрес сайта: -ServerUrl https://...'
}
$settings | ConvertTo-Json -Depth 10 | Set-Content $settingsPath -Encoding utf8

if ($KeyPath) {
    (Get-Content (Resolve-Path $KeyPath).Path -Raw).Trim() | Set-Content $keyFile -NoNewline -Encoding ascii
} elseif ($oldKey) {
    $oldKey | Set-Content $keyFile -NoNewline -Encoding ascii
} else {
    throw 'Нет ключа службы: укажите -KeyPath (копия deploy/secrets/PlotterAgent__Key с сервера).'
}

# Ключ читают только система и администраторы
# Ключ читают только служба (SYSTEM) и администраторы. SID, а не имена: на русской Windows группы называются иначе
icacls $keyFile /inheritance:r /grant:r '*S-1-5-18:R' '*S-1-5-32-544:F' | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'Не удалось закрыть доступ к файлу ключа.' }

if (-not (Get-Printer -Name $PrinterName -ErrorAction SilentlyContinue)) {
    Write-Warning "Принтер «$PrinterName» не найден в Windows. Проверьте имя: Get-Printer"
}

$exe = Join-Path $InstallDir 'Format.PlotterAgent.exe'
if (-not $service) {
    New-Service -Name $serviceName -BinaryPathName "`"$exe`"" -DisplayName 'Format: печать плоттера' `
        -Description 'Забирает листы плоттера с сайта Format и печатает их через драйвер Canon.' `
        -StartupType Automatic | Out-Null
    # Упала - перезапустить через минуту
    sc.exe failure $serviceName reset= 86400 actions= restart/60000/restart/60000/restart/60000 | Out-Null
}

Start-Service $serviceName
Write-Host "Служба запущена. Журнал - «Просмотр событий» > Журналы Windows > Приложение, источник Format.PlotterAgent."
