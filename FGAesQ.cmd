@echo off
setlocal DisableDelayedExpansion
set "FGAESQ_CONSOLE_HOST=%~dp0app\FGAesQ.Cli.exe"
if not exist "%FGAESQ_CONSOLE_HOST%" set "FGAESQ_CONSOLE_HOST=%~dp0src\Desktop\bin\Release\net8.0\win-x64\FGAesQ.Cli.exe"
if not exist "%FGAESQ_CONSOLE_HOST%" (
    echo FGAesQ console is missing. Publish src\Desktop\FGAesQ.csproj or use the current portable package. 1>&2
    exit /b 1
)
"%FGAESQ_CONSOLE_HOST%" %*
exit /b %errorlevel%
