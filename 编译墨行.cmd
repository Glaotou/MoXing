@echo off
setlocal
pushd "%~dp0" || exit /b 1
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -STA -File ".\build.ps1"
set "BuildResult=%ERRORLEVEL%"
popd
if "%BuildResult%"=="0" (
    start "" "%~dp0build\app\MoXing.App.exe"
) else (
    echo Build failed with exit code %BuildResult%.
)
pause
exit /b %BuildResult%
