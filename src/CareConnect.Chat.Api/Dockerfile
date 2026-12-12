FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source
COPY src/CareConnect.Chat.Api/CareConnect.Chat.Api.csproj src/CareConnect.Chat.Api/
RUN dotnet restore src/CareConnect.Chat.Api/CareConnect.Chat.Api.csproj
COPY src/CareConnect.Chat.Api/ src/CareConnect.Chat.Api/
RUN dotnet publish src/CareConnect.Chat.Api/CareConnect.Chat.Api.csproj \
    --configuration Release \
    --no-restore \
    --output /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
RUN apt-get update \
    && apt-get install -y --no-install-recommends libgssapi-krb5-2 \
    && rm -rf /var/lib/apt/lists/*
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "CareConnect.Chat.Api.dll"]
