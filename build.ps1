<#
.SYNOPSIS
  Builds (and optionally deploys) the Gimbal Display BepInEx plugin for Nuclear Option.

.EXAMPLE
  ./build.ps1
  ./build.ps1 -Deploy
  ./build.ps1 -GameDir "D:\SteamLibrary\steamapps\common\Nuclear Option" -Deploy
  ./build.ps1 -Check          # run the math tests + compile check, no game required
#>
[CmdletBinding()]
param(
    [string]$GameDir = $env:NUCLEAR_OPTION_DIR,
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',
    [switch]$Deploy,
    [switch]$Check
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Push-Location $root
try {
    if ($Check) {
        Write-Host '== core math tests ==' -ForegroundColor Cyan
        dotnet run --project 'tests/CoreTests/CoreTests.csproj' -c Release
        if ($LASTEXITCODE -ne 0) { throw 'Core tests failed.' }

        Write-Host '== compile check (Unity 2021.3 + game stubs) ==' -ForegroundColor Cyan
        dotnet build 'tools/StubCheck/StubCheck.csproj' -c Release --nologo
        if ($LASTEXITCODE -ne 0) { throw 'Compile check failed.' }

        Write-Host 'All checks passed.' -ForegroundColor Green
        return
    }

    function Find-GameDir {
        $candidates = New-Object System.Collections.Generic.List[string]

        $candidates.Add('C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option')
        $candidates.Add('C:\Program Files\Steam\steamapps\common\Nuclear Option')

        $steamPath = $null
        try {
            $steamPath = (Get-ItemProperty -Path 'HKCU:\Software\Valve\Steam' -Name SteamPath -ErrorAction Stop).SteamPath
        } catch { }

        if (-not $steamPath) {
            try {
                $steamPath = (Get-ItemProperty -Path 'HKLM:\SOFTWARE\WOW6432Node\Valve\Steam' -Name InstallPath -ErrorAction Stop).InstallPath
            } catch { }
        }

        if ($steamPath) {
            $candidates.Add((Join-Path $steamPath 'steamapps/common/Nuclear Option'))
            $vdf = Join-Path $steamPath 'steamapps/libraryfolders.vdf'
            if (Test-Path $vdf) {
                foreach ($line in Get-Content $vdf) {
                    if ($line -match '"path"\s+"([^"]+)"') {
                        $library = $matches[1] -replace '\\\\', '\'
                        $candidates.Add((Join-Path $library 'steamapps/common/Nuclear Option'))
                    }
                }
            }
        }

        foreach ($candidate in $candidates) {
            if ($candidate -and (Test-Path (Join-Path $candidate 'NuclearOption_Data/Managed/Assembly-CSharp.dll'))) {
                return $candidate
            }
        }

        return $null
    }

    if (-not $GameDir) {
        $GameDir = Find-GameDir
    }

    if (-not $GameDir -or -not (Test-Path (Join-Path $GameDir 'NuclearOption_Data/Managed/Assembly-CSharp.dll'))) {
        throw "Could not find Nuclear Option. Pass -GameDir '<path to Nuclear Option>' or set NUCLEAR_OPTION_DIR."
    }

    Write-Host "Game: $GameDir" -ForegroundColor DarkGray
    dotnet build 'src/GimbalDisplay/GimbalDisplay.csproj' -c $Configuration --nologo "-p:GameDir=$GameDir"
    if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }

    $dll = Join-Path $root "src/GimbalDisplay/bin/$Configuration/GimbalDisplay.dll"
    Write-Host "Built: $dll" -ForegroundColor Green

    if ($Deploy) {
        $target = Join-Path $GameDir 'BepInEx/plugins/GimbalDisplay'
        New-Item -ItemType Directory -Force -Path $target | Out-Null
        Copy-Item $dll $target -Force
        $pdb = [System.IO.Path]::ChangeExtension($dll, '.pdb')
        if (Test-Path $pdb) { Copy-Item $pdb $target -Force }
        Write-Host "Deployed to: $target" -ForegroundColor Green
    }
}
finally {
    Pop-Location
}
