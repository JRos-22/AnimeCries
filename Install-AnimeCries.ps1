<#
  MonMMO anime cries -- one-step installer (Windows).

  Uses YOUR OWN BlackVoices.nds to build the anime cries and installs them into MonMMO on your Android
  phone over USB. No game audio is downloaded or shipped: everything comes from the ROM you provide.

    .\Install-AnimeCries.ps1                              # asks for the ROM with a file picker
    .\Install-AnimeCries.ps1 -Rom "D:\roms\BlackVoices.nds"
    .\Install-AnimeCries.ps1 -Restore                     # put back the cries saved by the last install

  Phone: USB cable, "File transfer" mode, MonMMO already baked once (open the game and finish the bake).
#>
param(
    [string]$Rom,
    [switch]$Restore,
    [string]$BackupRoot = (Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'MonMMO-cries-backup')
)
$ErrorActionPreference = 'Stop'
$KnownSha256 = '1423dee0769621b9f077c9c072a4b53a87f6d362c311f51696801391a0c20f34'   # the BlackVoices build this was tested with

Add-Type -Path (Join-Path $PSScriptRoot 'src\AnimeCries.cs')
$shell = New-Object -ComObject Shell.Application

function Get-CriesFolder {
    $phone = $shell.NameSpace(17).Items() | Where-Object Type -eq 'Mobile Phone' | Select-Object -First 1
    if (-not $phone) { throw "No phone found. Connect it by USB and choose 'File transfer' on the phone." }
    $storage = $phone.GetFolder.Items() | Select-Object -First 1
    if (-not $storage) { throw "The phone is locked or USB is not in 'File transfer' mode. Unlock it and try again." }
    $f = $storage.GetFolder
    foreach ($n in 'Android','data','com.monmmo.android','files','baked','ui','sound','cries') {
        $next = $f.Items() | Where-Object Name -eq $n | Select-Object -First 1
        if (-not $next) { throw "Could not find '$n' on the phone. Is MonMMO installed and has it finished its first bake?" }
        $f = $next.GetFolder
    }
    $f
}

# MTP shows names WITHOUT extension, so always work with System.FileName / System.Size.
function Get-PhoneFiles($folder) {
    $map = @{}
    foreach ($i in $folder.Items()) { $map[[string]$i.ExtendedProperty('System.FileName')] = $i }
    $map
}

function Install-Folder([string]$sourceDir, [string]$parkDir) {
    $cries = Get-CriesFolder
    $want = @(Get-ChildItem $sourceDir -Filter *.wav)
    $phone = Get-PhoneFiles $cries
    $replace = @($want | Where-Object { $phone.ContainsKey($_.Name) -and [long]$phone[$_.Name].ExtendedProperty('System.Size') -ne $_.Length })
    if ($replace.Count) {
        Write-Host "Moving $($replace.Count) current cries off the phone (MTP cannot overwrite)..."
        New-Item -ItemType Directory -Force $parkDir | Out-Null
        foreach ($f in $replace) { $shell.NameSpace((Resolve-Path $parkDir).Path).MoveHere($phone[$f.Name], 0x614) }
        $t = 0
        do { Start-Sleep 2; $t += 2; $phone = Get-PhoneFiles (Get-CriesFolder); $left = @($replace | Where-Object { $phone.ContainsKey($_.Name) }).Count } while ($left -gt 0 -and $t -lt 300)
        if ($left -gt 0) { throw "$left files could not be moved off the phone. Nothing was overwritten; run the installer again." }
    }
    $cries = Get-CriesFolder; $phone = Get-PhoneFiles $cries
    $copy = @($want | Where-Object { -not $phone.ContainsKey($_.Name) })
    Write-Host "Copying $($copy.Count) cries to the phone..."
    foreach ($f in $copy) { $cries.CopyHere($f.FullName, 0x614) }
    $t = 0
    do { Start-Sleep 3; $t += 3; $phone = Get-PhoneFiles (Get-CriesFolder); $bad = @($want | Where-Object { -not $phone.ContainsKey($_.Name) -or [long]$phone[$_.Name].ExtendedProperty('System.Size') -ne $_.Length }) } while ($bad.Count -gt 0 -and $t -lt 400)
    if ($bad.Count) { throw "$($bad.Count) cries did not arrive correctly (e.g. $($bad[0].Name)). Run the installer again." }
    Write-Host "Verified: all $($want.Count) cries on the phone match." -ForegroundColor Green
}

if ($Restore) {
    $last = Get-ChildItem $BackupRoot -Directory -ErrorAction SilentlyContinue | Sort-Object Name -Descending | Select-Object -First 1
    if (-not $last) { throw "No backup found in $BackupRoot." }
    Write-Host "Restoring the cries saved in $($last.FullName)"
    Install-Folder (Join-Path $last.FullName 'cries') (Join-Path $last.FullName 'replaced-by-restore')
    Write-Host "Done. Close MonMMO completely and open it again."
    return
}

if (-not $Rom) {
    Add-Type -AssemblyName System.Windows.Forms
    $dlg = New-Object System.Windows.Forms.OpenFileDialog
    $dlg.Title = 'Choose your BlackVoices.nds'; $dlg.Filter = 'Nintendo DS ROM (*.nds)|*.nds'
    if ($dlg.ShowDialog() -ne 'OK') { throw "No ROM chosen." }
    $Rom = $dlg.FileName
}
if (-not (Test-Path $Rom)) { throw "ROM not found: $Rom" }

Write-Host "Checking the ROM..."
$sha = [AnimeCries.Nds]::Sha256($Rom)
if ($sha -ne $KnownSha256) { Write-Warning "This is not the BlackVoices build this mod was tested with. Continuing; check the cries in game." }

$work = Join-Path ([IO.Path]::GetTempPath()) ('monmmo-anime-cries-' + [guid]::NewGuid().ToString('N'))
try {
    Write-Host "Extracting cries from the ROM..."
    $n = [AnimeCries.Convert]::ExtractAll($Rom, (Join-Path $work 'cries'), 1, 649)
    if ($n -lt 600) { throw "Only $n cries found -- this does not look like BlackVoices." }
    Write-Host "Extracted $n cries."

    # back up what is on the phone now (the bake's own cries, or a previous install)
    $stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
    $backup = Join-Path $BackupRoot $stamp
    Install-Folder (Join-Path $work 'cries') (Join-Path $backup 'cries')
    Write-Host "Your previous cries are saved in $backup  (restore with -Restore)."
    Write-Host "Done. Close MonMMO completely and open it again."
} finally {
    Remove-Item -Recurse -Force $work -ErrorAction SilentlyContinue
}
