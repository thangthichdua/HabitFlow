@echo off
rem Bam dup de mo HabitFlow ban web cho dien thoai (cung Wi-Fi voi may tinh).
rem Lan dau: chuot phai -> Run as administrator de mo cong 5225 trong tuong lua.
cd /d "%~dp0"
set PORT=5225
set RULE=HabitFlow Web %PORT%

netsh advfirewall firewall show rule name="%RULE%" >nul 2>&1
if not errorlevel 1 goto server
net session >nul 2>&1
if errorlevel 1 (
    echo Chua mo cong %PORT% trong tuong lua - dien thoai se khong vao duoc.
    echo Hay chuot phai file nay -^> Run as administrator, chi can lam 1 lan.
    echo.
    goto server
)
netsh advfirewall firewall add rule name="%RULE%" dir=in action=allow protocol=TCP localport=%PORT% profile=private >nul
echo Da mo cong %PORT% cho mang Private.

:server
rem Da chay san cho dien thoai thi chi hien dia chi.
netstat -ano | findstr /c:"0.0.0.0:%PORT% " | findstr LISTENING >nul && goto show

curl -s -o nul http://localhost:%PORT% && (
    echo May chu dang chay chi cho may tinh nay. Dong cua so "HabitFlow Web" tren taskbar roi chay lai file nay.
    pause
    exit /b 1
)

echo Dang build HabitFlow Web...
dotnet build src\HabitFlow.Web -nologo -v q
if errorlevel 1 (
    echo.
    echo Build loi - xem thong bao o tren.
    pause
    exit /b 1
)

start "HabitFlow Web (dien thoai) - dong cua so nay de tat may chu" /min dotnet run --project src\HabitFlow.Web --launch-profile http --no-build --urls http://0.0.0.0:%PORT%

echo Dang khoi dong may chu...
for /l %%i in (1,1,60) do (
    curl -s -o nul http://localhost:%PORT% && goto show
    timeout /t 1 /nobreak >nul
)
echo May chu chua chay sau 60 giay - xem cua so "HabitFlow Web" dang thu nho tren taskbar.
pause
exit /b 1

:show
echo.
echo Tren dien thoai (cung Wi-Fi), mo trinh duyet va vao:
powershell -NoProfile -Command "Get-NetIPAddress -AddressFamily IPv4 -InterfaceAlias 'Wi-Fi*','Ethernet*' -ErrorAction SilentlyContinue | Where-Object IPAddress -notlike '169.254.*' | ForEach-Object { '    http://' + $_.IPAddress + ':%PORT%' }"
echo.
echo Neu khong vao duoc: tat Cloudflare WARP, kiem tra Wi-Fi dang de la Private.
pause
