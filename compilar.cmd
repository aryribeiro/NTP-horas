@echo off
rem Compila com o compilador que ja vem no Windows. Nao precisa instalar nada.
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
"%CSC%" /nologo /codepage:65001 /warnaserror+ /out:testes\Testes.exe src\Regras.cs testes\Testes.cs || exit /b 1
testes\Testes.exe || exit /b 1
"%CSC%" /nologo /codepage:65001 /warnaserror+ /optimize+ /platform:x64 /win32manifest:src\app.manifest /win32icon:src\relogio.ico /r:System.ServiceProcess.dll /out:NTP-Horas.exe src\Regras.cs src\Relogio.cs src\Programa.cs || exit /b 1
echo Pronto: NTP-Horas.exe
