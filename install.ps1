param([switch] $Uninstall)

$ErrorActionPreference = 'Stop'
$hostName = 'local.workbuddy_edge_switcher'
$installDirectory = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'WorkBuddyEdgeSwitcher'
$nativeManifest = Join-Path $installDirectory 'native-host.json'
$hostExe = Join-Path $installDirectory 'WorkBuddyEdgeHost.exe'
$registryKey = 'HKCU:\Software\Microsoft\Edge\NativeMessagingHosts\' + $hostName

if ($Uninstall) {
    if (Test-Path -LiteralPath $registryKey) {
        Remove-Item -LiteralPath $registryKey
    }
    foreach ($path in @($nativeManifest, $hostExe)) {
        if (Test-Path -LiteralPath $path) {
            Remove-Item -LiteralPath $path
        }
    }
    Write-Host 'Helper removed. Edge profiles and account names remain in LocalAppData.'
    return
}

$manifestPath = Join-Path $PSScriptRoot 'manifest.json'
$extension = Get-Content -LiteralPath $manifestPath -Raw -Encoding UTF8 | ConvertFrom-Json
$sha = [System.Security.Cryptography.SHA256]::Create()
try {
    $digest = $sha.ComputeHash([Convert]::FromBase64String($extension.key))
} finally {
    $sha.Dispose()
}
# Chromium maps the first 16 bytes of SHA-256 to extension ID letters a-p.
$extensionId = -join ($digest[0..15] | ForEach-Object {
    [char](97 + ($_ -shr 4))
    [char](97 + ($_ -band 15))
})

$compiler = @(
    (Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'),
    (Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe')
) | Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } | Select-Object -First 1
if (!$compiler) { throw 'The built-in Windows .NET Framework 4 C# compiler is missing.' }

[IO.Directory]::CreateDirectory($installDirectory) | Out-Null
$source = Join-Path $PSScriptRoot 'host\WorkBuddyEdgeHost.cs'
$stagedExe = Join-Path $installDirectory ('host-' + [Guid]::NewGuid().ToString('N') + '.exe')
$stagedManifest = Join-Path $installDirectory ('manifest-' + [Guid]::NewGuid().ToString('N') + '.tmp')
try {
    & $compiler /nologo /target:winexe /optimize+ /codepage:65001 /reference:System.Web.Extensions.dll "/out:$stagedExe" $source
    if ($LASTEXITCODE -ne 0) { throw 'The WorkBuddy helper could not be compiled.' }

    $hostConfig = @{
        name = $hostName
        description = 'Local Edge profile launcher for WorkBuddy'
        path = $hostExe
        type = 'stdio'
        allowed_origins = @("chrome-extension://$extensionId/")
    } | ConvertTo-Json
    [IO.File]::WriteAllText($stagedManifest, $hostConfig, [Text.UTF8Encoding]::new($false))

    if ([IO.File]::Exists($hostExe)) {
        [IO.File]::Replace($stagedExe, $hostExe, [NullString]::Value)
    } else {
        [IO.File]::Move($stagedExe, $hostExe)
    }
    if ([IO.File]::Exists($nativeManifest)) {
        [IO.File]::Replace($stagedManifest, $nativeManifest, [NullString]::Value)
    } else {
        [IO.File]::Move($stagedManifest, $nativeManifest)
    }

    New-Item -Path $registryKey -Force | Out-Null
    Set-Item -LiteralPath $registryKey -Value $nativeManifest
} finally {
    [IO.File]::Delete($stagedExe)
    [IO.File]::Delete($stagedManifest)
}

Write-Host 'WorkBuddy helper installed for the current Windows user.'
Write-Host 'In Edge, open edge://extensions, enable Developer mode, and load this folder:'
Write-Host $PSScriptRoot
