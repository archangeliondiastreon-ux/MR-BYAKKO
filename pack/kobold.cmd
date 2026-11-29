@echo off
title KoboldCpp - LLMPack
where python >nul 2>nul
if errorlevel 1 (
  echo [X] Falta Python. Instalalo de https://python.org con "Add to PATH"
  pause & exit /b 1
)
python "%~dp0kobold.py" %*
pause
