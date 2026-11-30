# Build em uma imagem com SDK, execução em uma imagem só com o runtime (menor e sem compilador).
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restaura primeiro, copiando só os .csproj, para aproveitar o cache de camadas.
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/SmartTransit.Domain/SmartTransit.Domain.csproj src/SmartTransit.Domain/
COPY src/SmartTransit.Application/SmartTransit.Application.csproj src/SmartTransit.Application/
COPY src/SmartTransit.Infrastructure/SmartTransit.Infrastructure.csproj src/SmartTransit.Infrastructure/
COPY src/SmartTransit.Api/SmartTransit.Api.csproj src/SmartTransit.Api/
RUN dotnet restore src/SmartTransit.Api/SmartTransit.Api.csproj

COPY src/ src/
RUN dotnet publish src/SmartTransit.Api/SmartTransit.Api.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
COPY samples/ samples/
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "SmartTransit.Api.dll"]
