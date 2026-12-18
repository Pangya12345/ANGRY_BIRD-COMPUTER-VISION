@echo off
rem Sets everything up on the first run, then starts the webcam tracker.
rem The game starts the tracker by itself; "--setup" only prepares it.
setlocal
cd /d "%~dp0"
if not exist .venv\Scripts\python.exe (
    echo First run: setting up, this takes a few minutes...
    where py >nul 2>nul && py -3 -m venv .venv
)
if not exist .venv\Scripts\python.exe python -m venv .venv
if not exist .venv\Scripts\python.exe (
    echo.
    echo Python was not found. Install 64-bit Python 3.10 or newer from python.org, then run this again.
    pause
    exit /b 1
)
fc /b requirements.txt .venv\installed.txt >nul 2>nul
if errorlevel 1 (
    .venv\Scripts\python -m pip install --disable-pip-version-check -r requirements.txt
    if errorlevel 1 (
        echo.
        echo The download failed. Check the internet connection, then run this again.
        pause
        exit /b 1
    )
    copy /y requirements.txt .venv\installed.txt >nul
)
if "%~1"=="--setup" (
    echo Ready. You can go back to the game.
    exit /b 0
)
.venv\Scripts\python tracker.py %*
if errorlevel 1 pause
