FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY PROG7312_PART1_ST10443021/*.csproj ./PROG7312_PART1_ST10443021/
RUN dotnet restore ./PROG7312_PART1_ST10443021/PROG7312_PART1_ST10443021.csproj
COPY PROG7312_PART1_ST10443021/. ./PROG7312_PART1_ST10443021/
WORKDIR /src/PROG7312_PART1_ST10443021
RUN dotnet publish -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
EXPOSE 5080
ENTRYPOINT ["dotnet", "PROG7312_PART1_ST10443021.dll"]
