@echo off
REM Double-click to make a dated backup zip in ..\Backups
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Backup-Project.ps1" %*
pause
