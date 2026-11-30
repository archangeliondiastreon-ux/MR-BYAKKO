@echo off
title Juego - build
setlocal
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
if not exist "%CSC%" (
  echo [X] No encontre csc.exe (.NET Framework 4.x viene en Windows de fabrica^)
  pause & exit /b 1
)
"%CSC%" /nologo /out:Juego.exe /r:System.Security.dll Juego.cs
if errorlevel 1 ( echo [X] fallo la compilacion & pause & exit /b 1 )
echo OK: Juego.exe compilado. Ahora: juego.cmd
pause
