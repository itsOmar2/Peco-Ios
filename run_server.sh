#!/bin/sh
# Peco dedicated server (WebSocket). Build the C# project once (Godot Build button or `dotnet build`) first.
# Usage: ./run_server.sh [path-to-godot-mono-binary] [port]
GODOT="${1:-godot}"
PORT="${2:-7777}"
exec "$GODOT" --headless --path "$(dirname "$0")" -- --server --port="$PORT"
