# Local configuration checks only. No key material is printed and no services are called.
param([string]$KeyPath = 'D:\Keys\CatMergeTown\upload.keystore')
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..'))
$src = "$root/Assets/CatMergeTown/Resources/CatMergeTown"
$config = Get-Content -LiteralPath "$src/services.json" -Raw -Encoding UTF8 | ConvertFrom-Json
function Write-LaunchCheck([string]$name, [bool]$ok) {
    [pscustomobject]@{Check=$name; Status=$(if($ok){'PRESENT'}else{'CHECK'})}
}
try { $editor = & "$PSScriptRoot/Find-ProjectUnity.ps1" } catch { $editor = $null }
Write-LaunchCheck 'Project Unity + Android JDK' ($null -ne $editor)
Write-LaunchCheck 'Android SDK and NDK' ($null -ne $editor -and
    (Test-Path "$($editor.Directory.FullName)/Data/PlaybackEngines/AndroidPlayer/SDK/platform-tools/adb.exe") -and
    (Test-Path "$($editor.Directory.FullName)/Data/PlaybackEngines/AndroidPlayer/NDK/source.properties"))
Write-LaunchCheck 'Upload key file' (Test-Path -LiteralPath $KeyPath -PathType Leaf)
Write-LaunchCheck 'Support email' ($config.supportEmail -match '^\S+@\S+\.\S+$')
Write-LaunchCheck 'Public policy URL' ($config.privacyPolicyUrl -match '^https://[^/\s]+')
Write-LaunchCheck 'Firebase configuration' ((Test-Path "$root/Assets/google-services.json") -or
    (Test-Path 'D:\CatMergeTown_Secrets\google-services.json'))
Write-LaunchCheck 'Cloud Save + Play Games settings' ($config.cloudSave -and ![string]::IsNullOrWhiteSpace($config.playGamesWebClientId))
Write-LaunchCheck 'Store receipt configuration' (![string]::IsNullOrWhiteSpace($config.playLicenseKey))
foreach ($name in 'adUnitEnergy','adUnitCooldown','adUnitDouble','adUnitBubble','adUnitShopGift') {
    Write-LaunchCheck $name ($config.$name -match '^ca-app-pub-\d+/\d+$' -and $config.$name -notmatch '^ca-app-pub-3940256099942544/')
}
$ids = @(Import-Csv "$src/BM/Products.csv" | Where-Object { $_.phase -in 'KEEP','P1' -and $_.currency -eq 'KRW' } | ForEach-Object { $_.id })
$expected = 'dia_s','dia_m','dia_l','starter','energy_pack','skip_30'
Write-LaunchCheck 'Six launch SKUs in local catalog' ($ids.Count -eq 6 -and !(Compare-Object $expected $ids))

