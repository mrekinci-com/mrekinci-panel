# Starts the panel inside WSL and opens the browser; keep this window open (it keeps WSL running).
. "$PSScriptRoot\common.ps1"
try {
    $opener = Start-Job -ScriptBlock {
        for ($i = 0; $i -lt 180; $i++) {
            try { if ((Invoke-WebRequest 'http://localhost:9292/api/health' -UseBasicParsing -TimeoutSec 2).StatusCode -eq 200) { Start-Process 'http://localhost:9292'; return } } catch { }
            Start-Sleep -Seconds 1
        }
    }
    $code = Invoke-Linux '~/mrekinci-panel/host/start.sh'
    Stop-Job $opener -ErrorAction SilentlyContinue
    exit $code
} catch { Write-Host $_.Exception.Message; exit 1 }
