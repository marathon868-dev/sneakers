FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY SneakerStore/SneakerStore.csproj SneakerStore/
RUN dotnet restore SneakerStore/SneakerStore.csproj
COPY SneakerStore/ SneakerStore/
RUN dotnet publish SneakerStore/SneakerStore.csproj -c Release -o /out /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /out .
ENV ASPNETCORE_ENVIRONMENT=Production
ENV Database__Provider=Sqlite
EXPOSE 8080
CMD ["sh", "-c", "ASPNETCORE_URLS=http://0.0.0.0:${PORT:-8080} dotnet SneakerStore.dll"]