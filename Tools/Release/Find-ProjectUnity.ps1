# Resolve the project-pinned Windows Unity installation without launching it.
param([string]$EditorPath = $env:CMT_UNITY_EDITOR)
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..'))
$match = Select-String -LiteralPath "$root/ProjectSettings/ProjectVersion.txt" -Pattern '^m_EditorVersion: (\S+)'
if (!$match) { throw 'Cannot read m_EditorVersion' }
$version = $match.Matches[0].Groups[1].Value
$paths = @("D:\Unity\$version\Editor\Unity.exe", "$env:ProgramFiles\Unity\Hub\Editor\$version\Editor\Unity.exe")
if ($EditorPath) { $paths = @($EditorPath) }
foreach ($path in $paths) {
    if (!(Test-Path -LiteralPath $path -PathType Leaf)) { continue }
    $exe = Get-Item -LiteralPath $path
    if ($exe.VersionInfo.ProductVersion -notlike "$version*") { continue }
    $android = Join-Path $exe.Directory.FullName 'Data\PlaybackEngines\AndroidPlayer'
    if (!(Test-Path -LiteralPath "$android/OpenJDK/bin/keytool.exe")) { continue }
    return $exe
}
throw "Unity $version with Android OpenJDK required. Set CMT_UNITY_EDITOR to the Unity.exe path."

