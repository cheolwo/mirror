@echo off
chcp 65001 >nul
rem Hongdal app - try on your phone (same Wi-Fi). Dev mode, seed data only. Do not enter real personal data.
cd /d "%~dp0"
where dotnet >nul 2>nul || (echo dotnet SDK not found. Install .NET 10 SDK first. & pause & exit /b 1)
set ASPNETCORE_ENVIRONMENT=Development
set ConnectionStrings__Branch=Data Source=%~dp0Branch.Web\App_Data\phone-trial-v12.db
echo.
echo  Open one of these on your phone (same Wi-Fi):
powershell -NoProfile -Command "Get-NetIPAddress -AddressFamily IPv4 | Where-Object { $_.IPAddress -notlike '127.*' -and $_.IPAddress -notlike '169.254.*' } | ForEach-Object { '   http://' + $_.IPAddress + ':5080' }"
echo.
echo  If Windows asks about the firewall, allow "Private networks". Press Ctrl+C here to stop.
echo.
dotnet run --project Branch.Web --urls http://0.0.0.0:5080
pause
