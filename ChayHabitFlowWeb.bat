@echo off
rem Bam dup de mo HabitFlow ban web: bat may chu (neu chua chay) roi mo trinh duyet.
cd /d "%~dp0"
set URL=http://localhost:5225

curl -s -o nul %URL% && goto open

echo Dang build HabitFlow Web...
dotnet build src\HabitFlow.Web -nologo -v q
if errorlevel 1 (
    echo.
    echo Build loi - xem thong bao o tren.
    pause
    exit /b 1
)

start "HabitFlow Web - dong cua so nay de tat may chu" /min dotnet run --project src\HabitFlow.Web --launch-profile http --no-build

echo Dang khoi dong may chu...
for /l %%i in (1,1,60) do (
    curl -s -o nul %URL% && goto open
    timeout /t 1 /nobreak >nul
)
echo May chu chua chay sau 60 giay - xem cua so "HabitFlow Web" dang thu nho tren taskbar.
pause
exit /b 1

:open
start "" %URL%
