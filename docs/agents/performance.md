# Finding what is slow

`bash tools/perf/run.sh` puts load on a stack of its own (`tools/perf/compose.yml`): the services as the Pi runs them, on two cores, with a throwaway database of 200 readers. It never touches the local stack or the Pi. Run it with no argument for its commands.

- **`mix` finds what breaks**, `each` and `heavy` find what is dear. Look at `answered` first: failed requests matter more than slow ones.
- **The same code measures up to 25% apart from one run to the next.** Believe a smaller difference only from versions run alternately, several times each, on warm services. One run before and one after proves nothing.
- **One load at a time**, and no build beside it.
- The seeded shelves have 120 books, and `perf-heavy` has 600. Small shelves hide limits: the lookup that failed past 199 books had passed every test.

## Tried and not kept

- **ReadyToRun images** (2026-12): the first request after a restart went from 3.2 s to 2.4 s, once per deploy, with no gain seen after that.
- **More indexes** (2026-12): the shelf, history and totals queries are all index scans already.
