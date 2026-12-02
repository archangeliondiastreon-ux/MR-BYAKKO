# =====================================================================
# LLMPACK - UTF8.PS1: la eñe siempre, bien argento y bien al palo.
#
# Deja el UTF-8 clavado en tres pisos:
#   1) Esta consola: codepage 65001 y encodings de PowerShell en UTF-8.
#   2) Python: PYTHONUTF8=1 y PYTHONIOENCODING=utf-8 (a nivel usuario,
#      persistente con setx).
#   3) Sistema: "Beta: Use Unicode UTF-8 for worldwide language support"
#      queda sugerido; el script avisa como activarlo si no esta.
# Todo lo que hace queda guardado en la memoria del pack (mem/utf8.txt).
#
# Uso:
#   powershell -ExecutionPolicy Bypass -File pack\utf8.ps1        (sesion)
#   powershell -ExecutionPolicy Bypass -File pack\utf8.ps1 -Fijo  (persistente)
# =====================================================================
param(
    [switch]$Fijo
)

$ErrorActionPreference = "Continue"
$raiz = Split-Path -Parent $PSScriptRoot
$mem = Join-Path $raiz "mem"
if (-not (Test-Path $mem)) { New-Item -ItemType Directory -Path $mem | Out-Null }
$diario = Join-Path $mem "utf8.txt"

function Anotar([string]$linea) {
    $sello = (Get-Date).ToString("yyyy-MM-dd HH:mm:ss")
    Add-Content -Path $diario -Value "[$sello] $linea" -Encoding UTF8
    Write-Host $linea
}

Write-Host "========================================================"
Write-Host "  LLMPACK - LA ENIE: UTF-8 bien argento y bien al palo"
Write-Host "========================================================"

# --- Piso 1: esta consola -------------------------------------------
chcp 65001 | Out-Null
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
[Console]::InputEncoding  = [System.Text.Encoding]::UTF8
$OutputEncoding = [System.Text.Encoding]::UTF8
Anotar "Consola: codepage 65001 + encodings UTF-8 (sesion actual)."

# --- Piso 2: Python (persistente si -Fijo) ---------------------------
if ($Fijo) {
    setx PYTHONUTF8 "1" | Out-Null
    setx PYTHONIOENCODING "utf-8" | Out-Null
    Anotar "Python: PYTHONUTF8=1 y PYTHONIOENCODING=utf-8 fijados a nivel usuario (setx)."
} else {
    $env:PYTHONUTF8 = "1"
    $env:PYTHONIOENCODING = "utf-8"
    Anotar "Python: PYTHONUTF8=1 y PYTHONIOENCODING=utf-8 en esta sesion (usa -Fijo para dejarlo fijo)."
}

# --- Piso 3: sistema (sugerido, nunca toca el registro sin permiso) --
if ($Fijo) {
    Anotar "Sistema: para UTF-8 global, activa en Panel de control > Region >"
    Anotar "  Administrativo > Cambiar configuracion regional > marcar"
    Anotar "  'Beta: Use Unicode UTF-8 for worldwide language support'."
    Anotar "  (El pack no toca el registro por vos: esa decision es tuya.)"
}

# --- Prueba de fuego de la eñe ---------------------------------------
$prueba = "Mision del WARDEN: cunia, ano, pina y engano - la enie viva"
Write-Host ""
Write-Host "Prueba: $prueba"
if ($prueba -match "ni") { Write-Host "(Nota: esta linea muestra la enie tal como la escribe esta consola.)" }
Anotar "Prueba de eñe registrada."
Write-Host ""
Write-Host "Memoria del pack actualizada: $diario"
