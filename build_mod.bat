@echo off
title DQM3 Randomizer - Compilation du mod
cd /d "%~dp0"

REM ── .NET SDK (installé pour l'utilisateur ou pour la machine) ──
set "DOTNET=%LOCALAPPDATA%\Microsoft\dotnet\dotnet.exe"
if not exist "%DOTNET%" set "DOTNET=C:\Program Files\dotnet\dotnet.exe"
if not exist "%DOTNET%" (
    where dotnet >nul 2>&1 && set "DOTNET=dotnet"
)
if not exist "%DOTNET%" if not "%DOTNET%"=="dotnet" (
    echo [ERREUR] .NET SDK introuvable. Installe le .NET SDK 8 :
    echo          https://dotnet.microsoft.com/download/dotnet/8.0
    pause
    exit /b 1
)

REM ── Dossier du jeu : game_path.txt si présent, sinon emplacement Steam par défaut ──
set "GAMEDIR="
if exist "game_path.txt" set /p GAMEDIR=<game_path.txt
if "%GAMEDIR%"=="" set "GAMEDIR=C:\Program Files (x86)\Steam\steamapps\common\DRAGON QUEST MONSTERS 3"

if not exist "%GAMEDIR%\MelonLoader\Il2CppAssemblies\Assembly-CSharp.dll" (
    echo [ERREUR] Jeu ou MelonLoader introuvable dans :
    echo          %GAMEDIR%
    echo.
    echo  - Installe MelonLoader sur le jeu puis lance le jeu une fois.
    echo  - Si le jeu est ailleurs, ecris son dossier dans game_path.txt
    pause
    exit /b 1
)

echo [OK] Jeu : %GAMEDIR%
echo [INFO] Compilation...
echo.
"%DOTNET%" build "src\DQM3Randomizer\DQM3Randomizer.csproj" -c Release -p:GameDir="%GAMEDIR%"
if errorlevel 1 (
    echo.
    echo [ERREUR] Compilation echouee. Si le jeu est ouvert, ferme-le et recommence.
    pause
    exit /b 1
)

echo.
echo [OK] DQM3Randomizer.dll copiee dans le dossier Mods du jeu.
pause
