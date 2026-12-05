@echo off
chcp 65001 >nul
rem Hongdal app on the USB-connected phone. Dev mode, seed data only. Do not enter real personal data.
rem The phone opens http://localhost:5080 which is tunnelled over USB to this PC (adb reverse).
cd /d "%~dp0"
set ADB=C:\Program Files\Unity\Hub\Editor\6000.5.6f1\Editor\Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe
if not exist "%ADB%" (echo adb not found: %ADB% & pause & exit /b 1)
where dotnet >nul 2>nul || (echo dotnet SDK not found. Install .NET 10 SDK first. & pause & exit /b 1)
"%ADB%" get-state 1>nul 2>nul || (echo Phone not found. Connect USB, turn on USB debugging, unlock the screen. & pause & exit /b 1)
"%ADB%" reverse tcp:5080 tcp:5080 || (echo adb reverse failed. & pause & exit /b 1)
set ASPNETCORE_ENVIRONMENT=Development
set ConnectionStrings__Branch=Data Source=%~dp0Branch.Web\App_Data\phone-trial-v12.db
echo.
echo  Starting Hongdal... the phone browser will open http://localhost:5080 in about 25 seconds.
echo  In Chrome on the phone: menu - "Install app" / "Add to Home screen" to get the Hongdal icon.
echo  Keep this window open and the USB cable connected. Ctrl+C to stop.
echo.
start "" /b cmd /c "timeout /t 25 /nobreak >nul & "%ADB%" shell am start -a android.intent.action.VIEW -d http://localhost:5080 >nul 2>nul"
dotnet run --project Branch.Web --urls http://localhost:5080 > "%~dp0run-phone-usb.log" 2>&1
echo.
echo  Stopped. See run-phone-usb.log if it did not start.
pause
