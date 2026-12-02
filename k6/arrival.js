import http from 'k6/http';
import { check } from 'k6';

const BASE_URL = __ENV.BASE_URL || 'http://localhost:8081';

export const options = {
  scenarios: {
    ramp: {
      executor: 'ramping-arrival-rate',
      startRate: 100,
      timeUnit: '1s',
      preAllocatedVUs: 500,
      maxVUs: 3000,
      stages: [
        { target: 200, duration: '30s' },   // warm-up
        { target: 1000, duration: '30s' },
        { target: 3000, duration: '1m' },
        { target: 5000, duration: '1m' },
        { target: 8000, duration: '1m' },
      ],
    },
  },
  thresholds: {
    http_req_failed: [{ threshold: 'rate<0.05', abortOnFail: true, delayAbortEval: '40s' }],
    http_req_duration: [{ threshold: 'p(99)<500', abortOnFail: true, delayAbortEval: '40s' }],
  },
};

export default function () {
  const page = Math.floor(Math.random() * 50) + 1;
  const res = http.get(`${BASE_URL}/api/catalogue?page=${page}&pageSize=20`);
  check(res, { 'status is 200': (r) => r.status === 200 });
}