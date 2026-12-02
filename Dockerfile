# Peco dedicated server (WebSocket). Works on any Docker host: VPS, Render, Fly.io, Railway, Google Cloud Run...
# The Godot version tag MUST match the Godot.NET.Sdk version in RobloxClone.csproj.
FROM barichello/godot-ci:mono-4.4.1

WORKDIR /app
COPY . /app

# compile the C# project and import resources once at build time
RUN dotnet build RobloxClone.csproj -c Debug \
 && godot --headless --path /app --import || true

# most hosts inject $PORT; the server reads it automatically (default 7777)
ENV PORT=7777
EXPOSE 7777

# accounts, friends and published games are stored here - mount a volume to keep them between restarts
VOLUME ["/root/.local/share/godot/app_userdata/Peco"]

CMD ["godot", "--headless", "--path", "/app", "--", "--server"]
