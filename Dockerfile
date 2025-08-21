FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app
EXPOSE 8080
EXPOSE 8081

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["WhaleNet8.TelegramBot/WhaleNet8.TelegramBot.csproj", "WhaleNet8.TelegramBot/"]
RUN dotnet restore "WhaleNet8.TelegramBot/WhaleNet8.TelegramBot.csproj"
COPY . .
WORKDIR "/src/WhaleNet8.TelegramBot"
RUN dotnet build "WhaleNet8.TelegramBot.csproj" -c $BUILD_CONFIGURATION -o /app/build

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "WhaleNet8.TelegramBot.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "WhaleNet8.TelegramBot.dll"]
