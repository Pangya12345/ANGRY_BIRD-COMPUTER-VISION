@echo off
rem Builds the web version on this computer and puts it online. Close the project in Unity first.
rem Needs Unity with "Web Build Support" (Unity Hub > Installs > Add modules). Set UNITY_EXE to use another copy.
setlocal
cd /d "%~dp0"
for /f "tokens=2" %%v in ('findstr /b /c:"m_EditorVersion:" ProjectSettings\ProjectVersion.txt') do set "VERSION=%%v"
if not defined UNITY_EXE set "UNITY_EXE=%ProgramFiles%\Unity\Hub\Editor\%VERSION%\Editor\Unity.exe"
if not exist "%UNITY_EXE%" (echo Unity %VERSION% was not found. & goto :failed)
for /f "delims=" %%u in ('git remote get-url origin') do set "REPO=%%u"
if not defined REPO (echo This folder is not connected to GitHub. & goto :failed)

if exist "Builds\Web" rmdir /s /q "Builds\Web"
echo Building the web version. This takes a while...
"%UNITY_EXE%" -batchmode -projectPath "%CD%" -buildTarget WebGL -executeMethod WebBuild.Build -logFile "Logs\web_build.log"
if errorlevel 1 (echo The build failed, see Logs\web_build.log. Is the project still open in Unity? & goto :failed)
if not exist "Builds\Web\index.html" goto :failed

echo Uploading...
cd "Builds\Web"
git init -q -b gh-pages || goto :failed
git add -A || goto :failed
git commit -qm "Web version" || goto :failed
git push -f "%REPO%" gh-pages || goto :failed
echo Done. The link shows the new version in a few minutes.
pause
exit /b 0

:failed
echo Nothing was published.
pause
exit /b 1
