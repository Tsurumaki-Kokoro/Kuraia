FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Kuraia.sln ./
COPY backend/Kuraia.Backend.csproj backend/
COPY PixivApi/PixivApi.csproj PixivApi/
RUN dotnet restore backend/Kuraia.Backend.csproj

COPY backend/ backend/
COPY PixivApi/ PixivApi/
RUN dotnet publish backend/Kuraia.Backend.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

ENV ASPNETCORE_URLS=http://+:8080 \
    DOTNET_EnableDiagnostics=0

COPY --from=build /app/publish .

EXPOSE 8080
ENTRYPOINT ["dotnet", "Kuraia.Backend.dll"]
