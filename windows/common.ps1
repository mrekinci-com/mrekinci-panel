$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = New-Object Text.UTF8Encoding($false)
$Distro = 'Ubuntu'
$RepoWin = Split-Path $PSScriptRoot -Parent
function Get-Distros {
    # wsl -l -q prints UTF-16; strip the NULs.
    $list = & wsl.exe -l -q 2>$null
    if ($LASTEXITCODE -ne 0 -or -not $list) { return @() }
    return @($list | ForEach-Object { ($_ -replace "`0", '').Trim() } | Where-Object { $_ })
}
function Test-Admin {
    $id = [Security.Principal.WindowsIdentity]::GetCurrent()
    return (New-Object Security.Principal.WindowsPrincipal($id)).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
}
function Invoke-Linux([string]$Command) {
    & wsl.exe -d $Distro -- bash -lc $Command
    return $LASTEXITCODE
}
