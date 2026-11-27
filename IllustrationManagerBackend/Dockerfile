FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY IllustrationManagerBackend.sln ./
COPY IllustrationManagerBackend/IllustrationManagerBackend.csproj IllustrationManagerBackend/
COPY PixivApi/PixivApi.csproj PixivApi/
RUN dotnet restore IllustrationManagerBackend/IllustrationManagerBackend.csproj

COPY IllustrationManagerBackend/ IllustrationManagerBackend/
COPY PixivApi/ PixivApi/
RUN dotnet publish IllustrationManagerBackend/IllustrationManagerBackend.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

ENV ASPNETCORE_URLS=http://+:8080 \
    DOTNET_EnableDiagnostics=0

COPY --from=build /app/publish .

EXPOSE 8080
ENTRYPOINT ["dotnet", "IllustrationManagerBackend.dll"]
