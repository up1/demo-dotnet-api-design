FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source
COPY api/ api/
COPY src/ src/
RUN dotnet publish src/Parcels.Api/Parcels.Api.csproj -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Parcels.Api.dll"]
