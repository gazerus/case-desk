@echo off
setlocal
title Install Case Desk
cd /d "%~dp0"
set "APP=%LOCALAPPDATA%\Programs\Case Desk"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"

if not exist "source\App.cs" (
  echo Please right-click the zip file, choose "Extract All", then run Install from the extracted folder.
  goto fail
)
if not exist "%CSC%" (
  echo This PC is missing the .NET Framework 4.8 that normally comes with Windows.
  goto fail
)

echo Installing Case Desk...
if exist "%APP%\CaseDesk.exe" (
  start "" /wait "%APP%\CaseDesk.exe" /quit
  if errorlevel 1 (
    echo Case Desk is still running. Right-click its icon near the clock, choose Exit, then run this again.
    goto fail
  )
  ping -n 3 127.0.0.1 >nul
)
if not exist "%APP%" mkdir "%APP%"
if not exist "%APP%" (
  echo Could not create the folder "%APP%".
  goto fail
)

"%CSC%" /nologo /target:winexe /optimize+ /out:"%APP%\CaseDesk.new" /win32icon:source\casedesk.ico /resource:source\page.html,page.html /resource:source\redactor.html,redactor.html /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Security.dll /r:System.Web.Extensions.dll source\App.cs source\Core.cs source\Mail.cs source\Diary.cs source\Updater.cs source\Files.cs source\Vibe.cs source\Backup.cs
if errorlevel 1 (
  echo The app could not be built. Any earlier version is still in place.
  goto fail
)
move /y "%APP%\CaseDesk.new" "%APP%\CaseDesk.exe" >nul
if errorlevel 1 (
  echo Windows would not let the app be put in place.
  goto fail
)

powershell -NoProfile -Command "$ErrorActionPreference='Stop'; $exe=Join-Path $env:LOCALAPPDATA 'Programs\Case Desk\CaseDesk.exe'; $w=New-Object -ComObject WScript.Shell; foreach($d in [Environment]::GetFolderPath('Desktop'),[Environment]::GetFolderPath('Programs')){$s=$w.CreateShortcut((Join-Path $d 'Case Desk.lnk')); $s.TargetPath=$exe; $s.Save()}"
if errorlevel 1 echo Note: the desktop shortcut could not be made. The app is at "%APP%\CaseDesk.exe".
reg add "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v "Case Desk" /t REG_SZ /d "\"%APP%\CaseDesk.exe\" /tray" /f >nul
if errorlevel 1 echo Note: Case Desk will not start by itself with Windows. You can turn that on from its icon near the clock.

start "" "%APP%\CaseDesk.exe"
echo.
echo Done. Case Desk is opening now, and there is a shortcut on the desktop.
echo.
pause
exit /b 0

:fail
echo.
echo Case Desk was NOT installed.
echo.
pause
exit /b 1
