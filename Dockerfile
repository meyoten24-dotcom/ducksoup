# syntax=docker/dockerfile:1
FROM mcr.microsoft.com/dotnet/sdk:10.0-preview AS build
WORKDIR /src

COPY DuckSoup.sln ./
COPY API/API.csproj API/
COPY Database/Database.csproj Database/
COPY PacketLibrary/PacketLibrary.csproj PacketLibrary/
COPY SilkroadSecurityAPI/SilkroadSecurityAPI.csproj SilkroadSecurityAPI/
COPY DuckSoup/DuckSoup.csproj DuckSoup/
RUN dotnet restore DuckSoup.sln

COPY . .
RUN dotnet publish DuckSoup/DuckSoup.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/runtime:10.0-preview
WORKDIR /app
COPY --from=build /app/publish .

ENTRYPOINT ["dotnet", "DuckSoup.dll"]
