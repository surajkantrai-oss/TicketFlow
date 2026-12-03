FROM mcr.microsoft.com/dotnet/sdk:10.0@sha256:cf3f65c82e25016f002204a1940137934f5a368b4fa7084b6b744b08a4832eff AS restore
WORKDIR /src
COPY TicketTracker.Api.csproj packages.lock.json ./
RUN dotnet restore --locked-mode

FROM restore AS build
COPY . .
RUN dotnet build --configuration Release --no-restore

FROM build AS publish
RUN dotnet publish --configuration Release --no-build --no-restore --output /publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0@sha256:446dbac5f41166b69462c29c109999b5bfc893993c4fe112cfe4a25e953272c5 AS runtime
WORKDIR /app
COPY --from=publish /publish .
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "TicketTracker.Api.dll"]
