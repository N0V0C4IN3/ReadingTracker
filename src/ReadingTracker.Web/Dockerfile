# Web deliberately does not follow the publish-then-runtime-image shape the other three
# services use. It is a Blazor WebAssembly app: the browser executes it, this container's only
# job is to hand out the same static files and dev-server behaviour `dotnet run` already gives
# on a host machine, so this is that command, containerised as-is rather than reinvented as a
# static file server with its own MIME/compression configuration to get right. Production
# is deploy/pi/web/Dockerfile (ADR-0016), not this image — this exists for a one-command
# local `docker compose up`.
FROM mcr.microsoft.com/dotnet/sdk:10.0
WORKDIR /src

COPY src/ReadingTracker.Web/ReadingTracker.Web.csproj src/ReadingTracker.Web/
RUN dotnet restore src/ReadingTracker.Web/ReadingTracker.Web.csproj

COPY src/ReadingTracker.Web/ src/ReadingTracker.Web/

# The version (docs/releasing.md). This image compiles when it starts, so the build argument is
# kept as an environment variable, which MSBuild reads as a property.
ARG InformationalVersion
# No version, no image: an image that says 0.0.0-dev or 1.0.0 on the pi would be a wrong answer
# to "which build is this" (docs/releasing.md).
RUN test -n "$InformationalVersion" || { echo "No version: set RT_VERSION from tools/version.sh (docs/deployment.md)." >&2; exit 1; }
ENV InformationalVersion=$InformationalVersion
LABEL org.opencontainers.image.version=$InformationalVersion

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

ENTRYPOINT ["dotnet", "run", "--project", "src/ReadingTracker.Web", "--no-launch-profile", "--no-restore"]
