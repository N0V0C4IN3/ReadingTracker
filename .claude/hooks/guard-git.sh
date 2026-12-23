#!/usr/bin/env bash
# PreToolUse (Bash|PowerShell|Monitor): stops the git and gh commands that are the owner's alone
# (docs/agents/qa.md, Rules): anything that moves develop or master on GitHub, a merge, a forced
# push, and what throws away work or skips the pre-commit hook. Other branches and tags push freely.
#
# It reads the command as words, so a commit message or an issue that mentions `git push origin
# develop` passes, and `git push` on develop does not. It guards against a slip, not a determined
# way round: a script that pushes, or a git alias, is not looked into.
#
# After changing it: bash .claude/hooks/guard-git.test.sh
set -u

input=$(cat)
# Most commands have nothing to do with either; spend no process on them.
case "$input" in *git*|*gh*) ;; *) exit 0 ;; esac

block() {
    echo "BLOCKED by .claude/hooks/guard-git.sh: $1" >&2
    exit 2
}

command -v jq >/dev/null 2>&1 || block "jq is not installed, so this git or gh command cannot be checked."
both=$(printf '%s' "$input" | jq -j '(.cwd // ""), "\u001e", (.tool_input.command // "")') || block "the hook could not read its input."
cwd=${both%%$'\036'*}
cmd=${both#*$'\036'}
cmd=${cmd//$'\r'/}
branch="" # the branch an earlier part of the command switches to

# The command as one simple command a line, its words split by \037. Heredoc and here-string bodies
# and comments are dropped; "$( … )" inside quotes comes out as a line of its own, after \036.
words() {
    printf '%s\n' "$1" | awk '
    # Heredocs fed to a shell are commands, so they stay.
    end != "" { t = $0; sub(/^[ \t]+/, "", t); if (t == end) end = ""; next }
    here { if ($0 ~ /^[ \t]*[\047"]@/) { here = 0; sub(/^[ \t]*[\047"]@/, "") ; text = text $0 "\n" } next }
    /@[\047"][ \t]*$/ { sub(/@[\047"][ \t]*$/, "HERE "); text = text $0; here = 1; next }
    {
        if ($0 !~ /<<</ && $0 !~ /(^|[ \t;|&])(ba|z)?sh[ \t]*(-[^ \t]+[ \t]*)*<</ &&
            match($0, /<<-?[ \t]*[\047"\\]?[A-Za-z_][A-Za-z_0-9]*/)) {
            end = substr($0, RSTART, RLENGTH); gsub(/^<<-?[ \t]*[\047"\\]?/, "", end)
        }
        text = text $0 "\n"
    }
    function word() { if (has) line = line w "\037"; w = ""; has = 0 }
    function flush() { word(); if (line != "") print line; line = "" }
    END {
        n = length(text); q = ""
        for (i = 1; i <= n; i++) {
            c = substr(text, i, 1); d = substr(text, i + 1, 1)
            if (q == "\047") { if (c == q) q = ""; else w = w (c == "\n" ? " " : c); continue }
            if (c == "\\" && d == "\n") { i++; if (q == "") word(); continue }
            if (c == "\\" && index("\\\"$`", d) && d != "") { w = w d; has = 1; i++; continue }
            if (q == "\"") {
                if (c == "$" && d == "(") {
                    depth = 0; inner = ""
                    for (i++; i <= n; i++) {
                        c = substr(text, i, 1)
                        if (c == "(") depth++
                        if (c == ")" && --depth == 0) break
                        inner = inner (c == "\n" ? ";" : c)
                    }
                    subs = subs "\036" substr(inner, 2) "\n"; w = w "$"; continue
                }
                if (c == q) q = ""; else w = w (c == "\n" ? " " : c)
                continue
            }
            if (c == "\\" && (d == " " || d == "\047")) { w = w d; has = 1; i++; continue }
            if (c == "\047" || c == "\"") { q = c; has = 1; continue }
            if (c == "#" && !has) { while (i < n && substr(text, i + 1, 1) != "\n") i++; continue }
            if (c == "`" && d == "\n") { i++; word(); continue }
            if (c == " " || c == "\t") { word(); continue }
            if (index("\n;&|()`", c)) { flush(); continue }
            w = w c; has = 1
        }
        flush(); printf "%s", subs
    }'
}

protected() { [ "$1" = develop ] || [ "$1" = master ]; }

to_protected() { block "only the owner moves $1 on GitHub. Push your own branch and open a pull request into develop."; }

check_push() { # directory, then push's arguments
    local dir=$1 a dst positional=() refs=() now
    shift
    while [ $# -gt 0 ]; do
        a=$1; shift
        case "$a" in
            --force|--force-*|--forc|--for|--fo) block "force pushes are off. Add a commit instead of rewriting what was pushed." ;;
            --mirror|--all|--branches) block "$a pushes develop and master too. Name your branch." ;;
            -o|--push-option|--receive-pack|--exec|--repo) [ $# -gt 0 ] && shift ;;
            --*) ;;
            -*f*) block "force pushes are off. Add a commit instead of rewriting what was pushed." ;;
            -*|*'>'*|'') ;;
            *) positional+=("$a") ;;
        esac
    done

    now=$branch
    [ -n "$now" ] || now=$(git -C "$dir" symbolic-ref --quiet --short HEAD 2>/dev/null)
    refs=("${positional[@]:1}")
    if [ ${#refs[@]} -eq 0 ]; then
        protected "$now" && to_protected "$now"
        # A branch can be set to push to another: one made from origin/develop tracks it.
        dst=$(git -C "$dir" rev-parse --abbrev-ref '@{push}' 2>/dev/null)
        [ -z "$branch" ] && protected "${dst#*/}" && to_protected "${dst#*/}"
        return
    fi
    for a in "${refs[@]}"; do
        case "$a" in
            +*) block "a refspec that starts with + is a force push." ;;
            :|*'*'*) block "$a can push develop and master too. Name your branch." ;;
            *'$'*) block "the branch pushed is not written out ($a), so it cannot be checked. Write its name, or HEAD." ;;
        esac
        dst=${a##*:}
        dst=${dst#refs/}; dst=${dst#heads/}
        case "$dst" in HEAD|@) dst=$now ;; esac
        protected "$dst" && to_protected "$dst"
    done
}

check_git() { # git's arguments
    local dir=$cwd a sub n
    while [ $# -gt 0 ]; do
        case "$1" in
            -C) case "${2:-}" in /*|[A-Za-z]:*) dir=$2 ;; *) dir="$dir/${2:-}" ;; esac; shift ;;
            -c) case "${2,,}" in core.hookspath*) block "the pre-commit hook stays on." ;; esac; shift ;;
            --git-dir|--work-tree|--namespace) shift ;;
            -*) ;;
            *) break ;;
        esac
        shift || return
    done
    [ $# -gt 0 ] || return
    sub=$1; shift

    for a in "$@"; do
        case "$a" in --no-ve|--no-ver|--no-veri|--no-verif|--no-verify)
            block "--no-verify skips the pre-commit hook. Fix what it reports." ;; esac
    done
    case "$sub" in
        push) check_push "$dir" "$@" ;;
        reset)
            for a in "$@"; do
                case "$a" in --ha*) block "git reset --hard throws away work. Commit it, or restore the one file by name." ;; esac
            done ;;
        clean)
            for a in "$@"; do case "$a" in --dry-run|-n*|-[!-]*n*) return ;; esac; done
            for a in "$@"; do
                case "$a" in --f*|-[!-]*f*|-f*) block "git clean -f deletes files git cannot bring back. Delete by name what you made." ;; esac
            done ;;
        commit)
            for a in "$@"; do
                # -n, alone or among other flags, before one that takes the rest as its value.
                [[ $a =~ ^-[abeiopqsvz]*n ]] && block "git commit -n skips the pre-commit hook. Fix what it reports."
            done ;;
        checkout|switch)
            n=0
            for a in "$@"; do
                [ "$n" = 1 ] && { branch=$a; return; }
                case "$a" in
                    -b|-B|-c|-C) n=1 ;;
                    -*) ;;
                    *) protected "$a" && branch=$a; return ;;
                esac
            done ;;
    esac
}

check_gh() { # gh's arguments
    local all="$*" positional=()
    while [ $# -gt 0 ]; do
        case "$1" in
            -R|--repo) [ $# -gt 1 ] && shift ;;
            -*) ;;
            *) positional+=("$1") ;;
        esac
        shift
    done
    case "${positional[0]:-} ${positional[1]:-}" in
        "pr merge") block "only the owner merges. Leave the pull request open and say it is ready." ;;
        "api "*)
            [[ $all =~ pulls/[^/[:space:]]+/merge|/merges([[:space:]]|$)|mergePullRequest|enablePullRequestAutoMerge ]] &&
                block "only the owner merges. Leave the pull request open and say it is ready."
            [[ $all =~ git/refs/heads/(develop|master) ]] && to_protected "${BASH_REMATCH[1]}" ;;
    esac
}

scan() { # command text, depth
    local line parts i j name
    [ "$2" -gt 4 ] && return
    while IFS= read -r line; do
        case "$line" in $'\036'*) scan "${line#?}" $(($2 + 1)); continue ;; esac
        IFS=$'\037' read -r -a parts <<<"$line"
        for ((i = 0; i < ${#parts[@]}; i++)); do
            name=${parts[i]//\\//}; name=${name##*/}; name=${name%.exe}
            case "$name" in
                git) check_git "${parts[@]:i+1}"; break ;;
                gh) check_gh "${parts[@]:i+1}"; break ;;
                eval) scan "${parts[*]:i+1}" $(($2 + 1)); break ;;
                cd|Set-Location|pushd)
                    j=${parts[i+1]:-}
                    case "$j" in /*|[A-Za-z]:*) cwd=$j ;; ?*) cwd="$cwd/$j" ;; esac
                    break ;;
                bash|sh|zsh|pwsh|powershell|cmd)
                    for ((j = i + 1; j < ${#parts[@]}; j++)); do
                        case "${parts[j],,}" in -c|-lc|-command|/c)
                            scan "${parts[*]:j+1}" $(($2 + 1)); break ;; esac
                    done
                    break ;;
            esac
        done
    done < <(words "$1")
}

scan "$cmd" 0
exit 0
