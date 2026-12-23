// PreToolUse (Bash|PowerShell|Monitor): stops the git and gh commands that are the owner's alone
// (docs/agents/qa.md, Rules): anything that moves develop or master on GitHub, a merge, a forced
// push, and what throws away work or skips the pre-commit hook. Other branches and tags push freely.
//
// It reads the command as words, so a commit message or an issue that mentions `git push origin
// develop` passes, and `git push` on develop does not. It guards against a slip, not a determined
// way round: a script that pushes, or a git alias, is not looked into. When it breaks, the command
// is stopped (the `|| exit 2` in settings.json).
//
// After changing it: bash .claude/hooks/guard-git.test.sh
import { execFileSync } from 'node:child_process';
import { readFileSync } from 'node:fs';
import { homedir } from 'node:os';
import { isAbsolute, join } from 'node:path';

const input = JSON.parse(readFileSync(0, 'utf8'));
let cwd = input.cwd ?? '.', branch = '';

const block = why => { console.error(`BLOCKED by .claude/hooks/guard-git.mjs: ${why}`); process.exit(2); };
const git = (dir, ...args) => {
    try { return execFileSync('git', ['-C', dir, ...args], { stdio: ['ignore', 'pipe', 'ignore'] }).toString().trim(); }
    catch { return ''; }
};
// Git Bash's own paths (/c/…, /tmp/…) mean nothing to git.exe started from here.
const native = path => process.platform === 'win32' && path[0] === '/' ? execFileSync('cygpath', ['-m', path]).toString().trim() : path;
// A directory with a variable in it stays unknown: it keeps its $, and checkPush asks for its name.
const at = (dir, to) => {
    to = to.replace(/^~(?=$|[\\/])/, homedir());
    return to.includes('$') ? to : isAbsolute(to) ? native(to) : join(dir, to);
};
const owned = ref => { if (/^(develop|master)$/.test(ref)) block(`only the owner moves ${ref} on GitHub. Push your own branch and open a pull request into develop.`); };
const NO_FORCE = 'force pushes are off. Add a commit instead of rewriting what was pushed.';
const NO_MERGE = 'only the owner merges. Leave the pull request open and say it is ready.';

// The command as simple commands, each a list of words. "$( … )" inside quotes is scanned by itself.
function commands(text) {
    text = text.replace(/\r/g, '')
        .replace(/@(['"])\n[\s\S]*?\n\s*\1@/g, 'HERE')
        .replace(/^(.*)<<-?[ \t]*['"\\]?(\w+)['"]?(.*)\n(?:[\s\S]*?\n)??\s*\2$/gm,
            (all, before, _, after) => /(^|[\s;|&])(ba|z)?sh\s*(-\S+\s*)*$/.test(before) ? all : before + after)
        .replace(/[\\`]\n/g, ' ');
    const list = [[]];
    let word = null, redirected = false, blocks = 0; // a redirect's target is not one of the command's words
    const end = () => {
        if (word !== null && !redirected) list.at(-1).push(word);
        if (word !== null) redirected = false;
        word = null;
    };
    for (const [t] of text.matchAll(/(?<=^|[\s;|&(])#[^\n]*|'[^']*'|"(?:\\[\s\S]|[^"\\])*"|\\[ '"\\$`]|[\s\S]/g)) {
        if (t[0] === '#' && word === null) continue;
        // A brace that starts a word opens a block; the one in HEAD@{1} does not.
        const opens = t === '{' && word === null, closes = t === '}' && blocks > 0;
        blocks += opens - closes;
        if (opens || closes || /^[\n;&|()`]$/.test(t)) { end(); redirected = false; list.push([]); }
        else if (/^[<>]$/.test(t)) { if (/^[\d*]$/.test(word)) word = null; end(); redirected = true; }
        else if (/^\s$/.test(t)) end();
        else if (t.length > 1 && t[0] === '"') {
            for (const [, inner] of t.matchAll(/\$\(([^()]*(?:\([^()]*\)[^()]*)*)\)/g)) scan(inner);
            word = (word ?? '') + t.slice(1, -1).replace(/\\(["\\$`])/g, '$1');
        }
        else if (t.length > 1) word = (word ?? '') + (t[0] === "'" ? t.slice(1, -1) : t[1]);
        else word = (word ?? '') + t;
    }
    end();
    return list;
}

function checkPush(dir, args) {
    if (args.some(a => /^(--fo|-[^-]*f)/.test(a))) block(NO_FORCE);
    if (args.some(a => /^--(mirror|all|branches)$/.test(a))) block('that pushes develop and master too. Name your branch.');
    const refs = args.filter((a, i) => a && a[0] !== '-' && !/^(-o|--push-option|--receive-pack|--exec|--repo)$/.test(args[i - 1])).slice(1);
    const now = branch || dir.includes('$') || git(dir, 'symbolic-ref', '--quiet', '--short', 'HEAD');
    if (!refs.length && args.includes('--tags')) return;
    if (now === true && refs.every(ref => /^(HEAD|@)$/.test(ref))) block('the directory is not written out, so its branch cannot be checked. Write the path, or the branch to push.');
    if (!refs.length) {
        owned(now);
        if (!branch) owned(git(dir, 'rev-parse', '--abbrev-ref', '@{push}').replace(/^[^/]*\//, ''));
    }
    for (const ref of refs) {
        if (ref[0] === '+') block(NO_FORCE);
        if (/(^|:)refs\/tags\/[^:$]*$/.test(ref)) continue;
        if (ref === ':' || /[*$]/.test(ref)) block(`${ref} does not say which branch it pushes. Write its name, or HEAD.`);
        const to = ref.split(':').at(-1).replace(/^(refs\/)?(heads\/)?/, '');
        owned(/^(HEAD|@)$/.test(to) ? now : to);
    }
}

function checkGit(args) {
    let dir = cwd;
    while (args[0]?.startsWith('-')) {
        const flag = args.shift();
        if (flag === '-C') dir = at(dir, args.shift() ?? '');
        else if (flag === '-c') { if (/^core\.hookspath/i.test(args.shift())) block('the pre-commit hook stays on.'); }
        else if (/^--(git-dir|work-tree|namespace)$/.test(flag)) args.shift();
    }
    const sub = args.shift(), has = re => args.some(a => re.test(a));
    if (has(/^--no-ve(r(i(fy?)?)?)?$/) || (sub === 'commit' && has(/^-[abeiopqsvz]*n/))) block('that skips the pre-commit hook. Fix what it reports.');
    if (sub === 'push') checkPush(dir, args);
    if (sub === 'reset' && has(/^--ha/)) block('git reset --hard throws away work. Commit it, or restore the one file by name.');
    if (sub === 'clean' && has(/^(--f|-[^-e]*f)/) && !has(/^(--dry-run|-[^-e]*n)/)) block('git clean -f deletes files git cannot bring back. Delete by name what you made.');
    const hooks = args.findIndex(a => /^core\.hookspath$/i.test(a));
    if (sub === 'config' && hooks >= 0 && (has(/^--?unset/) || (args[hooks + 1] ?? '.githooks') !== '.githooks')) block('the pre-commit hook stays on.');
    if (sub === 'checkout' || sub === 'switch') {
        const made = args.findIndex(a => /^-[bBcC]$/.test(a));
        const names = args.filter(a => a[0] !== '-');
        // `checkout develop -- file` takes a file from it and stays.
        const to = made >= 0 ? args[made + 1] : sub === 'checkout' && (args.includes('--') || names.length > 1) ? '' : names[0];
        // Without -b the word can be a file; only a branch that exists is a switch.
        if (made >= 0 || (to && ['heads', 'remotes/origin'].some(at => git(dir, 'rev-parse', '--verify', '--quiet', `refs/${at}/${to}`)))) branch = to;
    }
}

function checkGh(args) {
    const all = args.join(' ');
    const [group, verb] = args.filter((a, i) => a[0] !== '-' && !/^(-R|--repo)$/.test(args[i - 1]));
    if (group === 'pr' && verb === 'merge') block(NO_MERGE);
    // Without a method or a field, gh api only reads.
    if (group !== 'api' || !args.some((a, i) => /^(-[fF]|--(raw-)?field|--input)/.test(a) || /^(-X|--method)=?(?!GET)\w/i.test(a) || (/^(-X|--method)$/.test(args[i - 1]) && !/^GET$/i.test(a)))) return;
    if (/pulls\/[^/\s]+\/merge|\/merges(\s|$)|mergePullRequest|enablePullRequestAutoMerge/.test(all)) block(NO_MERGE);
    owned(/(?:refs\/heads\/|branch=)(develop|master)(?![\w.\/-])/.exec(all)?.[1]);
}

function scan(text) {
    for (const words of commands(text)) {
        for (const [i, w] of words.entries()) {
            const rest = words.slice(i + 1), name = w.replace(/^.*[\\/]/, '').replace(/\.exe$/i, '').toLowerCase();
            if (name === 'git') checkGit(rest);
            else if (name === 'gh') checkGh(rest);
            else if (/^(eval|iex|invoke-expression)$/.test(name)) scan(rest.join(' '));
            else if (/^(cd|chdir|sl|set-location|pushd|push-location)$/.test(name)) cwd = at(cwd, rest.find(a => a[0] !== '-') ?? '');
            else if (/^(bash|sh|zsh|pwsh|powershell|cmd)$/.test(name)) {
                const c = rest.findIndex(a => /^(-[a-z]*c|-command|\/c)$/i.test(a));
                if (c >= 0) scan(rest.slice(c + 1).join(' '));
            }
            else continue;
            break;
        }
    }
}

const command = input.tool_input?.command ?? '';
if (/git|gh/i.test(command)) scan(command);
