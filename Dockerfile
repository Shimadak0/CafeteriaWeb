# Imagen para publicar CafeteriaWeb (Railway, Render o cualquier hosting con Docker).
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY CafeteriaWeb.csproj ./
RUN dotnet restore CafeteriaWeb.csproj
COPY . .
RUN dotnet publish CafeteriaWeb.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_ENVIRONMENT=Production
EXPOSE 8080
ENTRYPOINT ["dotnet", "CafeteriaWeb.dll"]
