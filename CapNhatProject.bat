@echo off
chcp 65001 >nul
rem Cap nhat project tu GitHub bang 1 lan bam dup (khong can tat Unity).
rem Tu bo cac thay doi font TextMeshPro do Unity tu ghi tren may nay (nguyen nhan loi font sau khi pull).
cd /d "%~dp0"
echo [1/3] Bo thay doi font TextMeshPro tu sinh tren may nay...
git checkout -- "Assets/TextMesh Pro/Resources/Fonts & Materials" 2>nul
echo [2/3] Lay ban moi nhat tu GitHub...
git pull --no-edit
if errorlevel 1 (
  echo.
  echo Pull chua thanh cong - xem thong bao o tren ^(thuong do file dang sua chua commit^).
  pause
  exit /b 1
)
echo [3/3] Tai du lieu lon (Git LFS)...
git lfs pull
echo.
echo Xong. Quay lai Unity: Unity tu nap lai cac file vua cap nhat.
pause
