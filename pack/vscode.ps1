# ============================================================
#  LLMPACK - VS CODE one-click (PowerShell 5.1, sin dependencias)
#  Deja tu IA local enchufada a VS Code en un solo paso:
#    - Detecta VS Code y la extension Continue
#    - Ofrece instalar Continue si falta (code --install-extension)
#    - Escribe la config de Continue (%USERPROFILE%\.continue\config.json)
#    - Merguea la config de Cline en settings.json de VS Code
#    - Ofrece levantar el servidor local (loopback, puerto 8080)
#  Nada sale de tu maquina. Todo va a http://127.0.0.1
# ============================================================
param([int]$Port = 8080)

$ErrorActionPreference = "Stop"
$Root = Split-Path -Parent $PSScriptRoot

Write-Host ""
Write-Host "==================================================" -ForegroundColor DarkCyan
Write-Host "  LLMPACK -> VS CODE: Copilot local en un click"    -ForegroundColor Cyan
Write-Host "==================================================" -ForegroundColor DarkCyan

# --- 1. configs base (las genera llm vscode; si faltan, las creo aca) ---
$CfgDir = Join-Path $Root "pack\vscode"
New-Item -ItemType Directory -Force -Path $CfgDir | Out-Null
$ContinueCfgPath = Join-Path $CfgDir "continue-config.json"
$ClineCfgPath = Join-Path $CfgDir "cline-settings.json"

# modelo por defecto: el primero que haya en models\
$Model = "mistral-7b-instruct"
$ModelsDir = Join-Path $Root "models"
if (Test-Path $ModelsDir) {
    $Primero = Get-ChildItem $ModelsDir -Directory | Select-Object -First 1
    if ($Primero) { $Model = $Primero.Name }
}
$ApiBase = "http://127.0.0.1:$Port/v1"

if (-not (Test-Path $ContinueCfgPath)) {
    $ContinueCfg = @{
        models = @(@{
            title   = "BYAKKO (local, LLMPack)"
            provider = "openai"
            model   = $Model
            apiBase = $ApiBase
            apiKey  = "byakko-local"
        })
    } | ConvertTo-Json -Depth 5
    Set-Content -Path $ContinueCfgPath -Value $ContinueCfg -Encoding UTF8
}
if (-not (Test-Path $ClineCfgPath)) {
    $ClineCfg = @{
        "cline.apiProvider" = "openai-compatible"
        "cline.openaiCompatible.baseUrl" = $ApiBase
        "cline.openaiCompatible.modelId" = $Model
        "cline.openaiCompatible.apiKey" = "byakko-local"
    } | ConvertTo-Json -Depth 5
    Set-Content -Path $ClineCfgPath -Value $ClineCfg -Encoding UTF8
}

Write-Host ("  Modelo:   " + $Model)
Write-Host ("  Servidor: " + $ApiBase + "  (solo loopback)")

# --- 2. VS Code detectado? ---
$CodeCmd = Get-Command code -ErrorAction SilentlyContinue
if (-not $CodeCmd) {
    Write-Host ""
    Write-Host "[X] No encontre VS Code (comando 'code' no esta en el PATH)." -ForegroundColor Red
    Write-Host "    Instala VS Code o abre Command Palette -> 'Shell Command: Install 'code' command in PATH'."
    Write-Host "    Las configs igual quedaron en pack\vscode\: pegalas a mano."
    exit 1
}
Write-Host "  [OK] VS Code encontrado" -ForegroundColor Green

# --- 3. extension Continue ---
$Exts = & code --list-extensions 2>$null
$TieneContinue = $Exts -contains "Continue.continue"
$TieneCline = $Exts -contains "saoudrizwan.claude-dev"
if (-not $TieneContinue) {
    $Rta = Read-Host "[?] Instalo la extension Continue ahora? (s/n)"
    if ($Rta -eq "s" -or $Rta -eq "si" -or $Rta -eq "sí") {
        & code --install-extension Continue.continue
        if ($LASTEXITCODE -eq 0) { Write-Host "  [OK] Continue instalada" -ForegroundColor Green }
    } else {
        Write-Host "  [--] Seguis sin Continue: el chat/autocomplete no se enchufan."
    }
} else {
    Write-Host "  [OK] Continue ya esta instalada" -ForegroundColor Green
}
if ($TieneCline) { Write-Host "  [OK] Cline detectada: se configura sola abajo" -ForegroundColor Green }

# --- 4. config de Continue (%USERPROFILE%\.continue\config.json) ---
$ContinueUserDir = Join-Path $env:USERPROFILE ".continue"
$ContinueUserCfg = Join-Path $ContinueUserDir "config.json"
if (-not (Test-Path $ContinueUserDir)) { New-Item -ItemType Directory -Force -Path $ContinueUserDir | Out-Null }
if (Test-Path $ContinueUserCfg) {
    $Backup = $ContinueUserCfg + ".bak-byakko"
    Copy-Item $ContinueUserCfg $Backup -Force
    Write-Host ("  [i] Tu config de Continue anterior quedo en: " + $Backup)
}
$NuevaCfg = Get-Content $ContinueCfgPath -Raw
Set-Content -Path $ContinueUserCfg -Value $NuevaCfg -Encoding UTF8
Write-Host "  [OK] Continue configurada: $ContinueUserCfg" -ForegroundColor Green

# --- 5. config de Cline (settings.json de VS Code) ---
$SettingsPath = Join-Path $env:APPDATA "Code\User\settings.json"
if (Test-Path $SettingsPath) {
    $Backup = $SettingsPath + ".bak-byakko"
    Copy-Item $SettingsPath $Backup -Force
    try {
        $Settings = Get-Content $SettingsPath -Raw | ConvertFrom-Json
    } catch {
        Write-Host "[!] Tu settings.json tiene comentarios o formato JSONC, no lo toco." -ForegroundColor Yellow
        Write-Host "    Pega a mano los valores de: $ClineCfgPath"
        $Settings = $null
    }
    if ($Settings) {
        $Settings | Add-Member -NotePropertyName "cline.apiProvider" -NotePropertyValue "openai-compatible" -Force
        $Settings | Add-Member -NotePropertyName "cline.openaiCompatible.baseUrl" -NotePropertyValue $ApiBase -Force
        $Settings | Add-Member -NotePropertyName "cline.openaiCompatible.modelId" -NotePropertyValue $Model -Force
        $Settings | Add-Member -NotePropertyName "cline.openaiCompatible.apiKey" -NotePropertyValue "byakko-local" -Force
        $Settings | ConvertTo-Json -Depth 10 | Set-Content -Path $SettingsPath -Encoding UTF8
        Write-Host "  [OK] Cline configurada (backup en settings.json.bak-byakko)" -ForegroundColor Green
    }
} else {
    Write-Host "  [--] No hay settings.json todavia: cuando lo necesites, pega los valores de:"
    Write-Host ("      " + $ClineCfgPath)
}

# --- 6. servidor ---
Write-Host ""
$Rta2 = Read-Host "[?] Levanto el servidor local ahora (llm serve --port $Port)? (s/n)"
if ($Rta2 -eq "s" -or $Rta2 -eq "si" -or $Rta2 -eq "sí") {
    $Llm = Join-Path $Root "bin\llm.cmd"
    if (Test-Path $Llm) {
        Write-Host ("  Server arriba en " + $ApiBase + "  (Ctrl+C para bajar)") -ForegroundColor Green
        & $Llm serve --port $Port
    } else {
        Write-Host "[X] No encontre bin\llm.cmd" -ForegroundColor Red
    }
} else {
    Write-Host "  [--] Cuando quieras:  llm serve --port $Port"
}

Write-Host ""
Write-Host "==================================================" -ForegroundColor DarkCyan
Write-Host "  Listo: abri VS Code, abri Continue (lateral izq)"  -ForegroundColor Cyan
Write-Host "  y chatea con tu modelo local. Todo en tu GPU."      -ForegroundColor Cyan
Write-Host "==================================================" -ForegroundColor DarkCyan
