FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["src/Wiremit.Transfers.Api/Wiremit.Transfers.Api.csproj", "src/Wiremit.Transfers.Api/"]
RUN dotnet restore "src/Wiremit.Transfers.Api/Wiremit.Transfers.Api.csproj"

COPY . .
WORKDIR "/src/src/Wiremit.Transfers.Api"
RUN dotnet publish "Wiremit.Transfers.Api.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080

COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "Wiremit.Transfers.Api.dll"]
