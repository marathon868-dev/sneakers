FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
RUN apt-get update \
    && apt-get install -y --no-install-recommends git ca-certificates \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /src
RUN git clone --depth 1 https://github.com/marathon868-dev/sneakers.git .
RUN dotnet publish SneakerStore/SneakerStore.csproj -c Release -o /out /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /out .
ENV ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_URLS=http://0.0.0.0:7860 \
    Database__Provider=Sqlite \
    ConnectionStrings__Sqlite="Data Source=/tmp/sneakerlab.db" \
    HOME=/tmp \
    DOTNET_RUNNING_IN_CONTAINER=true
EXPOSE 7860
USER $APP_UID
ENTRYPOINT ["dotnet", "SneakerStore.dll"]
