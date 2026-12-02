@echo off
REM Peco dedicated server. Edit GODOT to point at your Godot .NET executable.
set GODOT=godot
set PORT=7777
%GODOT% --headless --path "%~dp0" -- --server --port=%PORT%
