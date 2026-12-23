@echo off
setlocal
set "DOTNET_ROOT=%~dp0dotnet"
set "DOTNET_ROOT_X64=%~dp0dotnet"
set "DOTNET_MULTILEVEL_LOOKUP=0"
start "" "%~dp0Tide.exe" --demo --blackflow
