import http from 'k6/http';
import { check, sleep } from 'k6';

const BASE_URL = __ENV.BASE_URL || 'https://localhost:7229';
const VUS = Number(__ENV.VUS || 100);
const RATE = Number(__ENV.RATE || 1000);            // alleen voor fixed_rate
const THINK_TIME = Number(__ENV.THINK_TIME || 0);   // seconden pauze per iteratie
const SCENARIO = __ENV.SCENARIO || 'steady_load';
const WARMUP = __ENV.WARMUP === 'true';

const scenarios = {
  // Controleert snel of script en systeem werken
  smoke: { executor: 'constant-vus', vus: 1, duration: '30s' },

  // Je oorspronkelijke test (gesloten model), zodat oude metingen vergelijkbaar blijven
  steady_load: { executor: 'constant-vus', vus: VUS, duration: '1m' },

  // Opbouw, plateau, afbouw
  ramping_load: {
    executor: 'ramping-vus',
    startVUs: 0,
    stages: [
      { duration: '30s', target: VUS },
      { duration: '1m', target: VUS },
      { duration: '15s', target: 0 },
    ],
    gracefulRampDown: '10s',
  },

  // Open model: vast aantal verzoeken per seconde, ongeacht de responstijd
  fixed_rate: {
    executor: 'constant-arrival-rate',
    rate: RATE,
    timeUnit: '1s',
    duration: '1m',
    preAllocatedVUs: VUS,
    maxVUs: VUS * 5,
  },
};

if (!scenarios[SCENARIO]) {
  throw new Error(`Unknown SCENARIO "${SCENARIO}". Use: ${Object.keys(scenarios).join(', ')}`);
}

export const options = {
  scenarios: { [SCENARIO]: scenarios[SCENARIO] },
  thresholds: {
    http_req_failed: [{ threshold: 'rate<0.01', abortOnFail: true, delayAbortEval: '5s' }],
    http_req_duration: ['p(95)<100', 'p(99)<250'],
    'http_req_duration{type:page}': ['p(95)<100'],
    'http_req_duration{type:genre}': ['p(95)<100'],
    checks: ['rate>0.99'],
  },
};

const GENRES = ['Sci-Fi', 'Action', 'Drama', 'Comedy', 'Horror', 'Thriller', 'Romance', 'Documentary'];

export function setup() {
  // Stop meteen met een duidelijke fout als de server niet bereikbaar is
  const health = http.get(`${BASE_URL}/health`);
  if (health.status !== 200) {
    throw new Error(`Target not reachable or unhealthy: ${BASE_URL}/health returned ${health.status}`);
  }

  // Optioneel: cache vooraf vullen (WARMUP=true). Standaard uit, zodat de eerste verzoeken meetellen.
  if (WARMUP) {
    for (let page = 1; page <= 50; page++) {
      http.get(`${BASE_URL}/api/catalogue?page=${page}&pageSize=20`);
    }
  }
}

export default function () {
  const page = Math.floor(Math.random() * 50) + 1;
  const useGenre = Math.random() >= 0.7;

  const url = useGenre
    ? `${BASE_URL}/api/catalogue?genre=${GENRES[Math.floor(Math.random() * GENRES.length)]}&page=${page}&pageSize=20`
    : `${BASE_URL}/api/catalogue?page=${page}&pageSize=20`;

  const res = http.get(url, { tags: { type: useGenre ? 'genre' : 'page' } });
  check(res, { 'status is 200': (r) => r.status === 200 });

  if (THINK_TIME > 0) {
    sleep(THINK_TIME);
  }
}