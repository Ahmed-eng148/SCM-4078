FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Directory.Build.props ./
COPY src/ServiceA.Booking/ServiceA.Booking.csproj src/ServiceA.Booking/
RUN dotnet restore src/ServiceA.Booking/ServiceA.Booking.csproj
COPY . .
RUN dotnet publish src/ServiceA.Booking/ServiceA.Booking.csproj -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_URLS=http://+:5001
EXPOSE 5001
ENTRYPOINT ["dotnet", "ServiceA.Booking.dll"]
