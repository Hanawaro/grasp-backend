#!/usr/bin/env bash
set -euo pipefail

ACTION="${1:-up}"
SCRIPT_DIR="$(cd "$(dirname "$0")" && pwd)"
BACKEND_DIR="$(cd "$SCRIPT_DIR/.." && pwd)"
REPO_ROOT="$(cd "$BACKEND_DIR/.." && pwd)"
INFRA_COMPOSE="$REPO_ROOT/infra/postgres/docker-compose.yml"

start_database() {
  docker compose -f "$INFRA_COMPOSE" up -d
}

cd "$BACKEND_DIR"

case "$ACTION" in
  up)
    start_database
    docker compose run --rm --build migrator --migrate
    ;;
  down)
    start_database
    docker compose run --rm --build migrator --rollback
    ;;
  down-all)
    start_database
    docker compose run --rm --build migrator --rollback-all
    ;;
  reset)
    docker compose down
    docker compose -f "$INFRA_COMPOSE" down -v
    start_database
    docker compose run --rm --build migrator --migrate
    docker compose up -d api
    ;;
  status)
    start_database
    docker compose -f "$INFRA_COMPOSE" exec -T postgres \
      sh -c 'psql -U "$POSTGRES_USER" -d "$POSTGRES_DB"' < "$SCRIPT_DIR/status.sql"
    ;;
  *)
    echo "Usage: $0 {up|down|down-all|reset|status}" >&2
    exit 1
    ;;
esac
