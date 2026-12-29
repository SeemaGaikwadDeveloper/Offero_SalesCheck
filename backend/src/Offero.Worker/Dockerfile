# Build context: ./backend
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

COPY global.json Directory.Build.props Directory.Packages.props ./
COPY src/Offero.Domain/Offero.Domain.csproj src/Offero.Domain/
COPY src/Offero.Application/Offero.Application.csproj src/Offero.Application/
COPY src/Offero.Connectors.Abstractions/Offero.Connectors.Abstractions.csproj src/Offero.Connectors.Abstractions/
COPY src/Offero.Connectors/Offero.Connectors.csproj src/Offero.Connectors/
COPY src/Offero.Infrastructure/Offero.Infrastructure.csproj src/Offero.Infrastructure/
COPY src/Offero.Worker/Offero.Worker.csproj src/Offero.Worker/
RUN dotnet restore src/Offero.Worker/Offero.Worker.csproj

COPY src/ src/
RUN dotnet publish src/Offero.Worker/Offero.Worker.csproj -c Release -o /app --no-restore
# Source files may be owner-only on the host (e.g. 600 on macOS); the runtime image
# runs as a non-root user ($APP_UID), which must be able to read the published files.
RUN chmod -R a+rX /app

# aspnet runtime: Infrastructure uses the ASP.NET Core shared framework (health checks, later Hangfire).
FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS runtime
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
ENTRYPOINT ["dotnet", "Offero.Worker.dll"]
