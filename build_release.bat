@echo off
setlocal EnableExtensions

rem ---------------------------------------------------------------------------
rem SkinService - SPT 5.0 (SPTushonka 5.0) release builder
rem   * client plugin : BepInEx 6 / IL2CPP / .NET 10
rem   * server mod    : SPT 5.0 C# server / .NET 10
rem
rem Requires the .NET 10 SDK (dotnet on PATH). No game install is needed:
rem both projects reference the SP-Tushonka NuGet packages.
rem ---------------------------------------------------------------------------

set "ROOT=%~dp0"
set "CLIENT=%ROOT%SkinService\SkinService.csproj"
set "SERVER=%ROOT%Build\SkinService_ServerMod_CSharp\SkinService_ServerMod.csproj"
set "RELEASE=%ROOT%Release"
set "CLIENT_OUT=%ROOT%SkinService\bin\Release"
set "SERVER_OUT=%ROOT%Build\SkinService_ServerMod_CSharp\bin\Release"

where dotnet >nul 2>nul
if errorlevel 1 (
    echo dotnet was not found on PATH. Install the .NET 10 SDK first.
    goto :error
)

echo [1/4] Building the client plugin...
dotnet build "%CLIENT%" -c Release --nologo
if errorlevel 1 goto :error

echo.
echo [2/4] Building the server mod...
dotnet build "%SERVER%" -c Release --nologo
if errorlevel 1 goto :error

echo.
echo [3/4] Creating the release folder...
if exist "%RELEASE%" rmdir /s /q "%RELEASE%" >nul

mkdir "%RELEASE%\BepInEx\plugins\kmyuhkyuk-SkinService\localized" 2>nul
mkdir "%RELEASE%\SPT_Runtime\user\mods\kmyuhkyuk-SkinService" 2>nul

copy /y "%CLIENT_OUT%\SkinService.dll" "%RELEASE%\BepInEx\plugins\kmyuhkyuk-SkinService\" >nul
if exist "%CLIENT_OUT%\SkinService.pdb" copy /y "%CLIENT_OUT%\SkinService.pdb" "%RELEASE%\BepInEx\plugins\kmyuhkyuk-SkinService\" >nul
copy /y "%ROOT%Build\localized\*.json" "%RELEASE%\BepInEx\plugins\kmyuhkyuk-SkinService\localized\" >nul

copy /y "%SERVER_OUT%\SkinService.dll" "%RELEASE%\SPT_Runtime\user\mods\kmyuhkyuk-SkinService\" >nul
if exist "%ROOT%Build\ReadMe.txt" copy /y "%ROOT%Build\ReadMe.txt" "%RELEASE%\ReadMe.txt" >nul

echo.
echo [4/4] Packing SkinService.zip...
if exist "%ROOT%SkinService.zip" del /y "%ROOT%SkinService.zip" >nul
powershell -NoProfile -Command "Compress-Archive -Path '%RELEASE%\*' -DestinationPath '%ROOT%SkinService.zip' -Force"
if errorlevel 1 (
    echo Could not create the zip. The Release folder is still complete.
)

echo.
echo Release folder: %RELEASE%
echo.
echo Install:
echo   BepInEx\plugins\kmyuhkyuk-SkinService        - client plugin
echo   SPT_Runtime\user\mods\kmyuhkyuk-SkinService  - server mod
echo.
echo Build complete.
goto :eof

:error
echo.
echo BUILD FAILED
exit /b 1
