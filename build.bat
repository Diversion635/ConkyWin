@echo off
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
if not exist "%CSC%" goto nocsc
"%CSC%" /nologo /target:winexe /platform:x86 /optimize+ /out:conkywin.exe /r:System.Drawing.dll /r:System.Xml.dll conkywin.cs
if errorlevel 1 goto fail
echo.
echo OK: conkywin.exe created
goto end
:nocsc
echo csc.exe not found. Install .NET Framework 4.x (for Win7 SP1 up to 4.8).
goto end
:fail
echo.
echo BUILD FAILED. Send the text above to the developer.
:end
pause
