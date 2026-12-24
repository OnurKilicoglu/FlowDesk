FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /app
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY src/FlowDesk.Domain/*.csproj src/FlowDesk.Domain/
COPY src/FlowDesk.Application/*.csproj src/FlowDesk.Application/
COPY src/FlowDesk.Infrastructure/*.csproj src/FlowDesk.Infrastructure/
COPY src/FlowDesk.API/*.csproj src/FlowDesk.API/
RUN dotnet restore src/FlowDesk.API
COPY src/ src/
RUN dotnet publish src/FlowDesk.API -c Release --no-restore -o /out

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /out .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "FlowDesk.API.dll"]
