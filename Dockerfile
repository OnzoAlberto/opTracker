# --- frontend Angular ---
FROM node:22-alpine AS web
WORKDIR /src
COPY package.json package-lock.json ./
RUN npm ci
COPY angular.json tsconfig*.json ./
COPY public ./public
COPY src ./src
RUN npx ng build --configuration production

# --- backend .NET ---
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS api
WORKDIR /src
COPY api/OpTracker.Api.csproj api/
RUN dotnet restore api/OpTracker.Api.csproj
COPY api api
RUN dotnet publish api/OpTracker.Api.csproj -c Release -o /out --no-restore

# --- immagine finale: API + frontend nello stesso servizio ---
FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=api /out .
COPY --from=web /src/dist/optcg-collection/browser ./wwwroot
ENV Security__BehindProxy=true
# l'app gira senza privilegi: /app/data deve essere scrivibile (il Db la crea sempre all'avvio)
RUN mkdir -p /app/data && chown app /app/data
USER app
ENTRYPOINT ["dotnet", "OpTracker.Api.dll"]
