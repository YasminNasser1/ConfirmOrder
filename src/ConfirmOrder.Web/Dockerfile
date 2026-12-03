FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS base
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src
COPY ["src/ConfirmOrder.Web/ConfirmOrder.Web.csproj", "src/ConfirmOrder.Web/"]
COPY ["src/ConfirmOrder.BLL/ConfirmOrder.BLL.csproj", "src/ConfirmOrder.BLL/"]
COPY ["src/ConfirmOrder.DAL/ConfirmOrder.DAL.csproj", "src/ConfirmOrder.DAL/"]
COPY ["src/ConfirmOrder.Shared/ConfirmOrder.Shared.csproj", "src/ConfirmOrder.Shared/"]
RUN dotnet restore "src/ConfirmOrder.Web/ConfirmOrder.Web.csproj"
COPY . .
WORKDIR "/src/src/ConfirmOrder.Web"
RUN dotnet publish "ConfirmOrder.Web.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "ConfirmOrder.Web.dll"]
