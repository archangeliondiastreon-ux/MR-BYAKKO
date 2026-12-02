@echo off
REM Compila el LAUNCHER con el csc.exe de fabrica (C# 5 estricto, cero dependencias).
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
"%CSC%" /nologo /target:winexe /out:Launcher.exe /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll Launcher.cs
if errorlevel 1 (echo FALLO de compilacion & exit /b 1)
echo Launcher.exe listo.
