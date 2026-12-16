@echo off
cd /d "%~dp0"
set F=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
"%F%\csc.exe" /nologo /codepage:65001 /optimize+ /target:winexe /out:NovaTaskbar.exe /r:"%F%\WPF\UIAutomationClient.dll" /r:"%F%\WPF\UIAutomationTypes.dll" /r:"%F%\WPF\WindowsBase.dll" NovaTaskbar.cs
if errorlevel 1 (echo Fehler beim Bauen. & exit /b 1)
echo Fertig: NovaTaskbar.exe
