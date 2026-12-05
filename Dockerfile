# Imagen para publicar CafeteriaWeb (Railway, Render o cualquier hosting con Docker).
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY CafeteriaWeb.csproj ./
COPY CafeteriaWeb.Tests/CafeteriaWeb.Tests.csproj CafeteriaWeb.Tests/
RUN dotnet restore CafeteriaWeb.Tests/CafeteriaWeb.Tests.csproj
COPY . .

# Pruebas unitarias y de integración: si alguna falla, no se publica la versión.
RUN dotnet test CafeteriaWeb.Tests/CafeteriaWeb.Tests.csproj -c Release --no-restore \
    --logger "console;verbosity=normal" \
    /p:CollectCoverage=true /p:CoverletOutputFormat=cobertura \
    "/p:Include=[CafeteriaWeb]CafeteriaWeb.Services.*%2c[CafeteriaWeb]CafeteriaWeb.Validation.*%2c[CafeteriaWeb]CafeteriaWeb.Models.*"

RUN dotnet publish CafeteriaWeb.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_ENVIRONMENT=Production
EXPOSE 8080
ENTRYPOINT ["dotnet", "CafeteriaWeb.dll"]
