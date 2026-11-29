# syntax=docker/dockerfile:1
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY ["ASTRA.csproj", "./"]
RUN dotnet restore "ASTRA.csproj"
COPY . .
RUN dotnet publish "ASTRA.csproj" -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0-bookworm-slim AS final
WORKDIR /app

# Native packages used by PDF/Tesseract processing. SkiaSharp is used for
# cross-platform PDF raster-to-PNG conversion.
RUN apt-get update && apt-get install -y --no-install-recommends \
    ca-certificates \
    curl \
    libfontconfig1 \
    libfreetype6 \
    libjpeg62-turbo \
    libpng16-16 \
    liblept5 \
    libtesseract5 \
    tesseract-ocr \
    tesseract-ocr-eng \
    tesseract-ocr-ind \
    && rm -rf /var/lib/apt/lists/*

ENV ASPNETCORE_HTTP_PORTS=8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_EnableDiagnostics=0
EXPOSE 8080

COPY --from=build /app/publish .
# Keep the OCR traineddata available at /app/tessdata.
COPY --from=build /src/tessdata ./tessdata

RUN mkdir -p /app/wwwroot/uploads && \
    chown -R app:app /app
USER app

HEALTHCHECK --interval=30s --timeout=5s --start-period=30s --retries=3 \
  CMD curl -fsS http://127.0.0.1:8080/healthz || exit 1

ENTRYPOINT ["dotnet", "ASTRA.dll"]
