@echo off
setlocal
for %%I in ("%~dp0..\..") do set "UTTVR_ROOT=%%~fI"
set "UTTVR_CHROME=%ProgramFiles%\Google\Chrome\Application\chrome.exe"
if not exist "%UTTVR_CHROME%" (
  echo Google Chrome was not found under Program Files.
  pause
  exit /b 1
)
start "" "%UTTVR_CHROME%" "--user-data-dir=%UTTVR_ROOT%\Temp\InfrastructureProduction\Chrome-BimVietnameseExcel" "http://127.0.0.1:8800/?offline=1&bimUnified=preview"
