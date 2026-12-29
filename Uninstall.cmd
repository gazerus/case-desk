@echo off
setlocal
title Remove Case Desk
set "APP=%LOCALAPPDATA%\Programs\Case Desk"
if exist "%APP%\CaseDesk.exe" start "" /wait "%APP%\CaseDesk.exe" /quit
if errorlevel 1 (
  echo Case Desk is still running. Right-click its icon near the clock, choose Exit, then run this again.
  pause
  exit /b 1
)
reg delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v "Case Desk" /f >nul 2>&1
powershell -NoProfile -Command "foreach($d in [Environment]::GetFolderPath('Desktop'),[Environment]::GetFolderPath('Programs')){Remove-Item (Join-Path $d 'Case Desk.lnk') -ErrorAction SilentlyContinue}"
del /q "%APP%\CaseDesk.exe" "%APP%\CaseDesk.old" 2>nul
rmdir "%APP%" 2>nul
echo Case Desk has been removed. Your cases were kept in "%LOCALAPPDATA%\Case Desk\data".
pause
