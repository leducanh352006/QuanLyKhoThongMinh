#!/usr/bin/env bash
set -Eeuo pipefail
umask 077

cd /opt/swms
exec 9>.deploy.lock
flock 9

image=${1:?Provide a GHCR digest or a local image tag}
if [[ $image =~ ^ghcr\.io/leducanh352006/quanlykho-thong-minh@sha256:[a-f0-9]{64}$ ]]; then
    docker pull "$image"
elif [[ $image =~ ^swms-local:[a-z0-9-]+$ && -z ${SSH_ORIGINAL_COMMAND:-} ]]; then
    docker image inspect "$image" >/dev/null
else
    echo "Image reference is outside the SWMS release repository." >&2
    exit 1
fi

source .env
previous=$SWMS_IMAGE
export SWMS_IMAGE=$image
compose() { docker compose --project-directory /opt/swms "$@"; }
sql() {
    compose exec -T sql sh -c 'export SQLCMDPASSWORD="$MSSQL_SA_PASSWORD"; exec /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -C -b "$@"' sqlcmd "$@"
}
migration_history() {
    sql -d QuanLyKho -h -1 -W -Q 'SET NOCOUNT ON; SELECT MigrationId FROM dbo.__EFMigrationsHistory ORDER BY MigrationId;'
}
healthy() {
    for attempt in {1..30}; do
        if [[ $(curl -sS --max-time 12 -o /dev/null -w '%{http_code}' --resolve swms.atlasplatform12.tech:443:127.0.0.1 https://swms.atlasplatform12.tech/healthz 2>/dev/null) == 200 ]]; then
            return 0
        fi
        sleep 2
    done
    return 1
}

compose up -d --wait --wait-timeout 150 sql
history=
running=$(compose ps --status running --quiet web)
if [[ -n $running ]]; then
    history=$(migration_history)
    compose stop web
fi

recover() {
    code=$?
    trap - ERR
    if [[ -n $running && -n $history && $(migration_history) == "$history" ]]; then
        echo "Khôi phục image đã chạy: $previous" >&2
        SWMS_IMAGE=$previous compose up -d --no-deps web || true
    fi
    exit "$code"
}
trap recover ERR

db_exists=$(sql -h -1 -W -Q "SET NOCOUNT ON; SELECT IIF(DB_ID(N'QuanLyKho') IS NULL, 0, 1);")
if [[ $db_exists == 1 ]]; then
    backup=/backups/QuanLyKho-$(date -u +%Y%m%dT%H%M%SZ).bak
    sql -Q "BACKUP DATABASE [QuanLyKho] TO DISK = N'$backup' WITH COPY_ONLY, CHECKSUM; RESTORE VERIFYONLY FROM DISK = N'$backup' WITH CHECKSUM;"
fi

export ConnectionStrings__KhoDb="Server=sql;Database=QuanLyKho;User ID=sa;Password=$SQL_SA_PASSWORD;Encrypt=True;TrustServerCertificate=True"
if [[ -f .bootstrap.env ]]; then
    source .bootstrap.env
    export Deployment__AdminPassword
    compose run --rm -T --no-deps -e ConnectionStrings__KhoDb -e Deployment__AdminPassword web --migrate
    unset Deployment__AdminPassword
else
    compose run --rm -T --no-deps -e ConnectionStrings__KhoDb web --migrate
fi
unset ConnectionStrings__KhoDb

if [[ ! $SQL_APP_PASSWORD =~ ^[a-zA-Z0-9_!]+$ ]]; then
    echo "Định dạng mật khẩu SQL trong .env không hợp lệ." >&2
    exit 1
fi
sql -d QuanLyKho <<SQL
IF SUSER_ID(N'swms_app') IS NULL CREATE LOGIN [swms_app] WITH PASSWORD = '$SQL_APP_PASSWORD';
IF USER_ID(N'swms_app') IS NULL CREATE USER [swms_app] FOR LOGIN [swms_app];
IF IS_ROLEMEMBER(N'db_datareader', N'swms_app') = 0 ALTER ROLE [db_datareader] ADD MEMBER [swms_app];
IF IS_ROLEMEMBER(N'db_datawriter', N'swms_app') = 0 ALTER ROLE [db_datawriter] ADD MEMBER [swms_app];
SQL

compose up -d --no-deps web
healthy
sed "s|^SWMS_IMAGE=.*|SWMS_IMAGE=$image|" .env > .env.next
mv .env.next .env
printf '%s\n' "$previous" > previous-image
trap - ERR
printf 'Đã triển khai %s.\n' "$image"
