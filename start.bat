@echo off
setlocal EnableExtensions
chcp 65001 >nul
title SneakerLab - запуск сайта
cd /d "%~dp0"

set "SITE_PORT=5171"
set "SITE_URL=http://localhost:%SITE_PORT%"
set "DOTNET_URL=https://dotnet.microsoft.com/download/dotnet/10.0"
set "PG_URL=https://www.postgresql.org/download/windows/"
set "MODE=%~1"

echo ============================================================
echo    SneakerLab - локальный запуск
echo ============================================================
echo.

rem ================= .NET SDK 10 =================
set "DOTNET_FOUND="
where dotnet >nul 2>&1
if not errorlevel 1 set "DOTNET_FOUND=1"

if not defined DOTNET_FOUND if exist "%ProgramFiles%\dotnet\dotnet.exe" (
    set "PATH=%ProgramFiles%\dotnet;%PATH%"
    set "DOTNET_FOUND=1"
)

if not defined DOTNET_FOUND if exist "%LOCALAPPDATA%\Microsoft\dotnet\dotnet.exe" (
    set "PATH=%LOCALAPPDATA%\Microsoft\dotnet;%PATH%"
    set "DOTNET_FOUND=1"
)

if not defined DOTNET_FOUND goto :no_dotnet

dotnet --list-sdks 2>nul | findstr /B "10." >nul
if errorlevel 1 goto :no_dotnet

for /f "tokens=1 delims= " %%v in ('dotnet --version 2^>nul') do set "DOTNET_VER=%%v"
echo [OK] .NET SDK %DOTNET_VER%
goto :check_pg

:no_dotnet
echo [НЕТ] .NET SDK 10 не найден.
echo.
echo Открываю страницу загрузки .NET 10:
echo    %DOTNET_URL%
start "" "%DOTNET_URL%"
echo.
echo Что делать:
echo    1. Скачайте SDK 10.0 для Windows x64.
echo    2. Установите с настройками по умолчанию.
echo    3. Запустите этот файл снова.
echo.
pause
exit /b 1

rem ================= PostgreSQL =================
:check_pg
set "PG_RUNNING="
set "PG_INSTALLED="

if exist "%ProgramFiles%\PostgreSQL" set "PG_INSTALLED=1"

where pg_isready >nul 2>&1
if not errorlevel 1 (
    pg_isready -h localhost -p 5432 >nul 2>&1
    if not errorlevel 1 set "PG_RUNNING=1"
)

if not defined PG_RUNNING if defined PG_INSTALLED (
    for /d %%D in ("%ProgramFiles%\PostgreSQL\*") do (
        if exist "%%~fD\bin\pg_isready.exe" (
            "%%~fD\bin\pg_isready.exe" -h localhost -p 5432 >nul 2>&1
            if not errorlevel 1 set "PG_RUNNING=1"
        )
    )
)

if not defined PG_RUNNING (
    netstat -an | findstr ":5432" | findstr "LISTENING" >nul 2>&1
    if not errorlevel 1 set "PG_RUNNING=1"
)

if defined PG_RUNNING goto :pg_ok

if defined PG_INSTALLED (
    echo [!] PostgreSQL установлен, но сервер не отвечает на localhost:5432.
    echo     Запустите службу postgresql-x64-17 через services.msc
    echo     или перезагрузите компьютер.
    echo     Сайт пока запустится на встроенной SQLite.
    timeout /t 6 /nobreak >nul
    goto :run
)

echo [!] PostgreSQL не найден.
echo     Открываю страницу загрузки PostgreSQL:
echo     %PG_URL%
start "" "%PG_URL%"
echo.
echo     Сайт запустится на встроенной SQLite - для проверки этого достаточно.
echo     Для работы с PostgreSQL установите его и запустите файл снова.
timeout /t 10 /nobreak >nul
goto :run

:pg_ok
echo [OK] PostgreSQL отвечает на localhost:5432
echo      Подключение: postgres / postgres, база sneakerstore
echo      Если пароль другой, поправьте SneakerStore\appsettings.json
goto :run

rem ================= запуск сайта =================
:run
echo.
netstat -an | findstr ":%SITE_PORT%" | findstr "LISTENING" >nul 2>&1
if not errorlevel 1 (
    echo [i] Порт %SITE_PORT% уже занят - возможно, сайт уже открыт.
    start "" "%SITE_URL%"
    goto :done
)

if /i "%MODE%"=="/check" (
    echo.
    echo Проверка пройдена. Для запуска откройте start.bat двойным щелчком.
    goto :done
)

echo Запускаю сервер в отдельном окне...
start "SneakerLab - сервер" cmd /k dotnet run --project "SneakerStore\SneakerStore.csproj" --urls "%SITE_URL%"

echo Ожидаю ответа сайта - первый запуск может занять до минуты...
powershell -NoProfile -ExecutionPolicy Bypass -Command "for($i=0;$i -lt 90;$i++){ try{ $r=Invoke-WebRequest -UseBasicParsing -Uri '%SITE_URL%' -TimeoutSec 2; if($r.StatusCode -eq 200){ exit 0 } } catch {}; Start-Sleep -Seconds 1 }; exit 1"

if errorlevel 1 (
    echo.
    echo [!] Сайт не ответил за 90 секунд.
    echo     Проверьте сообщения в окне SneakerLab - сервер.
    goto :done
)

echo.
echo [OK] Сайт запущен: %SITE_URL%
if /i not "%MODE%"=="/nobrowser" (
    start "" "%SITE_URL%"
)

echo.
echo Демо-вход без пароля: admin, manager, ivan, anna, sergey
echo Остановить сайт: закройте окно SneakerLab - сервер.
goto :done

:done
echo.
if /i "%MODE%"=="/check" exit /b 0
pause
exit /b 0
