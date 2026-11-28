# The host as a container image. The build runs from the repository root because the host needs
# the shared kernel, the modules and the central package versions beside it.
FROM mcr.microsoft.com/dotnet/sdk:11.0-alpine AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src

# Restore against the manifests first, so a source-only change does not re-resolve packages.
# .editorconfig carries the analyser severities, and EnforceCodeStyleInBuild is on: without it the
# image build runs the IDE analysers at their defaults and can disagree with the automated build.
COPY global.json Directory.Build.props Directory.Packages.props StyleCop.ruleset .editorconfig ModularMonolith.slnx ./
COPY src/ src/
COPY shared/ shared/
RUN dotnet restore src/Host/ModularMonolith.Host/ModularMonolith.Host.csproj

RUN dotnet publish src/Host/ModularMonolith.Host/ModularMonolith.Host.csproj \
    --configuration "$BUILD_CONFIGURATION" \
    --no-restore \
    --output /app

FROM mcr.microsoft.com/dotnet/aspnet:11.0-alpine AS final
WORKDIR /app
COPY --from=build /app .

# Run as the non-root user the image already ships.
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "ModularMonolith.Host.dll"]
