FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY global.json Hollow.sln ./
COPY src ./src
RUN dotnet publish src/Hollow.Server -c Release -o /out -p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/runtime:11.0
WORKDIR /app
COPY --from=build /out ./
COPY content ./content
ENV DOTNET_EnableDiagnostics=0
EXPOSE 7777
USER 10001
ENTRYPOINT ["dotnet","Hollow.Server.dll","--port","7777","--content","/app/content","--db","/data/hollow.db"]
