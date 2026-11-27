param(
    [ValidateSet('up', 'down', 'down-all', 'reset', 'status')]
    [string]$Action = 'up'
)

$ErrorActionPreference = 'Stop'
$backendDir = Split-Path $PSScriptRoot -Parent
$repoRoot = Split-Path $backendDir -Parent
$infraCompose = Join-Path $repoRoot 'infra\postgres\docker-compose.yml'

function Start-Database {
    docker compose -f $infraCompose up -d
    if ($LASTEXITCODE -ne 0) { throw 'Failed to start PostgreSQL from infra/postgres.' }
}

Push-Location $backendDir

try {
    switch ($Action) {
        'up' {
            Start-Database
            docker compose run --rm --build migrator --migrate
        }
        'down' {
            Start-Database
            docker compose run --rm --build migrator --rollback
        }
        'down-all' {
            Start-Database
            docker compose run --rm --build migrator --rollback-all
        }
        'reset' {
            docker compose down
            docker compose -f $infraCompose down -v
            Start-Database
            docker compose run --rm --build migrator --migrate
            docker compose up -d api
        }
        'status' {
            Start-Database
            Get-Content (Join-Path $PSScriptRoot 'status.sql') -Raw |
                docker compose -f $infraCompose exec -T postgres sh -c 'psql -U "$POSTGRES_USER" -d "$POSTGRES_DB"'
        }
    }

    if ($LASTEXITCODE -ne 0) {
        throw "Command failed with exit code $LASTEXITCODE."
    }
}
finally {
    Pop-Location
}
