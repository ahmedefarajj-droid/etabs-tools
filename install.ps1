# ETABS Tools installer / updater — Created by Ahmed Elsayed
# Finds ETABS 22/23 (2024-2025 releases) on this PC, builds the plugin for each one against its own ETABSv1.dll
# and installs it to %LOCALAPPDATA%\EtabsTools\ETABS <version>\EtabsTools.dll  (fixed path -> add it to ETABS once).
param([switch]$WaitForEtabs)

$ErrorActionPreference = 'Stop'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
$here = $PSScriptRoot
$root = Join-Path $env:LOCALAPPDATA 'EtabsTools'
New-Item -ItemType Directory -Force -Path $root | Out-Null
Add-Type -AssemblyName System.Windows.Forms

function Say($msg, $color = 'Gray') { Write-Host $msg -ForegroundColor $color }
function Popup($msg, $icon = 'Information') {
    [System.Windows.Forms.MessageBox]::Show($msg, 'ETABS Tools', 'OK', $icon) | Out-Null
}

try {
    Say ''
    Say '  ETABS Tools  -  Installer   (Created by Ahmed Elsayed)' Cyan
    Say ''
    Get-ChildItem $here -Recurse -File | Unblock-File -ErrorAction SilentlyContinue

    # ---------------------------------------------------------------- 1) ETABS must be closed (DLL is locked while it runs)
    if (Get-Process -Name 'ETABS' -ErrorAction SilentlyContinue) {
        if ($WaitForEtabs) {
            Say '  Waiting for ETABS to close ...' Yellow
        } else {
            Popup "Please close ETABS, then press OK.`nThe installer continues automatically once ETABS is closed." 'Warning'
        }
        while (Get-Process -Name 'ETABS' -ErrorAction SilentlyContinue) { Start-Sleep -Seconds 2 }
        Start-Sleep -Seconds 2
    }

    # ---------------------------------------------------------------- 2) find ETABS installations
    $bases = @("$env:ProgramFiles\Computers and Structures", "${env:ProgramFiles(x86)}\Computers and Structures") |
             Where-Object { $_ -and (Test-Path $_) }
    $installs = @()
    foreach ($b in $bases) {
        foreach ($d in Get-ChildItem $b -Directory -Filter 'ETABS*') {
            $dll = Join-Path $d.FullName 'ETABSv1.dll'
            $exe = Join-Path $d.FullName 'ETABS.exe'
            if (-not (Test-Path $dll) -or -not (Test-Path $exe)) { continue }
            $major = (Get-Item $exe).VersionInfo.FileMajorPart
            if (-not $major -and ($d.Name -match '(\d+)')) { $major = [int]$Matches[1] }
            if ($major -ge 22) { $installs += [pscustomobject]@{ Name = $d.Name; Dir = $d.FullName; Dll = $dll; Major = [int]$major } }
        }
    }
    if ($installs.Count -eq 0) { throw 'No ETABS 22 or 23 (2024-2025) was found in "Program Files\Computers and Structures".' }
    Say ('  Found: ' + (($installs | ForEach-Object { "$($_.Name) (v$($_.Major))" }) -join ', ')) Green

    # ---------------------------------------------------------------- 3) .NET 8 SDK (installed for this user only if missing, no admin needed)
    function Find-Dotnet {
        $candidates = @((Get-Command dotnet -ErrorAction SilentlyContinue).Source, (Join-Path $root 'dotnet\dotnet.exe'))
        foreach ($p in $candidates) {
            if ($p -and (Test-Path $p)) {
                $sdks = & $p --list-sdks 2>$null
                if ($sdks -match '^(8|9|10)\.') { return $p }
            }
        }
        return $null
    }
    $dotnet = Find-Dotnet
    if (-not $dotnet) {
        Say '  Installing .NET 8 SDK (one time, ~250 MB) ...' Yellow
        [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
        $di = Join-Path $env:TEMP 'dotnet-install.ps1'
        Invoke-WebRequest 'https://dot.net/v1/dotnet-install.ps1' -OutFile $di -UseBasicParsing
        & $di -Channel 8.0 -InstallDir (Join-Path $root 'dotnet') -NoPath
        $dotnet = Find-Dotnet
        if (-not $dotnet) { throw '.NET 8 SDK could not be installed.' }
    }
    Say "  Using $dotnet" DarkGray

    # ---------------------------------------------------------------- 4) build + install for each ETABS
    $proj = Join-Path $here 'EtabsTools.csproj'
    $version = (Get-Content (Join-Path $here 'version.txt') -Raw).Trim()
    $done = @()
    foreach ($i in $installs) {
        $tf = 'net8.0-windows'
        $tmp = Join-Path $env:TEMP ("EtabsTools-build-" + $i.Major)
        if (Test-Path $tmp) { Remove-Item $tmp -Recurse -Force }
        Say "  Building for $($i.Name)  [$tf] ..." Cyan
        & $dotnet build $proj -c Release -f $tf --no-incremental -nologo -v q "-p:EtabsDll=$($i.Dll)" -o $tmp
        if ($LASTEXITCODE -ne 0) { throw "Build failed for $($i.Name). Send the red error lines above." }

        $dest = Join-Path $root ("ETABS " + $i.Major)
        New-Item -ItemType Directory -Force -Path $dest | Out-Null
        Get-ChildItem $tmp -File | Where-Object { $_.Name -notlike 'ETABSv1*' -and $_.Name -notlike 'CSiAPIv1*' } |
            Copy-Item -Destination $dest -Force
        $done += [pscustomobject]@{ Name = $i.Name; Path = (Join-Path $dest 'EtabsTools.dll') }
        Say "    -> $(Join-Path $dest 'EtabsTools.dll')" Green
    }

    Set-Content (Join-Path $root 'installed-version.txt') $version

    # ---------------------------------------------------------------- 5) tell the user what to do (only once per ETABS)
    $lines = $done | ForEach-Object { "$($_.Name):`n   $($_.Path)" }
    $guide = @"
ETABS Tools v$version installed.

ONE-TIME step in each ETABS (only the first install, not after updates):
  Tools > Add/Show Plug-Ins > Add
     Plugin Name :  EtabsTools
     Path        :  (below - already copied to clipboard)
     Menu Text   :  Load Combinations

$($lines -join "`n")
"@
    Set-Content (Join-Path $root 'HOW-TO-ADD-PLUGIN.txt') $guide
    Set-Clipboard -Value $done[0].Path

    if ($WaitForEtabs) { Popup "ETABS Tools updated to v$version.`nOpen ETABS and use it as usual." }
    else { Popup $guide }
    Say '  Done.' Green
}
catch {
    Say ''
    Say ('  ERROR: ' + $_.Exception.Message) Red
    Popup ("Install failed:`n" + $_.Exception.Message) 'Error'
    if ($WaitForEtabs) { Read-Host '  Press Enter to close' }
    exit 1
}
