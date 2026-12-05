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


# ---------------------------------------------------------------------------------------------
# Auto-register the plugin in ETABS (no Tools > Add/Show Plug-Ins needed).
# ETABS keeps its plugin list in  %LOCALAPPDATA%\Computers and Structures\ETABS <ver>\ETABS.ini
# (PlugInName / PlugInPath / PlugInMenuText ...). The exact layout is not documented, so we copy the
# layout of an entry that is already there. A backup of ETABS.ini is always made first.
# Returns: 'registered' | 'already' | 'no-ini' | 'unknown-format'
# ---------------------------------------------------------------------------------------------
function Register-EtabsPlugin([int]$major, [string]$dllPath, [string]$name, [string]$menuText) {
    $ini = Join-Path $env:LOCALAPPDATA "Computers and Structures\ETABS $major\ETABS.ini"
    if (-not (Test-Path $ini)) { return 'no-ini' }
    $raw = [IO.File]::ReadAllText($ini)
    $enc = if ($raw.Length -gt 0 -and [IO.File]::ReadAllBytes($ini)[0] -eq 0xFF) { [Text.Encoding]::Unicode } else { [Text.Encoding]::Default }
    $raw = [IO.File]::ReadAllText($ini, $enc)
    if ($raw -match [regex]::Escape($dllPath)) { return 'already' }

    $lines = [Collections.Generic.List[string]]::new()
    $lines.AddRange([string[]]($raw -split "`r?`n"))

    function NewValue([string]$key, [string]$old) {
        if ($key -match 'Path|File|DLL') { return $dllPath }
        if ($key -match 'Menu')          { return $menuText }
        if ($key -match 'Name')          { return $name }
        return $old                        # e.g. type / enabled flags: keep like the existing plugin
    }

    $kv = '^\s*(?<key>Plug-?In[A-Za-z_]*?)(?<num>\d*)\s*=\s*(?<val>.*?)\s*$'
    $idx = @(); for ($n = 0; $n -lt $lines.Count; $n++) { if ($lines[$n] -match $kv) { $idx += $n } }

    $changed = $false
    if ($idx.Count -gt 0) {
        $numbered = @($idx | Where-Object { ($lines[$_] -match $kv) -and $Matches['num'] -ne '' })
        if ($numbered.Count -gt 0) {
            # Style A:  PlugInName1=..  PlugInPath1=..  (numbered keys)
            $max = ($numbered | ForEach-Object { $null = $lines[$_] -match $kv; [int]$Matches['num'] } | Measure-Object -Maximum).Maximum
            $last = @($numbered | Where-Object { $null = $lines[$_] -match $kv; [int]$Matches['num'] -eq $max })
            $insertAt = ($last | Measure-Object -Maximum).Maximum + 1
            $new = foreach ($n in $last) { $null = $lines[$n] -match $kv; "$($Matches['key'])$($max + 1)=$(NewValue $Matches['key'] $Matches['val'])" }
            $lines.InsertRange($insertAt, [string[]]$new)
            # bump a plugin counter if there is one (e.g. NumberPlugIns=2)
            for ($n = 0; $n -lt $lines.Count; $n++) {
                if ($lines[$n] -match '^\s*(?<k>\w*(Num|Count)\w*Plug\w*|\w*Plug\w*(Num|Count)\w*)\s*=\s*(?<v>\d+)\s*$') {
                    $lines[$n] = "$($Matches['k'])=$([int]$Matches['v'] + 1)"
                }
            }
            $changed = $true
        } else {
            # Style B: repeated blocks of PlugInXxx=.. lines -> copy the last block
            $end = $idx[-1]; $start = $end
            while ($start -gt 0 -and $lines[$start - 1] -match $kv) { $start-- }
            $firstKey = ($lines[$start] -replace $kv, '${key}')
            $blockStart = $start
            for ($n = $end; $n -ge $start; $n--) { if (($lines[$n] -replace $kv, '${key}') -eq $firstKey) { $blockStart = $n; break } }
            $new = for ($n = $blockStart; $n -le $end; $n++) { $null = $lines[$n] -match $kv; "$($Matches['key'])=$(NewValue $Matches['key'] $Matches['val'])" }
            $lines.InsertRange($end + 1, [string[]]$new)
            $changed = $true
        }
    } else {
        # Style C: one line holding all fields, e.g.  PlugInName="X"  PlugInPath="Y"  PlugInMenuText="Z"
        $oneLine = '(?<key>Plug-?In[A-Za-z_]*)\s*[=:]\s*"(?<val>[^"]*)"'
        for ($n = $lines.Count - 1; $n -ge 0; $n--) {
            if (([regex]::Matches($lines[$n], $oneLine)).Count -ge 2) {
                $copy = [regex]::Replace($lines[$n], $oneLine, { param($m) $m.Value.Replace('"' + $m.Groups['val'].Value + '"', '"' + (NewValue $m.Groups['key'].Value $m.Groups['val'].Value) + '"') })
                $lines.Insert($n + 1, $copy)
                $changed = $true
                break
            }
        }
    }
    if (-not $changed) { return 'unknown-format' }

    Copy-Item $ini ($ini + '.bak-EtabsTools-' + (Get-Date -Format 'yyyyMMdd-HHmmss')) -Force
    [IO.File]::WriteAllText($ini, ($lines -join "`r`n"), $enc)
    return 'registered'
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
        $done += [pscustomobject]@{ Name = $i.Name; Major = $i.Major; Path = (Join-Path $dest 'EtabsTools.dll') }
        Say "    -> $(Join-Path $dest 'EtabsTools.dll')" Green
    }

    Set-Content (Join-Path $root 'installed-version.txt') $version

    # ---------------------------------------------------------------- 5) register inside ETABS automatically
    $manual = @()
    foreach ($d in $done) {
        $r = Register-EtabsPlugin $d.Major $d.Path 'EtabsTools' 'Load Combinations'
        Say "  $($d.Name): plugin registration -> $r" $(if ($r -in 'registered','already') { 'Green' } else { 'Yellow' })
        if ($r -notin 'registered','already') { $manual += [pscustomobject]@{ Name = $d.Name; Path = $d.Path; Why = $r } }
    }

    if ($manual.Count -eq 0) {
        $msg = if ($WaitForEtabs) { "ETABS Tools updated to v$version." } else { "ETABS Tools v$version installed." }
        Popup "$msg`n`nOpen ETABS:  Tools > Load Combinations"
    } else {
        # Could not edit ETABS.ini safely -> fall back to the one-time manual add (with the path on the clipboard)
        Set-Clipboard -Value $manual[0].Path
        $why = $manual | ForEach-Object {
            $reason = if ($_.Why -eq 'no-ini') { 'ETABS was never opened on this PC (open it once, close it, run Install.bat again)' } else { 'ETABS.ini layout not recognised' }
            "$($_.Name): $reason`n   $($_.Path)"
        }
        $guide = "ETABS Tools v$version installed, but it could not be added to the ETABS menu automatically:`n`n$($why -join "`n")`n`n" +
                 "Either fix the reason above and run Install.bat again,`nor add it once: Tools > Add/Show Plug-Ins > Browse (path is on the clipboard) > Add."
        Set-Content (Join-Path $root 'HOW-TO-ADD-PLUGIN.txt') $guide
        Popup $guide 'Warning'
    }
    Say '  Done.' Green
}
catch {
    Say ''
    Say ('  ERROR: ' + $_.Exception.Message) Red
    Popup ("Install failed:`n" + $_.Exception.Message) 'Error'
    if ($WaitForEtabs) { Read-Host '  Press Enter to close' }
    exit 1
}
