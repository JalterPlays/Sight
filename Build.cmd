@echo off
setlocal
cd /d "%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo Microsoft .NET Framework 4.8 compiler unavailable.
  exit /b 1
)
set "options=/nologo /codepage:65001 /langversion:5 /platform:anycpu /optimize+ /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:Accessibility.dll /r:System.Xml.dll /r:System.Security.dll /r:System.Net.Http.dll /r:System.Runtime.Serialization.dll /win32icon:assets\Sight.ico /resource:assets\Sight.ico,Sight.ico /resource:assets\sun.png,sun.png /resource:assets\night.png,night.png /resource:assets\updates.xml,updates.xml"
if /i "%~1"=="test" goto verify
"%CSC%" %options% /target:winexe /out:Sight.exe src\*.cs
exit /b %errorlevel%
:verify
"%CSC%" %options% /target:exe /main:Sight.Studio /out:Checks.exe /resource:tests\update-fixture.txt,update-fixture.txt src\*.cs tests\*.cs
if errorlevel 1 exit /b 1
Checks.exe
exit /b %errorlevel%
