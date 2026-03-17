import http from 'k6/http';
import { check, sleep } from 'k6';

/**
 * Load test: Dashboard Performance
 * 
 * Simulates concurrent users accessing the Executive Dashboard.
 * Monitors response time and success rates under load.
 * 
 * Run: k6 run Tests/load-tests/dashboard-load.js
 * With env: k6 run -e BASE_URL=http://localhost:5000 Tests/load-tests/dashboard-load.js
 */

export const options = {
    stages: [
        { duration: '1m', target: 20 },   // Ramp-up: 0 to 20 users
        { duration: '3m', target: 20 },   // Stay: 20 users
        { duration: '1m', target: 50 },   // Spike: 20 to 50 users
        { duration: '3m', target: 50 },   // Stay: 50 users
        { duration: '2m', target: 0 },    // Ramp-down: 50 to 0
    ],
    thresholds: {
        http_req_duration: ['p(95)<1000', 'p(99)<2000'],
        http_req_failed: ['rate<0.05'],
    },
};

const BASE_URL = __ENV.BASE_URL || 'http://localhost:5000';

export default function () {
    // Dashboard endpoints that are commonly accessed
    const endpoints = [
        '/Executive',
        '/ExecutiveHome',
        '/Dashboard',
    ];

    for (const endpoint of endpoints) {
        const res = http.get(`${BASE_URL}${endpoint}`);
        
        check(res, {
            'status is 200 or redirect (302/401)': (r) => [200, 302, 301, 401, 403].includes(r.status),
            'response time < 1s': (r) => r.timings.duration < 1000,
            'has content': (r) => r.body && r.body.length > 0,
        });

        sleep(0.5);
    }
}
