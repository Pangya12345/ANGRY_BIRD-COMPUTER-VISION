@echo off
rem Packs the tracker into tracker\app, so the finished game needs neither Python nor the internet.
rem Run this after changing tracker.py, then build the game. Needs the internet itself.
setlocal
cd /d "%~dp0"
call "%~dp0start_tracker.bat" --setup || exit /b 1
if not exist .pack\Scripts\python.exe .venv\Scripts\python -m venv .pack || exit /b 1
.pack\Scripts\python -m pip install --disable-pip-version-check -q -r requirements.txt pyinstaller==6.22.3 || goto failed
.pack\Scripts\python -m PyInstaller --noconfirm --clean --onedir --console --name tracker --collect-all mediapipe --exclude-module tkinter --workpath .pack\work --specpath .pack --distpath .pack\dist tracker.py || goto failed
if exist app rmdir /s /q app
move .pack\dist\tracker app >nul || goto failed
echo Packed. Build the game in Unity now.
exit /b 0

:failed
echo Packing failed. The old tracker\app was left as it was.
exit /b 1
