FROM node:22.22.0-bookworm AS web
WORKDIR /web
COPY src/Web/ .
RUN npm ci && npm run build && node --test

FROM mcr.microsoft.com/dotnet/sdk:10.0.102 AS build
WORKDIR /src
COPY src/ .
RUN dotnet restore Api --locked-mode && dotnet restore Worker --locked-mode
RUN dotnet publish Api -o /api && dotnet publish Worker -o /worker

FROM mcr.microsoft.com/dotnet/aspnet:10.0.2-noble AS runtime
WORKDIR /app
COPY examples/ examples/

FROM runtime AS api
RUN apt-get update && apt-get install -y --no-install-recommends curl && rm -rf /var/lib/apt/lists/*
COPY --from=build /api .
COPY --from=web /web/dist wwwroot/
ENTRYPOINT ["dotnet","Api.dll"]

FROM runtime AS worker
RUN apt-get update && apt-get install -y --no-install-recommends ffmpeg fonts-noto-cjk python3-pil fontconfig && rm -rf /var/lib/apt/lists/*
COPY src/Worker/render.py .
COPY --from=build /worker .
ENTRYPOINT ["dotnet","Worker.dll"]
