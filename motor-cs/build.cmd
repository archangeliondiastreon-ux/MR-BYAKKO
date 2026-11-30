@echo off
title Engine - build
setlocal
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
if not exist "%CSC%" (
  echo [X] No encontre csc.exe (.NET Framework 4.x viene en Windows de fabrica^)
  pause & exit /b 1
)
"%CSC%" /nologo /out:Engine.exe Engine.cs
if errorlevel 1 ( echo [X] fallo la compilacion & pause & exit /b 1 )
echo OK: Engine.exe compilado. Ahora: engine.cmd
pause
