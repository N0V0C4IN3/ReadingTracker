#!/usr/bin/env bash
# Rebuilds the local stack and waits until it answers. `docker compose up -d` returns once the
# containers have started, which is seconds before they serve: a request straight after it gets
# 000 or ERR_EMPTY_RESPONSE, which looks like a broken change and isn't one. (`up --wait` would
# need healthchecks, which the images cannot run: see docker-compose.yml.)
#
# Run from anywhere: bash tools/dev/up.sh
# Exits 0 once the web app and the three services all answer. A failed build prints its whole
# output; a service that has not answered two minutes after the build is named, with how to see
# its logs. The build itself takes a few minutes on top.
set -u

cd "$(git rev-parse --show-toplevel)" || exit 1

# The version every image is built with and labelled with (docs/releasing.md).
RT_VERSION=$(bash tools/version.sh) || exit 1
export RT_VERSION

# --pull fetches the newest 10.0 base images, so a local run is on the runtime patch the pi
# deploys with (docs/deployment.md). Only the images the stack builds; postgres stays.
# --remove-orphans takes away the container of a service the file no longer has.
out=$({ docker compose --profile services build --pull &&
    docker compose --profile services up -d --remove-orphans; } 2>&1) || {
    printf '%s\n' "$out" >&2
    echo "up: the build or start failed (output above)." >&2
    exit 1
}

# One deadline for all four, rather than two minutes each.
deadline=$((SECONDS + 120))

wait_for() { # service path
    local address url
    # A service that died on start has no port to ask for: that is its logs' story, too.
    address=$(docker compose port "$1" 8080 2>/dev/null) || {
        echo "up: $1 is not running; see: docker compose logs $1" >&2
        return 1
    }
    url="http://localhost:${address##*:}$2"
    until [ "$(curl -s --max-time 2 -o /dev/null -w '%{http_code}' "$url")" = 200 ]; do
        if [ "$SECONDS" -ge "$deadline" ]; then
            echo "up: $1 did not answer at $url within two minutes; see: docker compose logs $1" >&2
            return 1
        fi
        sleep 2
    done
    echo "up: $1 ($url)"
}

wait_for catalog /health &&
    wait_for library /health &&
    wait_for gateway /health &&
    wait_for web / &&
    echo "up: ready ($RT_VERSION)."
