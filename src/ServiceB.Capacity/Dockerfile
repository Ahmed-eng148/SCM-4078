FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Directory.Build.props ./
COPY src/ServiceB.Capacity/ServiceB.Capacity.csproj src/ServiceB.Capacity/
RUN dotnet restore src/ServiceB.Capacity/ServiceB.Capacity.csproj
COPY . .
RUN dotnet publish src/ServiceB.Capacity/ServiceB.Capacity.csproj -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_URLS=http://+:5002
EXPOSE 5002
ENTRYPOINT ["dotnet", "ServiceB.Capacity.dll"]
