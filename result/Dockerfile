FROM node:26-bookworm-slim AS build
WORKDIR /app
COPY package*.json ./
RUN npm ci
COPY . .
# RUN npm run build
RUN npm prune --omit=dev

FROM node:26-bookworm-slim
WORKDIR /app

# hadolint ignore=DL3008
# to skip the warnning of not specifying a version 
RUN groupadd -r app && useradd -r -g app app \
    && apt-get update \
    && apt-get install -y --no-install-recommends curl \ 
    && rm -rf /var/lib/apt/lists/*
# --no-install-recommends to not install recommended packages 
# rm -rf /var/lib/apt/lists/* =>Reduces the Docker image size by removing unnecessary package metadata.
#COPY --from=build /app/build ./build
COPY --from=build /app /app

USER app
EXPOSE 8081
HEALTHCHECK --interval=30s --timeout=10s --start-period=5s --retries=3 \
  CMD curl -f http://localhost:8081/health || exit 1
CMD ["node", "src/index.js"]