@echo off
rem Day TAT CA thay doi len GitHub: add + commit + pull + push (chay tren Windows, co Git LFS).
cd /d "%~dp0"
set "MSG=%*"
if "%MSG%"=="" set "MSG=Cap nhat %date% %time:~0,5%"
echo [1/4] Gom tat ca thay doi (bo qua file tam SQLite cua Backend)...
git add -A -- . ":(exclude)Backend/*.db-shm" ":(exclude)Backend/*.db-wal"
echo [2/4] Commit: %MSG%
git diff --cached --quiet && echo   (khong co gi moi de commit) || git commit -m "%MSG%"
echo [3/4] Lay ban moi tu GitHub...
git pull --no-edit
if errorlevel 1 ( echo. & echo PULL LOI - chup man hinh gui Claude. & pause & exit /b 1 )
echo [4/4] Day len GitHub...
git push
if errorlevel 1 ( echo. & echo PUSH LOI - chup man hinh gui Claude. & pause & exit /b 1 )
echo.
echo XONG. Tat ca da len GitHub.
git log -3 --oneline
pause
