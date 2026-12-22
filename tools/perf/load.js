// The load tools/perf/run.sh puts on the stack in tools/perf/compose.yml.
//
//   MODE=each   every request the site makes, one kind at a time, eight at once: which one is dear
//   MODE=mix    readers doing what readers do, faster and faster: where the whole stack gives way
//   MODE=heavy  each kind for the reader with 600 books, one at a time: what grows with a shelf
import http from 'k6/http';
import { check } from 'k6';
import { Trend } from 'k6/metrics';

const base = __ENV.BASE;
const mode = __ENV.MODE || 'each';
const seconds = Number(__ENV.SECONDS || 4);
const readerCount = 20;
const bytes = new Trend('body_bytes');

const year = new Date().getUTCFullYear();
const span = `from=${encodeURIComponent(`${year - 1}-12-31T00:00:00Z`)}&to=${encodeURIComponent(`${year + 1}-01-01T00:00:00Z`)}`;
const any = (list) => list[Math.floor(Math.random() * list.length)];

const kinds = {
  shelf: (r) => get('shelf', '/api/library', r),
  entry: (r) => get('entry', `/api/library/${any(r.entries).id}`, r),
  sessions: (r) => get('sessions', `/api/library/${any(r.entries).id}/sessions`, r),
  quotes: (r) => get('quotes', `/api/library/${r.reading}/quotes`, r),
  goal: (r) => get('goal', `/api/library/goals/${year}`, r),
  stats: (r) => get('stats', `/api/library/reading?${span}`, r),
  book: (r) => get('book', `/api/books/${any(r.entries).bookId}`, r),
  widget: (r) => done('widget', http.get(`${base}/api/widget/rw_${r.name}`, params('widget', {}))),
  bookmark: (r) => done('bookmark', http.put(
    `${base}/api/library/${any(r.entries).id}/bookmark`,
    JSON.stringify({ percent: Math.round(Math.random() * 1000) / 10 }),
    params('bookmark', { Authorization: `Bearer rt_${r.name}`, 'Content-Type': 'application/json' }))),
  log: (r) => done('log', http.post(
    `${base}/api/library/${any(r.entries).id}/sessions`,
    JSON.stringify({ amount: 5, durationMinutes: 10 }),
    params('log', { Authorization: `Bearer ${r.token}`, 'Content-Type': 'application/json' }))),
};

// The writes last: they add to the history the reads read.
const names = Object.keys(kinds);

function params(kind, headers) {
  return { headers: { 'Accept-Encoding': 'gzip, br', ...headers }, tags: { kind, name: kind }, responseType: 'none' };
}

function get(kind, path, r) {
  return done(kind, http.get(base + path, params(kind, { Authorization: `Bearer ${r.token}` })));
}

function done(kind, response) {
  // 409 is two devices reporting one book at once, which is an answer, not a failure.
  check(response, { answered: (r) => r.status < 300 || (kind === 'bookmark' && r.status === 409) }, { kind });
  bytes.add(Number(response.headers['Content-Length'] || 0), { kind });
  return response;
}

const each = (vus) => Object.fromEntries(names.map((name, i) => [name, {
  executor: 'constant-vus', vus, duration: `${seconds}s`, startTime: `${i * (seconds + 1)}s`, gracefulStop: '1s',
  exec: 'one', env: { KIND: name },
}]));

const scenarios = {
  each: () => each(8),
  heavy: () => each(1),
  mix: () => ({
    mix: {
      executor: 'ramping-arrival-rate', exec: 'visit', startRate: 5, timeUnit: '1s',
      preAllocatedVUs: 100, maxVUs: 400,
      stages: (__ENV.RATES || '10,20,40,60,80').split(',').flatMap((rate) => [
        { target: Number(rate), duration: '3s' }, { target: Number(rate), duration: `${seconds}s` }]),
    },
  }),
};

export const options = {
  scenarios: scenarios[mode](),
  setupTimeout: '2m',
  // Not limits to pass: naming each kind here is what gets it a line of its own in the summary.
  thresholds: Object.fromEntries(names.flatMap((kind) => [
    [`http_req_duration{kind:${kind}}`, ['max>=0']],
    [`http_reqs{kind:${kind}}`, ['count>=0']],
  ])),
};

export function setup() {
  const readers = mode === 'heavy' ? ['perf-heavy'] : Array.from({ length: readerCount }, (_, i) => `perf-${i + 1}`);

  // Signed in at the Gateway itself: the front door passes on only what the Pi has.
  // Twice over, so that nothing measured is a service's first request.
  return [...readers, ...readers].map((name) => {
    const { idToken: token } = http.post(`http://gateway:8080/dev/sign-in`, JSON.stringify({ readerId: name }),
      { headers: { 'Content-Type': 'application/json' } }).json();
    const shelf = http.get(`${base}/api/library`, { headers: { Authorization: `Bearer ${token}` } }).json();
    const entries = shelf.map(({ id, bookId }) => ({ id, bookId }));
    const reader = { name, token, entries, reading: shelf.find((e) => e.status === 'Reading').id };
    names.filter((n) => n !== 'log' && n !== 'bookmark').forEach((n) => kinds[n](reader));
    return reader;
  }).slice(readers.length);
}

export function one(readers) {
  kinds[__ENV.KIND](any(readers));
}

// What one visit asks for: the shelf and the goal badge, a book opened from it, now and then the
// stats, a session logged. Beside them the widgets and the Kindles, which nobody has open.
export function visit(readers) {
  const r = any(readers);
  const dice = Math.random();

  if (dice < 0.2) return kinds.widget(r);
  if (dice < 0.4) return kinds.bookmark(r);

  kinds.shelf(r);
  kinds.goal(r);

  if (dice < 0.8) { kinds.entry(r); kinds.book(r); kinds.sessions(r); kinds.quotes(r); }
  if (dice > 0.85) kinds.stats(r);
  if (dice > 0.9) kinds.log(r);
}

export function handleSummary({ metrics }) {
  const of = (metric, kind) => metrics[kind ? `${metric}{kind:${kind}}` : metric]?.values ?? {};
  const n = (value, digits = 1) => (value ?? 0).toFixed(digits).padStart(10);
  const rows = names.filter((kind) => of('http_reqs', kind).count).map((kind) => {
    const [time, count] = [of('http_req_duration', kind), of('http_reqs', kind).count];
    // Each kind has the stack to itself for its own seconds only, so k6's rate is over the wrong time.
    const rate = mode === 'mix' ? of('http_reqs', kind).rate : count / seconds;
    return `${kind.padEnd(10)}${n(rate)}${n(time.med)}${n(time['p(95)'])}${n(time['p(99)'])}`;
  });
  const all = of('http_req_duration');

  return {
    stdout: [
      `\n${mode}: requests a second, and milliseconds`,
      `${'kind'.padEnd(10)}${['req/s', 'median', 'p95', 'p99'].map((h) => h.padStart(10)).join('')}`,
      ...rows,
      `${'all'.padEnd(10)}${n(of('http_reqs').rate)}${n(all.med)}${n(all['p(95)'])}${n(all['p(99)'])}`,
      `answered: ${((of('checks').rate ?? 0) * 100).toFixed(2)}%   visits never started: ${of('dropped_iterations').count ?? 0}\n`,
    ].join('\n'),
  };
}
