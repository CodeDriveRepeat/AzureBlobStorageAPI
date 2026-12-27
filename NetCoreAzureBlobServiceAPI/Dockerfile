FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY NetCoreAzureBlobServiceAPI/NetCoreAzureBlobServiceAPI.csproj NetCoreAzureBlobServiceAPI/
RUN dotnet restore NetCoreAzureBlobServiceAPI/NetCoreAzureBlobServiceAPI.csproj
COPY NetCoreAzureBlobServiceAPI/ NetCoreAzureBlobServiceAPI/
RUN dotnet publish NetCoreAzureBlobServiceAPI/NetCoreAzureBlobServiceAPI.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
EXPOSE 8080
USER app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "NetCoreAzureBlobServiceAPI.dll"]
