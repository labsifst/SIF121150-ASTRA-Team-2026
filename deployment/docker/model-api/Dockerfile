# syntax=docker/dockerfile:1
FROM python:3.11-slim-bookworm

ENV PYTHONDONTWRITEBYTECODE=1 \
    PYTHONUNBUFFERED=1 \
    PIP_NO_CACHE_DIR=1 \
    RANKNET_MODEL_PATH=/app/model-data/ranknet_model.json

WORKDIR /app

COPY ["Fitur Model API/requirements.txt", "./"]
RUN pip install --no-cache-dir -r requirements.txt

COPY ["Fitur Model API/main.py", \
      "Fitur Model API/collision_model.joblib", \
      "Fitur Model API/saw_model.joblib", \
      "Fitur Model API/ranknet_model.json", "./"]

RUN mkdir -p /app/model-data && \
    cp /app/ranknet_model.json /app/model-data/ranknet_model.json && \
    useradd --create-home --uid 10001 app && \
    chown -R app:app /app

USER app
EXPOSE 8000

HEALTHCHECK --interval=30s --timeout=5s --start-period=30s --retries=3 \
  CMD python -c "import urllib.request; urllib.request.urlopen('http://127.0.0.1:8000/health', timeout=3)" || exit 1

CMD ["uvicorn", "main:app", "--host", "0.0.0.0", "--port", "8000", "--workers", "1"]