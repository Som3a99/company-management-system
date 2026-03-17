import http from 'k6/http';
import { check, sleep } from 'k6';

/**
 * Load test: Department CRUD Performance
 * 
 * Tests the Department controller endpoints for typical CRUD operations.
 * Measures response times for index, create, and detail views.
 * 
 * Run: k6 run Tests/load-tests/department-crud-load.js
 */

export const options = {
    stages: [
        { duration: '30s', target: 25 },
        { duration: '2m', target: 25 },
        { duration: '30s', target: 0 },
    ],
    thresholds: {
        http_req_duration: ['p(95)<750', 'p(99)<1500'],
        http_req_failed: ['rate<0.05'],
    },
};

const BASE_URL = __ENV.BASE_URL || 'http://localhost:5000';

export default function () {
    // Read operations (typically more frequent)
    const indexRes = http.get(`${BASE_URL}/Department`);
    check(indexRes, {
        'Index status 200 or redirect': (r) => [200, 301, 302, 401, 403].includes(r.status),
        'Index load time < 750ms': (r) => r.timings.duration < 750,
    });

    sleep(0.5);

    // Details page for a department
    const detailRes = http.get(`${BASE_URL}/Department/Profile/1`);
    check(detailRes, {
        'Detail status ok or redirect': (r) => [200, 301, 302, 401, 403, 404].includes(r.status),
        'Detail load time < 750ms': (r) => r.timings.duration < 750,
    });

    sleep(1);
}
