@echo off
setlocal
cd /d "%~dp0" || exit /b 1

if not exist "frontend\node_modules\.bin\vite.cmd" (
    call npm.cmd --prefix frontend ci || goto failed
)

docker compose -f deploy/docker-compose.yml up -d --build || goto failed

cd frontend || goto failed
call npm.cmd run dev -- --open --port 5173 --strictPort
if errorlevel 1 goto failed
exit /b 0

:failed
echo Startup failed. Check the error above and make sure Docker Desktop is running.
pause
exit /b 1
