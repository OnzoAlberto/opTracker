@echo off
title OPTCG Collection
cd /d "%~dp0"
if not exist node_modules (
  echo Installo le dipendenze...
  call npm install
)
start "OPTCG - API" cmd /k "cd /d %~dp0api && dotnet run"
start "OPTCG - Frontend" cmd /k "cd /d %~dp0 && npm start"
echo Attendo l'avvio...
timeout /t 15 /nobreak >nul
start http://localhost:4200
