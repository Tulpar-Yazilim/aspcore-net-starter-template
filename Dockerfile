FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

# Restore on its own layer: it only reruns when a project file changes.
COPY Core/Core.csproj Core/
COPY DataAccess/DataAccess.csproj DataAccess/
COPY Business/Business.csproj Business/
COPY WebAPI/WebAPI.csproj WebAPI/
RUN dotnet restore WebAPI/WebAPI.csproj

COPY . .
RUN dotnet publish WebAPI/WebAPI.csproj -c Release -o /app --no-restore -p:OpenApiGenerateDocumentsOnBuild=false \
    && mkdir -p /app/wwwroot/media

FROM mcr.microsoft.com/dotnet/aspnet:11.0
WORKDIR /app
COPY --from=build /app .

# The app runs as a user that can write uploads and nothing else.
RUN chown -R $APP_UID wwwroot/media
VOLUME /app/wwwroot/media
USER $APP_UID

EXPOSE 8080
ENTRYPOINT ["dotnet", "WebAPI.dll"]
