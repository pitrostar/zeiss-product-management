FROM mcr.microsoft.com/dotnet/sdk:10.0.405@sha256:75e4e163eab3277548a21815b44d3ac4aef3ecfd86150ab7543ba9074555dc2e AS build
WORKDIR /source
COPY Directory.*.props ./
COPY src/backend/ src/backend/
RUN dotnet publish src/backend/ProductManagement.Api -c Release -o /publish --no-self-contained

FROM mcr.microsoft.com/dotnet/aspnet:10.0.16@sha256:48d998547a4ababd526e52f9d11420393ca8671648025978813ec7f46feae8b4
WORKDIR /app
COPY --from=build /publish/ ./
USER $APP_UID
ENTRYPOINT ["dotnet", "ProductManagement.Api.dll"]
