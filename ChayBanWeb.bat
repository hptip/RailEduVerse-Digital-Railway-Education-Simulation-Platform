@echo off
chcp 65001 >nul
rem Chay ban Web vua build (thu muc Vuild): bat backend Flask (cong 5000) + may chu web (cong 8080) roi mo trinh duyet.
cd /d "%~dp0"
if not exist "Vuild\index.html" ( echo Khong thay ban build trong thu muc Vuild. & pause & exit /b 1 )
echo [1/3] Bat backend (cua so rieng)...
start "UTT Backend" cmd /k "cd /d %~dp0Backend && call venv\Scripts\activate && python server.py"
timeout /t 3 /nobreak >nul
echo [2/3] Bat may chu ban Web tai http://localhost:8080 (cua so rieng)...
start "UTT Web" cmd /k "cd /d %~dp0Vuild && python serve_web.py"
timeout /t 3 /nobreak >nul
echo [3/3] Mo trinh duyet...
start "" http://localhost:8080
echo.
echo Xong. Lan dau tai ban Web hoi lau (du lieu ~675 MB). Tat 2 cua so "UTT Backend" va "UTT Web" khi dung xong.
timeout /t 8 >nul
