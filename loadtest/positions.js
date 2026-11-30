// Teste de carga da ingestão de posições.
//
//   MODE=single  -> uma posição por requisição (POST /api/positions), taxa crescente
//   MODE=batch   -> lotes de BATCH posições por requisição (POST /api/positions/batch)
//
// Exemplo: docker run --rm -i --network host -e MODE=single grafana/k6 run - < loadtest/positions.js
import http from 'k6/http';
import { check } from 'k6';
import { Counter } from 'k6/metrics';

const accepted = new Counter('positions_accepted');
const rejected = new Counter('positions_rejected');

const BASE = __ENV.BASE_URL || 'http://localhost:5094';
const MODE = __ENV.MODE || 'single';
const VEHICLES = Number(__ENV.VEHICLES || 500);
const BATCH = Number(__ENV.BATCH || 100);
const PEAK = Number(__ENV.PEAK_RPS || (MODE === 'batch' ? 200 : 4000));

export const options = {
  scenarios: {
    ingest: {
      executor: 'ramping-arrival-rate',
      startRate: Math.round(PEAK / 10),
      timeUnit: '1s',
      preAllocatedVUs: 200,
      maxVUs: 2000,
      stages: [
        { duration: '20s', target: PEAK },
        { duration: '40s', target: PEAK },
      ],
    },
  },
  thresholds: {
    http_req_failed: ['rate<0.01'],
    http_req_duration: ['p(95)<100'],
    positions_rejected: ['count==0'],
  },
  summaryTrendStats: ['avg', 'med', 'p(95)', 'p(99)', 'max'],
};

export function setup() {
  const login = http.post(`${BASE}/api/auth/login`,
    JSON.stringify({ email: __ENV.ADMIN_EMAIL || 'admin@smarttransit.dev', password: __ENV.ADMIN_PASSWORD || 'Admin@12345' }),
    { headers: { 'Content-Type': 'application/json' } });
  const token = login.json('accessToken');
  const headers = { 'Content-Type': 'application/json', Authorization: `Bearer ${token}` };

  // Cria a frota do teste (prefixo único por execução).
  const run = Date.now().toString(36);
  const ids = [];
  for (let i = 0; i < VEHICLES; i++) {
    const res = http.post(`${BASE}/api/vehicles`, JSON.stringify({ prefix: `K6-${run}-${i}`, model: 'Carga' }), { headers });
    ids.push(res.json('id'));
  }
  return { headers, ids };
}

function randomPosition(ids) {
  return {
    vehicleId: ids[Math.floor(Math.random() * ids.length)],
    latitude: -10.90 - Math.random() * 0.1,
    longitude: -37.03 - Math.random() * 0.07,
    speedKmh: Math.round(Math.random() * 60),
    heading: Math.floor(Math.random() * 360),
    recordedAt: new Date().toISOString(),
  };
}

export default function (data) {
  if (MODE === 'batch') {
    const positions = Array.from({ length: BATCH }, () => randomPosition(data.ids));
    const res = http.post(`${BASE}/api/positions/batch`, JSON.stringify({ positions }), { headers: data.headers });
    const ok = check(res, { 'lote aceito (202)': r => r.status === 202 });
    accepted.add(ok ? res.json('accepted') : 0);
    rejected.add(ok ? res.json('rejected').length : BATCH);
  } else {
    const res = http.post(`${BASE}/api/positions`, JSON.stringify(randomPosition(data.ids)), { headers: data.headers });
    const ok = check(res, { 'posição aceita (202)': r => r.status === 202 });
    (ok ? accepted : rejected).add(1);
  }
}
