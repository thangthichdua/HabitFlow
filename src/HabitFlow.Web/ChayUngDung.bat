@echo off
rem Bam dup de chay HabitFlow tu goi da dong goi: bat may chu roi mo trinh duyet. Khong can cai .NET.
cd /d "%~dp0"
set URL=http://localhost:5225

curl -s -o nul %URL% && goto open

start "HabitFlow Web - dong cua so nay de tat may chu" /min HabitFlow.Web.exe --urls %URL%
echo Dang khoi dong HabitFlow...
for /l %%i in (1,1,30) do (
    curl -s -o nul %URL% && goto open
    ping -n 2 127.0.0.1 >nul
)
echo May chu chua chay sau 30 giay - xem cua so "HabitFlow Web" tren taskbar.
pause
exit /b 1

:open
start "" %URL%
