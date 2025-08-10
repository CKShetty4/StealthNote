@echo off
echo Creating StealthNote Portable Package...

REM Set variables
set RELEASE_DIR=bin\Release\net8.0-windows
set PORTABLE_DIR=StealthNote-Portable
set ZIP_NAME=StealthNote-Portable-v1.0.0.zip

REM Clean up any existing portable directory
if exist "%PORTABLE_DIR%" rmdir /s /q "%PORTABLE_DIR%"

REM Create portable directory structure
mkdir "%PORTABLE_DIR%"
mkdir "%PORTABLE_DIR%\Themes"

REM Copy application files
copy "%RELEASE_DIR%\StealthNote.exe" "%PORTABLE_DIR%\"
copy "%RELEASE_DIR%\StealthNote.dll" "%PORTABLE_DIR%\"
copy "%RELEASE_DIR%\StealthNote.deps.json" "%PORTABLE_DIR%\"
copy "%RELEASE_DIR%\StealthNote.runtimeconfig.json" "%PORTABLE_DIR%\"
copy "%RELEASE_DIR%\Newtonsoft.Json.dll" "%PORTABLE_DIR%\"

REM Copy theme files
copy "Themes\*.xaml" "%PORTABLE_DIR%\Themes\"

REM Create README for portable version
echo Creating portable package README...
(
echo StealthNote Portable - Version 1.0.0
echo =====================================
echo.
echo SYSTEM REQUIREMENTS:
echo - Windows 10 ^(version 2004+^) or Windows 11
echo - Microsoft .NET 8.0 Desktop Runtime
echo   Download from: https://dotnet.microsoft.com/download/dotnet/8.0
echo.
echo USAGE:
echo 1. Extract all files to a folder of your choice
echo 2. Run StealthNote.exe
echo 3. Application data will be stored in %%AppData%%\StealthNote\
echo.
echo FEATURES:
echo - Stealth mode: Invisible to screen sharing and recording
echo - Global hotkeys: Ctrl+Shift+H ^(show/hide^), Ctrl+Shift+F ^(window mode^), Ctrl+Shift+T ^(stealth toggle^)
echo - Auto-save every 5 seconds when not in stealth mode
echo - Dark, Bright, and System theme modes
echo - Three window modes: Compact, Simple, Full-screen
echo.
echo PORTABLE NOTES:
echo - No installation required
echo - Configuration and notes are stored in user's AppData folder
echo - To fully remove, delete the application folder and %%AppData%%\StealthNote\
echo.
echo SUPPORT:
echo - Issues: https://github.com/CKShetty4/StealthNote/issues
echo - Email: dev.ckshetty@gmail.com
echo.
echo Copyright ^(c^) 2025 StealthNote
) > "%PORTABLE_DIR%\README.txt"

REM Create batch file for easy launching
(
echo @echo off
echo title StealthNote
echo echo Starting StealthNote...
echo start "" "StealthNote.exe"
) > "%PORTABLE_DIR%\Launch-StealthNote.bat"

REM Create 7-Zip archive if 7z is available, otherwise use PowerShell
where 7z >nul 2>nul
if %ERRORLEVEL% EQU 0 (
    echo Creating ZIP archive with 7-Zip...
    7z a -tzip "%ZIP_NAME%" "%PORTABLE_DIR%\*"
) else (
    echo Creating ZIP archive with PowerShell...
    powershell -Command "Compress-Archive -Path '%PORTABLE_DIR%\*' -DestinationPath '%ZIP_NAME%' -Force"
)

echo.
echo Portable package created successfully!
echo Location: %ZIP_NAME%
echo Folder: %PORTABLE_DIR%
echo.
pause