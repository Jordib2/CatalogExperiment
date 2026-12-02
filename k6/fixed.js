import http from 'k6/http';
import { check } from 'k6';

const BASE_URL = __ENV.BASE_URL || 'http://localhost:8081';
const RATE = Number(__ENV.RATE || 2000);

export const options = {
  scenarios: {
    fixed: {
      executor: 'constant-arrival-rate',
      rate: RATE,
      timeUnit: '1s',
      duration: '60s',
      preAllocatedVUs: 300,
      maxVUs: 3000,
    },
  },
  thresholds: {
    http_req_failed: ['rate<0.05'],
    http_req_duration: ['p(95)<100', 'p(99)<500'],
  },
};

export default function () {
  const page = Math.floor(Math.random() * 50) + 1;
  const res = http.get(`${BASE_URL}/api/catalogue?page=${page}&pageSize=20`);
  check(res, { 'status is 200': (r) => r.status === 200 });
}