FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY Dugtong.csproj ./
RUN dotnet restore Dugtong.csproj
COPY . .
RUN dotnet publish Dugtong.csproj -c Release --no-restore -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:11.0
WORKDIR /app
COPY --from=build /app/publish .
EXPOSE 8080
ENTRYPOINT ["sh", "-c", "dotnet Dugtong.dll --urls http://0.0.0.0:${PORT:-8080}"]
