FROM python:3.12.16-slim AS build
WORKDIR /app
COPY requirements.txt .
RUN pip install --no-cache-dir --prefix=/install -r requirements.txt
COPY . .

FROM python:3.12.16-slim
WORKDIR /app

# hadolint ignore=DL3008
RUN addgroup --system app \
    && adduser --system --ingroup app app \
    && apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

COPY --from=build /install /usr/local/
COPY --from=build /app /app

USER app
EXPOSE 8080
HEALTHCHECK --interval=30s --timeout=10s --start-period=5s --retries=3 \
  CMD curl -f http://localhost:8080/health || exit 1
# CMD ["python", "wsgi.py"] for development
CMD ["gunicorn","-b","0.0.0.0:8080","wsgi:app"] 
#better for production and deeling with multiple requests