@echo off
setlocal EnableDelayedExpansion
echo ============================================
echo   LLM PACK - instalador (Mistral local)
echo ============================================
where python >nul 2>nul
if errorlevel 1 (
  echo [X] Falta Python 3.10+. Instalalo de https://python.org
  pause & exit /b 1
)
set "DEST=%LOCALAPPDATA%\LLMPack"
if not exist "%DEST%\bin" mkdir "%DEST%\bin" 2>nul
copy /Y "%~dp0bin\llm" "%DEST%\bin\llm" >nul
copy /Y "%~dp0bin\llm.cmd" "%DEST%\bin\llm.cmd" >nul
if errorlevel 1 ( echo [X] No pude copiar los binarios & pause & exit /b 1 )
echo [OK] Binarios en %DEST%\bin
echo.
echo Agrega esto al PATH si no lo hago yo:
echo   %DEST%\bin
setx PATH "%PATH%;%DEST%\bin" >nul 2>nul && echo [OK] PATH actualizado (reabri el cmd para que aplique)
echo.
echo Proba:  llm presets
echo         llm pull mixtral
echo         llm chat mixtral --mem --ngl 999 --cpu-moe -c 2048
echo         llm boss   (gerente que atiende todas las llamadas)
pause
