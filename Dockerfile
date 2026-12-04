FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["src/DocuMindAI.Web/DocuMindAI.Web.csproj", "src/DocuMindAI.Web/"]
RUN dotnet restore "src/DocuMindAI.Web/DocuMindAI.Web.csproj"

COPY . .
WORKDIR /src/src/DocuMindAI.Web
RUN dotnet publish "DocuMindAI.Web.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

COPY --from=build /app/publish .

ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080

ENTRYPOINT ["dotnet", "DocuMindAI.Web.dll"]
