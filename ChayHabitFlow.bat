@echo off
rem Bam dup de bat nhanh HabitFlow: build (neu code doi) roi mo ung dung, khong giu cua so console.
cd /d "%~dp0"

tasklist /fi "imagename eq HabitFlow.GUI.exe" | find /i "HabitFlow.GUI.exe" >nul
if not errorlevel 1 (
    echo HabitFlow dang chay roi. Dong ung dung truoc neu muon chay ban moi.
    pause
    exit /b 0
)

echo Dang build HabitFlow...
dotnet build src\HabitFlow.GUI -nologo -v q
if errorlevel 1 (
    echo.
    echo Build loi - xem thong bao o tren.
    pause
    exit /b 1
)

start "" "src\HabitFlow.GUI\bin\Debug\net10.0-windows\HabitFlow.GUI.exe"
