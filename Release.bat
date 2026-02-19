@echo off
setlocal enabledelayedexpansion

:: ============================================================
:: CONFIGURATION - Edit these to match your setup
:: ============================================================
set UNITY_PATH="D:\Unity Editors\2022.3.8f1\Editor\Unity.exe"
set PROJECT_PATH=%~dp0
set BUILD_FOLDER=%~dp0Build
set VERSION_FILE=%~dp0Version.json
set TEST_BUILD_ROOT=%~dp0Test Builds
:: ============================================================

echo ========================================
echo  DungeonKeeper Build Script
echo ========================================
echo.

:: --- Step 1: Read Version.json ---
echo [1/6] Reading Version.json...
if not exist "%VERSION_FILE%" (
    echo ERROR: Version.json not found at %VERSION_FILE%
    pause & exit /b 1
)

:: Parse the version value from JSON using PowerShell
for /f "delims=" %%V in ('powershell -NoProfile -Command "(Get-Content '%VERSION_FILE%' | ConvertFrom-Json).version"') do (
    set VERSION=%%V
)

if "!VERSION!"=="" (
    echo ERROR: Could not read version from Version.json.
    echo Make sure it has a "version" field, e.g.: { "version": "1.0.0" }
    pause & exit /b 1
)
echo Version found: !VERSION!
echo.

:: --- Step 2: Build Unity Project ---
echo [2/6] Building Unity project...
if not exist "%BUILD_FOLDER%" mkdir "%BUILD_FOLDER%"

set BUILD_OUTPUT=%BUILD_FOLDER%
set LOG_FILE=%~dp0build_log.txt

if exist "%LOG_FILE%" del "%LOG_FILE%"

:: Open a separate window that tails the log in real time
start "Unity Build Log" powershell -NoProfile -Command "& {Start-Sleep -Milliseconds 500; Get-Content '%LOG_FILE%' -Wait}"

%UNITY_PATH% ^
    -batchmode ^
    -quit ^
    -projectPath "%PROJECT_PATH%" ^
    -buildWindowsPlayer "%BUILD_OUTPUT%\DungeonKeeper.exe" ^
    -logFile "%LOG_FILE%""

if %ERRORLEVEL% neq 0 (
    echo ERROR: Unity build failed. Check build_log.txt for details.
    pause & exit /b 1
)
echo Build complete.
echo.

:: --- Step 3: Zip the Build ---
echo [3/6] Zipping build...
set ZIP_NAME=DungeonKeeper-v!VERSION!.zip
set ZIP_TEMP=%TEMP%\!ZIP_NAME!

powershell -NoProfile -Command "Compress-Archive -Path '%BUILD_OUTPUT%\*' -DestinationPath '%ZIP_TEMP%' -Force"

if %ERRORLEVEL% neq 0 (
    echo ERROR: Failed to create zip archive.
    pause & exit /b 1
)
echo Zip created: !ZIP_TEMP!
echo.

:: --- Step 4: Create target directory if needed ---
echo [4/6] Creating target directory...
set TARGET_DIR=!TEST_BUILD_ROOT!\!VERSION!

if not exist "!TARGET_DIR!" (
    mkdir "!TARGET_DIR!"
    echo Created: !TARGET_DIR!
) else (
    echo Directory already exists: !TARGET_DIR!
)
echo.

:: --- Step 5: Move zip to target directory ---
echo [5/6] Moving zip to target directory...
move /Y "!ZIP_TEMP!" "!TARGET_DIR!\!ZIP_NAME!" >nul

if %ERRORLEVEL% neq 0 (
    echo ERROR: Failed to move zip file.
    pause & exit /b 1
)
echo Moved successfully.
echo.

:: --- Step 6: Rename (already named correctly in step 3) ---
echo [6/6] Verifying final file name...
if exist "!TARGET_DIR!\!ZIP_NAME!" (
    echo Final build ready: !TARGET_DIR!\!ZIP_NAME!
) else (
    echo ERROR: Final file not found. Something went wrong.
    pause & exit /b 1
)

echo.
echo ========================================
echo  Build complete. v!VERSION!
echo  Output: !TARGET_DIR!\!ZIP_NAME!
echo ========================================
pause
endlocal