# Use sdk image to build app
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:11.0@sha256:d50f6bd1a60bcc7a16eb0ea542e5663a7ddba5308a35f106c53e5c4465873831 AS build-env
ARG TARGETARCH
WORKDIR /app

COPY ./src/ ./
RUN dotnet restore -a $TARGETARCH
RUN dotnet publish ./FTM.App/FTM.App.csproj \
  -c Release -o out --no-restore \
  -a $TARGETARCH

# Build runtime image
FROM mcr.microsoft.com/dotnet/runtime:11.0@sha256:1799541dc189be2b0f17890bfa9900572769342657518de4d0fc2ceba36e76c1 AS runtime
WORKDIR /app
COPY --from=build-env /app/out .
ENTRYPOINT ["dotnet", "FTM.App.dll"]
