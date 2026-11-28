@echo off
title DQM3 Randomizer
cd /d "%~dp0"

REM ── Python : lanceur "py" (installé avec Python sur Windows), sinon "python" ──
set "PY="
where py >nul 2>&1 && set "PY=py -3"
if "%PY%"=="" where python >nul 2>&1 && set "PY=python"
if "%PY%"=="" (
    echo [ERREUR] Python introuvable. Installe Python 3.10 ou plus recent :
    echo          https://www.python.org/downloads/   ^(coche "Add Python to PATH"^)
    pause
    exit /b 1
)

REM ── Dépendances (NiceGUI) ──
%PY% -c "import nicegui" >nul 2>&1
if errorlevel 1 (
    echo [INFO] Installation de NiceGUI...
    %PY% -m pip install -r requirements.txt
)

echo [OK] Panneau : http://127.0.0.1:8282
echo [INFO] Ferme cette fenetre pour arreter le panneau.
echo.
%PY% app.py
if errorlevel 1 (
    echo.
    echo [ERREUR] Le panneau s'est arrete.
    pause
)
