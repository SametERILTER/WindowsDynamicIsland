@echo off
setlocal

set "RELEASE_EXE=%~dp0bin\Release\net8.0-windows10.0.19041.0\windowsDynamicIsland.exe"
set "DEBUG_EXE=%~dp0bin\Debug\net8.0-windows10.0.19041.0\windowsDynamicIsland.exe"

if exist "%RELEASE_EXE%" (
    start "" "%RELEASE_EXE%"
    exit /b 0
)

if exist "%DEBUG_EXE%" (
    start "" "%DEBUG_EXE%"
    exit /b 0
)

echo Building Windows Dynamic Island...
dotnet build "%~dp0windowsDynamicIsland.csproj"
if exist "%DEBUG_EXE%" (
    start "" "%DEBUG_EXE%"
)
exit /b 0
