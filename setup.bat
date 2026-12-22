@echo off
cd /d "%~dp0"

echo [1/2] Restoring dotnet tools (Husky)...
call dotnet tool restore
if %ERRORLEVEL% NEQ 0 (
    echo [ERROR] dotnet tool restore failed. Check that the .NET SDK is installed.
    pause
    exit /b 1
)

echo [2/2] Installing Husky Git hooks...
call dotnet husky install
if %ERRORLEVEL% NEQ 0 (
    echo [ERROR] Husky installation failed.
    pause
    exit /b 1
)

echo Setup completed. Git hooks are now active.
pause
