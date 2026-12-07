# Imagem do motor de conciliação (Python + FastAPI).
# Construída pelo docker-compose.yml da raiz: docker compose up -d --build

FROM ghcr.io/astral-sh/uv:0.13.10 AS uv

FROM python:3.14-slim
COPY --from=uv /uv /usr/local/bin/uv
ENV UV_COMPILE_BYTECODE=1 \
    UV_LINK_MODE=copy \
    UV_PYTHON_DOWNLOADS=never     UV_NO_CACHE=1
WORKDIR /app

# 1º as dependências (camada reaproveitada enquanto o uv.lock não muda), depois o código.
COPY pyproject.toml uv.lock README.md ./
COPY vendor ./vendor
RUN uv sync --locked --no-dev --no-build --no-install-project
COPY src ./src
RUN uv sync --locked --no-dev --no-build

# Roda sem ser root.
RUN useradd --system --uid 10001 motor
USER motor

EXPOSE 8000
CMD ["/app/.venv/bin/uvicorn", "motor.app:app", "--host", "0.0.0.0", "--port", "8000"]
