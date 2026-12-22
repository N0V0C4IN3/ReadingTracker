#!/usr/bin/env bash
# Puts load on a stack of its own and says what is slow (docs/agents/performance.md).
#
#   bash tools/perf/run.sh up            build this checkout's services, start them, fill the database
#   bash tools/perf/run.sh up library    the same, building only what is named (web takes minutes)
#   bash tools/perf/run.sh each          every kind of request by itself, then the dearest SQL
#   bash tools/perf/run.sh heavy         the same for a reader with 600 books, one request at a time
#   bash tools/perf/run.sh mix           readers arriving faster and faster (RATES=10,20,40)
#   bash tools/perf/run.sh down          take it all away, database included
#
# SECONDS_EACH=4 is how long each kind, or each rate, is held. Seed again (up) before comparing two
# versions: a run logs sessions, and the history it leaves is longer than the one it started with.
set -eu
# Git Bash would turn the container's /load.js into a path on this machine.
export MSYS_NO_PATHCONV=1
cd "$(dirname "$0")"

compose() { docker compose -f compose.yml "$@"; }
# Seconds of processor each service has used since it started, by either version of cgroups.
cpu() {
    for service in web gateway library catalog postgres; do
        echo "$service $(compose exec -T "$service" sh -c 'cd /sys/fs/cgroup
            if [ -f cpu.stat ]; then awk "/^usage_usec/ { print \$2 / 1e6 }" cpu.stat
            else awk "{ print \$1 / 1e9 }" cpuacct/cpuacct.usage; fi')"
    done
}
sql() { compose exec -T postgres psql -qX -v ON_ERROR_STOP=1 -U readingtracker -d readingtracker "$@"; }

case "${1:-}" in
up)
    shift
    compose build --quiet "$@"
    compose up -d --quiet-pull
    # Each service makes its own tables as it starts, and health is only answered after that.
    deadline=$((SECONDS + 120))
    for service in catalog library gateway; do
        until compose exec -T web wget -qO /dev/null "http://$service:8080/health" 2>/dev/null; do
            if [ "$SECONDS" -ge "$deadline" ]; then
                echo "run: $service did not answer; see: docker compose -f tools/perf/compose.yml logs $service" >&2
                exit 1
            fi
            sleep 1
        done
    done
    sql <seed.sql >/dev/null
    # .NET compiles what is used as it finds out what that is, which takes a few thousand requests.
    # Two versions compared are otherwise a warm one and a cold one.
    compose run --rm -T -e MODE=each -e SECONDS=3 k6 run --quiet /load.js >/dev/null
    sql <seed.sql >/dev/null
    ;;
each | heavy | mix)
    sql -c 'select pg_stat_statements_reset()' >/dev/null
    before=$(cpu)
    compose run --rm -T -e MODE="$1" -e SECONDS="${SECONDS_EACH:-4}" -e RATES="${RATES:-}" k6 run --quiet /load.js
    echo "processor seconds:"
    join <(echo "$before" | sort) <(cpu | sort) | awk '{ printf "  %-10s%8.1f\n", $1, $3 - $2 }'
    sql -c "select calls, round(mean_exec_time::numeric, 2) as mean_ms, round(total_exec_time::numeric) as total_ms,
                   round(rows::numeric / calls, 1) as rows, left(regexp_replace(query, '\s+', ' ', 'g'), 110) as query
            from pg_stat_statements where query !~* 'pg_stat|^(begin|commit|discard)' order by total_exec_time desc limit 12"
    ;;
down) compose down -v ;;
*) sed -n '2,13s/^# \{0,1\}//p' "$0"; exit 2 ;;
esac
