@echo off
setlocal EnableDelayedExpansion

:: ============================================================
::  Unity Dedicated Server - Build and Run
:: ============================================================

:: ---------- CONFIGURATION (edit these) ----------------------
set UNITY_EXE="D:\Unity Editors\2022.3.8f1\Editor\Unity.exe"
set PROJECT_PATH=%~dp0
set BUILD_OUTPUT=%~dp0Server
set EXECUTABLE_NAME=DedicatedServer
set BUILD_METHOD=BuildScript.BuildDedicatedServer
set LOG_DIR=%~dp0Server\Logs

:: Server runtime settings
set GAMEMODE=0 :: 0 -> Normal, 1 -> Training
:: ------------------------------------------------------------

:: Parse command-line arguments
set ACTION=both
set SKIP_CONFIRM=0

:parse_args
if "%~1"=="" goto args_done
if /i "%~1"=="build"      set ACTION=build   & shift & goto parse_args
if /i "%~1"=="run"        set ACTION=run     & shift & goto parse_args
if /i "%~1"=="both"       set ACTION=both    & shift & goto parse_args
if /i "%~1"=="-gameMode"  set GAMEMODE=%~2  & shift & shift & goto parse_args
if /i "%~1"=="-y"         set SKIP_CONFIRM=1  & shift & goto parse_args
shift
goto parse_args
:args_done

:: ============================================================
call :print_header
call :validate_config

if /i "%ACTION%"=="build" goto do_build
if /i "%ACTION%"=="run"   goto do_run
if /i "%ACTION%"=="both"  goto do_build

goto end

:: ============================================================
:do_build
echo.
echo [BUILD] Starting Unity dedicated server build...
echo [BUILD] Project : %PROJECT_PATH%
echo [BUILD] Output  : %BUILD_OUTPUT%
echo [BUILD] Method  : %BUILD_METHOD%
echo.

if not exist "%LOG_DIR%" mkdir "%LOG_DIR%"
set BUILD_LOG=%LOG_DIR%\build_%DATE:~-4,4%%DATE:~-10,2%%DATE:~-7,2%_%TIME:~0,2%%TIME:~3,2%%TIME:~6,2%.log
set BUILD_LOG=%BUILD_LOG: =0%

echo [BUILD] Log file: %BUILD_LOG%
echo.

%UNITY_EXE% ^
    -batchmode ^
    -quit ^
    -projectPath "%PROJECT_PATH%" ^
    -buildTarget Win64 ^
    -standaloneBuildSubtarget Server ^
    -serverBuildOutput "%BUILD_OUTPUT%" ^
    -logFile "%BUILD_LOG%"

set BUILD_EXIT=%ERRORLEVEL%

if %BUILD_EXIT% NEQ 0 (
    echo.
    echo [ERROR] Build FAILED with exit code %BUILD_EXIT%
    echo [ERROR] Check log: %BUILD_LOG%
    echo.
    if %SKIP_CONFIRM%==0 pause
    exit /b %BUILD_EXIT%
)

echo.
echo [BUILD] Build SUCCEEDED!
echo.

if /i "%ACTION%"=="both" goto do_run
goto end

:: ============================================================
:do_run
set SERVER_EXE=%BUILD_OUTPUT%\%EXECUTABLE_NAME%.exe

if not exist "%SERVER_EXE%" (
    echo [ERROR] Server executable not found: %SERVER_EXE%
    echo [ERROR] Run with 'build' or 'both' first.
    echo.
    if %SKIP_CONFIRM%==0 pause
    exit /b 1
)

if not exist "%LOG_DIR%" mkdir "%LOG_DIR%"
set RUN_LOG=%LOG_DIR%\server_%DATE:~-4,4%%DATE:~-10,2%%DATE:~-7,2%_%TIME:~0,2%%TIME:~3,2%%TIME:~6,2%.log
set RUN_LOG=%RUN_LOG: =0%

echo [RUN] Starting dedicated server...
echo [RUN] Executable : %SERVER_EXE%
echo [RUN] Port       : 7777
echo [RUN] Gamemode   : %GAMEMODE%
echo [RUN] Log file   : %RUN_LOG%
echo.
echo [RUN] Press Ctrl+C to stop the server.
echo.

"%SERVER_EXE%" ^
    -batchmode ^
    -nographics ^
    -gameMode %GAMEMODE% ^
    -logFile "%RUN_LOG%"

set RUN_EXIT=%ERRORLEVEL%
echo.
echo [RUN] Server stopped with exit code %RUN_EXIT%
goto end

:: ============================================================
:validate_config
if not exist %UNITY_EXE% (
    echo [ERROR] Unity executable not found: %UNITY_EXE%
    echo [ERROR] Update UNITY_EXE at the top of this script.
    echo.
    if %SKIP_CONFIRM%==0 pause
    exit /b 1
)
goto :eof

:: ============================================================
:print_header
echo.
echo  =====================================================
echo    Unity Dedicated Server - Build ^& Run
echo  =====================================================
echo    Usage:
echo      build_and_run_server.bat [action] [options]
echo.
echo    Actions:
echo      build   - Build only
echo      run     - Run existing build
echo      both    - Build then run (default)
echo.
echo    Options:
echo      -gameMode ^<number^>  Starting gameMode      (default: 0)
echo      -y                  Skip confirmations
echo.
echo    Examples:
echo      build_and_run_server.bat
echo      build_and_run_server.bat build
echo      build_and_run_server.bat both -gameMode 1 -y
echo  =====================================================
echo.
goto :eof

:: ============================================================
:end
echo.
if %SKIP_CONFIRM%==0 pause
endlocal