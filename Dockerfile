FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY Grasp.Domain/Grasp.Domain.csproj Grasp.Domain/
COPY Grasp.Application/Grasp.Application.csproj Grasp.Application/
COPY Grasp.Infrastructure/Grasp.Infrastructure.csproj Grasp.Infrastructure/
COPY Grasp.Api/Grasp.Api.csproj Grasp.Api/

RUN dotnet restore Grasp.Api/Grasp.Api.csproj

COPY Grasp.Domain/ Grasp.Domain/
COPY Grasp.Application/ Grasp.Application/
COPY Grasp.Infrastructure/ Grasp.Infrastructure/
COPY Grasp.Api/ Grasp.Api/
COPY db/ db/

RUN dotnet publish Grasp.Api/Grasp.Api.csproj \
    -c Release \
    -o /app/publish \
    --no-restore \
    /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app

ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_RUNNING_IN_CONTAINER=true

EXPOSE 8080

COPY --from=build /app/publish .
USER app

ENTRYPOINT ["dotnet", "Grasp.Api.dll"]
