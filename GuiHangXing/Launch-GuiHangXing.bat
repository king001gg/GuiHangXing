@echo off
setlocal
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Launch-GuiHangXing.ps1" -Wait
endlocal
