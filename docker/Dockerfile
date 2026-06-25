FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# build context 为仓库根（见 docker-compose.yml 的 context: ..）
COPY src/TGADFilterBot.slnx ./
COPY src/TGADFilterBot.Core/TGADFilterBot.Core.csproj TGADFilterBot.Core/
COPY src/TGADFilterBot.Infrastructure/TGADFilterBot.Infrastructure.csproj TGADFilterBot.Infrastructure/
COPY src/TGADFilterBot.Worker/TGADFilterBot.Worker.csproj TGADFilterBot.Worker/
COPY src/TGADFilterBot.Tests/TGADFilterBot.Tests.csproj TGADFilterBot.Tests/

RUN dotnet restore TGADFilterBot.slnx

COPY src/ ./
RUN dotnet publish TGADFilterBot.Worker/TGADFilterBot.Worker.csproj -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
EXPOSE 8080

ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_ENVIRONMENT=Production

COPY --from=build /app/publish .

VOLUME /app/data
ENTRYPOINT ["dotnet", "TGADFilterBot.Worker.dll"]
