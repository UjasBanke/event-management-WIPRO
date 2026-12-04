# Multi-stage build: SDK image compiles, the slim ASP.NET runtime image runs.
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY EventManagement.sln ./
COPY src/EventManagement.Domain/*.csproj src/EventManagement.Domain/
COPY src/EventManagement.Application/*.csproj src/EventManagement.Application/
COPY src/EventManagement.Infrastructure/*.csproj src/EventManagement.Infrastructure/
COPY src/EventManagement.Api/*.csproj src/EventManagement.Api/
COPY tests/EventManagement.Tests/*.csproj tests/EventManagement.Tests/
RUN dotnet restore
COPY . .
RUN dotnet publish src/EventManagement.Api -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
# Provide at runtime: Jwt__Key, Seed__AdminPassword, ConnectionStrings__Default, Database__Provider
ENTRYPOINT ["dotnet", "EventManagement.Api.dll"]
