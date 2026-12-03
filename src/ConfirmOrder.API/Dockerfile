FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS base
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src
COPY ["src/ConfirmOrder.API/ConfirmOrder.API.csproj", "src/ConfirmOrder.API/"]
COPY ["src/ConfirmOrder.BLL/ConfirmOrder.BLL.csproj", "src/ConfirmOrder.BLL/"]
COPY ["src/ConfirmOrder.DAL/ConfirmOrder.DAL.csproj", "src/ConfirmOrder.DAL/"]
COPY ["src/ConfirmOrder.Shared/ConfirmOrder.Shared.csproj", "src/ConfirmOrder.Shared/"]
RUN dotnet restore "src/ConfirmOrder.API/ConfirmOrder.API.csproj"
COPY . .
WORKDIR "/src/src/ConfirmOrder.API"
RUN dotnet publish "ConfirmOrder.API.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "ConfirmOrder.API.dll"]
