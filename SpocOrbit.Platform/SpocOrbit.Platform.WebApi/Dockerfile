# ---- Build ----
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY SpocOrbit.Platform/ ./SpocOrbit.Platform/
WORKDIR /src/SpocOrbit.Platform
RUN dotnet restore SpocOrbit.Platform.sln
RUN dotnet publish SpocOrbit.Platform.WebApi/SpocOrbit.Platform.WebApi.csproj -c Release -o /app/publish

# ---- Runtime ----
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080
ENTRYPOINT ["dotnet", "SpocOrbit.Platform.WebApi.dll"]
