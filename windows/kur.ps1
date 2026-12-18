# Installs the panel on Windows inside WSL2 (Ubuntu): the same system as the live Linux server.
. "$PSScriptRoot\common.ps1"
try {
    if (-not (Get-Distros | Where-Object { $_ -eq $Distro })) {
        Write-Host 'WSL ve Ubuntu kuruluyor (yonetici izni gerekir) / Installing WSL and Ubuntu (needs administrator)'
        if (-not (Test-Admin)) {
            Start-Process powershell.exe -Verb RunAs -Wait -ArgumentList "-NoProfile -ExecutionPolicy Bypass -Command `"wsl.exe --install -d $Distro; Read-Host 'Enter'`""
        } else {
            & wsl.exe --install -d $Distro
        }
        Write-Host ''
        Write-Host 'Bilgisayari yeniden baslatin. Ubuntu acilinca bir Linux kullanici adi ve sifresi belirleyin, sonra Kur.bat dosyasini tekrar calistirin.'
        Write-Host 'Restart Windows. When Ubuntu opens, choose a Linux user name and password, then run Kur.bat again.'
        exit 0
    }
    # Copy this folder into the Linux home (fast, Linux permissions); data and settings live elsewhere and are kept.
    $src = (& wsl.exe -d $Distro -- wslpath -a ($RepoWin -replace '\\', '/')).Trim()
    $copy = "mkdir -p ~/mrekinci-panel && cp -a '$src'/. ~/mrekinci-panel/ && rm -rf ~/mrekinci-panel/.git && " +
            "find ~/mrekinci-panel/host -type f \( -name '*.sh' -o -name '*.py' \) -exec sed -i 's/\r$//' {} + && " +
            "chmod 755 ~/mrekinci-panel/host/*.sh ~/mrekinci-panel/host/terminal/*.sh ~/mrekinci-panel/host/terminal/*.py"
    if ((Invoke-Linux $copy) -ne 0) { throw 'Dosyalar Ubuntu icine kopyalanamadi / Copy into Ubuntu failed' }
    $lang = 'en'
    if ((Get-UICulture).TwoLetterISOLanguageName -eq 'tr') { $lang = 'tr' }
    $zones = @{ 'Turkey Standard Time' = 'Europe/Istanbul'; 'GMT Standard Time' = 'Europe/London';
                'W. Europe Standard Time' = 'Europe/Berlin'; 'Romance Standard Time' = 'Europe/Paris';
                'Central Europe Standard Time' = 'Europe/Budapest'; 'Russian Standard Time' = 'Europe/Moscow' }
    $tz = $zones[[TimeZoneInfo]::Local.Id]
    if (-not $tz) { $tz = 'UTC' }
    $install = "PANEL_LANG=$lang PANEL_TZ=$tz ~/mrekinci-panel/host/install.sh"
    $code = Invoke-Linux $install
    if ($code -eq 3) {
        Write-Host 'WSL yeniden baslatiliyor / Restarting WSL'
        & wsl.exe --shutdown
        Start-Sleep -Seconds 8
        $code = Invoke-Linux $install
    }
    if ($code -ne 0) { throw "Kurulum basarisiz (kod $code) / Setup failed (code $code)" }
    # Desktop shortcut to Baslat.bat
    $shell = New-Object -ComObject WScript.Shell
    $link = $shell.CreateShortcut((Join-Path ([Environment]::GetFolderPath('Desktop')) 'Panel.lnk'))
    $link.TargetPath = Join-Path $PSScriptRoot 'Baslat.bat'
    $link.WorkingDirectory = $PSScriptRoot
    $link.Save()
    Write-Host 'Kurulum tamam. Masaustundeki "Panel" ile baslatin. / Setup complete. Start with "Panel" on the desktop.'
} catch { Write-Host $_.Exception.Message; exit 1 }
